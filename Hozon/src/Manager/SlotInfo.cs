using System;
using Godot;

namespace Hozon;

/// <summary>What you can know about a slot without loading it into your game.</summary>
public sealed class SlotInfo
{
    public string Slot { get; init; }
    public string FileName { get; init; }

    public ulong ModifiedUnix { get; init; }

    public SaveFailure Failure { get; init; }
    public string Error { get; init; } = string.Empty;
    public bool IsReadable => Failure == SaveFailure.None;

    public long SavedUnix { get; init; }
    public DateTimeOffset? SavedAt => SavedUnix > 0 ? DateTimeOffset.FromUnixTimeSeconds(SavedUnix) : null;

    public string GameVersion { get; init; }

    public Godot.Collections.Dictionary<string, Variant> Metadata { get; init; } = new();

    public int EntryCount { get; init; }

    internal static SlotInfo FromContainer(string slot, string fileName, ulong modified, SaveContainer container)
    {
        long saved = container.Meta.TryGetValue("saved", out Variant s) && s.VariantType == Variant.Type.Int
            ? s.As<long>()
            : 0;

        string game = container.Meta.TryGetValue("game", out Variant g) && g.VariantType == Variant.Type.String
            ? g.As<string>()
            : null;

        var custom = container.Meta.TryGetValue(SaveContainer.CustomKey, out Variant m) && m.VariantType == Variant.Type.Dictionary
            ? m.AsGodotDictionary<string, Variant>()
            : [];

        return new SlotInfo
        {
            Slot = slot,
            FileName = fileName,
            ModifiedUnix = modified,
            SavedUnix = saved,
            GameVersion = game,
            Metadata = custom,
            EntryCount = container.Entries.Count,
        };
    }

    internal static SlotInfo Unreadable(string slot, string fileName, ulong modified, SaveFailure failure, string error)
        => new()
        {
            Slot = slot,
            FileName = fileName,
            ModifiedUnix = modified,
            Failure = failure,
            Error = error,
        };
}
