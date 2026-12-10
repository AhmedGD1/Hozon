using System.IO;
using System.Text;
using Godot;

namespace Hozon;

public sealed class JsonSaveFormat(string indent = "\t") : ISaveFormat
{
    public string Extension => ".json";

    /// <summary>Indent string for pretty printing. Empty means compact.</summary>
    public string Indent { get; } = indent ?? string.Empty;

    public byte[] Encode(Variant root)
    {
        Variant tagged = Json.FromNative(root, fullObjects: false);
        string text = Json.Stringify(tagged, Indent, sortKeys: true, fullPrecision: true);

        return Encoding.UTF8.GetBytes(text);
    }

    public Variant Decode(byte[] bytes)
    {
        string text = Encoding.UTF8.GetString(bytes);

        if (text.Length > 0 && text[0] == '\uFEFF')
            text = text[1..];

        using var json = new Json();

        Error error = json.Parse(text);

        if (error != Error.Ok)
            throw new InvalidDataException(
                $"Invalid JSON at line {json.GetErrorLine()}: {json.GetErrorMessage()}");

        return Json.ToNative(json.Data, allowObjects: false);
    }
}
