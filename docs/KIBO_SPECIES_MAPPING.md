# Kibo species name mapping investigation

## Result

Species names are available in the local datamined tables, but the detector's current `id` is not a species ID. The current UI must not look up `targets.txt` IDs directly in `kibo_species.json`.

## Verified data

- `targets.txt` rows are emitted by `mod/kibo.detector/main.lua` from `MainScreenTipsTarget.WorldMapId` plus `RefreshPosition`. The row ID is therefore the world-map/tip identifier used by the game, not a pet species identifier.
- The locally collected runtime report at `D:\projects\AzurLuaModLoader\state\game-api.txt` contains pet identifiers (`petId`, `m_unitId`) and world-map identifiers (`m_WorldMapId`, `worldMapId`) in other types. It does not expose the `SpecialMonsterHudManager` or `MainScreenTipsTarget` declarations, so it does not establish which field links a tip to a pet species.
- `assets/local/AzurPromiliaData/apc/kibo_species.json` contains 258 species/config rows. Its IDs are in the `pet` table namespace (for example `500001`); each row also has a `unit` field (for example `200174`).
- `assets/local/AzurPromiliaData/apc/kibo_sources.json` contains 215 species source rows with the same `500xxx` species-ID namespace, plus wild/fight spawn records and coordinates.
- The observed detector IDs `6500266` and `6500371` do not occur in the local APC JSON tables. The files have no direct lookup from those IDs to either a species ID or a unit ID.
- The public AzurPromiliaData project describes `kibo_species` as pet progression/config data and `kibo_sources` as codex acquisition/spawn data; it does not describe either as account/runtime observations.

## Viable mapping routes

1. **Read species/config ID from the tip or its associated live entity.** This is the preferred route. During a controlled session, inspect the actual runtime type and available fields for one known Kibo tip, checking for a pet/species config ID or unit ID. Then join `petId` to `kibo_species.id`, or `unit` to `kibo_species.unit`. Do not add a guessed field name to the mod.
2. **Read the associated world entity's unit/config ID.** If the tip only supplies `WorldMapId`, resolve it to the corresponding loaded world entity through the game's supported AzurLua reflection surface, then inspect that entity's documented/config-backed unit identifier. This may only work while the entity is loaded in AOI, unlike the current tip position source.
3. **Coordinate/spawn-table correlation as a labeled fallback.** Join the current scene and tip coordinates against `kibo_sources` spawn records and report candidate species only when there is one unambiguous close match. This is not yet safe to present as confirmed identity: tip coordinates may be refresh points, spawns can move/change, and multiple species can share spawn groups or nearby locations.

## Evidence needed before implementation

Run a controlled in-game capture with one known species in range. Record the tip's `WorldMapId`, coordinates, the tip object's accessible fields, and the related entity's config/unit ID (if accessible). Repeat with a second known species and confirm that the candidate identity field changes to the matching `kibo_species.id` or `unit`. Also validate the species table ID-to-name join against the JP locale values. If no identity field is exposed by the tip/entity API, only then evaluate unique coordinate-to-source matching and display it explicitly as a candidate with confidence/ambiguity status.

## Recommendation

Keep species unresolved for now and preserve `WorldMapId` as the stable detector key. Next implementation step is a narrowly scoped, read-only Lua diagnostic that logs the type and field/method names already exposed by AzurLua for live tip objects and associated loaded entities, followed by the controlled two-species check. Do not change the target row schema or show a guessed species name until that check establishes the mapping.

## Sources

- Local mod producer: `mod/kibo.detector/main.lua`
- Local data: `assets/local/AzurPromiliaData/apc/kibo_species.json`, `kibo_sources.json`
- Local runtime discovery snapshot: `D:\projects\AzurLuaModLoader\state\game-api.txt` (machine-local; not committed)
- [AzurPromiliaData repository](https://github.com/X-Zero-L/AzurPromiliaData)
- [AzurLua-KIBO implementation](https://github.com/ZhuiLanMin/AzurLua-KIBO)
