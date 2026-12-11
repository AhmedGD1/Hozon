namespace Hozon.Generators.Models;

internal enum NodeKind { Plain, Object, List, Array, Dictionary, Set }

/// <summary>A type as the emitter needs to see it. Plain data with recursive value equality.</summary>
internal sealed record TypeNode(
    NodeKind Kind,
    string TypeName,
    TypeNode? Element = null,
    TypeNode? Key = null);   

internal sealed record MemberModel(string Name, string Key, TypeNode Node);

internal sealed record MigrationModel(int From, string MethodName);

internal sealed record TypeModel(
    string HintName,
    string Namespace,
    string Name,
    string Keyword,
    bool AddsInterface,
    int Version,
    EquatableArray<MemberModel> Members,
    EquatableArray<MigrationModel> Migrations);

internal sealed record AnalysisResult(TypeModel? Model, EquatableArray<DiagnosticData> Diagnostics);
