"""Local configuration, AzurLua setup and optional terrain for the portable launcher."""
from concurrent.futures import ThreadPoolExecutor
import configparser
import hashlib
import io
import json
from pathlib import Path
import re
import shutil
import string
import subprocess
import sys
import time
from urllib.request import urlopen
from zipfile import ZipFile

import map_server

ROOT = Path(sys.executable).parent if getattr(sys, "frozen", False) else Path(__file__).resolve().parents[1]
APP = ROOT / "app"
DATA = ROOT / "data"
CONFIG = DATA / "settings.json"
ASSETS = ROOT / "assets"
RUNTIME = DATA / "AzurLua"
MOD = "kibo.detector"
CLIENT = "AzurPromiliaJP.exe"
SOURCE = "https://raw.githubusercontent.com/X-Zero-L/AzurPromiliaData/099b43e7db7fa30f0ba31ec7f00915c59e36b5fc/apc/"
MAPS = DATA / "maps.json"


def save(path, content):
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_suffix(path.suffix + ".tmp")
    temp.write_bytes(content)
    temp.replace(path)


def write_json(path, value):
    save(path, json.dumps(value, indent=2, ensure_ascii=False).encode("utf-8"))


def read(path):
    return json.loads(path.read_text("utf-8-sig"))


def relative(path):
    return str(path.relative_to(ROOT)) if path.is_relative_to(ROOT) else str(path)


def valid_game(game):
    return game.name.lower() == CLIENT.lower() and game.is_file() and (game.parent / "GameAssembly.dll").is_file()


def discover():
    for letter in string.ascii_uppercase[2:]:
        drive = Path(letter + ":/")
        if not drive.is_dir():
            continue
        for parent in ("Games/YostarGames", "YostarGames", "Program Files/YostarGames",
                       "Program Files (x86)/YostarGames", "Games", ""):
            game = drive / parent / "AZUPRO_JP" / CLIENT
            if valid_game(game):
                return str(game)
    return ""


def ini(path):
    cfg = configparser.ConfigParser(interpolation=None, strict=False)
    cfg.optionxform = str
    if path.exists():
        raw = path.read_bytes()
        cfg.read_string(raw.decode("utf-16" if raw.startswith(b"\xff\xfe") else "utf-8-sig"))
    return cfg


def existing(game):
    boot = game.parent / "azurlua-bootstrap.ini"
    if not boot.is_file():
        return None
    path = Path(ini(boot).get("Loader", "Library", fallback=""))
    if path.is_absolute() and (path.parent / "settings.json").is_file():
        return path.parent
    return None


def running():
    result = subprocess.run(["tasklist.exe", "/FI", "IMAGENAME eq " + CLIENT, "/FO", "CSV", "/NH"],
                            capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW, timeout=8, check=True)
    return CLIENT.lower().encode() in result.stdout.lower()


def runtime_ok(game, root):
    if existing(game) != root:
        return False
    cfg = ini(game.parent / "azurlua-bootstrap.ini")
    return (cfg.get("Loader", "Enabled", fallback="0") == "1"
            and Path(cfg.get("Loader", "Library")).is_file()
            and Path(cfg.get("Loader", "Game", fallback="")) == game
            and (game.parent / "xinput1_3.dll").is_file())


def module_ok(root):
    folder = root / "mods" / MOD
    return (all((folder / file).is_file() for file in ("main.lua", "mod.ini"))
            and ini(root / "enabled.ini").get("mods", MOD, fallback="0") == "1"
            and read(root / "settings.json").get("Enabled", {}).get(MOD))


def configure(game, root, report, repair=False):
    if not valid_game(game):
        raise ValueError("Select AzurPromiliaJP.exe beside GameAssembly.dll in the game folder.")
    linked = existing(game)
    if linked and linked != root:
        raise ValueError(f"This client already uses AzurLua at {linked}. Select that runtime.")
    if not runtime_ok(game, root):
        if root != RUNTIME:
            raise ValueError("The selected runtime is not linked to this client. Repair it with its own installer.")
        if root.is_relative_to(game.parent):
            raise ValueError("Extract Kibo Detector outside the game directory before installing.")
        if running():
            raise ValueError("Exit the game before installing AzurLua.")
        report("Installing AzurLua. Finish any prompts in the installer.")
        result = subprocess.run([str(APP / "AzurLua-Setup.exe"), "--game-exe", str(game),
                                 "--install-root", str(root), "--no-shortcut", "--no-launch"])
        if result.returncode or not runtime_ok(game, root):
            raise RuntimeError(f"AzurLua setup did not complete (code {result.returncode}). Check the game path.")
    folder = root / "mods" / MOD
    with ZipFile(APP / "module.zip") as archive:
        files = {name: archive.read(name) for name in ("mod.ini", "main.lua")}
    # Existing installations can have a newer or user-edited detector.
    installed = all((folder / name).is_file() for name in files)
    if installed and not repair:
        files.clear()
    if module_ok(root) and all((folder / k).read_bytes() == v for k, v in files.items()):
        return
    if running():
        raise ValueError("Close the game before applying module changes.")
    report("Enabling Kibo Detector and backing up previous settings…")
    settings = read(root / "settings.json")
    enabled = ini(root / "enabled.ini")
    if not enabled.has_section("mods"):
        enabled.add_section("mods")
    settings["Enabled"] = settings.get("Enabled") or {}
    settings["Enabled"][MOD] = True
    enabled["mods"][MOD] = "1"
    buf = io.StringIO()
    enabled.write(buf, space_around_delimiters=False)
    changes = {folder / name: body for name, body in files.items()}
    changes[root / "settings.json"] = json.dumps(settings, ensure_ascii=False, indent=2).encode()
    changes[root / "enabled.ini"] = buf.getvalue().replace("\n", "\r\n").encode("utf-16")
    backup = DATA / "backups" / str(time.time_ns())
    backup.mkdir(parents=True)
    applied = []
    try:
        for path, body in changes.items():
            if path.exists():
                shutil.copy2(path, backup / path.name)
            save(path, body)
            applied.append(path)
        if not module_ok(root):
            raise RuntimeError("Could not enable Kibo Detector.")
    except Exception:
        for path in reversed(applied):
            old = backup / path.name
            if old.exists():
                shutil.copy2(old, path)
            else:
                path.unlink(missing_ok=True)
        raise


def references(bundle):
    result = set()
    for m in bundle["maps"]:
        result.update(t["image"] for t in m["tiles"])
        result.update(p["icon_file"] for p in m["waypoints"] if "icon_file" in p)
    return sorted(result)


def prepare_maps(source, report):
    bundle = read(APP / "maps.json")
    names = references(bundle)

    def fetch(name):
        if not re.fullmatch(r"map_textures/[a-f0-9]{64}\.webp", name):
            raise ValueError("Invalid texture path. Extract a fresh copy of the ZIP.")
        dest = ASSETS / name
        def valid(body):
            return hashlib.sha256(body).hexdigest() == dest.stem
        if dest.is_file() and valid(dest.read_bytes()):
            return True
        if source == "download":
            with urlopen(SOURCE + name, timeout=20) as response:
                body = response.read(8 * 1024 * 1024)
        elif isinstance(source, Path):
            candidate = source / dest.name
            if not candidate.is_file():
                return False
            body = candidate.read_bytes()
        else:
            return False
        if not valid(body):
            raise ValueError(f"Map image failed the integrity check: {dest.name}")
        save(dest, body)
        return True

    found = set()
    with ThreadPoolExecutor(max_workers=5) as pool:
        for i, (name, ok) in enumerate(zip(names, pool.map(fetch, names, buffersize=10)), 1):
            if ok:
                found.add(name)
            if source:
                report(f"Preparing map artwork   {i} / {len(names)}")
    for m in bundle["maps"]:
        tiles = m["tiles"]
        if not all(t["image"] in found for t in tiles):
            m["tiles"] = []
        for p in m["waypoints"]:
            if p.get("icon_file") not in found:
                p.pop("icon_file", None)
    if source and not any(m["tiles"] for m in bundle["maps"]):
        raise ValueError("No complete terrain set found. Select the apc/map_textures folder or use Download.")
    write_json(MAPS, bundle)
    return f"{len(found)} / {len(names)} files" if found else "Coordinates only"


def serve(root):
    class LocalMap(map_server.Handler):
        state_path = root / "state" / MOD
        explicit_state = str(state_path)
        asset_root = ASSETS
        maps_path = MAPS

        def log_message(self, fmt, *args):
            pass

    try:
        return map_server.ThreadingHTTPServer(("127.0.0.1", 8770), LocalMap)
    except OSError:
        return map_server.ThreadingHTTPServer(("127.0.0.1", 0), LocalMap)
