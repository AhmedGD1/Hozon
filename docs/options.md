# Options

[← Back to README](../README.md)

Pass a `SaveOptions` to any call, or set `SaveManager.Defaults` once at startup.

| Option | Default | Meaning |
| --- | --- | --- |
| `Directory` | `user://saves` | Where slot files live |
| `Format` | `SaveFormats.Json` | How a slot is written |
| `Storage` | plain | Compression / encryption (see [Storage](storage.md)) |
| `Replace` | `false` | Save only: start from an empty slot instead of merging |
| `GameVersion` | none | Save only: stored in the slot's metadata |
| `Metadata` | none | Save only: your own slot data, replaces the slot's custom metadata |
| `LogErrors` | `true` | Print failures with `GD.PushError` |
