using System;
using System.Collections.Generic;
using Godot;

namespace Hozon;

internal static class SavableValidator
{
    public static bool TryValidate(
        IEnumerable<ISavable> savables,
        out List<(string Key, ISavable Savable)> items,
        out string error)
    {
        items = [];

        if (savables is null)
        {
            error = "The savables collection is null.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int index = 0;

        foreach (ISavable savable in savables)
        {
            if (savable is null)
            {
                error = $"Savable #{index} is null.";
                return false;
            }

            if (savable is GodotObject node && !GodotObject.IsInstanceValid(node))
            {
                error = $"Savable #{index} ({savable.GetType().Name}) has been freed.";
                return false;
            }

            string key;

            try
            {
                key = savable.SaveKey;
            }
            catch (Exception e)
            {
                error = $"SaveKey of savable #{index} ({savable.GetType().Name}) threw: {e.Message}";
                return false;
            }

            if (string.IsNullOrWhiteSpace(key))
            {
                error = $"Savable #{index} ({savable.GetType().Name}) has an empty SaveKey.";
                return false;
            }

            if (!seen.Add(key))
            {
                error = $"Two savables share the SaveKey '{key}'.";
                return false;
            }

            items.Add((key, savable));
            index++;
        }

        error = null;
        return true;
    }
}
