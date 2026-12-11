using System;

namespace Hozon;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class SaveAttribute : Attribute
{
    public string Key { get; }

    public SaveAttribute() { }
    public SaveAttribute(string key) => Key = key;
}
