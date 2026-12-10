using Godot;

namespace Hozon;

public interface ISaveFormat
{
    string Extension { get; }

    byte[] Encode(Variant root);

    Variant Decode(byte[] bytes);
}
