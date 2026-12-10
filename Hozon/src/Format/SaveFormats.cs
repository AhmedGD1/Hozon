using System;

namespace Hozon;

public static class SaveFormats
{
    /// <summary>Godot's tagged JSON. The default and main format.</summary>
    public static ISaveFormat Json { get; } = new JsonSaveFormat();

    private static readonly ISaveFormat[] All = [Json];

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
