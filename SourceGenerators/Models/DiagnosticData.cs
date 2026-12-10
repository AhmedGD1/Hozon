using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Hozon.Generators.Models;

internal sealed record LocationData(string FilePath, TextSpan TextSpan, LinePositionSpan LineSpan)
{
    public static LocationData? From(Location? location)
    {
        if (location is null || location.SourceTree is null)
            return null;

        return new LocationData(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
    }

    public Location ToLocation() => Location.Create(FilePath, TextSpan, LineSpan);
}

internal sealed record DiagnosticData(
    DiagnosticDescriptor Descriptor,
    LocationData? Position,
    EquatableArray<string> Args)
{
    public static DiagnosticData Create(DiagnosticDescriptor descriptor, Location? location, params string[] args)
        => new(descriptor, LocationData.From(location), new EquatableArray<string>(args));

    public Diagnostic ToDiagnostic()
    {
        var args = new object?[Args.Count];

        for (int i = 0; i < args.Length; i++)
            args[i] = Args[i];

        return Diagnostic.Create(Descriptor, Position?.ToLocation() ?? Location.None, args);
    }
}
