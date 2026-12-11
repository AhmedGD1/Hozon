namespace Hozon;

public sealed class SaveOptions
{
    private ISaveFormat format;
    private StorageOptions storage;

    /// <summary>Save only: your own slot metadata (playtime, level name, ...). Replaces the slot's custom metadata.</summary>
    public Godot.Collections.Dictionary<string, Godot.Variant> Metadata { get; init; }

    /// <summary>How the slot is encoded. Used when saving; loading detects the file by its extension.</summary>
    public ISaveFormat Format { get => format ?? SaveFormats.Json; init => format = value; }

    /// <summary>Plain / compressed / encrypted, password, and so on (step 5).</summary>
    public StorageOptions Storage { get => storage ??= new StorageOptions(); init => storage = value; }

    /// <summary>Where slot files live.</summary>
    public string Directory { get; init; } = "user://saves";

    /// <summary>Save only: start from an empty slot instead of merging into the existing one.</summary>
    public bool Replace { get; init; }

    /// <summary>Save only: stored in the slot's metadata (for example "0.3.1").</summary>
    public string GameVersion { get; init; }

    /// <summary>Print failures with GD.PushError.</summary>
    public bool LogErrors { get; init; } = true;
}
