using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using SilksongCore;
using InControl;
using UnityEngine;

namespace SilksongAssist
{
    internal class AssistMenu : MonoBehaviour
    {
        private const float RowHeight = 64f;
        private const float SectionHeight = 36f;
        private const float ContentWidth = 800f;
        private float _rowHeight = RowHeight;
        private float _sectionHeight = SectionHeight;

        private bool _open;
        private TimeManager.TimeControlInstance _freeze;
        private Vector2 _scroll;
        private int _selected;
        private int _presetsRow;
        private PresetRow _presetRow;
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<MenuPage> _pages = new List<MenuPage>();
        private int _pageIndex;
        private Rect[] _rowRects = new Rect[0];
        private KeyCode _menuKey = KeyCode.F8;
        private float _navRepeat;
        private float _viewport = 400f;
        private float _contentHeight;
        private bool _comboWasHeld;
        private bool _loggedStartup;
        private float _armedAt;
        private bool _padMode;
        private Vector3 _lastMousePosition;

        private struct VisibleEntry
        {
            public int Row;
            public int Section;
            public bool Header;
        }

        private readonly List<VisibleEntry> _visible = new List<VisibleEntry>();
        private readonly bool[] _collapsed = new bool[6];
        private static readonly string[] SectionTitles =
        {
            "Combat", "Quality of life", "Map", "Slow motion", "Debug", "Presets"
        };

        private bool _codexOpen;
        private bool _fontApplied;
        private float _styleScale = -1f;
        private List<ToolCodex.Entry> _codex = new List<ToolCodex.Entry>();
        private Vector2 _codexScroll;
        private int _codexSelected;
        private float _codexViewport = 400f;

        internal static bool OpenForPatches { get; private set; }
        internal static bool ComboHeld { get; private set; }

        private GUIStyle _title;
        private GUIStyle _subtitle;
        private GUIStyle _section;
        private GUIStyle _label;
        private GUIStyle _hint;
        private GUIStyle _footerText;
        private readonly Dictionary<string, Texture2D> _prompts = new Dictionary<string, Texture2D>();
        private bool _promptsLoaded;
        private UIButtonSkins _skins;
        private float _skinsRetryAt;
        private GUIStyle _value;
        private GUIStyle _button;
        private GUIStyle _toggleOn;
        private GUIStyle _toggleOff;

        private void Awake()
        {
            _menuKey = ParseKey(AssistPlugin.MenuKeyName.Value);
            AssistPlugin.MenuKeyName.SettingChanged += (_, __) => _menuKey = ParseKey(AssistPlugin.MenuKeyName.Value);
            _armedAt = Time.unscaledTime + 2f;
            _padMode = InputManager.ActiveDevice != null;
        }

        private void BuildPages()
        {
            _pages.Clear();
            _pages.Add(new MenuPage("Assist", () =>
            {
                BuildRows();
                return new List<MenuRow>();
            }));

            foreach (MenuPage page in MenuRegistry.Pages)
            {
                _pages.Add(page);
            }

            AssistPlugin.Log.LogInfo($"Menu pages: {_pages.Count}");
        }

        private void LoadPage(int index)
        {
            if (_pages.Count == 0)
            {
                return;
            }

            _pageIndex = (index + _pages.Count) % _pages.Count;
            _selected = 0;
            _scroll = Vector2.zero;

            if (_pageIndex == 0)
            {
                BuildRows();
                return;
            }

            _rows.Clear();
            foreach (MenuRow row in _pages[_pageIndex].Build())
            {
                _rows.Add(new ProxyRow(row));
            }

            RebuildFlat();
        }

        private void SwitchPage(int direction)
        {
            LoadPage(_pageIndex + direction);
        }

        private void RebuildFlat()
        {
            _visible.Clear();
            for (int r = 0; r < _rows.Count; r++)
            {
                _visible.Add(new VisibleEntry { Row = r, Section = 0, Header = false });
            }

            _rowRects = new Rect[_visible.Count];
            if (_selected >= _visible.Count)
            {
                _selected = Mathf.Max(0, _visible.Count - 1);
            }
        }

        private static readonly InputControlType[] PadActivityButtons =
        {
            InputControlType.Action1,
            InputControlType.Action2,
            InputControlType.Action3,
            InputControlType.Action4,
            InputControlType.Start,
            InputControlType.Select,
            InputControlType.Back,
            InputControlType.DPadUp,
            InputControlType.DPadDown,
            InputControlType.DPadLeft,
            InputControlType.DPadRight,
            InputControlType.LeftBumper,
            InputControlType.RightBumper,
            InputControlType.LeftStickButton,
            InputControlType.RightStickButton,
        };

        /// <summary>
        /// Which set of prompts to show. Pads that stay "active" in InControl after
        /// the mouse takes over would otherwise keep the footer on gamepad glyphs.
        /// </summary>
        private void TrackInputMode()
        {
            for (int i = 0; i < PadActivityButtons.Length; i++)
            {
                if (Gamepad.Pressed(PadActivityButtons[i]))
                {
                    _padMode = true;
                    return;
                }
            }

            if (Mathf.Abs(Gamepad.LeftStickX) > 0.35f || Mathf.Abs(Gamepad.LeftStickY) > 0.35f)
            {
                _padMode = true;
                return;
            }

            Vector3 mouse = Input.mousePosition;
            bool mouseMoved = (mouse - _lastMousePosition).sqrMagnitude > 6f;
            _lastMousePosition = mouse;

            if (mouseMoved
                || Input.GetMouseButton(0)
                || Input.GetMouseButton(1)
                || Input.GetKeyDown(KeyCode.UpArrow)
                || Input.GetKeyDown(KeyCode.DownArrow)
                || Input.GetKeyDown(KeyCode.LeftArrow)
                || Input.GetKeyDown(KeyCode.RightArrow)
                || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.Escape))
            {
                _padMode = false;
            }
        }

        private void BuildRows()
        {
            _rows.Clear();
            _rows.Add(new BoolRow("Ignore body contact",
                "Bumping into an idle enemy does nothing. Attacks still connect.",
                AssistPlugin.ImmuneToContact));
            _rows.Add(new FloatRow("Incoming damage", "Scales what enemy attacks do to you. 1 = vanilla, 0 = nothing.",
                AssistPlugin.DamageTakenMultiplier, 0f, 1f, 0.05f, string.Empty, AssistPlugin.EnableDamageTaken));
            _rows.Add(new BoolRow("Also scale platforming hazards",
                "Applies the damage scale to spikes, acid, lava, steam and the like.",
                AssistPlugin.AffectsPlatformingHazards));
            _rows.Add(new FloatRow("Invincibility after a hit", "How long you stay safe after taking damage.",
                AssistPlugin.InvulnerabilityMultiplier, 1f, 5f, 0.25f, "x", AssistPlugin.EnableInvulnerability));
            _rows.Add(new FloatRow("Your damage to enemies", "Raise it to clear crowded waves faster.",
                AssistPlugin.EnemyDamageMultiplier, 0.5f, 5f, 0.25f, "x", AssistPlugin.EnableEnemyDamage));
            _rows.Add(new FloatRow("Silk from hits",
                "Scales silk earned from landing hits, so faster kills don't starve your silk. 1 = vanilla.",
                AssistPlugin.SilkGainMultiplier, 1f, 5f, 0.5f, "x", AssistPlugin.EnableSilkGain));
            _rows.Add(new FloatRow("Rosaries & shards",
                "Scales rosaries and shell shards gained, cutting grind. 1 = vanilla.",
                AssistPlugin.DropMultiplier, 1f, 5f, 0.5f, "x", AssistPlugin.EnableDropMultiplier));
            _rows.Add(new FloatRow("Gap between enemy attacks",
                "Stretches enemy recovery pauses, so they attack less often. 1 = vanilla.",
                AssistPlugin.RecoveryDelayMultiplier, 1f, 3f, 0.1f, "x", AssistPlugin.EnableRecoveryDelay));
            _rows.Add(new FloatRow("Enemy wind-up speed",
                "Playback speed of anticipation animations. 0.5 = twice as long to react.",
                AssistPlugin.TelegraphSpeed, 0.2f, 1f, 0.05f, "x", AssistPlugin.EnableTelegraph));
            _rows.Add(new FloatRow("Projectile speed",
                "Flight speed; slower shots keep the same arc and reach. 0.5 = half speed.",
                AssistPlugin.ProjectileSpeed, 0.2f, 1f, 0.05f, "x", AssistPlugin.EnableProjectileSlow));
            _rows.Add(new FloatRow("Projectile density",
                "Share of enemy projectiles that spawn at all. 1 = every shot, 0.6 = six in ten.",
                AssistPlugin.ProjectileDensity, 0.2f, 1f, 0.05f, string.Empty, AssistPlugin.EnableProjectileDensity));
            _rows.Add(new FloatRow("Enemy attack speed",
                "Slows the swing itself, for enemies whose wind-up is baked into the attack. 1 = vanilla.",
                AssistPlugin.AttackAnimSpeed, 0.3f, 1f, 0.05f, "x", AssistPlugin.EnableAttackAnim));
            _rows.Add(new BoolRow("Enemy health bars",
                "Small bar with numbers under nearby enemies; a wider one under bosses.",
                AssistPlugin.EnableHealthBars));
            _rows.Add(new FloatRow("Health bar size",
                "Scales the enemy health bars and their numbers.",
                AssistPlugin.HealthBarScale, 0.5f, 2.5f, 0.25f, "x", null));
            _rows.Add(new BoolRow("Only damaged enemies",
                "Hide the bar until an enemy has actually been hit.",
                AssistPlugin.HealthBarOnlyDamaged));
            _rows.Add(new BoolRow("Boss bars",
                "Wider bar with the boss name, for health managers a boss scene lists.",
                AssistPlugin.HealthBarBossBars));
            _rows.Add(new FloatRow("Reduce flashes (experimental)",
                "Caps the brightness of hit, pickup and effect flashes. Not fully validated yet; X switches it off and keeps the value.",
                AssistPlugin.FlashStrength, 0f, 1f, 0.05f, string.Empty, AssistPlugin.ReduceFlashes));
            _rows.Add(new BoolRow("Cheap healing",
                "Healing costs a share of the spool based on how many masks you are missing.",
                AssistPlugin.CheapHealing));
            _rows.Add(new BoolRow("Free one-silk abilities",
                "Clawline, Swift Step and similar moves cost nothing.",
                AssistPlugin.FreeOneSilk));
            _rows.Add(new BoolRow("Equip anywhere",
                "Change tools and crests without sitting at a bench.",
                AssistPlugin.EquipAnywhere));
            _rows.Add(new BoolRow("No delivery timers",
                "Delivery wishes stop running their failure clock.",
                AssistPlugin.NoDeliveryTimers));
            _rows.Add(new BoolRow("Instant map updates",
                "Opening the quick map updates it when you carry the Quill.",
                AssistPlugin.InstantMapUpdates));
            _rows.Add(new BoolRow("Keep rosaries on death",
                "Your balance survives death and the corpse is cleared.",
                AssistPlugin.KeepRosariesOnDeath));
            _rows.Add(new FloatRow("Shop prices",
                "Multiplier on what vendors charge. 1 = vanilla.",
                AssistPlugin.ShopPriceMultiplier, 0.1f, 1f, 0.05f, "x", AssistPlugin.ShopPricesEnabled));
            _rows.Add(new FloatRow("Station prices",
                "Multiplier on fast-travel station fares. 1 = vanilla.",
                AssistPlugin.StationPriceMultiplier, 0.1f, 1f, 0.05f, "x", AssistPlugin.StationPricesEnabled));
            _rows.Add(new BoolRow("Map: found items",
                "Draw markers for collectibles you already picked up.",
                AssistPlugin.ShowMapFoundOnly));
            _rows.Add(new BoolRow("Map: also missing",
                "Also draw markers for what you have not found yet (map-o-matic mode).",
                AssistPlugin.ShowMapAlsoMissing));
            _rows.Add(new FloatRow("Map: marker size",
                "Scales the collectible icons on the map.",
                AssistPlugin.MapMarkerScale, 0.5f, 3f, 0.25f, "x", null));
            _rows.Add(new FloatRow("Map: legend size",
                "Scales the map legend panel.",
                AssistPlugin.MapLegendScale, 0.5f, 3f, 0.25f, "x", null));
            _rows.Add(new BoolRow("Map: player marker",
                "Show Hornet on the map without equipping the Compass tool.",
                AssistPlugin.ShowPlayerWithoutCompass));
            _rows.Add(new BoolRow("Map: valuables",
                "Also mark rosary and shard stashes, Pale Oil and Bellhome upgrades.",
                AssistPlugin.ShowMapValuables));
            _rows.Add(new BoolRow("Map: relics",
                "Also mark relics such as records, eggs and cylinders.",
                AssistPlugin.ShowMapRelics));
            _rows.Add(new BoolRow("Map: keys",
                "Also mark keys.",
                AssistPlugin.ShowMapKeys));
            _rows.Add(new FloatRow("Slow-mo speed", "Time scale while slow motion is on. Toggle it with L3 in game.",
                AssistPlugin.SlowMoFactor, 0.1f, 1f, 0.05f, "x", null));
            _rows.Add(new BoolRow("Log enemy animations",
                "Writes every enemy clip and FSM state to the log, for wind-ups that still feel instant.",
                AssistPlugin.LogEnemyAnimations));
            _rows.Add(new BoolRow("Game font",
                "Draw this menu with the game's own Trajan font, read from the installed files.",
                AssistPlugin.UseGameFont));
            _rows.Add(new FloatRow("Text size",
                "Scales all menu text. 1 = the original sizes.",
                AssistPlugin.FontScale, 0.8f, 1.6f, 0.05f, "x", null));
            _rows.Add(new LanguageRow("Language",
                "auto follows the game; otherwise a file from plugins/Localization.",
                AssistPlugin.Language));
            _rows.Add(new ActionRow("Tool codex",
                "Damage, cost and effects for every tool, plus your current nail and crest.",
                OpenCodex));

            _presetsRow = _rows.Count;
            _rows.Add(new ActionRow("Save preset",
                "Writes every current setting to a new JSON file in plugins/presets.",
                SavePreset));
            _presetRow = new PresetRow("Load preset",
                "Left/right picks a file in plugins/presets; A applies it.",
                PresetStore.Files,
                PresetStore.Load);
            _rows.Add(_presetRow);

            RebuildVisible();
        }

        /// <summary>
        /// Flattens sections and their rows into one navigable list. Headers are
        /// entries too, so a pad can collapse a section without a mouse.
        /// </summary>
        private void RebuildVisible()
        {
            _visible.Clear();
            int[] starts = { 0, QolRow, MapRow, SlowMoRow, DebugRow, _presetsRow };

            for (int s = 0; s < starts.Length; s++)
            {
                int start = starts[s];
                int end = s + 1 < starts.Length ? starts[s + 1] : _rows.Count;
                if (start >= _rows.Count || start >= end)
                {
                    continue;
                }

                _visible.Add(new VisibleEntry { Row = start, Section = s, Header = true });
                if (_collapsed[s])
                {
                    continue;
                }

                for (int r = start; r < end; r++)
                {
                    _visible.Add(new VisibleEntry { Row = r, Section = s, Header = false });
                }
            }

            _rowRects = new Rect[_visible.Count];
            if (_selected >= _visible.Count)
            {
                _selected = Mathf.Max(0, _visible.Count - 1);
            }
        }

        private void ToggleSection(int section)
        {
            _collapsed[section] = !_collapsed[section];
            RebuildVisible();
            ScrollToSelection();
        }

        private void OpenCodex()
        {
            _codex = ToolCodex.Build();
            _codexSelected = 0;
            _codexScroll = Vector2.zero;
            _codexOpen = true;
        }

        private void SavePreset()
        {
            PresetStore.Save();
            _presetRow?.Reset();
        }

        private void NavigateCodex(int vertical)
        {
            if (_navRepeat <= 0f && vertical != 0 && _codex.Count > 0)
            {
                _codexSelected = Mathf.Clamp(_codexSelected + vertical, 0, _codex.Count - 1);
                _navRepeat = 0.12f;
                ScrollCodexToSelection();
            }

            if (Gamepad.Pressed(InputControlType.Action2)
                || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetKeyDown(KeyCode.Escape))
            {
                _codexOpen = false;
            }
        }

        private void ScrollCodexToSelection()
        {
            float rowHeight = 56f * (_styleScale <= 0f ? 1f : _styleScale);
            float top = _codexSelected * rowHeight;
            if (top < _codexScroll.y)
            {
                _codexScroll.y = top;
            }
            else if (top + rowHeight > _codexScroll.y + _codexViewport)
            {
                _codexScroll.y = top + rowHeight - _codexViewport + 8f;
            }

            float content = _codex.Count * rowHeight + 8f;
            _codexScroll.y = Mathf.Clamp(_codexScroll.y, 0f, Mathf.Max(0f, content - _codexViewport));
        }

        private const int SlowMoRow = 33;
        private const int QolRow = 17;
        private const int MapRow = 25;
        private const int DebugRow = 34;

        private void Update()
        {
            ToolCodex.MaybeDump();

            ComboHeld = Gamepad.MenuComboHeld;
            TrackInputMode();

            if (!_loggedStartup && InputHandler.Instance != null && InputHandler.Instance.inputActions != null)
            {
                _loggedStartup = true;
                InputHandler handler = InputHandler.Instance;
                InputDevice device = InputManager.ActiveDevice;
                AssistPlugin.Log.LogInfo(
                    $"Combo check: device={device?.Name} pause={handler.inputActions.Pause.IsPressed} "
                    + $"inventory={handler.inputActions.OpenInventory.IsPressed} "
                    + $"start={Gamepad.Held(InputControlType.Start)} back={Gamepad.Held(InputControlType.Back)} select={Gamepad.Held(InputControlType.Select)}");
            }

            // Ignore input for the first moment of the session so a controller
            // connecting or a stray keypress can't pop the menu open on its own.
            if (Time.unscaledTime < _armedAt)
            {
                _comboWasHeld = ComboHeld;
                return;
            }

            if (Input.GetKeyDown(_menuKey))
            {
                Toggle();
            }

            if (ComboHeld && !_comboWasHeld)
            {
                Toggle();
            }

            _comboWasHeld = ComboHeld;

            if (_open)
            {
                Navigate();
            }
        }

        private void Toggle()
        {
            if (_open)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private void Navigate()
        {
            if (Gamepad.Pressed(InputControlType.LeftBumper)
                || (Input.GetKeyDown(KeyCode.Tab) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))))
            {
                SwitchPage(-1);
                return;
            }

            if (Gamepad.Pressed(InputControlType.RightBumper) || Input.GetKeyDown(KeyCode.Tab))
            {
                SwitchPage(1);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _navRepeat -= dt;

            int vertical = GetVertical();
            int horizontal = GetHorizontal();

            if (_codexOpen)
            {
                NavigateCodex(vertical);
                return;
            }

            if (_visible.Count == 0)
            {
                return;
            }

            VisibleEntry current = _visible[Mathf.Clamp(_selected, 0, _visible.Count - 1)];

            if (_navRepeat <= 0f)
            {
                if (vertical != 0)
                {
                    _selected = (_selected + vertical + _visible.Count) % _visible.Count;
                    _navRepeat = 0.18f;
                    ScrollToSelection();
                }
                else if (horizontal != 0)
                {
                    if (current.Header)
                    {
                        ToggleSection(current.Section);
                    }
                    else
                    {
                        _rows[current.Row].Adjust(horizontal);
                    }

                    _navRepeat = 0.12f;
                    return;
                }
            }

            if (Gamepad.Pressed(InputControlType.Action1)
                || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space))
            {
                if (current.Header)
                {
                    ToggleSection(current.Section);
                }
                else
                {
                    _rows[current.Row].Activate();
                }
            }

            if (Gamepad.Pressed(InputControlType.Action3) || Input.GetKeyDown(KeyCode.X))
            {
                if (current.Header)
                {
                    ToggleSection(current.Section);
                }
                else
                {
                    _rows[current.Row].ToggleOnOff();
                }
            }

            if (Gamepad.Pressed(InputControlType.Action2)
                || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }

            if (!current.Header
                && (Gamepad.Pressed(InputControlType.Action4) || Input.GetKeyDown(KeyCode.R)))
            {
                _rows[current.Row].Reset();
            }
        }

        private int GetVertical()
        {
            if (Gamepad.Held(InputControlType.DPadUp) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W))
            {
                return -1;
            }

            if (Gamepad.Held(InputControlType.DPadDown) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S))
            {
                return 1;
            }

            float y = Gamepad.LeftStickY;
            if (y > 0.65f)
            {
                return -1;
            }

            if (y < -0.65f)
            {
                return 1;
            }

            return 0;
        }

        private int GetHorizontal()
        {
            if (Gamepad.Held(InputControlType.DPadLeft) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A))
            {
                return -1;
            }

            if (Gamepad.Held(InputControlType.DPadRight) || Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D))
            {
                return 1;
            }

            float x = Gamepad.LeftStickX;
            if (x < -0.65f)
            {
                return -1;
            }

            if (x > 0.65f)
            {
                return 1;
            }

            return 0;
        }

        private void OnDestroy()
        {
            Close();
        }

        private void Open()
        {
            // Start+Select can land a frame apart, which opens the inventory first.
            if (PlayerData.instance != null && PlayerData.instance.isInventoryOpen)
            {
                FSMUtility.SendEventToGlobalGameObject("Inventory", "INVENTORY CANCEL");
            }

            _open = true;
            OpenForPatches = true;
            SetGameInputEnabled(false);
            SetGameMouseTracking(false);
            _freeze = TimeManager.CreateTimeControl(0f);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // Pages are built here, not in Awake: other plugins register their
            // tabs during their own Awake, which may run after ours.
            BuildPages();
            LoadPage(_pageIndex < _pages.Count ? _pageIndex : 0);
            ScrollToSelection();
            AssistPlugin.Log.LogInfo($"Menu opened ({_pages.Count} tabs)");
        }

        private bool? _previousInputEnabled;
        private bool? _previousMouseInput;

        private void SetGameInputEnabled(bool enabled)
        {
            InputHandler handler = InputHandler.Instance;
            if (handler == null || handler.inputActions == null)
            {
                return;
            }

            if (!enabled)
            {
                // Remember the prior state so another menu or mod is not overridden.
                _previousInputEnabled ??= handler.inputActions.Enabled;
                handler.inputActions.Enabled = false;
            }
            else
            {
                handler.inputActions.Enabled = _previousInputEnabled ?? true;
                _previousInputEnabled = null;
            }
        }

        /// <summary>
        /// Stops the game's EventSystem reacting to the pointer while our menu is
        /// open, the same way the game's own menus do it. Clicks never reach it,
        /// but hover tracking still followed the cursor.
        /// </summary>
        private void SetGameMouseTracking(bool enabled)
        {
            UIManager manager = UIManager.instance;
            if (manager == null || manager.inputModule == null)
            {
                return;
            }

            if (!enabled)
            {
                _previousMouseInput ??= manager.inputModule.allowMouseInput;
                manager.inputModule.allowMouseInput = false;
            }
            else if (_previousMouseInput.HasValue)
            {
                manager.inputModule.allowMouseInput = _previousMouseInput.Value;
                _previousMouseInput = null;
            }
        }

        private void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            OpenForPatches = false;
            _codexOpen = false;
            SetGameInputEnabled(true);
            SetGameMouseTracking(true);
            if (_freeze != null)
            {
                _freeze.Release();
                _freeze = null;
            }

            AssistPlugin.Log.LogInfo("Menu closed");
        }

        private void ScrollToSelection()
        {
            if (_selected < 0 || _selected >= _rowRects.Length)
            {
                return;
            }

            Rect row = _rowRects[_selected];
            if (row.height <= 0f)
            {
                return;
            }

            const float margin = 10f;
            if (row.y < _scroll.y)
            {
                _scroll.y = Mathf.Max(0f, row.y - margin);
            }
            else if (row.y + row.height > _scroll.y + _viewport)
            {
                _scroll.y = row.y + row.height - _viewport + margin;
            }

            _scroll.y = Mathf.Clamp(_scroll.y, 0f, Mathf.Max(0f, _contentHeight - _viewport));
        }

        private void OnGUI()
        {
            if (!_open)
            {
                return;
            }

            bool wantFont = AssistPlugin.UseGameFont.Value && GameFont.Font != null;
            float wantScale = Mathf.Clamp(AssistPlugin.FontScale.Value, 0.8f, 1.6f);
            if (wantFont != _fontApplied || !Mathf.Approximately(wantScale, _styleScale))
            {
                _fontApplied = wantFont;
                _title = null;
            }

            EnsureStyles();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            GUI.depth = -1000;

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.88f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            float width = Mathf.Min(900f, Screen.width - 80f);
            float height = Mathf.Min(720f, Screen.height - 80f);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;
            DrawFrame(panel, _styleScale <= 0f ? 1f : _styleScale);

            if (_codexOpen)
            {
                DrawCodex(panel);
                return;
            }

            GUI.Label(new Rect(panel.x + 28f, panel.y + 14f, panel.width - 56f, 40f), "Silksong Assist", _title);
            if (_pages.Count > 1)
            {
                float tabWidth = (panel.width - 56f) / _pages.Count;
                for (int t = 0; t < _pages.Count; t++)
                {
                    Rect tab = new Rect(panel.x + 28f + t * tabWidth, panel.y + 52f, tabWidth - 6f, 26f);
                    Color tabColour = GUI.color;
                    GUI.color = t == _pageIndex
                        ? new Color(1f, 0.84f, 0.42f)
                        : new Color(0.62f, 0.62f, 0.62f);
                    if (GUI.Button(tab, _pages[t].Title, _subtitle))
                    {
                        LoadPage(t);
                    }

                    GUI.color = tabColour;
                }
            }
            else
            {
                GUI.Label(
                    new Rect(panel.x + 30f, panel.y + 54f, panel.width - 60f, 24f),
                    Loc.T("The game is frozen while this is open. Changes apply immediately."),
                    _subtitle);
            }

            float footerLine = (_hint != null ? _hint.fontSize : 12) * 1.35f;
            float footerHeight = footerLine * 2f + 16f * (_styleScale <= 0f ? 1f : _styleScale);
            Rect view = new Rect(panel.x + 20f, panel.y + 88f, panel.width - 40f, panel.height - 88f - footerHeight - 6f);
            _viewport = view.height;

            if (Event.current.type == EventType.ScrollWheel)
            {
                _scroll.y += Event.current.delta.y * 22f;
                Event.current.Use();
            }

            _contentHeight = ComputeContentHeight();
            _scroll.y = Mathf.Clamp(_scroll.y, 0f, Mathf.Max(0f, _contentHeight - _viewport));

            GUI.BeginGroup(view);
            GUI.BeginGroup(new Rect(0f, -_scroll.y, view.width, _contentHeight));

            float y = 0f;
            for (int i = 0; i < _visible.Count; i++)
            {
                VisibleEntry entry = _visible[i];
                if (entry.Header)
                {
                    DrawHeader(i, new Rect(4f, y, view.width - 8f, _sectionHeight), view.width - 16f);
                    y += _sectionHeight;
                }
                else
                {
                    DrawRow(i, new Rect(4f, y, view.width - 8f, _rowHeight), view.width - 16f);
                    y += _rowHeight;
                }
            }

            GUI.EndGroup();
            GUI.EndGroup();

            // The legend sits outside the scroll area so it cannot be scrolled off.
            DrawFooter(panel, footerHeight, footerLine);
        }

        private static void DrawLine(Rect rect, Color colour)
        {
            Color previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        /// <summary>Hairline border with heavier corner brackets, echoing the game's frames.</summary>
        private static void DrawFrame(Rect panel, float k)
        {
            Color faint = new Color(1f, 1f, 1f, 0.28f);
            DrawLine(new Rect(panel.x, panel.y, panel.width, 1f), faint);
            DrawLine(new Rect(panel.x, panel.yMax - 1f, panel.width, 1f), faint);
            DrawLine(new Rect(panel.x, panel.y, 1f, panel.height), faint);
            DrawLine(new Rect(panel.xMax - 1f, panel.y, 1f, panel.height), faint);

            Color bright = new Color(1f, 1f, 1f, 0.75f);
            float length = 30f * k;
            float thickness = 2f * k;
            DrawLine(new Rect(panel.x, panel.y, length, thickness), bright);
            DrawLine(new Rect(panel.x, panel.y, thickness, length), bright);
            DrawLine(new Rect(panel.xMax - length, panel.y, length, thickness), bright);
            DrawLine(new Rect(panel.xMax - thickness, panel.y, thickness, length), bright);
            DrawLine(new Rect(panel.x, panel.yMax - thickness, length, thickness), bright);
            DrawLine(new Rect(panel.x, panel.yMax - length, thickness, length), bright);
            DrawLine(new Rect(panel.xMax - length, panel.yMax - thickness, length, thickness), bright);
            DrawLine(new Rect(panel.xMax - thickness, panel.yMax - length, thickness, length), bright);
        }

        private static void DrawDiamond(float centreX, float centreY, float size)
        {
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(centreX, centreY));
            Color colour = GUI.color;
            GUI.color = new Color(0.95f, 0.95f, 0.95f, 0.9f);
            GUI.DrawTexture(new Rect(centreX - size * 0.5f, centreY - size * 0.5f, size, size), Texture2D.whiteTexture);
            GUI.color = colour;
            GUI.matrix = previous;
        }

        /// <summary>Dark plate with a hairline border, in place of Unity's rounded button.</summary>
        private static bool LineButton(Rect rect, string text, GUIStyle style)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;

            Color edge = new Color(1f, 1f, 1f, 0.35f);
            DrawLine(new Rect(rect.x, rect.y, rect.width, 1f), edge);
            DrawLine(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), edge);
            DrawLine(new Rect(rect.x, rect.y, 1f, rect.height), edge);
            DrawLine(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), edge);

            GUI.Label(new Rect(rect.x, rect.y, rect.width, rect.height), text, style);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawFooter(Rect panel, float footerHeight, float lineHeight)
        {
            EnsurePrompts();

            float footerY = panel.y + panel.height - footerHeight;
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(panel.x + 12f, footerY - 4f, panel.width - 24f, footerHeight), Texture2D.whiteTexture);
            GUI.color = previous;

            bool pad = _padMode;
            HintLine(panel, footerY + 2f, lineHeight, pad
                ? new[] { "", "D-pad / stick: move", "", "Left/Right: adjust", "a", "toggle", "x", "hook on/off" }
                : new[] { "", "Arrows / WASD: move", "", "Left/Right: adjust", "", "Enter: toggle", "", "X: hook on/off" });
            HintLine(panel, footerY + lineHeight + 2f, lineHeight, pad
                ? new[] { "y", "reset", "b", "close", "", "L3: slow-mo", "start", "", "select", "menu" }
                : new[] { "", "R: reset", "", "Esc: close", "", "F9: slow-mo", "", "F8: menu" });
        }

        private void HintLine(Rect panel, float y, float lineHeight, string[] parts)
        {
            float k = _styleScale <= 0f ? 1f : _styleScale;
            float x = panel.x + 24f;
            float icon = lineHeight * 0.95f;
            bool ps = UsePlayStationGlyphs();

            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                string key = parts[i];
                string text = parts[i + 1];

                if (key.Length > 0)
                {
                    Sprite sprite = PromptSprite(key);
                    if (sprite != null)
                    {
                        DrawSprite(new Rect(x, y, icon, icon), sprite);
                        x += icon + 5f * k;
                    }
                    else if (ps && _prompts.TryGetValue(key, out Texture2D texture) && texture != null)
                    {
                        GUI.DrawTexture(new Rect(x, y, icon, icon), texture, ScaleMode.ScaleToFit, true);
                        x += icon + 5f * k;
                    }
                    else
                    {
                        // No sprite from the game: fall back to the letter itself.
                        GUIStyle keyStyle = _footerText ?? _hint;
                        string label = key.ToUpperInvariant();
                        float keyWidth = keyStyle.CalcSize(new GUIContent(label)).x;
                        GUI.Label(new Rect(x, y, keyWidth + 4f, lineHeight), label, _footerText);
                        x += keyWidth + 5f * k;
                    }
                }

                GUIStyle style = _footerText ?? _hint;
                float width = style.CalcSize(new GUIContent(text)).x;
                GUI.Label(new Rect(x, y, width + 4f, lineHeight), Loc.T(text), style);
                x += width + (text.Length == 0 ? 3f : 16f) * k;
            }
        }

        /// <summary>
        /// The game's own prompt sprites: universal letters for Xbox-style pads,
        /// the PS4 set when a Sony pad is active. Read off the live component so
        /// we never ship glyphs ourselves.
        /// </summary>
        private Sprite PromptSprite(string key)
        {
            UIButtonSkins skins = Skins();
            if (skins == null)
            {
                return null;
            }

            bool ps = UsePlayStationGlyphs();
            switch (key)
            {
                case "a":
                    return ps ? skins.ps4x : skins.a;
                case "b":
                    return ps ? skins.ps4circle : skins.b;
                case "x":
                    return ps ? skins.ps4square : skins.x;
                case "y":
                    return ps ? skins.ps4triangle : skins.y;
                case "start":
                    return ps && skins.options != null ? skins.options : skins.start;
                case "select":
                    return ps && skins.share != null ? skins.share : skins.select;
                default:
                    return null;
            }
        }

        private UIButtonSkins Skins()
        {
            if (_skins != null)
            {
                return _skins;
            }

            if (Time.unscaledTime < _skinsRetryAt)
            {
                return null;
            }

            _skinsRetryAt = Time.unscaledTime + 5f;
            try
            {
                foreach (UIButtonSkins skins in Resources.FindObjectsOfTypeAll<UIButtonSkins>())
                {
                    if (skins != null)
                    {
                        _skins = skins;
                        break;
                    }
                }
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Prompt skins unavailable: {error.Message}");
            }

            return _skins;
        }

        private static void DrawSprite(Rect rect, Sprite sprite)
        {
            Texture texture = sprite == null ? null : sprite.texture;
            if (texture == null || texture.width <= 0 || texture.height <= 0)
            {
                return;
            }

            Rect source = sprite.textureRect;
            Rect coords = new Rect(
                source.x / texture.width,
                source.y / texture.height,
                source.width / texture.width,
                source.height / texture.height);

            GUI.DrawTextureWithTexCoords(rect, texture, coords, true);
        }

        private static bool UsePlayStationGlyphs()
        {
            InputDevice device = InputManager.ActiveDevice;
            string name = device == null ? string.Empty : device.Name;
            if (string.IsNullOrEmpty(name))
            {
                // No device reported: keep the glyphs rather than guess wrongly.
                return true;
            }

            string lower = name.ToLowerInvariant();
            return !lower.Contains("xbox") && !lower.Contains("xinput");
        }

        private void EnsurePrompts()
        {
            if (_promptsLoaded)
            {
                return;
            }

            _promptsLoaded = true;
            foreach (string key in new[] { "a", "b", "x", "y" })
            {
                string path = Path.Combine(Paths.PluginPath, "icons", "prompt_" + key + ".png");
                try
                {
                    if (!File.Exists(path))
                    {
                        continue;
                    }

                    Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (texture.LoadImage(File.ReadAllBytes(path)))
                    {
                        _prompts[key] = texture;
                    }
                }
                catch (Exception error)
                {
                    AssistPlugin.Log.LogWarning($"Prompt icon {key} failed: {error.Message}");
                }
            }
        }

        private void DrawCodex(Rect panel)
        {
            GUI.Label(new Rect(panel.x + 28f, panel.y + 12f, panel.width - 56f, 40f), Loc.T("Tool codex"), _title);
            GUI.Label(new Rect(panel.x + 30f, panel.y + 50f, panel.width - 60f, 22f), ToolCodex.Summary(), _subtitle);
            GUI.Label(new Rect(panel.x + 30f, panel.y + 70f, panel.width - 60f, 22f), ToolCodex.EquippedLine(), _subtitle);

            Rect view = new Rect(panel.x + 20f, panel.y + 100f, panel.width - 40f, panel.height - 100f - 48f);
            _codexViewport = view.height;

            if (Event.current.type == EventType.ScrollWheel)
            {
                _codexScroll.y += Event.current.delta.y * 22f;
                Event.current.Use();
            }

            float k = _styleScale <= 0f ? 1f : _styleScale;
            float rowHeight = 56f * k;
            float contentHeight = _codex.Count * rowHeight + 8f;
            _codexScroll.y = Mathf.Clamp(_codexScroll.y, 0f, Mathf.Max(0f, contentHeight - _codexViewport));

            GUI.BeginGroup(view);
            GUI.BeginGroup(new Rect(0f, -_codexScroll.y, view.width, contentHeight));

            for (int i = 0; i < _codex.Count; i++)
            {
                ToolCodex.Entry entry = _codex[i];
                bool selected = i == _codexSelected;
                Rect row = new Rect(4f, i * rowHeight, view.width - 8f, rowHeight - 4f);

                Color previous = GUI.color;
                GUI.color = selected ? new Color(0.87f, 0.77f, 0.45f, 0.20f) : new Color(1f, 1f, 1f, 0.045f);
                GUI.DrawTexture(row, Texture2D.whiteTexture);
                GUI.color = previous;

                GUI.Label(new Rect(row.x + 12f * k, row.y + 6f * k, row.width - 140f * k, 24f * k),
                    (selected ? "> " : string.Empty) + entry.Name, _label);

                if (entry.Equipped)
                {
                    GUI.Label(new Rect(row.x + row.width - 100f * k, row.y + 6f * k, 92f * k, 24f * k), Loc.T("equipped"), _hint);
                }

                GUI.Label(new Rect(row.x + 12f * k, row.y + 28f * k, row.width - 24f * k, 24f * k), entry.Stats, _hint);
            }

            GUI.EndGroup();
            GUI.EndGroup();

            float footerY = panel.y + panel.height - 44f;
            Color footer = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(panel.x + 12f, footerY - 4f, panel.width - 24f, 42f), Texture2D.whiteTexture);
            GUI.color = footer;

            GUI.Label(new Rect(panel.x + 24f, footerY, panel.width - 48f, 18f),
                Loc.T("Live values, read from the running game. Nothing here is editable."), _hint);
            GUI.Label(new Rect(panel.x + 24f, footerY + 17f, panel.width - 48f, 18f),
                Loc.T("D-pad / left stick: scroll    B: back    L3: slow-mo    F8: close"), _hint);
        }

        private float ComputeContentHeight()
        {
            float height = 12f;
            for (int i = 0; i < _visible.Count; i++)
            {
                height += _visible[i].Header ? _sectionHeight : _rowHeight;
            }

            return height;
        }

        private void DrawHeader(int index, Rect rect, float contentWidth)
        {
            _rowRects[index] = rect;

            if (rect.y + rect.height < _scroll.y || rect.y > _scroll.y + _viewport)
            {
                return;
            }

            bool selected = index == _selected;
            if (!_padMode && rect.Contains(Event.current.mousePosition) && !selected)
            {
                _selected = index;
                selected = true;
            }

            Color previous = GUI.color;
            if (selected)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.08f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }

            GUI.color = previous;

            bool collapsed = _collapsed[_visible[index].Section];
            string title = (collapsed ? "+ " : "- ") + Loc.T(SectionTitles[_visible[index].Section]);
            GUI.Label(new Rect(rect.x + 4f, rect.y, contentWidth, rect.height), title, _section);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                _selected = index;
                ToggleSection(_visible[index].Section);
            }
        }

        private void DrawRow(int index, Rect rect, float contentWidth)
        {
            bool selected = index == _selected;
            _rowRects[index] = rect;

            if (rect.y + rect.height < _scroll.y || rect.y > _scroll.y + _viewport)
            {
                return;
            }

            // Hover moves the selection when the mouse is the active device, so
            // the highlight follows the pointer instead of only the d-pad.
            if (!_padMode && rect.Contains(Event.current.mousePosition) && _selected != index)
            {
                _selected = index;
                selected = true;
            }

            float k = _styleScale <= 0f ? 1f : _styleScale;

            if (selected)
            {
                Color highlighted = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.10f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = highlighted;
            }

            // Everything inside a row follows the text scale, otherwise bigger
            // type runs into the row below it.
            float ctrlH = 32f * k;
            float ctrlY = rect.y + (rect.height - ctrlH) * 0.5f;
            float textWidth = contentWidth - 350f * k;
            float textX = rect.x + 12f * k;

            Row row = _rows[_visible[index].Row];
            bool lit = row.SupportsToggle && row.IsOn;

            // The checkbox used to sit where the selection diamonds now are, so
            // the row itself is the switch: double-clicking the label toggles it.
            if (!_padMode
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 0
                && Event.current.clickCount >= 2
                && row.SupportsToggle
                && new Rect(rect.x, rect.y, textWidth + 12f * k, rect.height).Contains(Event.current.mousePosition))
            {
                _selected = index;
                row.ToggleOnOff();
                Event.current.Use();
            }

            float labelY = rect.y + 6f * k;
            float hintY = labelY + 24f * k;
            string name = Loc.T(row.Name);

            if (lit)
            {
                // Silver bloom: the same label drawn a hair offset, very faint,
                // reads as a glow at these sizes without a shader.
                Color glow = GUI.color;
                GUI.color = new Color(0.86f, 0.9f, 1f, 0.18f);
                float[] offsets = { -1.5f, 1.5f, 0f, 0f };
                for (int g = 0; g < offsets.Length; g++)
                {
                    float offsetX = offsets[g] * k;
                    float offsetY = g < 2 ? 0f : (g == 2 ? -1.5f : 1.5f) * k;
                    GUI.Label(new Rect(textX + offsetX, labelY + offsetY, textWidth, 24f * k), name, _label);
                }

                GUI.color = glow;
                DrawLine(
                    new Rect(rect.x + 2f * k, rect.y + 8f * k, 2f * k, rect.height - 16f * k),
                    new Color(0.86f, 0.9f, 1f, 0.55f));
            }

            Color textColour = GUI.color;
            if (lit)
            {
                GUI.color = new Color(0.9f, 0.94f, 1f);
            }

            GUI.Label(new Rect(textX, labelY, textWidth, 24f * k), name, _label);
            GUI.color = textColour;

            if (selected)
            {
                float nameWidth = _label.CalcSize(new GUIContent(name)).x;
                float centreY = labelY + 12f * k;
                DrawDiamond(textX - 10f * k, centreY, 7f * k);
                DrawDiamond(textX + nameWidth + 10f * k, centreY, 7f * k);
            }

            GUI.Label(new Rect(textX, hintY, textWidth, Mathf.Max(16f, rect.height - (hintY - rect.y) - 4f * k)),
                Loc.T(_rows[_visible[index].Row].Description), _hint);

            float controlsRight = rect.x + contentWidth - 8f;
            float resetW = 58f * k;
            if (row.ReadOnly)
            {
                if (!string.IsNullOrEmpty(row.DisplayValue))
                {
                    GUI.Label(new Rect(rect.xMax - 320f * k, ctrlY, 300f * k, ctrlH), row.DisplayValue, _value);
                }

                return;
            }

            float resetX = controlsRight - resetW;

            if (!(_rows[_visible[index].Row] is ActionRow) && LineButton(new Rect(resetX, ctrlY, resetW, ctrlH), "reset", _button))
            {
                _selected = index;
                _rows[_visible[index].Row].Reset();
            }

            switch (_rows[_visible[index].Row])
            {
                case FloatRow floatRow:
                    float plusW = 40f * k;
                    float valueW = 76f * k;
                    float plusX = resetX - 12f * k - plusW;
                    float valueX = plusX - valueW;
                    float minusX = valueX - plusW - 4f * k;

                    if (LineButton(new Rect(minusX, ctrlY, plusW, ctrlH), "-", _button))
                    {
                        _selected = index;
                        floatRow.Adjust(-1);
                    }

                    GUI.Label(new Rect(valueX, ctrlY, valueW, ctrlH), floatRow.Display, _value);

                    if (LineButton(new Rect(plusX, ctrlY, plusW, ctrlH), "+", _button))
                    {
                        _selected = index;
                        floatRow.Adjust(1);
                    }
                    break;

                case BoolRow boolRow:
                    GUIStyle toggle = boolRow.Value ? _toggleOn : _toggleOff;
                    if (LineButton(new Rect(resetX - 112f * k - 8f * k, ctrlY, 112f * k, ctrlH), boolRow.Value ? "On" : "Off", toggle))
                    {
                        _selected = index;
                        boolRow.Activate();
                    }
                    break;

                case ActionRow actionRow:
                    if (LineButton(new Rect(resetX - 112f * k - 8f * k, ctrlY, 112f * k, ctrlH), "open", _button))
                    {
                        _selected = index;
                        actionRow.Activate();
                    }
                    break;

                case PresetRow presetRow:
                    if (LineButton(new Rect(resetX - 200f * k - 8f * k, ctrlY, 200f * k, ctrlH), presetRow.Current, _button))
                    {
                        _selected = index;
                        presetRow.Activate();
                    }
                    break;

                case LanguageRow languageRow:
                    if (LineButton(new Rect(resetX - 160f * k - 8f * k, ctrlY, 160f * k, ctrlH), languageRow.Current, _button))
                    {
                        _selected = index;
                        languageRow.Adjust(1);
                    }
                    break;
            }
        }

        private static KeyCode ParseKey(string name)
        {
            if (!string.IsNullOrWhiteSpace(name) && Enum.TryParse(name.Trim(), true, out KeyCode key))
            {
                return key;
            }

            return KeyCode.F8;
        }

        private void EnsureStyles()
        {
            if (_title != null)
            {
                return;
            }

            float k = Mathf.Clamp(AssistPlugin.FontScale.Value, 0.8f, 1.6f);
            _styleScale = k;
            _rowHeight = RowHeight * k;
            _sectionHeight = SectionHeight * k;

            _title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28f * k), fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(0.95f, 0.95f, 0.95f);

            _subtitle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(13f * k) };
            _subtitle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);

            _section = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17f * k), fontStyle = FontStyle.Bold };
            _section.normal.textColor = new Color(0.92f, 0.92f, 0.92f);

            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15f * k), alignment = TextAnchor.MiddleLeft };
            _label.normal.textColor = Color.white;

            _hint = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(12f * k), wordWrap = true };
            _hint.normal.textColor = new Color(0.66f, 0.66f, 0.66f);

            _footerText = new GUIStyle(_hint) { wordWrap = false };

            _value = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17f * k), alignment = TextAnchor.MiddleCenter };
            _value.normal.textColor = new Color(0.95f, 0.95f, 0.95f);

            _button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14f * k) };

            _toggleOn = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14f * k) };
            _toggleOn.normal.textColor = new Color(0.4f, 1f, 0.55f);

            _toggleOff = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14f * k) };
            _toggleOff.normal.textColor = new Color(0.85f, 0.4f, 0.4f);

            Font font = _fontApplied ? GameFont.Font : null;
            if (font != null)
            {
                _title.font = font;
                _subtitle.font = font;
                _section.font = font;
                _label.font = font;
                _hint.font = font;
                _value.font = font;
                _button.font = font;
                _toggleOn.font = font;
                _toggleOff.font = font;
            }
        }

        private static Texture2D Solid(Color color)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private abstract class Row
        {
            protected Row(string name, string description)
            {
                Name = name;
                Description = description;
            }

            public string Name { get; }

            public string Description { get; }

            public virtual bool SupportsToggle => true;

            public virtual bool ReadOnly => false;

            public virtual string DisplayValue => null;

            public abstract bool IsOn { get; }

            public abstract void ToggleOnOff();

            public abstract void Adjust(int direction);

            public virtual void Activate()
            {
                Adjust(1);
            }

            public abstract void Reset();
        }

        private sealed class FloatRow : Row
        {
            private readonly ConfigEntry<float> _entry;
            private readonly ConfigEntry<bool> _enabled;
            private readonly float _min;
            private readonly float _max;
            private readonly float _step;
            private readonly string _suffix;

            public FloatRow(string name, string description, ConfigEntry<float> entry, float min, float max, float step, string suffix, ConfigEntry<bool> enabled)
                : base(name, description)
            {
                _entry = entry;
                _enabled = enabled;
                _min = min;
                _max = max;
                _step = step;
                _suffix = suffix;
            }

            public override bool SupportsToggle => _enabled != null;

            public override bool IsOn => _enabled == null || _enabled.Value;

            public override void ToggleOnOff()
            {
                if (_enabled != null)
                {
                    _enabled.Value = !_enabled.Value;
                }
            }

            public override void Adjust(int direction)
            {
                float next = _entry.Value + _step * direction;
                _entry.Value = Mathf.Round(Mathf.Clamp(next, _min, _max) / _step) * _step;
            }

            public string Display => _entry.Value.ToString("0.00", CultureInfo.InvariantCulture) + _suffix;

            public override void Reset()
            {
                _entry.Value = (float)_entry.DefaultValue;
            }
        }

        private sealed class ProxyRow : Row
        {
            private readonly MenuRow _inner;

            public ProxyRow(MenuRow inner)
                : base(inner.Name, inner.Description)
            {
                _inner = inner;
            }

            public override bool SupportsToggle => _inner.SupportsToggle;

            public override bool ReadOnly => _inner.ReadOnly;

            public override string DisplayValue => _inner.Value;

            public override bool IsOn => _inner.IsOn;

            public override void ToggleOnOff() => _inner.ToggleOnOff();

            public override void Adjust(int direction) => _inner.Adjust(direction);

            public override void Activate() => _inner.Activate();

            public override void Reset() => _inner.Reset();
        }

        private sealed class BoolRow : Row
        {
            private readonly ConfigEntry<bool> _entry;

            public BoolRow(string name, string description, ConfigEntry<bool> entry)
                : base(name, description)
            {
                _entry = entry;
            }

            public bool Value => _entry.Value;

            public override bool IsOn => _entry.Value;

            public override void ToggleOnOff()
            {
                _entry.Value = !_entry.Value;
            }

            public override void Adjust(int direction)
            {
                _entry.Value = !_entry.Value;
            }

            public override void Activate()
            {
                _entry.Value = !_entry.Value;
            }

            public override void Reset()
            {
                _entry.Value = (bool)_entry.DefaultValue;
            }
        }

        private sealed class LanguageRow : Row
        {
            private readonly ConfigEntry<string> _entry;
            private readonly List<string> _options = new List<string>();
            private int _index;

            public LanguageRow(string name, string description, ConfigEntry<string> entry)
                : base(name, description)
            {
                _entry = entry;
                Reset();
            }

            public string Current => _options.Count == 0 ? "auto" : _options[_index];

            public override bool SupportsToggle => false;

            public override bool IsOn => false;

            public override void ToggleOnOff()
            {
            }

            public override void Adjust(int direction)
            {
                if (_options.Count == 0)
                {
                    return;
                }

                _index = (_index + direction + _options.Count) % _options.Count;
                _entry.Value = _options[_index];
                Loc.Reload();
            }

            public override void Activate()
            {
                Adjust(1);
            }

            public override void Reset()
            {
                _options.Clear();
                _options.Add("auto");

                try
                {
                    string folder = Path.Combine(Paths.PluginPath, "Localization");
                    if (Directory.Exists(folder))
                    {
                        foreach (string file in Directory.GetFiles(folder, "*.json"))
                        {
                            _options.Add(Path.GetFileNameWithoutExtension(file).ToLowerInvariant());
                        }

                        if (_options.Count > 2)
                        {
                            _options.Sort(1, _options.Count - 1, StringComparer.OrdinalIgnoreCase);
                        }
                    }
                }
                catch (Exception error)
                {
                    AssistPlugin.Log.LogWarning($"Language list failed: {error.Message}");
                }

                string current = string.IsNullOrEmpty(_entry.Value) ? "auto" : _entry.Value.ToLowerInvariant();
                _index = Math.Max(0, _options.IndexOf(current));
            }
        }

        private sealed class PresetRow : Row
        {
            private readonly Func<List<string>> _files;
            private readonly Func<string, bool> _load;
            private List<string> _list;
            private int _index;

            public PresetRow(string name, string description, Func<List<string>> files, Func<string, bool> load)
                : base(name, description)
            {
                _files = files;
                _load = load;
                Reset();
            }

            public string Current => _list == null || _list.Count == 0
                ? Loc.T("no presets yet")
                : System.IO.Path.GetFileNameWithoutExtension(_list[_index]);

            public override bool SupportsToggle => false;

            public override bool IsOn => false;

            public override void ToggleOnOff()
            {
            }

            public override void Adjust(int direction)
            {
                if (_list == null || _list.Count == 0)
                {
                    return;
                }

                _index = (_index + direction + _list.Count) % _list.Count;
            }

            public override void Activate()
            {
                if (_list != null && _list.Count > 0)
                {
                    _load(_list[_index]);
                }
            }

            public override void Reset()
            {
                _list = _files();
                _index = 0;
            }
        }

        private sealed class ActionRow : Row
        {
            private readonly Action _action;

            public ActionRow(string name, string description, Action action)
                : base(name, description)
            {
                _action = action;
            }

            public override bool SupportsToggle => false;

            public override bool IsOn => false;

            public override void ToggleOnOff()
            {
            }

            public override void Adjust(int direction)
            {
            }

            public override void Activate()
            {
                _action();
            }

            public override void Reset()
            {
            }
        }
    }
}
