using System;
using System.Collections.Generic;
using Godot;

namespace Hozon;

public static partial class SaveManager
{
    /// <summary>The group name CollectSavables looks for by default.</summary>
    public const string DefaultGroup = "savable";

    /// <summary>Every node in the group (default "savable") that implements ISavable, across the whole tree.</summary>
    public static List<ISavable> CollectSavables(SceneTree tree, string group = DefaultGroup)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var result = new List<ISavable>();

        foreach (Node node in tree.GetNodesInGroup(group))
        {
            if (node is ISavable savable)
                result.Add(savable);
            else
                GD.PushWarning($"[Hozon] Node '{node.GetPath()}' is in group '{group}' but does not implement ISavable.");
        }

        return result;
    }

    /// <summary>The same, but only for <paramref name="root"/> and its descendants (for example one scene).</summary>
    public static List<ISavable> CollectSavables(Node root, string group = DefaultGroup)
    {
        ArgumentNullException.ThrowIfNull(root);

        SceneTree tree = root.GetTree()
            ?? throw new InvalidOperationException("The node is not in the scene tree.");

        List<ISavable> all = CollectSavables(tree, group);

        all.RemoveAll(savable => savable is not Node node || (node != root && !root.IsAncestorOf(node)));

        return all;
    }
}
