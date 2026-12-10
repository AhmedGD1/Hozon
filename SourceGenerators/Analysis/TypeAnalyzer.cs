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
    private static readonly AnalysisResult Nothing =
        new(null, new EquatableArray<DiagnosticData>([]));

    public static AnalysisResult Analyze(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        if (context.TargetSymbol is not INamedTypeSymbol type)
            return Nothing;

        KnownSymbols? known = KnownSymbols.From(context.SemanticModel.Compilation);
        if (known is null)
        {
            Location where = context.TargetSymbol.Locations.FirstOrDefault() ?? Location.None;
            return Reject([], SaveDiagnostics.RuntimeTypesMissing, where);
        }

        var diagnostics = new List<DiagnosticData>();
        Location typeLocation = type.Locations.FirstOrDefault() ?? Location.None;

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

        bool isRoot = TypeClassifier.Implements(type, known.Savable);
        bool implementsSaveObject = TypeClassifier.Implements(type, known.SaveObject);

        int version = 1;
        foreach (var argument in context.Attributes[0].NamedArguments)
        {
            if (argument.Key == "Version" && argument.Value.Value is int v)
                version = v;
        }

        if (isRoot && version < 1)
            return Reject(diagnostics, SaveDiagnostics.InvalidVersion, typeLocation, type.Name, version.ToString());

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
            NodeResult node = NodeBuilder.Build(memberType, known);
            
            if (node.Node is null)
            {
                diagnostics.Add(Describe(node, member, type, location));
                continue;
            }
            
            members.Add((new MemberModel(member.Name, key, node.Node), location));
        }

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
            IsRoot: isRoot,
            AddsInterface: !implementsSaveObject,
            Version: version,
            Members: new EquatableArray<MemberModel>([.. members.Select(m => m.Model)]));

        return new AnalysisResult(result, new EquatableArray<DiagnosticData>([.. diagnostics]));
    }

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

    private static AnalysisResult Reject(List<DiagnosticData> diagnostics, DiagnosticDescriptor descriptor, Location location, params string[] args)
    {
        diagnostics.Add(DiagnosticData.Create(descriptor, location, args));
        return new AnalysisResult(null, new EquatableArray<DiagnosticData>([.. diagnostics]));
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
}
