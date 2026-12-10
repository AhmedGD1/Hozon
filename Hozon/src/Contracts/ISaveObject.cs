namespace Hozon;

public interface ISaveObject
{
    int SaveVersion { get; }

    void Serialize(SaveData data);
    
    void Deserialize(SaveData data);
    
    void Migrate(SaveData data);
}
