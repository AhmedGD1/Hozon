using System;

namespace Hozon;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public class SaveAttribute : Attribute
{
    public string Key { get; }

    public SaveAttribute() { }
    public SaveAttribute(string key) => Key = key;
}
