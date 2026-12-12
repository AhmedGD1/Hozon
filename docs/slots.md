# Slots

[← Back to README](../README.md)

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
