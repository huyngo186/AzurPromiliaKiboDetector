"""Create a shareable Windows release in a fresh staging directory."""
import importlib.metadata
import configparser
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
PACKAGES = ROOT / "dependencies/packages/AzurLua-0.2.20-r1"
MODULE = ROOT / "mod/kibo.detector"
manifest = configparser.ConfigParser()
manifest.read(MODULE / "mod.ini", encoding="utf-8-sig")
VERSION = manifest["mod"]["version"]
RELEASE = ROOT / f"dist/KiboDetector-v{VERSION}-win64.zip"


def build(stage):
    subprocess.run([
        sys.executable, "-m", "PyInstaller", "--onedir", "--windowed", "--noupx",
        "--name", "KiboDetector", "--contents-directory", "app", "--log-level", "WARN",
        "--collect-data", "customtkinter", "--distpath", str(stage),
        "--workpath", str(stage / "work"), "--specpath", str(stage),
        str(ROOT / "tools/portable.py")
    ], cwd=ROOT, check=True)
    folder = stage / "KiboDetector"
    app = folder / "app"
    (app / "docs").mkdir()
    for name in ("map.html", "favicon.svg"):
        shutil.copyfile(ROOT / "docs" / name, app / "docs" / name)
    shutil.copyfile(ROOT / "docs/mapdata/maps.json", app / "maps.json")
    shutil.copyfile(PACKAGES / "AzurLua-0.2.20-Setup.exe", app / "AzurLua-Setup.exe")
    with ZipFile(app / "module.zip", "w", ZIP_DEFLATED) as archive:
        for name in ("mod.ini", "main.lua"):
            archive.write(MODULE / name, name)
    shutil.copyfile(ROOT / "docs/PORTABLE.txt", folder / "README.txt")
    licenses = app / "licenses"
    shutil.copytree(ROOT / "dependencies/licenses", licenses)
    for package in ("customtkinter", "darkdetect", "packaging"):
        for file in importlib.metadata.files(package) or []:
            if file.name.lower().startswith("license") and file.locate().is_file():
                shutil.copyfile(file.locate(), licenses / (package + "-" + file.name))
    shutil.copyfile(Path(sys.base_prefix) / "LICENSE.txt", licenses / "Python.txt")
    archive_path = stage / RELEASE.name
    with ZipFile(archive_path, "w", ZIP_DEFLATED, compresslevel=6) as archive:
        for path in sorted(folder.rglob("*")):
            if path.is_file() and path.name != ".DS_Store":
                archive.write(path, path.relative_to(stage))
    # Never include an existing installation, even if the maintainer ran the EXE in dist.
    RELEASE.parent.mkdir(exist_ok=True)
    archive_path.replace(RELEASE)
    print(f"Share this ZIP: {RELEASE} ({RELEASE.stat().st_size / 1048576:.1f} MiB)")


if __name__ == "__main__":
    work = ROOT / "build"
    work.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=work) as temp:
        build(Path(temp))
