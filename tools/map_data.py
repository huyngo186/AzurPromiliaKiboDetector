#!/usr/bin/env python3
"""Read map projection metadata from a compatible local assets/map directory.

The script records local image paths; it does not copy or redistribute game art.
Input layout: <source>/<area>/map.json and reference.jpg.
"""

from __future__ import annotations

import argparse
import json
import math
from datetime import date
from pathlib import Path

SCENE_LABELS = {100: "Sprout Valley", 101: "Fleece City",
                200: "Charlulu Village", 701: "Homestead"}


def project(meta: dict, x: float, z: float) -> tuple[float, float]:
    width, height = float(meta["width"]), float(meta["height"])
    scene_w, scene_h = map(float, meta["scene_size"])
    off_x, off_z = map(float, meta["offset"])
    angle = math.radians(float(meta["rotation"]))
    c, s = math.cos(angle), math.sin(angle)
    dx, dz = x - off_x, z - off_z
    return (width / 2 + width / scene_w * (c * dx + s * dz),
            height / 2 - height / scene_h * (c * dz - s * dx))


def asset_ref(path: Path, root: Path) -> str:
    """Store local asset paths relative to their root so bundles survive relocation."""
    try:
        return path.resolve().relative_to(root.resolve()).as_posix()
    except ValueError:
        return str(path.resolve())


def build(source: Path) -> dict:
    if not source.is_dir():
        raise FileNotFoundError(f"Map asset folder not found: {source}")
    maps = []
    for area in sorted(p for p in source.iterdir() if p.is_dir()):
        metadata_path = area / "map.json"
        if not metadata_path.is_file():
            continue
        raw = json.loads(metadata_path.read_text(encoding="utf-8-sig"))
        required = ("scene_id", "name", "width", "height", "scene_size", "map_offset", "map_rotation")
        missing = [key for key in required if key not in raw]
        if missing:
            raise ValueError(f"{metadata_path}: missing {', '.join(missing)}")
        scene_w, scene_h = map(float, raw["scene_size"][:2])
        width, height = int(raw["width"]), int(raw["height"])
        if min(scene_w, scene_h, width, height) <= 0:
            raise ValueError(f"{metadata_path}: map dimensions must be positive")
        image = area / "reference.jpg"
        maps.append({
            "scene_id": int(raw["scene_id"]),
            "name": str(raw["name"]),
            "width": width,
            "height": height,
            "reference_size": [int(v) for v in raw.get("reference_size", [1536, 1536])[:2]],
            "scene_size": [scene_w, scene_h],
            "offset": [float(v) for v in raw["map_offset"][:2]],
            "rotation": float(raw["map_rotation"]),
            "image": asset_ref(image, source) if image.is_file() else "",
        })
    if not maps:
        raise ValueError(f"No <area>/map.json files found under {source}")
    return {"version": 1, "generated": date.today().isoformat(),
            "source": str(source.resolve()), "maps": maps}


def import_bundle(bundle: Path, texture_index: Path | None = None,
                  marker_data: Path | None = None) -> dict:
    """Import projection/waypoint metadata and optional local map tiles."""
    bundle = bundle.expanduser().resolve(strict=True)
    payload = json.loads(bundle.read_text(encoding="utf-8-sig"))
    if not isinstance(payload.get("maps"), list) or not payload["maps"]:
        raise ValueError(f"{bundle}: expected a non-empty maps array")
    texture_rows = []
    texture_root = None
    if texture_index:
        texture_index = texture_index.expanduser().resolve(strict=True)
        texture_rows = json.loads(texture_index.read_text(encoding="utf-8-sig"))
        if not isinstance(texture_rows, list):
            raise ValueError(f"{texture_index}: expected a JSON array")
        texture_root = texture_index.parent.resolve()
    marker_rows: list[dict] = []
    boss_rows: list[dict] = []
    marker_types: list[dict] = []
    if marker_data:
        marker_data = marker_data.expanduser().resolve(strict=True)
        marker_rows = json.loads((marker_data / "world_markers.json").read_text(encoding="utf-8-sig"))
        boss_rows = json.loads((marker_data / "world_bosses.json").read_text(encoding="utf-8-sig"))
        types_path = marker_data / "world_marker_types.json"
        if types_path.is_file():
            marker_types = json.loads(types_path.read_text(encoding="utf-8-sig"))
        if not texture_root:
            raise ValueError("--marker-data requires --texture-index to resolve icon assets")
        icon_by_asset = {str(row.get("asset_path")): row for row in texture_rows
                         if row.get("kind") == "icon"}
    maps = []
    for raw in payload["maps"]:
        entry = dict(raw)
        for key in ("scene_id", "name", "width", "height", "scene_size", "offset", "rotation"):
            if key not in entry:
                raise ValueError(f"{bundle}: map entry missing {key}")
        image = str(entry.get("image") or "")
        if image:
            image_path = Path(image)
            if not image_path.is_absolute():
                image_path = bundle.parent / image_path
            entry["image"] = asset_ref(image_path, texture_root) if image_path.is_file() and texture_root else (str(image_path.resolve()) if image_path.is_file() else "")
        if texture_root and entry.get("area_id") is not None:
            plane = int(entry["area_id"])
            tiles = []
            for texture in texture_rows:
                if texture.get("kind") != "tile" or int(texture.get("plane") or -1) != plane:
                    continue
                tile_path = (texture_root / str(texture["file"])).resolve()
                try:
                    tile_path.relative_to(texture_root)
                except ValueError as exc:
                    raise ValueError(f"Tile path escapes texture root: {tile_path}") from exc
                if tile_path.is_file():
                    tiles.append({"row": int(texture["row"]), "col": int(texture["col"]),
                                  "width": int(texture.get("width", 1024)),
                                  "height": int(texture.get("height", 1024)),
                                  "image": asset_ref(tile_path, texture_root)})
            entry["tiles"] = sorted(tiles, key=lambda tile: (tile["row"], tile["col"]))
        if marker_data:
            for waypoint in entry.get("waypoints", []):
                marker = next((row for row in marker_rows
                               if str(row.get("id")) == str(waypoint.get("id"))), None)
                boss = next((row for row in boss_rows
                             if str(row.get("id")) == str(waypoint.get("id"))), None)
                icon = (boss or marker or {}).get("icon")
                if not icon and marker:
                    marker_type = next((row for row in marker_types
                                        if str(row.get("id")) == str(marker.get("type"))), None)
                    icon = (marker_type or {}).get("icon")
                if icon:
                    asset = icon_by_asset.get("Assets/Arts/" + str(icon))
                    if asset and asset.get("file"):
                        icon_file = (texture_root / str(asset["file"])).resolve()
                        try:
                            icon_file.relative_to(texture_root)
                        except ValueError as exc:
                            raise ValueError(f"Icon path escapes texture root: {icon_file}") from exc
                        if icon_file.is_file():
                            waypoint["icon_file"] = asset_ref(icon_file, texture_root)
                name = ((boss or {}).get("enemy_name") or (marker or {}).get("name") or {})
                if name.get("ja-JP"):
                    waypoint["label_ja"] = name["ja-JP"]
        maps.append(entry)
    return {"version": 1, "generated": payload.get("generated", date.today().isoformat()),
            "source": "assets/local/AzurPromiliaData/apc" if texture_root else "", "maps": maps}


def main() -> int:
    parser = argparse.ArgumentParser(description="Create local world-coordinate map metadata")
    input_group = parser.add_mutually_exclusive_group(required=True)
    input_group.add_argument("--source", help="Local compatible assets/map directory")
    input_group.add_argument("--bundle", help="Existing AzurLua-KIBO docs/mapdata/maps.json")
    parser.add_argument("--texture-index", help="Local AzurPromiliaData apc/map_textures.json index")
    parser.add_argument("--marker-data", help="Local AzurPromiliaData apc directory for boss/waypoint icons")
    parser.add_argument("--out", default="docs/mapdata/maps.json")
    args = parser.parse_args()
    if args.texture_index and not args.bundle:
        parser.error("--texture-index requires --bundle")
    payload = import_bundle(Path(args.bundle), Path(args.texture_index) if args.texture_index else None,
                            Path(args.marker_data) if args.marker_data else None) if args.bundle else build(Path(args.source).expanduser())
    output = Path(args.out)
    output.parent.mkdir(parents=True, exist_ok=True)
    temp = output.with_suffix(output.suffix + ".tmp")
    temp.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temp.replace(output)
    print(f"Wrote {len(payload['maps'])} map entries to {output}")
    for entry in payload["maps"]:
        label = SCENE_LABELS.get(int(entry["scene_id"]), f"scene {entry['scene_id']}")
        image_status = "image available" if entry.get("image") else f"{len(entry.get('tiles', []))} tiles" if entry.get("tiles") else "terrain image missing"
        print(f"  {label} (scene {entry['scene_id']}): {image_status}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
