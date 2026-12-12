# Saving and loading

[← Back to README](../README.md)

`SaveManager` saves and loads `ISavable` objects, the top-level objects of a slot. Each one is stored under its `SaveKey`, and anything nested inside it is saved along with it (see [Nested objects](nested-objects.md)). Pass a single savable or a collection. To make a type usable here, declare `ISavable` on it yourself (see [`ISaveObject` vs `ISavable`](defining-saveable-data.md#isaveobject-vs-isavable)).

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

## SaveResult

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
