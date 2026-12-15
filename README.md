# Silksong Assist

An accessibility mod for Hollow Knight: Silksong, built around one specific
problem: arena combat, not platforming. Every hook has its own master switch, so
it can be turned off without losing the value it was tuned to.

## Requirements

- Hollow Knight: Silksong (Steam, Mono build)
- BepInEx 5.4.23.6 or newer in the game folder

## Install

Copy `SilksongAssist.dll`, `SilksongCore.dll`, `SilksongCompanion.dll`,
`windup_manifest.json` and the `Localization` folder into
`<game folder>/BepInEx/plugins/`, start the game once, then edit
`BepInEx/config/elena.silksong.assist.cfg` or use the in-game menu.

## Controls

- **Start + Select** (gamepad) or **F8**: open the menu. The game freezes and
  game input is disabled while it is open.
- **D-pad / left stick**: move between rows.
- **Left / Right**: adjust the selected value.
- **A** (or Enter/Space): toggle a setting, open the tool codex row, or fold/unfold a section header.
- **X** (Square), or the row checkbox: turn the selected hook on or off,
  keeping its configured value.
- **Y** (Triangle) or **R**: reset the selected setting to its default.
- **B** (or Backspace/Esc): close, or step back out of the codex.
- **L3** (left stick click) or **F9**: toggle slow motion.
- Mouse works too: hover selects a row, double-click its label to switch that hook.

## A Note on Accessibility

I love Silksong. I love its world, its combat, its exploration, and the freedom to experiment with different builds.

But I firmly believe accessibility should have been part of the game from day one.

Difficulty is a design choice. Accessibility is about giving people the means to experience that design. Some players need longer reaction windows, less visual clutter, or more forgiving combat timing. Telling them to "git gud" solves nothing.

And telling players to rely on mods is hardly an answer. Console players don't have that luxury, and nobody should need technical knowledge to make a game accessible.

Building a house with nothing but stairs and telling someone who needs a ramp to install one themselves doesn't make the house accessible.

Silksong Assist exists because these options should have been there from the beginning.

Play however you want. The challenge is yours to choose.

## What it does

**Survivability** - incoming enemy damage scales down, body contact stops
hurting (only while the enemy is *not* mid-attack, so swings still connect),
spikes and other platforming hazards are left alone by default, and the
invincibility window after a hit can be stretched.

**Enemy pacing** - recovery pauses between attacks are stretched, wind-up
animations play slower (detected by name *and* by FSM structure, so enemies with
bespoke telegraph names are covered), and attack swings themselves can be slowed
for enemies whose wind-up is baked into the attack animation.

**Projectiles** - a share of enemy projectile spawns can be skipped outright,
and the ones that do spawn fly slower with the same arc and reach (launch
velocity scaled by k, gravity by k²). Projectiles driven purely by PlayMaker
velocity actions and projectiles that are plain bouncing rigidbodies are both
handled.

**Silk** - silk earned from landing hits scales with a separate multiplier, so a
damage multiplier does not starve the spool. Passive regeneration is deliberately
excluded.

**Slow motion** - a toggled time scale via the game's own `TimeManager`, so
pause and cutscenes keep working.

**Enemy health bars** - a small bar with hp/max under nearby enemies, and a wider
one with the name under bosses that a `BossSceneController` lists. Maximum health
is remembered per enemy, and the bars only appear for things already on screen.

**Reduced flashes (experimental)** - sprite hit, pickup and effect flashes are scaled down rather
than removed, so feedback is still visible without the strobe. The multiplier
covers `SpriteFlash`, shared-material flash groups, the full-screen white flash
(`SimpleSpriteFade`) and the bench-rest flash.

**Quality of life** - healing costs a share of the spool based on missing masks,
single-silk abilities are free, tools can be swapped anywhere, delivery wishes stop
their failure clock, the quick map updates on open when you carry the Quill, your
rosaries survive death, and shop and station prices can be scaled. Each one is a
separate switch.

**Collapsible sections** - every section header can be folded, so a short list of
the parts you care about stays reachable without scrolling past the rest.

**Presets** - Save preset writes every current value to a JSON file in
`plugins/presets`. Load preset cycles that folder with left/right and applies the
chosen file with A, so a set of settings can be swapped or shared as one file.

**Localisation** - interface strings come from `plugins/Localization/<code>.json`,
keyed by the English text. `auto` follows the game's language; a missing file or
entry simply falls back to English. Russian ships as the first translation.

**Tool codex** - a read-only page in the menu listing every tool's damage, damage
effects (shredding, spearing, searing), poison and zap ticks, silk cost, cooldown
and capacity, plus your current nail damage, crest and equipped tools. Values are
read live from the game, so crest and upgrade changes show up immediately.

**Progress companion** - a separate plugin, `SilksongCompanion.dll`, adds a
Progress tab to the same menu: missing and found counts for pickups, relics,
mementos, tools and quest items, broken down by area with the game's localised
zone names. It reads the save file and the embedded placement data without
hooking combat, so it can be removed without affecting the assist.

**Map overlay** - markers on the full map for mask shards, spool fragments and
memory lockets, drawn in the same space as the compass. Hornet's own position is
shown there as well, so the Compass tool slot stays free. Placement
data is extracted from the game's own assets; found-state is read live from the
save file, so collected and uncollected can be shown separately (map-o-matic
mode). A legend appears while markers are visible.

Mementos are deliberately not on the map: they are earned (race prizes, gifts,
quest rewards) rather than found at a fixed place, and the game reuses pickup
objects across travelling NPC stops, so location markers would lie.

Valuables (rosary and shard stashes, Pale Oil, Bellhome upgrades), relics and keys
are available as optional layers, off by default. Quest deliverables stay out for
the same reason as mementos: they are dropped, gifted or sold rather than placed.

Out of scope on purpose: threat indicators and instant retry (both add more
moving parts than they remove), and a global enemy speed multiplier (slow motion
covers the useful half without desyncing FSM timers).

## Config

`BepInEx/config/elena.silksong.assist.cfg` - every value is also editable in the
menu. Values are kept when a hook's master switch is off.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Combat.ImmuneToContactDamage` | true | Bodies stop hurting on touch; swings still do. |
| `Combat.DamageTakenMultiplier` | 1 | Scales damage from enemy attacks. |
| `Combat.DamageTakenEnabled` | true | Master switch for the above. |
| `Combat.AffectsPlatformingHazards` | false | Also scale spikes, acid, lava, steam. |
| `Combat.InvulnerabilityMultiplier` | 2 | Length of the post-hit invincibility window. |
| `Combat.InvulnerabilityEnabled` | true | Master switch. |
| `Combat.EnemyDamageMultiplier` | 1 | Damage dealt to enemies. |
| `Combat.EnemyDamageEnabled` | true | Master switch. |
| `Combat.SilkGainMultiplier` | 1 | Silk earned from hits. Regeneration is excluded. |
| `Combat.SilkGainEnabled` | true | Master switch. |
| `Combat.DropMultiplier` | 1 | Rosaries and shell shards picked up. |
| `Combat.DropMultiplierEnabled` | true | Master switch. |
| `Combat.HealthBarsEnabled` | true | Draw health bars under nearby enemies. |
| `Combat.HealthBarScale` | 1 | Size multiplier for the bars. |
| `Combat.HealthBarsOnlyDamaged` | false | Only show a bar once the enemy is hit. |
| `Combat.HealthBarBosses` | true | Wider bar, with the name, for boss health managers. |
| `Combat.HealthBarNumbers` | true | Show hp/max on the small bars. |
| `Accessibility.ReduceFlashes` | true | Scale down sprite hit/pickup/effect flashes. Experimental. |
| `Accessibility.FlashStrength` | 0.4 | Brightness multiplier for those flashes. 1 = vanilla. |
| `Quality of life.CheapHealing` | true | Healing cost scales with how many masks you are missing. |
| `Quality of life.FreeOneSilkAbilities` | true | Single-silk abilities cost nothing. |
| `Quality of life.EquipAnywhere` | true | Change tools and crests without a bench. |
| `Quality of life.NoDeliveryTimers` | true | Delivery wishes have no failure clock. |
| `Quality of life.InstantMapUpdates` | true | Quick map updates on open when carrying the Quill. |
| `Quality of life.KeepRosariesOnDeath` | true | Balance survives death; the corpse is cleared. |
| `Quality of life.ShopPricesEnabled` | true | Master switch for shop price scaling. |
| `Quality of life.ShopPriceMultiplier` | 0.8 | Shop price multiplier. 1 = vanilla. |
| `Quality of life.StationPricesEnabled` | true | Master switch for station fares. |
| `Quality of life.StationPriceMultiplier` | 0.8 | Fast-travel fare multiplier. 1 = vanilla. |
| `Combat.EnemyRecoveryDelay` | 1.6 | Stretches enemy recovery pauses. |
| `Combat.RecoveryDelayEnabled` | true | Master switch. |
| `Combat.EnemyTelegraphSpeed` | 0.5 | Playback speed of anticipation animations. |
| `Combat.MinTelegraphSeconds` | 0.35 | Floor for how long a wind-up stays visible. |
| `Combat.TelegraphEnabled` | true | Master switch. |
| `Combat.EnemyAttackAnimSpeed` | 1 | Playback speed of attack animations themselves. |
| `Combat.EnemyAttackAnimEnabled` | true | Master switch. |
| `Combat.ProjectileSpeed` | 0.55 | Flight speed; the arc keeps its reach. |
| `Combat.ProjectileSlowEnabled` | true | Master switch. |
| `Combat.ProjectileDensity` | 1 | Share of enemy projectile spawns that happen. |
| `Combat.ProjectileDensityEnabled` | true | Master switch. |
| `SlowMo.Hotkey` | F9 | Keyboard key for slow motion. |
| `SlowMo.Factor` | 0.5 | Time scale while slow motion is on. |
| `Menu.Hotkey` | F8 | Keyboard key for the menu. |
| `Menu.Language` | auto | Interface language; auto follows the game, otherwise a file from plugins/Localization. |
| `Map.ShowFound` | true | Draw markers for collected collectibles. |
| `Map.AlsoShowMissing` | false | Also draw uncollected ones (map-o-matic mode). |
| `Map.MarkerScale` | 1 | Size multiplier for map markers. |
| `Map.LegendScale` | 1.5 | Size multiplier for the map legend. |
| `Map.ShowValuables` | false | Also mark rosary/shard stashes, Pale Oil and Bellhome upgrades. |
| `Map.ShowRelics` | false | Also mark relics. |
| `Map.ShowKeys` | false | Also mark keys. |
| `Map.PlayerMarkerWithoutCompass` | true | Show Hornet on the map without equipping the Compass tool. |
| `Debug.LogEnemyAnimations` | false | Log enemy clips, states, projectile components and map visibility. |

The map overlay needs `collectibles.json` next to the DLL in
`BepInEx/plugins/`; `tools/export_dataset.py` generates it from a dump.

## Tools

`tools/scan_assets.py` walks the game's Addressables bundles with UnityPy and
reports animation clip names, FSM states and transitions, so wind-up coverage can
be audited offline:

```
python tools/scan_assets.py --animations
python tools/scan_assets.py --fsm --templates
python tools/scan_assets.py --fsm --scenes    # slow, ~2.4 GB
```

`tools/dump_collectibles.py` walks the scene bundles and records every
collectible with its item, world position and the persistent ID the save uses
(including FSM-granted mask shards, spool fragments and silk hearts).
`tools/export_dataset.py` folds that into the runtime `collectibles.json`, and
`tools/save_state.py` decrypts a save into a readable summary:

```
python tools/dump_collectibles.py --out F:/silksong_collectibles
python tools/export_dataset.py --out "<game>/BepInEx/plugins/collectibles.json"
python tools/save_state.py --save "<save path>" --out state.json
```

`tools/dump_enemies.py` produces a catalogue of every enemy, hazard and
projectile with its components and full FSM graph.

`tools/build_manifest.py` folds that catalogue into `data/windup_manifest.json`:
for each enemy, per FSM, the states classified as anticipation, attack and
recovery. The mod prefers this exact table and falls back to name matching for
anything it does not cover. The build copies the file next to the DLL, so it
ships with the plugin.

### Icon extractor

The map overlay draws the game's own item icons, but no Team Cherry art is
redistributed: `MapIconExtractor.exe` reads the sprites out of the player's own
install and writes them to `<game>/BepInEx/plugins/icons`.

```
MapIconExtractor.exe                            # finds the Steam install
MapIconExtractor.exe --game "D:\...\Silksong"   # explicit install
```

Build it from `tools/extract_map_icons.py` with `tools/build_extractor.ps1`.
Without the icons the overlay falls back to coloured dots, so the mod still works.

## Build

```
dotnet build src/SilksongAssist/SilksongAssist.csproj -c Release
dotnet build src/SilksongCompanion/SilksongCompanion.csproj -c Release
```

The project references the game's own assemblies via `GameDir` in
`SilksongAssist.csproj`. It defaults to the usual Steam install; point it elsewhere
without editing the file:

```
dotnet build src/SilksongAssist/SilksongAssist.csproj -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Hollow Knight Silksong"
```

## Known limits

- Projectiles with neither a rigidbody nor a PlayMaker velocity action are not
  slowed; the debug log reports them with their component list.
- Wind-up detection is heuristic. It may slow an incidental animation that
  happens to lead into an attack.
- Slowing an attack animation keeps its hitbox live proportionally longer;
  that trade is why `EnemyAttackAnimSpeed` defaults to vanilla.

## Uninstall

Delete `SilksongAssist.dll`, `SilksongCore.dll` and `SilksongCompanion.dll` from
`BepInEx/plugins`, or remove BepInEx entirely
(`winhttp.dll`, `doorstop_config.ini`, the `BepInEx` folder).

The map markers use the game's own item sprites. `tools/extract_map_icons.py`
pulls them from the sprite atlases into `BepInEx/plugins/icons/`; without those
PNGs the overlay falls back to coloured dots.

## License

Silksong Assist is released under the **GNU General Public License v3.0** — see
`LICENSE`. If you redistribute it, or a modified version, it has to stay under the
same licence and carry the source.

The game itself, its sprites, fonts and audio are Team Cherry's and are not
covered by that licence. Nothing of theirs is bundled here: the icon extractor and
the font loader read them from the player's own installation at runtime.
