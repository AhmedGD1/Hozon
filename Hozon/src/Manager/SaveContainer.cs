using System.IO;
using Godot;
using Godot.Collections;

namespace Hozon;

internal sealed class SaveContainer
{
    public const int LayoutVersion = 1;
    public const string LayoutKey = "__hozon";
    public const string MetaKey = "meta";
    public const string EntriesKey = "entries";
    public const string CustomKey = "custom";

    public Dictionary<string, Variant> Meta { get; }
    public Dictionary<string, Variant> Entries { get; }

    private SaveContainer(Dictionary<string, Variant> meta, Dictionary<string, Variant> entries)
    {
        Meta = meta;
        Entries = entries;
    }

    public static SaveContainer CreateEmpty() => new([], []);

    public static SaveContainer Parse(Variant decoded)
    {
        if (decoded.VariantType != Variant.Type.Dictionary)
            throw new InvalidDataException("The save file does not contain a dictionary at the top level.");

        var root = decoded.AsGodotDictionary<string, Variant>();

        if (!root.TryGetValue(LayoutKey, out Variant layout) || layout.VariantType != Variant.Type.Int)
            throw new InvalidDataException($"The file is not a Hozon save (missing '{LayoutKey}').");

        int version = layout.As<int>();

        if (version > LayoutVersion)
            throw new NewerVersionException(
                $"The slot file layout is version {version}; this build understands up to {LayoutVersion}.");

        if (version < 1)
            throw new InvalidDataException($"The slot file has an invalid layout version ({version}).");

        if (!root.TryGetValue(EntriesKey, out Variant entries) || entries.VariantType != Variant.Type.Dictionary)
            throw new InvalidDataException($"The save file has no '{EntriesKey}' dictionary.");

        Dictionary<string, Variant> meta = root.TryGetValue(MetaKey, out Variant rawMeta)
                                           && rawMeta.VariantType == Variant.Type.Dictionary
            ? rawMeta.AsGodotDictionary<string, Variant>()
            : [];

        return new SaveContainer(meta, entries.AsGodotDictionary<string, Variant>());
    }

    public Variant ToVariant()
    {
        var root = new Dictionary<string, Variant>
        {
            [LayoutKey] = LayoutVersion,
            [MetaKey] = Variant.From(Meta),
            [EntriesKey] = Variant.From(Entries),
        };

        return Variant.From(root);
    }
}
