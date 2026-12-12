# Diagnostics

[← Back to README](../README.md)

The generator reports problems while you type, not at runtime. Each message has an ID, `HZN001` to `HZN019`, and says what to fix.

| ID | Severity | Meaning |
| --- | --- | --- |
| `HZN001` | Error | `[Savable]` type must be `partial` |
| `HZN002` | Error | Unsupported `[Save]` member type (see [Supported member types](defining-saveable-data.md#supported-member-types)) |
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
