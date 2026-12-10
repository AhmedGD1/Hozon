using System.Linq;
using Microsoft.CodeAnalysis;
using Hozon.Generators.Diagnostics;
using Hozon.Generators.Models;

namespace Hozon.Generators.Analysis;

internal static class OrphanChecker
{
    public static DiagnosticData? Check(GeneratorAttributeSyntaxContext context)
    {
        ISymbol member = context.TargetSymbol;
        INamedTypeSymbol? owner = member.ContainingType;
        INamedTypeSymbol? savable = context.SemanticModel.Compilation.GetTypeByMetadataName("Hozon.SavableAttribute");

        if (owner is null || savable is null)
            return null;

        if (TypeClassifier.HasAttribute(owner, savable))
            return null;

        return DiagnosticData.Create(
            SaveDiagnostics.SaveWithoutSavable,
            member.Locations.FirstOrDefault(),
            member.Name,
            owner.Name);
    }
}
