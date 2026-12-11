using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace Hozon;

public static partial class SaveManager
{
    /// <summary>Used when you don't pass options. Set it once at startup if you want project-wide defaults.</summary>
    public static SaveOptions Defaults { get; set; } = new();

    public static bool SlotExists(string slot, SaveOptions options = null)
    {
        options ??= Defaults;

        if (!SlotName.IsValid(slot, out _))
            return false;

        try
        {
            return SlotFiles.TryFind(new SaveStorage(options.Directory), slot, options, out _, out _);
        }
        catch (SaveStorageException)
        {
            return false;
        }
    }

    public static SaveResult Save(string slot, ISavable savable, SaveOptions options = null) => Save(slot, [savable], options);
    
    public static SaveResult Load(string slot, ISavable savable, SaveOptions options = null) => Load(slot, [savable], options);

    public static SaveResult Save(string slot, IEnumerable<ISavable> savables, SaveOptions options = null)
    {
        options ??= Defaults;

        try
        {
            return SaveCore(slot, savables, options);
        }
        catch (SaveStorageException e)
        {
            return Fail(options, "Save", slot, SaveFailure.Storage, e.Message, null, e);
        }
        catch (Exception e)
        {
            return Fail(options, "Save", slot, SaveFailure.Unexpected, e.Message, null, e);
        }
    }

    public static SaveResult Load(string slot, IEnumerable<ISavable> savables, SaveOptions options = null)
    {
        options ??= Defaults;

        try
        {
            return LoadCore(slot, savables, options);
        }
        catch (SaveStorageException e)
        {
            return Fail(options, "Load", slot, SaveFailure.Storage, e.Message, null, e);
        }
        catch (Exception e)
        {
            return Fail(options, "Load", slot, SaveFailure.Unexpected, e.Message, null, e);
        }
    }

    private static SaveResult SaveCore(string slot, IEnumerable<ISavable> savables, SaveOptions options)
    {
        if (!SlotName.IsValid(slot, out string reason))
            return Fail(options, "Save", slot, SaveFailure.InvalidArguments, reason);

        if (!SavableValidator.TryValidate(savables, out var items, out string error))
            return Fail(options, "Save", slot, SaveFailure.InvalidArguments, error);

        var storage = new SaveStorage(options.Directory);

        SaveContainer container = SaveContainer.CreateEmpty();

        if (!options.Replace && SlotFiles.TryFind(storage, slot, options, out string existingFile, out ISaveFormat existingFormat))
        {
            try
            {
                container = SaveContainer.Parse(existingFormat.Decode(storage.Read(existingFile, options.Storage)));
            }
            catch (NewerVersionException e)
            {
                return Fail(options, "Save", slot, SaveFailure.NewerVersion,
                    $"The existing slot was written by a newer build; refusing to overwrite it. {e.Message}", null, e);
            }
            catch (InvalidDataException e)
            {
                return Fail(options, "Save", slot, SaveFailure.Corrupt,
                    $"The existing slot can't be read, so it was not overwritten. Use Replace = true to discard it. {e.Message}", null, e);
            }
        }

        foreach ((string key, ISavable savable) in items)
        {
            try
            {
                container.Entries[key] = SaveData.WriteObject(savable);
            }
            catch (Exception e)
            {
                return Fail(options, "Save", slot, SaveFailure.Serialize,
                    $"Serialize failed for '{key}': {e.Message}", key, e);
            }
        }

        container.Meta["saved"] = (long)Time.GetUnixTimeFromSystem();
        
        if (!string.IsNullOrEmpty(options.GameVersion))
            container.Meta["game"] = options.GameVersion;
        
        if (options.Metadata is not null)
            container.Meta[SaveContainer.CustomKey] = Variant.From(options.Metadata);
        
        byte[] bytes = options.Format.Encode(container.ToVariant());
        var warnings = new List<string>();
        
        SlotFiles.WriteSlot(storage, slot, options.Format, bytes, options.Storage, warnings);

        return SaveResult.Ok(items.Count, warnings: warnings);    
    }

    private static SaveResult LoadCore(string slot, IEnumerable<ISavable> savables, SaveOptions options)
    {
        if (!SlotName.IsValid(slot, out string reason))
            return Fail(options, "Load", slot, SaveFailure.InvalidArguments, reason);

        if (!SavableValidator.TryValidate(savables, out var items, out string error))
            return Fail(options, "Load", slot, SaveFailure.InvalidArguments, error);

        var storage = new SaveStorage(options.Directory);

        if (!SlotFiles.TryFind(storage, slot, options, out string fileName, out ISaveFormat format))
            return Fail(options, "Load", slot, SaveFailure.NotFound, $"Slot '{slot}' does not exist.");

        SaveContainer container;

        try
        {
            container = SaveContainer.Parse(format.Decode(storage.Read(fileName, options.Storage)));
        }
        catch (NewerVersionException e)
        {
            return Fail(options, "Load", slot, SaveFailure.NewerVersion, e.Message, null, e);
        }
        catch (InvalidDataException e)
        {
            return Fail(options, "Load", slot, SaveFailure.Corrupt, e.Message, null, e);
        }

        var prepared = new List<(string Key, ISavable Savable, SaveData Data)>();
        var missing = new List<string>();

        foreach ((string key, ISavable savable) in items)
        {
            if (!container.Entries.TryGetValue(key, out Variant raw))
            {
                missing.Add(key);
                continue;
            }

            if (raw.VariantType != Variant.Type.Dictionary)
            {
                return Fail(options, "Load", slot, SaveFailure.Corrupt,
                    $"The entry '{key}' is not a dictionary.", key);
            }

            var data = new SaveData(raw.AsGodotDictionary<string, Variant>());

            try
            {
                savable.Migrate(data);
            }
            catch (NewerVersionException e)
            {
                return Fail(options, "Load", slot, SaveFailure.NewerVersion, $"'{key}': {e.Message}", key, e);
            }
            catch (Exception e)
            {
                return Fail(options, "Load", slot, SaveFailure.Migration,
                    $"Migration failed for '{key}': {e.Message}", key, e);
            }

            prepared.Add((key, savable, data));
        }

        var snapshots = new List<SaveData>(prepared.Count);

        foreach ((string key, ISavable savable, _) in prepared)
        {
            var snapshot = new SaveData();

            try
            {
                savable.Serialize(snapshot);
            }
            catch (Exception e)
            {
                return Fail(options, "Load", slot, SaveFailure.Serialize,
                    $"Could not capture the current state of '{key}' before loading: {e.Message}", key, e);
            }

            snapshots.Add(snapshot);
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            (string key, ISavable savable, SaveData data) = prepared[i];

            try
            {
                savable.Deserialize(data);
            }
            catch (Exception e)
            {
                for (int j = i; j >= 0; j--)
                {
                    try { prepared[j].Savable.Deserialize(snapshots[j]); }
                    catch { /* nothing more we can do */ }
                }

                return Fail(options, "Load", slot, SaveFailure.Deserialize,
                    $"Deserialize failed for '{key}'; the previous state was restored. {e.Message}", key, e);
            }
        }
        
        var claimed = new HashSet<string>(items.ConvertAll(i => i.Key), StringComparer.Ordinal);
        var unused = new List<string>();

        foreach (string key in container.Entries.Keys)
        {
            if (!claimed.Contains(key))
                unused.Add(key);
        }

        return SaveResult.Ok(prepared.Count, missing, unused);
    }

    private static SaveResult Fail(
        SaveOptions options,
        string operation,
        string slot,
        SaveFailure failure,
        string message,
        string key = null,
        Exception exception = null)
    {
        if (options.LogErrors)
            GD.PushError($"[Hozon] {operation} '{slot}' failed ({failure}): {message}");

        return SaveResult.Error(failure, message, key, exception);
    }
}
