namespace Hozon;

public enum StorageMode
{
    Plain,
    Compressed,
    Encrypted,
}

public sealed class StorageOptions
{
    /// <summary>How to write the file. Reads detect the mode from the file itself.</summary>
    public StorageMode Mode { get; init; } = StorageMode.Plain;

    /// <summary>Required to write in Encrypted mode, and to read an encrypted file.</summary>
    public string Password { get; init; }

    /// <summary>Used when writing in Compressed mode.</summary>
    public Godot.FileAccess.CompressionMode Compression { get; init; } = Godot.FileAccess.CompressionMode.Zstd;

    /// <summary>Read the temp file back and compare before replacing the real one. Cheap for save-sized files.</summary>
    public bool VerifyAfterWrite { get; init; } = true;

    internal static readonly StorageOptions Default = new();
}
