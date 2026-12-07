"""Turn the collectible dump into the single dataset the plugin loads.

Usage:
    python tools/export_dataset.py --src F:/silksong_collectibles \
        --out "<game>/BepInEx/plugins/collectibles.json"
"""

import argparse
import glob
import json
import os


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--src", default=r"F:\silksong_collectibles")
    parser.add_argument("--out", required=True)
    args = parser.parse_args()

    index = json.load(open(os.path.join(args.src, "index.json"), encoding="utf-8"))
    sizes = {entry["scene"]: entry for entry in index.get("files", [])}

    records = []
    for path in sorted(glob.glob(os.path.join(args.src, "*.bundle.json"))):
        scene_bundle = os.path.basename(path)[: -len(".bundle.json")]
        meta = sizes.get(scene_bundle + ".bundle", {})
        for record in json.load(open(path, encoding="utf-8")):
            records.append(
                {
                    "scene": scene_bundle,
                    "id": record["id"],
                    "item": record["item"],
                    "itemClass": record["itemClass"],
                    "x": record["x"],
                    "y": record["y"],
                    "sizeX": meta.get("sizeX", 0),
                    "sizeY": meta.get("sizeY", 0),
                }
            )

    os.makedirs(os.path.dirname(args.out) or ".", exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(records, handle, separators=(",", ":"))
    print(f"wrote {len(records)} placements to {args.out}")


if __name__ == "__main__":
    main()
