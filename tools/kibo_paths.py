"""Paths shared by the command-line detector and the local map."""
import json
import os
from pathlib import Path
import sys

ROOT = Path(sys._MEIPASS) if getattr(sys, "frozen", False) else Path(__file__).resolve().parents[1]
DEFAULT_STATE = ROOT / "dependencies/AzurLuaModLoader/state/kibo.detector"


def configured_path(key: str) -> Path | None:
    try:
        config = json.loads((ROOT / "config/paths.json").read_text("utf-8-sig"))
    except (OSError, ValueError):
        return None
    value = config.get(key) if isinstance(config, dict) else None
    if isinstance(value, str) and value.strip():
        return (ROOT / Path(value).expanduser()).resolve()
    return None


def asset_root() -> Path:
    return configured_path("asset_root") or ROOT / "assets/local/AzurPromiliaData/apc"


def state_dir(explicit: str | None) -> Path:
    override = explicit or os.environ.get("KIBO_STATE")
    if override:
        return Path(override).expanduser().resolve()
    configured = configured_path("state_dir")
    if configured:
        return configured
    if (DEFAULT_STATE / "heartbeat.txt").is_file():
        return DEFAULT_STATE
    roots = [Path(os.environ[key]) for key in ("LOCALAPPDATA", "APPDATA", "ProgramFiles",
                                               "ProgramFiles(x86)") if os.environ.get(key)]
    roots.extend(Path(f"{drive}:/{folder}") for drive in "CD" for folder in ("games", "apps", "projects"))
    loaders = [Path("D:/AzurLua"), Path("D:/AzurLuaModLoader")]
    for root in roots:
        try:
            loaders.extend(child for child in root.iterdir() if "azurlua" in child.name.casefold())
        except OSError:
            continue
    for loader in loaders:
        candidate = loader / "state/kibo.detector"
        if (candidate / "heartbeat.txt").is_file():
            return candidate
    return DEFAULT_STATE
