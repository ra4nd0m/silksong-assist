"""Export the map marker icons from the player's own copy of Silksong.

Some icons are found by sprite name; others come from the collectable item assets
(their `icon` reference), which is how the inventory draws them.

Usage:
    MapIconExtractor.exe                      (auto-detect the Steam install)
    MapIconExtractor.exe --game "<game dir>"  (explicit install)
    MapIconExtractor.exe --out "<folder>"     (explicit output folder)

The icons are written to <game>/BepInEx/plugins/icons by default.
"""

import argparse
import glob
import os
import re
import sys

import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.50f1"

GAME_FOLDER = "Hollow Knight Silksong"
DEFAULT_GAME_PATHS = [
    os.path.join(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)"), "Steam", "steamapps", "common", GAME_FOLDER),
    os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Steam", "steamapps", "common", GAME_FOLDER),
    r"D:\SteamLibrary\steamapps\common" + "\\" + GAME_FOLDER,
    r"E:\SteamLibrary\steamapps\common" + "\\" + GAME_FOLDER,
    r"F:\SteamLibrary\steamapps\common" + "\\" + GAME_FOLDER,
]

STEAM_LIBRARY_FILES = [
    os.path.join(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)"), "Steam", "steamapps", "libraryfolders.vdf"),
    os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Steam", "steamapps", "libraryfolders.vdf"),
]

SPRITE_TARGETS = {
    "mask_shard": "Heart_Piece_01",
    "spool_fragment": "Inv_Hornet_Spool_0000_1_half",
    "memory_locket": "Charm_Notch",
    "memento": "hunter_nuu_memento_seal",
    "consumable": "I_rosary_necklace_0002_1_frayed",
    "relic": "Hornet_icon_0002_R_bone_record",
    "prompt_a": "PS4_button_skins_x",
    "prompt_b": "PS4_button_skins_circle",
    "prompt_x": "PS4_button_skins_square",
    "prompt_y": "PS4_button_skins_triangle",
}

# key -> item asset name whose inventory icon we want
ITEM_TARGETS = {
    "key": "Simple Key",
}


def is_game_dir(path):
    return bool(path) and os.path.isfile(os.path.join(path, "Hollow Knight Silksong.exe"))


def steam_libraries():
    found = []
    for vdf in STEAM_LIBRARY_FILES:
        if not os.path.isfile(vdf):
            continue
        try:
            text = open(vdf, encoding="utf-8", errors="ignore").read()
        except OSError:
            continue
        for match in re.finditer(r'"path"\s+"([^"]+)"', text):
            found.append(match.group(1).replace("\\\\", "\\"))
    return found


def find_game(explicit):
    if is_game_dir(explicit):
        return explicit
    if explicit:
        print(f"That does not look like a Silksong folder: {explicit}")

    from_env = os.environ.get("SILKSONG_DIR")
    if is_game_dir(from_env):
        return from_env

    candidates = list(DEFAULT_GAME_PATHS)
    for library in steam_libraries():
        candidates.append(os.path.join(library, "steamapps", "common", GAME_FOLDER))

    for candidate in candidates:
        if is_game_dir(candidate):
            return os.path.normpath(candidate)
    return None


def cab_of(name):
    if not name:
        return None
    if name.startswith("archive:/"):
        parts = name.split("/")
        if len(parts) >= 3:
            name = parts[-1]
    return name.split(".")[0]


def main():
    parser = argparse.ArgumentParser(description="Extract Silksong map marker icons from your own install.")
    parser.add_argument("--game", help="Silksong install folder")
    parser.add_argument("--out", help="output folder (default: <game>/BepInEx/plugins/icons)")
    args = parser.parse_args()
    interactive = len(sys.argv) == 1

    game = find_game(args.game)
    if game is None:
        print("Could not find Hollow Knight: Silksong.")
        print("Pass the folder explicitly, e.g.:")
        print(r'  MapIconExtractor.exe --game "C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong"')
        pause(interactive)
        return 2

    out = args.out or os.path.join(game, "BepInEx", "plugins", "icons")
    data = os.path.join(game, "Hollow Knight Silksong_Data")
    bundles_root = os.path.join(data, "StreamingAssets", "aa", "StandaloneWindows64")
    if not os.path.isdir(bundles_root):
        print(f"Game data missing at {bundles_root}")
        pause(interactive)
        return 2

    os.makedirs(out, exist_ok=True)
    print(f"game:   {game}")
    print(f"output: {out}")

    wanted = {name: key for key, name in SPRITE_TARGETS.items()}
    found = set()
    by_ref = {}

    sprite_count = 0
    load_errors = 0
    read_errors = 0
    first_error = None

    for path in glob.glob(os.path.join(bundles_root, "atlases_assets_assets", "**", "*.bundle"), recursive=True):
        try:
            env = UnityPy.load(path)
        except Exception as error:  # noqa: BLE001
            load_errors += 1
            if first_error is None:
                first_error = f"load {os.path.basename(path)}: {error}"
            continue

        for obj in env.objects:
            if obj.type.name != "Sprite":
                continue
            sprite_count += 1
            try:
                tree = obj.read_typetree()
            except Exception as error:  # noqa: BLE001
                read_errors += 1
                if first_error is None:
                    first_error = f"read {os.path.basename(path)}: {error}"
                continue

            name = tree.get("m_Name", "")
            by_ref[(cab_of(obj.assets_file.name), obj.path_id)] = (path, obj.path_id)

            key = wanted.get(name)
            if key is None or key in found:
                continue

            image = read_image(path, obj.path_id)
            if image is None:
                continue

            image.save(os.path.join(out, key + ".png"))
            found.add(key)
            print(f"  {key:15s} {name} ({image.size[0]}x{image.size[1]})")

    for path in glob.glob(os.path.join(bundles_root, "dataassets_assets_assets", "**", "*.bundle"), recursive=True):
        try:
            env = UnityPy.load(path)
        except Exception:  # noqa: BLE001
            continue

        for obj in env.objects:
            if obj.type.name != "MonoBehaviour":
                continue
            try:
                tree = obj.read_typetree()
            except Exception:  # noqa: BLE001
                continue

            item_name = tree.get("m_Name", "")
            key = next((k for k, n in ITEM_TARGETS.items() if n == item_name), None)
            if key is None or key in found:
                continue

            icon = tree.get("icon") or {}
            file_id = icon.get("m_FileID", 0)
            path_id = icon.get("m_PathID", 0)
            externals = getattr(obj.assets_file, "externals", []) or []
            if not (0 < file_id <= len(externals)):
                continue

            hit = by_ref.get((cab_of(externals[file_id - 1].name), path_id))
            if hit is None:
                continue

            image = read_image(hit[0], hit[1])
            if image is None:
                continue

            image.save(os.path.join(out, key + ".png"))
            found.add(key)
            print(f"  {key:15s} {item_name} ({image.size[0]}x{image.size[1]})")

    missing = (set(SPRITE_TARGETS) | set(ITEM_TARGETS)) - found
    if missing:
        print("missing:", ", ".join(sorted(missing)))
        print("The game may have changed; map markers fall back to coloured dots.")
    print(
        f"scanned {sprite_count} sprites; "
        f"bundle load errors {load_errors}, typetree read errors {read_errors}")
    if first_error:
        print(f"first error: {first_error}")
    print(f"done: {len(found)} icons written")
    pause(interactive)
    return 0


def pause(interactive):
    try:
        if interactive and sys.stdin is not None and sys.stdin.isatty():
            input("Press Enter to close...")
    except Exception:  # noqa: BLE001
        pass


def read_image(bundle_path, path_id):
    try:
        env = UnityPy.load(bundle_path)
        obj = next(o for o in env.objects if o.path_id == path_id and o.type.name == "Sprite")
        image = obj.read().image
        if image is None:
            print(f"  no image data in {os.path.basename(bundle_path)}", file=sys.stderr)
        return image
    except Exception as error:  # noqa: BLE001
        print(f"  image error in {os.path.basename(bundle_path)}: {error}", file=sys.stderr)
        return None


if __name__ == "__main__":
    sys.exit(main())
