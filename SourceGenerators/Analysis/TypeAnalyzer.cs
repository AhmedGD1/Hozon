using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Hozon.Generators.Diagnostics;
using Hozon.Generators.Models;

namespace Hozon.Generators.Analysis;

internal static class TypeAnalyzer
{
    private const string ReservedKey = "__v";

    public static AnalysisResult Analyze(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        if (context.TargetSymbol is not INamedTypeSymbol type)
            return new AnalysisResult(null, new EquatableArray<DiagnosticData>([]));

        var diagnostics = new List<DiagnosticData>();
        Location typeLocation = type.Locations.FirstOrDefault() ?? Location.None;

        KnownSymbols? known = KnownSymbols.From(context.SemanticModel.Compilation);
        if (known is null)
            return Reject(diagnostics, SaveDiagnostics.RuntimeTypesMissing, typeLocation);

        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
            type.Arity > 0 ||
            type.ContainingType is not null ||
            type.IsRecord ||
            type.IsReadOnly)
        {
            return Reject(diagnostics, SaveDiagnostics.UnsupportedTypeShape, typeLocation, type.Name);
        }

        bool allPartial = type.DeclaringSyntaxReferences
            .Select(r => r.GetSyntax(ct))
            .OfType<TypeDeclarationSyntax>()
            .All(d => d.Modifiers.Any(SyntaxKind.PartialKeyword));

        if (!allPartial)
            return Reject(diagnostics, SaveDiagnostics.MustBePartial, typeLocation, type.Name);

        for (INamedTypeSymbol? baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (TypeClassifier.IsSaveObject(baseType, known))
                return Reject(diagnostics, SaveDiagnostics.InheritanceNotSupported, typeLocation, type.Name, baseType.Name);
        }

        if (IsGodotObject(type) && !TypeClassifier.Implements(type, known.Savable))
            diagnostics.Add(DiagnosticData.Create(SaveDiagnostics.NodeNotSavable, typeLocation, type.Name));

        int version = ReadNamedInt(context.Attributes[0], "Version", fallback: 1);

        if (version < 1)
            return Reject(diagnostics, SaveDiagnostics.InvalidVersion, typeLocation, type.Name, version.ToString());

        var members = AnalyzeMembers(type, known, diagnostics);
        var migrations = AnalyzeMigrations(type, known, version, typeLocation, diagnostics);

        var seenKeys = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (var (model, location) in members)
        {
            if (!seenKeys.Add(model.Key))
                diagnostics.Add(DiagnosticData.Create(SaveDiagnostics.DuplicateKey, location, model.Name, type.Name, model.Key));
        }

        if (members.Count == 0 && diagnostics.Count == 0)
            diagnostics.Add(DiagnosticData.Create(SaveDiagnostics.NoSaveMembers, typeLocation, type.Name));

        string ns = type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString();

        var result = new TypeModel(
            HintName: ns.Length == 0 ? $"{type.Name}.Save.g.cs" : $"{ns}.{type.Name}.Save.g.cs",
            Namespace: ns,
            Name: type.Name,
            Keyword: type.TypeKind == TypeKind.Struct ? "struct" : "class",
            AddsInterface: !TypeClassifier.Implements(type, known.SaveObject),
            Version: version,
            Members: new EquatableArray<MemberModel>([.. members.Select(m => m.Model)]),
            Migrations: new EquatableArray<MigrationModel>([.. migrations]));

        return new AnalysisResult(result, new EquatableArray<DiagnosticData>([.. diagnostics]));
    }

    private static List<(MemberModel Model, Location Location)> AnalyzeMembers(
        INamedTypeSymbol type, KnownSymbols known, List<DiagnosticData> diagnostics)
    {
        var members = new List<(MemberModel Model, Location Location)>();

        foreach (ISymbol member in type.GetMembers())
        {
            AttributeData? save = member.GetAttributes().FirstOrDefault(a =>
                SymbolEqualityComparer.Default.Equals(a.AttributeClass, known.SaveAttribute));

            if (save is null)
                continue;

            ITypeSymbol? memberType = member switch
            {
                IFieldSymbol field => field.Type,
                IPropertySymbol property => property.Type,
                _ => null,
            };

            if (memberType is null)
                continue;

            Location location = member.Locations.FirstOrDefault() ?? Location.None;

            if (!IsAssignableInstanceMember(member))
            {
                diagnostics.Add(DiagnosticData.Create(SaveDiagnostics.InvalidMember, location, member.Name, type.Name));
                continue;
            }

            string key = ResolveKey(save, member.Name);

            if (key == ReservedKey)
            {
                diagnostics.Add(DiagnosticData.Create(SaveDiagnostics.ReservedKey, location, member.Name, type.Name));
                continue;
            }

            NodeResult node = NodeBuilder.Build(memberType, known);

            if (node.Node is null)
            {
                diagnostics.Add(Describe(node, member, type, location));
                continue;
            }

            members.Add((new MemberModel(member.Name, key, node.Node), location));
        }

        return members;
    }

    private static List<MigrationModel> AnalyzeMigrations(
        INamedTypeSymbol type, KnownSymbols known, int version, Location typeLocation, List<DiagnosticData> diagnostics)
    {
        var migrations = new List<MigrationModel>();
        var seen = new HashSet<int>();

        foreach (IMethodSymbol method in type.GetMembers().OfType<IMethodSymbol>())
        {
            AttributeData? attribute = method.GetAttributes().FirstOrDefault(a =>
                SymbolEqualityComparer.Default.Equals(a.AttributeClass, known.MigrateAttribute));

            if (attribute is null)
                continue;

            Location location = method.Locations.FirstOrDefault() ?? Location.None;

            if (!HasMigrationSignature(method, known))
            {
                diagnostics.Add(DiagnosticData.Create(SaveDiagnostics.InvalidMigrationSignature, location, method.Name));
                continue;
            }

            int from = ReadNamedInt(attribute, "From", fallback: 0);

            if (from < 1 || from >= version)
            {
                diagnostics.Add(DiagnosticData.Create(
                    SaveDiagnostics.InvalidMigrationRange, location, method.Name, from.ToString(), version.ToString()));
                continue;
            }

            if (!seen.Add(from))
            {
                diagnostics.Add(DiagnosticData.Create(
                    SaveDiagnostics.DuplicateMigration, location, type.Name, from.ToString()));
                continue;
            }

            migrations.Add(new MigrationModel(from, method.Name));
        }

        for (int n = 1; n < version; n++)
        {
            if (!seen.Contains(n))
            {
                diagnostics.Add(DiagnosticData.Create(
                    SaveDiagnostics.MissingMigration, typeLocation,
                    type.Name, version.ToString(), n.ToString(), (n + 1).ToString()));
            }
        }

        migrations.Sort((a, b) => a.From.CompareTo(b.From));
        return migrations;
    }

    private static bool HasMigrationSignature(IMethodSymbol method, KnownSymbols known)
        => method.IsStatic
           && method.ReturnsVoid
           && !method.IsGenericMethod
           && method.Parameters.Length == 1
           && method.Parameters[0].RefKind == RefKind.None
           && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, known.SaveData);

    private static bool IsAssignableInstanceMember(ISymbol member) => member switch
    {
        IFieldSymbol f => !f.IsStatic && !f.IsConst && !f.IsReadOnly,
        IPropertySymbol p => !p.IsStatic && !p.IsIndexer && p.GetMethod is not null && p.SetMethod is { IsInitOnly: false },
        _ => false,
    };

    private static string ResolveKey(AttributeData save, string memberName)
    {
        if (save.ConstructorArguments.Length == 1 &&
            save.ConstructorArguments[0].Value is string explicitKey &&
            explicitKey.Length > 0)
        {
            return explicitKey;
        }

        return memberName;
    }

    private static int ReadNamedInt(AttributeData attribute, string name, int fallback)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && argument.Value.Value is int value)
                return value;
        }

        return fallback;
    }

    private static DiagnosticData Describe(NodeResult failure, ISymbol member, INamedTypeSymbol owner, Location location)
    {
        ITypeSymbol offender = failure.Offender!;

        return failure.Failure switch
        {
            FailureKind.MissingConstructor =>
                DiagnosticData.Create(SaveDiagnostics.MissingParameterlessCtor, location, offender.Name, member.Name),

            FailureKind.UnsupportedKey =>
                DiagnosticData.Create(SaveDiagnostics.UnsupportedDictionaryKey, location, member.Name, owner.Name, offender.ToDisplayString()),

            _ =>
                DiagnosticData.Create(SaveDiagnostics.UnsupportedMemberType, location, member.Name, owner.Name, offender.ToDisplayString()),
        };
    }

    private static AnalysisResult Reject(
        List<DiagnosticData> diagnostics, DiagnosticDescriptor descriptor, Location location, params string[] args)
    {
        diagnostics.Add(DiagnosticData.Create(descriptor, location, args));
        return new AnalysisResult(null, new EquatableArray<DiagnosticData>([.. diagnostics]));
    }

    private static bool IsGodotObject(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? b = type.BaseType; b is not null; b = b.BaseType)
        {
            if (b.Name == "GodotObject" && b.ContainingNamespace?.ToDisplayString() == "Godot")
                return true;
        }
    
        return false;
    }
}
