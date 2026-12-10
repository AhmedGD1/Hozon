using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Hozon.Generators.Analysis;

internal static class TypeClassifier
{
    private static readonly HashSet<string> GodotValueTypes =
    [
        "Vector2", "Vector2I", "Rect2", "Rect2I",
        "Vector3", "Vector3I", "Vector4", "Vector4I",
        "Transform2D", "Transform3D", "Plane", "Quaternion",
        "Aabb", "Basis", "Projection", "Color",
        "StringName", "NodePath", "Rid", "Variant",
    ];

    public static bool Implements(ITypeSymbol type, INamedTypeSymbol @interface)
        => type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, @interface));

    public static bool HasAttribute(ISymbol symbol, INamedTypeSymbol attribute)
        => symbol.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute));

    /// <summary>
    /// True for classes/structs that are [Savable] or already implement ISaveObject.
    /// The [Savable] check matters because the generator's own output (which adds the interface)
    /// is not visible to the compilation we analyze.
    /// </summary>
    public static bool IsSaveObject(ITypeSymbol type, KnownSymbols known)
        => type.TypeKind is TypeKind.Class or TypeKind.Struct
           && (HasAttribute(type, known.SavableAttribute) || Implements(type, known.SaveObject));

    public static bool HasPublicParameterlessConstructor(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol { IsSZArray: true } array)
            return IsPackedElement(array.ElementType);
            
        if (type is not INamedTypeSymbol { IsAbstract: false } named)
            return false;

        if (named.TypeKind == TypeKind.Struct)
            return true;

        return named.InstanceConstructors.Any(c =>
            c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public);
    }

    public static bool IsVariantCompatible(ITypeSymbol type)
    {
        if (type is ITypeParameterSymbol ||
            type.TypeKind is TypeKind.Error or TypeKind.Pointer or TypeKind.FunctionPointer)
            return false;

        if (type.TypeKind == TypeKind.Enum)
            return true;

        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Char:
            case SpecialType.System_Double:
            case SpecialType.System_Single:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_String:
                return true;
        }

        if (type is IArrayTypeSymbol { IsSZArray: true } array)
            return IsPackedElement(array.ElementType);
    
        if (type is not INamedTypeSymbol named)
            return false;

        string ns = named.ContainingNamespace?.ToDisplayString() ?? string.Empty;

        if (ns == "Godot")
            return GodotValueTypes.Contains(named.Name);

        if (ns == "Godot.Collections" && named.Name is "Array" or "Dictionary")
            return named.TypeArguments.All(IsVariantCompatible);

        return false;
    }

    public static bool IsConstructedFrom(INamedTypeSymbol type, string @namespace, string name, int arity)
        => type.Arity == arity
           && type.Name == name
           && type.ContainingNamespace?.ToDisplayString() == @namespace;

    private static bool IsPackedElement(ITypeSymbol element)
    {
        return element.SpecialType switch
        {
            SpecialType.System_Byte or SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_String => true,
            _ => element is INamedTypeSymbol named
                        && named.ContainingNamespace?.ToDisplayString() == "Godot"
                        && named.Name is "Vector2" or "Vector3" or "Vector4" or "Color",
        };
    }
}
