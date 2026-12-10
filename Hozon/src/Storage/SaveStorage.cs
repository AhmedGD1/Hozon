using System;
using System.Collections.Generic;
using Godot;
using GodotFile = Godot.FileAccess;

namespace Hozon;

public sealed class SaveStorage
{
    private const string TempSuffix = ".tmp";
    private const string BackupSuffix = ".bak";

    private static readonly byte[] CompressedMagic = "GCPF"u8.ToArray();
    private static readonly byte[] EncryptedMagic = "GDEC"u8.ToArray();

    /// <summary>The folder the files live in, e.g. "user://saves".</summary>
    public string Root { get; }

    public SaveStorage(string root = "user://saves")
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new ArgumentException("The storage root is empty.", nameof(root));

        Root = root.TrimEnd('/');
    }

    public bool Exists(string fileName)
    {
        string path = PathOf(fileName);
        Recover(path);
        return GodotFile.FileExists(path);
    }

    public ulong GetModifiedTime(string fileName) => GodotFile.GetModifiedTime(PathOf(fileName));

    public byte[] Read(string fileName, StorageOptions options = null)
    {
        options ??= StorageOptions.Default;

        string path = PathOf(fileName);
        Recover(path);

        if (!GodotFile.FileExists(path))
            throw new SaveStorageException($"Save file '{fileName}' does not exist.", path, Error.FileNotFound);

        return ReadRaw(path, options);
    }

    public void Write(string fileName, byte[] bytes, StorageOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        options ??= StorageOptions.Default;

        string path = PathOf(fileName);
        string temp = path + TempSuffix;
        string backup = path + BackupSuffix;

        EnsureRoot();
        Recover(path);

        WriteRaw(temp, bytes, options);

        if (options.VerifyAfterWrite)
            Verify(temp, bytes, options);

        Swap(path, temp, backup);
    }

    /// <summary>Removes the file and any leftovers. Does nothing if it doesn't exist.</summary>
    public void Delete(string fileName)
    {
        string path = PathOf(fileName);

        RemoveIfExists(path + TempSuffix);
        RemoveIfExists(path + BackupSuffix);
        RemoveIfExists(path);
    }

    /// <summary>File names (not paths) ending in <paramref name="extension"/>, sorted. Recovers interrupted saves first.</summary>
    public IReadOnlyList<string> List(string extension)
    {
        var result = new List<string>();

        if (!DirAccess.DirExistsAbsolute(Root))
            return result;

        var bases = new HashSet<string>(StringComparer.Ordinal);

        foreach (string name in DirAccess.GetFilesAt(Root))
            bases.Add(StripSuffix(name));

        foreach (string name in bases)
            Recover($"{Root}/{name}");

        foreach (string name in DirAccess.GetFilesAt(Root))
        {
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                result.Add(name);
        }

        result.Sort(StringComparer.Ordinal);
        return result;
    }

    private static void Swap(string path, string temp, string backup)
    {
        bool hadOld = GodotFile.FileExists(path);

        if (hadOld)
        {
            RemoveIfExists(backup);
            Rename(path, backup);
        }

        Error error = DirAccess.RenameAbsolute(temp, path);

        if (error != Error.Ok)
        {
            if (hadOld)
                DirAccess.RenameAbsolute(backup, path);

            RemoveIfExists(temp);
            throw new SaveStorageException("Could not move the new save into place.", path, error);
        }

        RemoveIfExists(backup);
    }

    private static void Verify(string temp, byte[] expected, StorageOptions options)
    {
        byte[] actual;

        try
        {
            actual = ReadRaw(temp, options);
        }
        catch (SaveStorageException)
        {
            RemoveIfExists(temp);
            throw;
        }

        if (!actual.AsSpan().SequenceEqual(expected))
        {
            RemoveIfExists(temp);
            throw new SaveStorageException("The written save did not match what was meant to be written.", temp, Error.FileCorrupt);
        }
    }

    private static void Recover(string path)
    {
        string temp = path + TempSuffix;
        string backup = path + BackupSuffix;

        bool hasFinal = GodotFile.FileExists(path);
        bool hasTemp = GodotFile.FileExists(temp);
        bool hasBackup = GodotFile.FileExists(backup);

        if (hasFinal)
        {
            RemoveIfExists(temp);
            RemoveIfExists(backup);
            return;
        }

        if (hasBackup)
        {
            if (hasTemp)
            {
                Rename(temp, path);
                RemoveIfExists(backup);
            }
            else
            {
                Rename(backup, path);
            }

            return;
        }

        RemoveIfExists(temp);
    }

    private static void WriteRaw(string path, byte[] bytes, StorageOptions options)
    {
        using GodotFile file = Open(path, GodotFile.ModeFlags.Write, options.Mode, options);

        file.StoreBuffer(bytes);
        file.Flush();

        Error error = file.GetError();
        file.Close();

        if (error != Error.Ok)
            throw new SaveStorageException("Could not write the save file.", path, error);
    }

    private static byte[] ReadRaw(string path, StorageOptions options)
    {
        StorageMode mode = DetectMode(path);

        using GodotFile file = Open(path, GodotFile.ModeFlags.Read, mode, options);

        long length = (long)file.GetLength();
        byte[] bytes = file.GetBuffer(length);

        file.Close();

        if (bytes.Length != length)
            throw new SaveStorageException(
                $"The save file is truncated (read {bytes.Length} of {length} bytes).", path, Error.FileCorrupt);

        return bytes;
    }

    private static StorageMode DetectMode(string path)
    {
        using GodotFile raw = GodotFile.Open(path, GodotFile.ModeFlags.Read) ?? throw new SaveStorageException("Could not open the save file.", path, GodotFile.GetOpenError());

        byte[] head = raw.GetBuffer(4);
        raw.Close();

        if (head.AsSpan().SequenceEqual(CompressedMagic))
            return StorageMode.Compressed;

        if (head.AsSpan().SequenceEqual(EncryptedMagic))
            return StorageMode.Encrypted;

        return StorageMode.Plain;
    }

    private static GodotFile Open(string path, GodotFile.ModeFlags flags, StorageMode mode, StorageOptions options)
    {
        GodotFile file = mode switch
        {
            StorageMode.Compressed => GodotFile.OpenCompressed(path, flags, options.Compression),
            StorageMode.Encrypted => GodotFile.OpenEncryptedWithPass(path, flags, RequirePassword(path, options)),
            _ => GodotFile.Open(path, flags),
        };

        if (file is not null)
            return file;

        Error error = GodotFile.GetOpenError();

        string message = mode == StorageMode.Encrypted && error == Error.FileCorrupt
            ? "Could not open the encrypted save: wrong password, or the file is corrupt."
            : "Could not open the save file.";

        throw new SaveStorageException(message, path, error);
    }

    private static string RequirePassword(string path, StorageOptions options)
    {
        if (string.IsNullOrEmpty(options.Password))
            throw new SaveStorageException("This save is encrypted but no password was provided.", path, Error.InvalidParameter);

        return options.Password;
    }

    private string PathOf(string fileName)
    {
        bool invalid =
            string.IsNullOrEmpty(fileName) ||
            fileName.IndexOfAny(['/', '\\', ':']) >= 0 ||
            fileName.Contains("..") ||
            fileName.EndsWith(TempSuffix, StringComparison.OrdinalIgnoreCase) ||
            fileName.EndsWith(BackupSuffix, StringComparison.OrdinalIgnoreCase);

        if (invalid)
            throw new ArgumentException($"'{fileName}' is not a valid save file name.", nameof(fileName));

        return $"{Root}/{fileName}";
    }

    private static string StripSuffix(string name)
    {
        if (name.EndsWith(TempSuffix, StringComparison.OrdinalIgnoreCase))
            return name[..^TempSuffix.Length];

        if (name.EndsWith(BackupSuffix, StringComparison.OrdinalIgnoreCase))
            return name[..^BackupSuffix.Length];

        return name;
    }

    private void EnsureRoot()
    {
        if (DirAccess.DirExistsAbsolute(Root))
            return;

        Error error = DirAccess.MakeDirRecursiveAbsolute(Root);

        if (error != Error.Ok)
            throw new SaveStorageException("Could not create the save folder.", Root, error);
    }

    private static void Rename(string from, string to)
    {
        Error error = DirAccess.RenameAbsolute(from, to);

        if (error != Error.Ok)
            throw new SaveStorageException($"Could not rename '{from}'.", to, error);
    }

    private static void RemoveIfExists(string path)
    {
        if (!GodotFile.FileExists(path))
            return;

        Error error = DirAccess.RemoveAbsolute(path);

        if (error != Error.Ok)
            throw new SaveStorageException("Could not delete a file.", path, error);
    }
}
