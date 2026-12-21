#!/usr/bin/env python3
"""Serve the local Kibo map page and read-only game state on loopback."""

from __future__ import annotations

import argparse
import json
import os
import re
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

ROOT = Path(__file__).resolve().parents[1]
MAPS_FILE = ROOT / "docs" / "mapdata" / "maps.json"
PAGE = ROOT / "docs" / "map.html"
CONFIG_FILE = ROOT / "config" / "paths.json"


def project_paths() -> dict:
    try:
        payload = json.loads(CONFIG_FILE.read_text(encoding="utf-8-sig"))
        return payload if isinstance(payload, dict) else {}
    except (OSError, json.JSONDecodeError):
        return {}


def state_dir(explicit: str | None) -> Path:
    candidates = [Path(explicit)] if explicit else []
    if os.environ.get("KIBO_STATE"):
        candidates.append(Path(os.environ["KIBO_STATE"]))
    configured = project_paths().get("state_dir")
    if configured:
        configured_path = Path(configured).expanduser()
        candidates.append(configured_path if configured_path.is_absolute() else ROOT / configured_path)
    local = Path(os.environ.get("LOCALAPPDATA", Path.home() / "AppData/Local"))
    roaming = Path(os.environ.get("APPDATA", Path.home() / "AppData/Roaming"))
    candidates.extend([local / "AzurLua/state/kibo.detector", roaming / "AzurLua/state/kibo.detector"])
    roots = [Path("D:/games"), Path("D:/apps"), Path("D:/projects"),
             Path("C:/games"), Path("C:/apps"), Path("C:/projects"),
             local, roaming, Path(os.environ.get("ProgramFiles", "C:/Program Files")),
             Path(os.environ.get("ProgramFiles(x86)", "C:/Program Files (x86)"))]
    for root in roots:
        try:
            children = list(root.iterdir())
        except OSError:
            continue
        for child in children:
            if child.is_dir() and "azurlua" in child.name.casefold():
                candidates.append(child / "state/kibo.detector")
    for candidate in candidates:
        if candidate.is_dir() and (candidate / "heartbeat.txt").exists():
            return candidate.resolve()
    # The loader creates its state files only after the mod starts.
    return candidates[0].resolve()


def resolve_asset(raw: str, root: Path) -> Path:
    """Resolve a local asset path, including paths embedded on the bundle author's PC."""
    path = Path(raw).expanduser()
    candidates = [path] if path.is_absolute() else [root / path]
    if path.is_absolute():
        parts = [part.casefold() for part in path.parts]
        if "apc" in parts:
            index = parts.index("apc")
            candidates.append(root.joinpath(*path.parts[index + 1:]))
    for candidate in candidates:
        try:
            resolved = candidate.resolve(strict=True)
            resolved.relative_to(root.resolve())
            return resolved
        except (OSError, ValueError):
            continue
    raise FileNotFoundError(f"Local asset not found under {root}: {raw}")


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
                if not (self.state_path / "heartbeat.txt").is_file():
                    Handler.state_path = state_dir(self.explicit_state)
                try:
                    heartbeat = (self.state_path / "heartbeat.txt").read_text(encoding="utf-8-sig")
                    targets = (self.state_path / "targets.txt").read_text(encoding="utf-8-sig")
                except FileNotFoundError:
                    message = "Waiting for Kibo Detector. Start the game and enable kibo.detector."
                    self._send(503, message.encode(), "text/plain; charset=utf-8")
                    return
                public_maps = []
                for entry in maps["maps"]:
                    public_entry = {key: value for key, value in entry.items() if key != "image"}
                    public_entry["waypoints"] = []
                    for waypoint in entry.get("waypoints", []):
                        public_waypoint = {key: value for key, value in waypoint.items() if key != "icon_file"}
                        public_waypoint["icon_available"] = bool(waypoint.get("icon_file"))
                        public_entry["waypoints"].append(public_waypoint)
                    public_entry["image"] = bool(entry.get("image"))
                    public_entry["tiles"] = [{"row": tile["row"], "col": tile["col"],
                                              "width": tile.get("width", 1024),
                                              "height": tile.get("height", 1024)}
                                              for tile in entry.get("tiles", [])]
                    public_entry["tiles_available"] = len(public_entry["tiles"])
                    public_maps.append(public_entry)
                payload = {"maps": public_maps, "heartbeat": heartbeat, "targets": targets}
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
    configured_assets = project_paths().get("asset_root")
    default_asset_root = Path(configured_assets) if configured_assets else ROOT / "assets/local/AzurPromiliaData/apc"
    if not default_asset_root.is_absolute():
        default_asset_root = ROOT / default_asset_root
    parser.add_argument("--asset-root", default=str(default_asset_root), help="Allowed parent directory for local map images")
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
