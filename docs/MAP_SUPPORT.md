# Map support

The portable wizard offers a download from [AzurPromiliaData](https://github.com/X-Zero-L/AzurPromiliaData) or import from a local directory. Each WebP is checked against its SHA-256 filename. A complete set of 64 tiles provides terrain for each supported outdoor scene, Sprout Valley and Fleece City. Other scenes use the available projection and landmarks.

For source runs, place the `map_textures` folder under `assets/local/AzurPromiliaData/apc` or set `asset_root` in `config/paths.json` to its parent directory. Run `python tools/map_server.py` from the repository root to open [the local viewer](http://127.0.0.1:8770/map.html).

[Map metadata](mapdata/maps.json) contains projections and waypoints from [AzurLua-KIBO](https://github.com/ZhuiLanMin/AzurLua-KIBO), plus relative paths to tiles and icons. The source viewer and portable build use the same index. Keep image files outside Git.

**Auto-follow player map** selects the scene reported by the heartbeat. The viewer plots X and Z, with Y as elevation. A Kibo ID identifies a world marker. [Species mapping](KIBO_SPECIES_MAPPING.md) remains unresolved.

The map stores `daily-kibos.json` beside the runtime snapshots while the browser polls the server. The current implementation uses a 04:00 JST cutoff. A marker stays visible if its tip disappears. After the player has come within 20 m and the tip has been absent for at least three seconds, the viewer can flag it as **Possibly caught**. A returning tip clears the flag.
