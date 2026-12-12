# Formats

[← Back to README](../README.md)

| Format | Extension | Notes |
| --- | --- | --- |
| `SaveFormats.Json` | `.json` | Godot's tagged JSON. Readable and diff-friendly. The default. Doubles are stored at limited precision. |
| `SaveFormats.Binary` | `.sav` | Godot's binary Variant encoding. Smaller, exact for doubles, not human-readable. |

Loading detects the file by its extension, trying your preferred format first and then the others, and the most recently modified file wins. Saving in a different format writes the new file and removes the old one.
