using System.IO;
using Godot;

namespace Hozon;

/// <summary>A storage failure, with the file path and Godot's error code.</summary>
public sealed class SaveStorageException(string message, string path, Error error) : IOException($"{message} ({error}, '{path}')")
{
    public string Path { get; } = path;
    public Error Error { get; } = error;
}
