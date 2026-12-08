using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using InControl;
using UnityEngine;

namespace SilksongAssist
{
    [BepInPlugin(PluginGuid, "Silksong Assist", "0.1.0")]
    public class AssistPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "elena.silksong.assist";

        internal static AssistPlugin Instance;
        internal static ManualLogSource Log;

        internal static ConfigEntry<float> DamageTakenMultiplier;
        internal static ConfigEntry<bool> ImmuneToContact;
        internal static ConfigEntry<bool> AffectsPlatformingHazards;
        internal static ConfigEntry<float> InvulnerabilityMultiplier;
        internal static ConfigEntry<float> EnemyDamageMultiplier;
        internal static ConfigEntry<float> RecoveryDelayMultiplier;
        internal static ConfigEntry<float> TelegraphSpeed;
        internal static ConfigEntry<float> MinTelegraphSeconds;
        internal static ConfigEntry<float> ProjectileSpeed;
        internal static ConfigEntry<bool> LogEnemyAnimations;
        internal static ConfigEntry<bool> EnableDamageTaken;
        internal static ConfigEntry<bool> EnableInvulnerability;
        internal static ConfigEntry<bool> EnableEnemyDamage;
        internal static ConfigEntry<bool> EnableRecoveryDelay;
        internal static ConfigEntry<bool> EnableTelegraph;
        internal static ConfigEntry<bool> EnableProjectileSlow;
        internal static ConfigEntry<float> ProjectileDensity;
        internal static ConfigEntry<bool> EnableProjectileDensity;
        internal static ConfigEntry<float> AttackAnimSpeed;
        internal static ConfigEntry<bool> EnableAttackAnim;
        internal static ConfigEntry<float> SilkGainMultiplier;
        internal static ConfigEntry<bool> EnableSilkGain;
        internal static ConfigEntry<float> DropMultiplier;
        internal static ConfigEntry<bool> EnableDropMultiplier;
        internal static ConfigEntry<bool> EnableHealthBars;
        internal static ConfigEntry<float> HealthBarScale;
        internal static ConfigEntry<bool> HealthBarOnlyDamaged;
        internal static ConfigEntry<bool> HealthBarBossBars;
        internal static ConfigEntry<bool> HealthBarNumbers;
        internal static ConfigEntry<bool> ShowMapFoundOnly;
        internal static ConfigEntry<bool> ShowMapAlsoMissing;
        internal static ConfigEntry<float> MapMarkerScale;
        internal static ConfigEntry<float> MapLegendScale;
        internal static ConfigEntry<bool> ShowMapValuables;
        internal static ConfigEntry<bool> ShowMapRelics;
        internal static ConfigEntry<bool> ShowMapKeys;
        internal static ConfigEntry<bool> ShowPlayerWithoutCompass;
        internal static ConfigEntry<string> SlowMoKeyName;
        internal static ConfigEntry<float> SlowMoFactor;
        internal static ConfigEntry<string> MenuKeyName;
        internal static ConfigEntry<string> Language;
        internal static ConfigEntry<bool> UseGameFont;
        internal static ConfigEntry<bool> ReduceFlashes;
        internal static ConfigEntry<float> FlashStrength;
        internal static ConfigEntry<bool> CheapHealing;
        internal static ConfigEntry<bool> FreeOneSilk;
        internal static ConfigEntry<bool> EquipAnywhere;
        internal static ConfigEntry<bool> NoDeliveryTimers;
        internal static ConfigEntry<bool> InstantMapUpdates;
        internal static ConfigEntry<bool> KeepRosariesOnDeath;
        internal static ConfigEntry<bool> ShopPricesEnabled;
        internal static ConfigEntry<float> ShopPriceMultiplier;
        internal static ConfigEntry<bool> StationPricesEnabled;
        internal static ConfigEntry<float> StationPriceMultiplier;
        internal static ConfigEntry<float> FontScale;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            DamageTakenMultiplier = Config.Bind(
                "Combat", "DamageTakenMultiplier", 1f,
                "Scales damage Hornet takes from enemy attacks. 1 = vanilla, 0.5 halves it. Fractions round up to at least 1 mask, so 1-damage hits stay 1 until you set 0.");

            ImmuneToContact = Config.Bind(
                "Combat", "ImmuneToContactDamage", true,
                "Touching an enemy body does nothing. Attacks that come from separate attack objects still hurt.");

            AffectsPlatformingHazards = Config.Bind(
                "Combat", "AffectsPlatformingHazards", false,
                "Apply DamageTakenMultiplier to spikes, acid, lava, steam and the like too. Off keeps platforming exactly as vanilla.");

            InvulnerabilityMultiplier = Config.Bind(
                "Combat", "InvulnerabilityMultiplier", 2f,
                "Scales the invincibility window after a hit. This is the main forgiveness knob: 2 means twice as long to recover and reposition.");

            EnemyDamageMultiplier = Config.Bind(
                "Combat", "EnemyDamageMultiplier", 1f,
                "Scales the damage Hornet deals to enemies. Raising it clears crowded waves faster.");

            RecoveryDelayMultiplier = Config.Bind(
                "Combat", "EnemyRecoveryDelay", 1.6f,
                "Stretches the pauses in enemy recovery states, which spaces out their attacks. 1 = vanilla.");

            TelegraphSpeed = Config.Bind(
                "Combat", "EnemyTelegraphSpeed", 0.5f,
                "Playback speed of enemy wind-up (anticipation) animations. 1 = vanilla, 0.5 = twice as long to react.");

            MinTelegraphSeconds = Config.Bind(
                "Combat", "MinTelegraphSeconds", 0.35f,
                "Floor for how long an enemy wind-up is visible, even if the original was shorter.");

            ProjectileSpeed = Config.Bind(
                "Combat", "ProjectileSpeed", 0.55f,
                "Flight speed for enemy projectiles. Gravity is scaled with it, so the arc keeps its reach and only the flying time grows. 1 = vanilla.");

            LogEnemyAnimations = Config.Bind(
                "Debug", "LogEnemyAnimations", false,
                "Write every enemy animation clip and its FSM state to the log, to find wind-ups that are not being slowed.");

            EnableDamageTaken = Config.Bind("Combat", "DamageTakenEnabled", true,
                "Master switch for incoming damage scaling. Keeps the value when switched off.");
            EnableInvulnerability = Config.Bind("Combat", "InvulnerabilityEnabled", true,
                "Master switch for the invincibility window. Keeps the value when switched off.");
            EnableEnemyDamage = Config.Bind("Combat", "EnemyDamageEnabled", true,
                "Master switch for your damage scaling. Keeps the value when switched off.");
            EnableRecoveryDelay = Config.Bind("Combat", "RecoveryDelayEnabled", true,
                "Master switch for enemy recovery spacing. Keeps the value when switched off.");
            EnableTelegraph = Config.Bind("Combat", "TelegraphEnabled", true,
                "Master switch for wind-up slowdown. Keeps the value when switched off.");
            EnableProjectileSlow = Config.Bind("Combat", "ProjectileSlowEnabled", true,
                "Master switch for projectile slowdown. Keeps the value when switched off.");

            ProjectileDensity = Config.Bind("Combat", "ProjectileDensity", 1f,
                "Share of enemy projectile spawns that actually happen. 1 = all of them, 0.6 = 60%.");

            EnableProjectileDensity = Config.Bind("Combat", "ProjectileDensityEnabled", true,
                "Master switch for projectile density. Keeps the value when switched off.");

            AttackAnimSpeed = Config.Bind("Combat", "EnemyAttackAnimSpeed", 1f,
                "Playback speed of the attack animations themselves, for enemies whose wind-up is baked into the swing. 1 = vanilla.");

            EnableAttackAnim = Config.Bind("Combat", "EnemyAttackAnimEnabled", true,
                "Master switch for attack animation speed. Keeps the value when switched off.");

            SilkGainMultiplier = Config.Bind("Combat", "SilkGainMultiplier", 1f,
                "Scales silk gained from hits, so killing faster does not starve your silk. 1 = vanilla.");

            EnableSilkGain = Config.Bind("Combat", "SilkGainEnabled", true,
                "Master switch for silk gain scaling. Keeps the value when switched off.");

            DropMultiplier = Config.Bind("Combat", "DropMultiplier", 1f,
                "Scales rosaries and shell shards gained, cutting grind. 1 = vanilla.");

            EnableDropMultiplier = Config.Bind("Combat", "DropMultiplierEnabled", true,
                "Master switch for drop scaling. Keeps the value when switched off.");

            EnableHealthBars = Config.Bind("Combat", "HealthBarsEnabled", true,
                "Draw a health bar under nearby enemies, with numbers.");

            HealthBarScale = Config.Bind("Combat", "HealthBarScale", 1f,
                "Size multiplier for the enemy health bars.");


            HealthBarOnlyDamaged = Config.Bind("Combat", "HealthBarsOnlyDamaged", false,
                "Only show a bar once the enemy has taken damage.");

            HealthBarBossBars = Config.Bind("Combat", "HealthBarBosses", true,
                "Use a wider bar, with the boss name, for health managers listed by a boss scene.");

            HealthBarNumbers = Config.Bind("Combat", "HealthBarNumbers", true,
                "Show current and maximum health as numbers on small enemy bars.");

            ShowMapFoundOnly = Config.Bind("Map", "ShowFound", true,
                "Draw markers for collectibles you already picked up.");

            ShowMapAlsoMissing = Config.Bind("Map", "AlsoShowMissing", false,
                "Also draw markers for collectibles you have not found yet (map-o-matic mode).");

            MapMarkerScale = Config.Bind("Map", "MarkerScale", 1f,
                "Size multiplier for the collectible markers on the map.");

            MapLegendScale = Config.Bind("Map", "LegendScale", 1.5f,
                "Size multiplier for the map legend panel.");

            ShowMapValuables = Config.Bind("Map", "ShowValuables", false,
                "Also show rosary and shard stashes, Pale Oil and Bellhome upgrades.");

            ShowMapRelics = Config.Bind("Map", "ShowRelics", false,
                "Also show relics (records, eggs, cylinders).");

            ShowMapKeys = Config.Bind("Map", "ShowKeys", false,
                "Also show keys.");

            ShowPlayerWithoutCompass = Config.Bind("Map", "PlayerMarkerWithoutCompass", true,
                "Show Hornet on the map even when the Compass tool is not equipped.");

            SlowMoKeyName = Config.Bind(
                "SlowMo", "Hotkey", "F9",
                "Key that toggles slow motion. Any UnityEngine.KeyCode name, e.g. F9, LeftAlt, CapsLock.");

            SlowMoFactor = Config.Bind(
                "SlowMo", "Factor", 0.5f,
                "Time scale while slow motion is on. 0.5 = half speed.");

            MenuKeyName = Config.Bind(
                "Menu", "Hotkey", "F8",
                "Key that opens the in-game menu. Any UnityEngine.KeyCode name.");

            Language = Config.Bind(
                "Menu", "Language", "auto",
                "Interface language. auto follows the game; otherwise a file name from plugins/Localization, such as en or ru.");

            UseGameFont = Config.Bind(
                "Menu", "UseGameFont", true,
                "Draw the menu with the game's own Trajan font, read from the installed game files.");

            ReduceFlashes = Config.Bind(
                "Accessibility", "ReduceFlashes", true,
                "Scale down sprite hit, pickup and effect flashes instead of removing them. Experimental: only sprite flashers and shared material groups are covered.");

            FlashStrength = Config.Bind(
                "Accessibility", "FlashStrength", 0.4f,
                "Brightness multiplier for those flashes. 0 = none, 1 = vanilla.");

            CheapHealing = Config.Bind(
                "Quality of life", "CheapHealing", true,
                "Healing costs a share of the spool based on how many masks you are missing.");

            FreeOneSilk = Config.Bind(
                "Quality of life", "FreeOneSilkAbilities", true,
                "Abilities that cost a single silk, such as Clawline and Swift Step, cost nothing.");

            EquipAnywhere = Config.Bind(
                "Quality of life", "EquipAnywhere", true,
                "Change tools and crests without sitting at a bench.");

            NoDeliveryTimers = Config.Bind(
                "Quality of life", "NoDeliveryTimers", true,
                "Delivery wishes stop running their timed failure clock.");

            InstantMapUpdates = Config.Bind(
                "Quality of life", "InstantMapUpdates", true,
                "Opening the quick map updates it when you carry the Quill, without resting.");

            KeepRosariesOnDeath = Config.Bind(
                "Quality of life", "KeepRosariesOnDeath", true,
                "Your rosary balance survives death and the corpse is cleared.");

            ShopPricesEnabled = Config.Bind(
                "Quality of life", "ShopPricesEnabled", true,
                "Master switch for shop price scaling.");

            ShopPriceMultiplier = Config.Bind(
                "Quality of life", "ShopPriceMultiplier", 0.8f,
                "Multiplier for shop prices. 1 = vanilla.");

            StationPricesEnabled = Config.Bind(
                "Quality of life", "StationPricesEnabled", true,
                "Master switch for station fare scaling.");

            StationPriceMultiplier = Config.Bind(
                "Quality of life", "StationPriceMultiplier", 0.8f,
                "Multiplier for fast-travel station fares. 1 = vanilla.");

            FontScale = Config.Bind(
                "Menu", "FontScale", 1.35f,
                "Scales all menu text. 1 = the original sizes.");

            new Harmony(PluginGuid).PatchAll(Assembly.GetExecutingAssembly());
            gameObject.AddComponent<AssistBehaviour>();
            gameObject.AddComponent<AssistMenu>();
            gameObject.AddComponent<EnemySpacing>();
            gameObject.AddComponent<ProjectilePacer>();
            gameObject.AddComponent<MapProbe>();
            gameObject.AddComponent<MapMarkers>();
            gameObject.AddComponent<EnemyHealthBars>();

            VerifyPatches();

            Log.LogInfo($"Silksong Assist loaded. i-frames x{InvulnerabilityMultiplier.Value}, contact immunity {ImmuneToContact.Value}, slow-mo {SlowMoKeyName.Value} @ {SlowMoFactor.Value}");
        }

        private static void VerifyPatches()
        {
            Verify(typeof(HeroController), "TakeDamage", 5);
            Verify(typeof(HeroController), "StartInvulnerable", 1);
            Verify(typeof(HealthManager), "Hit", 1);
            Verify(typeof(GameManager), "PauseGameToggle", 1);
            Verify(typeof(InventoryPaneInput), "GetInventoryButtonPressed", 1);
            Verify(typeof(InventoryPaneInput), "GetInventoryInputPressed", 1);
            Verify(typeof(tk2dSpriteAnimator), "Play", 3);
            Verify(typeof(SpawnObjectFromGlobalPool), "OnEnter", 0);
            Verify(typeof(SpawnObjectFromGlobalPoolV2), "OnEnter", 0);
            Verify(typeof(HeroController), "AddSilk", 4);
            Verify(typeof(HeroController), "DoSilkRegen", 0);
            Verify(typeof(CurrencyManager), "AddGeo", 1);
            Verify(typeof(CurrencyManager), "AddShards", 1);
            Verify(typeof(GameMap), "PositionCompassAndCorpse", 0);
            Verify(typeof(SpriteFlash), "SetParams", 2);
            Verify(typeof(FlashMaterialGroup), "Update", 0);
            Verify(typeof(PlayerData), "TakeSilk", 1);
            Verify(typeof(InventoryItemToolManager), "CanChangeEquips", 0);
            Verify(typeof(InventoryItemToolManager), "CanChangeEquips", 2);
            Verify(typeof(InventoryPaneList), "OnClosingInventory", 0);
            Verify(typeof(HeroController), "TickDeliveryItems", 0);
            Verify(typeof(GameMap), "TryOpenQuickMap", 1);
            Verify(typeof(HeroController), "Die", 2);
            Verify(typeof(ShopItem), "get_Cost", 0);
            Verify(typeof(DialogueYesNoBox), "Open", 13);
        }

        private static void Verify(Type type, string methodName, int parameterCount)
        {
            bool found = false;

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.Name != methodName || method.GetParameters().Length != parameterCount)
                {
                    continue;
                }

                Patches info = Harmony.GetPatchInfo(method);
                bool attached = OwnedByUs(info);
                found |= attached;
                Log.Log(attached ? LogLevel.Info : LogLevel.Error, $"{type.Name}.{method.Name}: {(attached ? "patched" : "NOT patched")}");
            }

            if (!found)
            {
                Log.LogError($"Could not patch {type.Name}.{methodName} — game version mismatch?");
            }
        }

        private static bool OwnedByUs(Patches info)
        {
            if (info == null)
            {
                return false;
            }

            foreach (Patch patch in info.Prefixes)
            {
                if (patch.owner == PluginGuid)
                {
                    return true;
                }
            }

            foreach (Patch patch in info.Postfixes)
            {
                if (patch.owner == PluginGuid)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal class AssistBehaviour : MonoBehaviour
    {
        private TimeManager.TimeControlInstance _slowMo;
        private KeyCode _slowMoKey = KeyCode.F8;

        private void Awake()
        {
            _slowMoKey = ParseKey(AssistPlugin.SlowMoKeyName.Value);
            AssistPlugin.SlowMoKeyName.SettingChanged += (_, __) => _slowMoKey = ParseKey(AssistPlugin.SlowMoKeyName.Value);
        }

        private void OnDestroy()
        {
            ReleaseSlowMo();
        }

        private void Update()
        {
            if (Input.GetKeyDown(_slowMoKey))
            {
                ToggleSlowMo();
            }

            if (!AssistMenu.OpenForPatches && Gamepad.Pressed(InputControlType.LeftStickButton))
            {
                ToggleSlowMo();
            }

            // Keep an active slow-mo in sync with the configured factor.
            if (_slowMo != null)
            {
                float target = Mathf.Clamp(AssistPlugin.SlowMoFactor.Value, 0.05f, 1f);
                if (!Mathf.Approximately(_currentFactor, target))
                {
                    ReleaseSlowMo();
                    ApplySlowMo();
                }
            }
        }

        private float _currentFactor = 1f;

        private void ToggleSlowMo()
        {
            if (_slowMo == null)
            {
                ApplySlowMo();
            }
            else
            {
                ReleaseSlowMo();
            }
        }

        private void ApplySlowMo()
        {
            _currentFactor = Mathf.Clamp(AssistPlugin.SlowMoFactor.Value, 0.05f, 1f);
            _slowMo = TimeManager.CreateTimeControl(_currentFactor);
            AssistPlugin.Log.LogInfo($"Slow motion on ({_currentFactor})");
        }

        private void ReleaseSlowMo()
        {
            if (_slowMo == null)
            {
                return;
            }

            _slowMo.Release();
            _slowMo = null;
            AssistPlugin.Log.LogInfo("Slow motion off");
        }

        private static KeyCode ParseKey(string name)
        {
            if (!string.IsNullOrWhiteSpace(name) && Enum.TryParse(name.Trim(), true, out KeyCode key))
            {
                return key;
            }

            AssistPlugin.Log.LogWarning($"Unknown key '{name}', falling back to F8");
            return KeyCode.F8;
        }
    }
}
