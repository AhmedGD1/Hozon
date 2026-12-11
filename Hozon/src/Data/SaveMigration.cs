using System;
using System.IO;

namespace Hozon;

/// <summary>The migration driver. Generated Migrate methods call this; so can hand-written ones.</summary>
public static partial class SaveMigration
{
    /// <summary>
    /// Upgrades <paramref name="data"/> in place from its stored version up to <paramref name="target"/>.
    /// <paramref name="step"/> performs ONE upgrade, from version <c>from</c> to <c>from + 1</c>,
    /// and returns false if it has no migration for <c>from</c>.
    /// </summary>
    public static void Run(SaveData data, int target, string typeName, Func<SaveData, int, bool> step)
    {
        int version = data.Version;

        if (version < 1)
            throw new InvalidDataException(
                $"'{typeName}' data has an invalid version ({version}).");

        if (version > target)
            throw new NewerVersionException(
                $"'{typeName}' data was saved by a newer build (data version {version}, this build understands up to {target}).");

        while (version < target)
        {
            if (!step(data, version))
                throw new InvalidDataException(
                    $"'{typeName}' has no migration from version {version} to {version + 1}.");

            version++;
            data.Version = version;
        }
    }
}
