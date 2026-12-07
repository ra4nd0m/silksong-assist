"""Offline scan of Silksong assets for enemy wind-up vocabulary.

Reads the Addressables bundles with UnityPy and reports:
  * every tk2d animation clip name
  * every PlayMaker FSM state name, with the actions in that state

The point is to find wind-up states that the plugin's name patterns miss,
without having to walk the whole game by hand.

Usage:
    python tools/scan_assets.py --animations
    python tools/scan_assets.py --fsm --templates
    python tools/scan_assets.py --fsm --scenes        # slow, ~2.4 GB

Outputs tools/scan-report.json and a short summary on stdout.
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

GAME_DATA = os.environ.get(
    "SILKSONG_DATA",
    r"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong\Hollow Knight Silksong_Data",
)
BUNDLES = os.path.join(GAME_DATA, "StreamingAssets", "aa", "StandaloneWindows64")

ATTACK_WORDS = re.compile(
    r"attack|slash|stab|lunge|charge|roll|spit|shoot|fire|bite|swipe|strike|pounce|leap|dash|"
    r"slam|smash|swing|throw|cast|hammer|club|claw|sting|beam|burst|summon",
    re.IGNORECASE,
)
ANTIC_WORDS = re.compile(
    r"antic|windup|wind up|telegraph|tell|prep|ready|raise|aim|gather",
    re.IGNORECASE,
)
BENIGN_WORDS = re.compile(
    r"check|range|test|idle|pause|recover|walk|patrol|search|alert|turn|land|fall",
    re.IGNORECASE,
)


def bundle_paths(kind):
    return sorted(glob.glob(os.path.join(BUNDLES, kind + "*.bundle")))


def scan_animations(clip_names):
    for path in bundle_paths("tk2danimations_assets"):
        try:
            env = UnityPy.load(path)
        except Exception as exc:  # noqa: BLE001
            print(f"  skip {os.path.basename(path)}: {exc}", file=sys.stderr)
            continue

        for obj in env.objects:
            if obj.type.name != "MonoBehaviour":
                continue
            try:
                tree = obj.read_typetree()
            except Exception:  # noqa: BLE001
                continue

            clips = tree.get("clips")
            if not isinstance(clips, list):
                continue
            for clip in clips:
                if isinstance(clip, dict) and clip.get("name"):
                    clip_names.add(clip["name"])


def scan_fsm(paths, states, actions_by_state, transitions_by_state):
    for path in paths:
        try:
            env = UnityPy.load(path)
        except Exception as exc:  # noqa: BLE001
            print(f"  skip {os.path.basename(path)}: {exc}", file=sys.stderr)
            continue

        for obj in env.objects:
            if obj.type.name != "MonoBehaviour":
                continue
            try:
                tree = obj.read_typetree()
            except Exception:  # noqa: BLE001
                continue

            fsm = tree.get("fsm")
            if not isinstance(fsm, dict):
                continue

            fsm_name = fsm.get("name") or tree.get("m_Name") or ""
            for state in fsm.get("states") or []:
                name = state.get("name")
                if not name:
                    continue
                states[name] += 1
                action_names = (state.get("actionData") or {}).get("actionNames") or []
                short = [a.split(".")[-1] for a in action_names]
                key = (fsm_name, name)
                actions_by_state.setdefault(key, set()).add(tuple(short))
                targets = tuple(
                    t.get("toState")
                    for t in state.get("transitions") or []
                    if isinstance(t, dict) and t.get("toState")
                )
                transitions_by_state.setdefault(key, set()).add(targets)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--animations", action="store_true")
    parser.add_argument("--fsm", action="store_true")
    parser.add_argument("--templates", action="store_true", help="fsmtemplates bundles")
    parser.add_argument("--scenes", action="store_true", help="scene bundles (slow)")
    parser.add_argument("--out", default=os.path.join("tools", "scan-report.json"))
    args = parser.parse_args()

    clip_names = set()
    states = collections.Counter()
    actions_by_state = {}
    transitions_by_state = {}

    if args.animations:
        print("scanning animation clips...")
        scan_animations(clip_names)

    if args.fsm:
        paths = []
        if args.templates:
            paths += bundle_paths("fsmtemplates_assets")
        if args.scenes:
            paths += sorted(glob.glob(os.path.join(BUNDLES, "scenes_scenes_scenes", "*.bundle")))

        print(f"scanning {len(paths)} FSM bundles...")
        for index, path in enumerate(paths, 1):
            scan_fsm([path], states, actions_by_state, transitions_by_state)
            if index % 25 == 0:
                print(f"  {index}/{len(paths)}")

    candidates = sorted(
        name for name in clip_names if ATTACK_WORDS.search(name) and not ANTIC_WORDS.search(name)
    )
    matched = sorted(name for name in clip_names if ANTIC_WORDS.search(name))

    state_candidates = collections.Counter(
        (name, count) for name, count in states.items() if ATTACK_WORDS.search(name) and not ANTIC_WORDS.search(name)
    )
    state_matched = sorted(name for name in states if ANTIC_WORDS.search(name))

    # Mirrors the plugin: a state counts as a wind-up when one of its transitions
    # leads into an attack state, unless it is the attack (or plain idle) itself.
    structural = collections.Counter()
    for (fsm, state), targetsets in transitions_by_state.items():
        if ANTIC_WORDS.search(state) or ATTACK_WORDS.search(state) or BENIGN_WORDS.search(state):
            continue
        if any(ATTACK_WORDS.search(target) for targets in targetsets for target in targets):
            structural[state] += 1

    report = {
        "clip_count": len(clip_names),
        "clips_matching_anticipation": matched,
        "clips_attackish_without_anticipation": candidates,
        "fsm_state_count": len(states),
        "states_matching_anticipation": state_matched,
        "structural_anticipations": sorted(structural),
        "states_attackish_without_anticipation": [
            {"state": name, "count": count} for name, count in state_candidates.most_common()
        ],
        "actions_by_state": {
            f"{fsm}::{state}": sorted("|".join(actions) for actions in combos)
            for (fsm, state), combos in actions_by_state.items()
            if ATTACK_WORDS.search(state)
        },
    }

    os.makedirs(os.path.dirname(args.out) or ".", exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=1)

    print(f"clips: {report['clip_count']}, anticipation clips: {len(matched)}")
    print(f"fsm states: {report['fsm_state_count']}, anticipation states: {len(state_matched)}")
    print(f"structural anticipations (caught by transitions, not names): {len(structural)}")
    print("examples:", ", ".join(list(structural)[:25]))
    print("unmatched attack-ish clips:")
    for name in candidates[:40]:
        print("  ", name)
    print("unmatched attack-ish states:")
    for entry in report["states_attackish_without_anticipation"][:40]:
        print(f"   {entry['state']}  x{entry['count']}")
    print(f"report written to {args.out}")


if __name__ == "__main__":
    main()
