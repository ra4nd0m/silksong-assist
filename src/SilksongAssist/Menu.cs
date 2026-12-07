using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using InControl;
using UnityEngine;

namespace SilksongAssist
{
    internal class AssistMenu : MonoBehaviour
    {
        private bool _open;
        private TimeManager.TimeControlInstance _freeze;
        private Vector2 _scroll;
        private int _selected;
        private readonly List<Row> _rows = new List<Row>();
        private KeyCode _menuKey = KeyCode.F8;
        private float _navRepeat;

        internal static bool OpenForPatches { get; private set; }
        internal static bool ComboHeld { get; private set; }

        private GUIStyle _title;
        private GUIStyle _subtitle;
        private GUIStyle _section;
        private GUIStyle _label;
        private GUIStyle _hint;
        private GUIStyle _value;
        private GUIStyle _button;
        private GUIStyle _toggleOn;
        private GUIStyle _toggleOff;
        private GUIStyle _row;
        private GUIStyle _rowSelected;
        private Texture2D _rowTex;
        private Texture2D _rowSelectedTex;

        private void Awake()
        {
            _menuKey = ParseKey(AssistPlugin.MenuKeyName.Value);
            AssistPlugin.MenuKeyName.SettingChanged += (_, __) => _menuKey = ParseKey(AssistPlugin.MenuKeyName.Value);
            BuildRows();
        }

        private void BuildRows()
        {
            _rows.Clear();
            _rows.Add(new BoolRow("Ignore body contact",
                "Bumping into an enemy does nothing. Separate attacks still connect.",
                AssistPlugin.ImmuneToContact));
            _rows.Add(new FloatRow("Incoming damage", "Scales what enemy attacks do to you. 1 = vanilla, 0 = attacks do nothing.",
                AssistPlugin.DamageTakenMultiplier, 0f, 1f, 0.05f, ""));
            _rows.Add(new BoolRow("Also scale platforming hazards",
                "Applies the damage scale to spikes, acid, lava, steam and the like.",
                AssistPlugin.AffectsPlatformingHazards));
            _rows.Add(new FloatRow("Invincibility after a hit", "The main forgiveness knob: how long you stay safe after taking damage.",
                AssistPlugin.InvulnerabilityMultiplier, 1f, 5f, 0.25f, "x"));
            _rows.Add(new FloatRow("Your damage to enemies", "Raise it to clear crowded waves faster.",
                AssistPlugin.EnemyDamageMultiplier, 0.5f, 5f, 0.25f, "x"));
            _rows.Add(new FloatRow("Gap between enemy attacks",
                "Stretches enemy recovery pauses, so they attack less often. 1 = vanilla.",
                AssistPlugin.RecoveryDelayMultiplier, 1f, 3f, 0.1f, "x"));
            _rows.Add(new FloatRow("Enemy wind-up speed",
                "Playback speed of anticipation animations. 0.5 = twice as long to react. 1 = vanilla.",
                AssistPlugin.TelegraphSpeed, 0.2f, 1f, 0.05f, "x"));
            _rows.Add(new FloatRow("Slow-mo speed", "Time scale while slow motion is on. 0.5 = half speed. Toggle it with L3 in game.",
                AssistPlugin.SlowMoFactor, 0.1f, 1f, 0.05f, "x"));
        }

        private void Update()
        {
            if (Input.GetKeyDown(_menuKey))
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

            ComboHeld = Gamepad.MenuComboHeld;

            if (ComboHeld && !_comboWasHeld)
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

            _comboWasHeld = ComboHeld;

            if (_open)
            {
                Navigate();
            }
        }

        private bool _comboWasHeld;

        private void Navigate()
        {
            float dt = Time.unscaledDeltaTime;
            _navRepeat -= dt;

            int vertical = GetVertical();
            int horizontal = GetHorizontal();

            if (_navRepeat <= 0f)
            {
                if (vertical != 0)
                {
                    _selected = (_selected + vertical + _rows.Count) % _rows.Count;
                    _scroll = Vector2.zero;
                    _navRepeat = 0.18f;
                }
                else if (horizontal != 0)
                {
                    _rows[_selected].Adjust(horizontal);
                    _navRepeat = 0.12f;
                    return;
                }
            }

            if (Gamepad.Pressed(InputControlType.Action1)
                || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space))
            {
                _rows[_selected].Activate();
            }

            if (Gamepad.Pressed(InputControlType.Action2)
                || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                _rows[_selected].Reset();
            }
        }

        private int GetVertical()
        {
            if (Gamepad.Pressed(InputControlType.DPadUp) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            {
                return -1;
            }

            if (Gamepad.Pressed(InputControlType.DPadDown) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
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
            if (Gamepad.Pressed(InputControlType.DPadLeft) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                return -1;
            }

            if (Gamepad.Pressed(InputControlType.DPadRight) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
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
            _open = true;
            OpenForPatches = true;
            _freeze = TimeManager.CreateTimeControl(0f);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            AssistPlugin.Log.LogInfo("Menu opened");
        }

        private void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            OpenForPatches = false;
            if (_freeze != null)
            {
                _freeze.Release();
                _freeze = null;
            }

            AssistPlugin.Log.LogInfo("Menu closed");
        }

        private void OnGUI()
        {
            if (!_open)
            {
                return;
            }

            EnsureStyles();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            GUI.depth = -1000;

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            float width = Mathf.Min(900f, Screen.width - 80f);
            float height = Mathf.Min(700f, Screen.height - 80f);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.color = new Color(0.04f, 0.05f, 0.06f, 0.97f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(0.87f, 0.77f, 0.45f, 0.5f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), Texture2D.whiteTexture);
            GUI.color = previous;

            GUILayout.BeginArea(new Rect(panel.x + 28f, panel.y + 20f, panel.width - 56f, panel.height - 40f));
            GUILayout.Label("Silksong Assist", _title);
            GUILayout.Label("The game is frozen while this is open. Changes apply immediately.", _subtitle);
            GUILayout.Space(8f);

            _scroll = GUILayout.BeginScrollView(_scroll);

            Section("Combat");
            for (int i = 0; i < 7; i++)
            {
                DrawRow(i);
            }

            Section("Slow motion");
            DrawRow(7);

            GUILayout.Space(12f);
            GUILayout.Label("D-pad or left stick: move   Left/Right: adjust   A: toggle   B: close   L3: slow-mo   F8: menu", _hint);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Section(string text)
        {
            GUILayout.Space(6f);
            GUILayout.Label(text, _section);
        }

        private void DrawRow(int index)
        {
            bool selected = index == _selected;
            GUILayout.BeginVertical(selected ? _rowSelected : _row);
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(520f));
            GUILayout.Label((selected ? "> " : "   ") + _rows[index].Name, _label);
            GUILayout.Label(_rows[index].Description, _hint);
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();

            if (_rows[index] is FloatRow floatRow)
            {
                if (GUILayout.Button("-", _button, GUILayout.Width(40f), GUILayout.Height(34f)))
                {
                    _selected = index;
                    floatRow.Adjust(-1);
                }

                GUILayout.Label(floatRow.Display, _value, GUILayout.Width(78f), GUILayout.Height(34f));

                if (GUILayout.Button("+", _button, GUILayout.Width(40f), GUILayout.Height(34f)))
                {
                    _selected = index;
                    floatRow.Adjust(1);
                }
            }
            else if (_rows[index] is BoolRow boolRow)
            {
                GUIStyle style = boolRow.Value ? _toggleOn : _toggleOff;
                if (GUILayout.Button(boolRow.Value ? "On" : "Off", style, GUILayout.Width(96f), GUILayout.Height(34f)))
                {
                    _selected = index;
                    boolRow.Activate();
                }
            }

            if (GUILayout.Button("reset", _button, GUILayout.Width(58f), GUILayout.Height(34f)))
            {
                _selected = index;
                _rows[index].Reset();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(4f);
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

            _rowTex = Solid(new Color(1f, 1f, 1f, 0.045f));
            _rowSelectedTex = Solid(new Color(0.87f, 0.77f, 0.45f, 0.18f));

            _title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(0.93f, 0.85f, 0.6f);

            _subtitle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            _subtitle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);

            _section = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _section.normal.textColor = new Color(0.85f, 0.75f, 0.45f);

            _label = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            _label.normal.textColor = Color.white;

            _hint = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            _hint.normal.textColor = new Color(0.66f, 0.66f, 0.66f);

            _value = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
            _value.normal.textColor = new Color(0.93f, 0.85f, 0.6f);

            _button = new GUIStyle(GUI.skin.button) { fontSize = 14 };

            _toggleOn = new GUIStyle(GUI.skin.button) { fontSize = 14 };
            _toggleOn.normal.textColor = new Color(0.4f, 1f, 0.55f);

            _toggleOff = new GUIStyle(GUI.skin.button) { fontSize = 14 };
            _toggleOff.normal.textColor = new Color(0.85f, 0.4f, 0.4f);

            _row = new GUIStyle { padding = new RectOffset(10, 10, 6, 6) };
            _row.normal.background = _rowTex;

            _rowSelected = new GUIStyle { padding = new RectOffset(10, 10, 6, 6) };
            _rowSelected.normal.background = _rowSelectedTex;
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
            private readonly float _min;
            private readonly float _max;
            private readonly float _step;
            private readonly string _suffix;

            public FloatRow(string name, string description, ConfigEntry<float> entry, float min, float max, float step, string suffix)
                : base(name, description)
            {
                _entry = entry;
                _min = min;
                _max = max;
                _step = step;
                _suffix = suffix;
            }

            public string Display => _entry.Value.ToString("0.00", CultureInfo.InvariantCulture) + _suffix;

            public override void Adjust(int direction)
            {
                float next = _entry.Value + _step * direction;
                _entry.Value = Mathf.Round(Mathf.Clamp(next, _min, _max) / _step) * _step;
            }

            public override void Reset()
            {
                _entry.Value = (float)_entry.DefaultValue;
            }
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
    }
}
