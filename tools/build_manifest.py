"""Build a wind-up manifest from the dumped enemy catalog.

Reads the per-bundle JSON produced by dump_enemies.py and classifies every FSM
state offline: anticipation, attack, recovery. The result is an exact lookup table
the mod can use instead of guessing from names at runtime.

Usage:
    python tools/build_manifest.py --catalog F:/silksong_enemy_catalog \
        --out data/windup_manifest.json
"""

import argparse
import glob
import json
import os
import re

ATTACK = re.compile(
    r"attack|slash|stab|lunge|charge|roll|spit|shoot|fire|bite|swipe|strike|pounce|"
    r"leap|dash|slam|smash|swing|throw|cast|hammer|club|claw|sting|beam|burst",
    re.IGNORECASE,
)
BENIGN = re.compile(r"check|range|test|idle|pause|recover|walk|patrol|search|alert|turn|land|fall", re.IGNORECASE)
ANTICIPATION = re.compile(r"antic|windup|wind up|telegraph|tell|prep|ready|raise|aim|gather", re.IGNORECASE)
APPEARING = re.compile(r"spawn|appear|emerge|birth|awaken|wake|rise|hatch|dormant|sleep|unfurl|roost|intro", re.IGNORECASE)
RECOVERY = re.compile(r"recover|pause|cooldown|cool down|breather", re.IGNORECASE)
# Names that look like attacks but are really phase markers or wind-ups.
NOT_ATTACK = re.compile(r"\b(end|start|type|dir|pos|to|pullback|antic|windup)\b", re.IGNORECASE)
# Guard or cleanup states that structurally lead into attacks but never telegraph.
NOT_ANTICIPATION = re.compile(r"^(can end|stop|end)\b|\bend$", re.IGNORECASE)

CLONE = re.compile(r"\(Clone\)$")
NUMBERED = re.compile(r" \(\d+\)$")


def normalise(name):
    name = CLONE.sub("", name or "")
    return NUMBERED.sub("", name).strip()


def classify(fsm):
    states = fsm.get("states") or []
    attacks = set()
    for state in states:
        name = state.get("name") or ""
        if (name
                and ATTACK.search(name)
                and not BENIGN.search(name)
                and not APPEARING.search(name)
                and not ANTICIPATION.search(name)
                and not NOT_ATTACK.search(name)):
            attacks.add(name)

    anticipation, recovery = set(), set()
    for state in states:
        name = state.get("name") or ""
        if not name or APPEARING.search(name) or NOT_ANTICIPATION.search(name):
            continue
        if RECOVERY.search(name):
            recovery.add(name)
            continue
        if name in attacks or BENIGN.search(name):
            continue
        if ANTICIPATION.search(name):
            anticipation.add(name)
            continue
        for transition in state.get("transitions") or []:
            if (transition.get("to") or "") in attacks:
                anticipation.add(name)
                break

    return sorted(anticipation), sorted(attacks), sorted(recovery)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--catalog", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args()

    enemies = {}
    fsms_seen = 0
    with_anticipation = set()

    for path in sorted(glob.glob(os.path.join(args.catalog, "*.bundle.json"))):
        try:
            entries = json.load(open(path, encoding="utf-8"))
        except Exception as error:  # noqa: BLE001
            print(f"skip {os.path.basename(path)}: {error}")
            continue

        for entry in entries:
            if entry.get("kind") != "enemy":
                continue

            name = normalise(entry.get("name"))
            if not name:
                continue

            slots = enemies.setdefault(name, {})
            found_here = False
            for fsm in entry.get("fsms") or []:
                fsm_name = fsm.get("name") or ""
                anticipation, attacks, recovery = classify(fsm)
                if not (anticipation or attacks or recovery):
                    continue

                fsms_seen += 1
                found_here = found_here or bool(anticipation)
                slot = slots.setdefault(fsm_name, {"anticipation": [], "attack": [], "recovery": []})
                slot["anticipation"] = sorted(set(slot["anticipation"]) | set(anticipation))
                slot["attack"] = sorted(set(slot["attack"]) | set(attacks))
                slot["recovery"] = sorted(set(slot["recovery"]) | set(recovery))

            if found_here:
                with_anticipation.add(name)

    total_fsms = sum(len(v) for v in enemies.values())
    with_any = sum(1 for v in enemies.values() if v)

    payload = {
        "version": 1,
        "enemies": {k: v for k, v in enemies.items() if v},
    }

    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(payload, handle, ensure_ascii=False, sort_keys=True, separators=(",", ":"))

    size = os.path.getsize(args.out)
    print(f"enemies: {with_any}, with anticipation: {len(with_anticipation)}, fsms: {total_fsms}")
    print(f"wrote {args.out} ({size / 1024:.0f} KB)")


if __name__ == "__main__":
    main()
