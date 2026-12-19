# Local map support

## What the viewer does

The detector writes the active `scene_id` as `#map=<id>` in `heartbeat.txt` when the runtime exposes it. The local page uses that scene ID to choose a map, then projects live world `X/Z` coordinates onto the map. `Y` remains elevation.

The **Auto-follow player map** control is enabled by default and follows the current heartbeat scene. Turn it off to keep the selected map while moving between scenes; manual map selection remains available. The preference is saved in this browser.

Scene lookup follows the public AzurLua-KIBO implementation: `AzurWorld.<areaManager>k__BackingField` -> `curAreaState` -> `_sceneId`. The access is guarded by `pcall`; when unavailable, the page reports an unknown scene instead of guessing. [Upstream source](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/kibo.hudrange-0.5.29/main.lua#L690-L704).

## Map sources

- The local AzurLua-KIBO map bundle supplies projection metadata and waypoint anchors for scenes 100, 101, 200, and 701. The projection formula is documented in [its map data generator](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/tools/mapdata.py).
- The public [AzurPromiliaData dataset](https://github.com/X-Zero-L/AzurPromiliaData) provides an `apc/map_textures.json` index with tile paths, dimensions, rows, columns, and area IDs. Its README describes map coordinates as world metres, X east and Z north. This project uses those files only as local assets and does not include them in releases/source control.
- The public [Ennead map](https://promilia.ennead.cc/map) describes Sprout Valley and Fleece City layers, Kibo habitats, and spawn points. The accessible page does not document a world-coordinate export/API, so its spawn pins are not used to place live detector coordinates.
- The local player position follows the read path used by AzurLua-KIBO: `AzurWorld.<playerMgr>k__BackingField` -> `<myPlayerUnit>k__BackingField` -> `<playerData>k__BackingField` -> `mapData.m_PlayerPosition`. [Upstream code](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/kibo.hudrange-0.5.29/main.lua#L391-L395) and [player state contract](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/docs/CONTRACT.md#5-playertxt-player-position--camera-heading-0519).

The inspected tile index has 64 tiles at 1024x1024 each for area IDs 100000 (Sprout Valley), 101000 (Fleece City), and 701001 (Homestead). This working copy has the two outdoor sets (scenes 100 and 101) in the ignored `assets/local/` folder. Scenes 200 and 701 currently have no local terrain tiles. Projection-to-art alignment still needs visual confirmation in the running game.

Waypoint icon lookup was verified by joining the map bundle's waypoint IDs to `world_markers.json` / `world_bosses.json`; teleport and boss IDs matched, including exact boss positions. The corresponding icon paths resolve through `map_textures.json`; 39 of the 44 imported waypoints currently have local icon files. Waypoint, player, and Kibo markers use the map projection metadata; the map view does not draw a coordinate grid.

## Run the map

Regenerate `docs/mapdata/maps.json` from the local AzurLua-KIBO bundle and tile index, then start the local server:

```powershell
python tools\map_data.py --bundle "references\AzurLua-KIBO\docs\mapdata\maps.json" --texture-index "assets\local\AzurPromiliaData\apc\map_textures.json" --marker-data "assets\local\AzurPromiliaData\apc"
python tools\map_server.py
```

The viewer serves only local files under the configured asset root and binds to `127.0.0.1`. Click a detected Kibo entry to zoom to it. If the server was already running, stop it with Ctrl+C and restart it so it uses the current asset root. The map page is at `http://127.0.0.1:8770/map.html`.

## Verification and limits

- Verified from the user's shared output: the runtime connected and reported Kibo IDs with X/Y/Z positions.
- Implemented: projection/waypoint import, local WebP tile metadata import, loopback tile serving, map display, Kibo focus-on-click, and nearest-anchor distances.
- Included in the first module release (0.1.0): best-effort player position read, fresh `#player=x,y,z` heartbeat field, map player marker, coordinates, and a Center on Player button. The marker is hidden when the heartbeat is stale or not in world state.
- Downloaded locally: 128 WebP tiles (64 each for scenes 100 and 101), about 106 MiB. `assets/local/` is ignored by Git.
- Not yet verified in the running game: whether the imported scene ID is available in the current runtime and whether projected tile backgrounds align exactly with in-game landmarks. Compare at least two known teleport anchors before treating the map as calibrated.
- Not yet live-verified: the installed runtime exposing `m_PlayerPosition` to this module and the marker updating as the character moves. Import version 0.1.0 and restart the game to check it.
- Other scenes without matching local tiles show the coordinate schematic while retaining their waypoint anchors.
- The map target identifier is `WorldMapId` from the special-tip record. The local Kibo species catalog uses separate species/unit IDs and does not provide a verified join from this runtime target ID to species. The page therefore labels the species unresolved instead of inventing a name. A runtime field or game-data cross-reference that establishes that join is still needed.

The AzurLua-KIBO README says its bundle does not include base map images; its generator expects compatible local map assets. Do not include extracted game images in project releases.
