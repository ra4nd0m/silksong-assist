"""Export the map marker icons (shard, spool, locket, memento) from the atlases.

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

TARGETS = {
    "mask_shard": "Heart_Piece_01",
    "spool_fragment": "Inv_Hornet_Spool_0000_1_half",
    "memory_locket": "Charm_Notch",
    "memento": "hunter_nuu_memento_seal",
}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    args = parser.parse_args()
    os.makedirs(args.out, exist_ok=True)

    wanted = {name: key for key, name in TARGETS.items()}
    found = set()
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
            key = wanted.get(name)
            if key is None or key in found:
                continue

            try:
                image = obj.read().image
            except Exception:  # noqa: BLE001
                continue
            if image is None:
                continue

            image.save(os.path.join(args.out, key + ".png"))
            found.add(key)
            print(f"{key}: {name} ({image.size[0]}x{image.size[1]})")

    missing = set(TARGETS) - found
    if missing:
        print("missing:", ", ".join(sorted(missing)))
    print(f"wrote {len(found)} icons to {args.out}")


if __name__ == "__main__":
    main()
