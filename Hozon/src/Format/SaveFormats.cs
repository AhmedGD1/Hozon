using System;
using System.Collections.Generic;

namespace Hozon;

public static class SaveFormats
{
    /// <summary>Godot's tagged JSON. The default and main format.</summary>
    public static ISaveFormat Json { get; } = new JsonSaveFormat();

    /// <summary>Godot's binary Variant encoding: smaller, exact for doubles, not human-readable.</summary>
    public static ISaveFormat Binary { get; } = new BinarySaveFormat();

    /// <summary>Every built-in format. The manager tries the preferred format first, then these.</summary>
    public static IReadOnlyList<ISaveFormat> All { get; } = [Json, Binary];

    /// <summary>Finds a built-in format by file extension (case-insensitive, with the dot).</summary>
    public static bool TryGetByExtension(string extension, out ISaveFormat format)
    {
        foreach (ISaveFormat candidate in All)
        {
            if (string.Equals(candidate.Extension, extension, StringComparison.OrdinalIgnoreCase))
            {
                format = candidate;
                return true;
            }
        }

        format = null;
        return false;
    }
}
