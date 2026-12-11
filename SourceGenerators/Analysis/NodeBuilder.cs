using Microsoft.CodeAnalysis;
using Hozon.Generators.Models;

namespace Hozon.Generators.Analysis;

internal enum FailureKind { None, Unsupported, MissingConstructor, UnsupportedKey }

/// <summary>Either a node, or the reason there isn't one plus the exact type to blame.</summary>
internal readonly record struct NodeResult(TypeNode? Node, FailureKind Failure, ITypeSymbol? Offender)
{
    public static NodeResult Ok(TypeNode node) => new(node, FailureKind.None, null);
    public static NodeResult Fail(FailureKind kind, ITypeSymbol offender) => new(null, kind, offender);
}

internal static class NodeBuilder
{
    public static NodeResult Build(ITypeSymbol type, KnownSymbols known)
    {
        string name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        if (TypeClassifier.IsSaveObject(type, known))
        {
            return TypeClassifier.HasPublicParameterlessConstructor(type)
                ? NodeResult.Ok(new TypeNode(NodeKind.Object, name))
                : NodeResult.Fail(FailureKind.MissingConstructor, type);
        }

        if (TypeClassifier.IsVariantCompatible(type))
            return NodeResult.Ok(new TypeNode(NodeKind.Plain, name));

        if (type is IArrayTypeSymbol { IsSZArray: true } array)
            return Wrap(NodeKind.Array, name, Build(array.ElementType, known));

        if (type is INamedTypeSymbol { IsGenericType: true } named)
        {
            if (TypeClassifier.IsConstructedFrom(named, "System.Collections.Generic", "List", 1))
                return Wrap(NodeKind.List, name, Build(named.TypeArguments[0], known));

            if (TypeClassifier.IsConstructedFrom(named, "System.Collections.Generic", "HashSet", 1))
                return Wrap(NodeKind.Set, name, Build(named.TypeArguments[0], known));

            if (TypeClassifier.IsConstructedFrom(named, "System.Collections.Generic", "Dictionary", 2))
                return BuildDictionary(named, name, known);
        }

        return NodeResult.Fail(FailureKind.Unsupported, type);
    }

    private static NodeResult BuildDictionary(INamedTypeSymbol type, string name, KnownSymbols known)
    {
        ITypeSymbol keyType = type.TypeArguments[0];

        if (!TypeClassifier.IsVariantCompatible(keyType))
            return NodeResult.Fail(FailureKind.UnsupportedKey, keyType);

        NodeResult value = Build(type.TypeArguments[1], known);

        if (value.Node is null)
            return value;

        var key = new TypeNode(NodeKind.Plain, keyType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));

        return NodeResult.Ok(new TypeNode(NodeKind.Dictionary, name, Element: value.Node, Key: key));
    }

    /// <summary>Wraps a successful element result in a collection node; passes a failure straight through.</summary>
    private static NodeResult Wrap(NodeKind kind, string name, NodeResult element)
        => element.Node is null
            ? element
            : NodeResult.Ok(new TypeNode(kind, name, element.Node));
}
