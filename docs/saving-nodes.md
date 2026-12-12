# Saving nodes

[← Back to README](../README.md)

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
