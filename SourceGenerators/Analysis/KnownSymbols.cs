using Microsoft.CodeAnalysis;

namespace Hozon.Generators.Analysis;

internal sealed record KnownSymbols(
    INamedTypeSymbol SaveObject,
    INamedTypeSymbol Savable,
    INamedTypeSymbol SavableAttribute,
    INamedTypeSymbol SaveAttribute,
    INamedTypeSymbol MigrateAttribute,
    INamedTypeSymbol SaveData)
{
    public static KnownSymbols? From(Compilation compilation)
    {
        var saveObject = compilation.GetTypeByMetadataName("Hozon.ISaveObject");
        var savable = compilation.GetTypeByMetadataName("Hozon.ISavable");
        var savableAttribute = compilation.GetTypeByMetadataName("Hozon.SavableAttribute");
        var saveAttribute = compilation.GetTypeByMetadataName("Hozon.SaveAttribute");
        var migrateAttribute = compilation.GetTypeByMetadataName("Hozon.MigrateAttribute");
        var saveData = compilation.GetTypeByMetadataName("Hozon.SaveData");

        if (saveObject is null || savable is null || savableAttribute is null ||
            saveAttribute is null || migrateAttribute is null || saveData is null)
            return null;

        return new KnownSymbols(saveObject, savable, savableAttribute, saveAttribute, migrateAttribute, saveData);
    }
}
