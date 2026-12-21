#!/usr/bin/env python3
"""Serve the local Kibo map and maintain its daily marker history on loopback."""

from __future__ import annotations

import argparse
from datetime import datetime, timedelta, timezone
import json
import math
import re
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

if __package__:
    from .kibo_paths import ROOT, asset_root, state_dir
else:
    from kibo_paths import ROOT, asset_root, state_dir

MAPS_FILE = ROOT / "docs" / "mapdata" / "maps.json"
PAGE = ROOT / "docs" / "map.html"
KIBO_NEAR_METERS = 20.0
KIBO_GONE_GRACE_SECONDS = 3.0
_history_lock = threading.Lock()


def update_kibo_history(state_path: Path, heartbeat_text: str, targets_text: str) -> list[dict]:
    """Keep daily Kibo markers; infer a catch only after a nearby player and stable disappearance."""
    heartbeat = _parse_headers(heartbeat_text)
    target_headers, current = _parse_targets(targets_text)
    if heartbeat.get("state") != "world" or target_headers.get("status") != "valid":
        return _load_daily_entries(state_path)
    scene = heartbeat.get("map")
    if not scene:
        return _load_daily_entries(state_path)
    try:
        player = [float(value) for value in heartbeat["player"].split(",")]
        heartbeat_time = float(heartbeat.get("ts", "0"))
    except (KeyError, ValueError):
        return _load_daily_entries(state_path)
    if len(player) != 3 or not all(math.isfinite(v) for v in player):
        return _load_daily_entries(state_path)
    if not heartbeat_time or abs(time.time() - heartbeat_time) > 5:
        return []

    # The game API exposes HUD tips, not a confirmed caught flag. Preserve first-seen
    # positions and require proximity plus a grace period before inferring a catch.
    now = time.time()
    game_day = datetime.now(timezone.utc).astimezone(timezone(timedelta(hours=9))) - timedelta(hours=4)
    day = game_day.date().isoformat()
    history_file = state_path / "daily-kibos.json"
    with _history_lock:
        try:
            history = json.loads(history_file.read_text(encoding="utf-8-sig"))
            if not isinstance(history, dict):
                history = {}
        except (OSError, json.JSONDecodeError):
            history = {}
        if history.get("day") != day:
            history = {"day": day, "entries": {}}
        entries = history.setdefault("entries", {})
        prefix = str(scene) + ":"
        present = set()
        for row in current:
            key = prefix + row["id"]
            present.add(key)
            item = entries.get(key)
            if not isinstance(item, dict):
                item = {"id": row["id"], "scene": str(scene), "x": row["x"], "y": row["y"], "z": row["z"], "near": False, "status": "active"}
                entries[key] = item
            item.update({"x": row["x"], "y": row["y"], "z": row["z"], "status": "active", "missing_since": None})
            if math.hypot(player[0] - row["x"], player[2] - row["z"]) <= KIBO_NEAR_METERS:
                item["near"] = True
        for key, item in entries.items():
            if not key.startswith(prefix) or key in present or item.get("status") == "caught":
                continue
            if not item.get("near"):
                # Keep the marker with no hidden/out-of-range label.
                item["status"] = "active"
                item["missing_since"] = None
                continue
            missing_since = item.get("missing_since")
            if not isinstance(missing_since, (int, float)):
                item["missing_since"] = now
            elif now - missing_since >= KIBO_GONE_GRACE_SECONDS:
                item["status"] = "caught_inferred"
        history_file.parent.mkdir(parents=True, exist_ok=True)
        temp_file = history_file.with_suffix(".tmp")
        temp_file.write_text(json.dumps(history, ensure_ascii=False, indent=2), encoding="utf-8")
        temp_file.replace(history_file)
        return list(entries.values())


def _load_daily_entries(state_path: Path) -> list[dict]:
    game_day = datetime.now(timezone.utc).astimezone(timezone(timedelta(hours=9))) - timedelta(hours=4)
    try:
        history = json.loads((state_path / "daily-kibos.json").read_text(encoding="utf-8-sig"))
        if history.get("day") == game_day.date().isoformat() and isinstance(history.get("entries"), dict):
            return list(history["entries"].values())
    except (OSError, json.JSONDecodeError, AttributeError):
        pass
    return []


def _parse_headers(text: str) -> dict[str, str]:
    result = {}
    for line in text.splitlines():
        if line.startswith("#") and "=" in line:
            key, value = line[1:].split("=", 1)
            result[key] = value
    return result


def _parse_targets(text: str) -> tuple[dict[str, str], list[dict]]:
    headers = _parse_headers(text)
    rows = []
    for line in text.splitlines():
        if not line or line.startswith("#"):
            continue
        try:
            values = [float(value) for value in line.split(",")]
        except ValueError:
            continue
        if len(values) == 4 and all(math.isfinite(value) for value in values):
            rows.append({"id": str(int(values[0])), "x": values[1], "y": values[2], "z": values[3]})
    return headers, rows


def resolve_asset(raw: str, root: Path) -> Path:
    path = (root / raw).resolve(strict=True)
    path.relative_to(root.resolve())
    return path


def load_maps(path: Path) -> dict:
    payload = json.loads(path.read_text(encoding="utf-8-sig"))
    if not isinstance(payload.get("maps"), list):
        raise ValueError("maps.json must contain a maps array")
    return payload


class Handler(BaseHTTPRequestHandler):
    maps_path: Path
    state_path: Path
    explicit_state: str | None = None
    asset_root: Path

    def _send(self, status: int, body: bytes, content_type: str) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self) -> None:  # noqa: N802
        parsed = urlparse(self.path)
        if parsed.path in ("/", "/map.html"):
            self._send(200, PAGE.read_bytes(), "text/html; charset=utf-8")
            return
        if parsed.path == "/favicon.svg":
            self._send(200, (ROOT / "docs" / "favicon.svg").read_bytes(), "image/svg+xml; charset=utf-8")
            return
        if parsed.path == "/api/data":
            try:
                maps = load_maps(self.maps_path)
                if not self.explicit_state and not (self.state_path / "heartbeat.txt").is_file():
                    Handler.state_path = state_dir(self.explicit_state)
                try:
                    heartbeat = (self.state_path / "heartbeat.txt").read_text(encoding="utf-8-sig")
                    targets = (self.state_path / "targets.txt").read_text(encoding="utf-8-sig")
                except FileNotFoundError:
                    heartbeat, targets = "#state=waiting\n", "#status=invalid\n"
                public_maps = []
                for entry in maps["maps"]:
                    public_entry = {key: value for key, value in entry.items() if key != "image"}
                    public_entry["waypoints"] = []
                    for waypoint in entry.get("waypoints", []):
                        public_waypoint = {key: value for key, value in waypoint.items() if key != "icon_file"}
                        public_waypoint["icon_available"] = bool(waypoint.get("icon_file"))
                        public_entry["waypoints"].append(public_waypoint)
                    public_entry["image"] = bool(entry.get("image"))
                    tiles = entry.get("tiles", [])
                    if not all((self.asset_root / tile["image"]).is_file() for tile in tiles):
                        tiles = []
                    public_entry["tiles"] = [{"row": tile["row"], "col": tile["col"],
                                              "width": tile.get("width", 1024),
                                              "height": tile.get("height", 1024)}
                                              for tile in tiles]
                    public_entry["tiles_available"] = len(public_entry["tiles"])
                    public_maps.append(public_entry)
                kibo_history = update_kibo_history(self.state_path, heartbeat, targets)
                payload = {"maps": public_maps, "heartbeat": heartbeat, "targets": targets,
                           "kibo_history": kibo_history}
                body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
                self._send(200, body, "application/json; charset=utf-8")
            except (OSError, ValueError, json.JSONDecodeError) as exc:
                self._send(503, json.dumps({"error": str(exc)}).encode(), "application/json")
            return
        if parsed.path == "/api/icon":
            query = parse_qs(parsed.query)
            scene_id, waypoint_id = query.get("scene_id", [""])[0], query.get("id", [""])[0]
            if not (re.fullmatch(r"[0-9]{1,12}", scene_id) and
                    re.fullmatch(r"[0-9]{1,12}", waypoint_id)):
                self._send(400, b"invalid marker", "text/plain; charset=utf-8")
                return
            try:
                maps = load_maps(self.maps_path)["maps"]
                entry = next(m for m in maps if str(m.get("scene_id")) == scene_id)
                waypoint = next(w for w in entry.get("waypoints", []) if str(w.get("id")) == waypoint_id)
                image = resolve_asset(waypoint["icon_file"], self.asset_root)
                if image.suffix.lower() != ".webp":
                    raise ValueError("unsupported marker icon format")
                self._send(200, image.read_bytes(), "image/webp")
            except (OSError, ValueError, StopIteration, KeyError) as exc:
                self._send(404, str(exc).encode("utf-8"), "text/plain; charset=utf-8")
            return
        if parsed.path == "/api/image":
            query = parse_qs(parsed.query)
            scene_id = query.get("scene_id", [""])[0]
            if not re.fullmatch(r"[0-9]{1,12}", scene_id):
                self._send(400, b"invalid scene_id", "text/plain; charset=utf-8")
                return
            try:
                maps = load_maps(self.maps_path)["maps"]
                entry = next(m for m in maps if str(m.get("scene_id")) == scene_id)
                image = resolve_asset(entry.get("image", ""), self.asset_root)
                content_type = {".jpg": "image/jpeg", ".jpeg": "image/jpeg",
                                ".png": "image/png", ".webp": "image/webp"}.get(image.suffix.lower())
                if not content_type:
                    raise ValueError("unsupported local map image format")
                self._send(200, image.read_bytes(), content_type)
            except (OSError, ValueError, StopIteration) as exc:
                self._send(404, str(exc).encode("utf-8"), "text/plain; charset=utf-8")
            return
        if parsed.path == "/api/tile":
            query = parse_qs(parsed.query)
            scene_id = query.get("scene_id", [""])[0]
            row, col = query.get("row", [""])[0], query.get("col", [""])[0]
            if not (re.fullmatch(r"[0-9]{1,12}", scene_id) and
                    re.fullmatch(r"[0-9]{1,3}", row) and re.fullmatch(r"[0-9]{1,3}", col)):
                self._send(400, b"invalid tile coordinates", "text/plain; charset=utf-8")
                return
            try:
                maps = load_maps(self.maps_path)["maps"]
                entry = next(m for m in maps if str(m.get("scene_id")) == scene_id)
                tile = next(t for t in entry.get("tiles", [])
                            if int(t.get("row", -1)) == int(row) and int(t.get("col", -1)) == int(col))
                image = resolve_asset(tile["image"], self.asset_root)
                content_type = {".jpg": "image/jpeg", ".jpeg": "image/jpeg",
                                ".png": "image/png", ".webp": "image/webp"}.get(image.suffix.lower())
                if not content_type:
                    raise ValueError("unsupported local map tile format")
                self._send(200, image.read_bytes(), content_type)
            except (OSError, ValueError, StopIteration, KeyError) as exc:
                self._send(404, str(exc).encode("utf-8"), "text/plain; charset=utf-8")
            return
        self._send(404, b"not found", "text/plain; charset=utf-8")

    def log_message(self, fmt: str, *args: object) -> None:
        print("[map] " + fmt % args)


def main() -> int:
    parser = argparse.ArgumentParser(description="Serve local Kibo coordinate map")
    parser.add_argument("--state-dir")
    parser.add_argument("--maps", default=str(MAPS_FILE))
    parser.add_argument("--asset-root", default=str(asset_root()), help="Allowed parent directory for local map images")
    parser.add_argument("--port", type=int, default=8770)
    parser.add_argument("--no-browser", action="store_true")
    args = parser.parse_args()
    maps_path = Path(args.maps).resolve()
    state_path = state_dir(args.state_dir)
    maps = load_maps(maps_path)
    Handler.maps_path = maps_path
    Handler.state_path = state_path
    Handler.explicit_state = args.state_dir
    Handler.asset_root = Path(args.asset_root).resolve()
    server = ThreadingHTTPServer(("127.0.0.1", args.port), Handler)
    url = f"http://127.0.0.1:{args.port}/map.html"
    print(f"Kibo map: {url}")
    print(f"State: {state_path}")
    print(f"Map entries: {len(maps['maps'])}")
    if not args.no_browser:
        import webbrowser
        webbrowser.open(url)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nStopped.")
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
