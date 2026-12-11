using System;
using System.Collections.Generic;

namespace Hozon;

public enum SaveFailure
{
    None,
    InvalidArguments,   // bad slot name, null/freed/duplicate/empty-key savables
    NotFound,           // Load: the slot doesn't exist
    Storage,            // file IO, or a missing/wrong password
    Corrupt,            // can't decode, wrong layout; for Save: an unreadable slot we refuse to overwrite
    NewerVersion,       // data (or file layout) written by a newer build
    Migration,          // a migration threw
    Serialize,          // a savable's Serialize threw
    Deserialize,        // a savable's Deserialize threw (state was rolled back)
    Unexpected,
}

public sealed class SaveResult
{
    private static readonly IReadOnlyList<string> NoStrings = Array.Empty<string>();

    public SaveFailure Failure { get; private init; }
    public bool Success => Failure == SaveFailure.None;

    /// <summary>A human-readable explanation. Empty on success.</summary>
    public string Message { get; private init; } = string.Empty;

    /// <summary>The SaveKey of the savable involved in the failure, if any.</summary>
    public string Key { get; private init; }

    public Exception Exception { get; private init; }

    /// <summary>How many savables were saved or loaded.</summary>
    public int Count { get; private init; }

    /// <summary>Load: savables that had no entry in the file (left untouched).</summary>
    public IReadOnlyList<string> MissingKeys { get; private init; } = NoStrings;

    /// <summary>Load: entries in the file that no savable claimed (ignored).</summary>
    public IReadOnlyList<string> UnusedKeys { get; private init; } = NoStrings;

    /// <summary>Non-fatal problems, such as failing to delete an old file of another format.</summary>
    public IReadOnlyList<string> Warnings { get; private init; } = NoStrings;

    internal static SaveResult Ok(
        int count,
        IReadOnlyList<string> missing = null,
        IReadOnlyList<string> unused = null,
        IReadOnlyList<string> warnings = null)
        => new()
        {
            Failure = SaveFailure.None,
            Count = count,
            MissingKeys = missing ?? NoStrings,
            UnusedKeys = unused ?? NoStrings,
            Warnings = warnings ?? NoStrings,
        };

    internal static SaveResult Error(SaveFailure failure, string message, string key = null, Exception exception = null)
        => new() { Failure = failure, Message = message, Key = key, Exception = exception };

    /// <summary>Lets you write: if (SaveManager.Save(...)) { ... }</summary>
    public static implicit operator bool(SaveResult result) => result.Success;

    public override string ToString() => Success ? $"OK ({Count})" : $"{Failure}: {Message}";
}
