namespace Hozon;

public interface ISavable : ISaveObject
{
    string SaveKey { get; }
}
