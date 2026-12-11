using System;
using System.IO;
using Godot;
using Godot.Collections;

namespace Hozon;

public sealed class SaveData
{
    public const string VersionKey = "__v";

    public int Version
    {
        get => Values.TryGetValue(VersionKey, out var raw) ? raw.As<int>() : 1;
        set
        {
            if (value <= 1)
                Values.Remove(VersionKey);
            else
                Values[VersionKey] = Variant.From(value);
        }
    }
    
    public Dictionary<string, Variant> Values { get; }

    public SaveData() => Values = [];

    public SaveData(Dictionary<string, Variant> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Values = values;
    }

    public int Count => Values.Count;

    public bool Has(string key) => Values.ContainsKey(key);
    public bool Remove(string key) => Values.Remove(key);

    public void Set<[MustBeVariant] T>(string key, T value)
    {
        Values[key] = Variant.From(value);
    }

    public T Get<[MustBeVariant] T>(string key, T fallback = default)
    {
        return Values.TryGetValue(key, out var v) ? v.As<T>() : fallback;
    }

    public bool TryGet<[MustBeVariant] T>(string key, out T value)
    {
        if (Values.TryGetValue(key, out var v))
        {
            value = v.As<T>();
            return true;
        }

        value = default;
        return false;
    }

    public void SetVariant(string key, Variant value) => Values[key] = value;
    
    public bool TryGetVariant(string key, out Variant value) => Values.TryGetValue(key, out value);
        
    #region Nested ISaveObject Values
    
    public void SetObject<T>(string key, T value) where T : ISaveObject
        => Values[key] = WriteObject(value);
    
    public static Variant WriteObject<T>(T value) where T : ISaveObject
    {
        if (value is null)
            return default;
    
        var child = new SaveData();
        value.Serialize(child);
        child.Version = value.SaveVersion;
    
        return Variant.From(child.Values);
    }

    public bool TryGetObject<T>(string key, out T value) where T : ISaveObject, new()
    {
        if (!Values.TryGetValue(key, out var raw))
        {
            value = default;
            return false;
        }

        value = ReadObject<T>(raw, key);
        return true;
    }

    public static T ReadObject<T>(Variant raw, string ctx = null) where T : ISaveObject, new()
    {
        switch (raw.VariantType)
        {
            case Variant.Type.Nil:
                return default;

            case Variant.Type.Dictionary:
                var instance = new T();
                var wrapped = new SaveData(raw.AsGodotDictionary<string, Variant>());

                instance.Migrate(wrapped);
                instance.Deserialize(wrapped);
                return instance;

            default:
                throw new InvalidDataException(
                    $"Expected a dictionary or null for '{ctx}', got Variant type '{raw.VariantType}'.");
        }
    }

    public static void ReadInto<T>(T target, Variant raw) where T : class, ISaveObject
    {
        Expect(raw, Variant.Type.Dictionary);
    
        var wrapped = new SaveData(raw.AsGodotDictionary<string, Variant>());
    
        target.Migrate(wrapped);
        target.Deserialize(wrapped);
    }

    #endregion
    
    public static Variant WriteCollection<T>(
        System.Collections.Generic.IEnumerable<T> items, Func<T, Variant> write)
    {
        if (items is null)
            return default;
    
        var array = new Godot.Collections.Array();
    
        foreach (T item in items)
            array.Add(write(item));
    
        return Variant.From(array);
    }

    public static System.Collections.Generic.List<T> ReadList<T>(Variant raw, Func<Variant, T> read)
    {
        if (raw.VariantType == Variant.Type.Nil)
            return null;

        Expect(raw, Variant.Type.Array);

        var source = raw.AsGodotArray();
        var list = new System.Collections.Generic.List<T>(source.Count);

        foreach (Variant item in source)
            list.Add(read(item));

        return list;
    }

    public static System.Collections.Generic.HashSet<T> ReadHashSet<T>(Variant raw, Func<Variant, T> read)
    {
        var list = ReadList(raw, read);
    
        return list is null ? null : [.. list];
    }
    
    public static T[] ReadArray<T>(Variant raw, Func<Variant, T> read)
        => ReadList(raw, read)?.ToArray();
    
    public static Variant WriteDictionary<TKey, TValue>(
        System.Collections.Generic.IDictionary<TKey, TValue> dictionary,
        Func<TKey, Variant> writeKey,
        Func<TValue, Variant> writeValue)
    {
        if (dictionary is null)
            return default;
    
        var result = new Godot.Collections.Dictionary();
    
        foreach (var pair in dictionary)
            result[writeKey(pair.Key)] = writeValue(pair.Value);
    
        return Variant.From(result);
    }
    
    public static System.Collections.Generic.Dictionary<TKey, TValue> ReadDictionary<TKey, TValue>(
        Variant raw, Func<Variant, TKey> readKey, Func<Variant, TValue> readValue)
    {
        if (raw.VariantType == Variant.Type.Nil)
            return null;
    
        Expect(raw, Variant.Type.Dictionary);
    
        var source = raw.AsGodotDictionary();
        var result = new System.Collections.Generic.Dictionary<TKey, TValue>(source.Count);
    
        foreach (var pair in source)
            result[readKey(pair.Key)] = readValue(pair.Value);
    
        return result;
    }

    private static void Expect(Variant raw, Variant.Type expected)
    {
        if (raw.VariantType != expected)
            throw new InvalidDataException(
                $"Expected Variant type '{expected}', got '{raw.VariantType}'.");
    }

    #region Migration Helpers
    
    public bool Rename(string oldKey, string newKey)
    {
        if (!Values.TryGetValue(oldKey, out var raw))
            return false;
    
        Values.Remove(oldKey);
        Values[newKey] = raw;
        return true;
    }
    
    public void SetDefault<[MustBeVariant] T>(string key, T value)
    {
        if (!Values.ContainsKey(key))
            Values[key] = Variant.From(value);
    }
    
    public bool Transform<[MustBeVariant] TFrom, [MustBeVariant] TTo>(string key, Func<TFrom, TTo> convert)
    {
        if (!Values.TryGetValue(key, out var raw))
            return false;
    
        Values[key] = Variant.From(convert(raw.As<TFrom>()));
        return true;
    }
    
    public bool TryGetChild(string key, out SaveData child)
    {
        if (Values.TryGetValue(key, out var raw) && raw.VariantType == Variant.Type.Dictionary)
        {
            child = new SaveData(raw.AsGodotDictionary<string, Variant>());
            return true;
        }
    
        child = null;
        return false;
    }
    
    public void SetChild(string key, SaveData child) => Values[key] = Variant.From(child.Values);
    
    #endregion
}
