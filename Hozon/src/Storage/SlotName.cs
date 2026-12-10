using System;
using System.Collections.Generic;

namespace Hozon;

public static class SlotName
{
    public const int MaxLength = 64;

    // Device names Windows refuses as file names, whatever the extension.
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static bool IsValid(string slot, out string reason)
    {
        if (string.IsNullOrEmpty(slot))
        {
            reason = "The slot name is empty.";
            return false;
        }

        if (slot.Length > MaxLength)
        {
            reason = $"The slot name is longer than {MaxLength} characters.";
            return false;
        }

        foreach (char c in slot)
        {
            bool allowed = c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-';

            if (!allowed)
            {
                reason = $"The slot name contains '{c}'. Use only letters, digits, '_' and '-'.";
                return false;
            }
        }

        if (Reserved.Contains(slot))
        {
            reason = $"'{slot}' is a reserved file name on Windows.";
            return false;
        }

        reason = null;
        return true;
    }

    public static void ThrowIfInvalid(string slot)
    {
        if (!IsValid(slot, out string reason))
            throw new ArgumentException(reason, nameof(slot));
    }
}
