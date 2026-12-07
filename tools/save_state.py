"""Read a Silksong save file into a plain JSON summary.

The save is a 25-byte header, a base64 AES-ECB payload with a key that ships in
the game binaries, and a trailing byte. Everything else is plain JSON.

Usage:
    python tools/save_state.py --save "<path to user1.dat>" --out state.json
"""

import argparse
import base64
import json
import os

from Crypto.Cipher import AES

SAVE_KEY = b"UKu52ePUBwetZ9wNX88o54dnfKRu0T1l"
DEFAULT_SAVE_DIR = os.path.join(
    os.environ.get("USERPROFILE", ""),
    "AppData",
    "LocalLow",
    "Team Cherry",
    "Hollow Knight Silksong",
)


def decrypt(path):
    raw = open(path, "rb").read()
    payload = raw[25:len(raw) - 1]
    cipher = AES.new(SAVE_KEY, AES.MODE_ECB)
    decrypted = cipher.decrypt(base64.b64decode(payload))
    decrypted = decrypted[:-decrypted[-1]]
    return json.loads(decrypted.decode("utf-8"))


def summarise(data):
    player = data.get("playerData", {})
    scene_data = data.get("sceneData", {})

    persistent = {}
    for entry in (scene_data.get("persistentBools", {}) or {}).get("serializedList", []) or []:
        scene = entry.get("SceneName", "")
        identifier = entry.get("ID", "")
        persistent.setdefault(scene, {})[identifier] = bool(entry.get("Value", False))

    collectables = []
    for entry in (player.get("Collectables", {}) or {}).get("savedData", []) or []:
        collectables.append(
            {
                "name": entry.get("Name", ""),
                "amount": (entry.get("Data", {}) or {}).get("Amount", 0),
            }
        )

    mementos = [
        entry.get("Name", "")
        for entry in (player.get("MementosDeposited", {}) or {}).get("savedData", []) or []
    ]

    return {
        "counters": {
            "heartPieces": player.get("heartPieces", 0),
            "silkSpoolParts": player.get("silkSpoolParts", 0),
            "silkRegenMax": player.get("silkRegenMax", 0),
            "silkMax": player.get("silkMax", 0),
            "maxHealthBase": player.get("maxHealthBase", 0),
        },
        "collectables": collectables,
        "mementos": mementos,
        "persistent": persistent,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--save", required=True)
    parser.add_argument("--out", default="save-state.json")
    args = parser.parse_args()

    data = decrypt(args.save)
    summary = summarise(data)
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(summary, handle, indent=1)
    print(
        f"scenes with persistent data: {len(summary['persistent'])}, "
        f"collectables: {len(summary['collectables'])}, mementos: {len(summary['mementos'])}"
    )
    print(f"counter check: {summary['counters']}")
    print(f"written {args.out}")


if __name__ == "__main__":
    main()
