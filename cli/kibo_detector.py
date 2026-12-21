#!/usr/bin/env python3
"""Read AzurLua Kibo Detector state files and display a live terminal view."""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import sys
import time
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path

NUMBER = r"-?[0-9]+(?:\.[0-9]+)?"
ROW_RE = re.compile(rf"^([0-9]+),({NUMBER}),({NUMBER}),({NUMBER})$")
PROJECT_ROOT = Path(__file__).resolve().parents[1]


def project_paths() -> dict[str, str]:
    config = PROJECT_ROOT / "config" / "paths.json"
    try:
        payload = json.loads(config.read_text(encoding="utf-8-sig"))
        return payload if isinstance(payload, dict) else {}
    except (OSError, json.JSONDecodeError):
        return {}


@dataclass(frozen=True)
class Target:
    entity_id: str
    x: float
    y: float
    z: float


def parse_state_file(path: Path) -> tuple[dict[str, str], list[str]]:
    headers: dict[str, str] = {}
    rows: list[str] = []
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        line = raw.rstrip()
        if not line:
            continue
        if line.startswith("#"):
            if "=" in line:
                key, value = line[1:].split("=", 1)
                headers[key] = value
            continue
        rows.append(line)
    return headers, rows


def load_targets(path: Path) -> tuple[str, list[Target], float | None]:
    headers, lines = parse_state_file(path)
    status = headers.get("status", "valid")
    updated = parse_float(headers.get("updated"))
    if status != "valid":
        return status, [], updated

    targets: list[Target] = []
    for line in lines:
        match = ROW_RE.fullmatch(line)
        if not match:
            raise ValueError("targets.txt contains a malformed row")
        entity_id, x, y, z = match.groups()
        targets.append(Target(entity_id, float(x), float(y), float(z)))
    return "valid", targets, updated


def parse_float(value: str | None) -> float | None:
    if value is None or not re.fullmatch(NUMBER, value):
        return None
    try:
        parsed = float(value)
        return parsed if math.isfinite(parsed) else None
    except ValueError:
        return None


def resolve_state_dir(explicit: str | None) -> Path | None:
    configured = project_paths().get("state_dir")
    if explicit:
        candidate = Path(explicit).expanduser()
        return candidate if candidate.is_dir() else None

    candidates: list[Path] = []
    env_path = os.environ.get("KIBO_STATE")
    if env_path:
        candidates.append(Path(env_path).expanduser())
    if configured:
        candidate = Path(configured).expanduser()
        candidates.append(candidate if candidate.is_absolute() else PROJECT_ROOT / candidate)

    local = Path(os.environ.get("LOCALAPPDATA", Path.home() / "AppData/Local"))
    roaming = Path(os.environ.get("APPDATA", Path.home() / "AppData/Roaming"))
    candidates.extend(
        [
            local / "AzurLua/state/kibo.detector",
            roaming / "AzurLua/state/kibo.detector",
            Path("D:/AzurLua/state/kibo.detector"),
            Path("D:/apps/AzurLua/state/kibo.detector"),
            local / "AzurLua/state/kibo.hudrange",
            roaming / "AzurLua/state/kibo.hudrange",
            Path("D:/AzurLua/state/kibo.hudrange"),
            Path("D:/apps/AzurLua/state/kibo.hudrange"),
        ]
    )

    scan_roots = [
        Path("D:/games"), Path("D:/apps"), Path("D:/projects"),
        Path("C:/games"), Path("C:/apps"), Path("C:/projects"), local, roaming,
        Path(os.environ.get("ProgramFiles", "C:/Program Files")),
        Path(os.environ.get("ProgramFiles(x86)", "C:/Program Files (x86)")),
    ]
    for root in scan_roots:
        try:
            children = list(root.iterdir())
        except OSError:
            continue
        for child in children:
            if child.is_dir() and "azurlua" in child.name.casefold():
                candidates.append(child / "state/kibo.detector")
                candidates.append(child / "state/kibo.hudrange")

    for candidate in candidates:
        if candidate.is_dir() and (candidate / "heartbeat.txt").exists():
            return candidate
    return None


def fmt_time(epoch: float | None) -> str:
    if epoch is None or epoch <= 0:
        return "unknown"
    return datetime.fromtimestamp(epoch).astimezone().strftime("%H:%M:%S")


def clear_screen() -> None:
    if sys.stdout.isatty():
        sys.stdout.write("\033[2J\033[H")


def run(state_dir: Path, interval: float, stale_after: float) -> None:
    heartbeat_path = state_dir / "heartbeat.txt"
    targets_path = state_dir / "targets.txt"
    seen: dict[str, float] = {}
    events: list[str] = []
    previous_ids: set[str] | None = None
    last_targets: list[Target] = []
    last_snapshot_update: float | None = None

    print("Azur Promilia Kibo Detector MVP — Ctrl+C to exit")
    while True:
        now = time.time()
        heartbeat: dict[str, str] = {}
        try:
            heartbeat, _ = parse_state_file(heartbeat_path)
        except (OSError, UnicodeError):
            pass

        heartbeat_ts = parse_float(heartbeat.get("ts"))
        if heartbeat_ts is None or heartbeat_ts <= 0:
            try:
                heartbeat_ts = heartbeat_path.stat().st_mtime
            except OSError:
                heartbeat_ts = None
        heartbeat_age = (now - heartbeat_ts) if heartbeat_ts is not None else float("inf")
        fresh = -2 <= heartbeat_age <= stale_after
        game_state = heartbeat.get("state", "unknown")
        connected = fresh and game_state == "world"
        loading = fresh and game_state == "loading"

        status = "unknown"
        if connected:
            try:
                status, targets, snapshot_update = load_targets(targets_path)
                if snapshot_update is None or snapshot_update <= 0:
                    try:
                        snapshot_update = targets_path.stat().st_mtime
                    except OSError:
                        snapshot_update = None
                if status == "valid":
                    current_ids = {target.entity_id for target in targets}
                    for entity_id in current_ids:
                        seen[entity_id] = now
                    if previous_ids is not None:
                        for appeared in sorted(current_ids - previous_ids):
                            events.append(f"[appeared] Kibo ID {appeared}")
                        for disappeared in sorted(previous_ids - current_ids):
                            events.append(f"[disappeared] Kibo ID {disappeared}")
                        events[:] = events[-8:]
                    previous_ids = current_ids
                    last_targets = targets
                    last_snapshot_update = snapshot_update
            except (OSError, UnicodeError, ValueError):
                status = "unavailable"

        clear_screen()
        if connected:
            game_status = "Connected"
        elif loading:
            game_status = "Connected (loading)"
        else:
            game_status = "Disconnected / heartbeat stale"

        print("Azur Promilia Kibo Detector MVP")
        print(f"Game Status: {game_status}")
        if events:
            print("\nRecent changes:")
            for event in events:
                print(f"  {event}")
        if connected:
            if status == "valid":
                print(f"Detected Kibo: {len(last_targets)}")
                for index, target in enumerate(last_targets, 1):
                    print(f"\n[{index}] Kibo")
                    print(f"    Entity ID: {target.entity_id}")
                    print(f"    Position: X={target.x:.1f}, Y={target.y:.1f}, Z={target.z:.1f}")
                    print(f"    Last seen by CLI: {fmt_time(seen.get(target.entity_id))}")
                if not last_targets:
                    print("No special Kibo tips in the current snapshot.")
                print(f"Snapshot updated: {fmt_time(last_snapshot_update)}")
            elif status == "invalid":
                print("Target snapshot unavailable (mod could not read tips).")
            else:
                print("Waiting for a valid target snapshot.")
        else:
            print("No current target list is shown until the mod heartbeat is fresh.")
        print(f"Last update: {datetime.now().astimezone().strftime('%H:%M:%S')}")
        time.sleep(interval)


def main() -> int:
    parser = argparse.ArgumentParser(description="Read the local AzurLua Kibo Detector state.")
    parser.add_argument("--state-dir", help="AzurLua state/kibo.detector directory")
    parser.add_argument("--interval", type=float, default=0.5, help="Refresh interval in seconds")
    parser.add_argument("--stale-after", type=float, default=5.0, help="Heartbeat timeout in seconds")
    args = parser.parse_args()

    if args.interval < 0.1 or args.stale_after < 1:
        parser.error("--interval must be >= 0.1 and --stale-after must be >= 1")

    state_dir = resolve_state_dir(args.state_dir)
    try:
        if state_dir is None:
            print("Waiting for Kibo Detector. Start the game and enable kibo.detector. Ctrl+C to stop.")
        while state_dir is None:
            time.sleep(2)
            state_dir = resolve_state_dir(args.state_dir)
        run(state_dir, args.interval, args.stale_after)
    except KeyboardInterrupt:
        print("\nStopped.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
