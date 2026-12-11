# Hozon

A save/load library for Godot 4 C#. Mark your data with `[Savable]` and `[Save]`, and Hozon generates the code to save and load it.

## Requirements

- Godot 4 (.NET build). The library targets `net8.0` and is built against `GodotSharp` 4.7.2.
- The source generator lives in a separate `netstandard2.0` project (Roslyn `Microsoft.CodeAnalysis.CSharp` 4.11.0).

## Setup

Hozon is not on NuGet yet, so you add it to your project as a source dependency: your game's `.csproj` references the library and its source generator directly. This also lets you step into the library's source while debugging.

**1. Clone the repository outside your project.**

Clone it next to your Godot project (not inside it, to keep Godot's filesystem dock from scanning its contents):

```bash
git clone https://github.com/AhmedGD1/Hozon.git
```

**2. Reference it from your game's `.csproj`.**

Open your Godot project's `.csproj` (same name as your project, in the project root) and add two `ProjectReference`s inside an `<ItemGroup>`: one for the library itself, one for its source generator:

```xml
<ItemGroup>
  <ProjectReference Include="..\Hozon\Hozon\Hozon.csproj" />

  <ProjectReference Include="..\Hozon\SourceGenerators\SourceGenerators.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
</ItemGroup>
```

Adjust the paths to wherever you actually cloned it, relative to your `.csproj`. If you skip the `SourceGenerators` reference, `SaveManager` and `SaveData` still work, but `[Savable]` / `[Save]` / `[Migrate]` generate nothing and you have to implement `ISaveObject` by hand.

**3. Build.**

From Godot, build the project as usual (or `dotnet build` from the command line). No import step is needed.

**Updating:** Run `git pull` inside the cloned repository.

A NuGet package is planned, and this section will change when it is published.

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

## Features

| Feature | What it does |
| --- | --- |
| [`[Savable]` / `[Save]`](#defining-saveable-data) | Generates `Serialize`, `Deserialize` and `Migrate` for a class or struct. |
| [`SaveManager`](#saving-and-loading) | Static entry point: `Save`, `Load`, slot checks. Merges into existing slots, validates keys, rolls back a failed load. |
| [Versioning and `[Migrate]`](#versioning-and-migrations) | Upgrade old save data one version at a time, checked at compile time. |
| [Slots](#slots) | List, inspect, copy, delete, and remove single entries. Custom metadata and game version per slot. |
| [Formats](#formats) | Godot tagged JSON (default) or Godot's binary Variant encoding. |
| [Storage](#storage) | Plain, compressed (Zstd) or password-encrypted files. Atomic writes with backup recovery. |
| [Node savables](#saving-nodes) | `CollectSavables` finds every `ISavable` node in a group. |
| [Compile-time diagnostics](#diagnostics) | 19 analyzer messages (`HZN001`-`HZN019`) catch mistakes before you run the game. |

## Defining saveable data

Put `[Savable]` on a `partial` class or struct and `[Save]` on the fields and properties you want stored. The generator adds the `ISaveObject` interface and its members for you.

```csharp
[Savable(Version = 1)]
public partial class Weapon
{
    [Save] public string Name = "";
    [Save] public int Damage;
    [Save("crit")] public float CritChance;   // custom storage key
}
```

- The storage key is the member name unless you pass one to `[Save("key")]`. Renaming a member changes its key, so give it an explicit key first if you need to keep old saves loading.
- Members must be instance fields or properties with a readable getter and a normal setter. `static`, `const`, `readonly`, indexers and `init`-only properties are rejected.
- A key missing from the file leaves the member at its current value, so field initializers act as defaults for data that was never saved.
- `OnSerialize(SaveData data)` and `OnDeserialize(SaveData data)` are partial hooks. Implement them to write or read extra values by hand:

```csharp
partial void OnSerialize(SaveData data) => data.Set("extra", ComputeExtra());
partial void OnDeserialize(SaveData data) => Rebuild(data.Get("extra", 0));
```

### Supported member types

| Kind | Types |
| --- | --- |
| Scalars | `bool`, `byte`, `sbyte`, `char`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `string`, any `enum` |
| Godot value types | `Vector2`/`2I`/`3`/`3I`/`4`/`4I`, `Rect2`/`Rect2I`, `Transform2D`/`3D`, `Plane`, `Quaternion`, `Aabb`, `Basis`, `Projection`, `Color`, `StringName`, `NodePath`, `Rid`, `Variant` |
| Godot collections | `Godot.Collections.Array` and `Dictionary` (with Variant-compatible type arguments), packed arrays such as `byte[]`, `int[]`, `float[]`, `Vector2[]` |
| Your own types | Any `[Savable]` type or type implementing `ISaveObject`, with a public parameterless constructor |
| .NET collections | `List<T>`, `T[]`, `HashSet<T>`, `Dictionary<TKey, TValue>` of any supported type. Dictionary keys must be Variant-compatible (string, int, enum or a Godot value type). |

Nested collections work (`List<Dictionary<string, Weapon>>`).

### Limits

`[Savable]` supports non-generic, top-level classes and structs. Records, `readonly` structs, generic types and nested types are rejected, and so is inheriting from another saveable type.

## Saving and loading

A *savable* is anything that implements `ISavable`: an `ISaveObject` plus a `SaveKey` that names its entry in the slot file. `SaveManager` takes one savable or a collection.

```csharp
SaveManager.Save("slot1", new ISavable[] { player, world, settings });
SaveManager.Load("slot1", new ISavable[] { player, world, settings });
```

**Save**
- Writes each savable under its `SaveKey` and merges into the existing slot, so saving only the player leaves the world entry alone. Set `Replace = true` to start from an empty slot.
- Refuses to overwrite a slot written by a newer build (`NewerVersion`) or one it can't read (`Corrupt`) unless you use `Replace`.

**Load**
1. Checks the savables (no nulls, no freed nodes, no empty or duplicate keys).
2. Migrates every entry.
3. Captures the current state of each savable.
4. Deserializes them in order. If one throws, every savable is restored from its captured state and you get a `Deserialize` failure naming the key.

Savables with no entry in the file are left untouched (`MissingKeys`), and entries nobody claimed are ignored (`UnusedKeys`).

### SaveResult

| Member | Meaning |
| --- | --- |
| `Success` / implicit `bool` | `true` when `Failure` is `None` |
| `Failure` | A `SaveFailure` value (below) |
| `Message` | Human-readable explanation, empty on success |
| `Key` | The `SaveKey` involved in the failure, if any |
| `Exception` | The underlying exception, if any |
| `Count` | How many savables were saved or loaded (entries removed, for `RemoveEntries`) |
| `MissingKeys` / `UnusedKeys` | Load only: savables without data, and data without a savable |
| `Warnings` | Non-fatal problems, such as failing to delete an old file of another format |

| `SaveFailure` | When |
| --- | --- |
| `InvalidArguments` | Bad slot name, or a null / freed / duplicate-key / empty-key savable |
| `NotFound` | Load: the slot doesn't exist |
| `Storage` | File IO error, or a missing / wrong password |
| `Corrupt` | The file can't be decoded or has the wrong layout |
| `NewerVersion` | The data or file layout was written by a newer build |
| `Migration` | A migration threw |
| `Serialize` / `Deserialize` | A savable threw (after a `Deserialize` failure the previous state is restored) |
| `Unexpected` | Anything else |

Failures are logged with `GD.PushError` unless you set `LogErrors = false`.

## Versioning and migrations

Bump `Version` when the shape of your data changes, and add a `[Migrate(From = n)]` method for each step. A migration upgrades the raw `SaveData` from version `n` to `n + 1`.

```csharp
[Savable(Version = 3)]
public partial class PlayerData : ISavable
{
    public string SaveKey => "player";

    [Save] public int Health = 100;
    [Save] public int Mana = 10;            // added in v2
    [Save("gold")] public int Coins;        // was "money" before v3

    [Migrate(From = 1)]
    private static void V1ToV2(SaveData data) => data.SetDefault("Mana", 10);

    [Migrate(From = 2)]
    private static void V2ToV3(SaveData data) => data.Rename("money", "gold");
}
```

- A migration must be `static void Name(SaveData data)`.
- Every step from 1 up to `Version - 1` needs exactly one migration, even an empty one. A missing or duplicate step is a compile error (`HZN013` / `HZN014`).
- Data from a newer build throws `NewerVersionException` internally and comes back as `SaveFailure.NewerVersion`. The file is never modified.
- Version 1 data stores no version marker; higher versions store `__v` in each entry.

`SaveData` helpers for migrations:

| Method | Does |
| --- | --- |
| `Rename(old, new)` | Moves a value to a new key |
| `SetDefault(key, value)` | Sets a value only if the key is missing |
| `Transform<TFrom, TTo>(key, convert)` | Converts a stored value in place |
| `TryGetChild(key, out child)` / `SetChild(key, child)` | Work on a nested object's data |
| `Has`, `Remove`, `Get`, `Set`, `TryGet` | Plain access |

You can also implement `ISaveObject` by hand, calling `SaveMigration.Run(data, SaveVersion, name, step)` from your own `Migrate`.

## Slots

A slot is one file in the save folder. Names may use letters, digits, `_` and `-`, up to 64 characters, and not Windows device names such as `CON`. Names starting with `_` are hidden from `ListSlots` unless you ask for them.

```csharp
SaveManager.SlotExists("slot1");

IReadOnlyList<SlotInfo> slots = SaveManager.ListSlots();
SlotInfo info = SaveManager.GetSlotInfo("slot1");     // null if missing

SaveManager.CopySlot("slot1", "backup");
SaveManager.DeleteSlot("slot1");

SaveManager.RemoveEntry("slot1", "enemy_42");         // drop one saved object
SaveManager.TryListKeys("slot1", out var keys, prefix: "enemy_");
```

`SlotInfo` tells you what a save-select screen needs without loading anything into the game: `SavedAt`, `GameVersion`, `EntryCount`, your `Metadata`, and `IsReadable` / `Failure` / `Error` for slots that can't be read.

Store display data with the options:

```csharp
var options = new SaveOptions
{
    GameVersion = "0.3.1",
    Metadata = new Godot.Collections.Dictionary<string, Variant>
    {
        ["level"] = "Cave",
        ["playtime"] = 4200,
    },
};

SaveManager.Save("slot1", player, options);
```

## Options

Pass a `SaveOptions` to any call, or set `SaveManager.Defaults` once at startup.

| Option | Default | Meaning |
| --- | --- | --- |
| `Directory` | `user://saves` | Where slot files live |
| `Format` | `SaveFormats.Json` | How a slot is written |
| `Storage` | plain | Compression / encryption (see [Storage](#storage)) |
| `Replace` | `false` | Save only: start from an empty slot instead of merging |
| `GameVersion` | none | Save only: stored in the slot's metadata |
| `Metadata` | none | Save only: your own slot data, replaces the slot's custom metadata |
| `LogErrors` | `true` | Print failures with `GD.PushError` |

## Formats

| Format | Extension | Notes |
| --- | --- | --- |
| `SaveFormats.Json` | `.json` | Godot's tagged JSON. Readable and diff-friendly. The default. Doubles are stored at limited precision. |
| `SaveFormats.Binary` | `.sav` | Godot's binary Variant encoding. Smaller, exact for doubles, not human-readable. |

Loading detects the file by its extension, trying your preferred format first and then the others, and the most recently modified file wins. Saving in a different format writes the new file and removes the old one.

## Storage

`StorageOptions` controls how the bytes reach disk. Reads detect the mode from the file itself, so you only need to pass a password to read an encrypted slot.

```csharp
var options = new SaveOptions
{
    Storage = new StorageOptions
    {
        Mode = StorageMode.Encrypted,   // Plain, Compressed or Encrypted
        Password = "hunter2",
    },
};
```

Writes are crash-safe: the data goes to a temporary file, is read back and compared (`VerifyAfterWrite`), and only then replaces the real file, with the old one kept as a backup until the swap succeeds. If the game dies mid-save, the next read or listing recovers the last good file.

## Saving nodes

Nodes can be savables too. Derive from a Godot node, mark it `[Savable]`, and implement `ISavable`:

```csharp
[Savable]
public partial class Door : Node3D, ISavable
{
    public string SaveKey => $"door_{Name}";

    [Save] public bool IsOpen;

    public override void _Ready() => AddToGroup(SaveManager.DefaultGroup);
}
```

Then collect and save them together:

```csharp
List<ISavable> savables = SaveManager.CollectSavables(GetTree());     // whole tree, group "savable"
List<ISavable> inLevel = SaveManager.CollectSavables(levelRoot);      // one scene only

SaveManager.Save("slot1", savables);
```

Nodes in the group that don't implement `ISavable` are skipped with a warning. To bring back objects that don't exist in the scene yet (spawned enemies, dropped items), use `TryListKeys` with a prefix and spawn them before calling `Load`.

## Diagnostics

The generator reports problems while you type, not at runtime.

| ID | Severity | Meaning |
| --- | --- | --- |
| `HZN001` | Error | `[Savable]` type must be `partial` |
| `HZN002` | Error | Unsupported `[Save]` member type |
| `HZN003` | Error | Saveable member type needs a public parameterless constructor |
| `HZN004` | Error | Two members use the same storage key |
| `HZN005` | Error | `[Save]` member must be assignable (not static, const, readonly, indexer or `init`) |
| `HZN006` | Error | Unsupported type shape (generic, nested, record, readonly struct) |
| `HZN007` | Error | Inheriting from a saveable type is not supported |
| `HZN008` | Error | `[Save]` used on a type that isn't `[Savable]` |
| `HZN009` | Error | Version must be 1 or greater |
| `HZN010` | Warning | `[Savable]` type has no `[Save]` members |
| `HZN011` | Error | Hozon runtime types not found (generator and library out of sync) |
| `HZN012` | Error | Unsupported dictionary key type |
| `HZN013` | Error | Missing `[Migrate]` for a version step |
| `HZN014` | Error | Duplicate `[Migrate]` for the same version |
| `HZN015` | Error | Migration must be `static void Name(SaveData data)` |
| `HZN016` | Error | `From` must be at least 1 and below the type's version |
| `HZN017` | Error | `__v` is reserved for the save version |
| `HZN018` | Error | `[Migrate]` used on a type that isn't `[Savable]` |
| `HZN019` | Warning | `[Savable]` node doesn't implement `ISavable` |

## Repository layout

```text
Hozon/
├── Hozon/                 # the library (assembly: Saku.Hozon, net8.0)
│   └── src/
│       ├── Attributes/    # [Savable], [Save], [Migrate]
│       ├── Contracts/     # ISaveObject, ISavable
│       ├── Data/          # SaveData, SaveMigration
│       ├── Format/        # ISaveFormat, JSON and binary formats
│       ├── Manager/       # SaveManager, SaveOptions, SaveResult, SlotInfo
│       └── Storage/       # SaveStorage, StorageOptions, SlotName
└── SourceGenerators/      # Roslyn generator (netstandard2.0)
    ├── Analysis/          # type analysis, diagnostics checks
    ├── Diagnostics/       # HZN001-HZN019
    ├── Emit/              # generated source
    └── Models/            # cached, equatable analysis models
```

## License

MIT — see [LICENSE](LICENSE).
