using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Hozon.Generators.Analysis;
using Hozon.Generators.Diagnostics;
using Hozon.Generators.Emit;

namespace Hozon.Generators;

[Generator]
public sealed class SaveGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Hozon.SavableAttribute",
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, ct) => TypeAnalyzer.Analyze(ctx, ct))
            .WithTrackingName("SavableTypes");

        context.RegisterSourceOutput(types, static (spc, result) =>
        {
            foreach (var diagnostic in result.Diagnostics)
                spc.ReportDiagnostic(diagnostic.ToDiagnostic());

            if (result.Model is { } model)
                spc.AddSource(model.HintName, SourceEmitter.Emit(model));
        });

        var orphanMembers = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Hozon.SaveAttribute",
                predicate: static (node, _) => node is VariableDeclaratorSyntax or PropertyDeclarationSyntax,
                transform: static (ctx, _) => OrphanChecker.Check(ctx, SaveDiagnostics.SaveWithoutSavable))
            .Where(static d => d is not null)
            .Select(static (d, _) => d!);

        context.RegisterSourceOutput(orphanMembers, static (spc, diagnostic) =>
            spc.ReportDiagnostic(diagnostic.ToDiagnostic()));

        var orphanMigrations = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Hozon.MigrateAttribute",
                predicate: static (node, _) => node is MethodDeclarationSyntax,
                transform: static (ctx, _) => OrphanChecker.Check(ctx, SaveDiagnostics.MigrateWithoutSavable))
            .Where(static d => d is not null)
            .Select(static (d, _) => d!);

        context.RegisterSourceOutput(orphanMigrations, static (spc, diagnostic) =>
            spc.ReportDiagnostic(diagnostic.ToDiagnostic()));
    }
}
