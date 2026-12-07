# Silksong Assist

A small BepInEx plugin aimed at arena combat: longer recovery windows, no damage
from bumping into enemies, optional stronger nail, and a slow-motion key for when
a wave goes sideways. Platforming is left alone by default.

## Requirements

- Hollow Knight: Silksong (Steam, Mono build)
- BepInEx 5.4.23.6 or newer in the game folder

## Install

Copy `SilksongAssist.dll` into:

```
<game folder>/BepInEx/plugins/
```

## Controls

- **Start + Select** on a gamepad, or **F8**: open the in-game menu (the game freezes).
- **D-pad / left stick**: move between rows.
- **Left / Right** (d-pad or keyboard): adjust the selected row.
- **A** (or Enter/Space): toggle the selected row.
- **X** (Square), or the checkbox: turn the selected hook on or off without losing its configured value.
- **B** (or Backspace/Esc): close.
- **L3** (left stick click), or **F9**: toggle slow motion in game.
- Mouse works too.

Both Start and Select keep their normal game meanings; the pause menu and
inventory are suppressed only while the combo is held or the menu is open.

## Config

Created on first launch at `<game folder>/BepInEx/config/elena.silksong.assist.cfg`.
Edit while the game is closed, or use the in-game menu.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Combat.DamageTakenMultiplier` | 1 | Scales damage from enemy attacks. Fractional results round up to 1 mask; 0 means enemy attacks do nothing. |
| `Combat.ImmuneToContactDamage` | true | Bodies stop hurting on touch. Separate attack hitboxes still hurt. |
| `Combat.AffectsPlatformingHazards` | false | Also apply the damage multiplier to spikes, acid, lava, steam, etc. |
| `Combat.InvulnerabilityMultiplier` | 2 | Length of the invincibility window after a hit. The main forgiveness knob. |
| `Combat.EnemyDamageMultiplier` | 1 | Damage Hornet deals; raise to clear crowds faster. |
| `Combat.EnemyRecoveryDelay` | 1.6 | Stretches enemy recovery/idle pauses, so attacks come less often. |
| `Combat.EnemyTelegraphSpeed` | 0.5 | Playback speed of enemy anticipation animations; 0.5 doubles reaction time. |
| `Combat.MinTelegraphSeconds` | 0.35 | Floor for how long a wind-up stays visible. |
| `Combat.ProjectileSpeed` | 0.55 | Speed multiplier for enemy projectiles and thrown attacks. |
| `Combat.*Enabled` | true | Master switch per hook (damage taken, invulnerability, enemy damage, recovery, telegraph, projectiles). The value is untouched while off. |
| `Debug.LogEnemyAnimations` | false | Log every enemy clip and FSM state, for wind-ups that still feel instant. |
| `SlowMo.Hotkey` | F9 | Keyboard key that toggles slow motion. Any `UnityEngine.KeyCode` name. |
| `SlowMo.Factor` | 0.5 | Time scale while slow motion is on. |
| `Menu.Hotkey` | F8 | Keyboard key that opens the menu. Any `UnityEngine.KeyCode` name. |

## Uninstall

Delete `SilksongAssist.dll` from `BepInEx/plugins`, or remove BepInEx entirely
(`winhttp.dll`, `doorstop_config.ini`, the `BepInEx` folder).

## Build

```
dotnet build -c Release
```

The project references the game's own assemblies via the `GameDir` property in
`SilksongAssist.csproj`.
