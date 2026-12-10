namespace Hozon;

public interface ISaveObject
{
    void Serialize(SaveData data);
    void Deserialize(SaveData data);
}
