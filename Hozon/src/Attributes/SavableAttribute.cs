using System;

namespace Hozon;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class SavableAttribute : Attribute
{
    public int Version { get; set; } = 1;
}
