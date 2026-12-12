# Defining saveable data

[← Back to README](../README.md)

Put `[Savable]` on a `partial` class or struct and `[Save]` on the fields and properties you want stored. The generator adds the `ISaveObject` interface and its members (`SaveVersion`, `Serialize`, `Deserialize`, `Migrate`) for you. It does not add `ISavable`, which you declare yourself when the type is saved directly (see [`ISaveObject` vs `ISavable`](#isaveobject-vs-isavable)).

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

## `ISaveObject` vs `ISavable`

Hozon has two interfaces, and they do different jobs:

| | `ISaveObject` | `ISavable` |
| --- | --- | --- |
| What it is | The data contract: `SaveVersion`, `Serialize`, `Deserialize`, `Migrate` | `ISaveObject` plus a `SaveKey` |
| Who adds it | The generator, automatically, for every `[Savable]` type | You, by declaring `: ISavable` and writing `SaveKey` |
| Used for | Anything that can be stored, including [nested objects](nested-objects.md) | Top-level objects you pass to `SaveManager.Save` / `Load` |
| Needs a `SaveKey` | No | Yes. It names the object's entry in the slot file |

The rule of thumb: if you hand it to `SaveManager`, it must be an `ISavable`. If it only lives inside another saveable, `[Savable]` alone is enough. One type can be both.

```csharp
[Savable]
public partial class Stats                      // ISaveObject added for you
{
    [Save] public int Strength = 5;
}

[Savable]
public partial class PlayerData : ISavable      // ISavable is yours to add
{
    public string SaveKey => "player";          // the generator never writes this

    [Save] public Stats Stats = new();
}

SaveManager.Save("slot1", player);              // OK
SaveManager.Save("slot1", player.Stats);        // compile error: Stats isn't an ISavable
```

The generator only adds `ISaveObject`. It never adds `ISavable`, because it can't know what key you want. If a type already implements `ISaveObject` by hand, the generator leaves the interface alone.

## Supported member types

| Kind | Types |
| --- | --- |
| Scalars | `bool`, `byte`, `sbyte`, `char`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `string`, any `enum` |
| Godot value types | `Vector2`/`2I`/`3`/`3I`/`4`/`4I`, `Rect2`/`Rect2I`, `Transform2D`/`3D`, `Plane`, `Quaternion`, `Aabb`, `Basis`, `Projection`, `Color`, `StringName`, `NodePath`, `Variant` |
| Godot collections | `Godot.Collections.Array` and `Dictionary` (with Variant-compatible type arguments), packed arrays such as `byte[]`, `int[]`, `float[]`, `Vector2[]` |
| Your own types | Any `[Savable]` type or type implementing `ISaveObject`, with a public parameterless constructor (see [Nested objects](nested-objects.md)) |
| .NET collections | `List<T>`, `T[]`, `HashSet<T>`, `Dictionary<TKey, TValue>` of any supported type. Dictionary keys must be Variant-compatible (string, int, enum or a Godot value type). |

Nested collections work (`List<Dictionary<string, Weapon>>`).

## Limits

`[Savable]` supports non-generic, top-level classes and structs. Records, `readonly` structs, generic types and nested types are rejected, and so is inheriting from another saveable type.
