# Local reference snapshots

These directories are kept inside this repository for source inspection and data regeneration. The application does not load or execute code from them at runtime.

- `AzurLua-KIBO/` is a local source snapshot of [ZhuiLanMin/AzurLua-KIBO](https://github.com/ZhuiLanMin/AzurLua-KIBO), used for map projection metadata and reconnaissance. Generated top-level `build/` and `dist/` folders were excluded.
- `AzurLua-English/` is the earlier local manager/source reference. The new manager under `manager/simple-manager/` does not depend on it.

The installed AzurLua runtime at `D:\AzurLuaModLoader` is separate from this repository because it is an active game installation, not a source dependency.
