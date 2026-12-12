# Hozon

A save/load library for Godot 4 C#. Mark your data with `[Savable]` and `[Save]`, and Hozon generates the code to save and load it.

## Requirements

- Godot 4.8 (.NET build)
- .NET 10.0

> **Using a Godot version older than 4.8?** Use Hozon **v1.0.0**, which is available for previous Godot versions:
>
> ```bash
> dotnet add package Saku.Hozon --version 1.0.0
> ```

## Installation

Install the NuGet package:

```bash
dotnet add package Saku.Hozon
```

Or add it directly to your project's `.csproj`:

```xml
<ItemGroup>
    <PackageReference Include="Saku.Hozon" Version="1.1.0" />
</ItemGroup>
```

The package includes both the runtime library and the source generator. No extra setup is needed.

## Quick example

```csharp
using System.Collections.Generic;
using Godot;
using Hozon;

[Savable]
public partial class PlayerData : ISavable
{
    public string SaveKey => "player";

    [Save] public string Name = "Hero";
    [Save] public int Health = 100;
    [Save] public Vector3 Position;
    [Save] public List<string> Inventory = [];
}

// Anywhere else:
var player = new PlayerData();

SaveResult saved = SaveManager.Save("slot1", player);
if (!saved)
    GD.PrintErr(saved.Message);

SaveResult loaded = SaveManager.Load("slot1", player);
```

`SaveResult` converts to `bool`, so `if (SaveManager.Save(...))` works. On failure, `Failure` tells you what went wrong and `Message` explains it.

## Documentation

| Guide | What it covers |
| --- | --- |
| [Defining saveable data](docs/defining-saveable-data.md) | `[Savable]` / `[Save]`, `ISaveObject` vs `ISavable`, supported member types, limits |
| [Nested objects](docs/nested-objects.md) | Saveable types inside other saveable types, alone or in collections, to any depth |
| [Saving and loading](docs/saving-and-loading.md) | `SaveManager.Save` / `Load`, rollback on failure, `SaveResult` and `SaveFailure` |
| [Versioning and migrations](docs/versioning-and-migrations.md) | Upgrade old save data one version at a time, checked at compile time |
| [Slots](docs/slots.md) | List, inspect, copy, delete, remove single entries, custom metadata |
| [Options](docs/options.md) | `SaveOptions` and project-wide defaults |
| [Formats](docs/formats.md) | Godot tagged JSON (default) or binary Variant encoding |
| [Storage](docs/storage.md) | Plain, compressed (Zstd) or encrypted files, crash-safe writes |
| [Saving nodes](docs/saving-nodes.md) | `CollectSavables` finds every `ISavable` node in a group |
| [Diagnostics](docs/diagnostics.md) | Every compile-time message, `HZN001` to `HZN019` |

## License

MIT — see [LICENSE](LICENSE).
