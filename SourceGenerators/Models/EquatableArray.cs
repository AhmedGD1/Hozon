using System;
using System.Collections;
using System.Collections.Generic;

namespace Hozon.Generators.Models;

internal readonly struct EquatableArray<T>(T[] items) : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
{
    private readonly T[]? items = items;

    public int Count => items?.Length ?? 0;

    public T this[int index] => (items ?? [])[index];

    public bool Equals(EquatableArray<T> other)
    {
        T[] a = items ?? [];
        T[] b = other.items ?? [];

        if (a.Length != b.Length)
            return false;

        var comparer = EqualityComparer<T>.Default;

        for (int i = 0; i < a.Length; i++)
        {
            if (!comparer.Equals(a[i], b[i]))
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var comparer = EqualityComparer<T>.Default;
        int hash = 17;

        foreach (T item in items ?? [])
            hash = unchecked(hash * 31 + (item is null ? 0 : comparer.GetHashCode(item)));

        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(items ?? Array.Empty<T>())).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
