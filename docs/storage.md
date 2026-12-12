# Storage

[← Back to README](../README.md)

`StorageOptions` controls how the bytes reach disk. Reads detect the mode from the file itself, so you only need to pass a password to read an encrypted slot.

```csharp
var options = new SaveOptions
{
    Storage = new StorageOptions
    {
        Mode = StorageMode.Encrypted,   // Plain, Compressed or Encrypted
        Password = "hunter2",
    },
};
```

Writes are crash-safe: the data goes to a temporary file, is read back and compared (`VerifyAfterWrite`), and only then replaces the real file, with the old one kept as a backup until the swap succeeds. If the game dies mid-save, the next read or listing recovers the last good file.
