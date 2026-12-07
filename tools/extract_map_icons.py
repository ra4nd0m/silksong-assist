"""Export the map marker icons from the game's sprite atlases.

Some icons are found by sprite name; others are taken from the collectable item
assets (their `icon` reference), which is how the inventory draws them.

Usage:
    python tools/extract_map_icons.py --out "<game>/BepInEx/plugins/icons"
"""

import argparse
import glob
import os

import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.50f1"

GAME_DATA = os.environ.get(
    "SILKSONG_DATA",
    r"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong\Hollow Knight Silksong_Data",
)
BUNDLES = os.path.join(GAME_DATA, "StreamingAssets", "aa", "StandaloneWindows64")

SPRITE_TARGETS = {
    "mask_shard": "Heart_Piece_01",
    "spool_fragment": "Inv_Hornet_Spool_0000_1_half",
    "memory_locket": "Charm_Notch",
    "memento": "hunter_nuu_memento_seal",
    "consumable": "I_rosary_necklace_0002_1_frayed",
    "relic": "Hornet_icon_0002_R_bone_record",
}

# key -> item asset name whose inventory icon we want
ITEM_TARGETS = {
    "key": "Simple Key",
}


def cab_of(name):
    if not name:
        return None
    if name.startswith("archive:/"):
        parts = name.split("/")
        if len(parts) >= 3:
            name = parts[-1]
    return name.split(".")[0]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    args = parser.parse_args()
    os.makedirs(args.out, exist_ok=True)

    wanted = {name: key for key, name in SPRITE_TARGETS.items()}
    found = set()
    by_name = {}
    by_ref = {}

    for path in glob.glob(os.path.join(BUNDLES, "atlases_assets_assets", "**", "*.bundle"), recursive=True):
        try:
            env = UnityPy.load(path)
        except Exception:  # noqa: BLE001
            continue

        for obj in env.objects:
            if obj.type.name != "Sprite":
                continue
            try:
                tree = obj.read_typetree()
            except Exception:  # noqa: BLE001
                continue

            name = tree.get("m_Name", "")
            by_name.setdefault(name, (path, obj.path_id))
            by_ref[(cab_of(obj.assets_file.name), obj.path_id)] = (path, obj.path_id)

            key = wanted.get(name)
            if key is None or key in found:
                continue

            image = read_image(path, obj.path_id)
            if image is None:
                continue

            image.save(os.path.join(args.out, key + ".png"))
            found.add(key)
            print(f"{key}: sprite {name} ({image.size[0]}x{image.size[1]})")

    # Item icons, resolved through the collectable item assets.
    for path in glob.glob(os.path.join(BUNDLES, "dataassets_assets_assets", "**", "*.bundle"), recursive=True):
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

            image.save(os.path.join(args.out, key + ".png"))
            found.add(key)
            print(f"{key}: item {item_name} ({image.size[0]}x{image.size[1]})")

    missing = (set(SPRITE_TARGETS) | set(ITEM_TARGETS)) - found
    if missing:
        print("missing:", ", ".join(sorted(missing)))
    print(f"wrote {len(found)} icons to {args.out}")


def read_image(bundle_path, path_id):
    try:
        env = UnityPy.load(bundle_path)
        obj = next(o for o in env.objects if o.path_id == path_id and o.type.name == "Sprite")
        return obj.read().image
    except Exception:  # noqa: BLE001
        return None


if __name__ == "__main__":
    main()
