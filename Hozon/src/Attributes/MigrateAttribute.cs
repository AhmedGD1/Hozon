using System;

namespace Hozon;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class MigrateAttribute : Attribute
{
    public int From { get; set; }
}
