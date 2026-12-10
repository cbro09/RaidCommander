"""Installs Raid Commander into Kenshi\\mods\\RaidCommander, and optionally writes the shareable zip.

Copies every file the mod ships: the package in dist/ (DLLS: the entry RaidCommander.dll, the two builds RaidCommander.Classic.dll and
RaidCommander.Modern.dll, the Meitou.Modding.dll shim, meitou.json) and SHIPPED from the source folder. The settings live on the game's own Mod
settings page (meitou.user.json), so there is no settings file. Refuses while the game runs (it holds the DLLs open).

    python3 tools/install.py                   # into the Kenshi folder the Meitou launcher uses (launcher.json), from WSL or Windows
    python3 tools/install.py --kenshi PATH     # another Kenshi folder
    python3 tools/install.py --zip PATH.zip    # also write the shareable zip (a RaidCommander folder with the same files)
Package first: python3 ../_dual/package.py RaidCommander (builds both layouts into dist/, MeitouMods/_dual/README.md)
"""
import argparse, json, os, pathlib, shutil, subprocess, sys, zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
DIST = ROOT / "dist"
DLLS = ["RaidCommander.dll", "RaidCommander.Classic.dll", "RaidCommander.Modern.dll", "Meitou.Modding.dll", "meitou.json"]
SHIPPED = ["RaidCommander.mod", "README.txt"]


def windows_path(path: str) -> pathlib.Path:
    """A Windows path as this Python sees it (E:\\x -> /mnt/e/x under WSL)."""
    if os.name == "nt" or len(path) < 2 or path[1] != ":":
        return pathlib.Path(path)
    return pathlib.Path("/mnt") / path[0].lower() / path[3:].replace("\\", "/")


def launcher_folder() -> pathlib.Path | None:
    candidates = []
    if os.environ.get("LOCALAPPDATA"):
        candidates.append(pathlib.Path(os.environ["LOCALAPPDATA"]) / "Meitou")
    candidates += sorted(pathlib.Path("/mnt/c/Users").glob("*/AppData/Local/Meitou")) if pathlib.Path("/mnt/c/Users").exists() else []
    return next((c for c in candidates if (c / "launcher.json").exists()), None)


def kenshi_folder() -> pathlib.Path:
    folder = launcher_folder()
    if folder is None:
        sys.exit("Meitou's launcher.json not found: pass --kenshi")
    path = json.loads((folder / "launcher.json").read_text(encoding="utf-8-sig")).get("KenshiPath")
    if not path:
        sys.exit("launcher.json has no KenshiPath: pass --kenshi")
    return windows_path(path)


def game_running() -> bool:
    tasklist = "tasklist" if os.name == "nt" else "/mnt/c/Windows/System32/tasklist.exe"
    try:
        out = subprocess.run([tasklist], capture_output=True, text=True, check=True).stdout.lower()
    except (OSError, subprocess.CalledProcessError):
        return False
    return "meitouclient.exe" in out


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--kenshi", help="the Kenshi folder (default: the launcher's)")
    parser.add_argument("--zip", help="also write the shareable zip here")
    args = parser.parse_args()
    built = [f for f in DLLS if not (DIST / f).exists()]
    if built:
        sys.exit(f"missing from {DIST}: {', '.join(built)}: package first (python3 ../_dual/package.py RaidCommander)")
    missing = [f for f in SHIPPED if not (ROOT / f).exists()]
    if missing:
        sys.exit(f"missing from the source folder: {', '.join(missing)}")
    if game_running():
        sys.exit("the game is running: close it first (it holds the RaidCommander DLLs open)")

    target = (windows_path(args.kenshi) if args.kenshi else kenshi_folder()) / "mods" / "RaidCommander"
    target.mkdir(parents=True, exist_ok=True)
    for f in DLLS:
        shutil.copy2(DIST / f, target / f)
    for f in SHIPPED:
        shutil.copy2(ROOT / f, target / f)
    print(f"installed into {target} ({len(DLLS) + len(SHIPPED)} files)")

    if args.zip:
        zip_path = windows_path(args.zip)
        with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
            for f in DLLS:
                z.write(DIST / f, f"RaidCommander/{f}")
            for f in SHIPPED:
                z.write(ROOT / f, f"RaidCommander/{f}")
        print(f"wrote {zip_path}")


if __name__ == "__main__":
    main()
