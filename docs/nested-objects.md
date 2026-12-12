# Nested objects

[← Back to README](../README.md)

A saveable type can be used as a `[Save]` member of another saveable type, on its own or inside a collection. Hozon follows the whole tree when saving and loading, so you only hand `SaveManager` the root.

```csharp
[Savable]
public partial class Stats
{
    [Save] public int Strength = 5;
    [Save] public int Agility = 5;
}

[Savable]
public partial class Weapon
{
    [Save] public string Name = "";
    [Save] public Stats Bonus = new();
}

[Savable]
public partial class PlayerData : ISavable
{
    public string SaveKey => "player";

    [Save] public Stats Stats = new();
    [Save] public Weapon Equipped;
    [Save] public List<Weapon> Backpack = [];
    [Save] public Dictionary<string, Stats> Companions = [];
}

SaveManager.Save("slot1", player);   // writes the player, its stats, weapons and companions
```

Only the root needs `ISavable` and a `SaveKey`. A nested type needs nothing more than `[Savable]` (or a hand-written `ISaveObject`) and a public parameterless constructor (structs always qualify).

How it behaves:

- **Stored inline.** Each nested object is written as its own dictionary inside its parent's entry. There are no extra slot entries and no extra keys to manage.
- **Independent versions.** A nested object carries its own `__v` marker, its own `Version` and its own `[Migrate]` methods, which run when that object is read. Bumping `Weapon` to version 3 doesn't touch `PlayerData`'s version, and a `Weapon` stored inside a `List` is migrated item by item.
- **Any depth.** Nesting works recursively, including inside `List<T>`, arrays, `HashSet<T>` and `Dictionary` values, and in nested collections.
- **`null` round-trips.** A `null` member is saved as null and loads back as `null`.
- **Loading builds new objects.** Each nested object is created with its parameterless constructor and assigned to the member, rather than filled in place. References to the old object held elsewhere won't see the loaded data. If a key is missing from the file, the member keeps its current value.
- **Trees only.** Hozon doesn't track references. An object that appears in two places is saved twice and loads back as two separate objects, and a cycle (A holds B holds A) recurses until the stack overflows. Store ids and look the objects up after loading instead.

If you write `OnSerialize` / `OnDeserialize` by hand, `SaveData` has matching helpers:

```csharp
partial void OnSerialize(SaveData data) => data.SetObject("extra", Extra);

partial void OnDeserialize(SaveData data)
{
    if (data.TryGetObject<Stats>("extra", out var extra))
        Extra = extra;
}
```

`SaveData.WriteObject(value)` and `SaveData.ReadObject<T>(raw)` do the same on a raw `Variant`. `SaveData.ReadInto(target, raw)` fills an existing instance in place (migrating it first), for when you can't replace the object.
