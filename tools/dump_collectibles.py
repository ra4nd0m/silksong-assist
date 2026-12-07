"""Dump every collectible pickup in the game to a small dataset.

For each scene bundle, records every CollectableItemPickup with:
  * the scene (bundle) name
  * the pickup's GameObject name, which is the ID used by the save file
  * the item asset it grants (name and script class), resolved across bundles
  * its world position in scene space, ready for the map projection

Usage:
    python tools/dump_collectibles.py --out F:/silksong_collectibles
"""

import argparse
import collections
import glob
import json
import os
import re
import sys

import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.50f1"

GRANT_OBJECT = re.compile(r"(heart piece|silk spool|silk heart)", re.IGNORECASE)
GRANT_ITEM = {
    "heart piece": "Mask Shard",
    "silk spool": "Spool Fragment",
    "silk heart": "Silk Heart",
}

GAME_DATA = os.environ.get(
    "SILKSONG_DATA",
    r"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong\Hollow Knight Silksong_Data",
)
BUNDLES = os.path.join(GAME_DATA, "StreamingAssets", "aa", "StandaloneWindows64")


def cab_of(name):
    if not name:
        return None
    if name.startswith("archive:/"):
        parts = name.split("/")
        if len(parts) >= 3:
            name = parts[-1]
    return name.split(".")[0]


def load_script_index():
    index = {}
    path = os.path.join(BUNDLES, "94696d22b6ed0a74097d1bd58feb4dce_monoscripts.bundle")
    env = UnityPy.load(path)
    for obj in env.objects:
        if obj.type.name == "MonoScript":
            try:
                tree = obj.read_typetree()
            except Exception:  # noqa: BLE001
                continue
            index[(cab_of(obj.assets_file.name), obj.path_id)] = tree.get("m_ClassName", "")
    return index


def load_asset_index(script_index):
    """Names and classes of every item asset in the data assets bundles."""
    index = {}
    for path in sorted(glob.glob(os.path.join(BUNDLES, "dataassets_assets_assets", "**", "*.bundle"),
                                  recursive=True)):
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
            index[(cab_of(obj.assets_file.name), obj.path_id)] = (
                tree.get("m_Name", ""),
                resolve_class(tree.get("m_Script"), obj.assets_file, script_index),
            )
    return index


def resolve_class(script_ref, assets_file, script_index):
    if not isinstance(script_ref, dict):
        return ""
    file_id = script_ref.get("m_FileID", 0)
    path_id = script_ref.get("m_PathID", 0)
    if file_id == 0:
        return ""
    externals = getattr(assets_file, "externals", []) or []
    if 0 < file_id <= len(externals):
        return script_index.get((cab_of(externals[file_id - 1].name), path_id), "")
    return ""


def resolve_ref(ref, assets_file, script_index, asset_index):
    """Resolve a cross-file object reference to (name, class) where possible."""
    if not isinstance(ref, dict):
        return ("", "")
    file_id = ref.get("m_FileID", 0)
    path_id = ref.get("m_PathID", 0)
    if file_id == 0 or path_id == 0:
        return ("", "")
    externals = getattr(assets_file, "externals", []) or []
    if 0 < file_id <= len(externals):
        return asset_index.get((cab_of(externals[file_id - 1].name), path_id), ("", ""))
    return ("", "")


def world_position(go_tree, objs):
    """Sum local positions up the parent chain (scenes keep transforms unrotated)."""
    position = (0.0, 0.0)
    transform_ref = None
    for entry in go_tree.get("m_Component") or []:
        component = entry.get("component") or {}
        obj = objs.get(component.get("m_PathID"))
        if obj is not None and obj.type.name == "Transform":
            transform_ref = obj
            break

    depth = 0
    while transform_ref is not None and depth < 64:
        depth += 1
        try:
            tree = transform_ref.read_typetree()
        except Exception:  # noqa: BLE001
            break
        local = tree.get("m_LocalPosition") or {}
        position = (position[0] + float(local.get("x", 0.0)),
                    position[1] + float(local.get("y", 0.0)))
        father = tree.get("m_Father") or {}
        if father.get("m_FileID", 0) != 0:
            break
        transform_ref = objs.get(father.get("m_PathID"))
    return position


def scene_size(env, objs, script_index):
    """The map projection divides world coordinates by the tilemap's size."""
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        try:
            tree = obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue
        if "width" in tree and "height" in tree and "layers" in tree:
            return (float(tree.get("width", 0)), float(tree.get("height", 0)))
    return (0.0, 0.0)


def scan_scene(path, script_index, asset_index):
    try:
        env = UnityPy.load(path)
    except Exception as exc:  # noqa: BLE001
        print(f"  skip {os.path.basename(path)}: {exc}", file=sys.stderr)
        return []

    objs = {obj.path_id: obj for obj in env.objects}
    scene = os.path.basename(path)[:-len(".bundle")]
    records = []

    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        try:
            tree = obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue
        if "item" not in tree or "persistent" not in tree:
            continue

        cls = resolve_class(tree.get("m_Script"), obj.assets_file, script_index)
        if "Pickup" not in cls and "Collectable" not in cls:
            continue

        go_ref = tree.get("m_GameObject") or {}
        go_obj = objs.get(go_ref.get("m_PathID"))
        if go_obj is None:
            continue
        try:
            go_tree = go_obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue

        item_name, item_class = resolve_ref(tree.get("item"), obj.assets_file, script_index, asset_index)
        position = world_position(go_tree, objs)

        records.append(
            {
                "scene": scene,
                "id": go_tree.get("m_Name", ""),
                "item": item_name,
                "itemClass": item_class,
                "pickupClass": cls,
                "x": round(position[0], 3),
                "y": round(position[1], 3),
            }
        )

    # Mask shards, spool fragments and silk hearts are not item pickups: they are
    # hovering sprites whose FSM grants the upgrade. Their GameObject name is the
    # persistent ID the save uses ("Heart Piece", "Silk Spool", "Silk Heart").
    seen = {(record["id"], record["x"], record["y"]) for record in records}
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        try:
            tree = obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue
        if not isinstance(tree.get("fsm"), dict):
            continue

        go_obj = objs.get((tree.get("m_GameObject") or {}).get("m_PathID"))
        if go_obj is None:
            continue
        try:
            go_tree = go_obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue

        name = go_tree.get("m_Name", "")
        if not GRANT_OBJECT.search(name):
            continue
        if re.search(r"memory|return|marker|control|audio|effect|particle", name, re.IGNORECASE):
            continue

        position = world_position(go_tree, objs)
        key = (name, round(position[0], 3), round(position[1], 3))
        if key in seen:
            continue
        seen.add(key)

        records.append(
            {
                "scene": scene,
                "id": name,
                "item": GRANT_ITEM.get(GRANT_OBJECT.search(name).group(1).lower(), name),
                "itemClass": "FsmGrant",
                "pickupClass": "FsmGrant",
                "x": round(position[0], 3),
                "y": round(position[1], 3),
            }
        )

    return records, scene_size(env, objs, script_index)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", default=r"F:\silksong_collectibles")
    parser.add_argument("--limit", type=int, default=0)
    args = parser.parse_args()

    os.makedirs(args.out, exist_ok=True)
    script_index = load_script_index()
    print(f"scripts: {len(script_index)}", flush=True)
    asset_index = load_asset_index(script_index)
    print(f"item assets: {len(asset_index)}", flush=True)

    paths = sorted(glob.glob(os.path.join(BUNDLES, "scenes_scenes_scenes", "*.bundle")))
    if args.limit:
        paths = paths[: args.limit]
    print(f"scanning {len(paths)} scenes", flush=True)

    index = []
    totals = collections.Counter()
    for number, path in enumerate(paths, 1):
        records, size = scan_scene(path, script_index, asset_index)
        for record in records:
            totals[record["itemClass"] or "(unresolved)"] += 1
        if records:
            with open(os.path.join(args.out, os.path.basename(path) + ".json"), "w", encoding="utf-8") as handle:
                json.dump(records, handle, indent=1)
            index.append(
                {
                    "scene": os.path.basename(path),
                    "count": len(records),
                    "sizeX": size[0],
                    "sizeY": size[1],
                }
            )
        if number % 25 == 0:
            print(f"  {number}/{len(paths)}", flush=True)

    with open(os.path.join(args.out, "index.json"), "w", encoding="utf-8") as handle:
        json.dump(
            {
                "scenes_scanned": len(paths),
                "scenes_with_pickups": len(index),
                "pickups": sum(entry["count"] for entry in index),
                "by_item_class": dict(totals),
                "files": index,
            },
            handle,
            indent=1,
        )

    print(f"done: {sum(e['count'] for e in index)} pickups in {len(index)} scenes", flush=True)
    for name, count in totals.most_common():
        print(f"   {count:5d}  {name}")


if __name__ == "__main__":
    main()
