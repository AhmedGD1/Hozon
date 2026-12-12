# Versioning and migrations

[← Back to README](../README.md)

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
- [Nested objects](nested-objects.md) are versioned and migrated on their own.

`SaveData` helpers for migrations:

| Method | Does |
| --- | --- |
| `Rename(old, new)` | Moves a value to a new key |
| `SetDefault(key, value)` | Sets a value only if the key is missing |
| `Transform<TFrom, TTo>(key, convert)` | Converts a stored value in place |
| `TryGetChild(key, out child)` / `SetChild(key, child)` | Work on a nested object's data |
| `Has`, `Remove`, `Get`, `Set`, `TryGet` | Plain access |

You can also implement `ISaveObject` by hand, calling `SaveMigration.Run(data, SaveVersion, name, step)` from your own `Migrate`.
