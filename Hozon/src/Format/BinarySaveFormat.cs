using System.IO;
using Godot;

namespace Hozon;

public sealed class BinarySaveFormat : ISaveFormat
{
    public string Extension => ".sav";

    public byte[] Encode(Variant root) => GD.VarToBytes(root);

    public Variant Decode(byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0)
            throw new InvalidDataException("Invalid or empty binary save data.");

        Variant result = GD.BytesToVar(bytes);

        if (result.VariantType == Variant.Type.Nil)
            throw new InvalidDataException("Invalid or empty binary save data.");

        return result;
    }
}
