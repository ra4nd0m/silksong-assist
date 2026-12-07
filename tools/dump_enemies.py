"""Dump every enemy, hazard and projectile prefab in the game to a searchable catalog.

Walks all Addressables bundles, records GameObjects that carry PlayMaker FSMs or
damage components, resolves their script class names across bundles, and writes
one JSON file per bundle plus an index.

Usage:
    python tools/dump_enemies.py --out F:/silksong_enemy_catalog
"""

import argparse
import collections
import glob
import json
import os
import sys

import UnityPy

UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.50f1"

GAME_DATA = os.environ.get(
    "SILKSONG_DATA",
    r"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong\Hollow Knight Silksong_Data",
)
BUNDLES = os.path.join(GAME_DATA, "StreamingAssets", "aa", "StandaloneWindows64")

# Field signatures, used when a script reference cannot be resolved.
HEALTH_FIELDS = {"hp", "enemyType", "deathEffects", "itemDrops"}
DAMAGE_FIELDS = {"damageDealt", "hazardType"}


def cab_of(name):
    if not name:
        return None
    if name.startswith("archive:/"):
        parts = name.split("/")
        if len(parts) >= 3:
            name = parts[-1]
    return name.split(".")[0]


def scan_bundle(path, script_index, records):
    try:
        env = UnityPy.load(path)
    except Exception as exc:  # noqa: BLE001
        print(f"  skip {os.path.basename(path)}: {exc}", file=sys.stderr)
        return

    bundle_name = os.path.basename(path)

    # Pass A: index MonoScripts and build per-file lookup tables.
    files = {}
    for obj in env.objects:
        if obj.type.name == "MonoScript":
            try:
                tree = obj.read_typetree()
            except Exception:  # noqa: BLE001
                continue
            cab = cab_of(obj.assets_file.name)
            script_index[(cab, obj.path_id)] = tree.get("m_ClassName", "")
            files.setdefault(cab, {})[obj.path_id] = ("script", tree.get("m_ClassName", ""))

    # Pass B: collect components per file, then GameObjects.
    component_maps = {}
    gameobjects = []
    for obj in env.objects:
        if obj.type.name == "GameObject":
            gameobjects.append(obj)
        elif obj.type.name in ("MonoBehaviour", "Rigidbody2D", "Collider2D", "BoxCollider2D",
                               "PolygonCollider2D", "CircleCollider2D", "EdgeCollider2D",
                               "CapsuleCollider2D", "CompositeCollider2D", "Animator"):
            cab = cab_of(obj.assets_file.name)
            component_maps.setdefault(cab, {})[obj.path_id] = obj

    def resolve(script_ref, cab, af):
        if not isinstance(script_ref, dict):
            return ""
        file_id = script_ref.get("m_FileID", 0)
        path_id = script_ref.get("m_PathID", 0)
        if file_id == 0:
            return script_index.get((cab, path_id), "")
        externals = getattr(af, "externals", []) or []
        if 0 < file_id <= len(externals):
            return script_index.get((cab_of(externals[file_id - 1].name), path_id), "")
        return ""

    for go_obj in gameobjects:
        try:
            go = go_obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue

        name = go.get("m_Name") or ""
        cab = cab_of(go_obj.assets_file.name)
        components = []
        for entry in go.get("m_Component") or []:
            pid = (entry.get("component") or {}).get("m_PathID")
            comp = component_maps.get(cab, {}).get(pid)
            if comp is None:
                continue
            if comp.type.name == "MonoBehaviour":
                try:
                    tree = comp.read_typetree()
                except Exception:  # noqa: BLE001
                    continue
                cls = resolve(tree.get("m_Script"), cab, comp.assets_file) or "MonoBehaviour"
                keys = set(tree.keys())
                components.append(
                    {
                        "type": cls,
                        "fields": sorted(k for k in keys if k not in ("m_GameObject", "m_Enabled", "m_Script", "m_Name")),
                        "fsm": tree.get("fsm") if isinstance(tree.get("fsm"), dict) else None,
                    }
                )
            else:
                components.append({"type": comp.type.name})

        if not components:
            continue

        has_fsm = any(c.get("fsm") for c in components)
        class_names = {c["type"] for c in components}
        field_union = {f for c in components for f in c.get("fields", [])}
        is_enemy = bool(class_names & {"HealthManager"}) or ("hp" in field_union and "enemyType" in field_union)
        is_damage = bool(class_names & {"DamageHero", "DamageEnemies"}) or bool(DAMAGE_FIELDS & field_union)

        if not (is_enemy or is_damage):
            continue

        record = {
            "name": name,
            "bundle": bundle_name,
            "kind": "enemy" if is_enemy else ("damage" if is_damage else "fsm"),
            "components": [
                {"type": c["type"], **({"fields": c["fields"]} if c.get("fields") else {})}
                for c in components
            ],
            "fsms": [],
        }

        for c in components:
            fsm = c.get("fsm")
            if not fsm:
                continue
            states = []
            for state in fsm.get("states") or []:
                action_names = (state.get("actionData") or {}).get("actionNames") or []
                states.append(
                    {
                        "name": state.get("name"),
                        "actions": [a.split(".")[-1] for a in action_names],
                        "transitions": [
                            {"to": t.get("toState"), "on": (t.get("fsmEvent") or {}).get("name")}
                            for t in state.get("transitions") or []
                            if isinstance(t, dict)
                        ],
                    }
                )
            record["fsms"].append({"name": fsm.get("name"), "states": states})

        if record["fsms"] or is_enemy or is_damage:
            records.append(record)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", default=r"F:\silksong_enemy_catalog")
    parser.add_argument("--limit", type=int, default=0, help="stop after N bundles (debug)")
    args = parser.parse_args()

    os.makedirs(args.out, exist_ok=True)

    paths = sorted(glob.glob(os.path.join(BUNDLES, "**", "*.bundle"), recursive=True))
    if args.limit:
        paths = paths[: args.limit]

    print(f"scanning {len(paths)} bundles -> {args.out}", flush=True)

    script_index = {}
    index = []
    for number, path in enumerate(paths, 1):
        records = []
        scan_bundle(path, script_index, records)
        if records:
            bundle = os.path.basename(path)
            with open(os.path.join(args.out, bundle + ".json"), "w", encoding="utf-8") as handle:
                json.dump(records, handle, indent=1)
            kinds = collections.Counter(r["kind"] for r in records)
            index.append({"bundle": bundle, "count": len(records), "kinds": dict(kinds)})

        if number % 50 == 0:
            print(f"  {number}/{len(paths)}", flush=True)

    with open(os.path.join(args.out, "index.json"), "w", encoding="utf-8") as handle:
        json.dump(
            {
                "bundles_scanned": len(paths),
                "bundles_with_objects": len(index),
                "objects": sum(entry["count"] for entry in index),
                "files": index,
            },
            handle,
            indent=1,
        )

    total = sum(entry["count"] for entry in index)
    print(f"done: {total} objects in {len(index)} files under {args.out}", flush=True)


if __name__ == "__main__":
    main()
