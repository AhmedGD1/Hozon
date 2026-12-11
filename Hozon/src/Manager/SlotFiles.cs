using System;
using System.Collections.Generic;
using System.Linq;

namespace Hozon;

internal static class SlotFiles
{
    public static IReadOnlyList<ISaveFormat> Candidates(ISaveFormat preferred)
    {
        var list = new List<ISaveFormat> { preferred };

        foreach (ISaveFormat format in SaveFormats.All)
        {
            if (!list.Any(f => string.Equals(f.Extension, format.Extension, StringComparison.OrdinalIgnoreCase)))
                list.Add(format);
        }

        return list;
    }

    public static bool TryFind(
        SaveStorage storage,
        string slot,
        SaveOptions options,
        out string fileName,
        out ISaveFormat format)
    {
        fileName = null;
        format = null;
        ulong newest = 0;

        foreach (ISaveFormat candidate in Candidates(options.Format))
        {
            string name = slot + candidate.Extension;

            if (!storage.Exists(name))
                continue;

            ulong modified = storage.GetModifiedTime(name);

            if (format is null || modified > newest)
            {
                fileName = name;
                format = candidate;
                newest = modified;
            }
        }

        return format is not null;
    }

    public static void WriteSlot(
        SaveStorage storage,
        string slot,
        ISaveFormat format,
        byte[] bytes,
        StorageOptions storageOptions,
        List<string> warnings)
    {
        storage.Write(slot + format.Extension, bytes, storageOptions);
    
        foreach (ISaveFormat other in Candidates(format))
        {
            if (string.Equals(other.Extension, format.Extension, StringComparison.OrdinalIgnoreCase))
                continue;
    
            try
            {
                storage.Delete(slot + other.Extension);
            }
            catch (SaveStorageException e)
            {
                warnings.Add($"Could not remove the old '{slot}{other.Extension}': {e.Message}");
            }
        }
    }
}
