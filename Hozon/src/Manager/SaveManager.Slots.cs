using System;
using System.Collections.Generic;
using System.IO;

namespace Hozon;

public static partial class SaveManager
{
    /// <summary>Slot names starting with this are hidden from ListSlots unless you ask for them.</summary>
    public const char HiddenPrefix = '_';

    /// <summary>Every slot in the folder, sorted by name. Unreadable slots are included with their Failure.</summary>
    public static IReadOnlyList<SlotInfo> ListSlots(SaveOptions options = null, bool includeHidden = false)
    {
        options ??= Defaults;

        var storage = new SaveStorage(options.Directory);
        var slots = new SortedSet<string>(StringComparer.Ordinal);

        try
        {
            foreach (ISaveFormat format in SlotFiles.Candidates(options.Format))
            {
                foreach (string fileName in storage.List(format.Extension))
                {
                    string slot = fileName[..^format.Extension.Length];

                    if (!SlotName.IsValid(slot, out _))
                        continue;

                    if (!includeHidden && slot[0] == HiddenPrefix)
                        continue;

                    slots.Add(slot);
                }
            }

            var result = new List<SlotInfo>();

            foreach (string slot in slots)
            {
                SlotInfo info = Inspect(storage, slot, options);

                if (info is not null)
                    result.Add(info);
            }

            return result;
        }
        catch (SaveStorageException e)
        {
            Fail(options, "ListSlots", options.Directory, SaveFailure.Storage, e.Message, null, e);
            return [];
        }
    }

    /// <summary>Info about one slot, or null if it doesn't exist.</summary>
    public static SlotInfo GetSlotInfo(string slot, SaveOptions options = null)
    {
        options ??= Defaults;

        if (!SlotName.IsValid(slot, out _))
            return null;

        try
        {
            return Inspect(new SaveStorage(options.Directory), slot, options);
        }
        catch (SaveStorageException e)
        {
            Fail(options, "GetSlotInfo", slot, SaveFailure.Storage, e.Message, null, e);
            return null;
        }
    }

    private static SlotInfo Inspect(SaveStorage storage, string slot, SaveOptions options)
    {
        if (!SlotFiles.TryFind(storage, slot, options, out string fileName, out ISaveFormat format))
            return null;

        ulong modified = storage.GetModifiedTime(fileName);

        try
        {
            SaveContainer container = SaveContainer.Parse(format.Decode(storage.Read(fileName, options.Storage)));
            return SlotInfo.FromContainer(slot, fileName, modified, container);
        }
        catch (NewerVersionException e)
        {
            return SlotInfo.Unreadable(slot, fileName, modified, SaveFailure.NewerVersion, e.Message);
        }
        catch (InvalidDataException e)
        {
            return SlotInfo.Unreadable(slot, fileName, modified, SaveFailure.Corrupt, e.Message);
        }
        catch (SaveStorageException e)
        {
            return SlotInfo.Unreadable(slot, fileName, modified, SaveFailure.Storage, e.Message);
        }
    }

    /// <summary>
    /// Copies a slot. The copy is written with options.Storage, so pass the same options you save with
    /// (otherwise an encrypted slot would be copied as plain).
    /// </summary>
    public static SaveResult CopySlot(string from, string to, SaveOptions options = null, bool overwrite = true)
    {
        options ??= Defaults;

        return Guard(options, "CopySlot", from, () =>
        {
            if (!SlotName.IsValid(from, out string reasonFrom))
                return Fail(options, "CopySlot", from, SaveFailure.InvalidArguments, reasonFrom);

            if (!SlotName.IsValid(to, out string reasonTo))
                return Fail(options, "CopySlot", from, SaveFailure.InvalidArguments, reasonTo);

            if (string.Equals(from, to, StringComparison.Ordinal))
                return Fail(options, "CopySlot", from, SaveFailure.InvalidArguments, "The source and destination are the same slot.");

            var storage = new SaveStorage(options.Directory);

            if (!SlotFiles.TryFind(storage, from, options, out string fileName, out ISaveFormat format))
                return Fail(options, "CopySlot", from, SaveFailure.NotFound, $"Slot '{from}' does not exist.");

            if (!overwrite && SlotFiles.TryFind(storage, to, options, out _, out _))
                return Fail(options, "CopySlot", from, SaveFailure.InvalidArguments, $"Slot '{to}' already exists.");

            byte[] bytes = storage.Read(fileName, options.Storage);

            try
            {
                SaveContainer.Parse(format.Decode(bytes));
            }
            catch (NewerVersionException e)
            {
                return Fail(options, "CopySlot", from, SaveFailure.NewerVersion, e.Message, null, e);
            }
            catch (InvalidDataException e)
            {
                return Fail(options, "CopySlot", from, SaveFailure.Corrupt, $"Slot '{from}' can't be read, so it was not copied. {e.Message}", null, e);
            }

            var warnings = new List<string>();
            SlotFiles.WriteSlot(storage, to, format, bytes, options.Storage, warnings);

            return SaveResult.Ok(0, warnings: warnings);
        });
    }

    public static SaveResult DeleteSlot(string slot, SaveOptions options = null)
    {
        options ??= Defaults;

        return Guard(options, "DeleteSlot", slot, () =>
        {
            if (!SlotName.IsValid(slot, out string reason))
                return Fail(options, "DeleteSlot", slot, SaveFailure.InvalidArguments, reason);

            var storage = new SaveStorage(options.Directory);
            bool existed = false;

            foreach (ISaveFormat format in SlotFiles.Candidates(options.Format))
            {
                string fileName = slot + format.Extension;

                if (!storage.Exists(fileName))
                    continue;

                existed = true;
                storage.Delete(fileName);
            }

            return existed
                ? SaveResult.Ok(0)
                : Fail(options, "DeleteSlot", slot, SaveFailure.NotFound, $"Slot '{slot}' does not exist.");
        });
    }

    /// <summary>
    /// Removes entries (by SaveKey) from a slot, for example for objects that were destroyed.
    /// Keys that aren't in the slot are ignored. SaveResult.Count is how many were removed.
    /// The slot keeps its current format.
    /// </summary>
    public static SaveResult RemoveEntries(string slot, IEnumerable<string> keys, SaveOptions options = null)
    {
        options ??= Defaults;

        return Guard(options, "RemoveEntries", slot, () =>
        {
            if (!SlotName.IsValid(slot, out string reason))
                return Fail(options, "RemoveEntries", slot, SaveFailure.InvalidArguments, reason);

            if (keys is null)
                return Fail(options, "RemoveEntries", slot, SaveFailure.InvalidArguments, "The keys collection is null.");

            var storage = new SaveStorage(options.Directory);

            if (!SlotFiles.TryFind(storage, slot, options, out string fileName, out ISaveFormat format))
                return Fail(options, "RemoveEntries", slot, SaveFailure.NotFound, $"Slot '{slot}' does not exist.");

            SaveResult failure = ReadContainer(storage, slot, fileName, format, options, "RemoveEntries", out SaveContainer container);

            if (failure is not null)
                return failure;

            int removed = 0;

            foreach (string key in keys)
            {
                if (container.Entries.Remove(key))
                    removed++;
            }

            if (removed == 0)
                return SaveResult.Ok(0);

            var warnings = new List<string>();
            SlotFiles.WriteSlot(storage, slot, format, format.Encode(container.ToVariant()), options.Storage, warnings);

            return SaveResult.Ok(removed, warnings: warnings);
        });
    }

    public static SaveResult RemoveEntry(string slot, string key, SaveOptions options = null) => RemoveEntries(slot, [key], options);

    /// <summary>
    /// The SaveKeys stored in a slot, sorted, optionally only those starting with <paramref name="prefix"/>.
    /// Lets a spawner find saved objects that don't exist in the scene yet.
    /// Returns false (and an empty list) if the slot is missing or unreadable.
    /// </summary>
    public static bool TryListKeys(string slot, out IReadOnlyList<string> keys, string prefix = null, SaveOptions options = null)
    {
        options ??= Defaults;
        keys = [];

        try
        {
            if (!SlotName.IsValid(slot, out _))
                return false;

            var storage = new SaveStorage(options.Directory);

            if (!SlotFiles.TryFind(storage, slot, options, out string fileName, out ISaveFormat format))
                return false;

            if (ReadContainer(storage, slot, fileName, format, options, "TryListKeys", out SaveContainer container) is not null)
                return false;

            var list = new List<string>();

            foreach (string key in container.Entries.Keys)
            {
                if (prefix is null || key.StartsWith(prefix, StringComparison.Ordinal))
                    list.Add(key);
            }

            list.Sort(StringComparer.Ordinal);
            keys = list;
            return true;
        }
        catch (SaveStorageException e)
        {
            Fail(options, "TryListKeys", slot, SaveFailure.Storage, e.Message, null, e);
            return false;
        }
    }

    private static SaveResult ReadContainer(
        SaveStorage storage,
        string slot,
        string fileName,
        ISaveFormat format,
        SaveOptions options,
        string operation,
        out SaveContainer container)
    {
        container = null;

        try
        {
            container = SaveContainer.Parse(format.Decode(storage.Read(fileName, options.Storage)));
            return null;
        }
        catch (NewerVersionException e)
        {
            return Fail(options, operation, slot, SaveFailure.NewerVersion, e.Message, null, e);
        }
        catch (InvalidDataException e)
        {
            return Fail(options, operation, slot, SaveFailure.Corrupt, e.Message, null, e);
        }
    }

    private static SaveResult Guard(SaveOptions options, string operation, string slot, Func<SaveResult> action)
    {
        try
        {
            return action();
        }
        catch (SaveStorageException e)
        {
            return Fail(options, operation, slot, SaveFailure.Storage, e.Message, null, e);
        }
        catch (Exception e)
        {
            return Fail(options, operation, slot, SaveFailure.Unexpected, e.Message, null, e);
        }
    }
}
