using System;
using System.IO;
using Godot;
using Godot.Collections;

namespace Hozon;

public sealed class SaveData
{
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

                instance.Deserialize(wrapped);
                return instance;

            default:
                throw new InvalidDataException(
                    $"Expected a dictionary or null for '{ctx}', got Variant type '{raw.VariantType}'.");
        }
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
}
