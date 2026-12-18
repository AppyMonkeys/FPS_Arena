using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Octo.DebugTools
{
    /// <summary>
    /// On-screen cheat panel for the settings assets in the scene that tick their own settings for it: any
    /// <see cref="CheatPanelSettings"/> held by an object in the scene (the Octopus Robot level's robots, hammer, jetpack
    /// and hunter flies, say), or put in its optional Extra Settings Assets for one the search cannot see. Drop it in a
    /// level (a prefab of it, say) and every such asset's ticked settings are listed.
    /// F1 toggles it open and shut, and so does the pad with L2, d-pad down and X held together. D-pad (or arrow
    /// keys) up/down picks a parameter, and left/right changes it (for a bool parameter, either direction just
    /// toggles it).
    /// <para>
    /// The menu is in tabs: one for each tab the scene's ticking settings assets name (Red Robots, Player Robot with its
    /// hammer and jetpack, Flies), in their Tab Order, then those of the panel's own rows, if a subclass gives it any
    /// (<see cref="BuildDefaultParameters"/>: the octopus labs' Crabs, Piranhas and Octopus, in <c>OctopusLabCheatPanel</c>).
    /// A tab lists only its own settings, and only tabs with something to list are there. Up from the top of a list is the row of tabs,
    /// where left/right changes tab; a tab can also be clicked with the mouse.
    /// </para>
    /// It stays up until it is closed — nothing hides it on its own.
    /// <para>
    /// In Lokko the pad's Start/Options button opens Lokko's pause menu, so the pad opens the panel with three
    /// buttons held at once instead: L2, d-pad down and X (the bottom face button), which nothing uses together.
    /// It also lives and dies with the lab scene; kept across scene loads, it followed the player back into every
    /// other Lokko level.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class CheatPanel : MonoBehaviour
    {
        // What a line in the menu is: a category heading, a tunable value, or a button.
        private enum RowKind { Header, Parameter, Action }
        private enum RowAction { None, ResetAll, Close }

        /// <summary>One line of the menu, built from the parameter list.</summary>
        private struct Row
        {
            public RowKind kind;
            public string text;
            public TunerParameter parameter;
            public RowAction action;
        }

        /// <summary>One tab of the menu: its name, its lines, and where its selection and its scrolling were left.</summary>
        private sealed class Tab
        {
            public string name;
            public readonly List<Row> rows = new List<Row>();
            public int selectedRow;
            public float scrollOffset;

            /// <summary>Only while the tab is being built: the category of the line added last.</summary>
            public string lastCategory;
        }

        private const int Up = 0;
        private const int Down = 1;
        private const int Left = 2;
        private const int Right = 3;

        /// <summary>
        /// Optional, and empty in most levels: settings assets to list as well as the ones found in the scene's objects,
        /// for those the search cannot see (<see cref="FindTickingAssets"/>). One found anyway is listed once.
        /// </summary>
        [Header("Extra Settings Assets (Optional)")]
        [Tooltip("OPTIONAL: leave empty in most levels. The panel finds by itself every settings asset (one inheriting " +
                 "CheatPanelSettings) held in a field of an object in the scene. Add one here only if it is not found " +
                 "that way: its object is spawned after the panel is first opened, it sits in a list or array or inside " +
                 "a nested class, or it is only loaded from Resources. Read when the panel is first opened; an asset " +
                 "the scene has as well is listed once.")]
        [SerializeField] private List<CheatPanelSettings> _extraSettings = new List<CheatPanelSettings>();

        [Header("Behaviour")]
        [Tooltip("How long a direction must be held before it starts repeating")]
        [SerializeField, Min(0f)] private float holdRepeatDelay = 0.4f;

        [Tooltip("Time between repeats while a direction is held")]
        [SerializeField, Min(0.01f)] private float holdRepeatInterval = 0.06f;

        [Tooltip("Step multiplier while the right shoulder button (or Shift) is held")]
        [SerializeField, Min(1f)] private float coarseStepMultiplier = 10f;

        [Tooltip("F1 opens and shuts the panel, and the arrow keys mirror the d-pad. Off, only the pad opens it " +
                 "(L2 + d-pad down + X)")]
        [SerializeField] private bool keyboardFallback = true;

        [Header("Layout")]
        [SerializeField] private float panelWidth = 460f;
        [SerializeField] private Vector2 panelMargin = new Vector2(24f, 24f);
        [SerializeField] private bool anchorRight;

        /// <summary>
        /// The rows of the menu. Left empty, the built-in list from <see cref="BuildDefaultParameters"/> is
        /// used — which is also the only place new defaults show up, so a scene that has saved its own list
        /// won't pick up rows added to the code.
        /// </summary>
        [Header("Parameters")]
        [SerializeField] private List<TunerParameter> parameters = new List<TunerParameter>();

        private static CheatPanel _instance;

        private readonly List<Tab> _tabs = new List<Tab>();
        private readonly float[] _nextRepeatTime = new float[4];
        private readonly bool[] _wasHeld = new bool[4];

        private bool _isOpen;

        /// <summary>The tab being shown.</summary>
        private int _tabIndex;

        /// <summary>
        /// The selection is on the row of tabs, where left/right changes tab, rather than on a line of the list.
        /// That is where it starts, so the first thing done on opening the panel is to pick a tab.
        /// </summary>
        private bool _onTabBar = true;

        /// <summary>The pad's three buttons were all down last frame, so holding them does not toggle twice.</summary>
        private bool _padChordWasHeld;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _valueStyle;
        private GUIStyle _toggleOnStyle;
        private GUIStyle _toggleOffStyle;
        private GUIStyle _footerStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _tabSelectedStyle;
        private Texture2D _pixel;

        /// <summary>
        /// The settings assets held by objects in the scene that tick their own rows (<see cref="CheatPanelSettings"/>), in
        /// their Tab Order: looked for when the panel is first opened. Null until then: NonSerialized, or the Editor's reload on entering
        /// Play brings it back as an empty list, as if it had looked and found none.
        /// </summary>
        [System.NonSerialized]
        private List<CheatPanelSettings> _tickingAssets;

        /// <summary>The rows made from their ticks, by asset and field: kept, so a row keeps its default (for Reset) when the menu is rebuilt.</summary>
        private readonly Dictionary<(CheatPanelSettings, string), TunerParameter> _tickedRows =
            new Dictionary<(CheatPanelSettings, string), TunerParameter>();

        /// <summary>What was ticked when the menu was last built: the menu is built again only when it changes. Null (not "") until then.</summary>
        [System.NonSerialized]
        private string _tickedSignature;

        /// <summary>How wide each tab's cell is drawn, worked out by <see cref="FitTabBar"/> for the bar width it holds.</summary>
        private float[] _tabCellWidths;
        private float _tabBarFittedTo;

        private const float RowHeight = 30f;
        private const float HeaderHeight = 34f;
        private const float TitleHeight = 44f;
        private const float TabBarHeight = 36f;
        private const float FooterHeight = 58f;


        // One panel only. Finds the configs its own rows drive (a subclass's), then binds every
        // parameter to its field and builds the menu.
        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;

            FindConfigs();

            if (parameters == null || parameters.Count == 0)
                parameters = BuildDefaultParameters();

            BindParameters();
            BuildTabs();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// Brings the rows the scene's settings assets tick for themselves up to date, and builds the menu again if they
        /// changed (staying on the tab it was on). The assets are looked for the first time only; their ticks are read
        /// every time, so a setting ticked in the Inspector while playing is listed from the next opening.
        /// <para>
        /// An asset's rows go on its own tab, in the order its class declares them, named and headed as in the Inspector
        /// (<see cref="CheatPanelSettings.RowLabelFor"/>, <see cref="CheatPanelSettings.RowCategoryFor"/>). They are put
        /// first, the assets in their Tab Order, so their tabs come before the panel's own.
        /// </para>
        /// </summary>
        private void RefreshTickedRows()
        {
            if (_tickingAssets == null) _tickingAssets = FindTickingAssets(_extraSettings);

            var signature = new System.Text.StringBuilder();
            foreach (CheatPanelSettings asset in _tickingAssets)
            {
                if (asset == null) continue;

                signature.Append(asset.GetInstanceID()).Append('>').Append(asset.CheatPanelTab);
                foreach (string fieldName in asset.CheatPanelFields)
                    signature.Append('|').Append(fieldName);

                signature.Append(';');
            }

            if (signature.ToString() == _tickedSignature) return;
            bool firstBuild = _tickedSignature == null;
            _tickedSignature = signature.ToString();

            var rows = new List<TunerParameter>();
            foreach (CheatPanelSettings asset in _tickingAssets)
            {
                if (asset == null) continue;

                foreach (FieldInfo field in CheatPanelSettings.CheatPanelFieldsOf(asset.GetType()))
                {
                    if (!asset.IsInCheatPanel(field.Name)) continue;

                    // A vector is a row for each of its parts.
                    int parts = CheatPanelSettings.PartsOf(field);
                    for (int part = parts > 0 ? 0 : -1; part < parts; part++)
                    {
                        TunerParameter row = TickedRow(asset, field, part);
                        if (row != null) rows.Add(row);
                    }
                }
            }

            // The first time, the menu starts on its first tab (Red Robots), as if these tabs had been there all along;
            // after that it stays on the tab it was on.
            string tabWas = !firstBuild && CurrentTab != null ? CurrentTab.name : null;
            bool onTabBarWas = _onTabBar;

            // First, so their tabs come before the panel's own (Crabs, Piranhas, Octopus).
            parameters.RemoveAll(parameter => parameter.target == TunerTarget.TickedOnAsset);
            parameters.InsertRange(0, rows);

            BuildTabs();

            int tabIndex = tabWas != null ? _tabs.FindIndex(tab => tab.name == tabWas) : -1;
            if (tabIndex >= 0)
            {
                _tabIndex = tabIndex;
                _onTabBar = onTabBarWas;
            }
        }

        /// <summary>
        /// The row for a ticked setting of <paramref name="asset"/> (<paramref name="part"/> of a vector, -1 for a single
        /// value). Made once, with its range worked out from what the setting is now: it keeps that range (and its default,
        /// for Reset) however far it is moved. Null if it cannot be bound.
        /// </summary>
        private TunerParameter TickedRow(CheatPanelSettings asset, FieldInfo field, int part)
        {
            string path = CheatPanelSettings.RowPathFor(field, part);
            var key = (asset, path);
            if (!_tickedRows.TryGetValue(key, out TunerParameter row))
            {
                CheatPanelSettings.RangeFor(field, part, asset, out float min, out float max, out float step);
                row = new TunerParameter
                {
                    target = TunerTarget.TickedOnAsset,
                    fieldName = path,
                    label = CheatPanelSettings.RowLabelFor(field, part),
                    category = CheatPanelSettings.RowCategoryFor(field),
                    min = min,
                    max = max,
                    step = step
                };

                if (!row.Bind(asset)) return null;
                _tickedRows[key] = row;
            }

            row.tab = asset.CheatPanelTab;
            return row;
        }

        /// <summary>
        /// The <see cref="CheatPanelSettings"/> assets held in the fields of the scene's objects (a robot's or a hunter fly's
        /// settings, say) and those in <paramref name="__extras"/> (the optional Extra Settings Assets), each once, by Tab
        /// Order, then tab, then name. Looked for once, when the panel is first opened.
        /// <para>
        /// The search sees a field of a scene object's script that holds one asset. It misses objects spawned after that,
        /// lists and arrays, nested classes, and assets only loaded from Resources: those go in the extras.
        /// </para>
        /// </summary>
        private static List<CheatPanelSettings> FindTickingAssets(List<CheatPanelSettings> __extras)
        {
            var found = new List<CheatPanelSettings>();
            var seen = new HashSet<CheatPanelSettings>();
            var fieldsOf = new Dictionary<System.Type, FieldInfo[]>();

            if (__extras != null)
            {
                foreach (CheatPanelSettings extra in __extras)
                {
                    if (extra != null && seen.Add(extra)) found.Add(extra);
                }
            }

            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour == null) continue;

                System.Type type = behaviour.GetType();
                if (!fieldsOf.TryGetValue(type, out FieldInfo[] fields))
                {
                    fields = SettingsFieldsOn(type);
                    fieldsOf[type] = fields;
                }

                foreach (FieldInfo field in fields)
                {
                    if (field.GetValue(behaviour) is CheatPanelSettings settings && settings != null && seen.Add(settings))
                        found.Add(settings);
                }
            }

            found.Sort((a, b) =>
            {
                int byOrder = a.CheatPanelOrder.CompareTo(b.CheatPanelOrder);
                if (byOrder != 0) return byOrder;

                int byTab = string.CompareOrdinal(a.CheatPanelTab, b.CheatPanelTab);
                return byTab != 0 ? byTab : string.CompareOrdinal(a.name, b.name);
            });

            return found;
        }

        /// <summary>The fields of <paramref name="type"/> (and the classes it comes from) that hold a <see cref="CheatPanelSettings"/>.</summary>
        private static FieldInfo[] SettingsFieldsOn(System.Type type)
        {
            var fields = new List<FieldInfo>();
            for (System.Type on = type; on != null && on != typeof(MonoBehaviour); on = on.BaseType)
            {
                foreach (FieldInfo field in on.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                                                         BindingFlags.DeclaredOnly))
                {
                    if (typeof(CheatPanelSettings).IsAssignableFrom(field.FieldType)) fields.Add(field);
                }
            }

            return fields.ToArray();
        }

        private void BindParameters()
        {
            foreach (var parameter in parameters)
                parameter.Bind(SourceFor(parameter.target));
        }

        /// <summary>
        /// For a subclass with rows of its own (<see cref="BuildDefaultParameters"/>): finds the config assets they drive,
        /// before they are bound. Called once, from Awake. Nothing to find here: ticked rows bind to their own asset.
        /// </summary>
        protected virtual void FindConfigs()
        {
        }

        /// <summary>
        /// The config asset a parameter aimed at <paramref name="target"/> reads and writes: a subclass's, for its own rows.
        /// None here (a ticked row is bound to its asset as it is made).
        /// </summary>
        protected virtual ScriptableObject SourceFor(TunerTarget target)
        {
            return null;
        }

        /// <summary>
        /// Which tab a parameter of the panel's own rows is listed on, by the config asset it drives (a subclass says).
        /// A ticked row goes on its asset's tab instead.
        /// </summary>
        protected virtual string TabFor(TunerTarget target)
        {
            return "Other";
        }

        /// <summary>
        /// Lays the menu out, a tab at a time. The tabs come in the order their first parameter has in the list,
        /// and one with no bound parameter is not made at all, so a scene without robots has no Robots tab. Inside
        /// a tab: a heading whenever the category changes (so parameters of one category should sit together in
        /// the list), each bound parameter, then the Reset and Close buttons, which every tab ends with.
        /// </summary>
        private void BuildTabs()
        {
            _tabs.Clear();

            foreach (var parameter in parameters)
            {
                if (!parameter.IsBound) continue;

                Tab tab = TabNamed(parameter.tab ?? TabFor(parameter.target));

                if (parameter.category != tab.lastCategory)
                {
                    tab.lastCategory = parameter.category;
                    tab.rows.Add(new Row { kind = RowKind.Header, text = parameter.category });
                }

                tab.rows.Add(new Row { kind = RowKind.Parameter, text = parameter.label, parameter = parameter });
            }

            // Nothing to tune at all: one tab with just the buttons, so the panel still opens and shuts.
            if (_tabs.Count == 0) _tabs.Add(new Tab { name = "Menu" });

            foreach (Tab tab in _tabs)
            {
                tab.rows.Add(new Row { kind = RowKind.Header, text = "Menu" });
                tab.rows.Add(new Row { kind = RowKind.Action, text = "Reset all to defaults", action = RowAction.ResetAll });
                tab.rows.Add(new Row { kind = RowKind.Action, text = "Close menu", action = RowAction.Close });

                tab.selectedRow = Mathf.Max(0, NextSelectable(tab, -1, 1));
                tab.scrollOffset = 0f;
            }

            _tabIndex = 0;
            _onTabBar = true;
            _tabCellWidths = null;
        }

        /// <summary>The tab of that name, made and added at the end if there is none yet.</summary>
        private Tab TabNamed(string tabName)
        {
            foreach (Tab tab in _tabs)
            {
                if (tab.name == tabName) return tab;
            }

            var added = new Tab { name = tabName };
            _tabs.Add(added);
            return added;
        }

        private Tab CurrentTab => _tabs.Count > 0 ? _tabs[Mathf.Clamp(_tabIndex, 0, _tabs.Count - 1)] : null;

        // ---------------------------------------------------------------- input

        private void Update()
        {
            // Read the directions every frame, open or shut, so the hold-repeat state stays in step
            // with the pad. Skip it while closed and a direction held across the open would come
            // back as a fresh press.
            ReadDirections(out bool up, out bool down, out bool left, out bool right);

            bool upPressed = Repeat(Up, up);
            bool downPressed = Repeat(Down, down);
            bool leftPressed = Repeat(Left, left);
            bool rightPressed = Repeat(Right, right);

            // The developer console or bug report owns the input; the repeat state above stays in step.
            if (OverlayInputBlock.IsBlocked) return;

            if (TogglePressed())
            {
                if (_isOpen) Close();
                else Open();

                return;
            }

            if (!_isOpen) return;

            if (upPressed) MoveSelection(-1);
            if (downPressed) MoveSelection(1);
            if (leftPressed) Activate(-1);
            if (rightPressed) Activate(1);
        }

        /// <summary>
        /// F1 on the keyboard flips the panel open or shut, and so does the pad with L2, d-pad down and X held
        /// together. Not Start: that's Lokko's pause button.
        /// </summary>
        private bool TogglePressed()
        {
            if (PadChordPressed())
            {
                // D-pad down is part of the chord and is also "next row": still held from opening the panel, it
                // must not start stepping down the list.
                SuppressUntilRelease(Down);
                return true;
            }

            if (!keyboardFallback) return false;

            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.f1Key.wasPressedThisFrame;
        }

        /// <summary>
        /// True on the frame the last of the pad's three goes down: L2, d-pad down and X (the bottom face button,
        /// Cross on a PlayStation pad). Held, it does not fire again until one of them has been let go.
        /// <para>
        /// Read straight off the pad from Update, the way the d-pad is read for the menu. Nothing here runs
        /// inside an input callback.
        /// </para>
        /// </summary>
        private bool PadChordPressed()
        {
            var pad = Gamepad.current;
            bool held = pad != null && pad.leftTrigger.isPressed && pad.dpad.down.isPressed && pad.buttonSouth.isPressed;

            bool pressed = held && !_padChordWasHeld;
            _padChordWasHeld = held;
            return pressed;
        }

        private void ReadDirections(out bool up, out bool down, out bool left, out bool right)
        {
            up = down = left = right = false;

            var pad = Gamepad.current;
            if (pad != null)
            {
                up = pad.dpad.up.isPressed;
                down = pad.dpad.down.isPressed;
                left = pad.dpad.left.isPressed;
                right = pad.dpad.right.isPressed;
            }

            if (!keyboardFallback) return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            up |= keyboard.upArrowKey.isPressed;
            down |= keyboard.downArrowKey.isPressed;
            left |= keyboard.leftArrowKey.isPressed;
            right |= keyboard.rightArrowKey.isPressed;
        }

        /// <summary>Press edge plus key-repeat while held.</summary>
        private bool Repeat(int direction, bool isHeld)
        {
            if (!isHeld)
            {
                _wasHeld[direction] = false;
                return false;
            }

            float now = Time.unscaledTime;

            if (!_wasHeld[direction])
            {
                _wasHeld[direction] = true;
                _nextRepeatTime[direction] = now + holdRepeatDelay;
                return true;
            }

            if (now < _nextRepeatTime[direction]) return false;

            _nextRepeatTime[direction] = now + holdRepeatInterval;
            return true;
        }

        /// <summary>
        /// Stops a still-held direction from repeating, so closing the panel with right on the
        /// "Close menu" row does not act again the moment it is reopened.
        /// </summary>
        private void SuppressUntilRelease(int direction)
        {
            _nextRepeatTime[direction] = float.PositiveInfinity;
        }

        private float CurrentStepMultiplier()
        {
            var pad = Gamepad.current;
            if (pad != null && pad.rightShoulder.isPressed) return coarseStepMultiplier;

            var keyboard = Keyboard.current;
            if (keyboardFallback && keyboard != null && keyboard.shiftKey.isPressed) return coarseStepMultiplier;

            return 1f;
        }

        // Opens where it was left: the same tab, and the same line of it. The settings assets' ticks are read again first.
        private void Open()
        {
            _isOpen = true;
            RefreshTickedRows();

            Tab tab = CurrentTab;
            if (tab == null || !IsSelectable(tab, tab.selectedRow)) _onTabBar = true;
        }

        private void Close()
        {
            _isOpen = false;
            SuppressUntilRelease(Right);
        }

        /// <summary>
        /// Steps up or down, skipping headings. The row of tabs sits above the list and is part of the round:
        /// up from the first line of a list goes onto it, and so does down from the last; from it, down goes to
        /// the list's first line and up to its last.
        /// </summary>
        private void MoveSelection(int direction)
        {
            Tab tab = CurrentTab;
            if (tab == null) return;

            if (_onTabBar)
            {
                int entry = direction > 0 ? NextSelectable(tab, -1, 1) : NextSelectable(tab, tab.rows.Count, -1);
                if (entry < 0) return;

                tab.selectedRow = entry;
                _onTabBar = false;
                return;
            }

            int next = NextSelectable(tab, tab.selectedRow, direction);
            if (next < 0)
            {
                _onTabBar = true;
                return;
            }

            tab.selectedRow = next;
        }

        /// <summary>The next line that way that can be selected, or -1 when the list ends first.</summary>
        private static int NextSelectable(Tab tab, int from, int direction)
        {
            for (int i = from + direction; i >= 0 && i < tab.rows.Count; i += direction)
            {
                if (tab.rows[i].kind != RowKind.Header) return i;
            }

            return -1;
        }

        private static bool IsSelectable(Tab tab, int index)
        {
            return index >= 0 && index < tab.rows.Count && tab.rows[index].kind != RowKind.Header;
        }

        /// <summary>Shows another tab, with the selection left on the row of tabs. Wraps round at either end.</summary>
        private void StepTab(int direction)
        {
            if (_tabs.Count == 0) return;

            _tabIndex = (_tabIndex + direction + _tabs.Count) % _tabs.Count;
            _onTabBar = true;
        }

        /// <summary>Left or right on the selected row: nudges a value, or presses a button (right only).</summary>
        private void Activate(int direction)
        {
            if (_onTabBar)
            {
                StepTab(direction);

                // One press, one tab. Held, it must not run through the tabs at the list's repeat rate.
                SuppressUntilRelease(direction < 0 ? Left : Right);
                return;
            }

            Tab tab = CurrentTab;
            if (tab == null || !IsSelectable(tab, tab.selectedRow)) return;

            Row row = tab.rows[tab.selectedRow];

            if (row.kind == RowKind.Parameter)
            {
                // Nudge() handles the bool case itself: for a bool parameter either
                // direction just flips it, so left and right both act as a toggle button.
                if (row.parameter.Nudge(direction, CurrentStepMultiplier()))
                    NotifyConfigChanged(row.parameter.target);

                return;
            }

            // Actions only trigger on right, so left never fires them by accident.
            if (direction < 0) return;

            switch (row.action)
            {
                case RowAction.ResetAll:
                    ResetAllParameters();
                    break;

                case RowAction.Close:
                    Close();
                    break;
            }
        }

        private void ResetAllParameters()
        {
            // One notification per asset that actually changed. Lumping every target together
            // would tell one config it changed when only another had.
            var changed = new HashSet<TunerTarget>();

            foreach (var parameter in parameters)
            {
                if (parameter.ResetToDefault()) changed.Add(parameter.target);
            }

            foreach (TunerTarget target in changed)
                NotifyConfigChanged(target);
        }

        /// <summary>
        /// Tells whoever caches a config's values that it changed (a subclass's, for its own rows). Most systems read
        /// their settings every frame, and a ticked asset is not told: nothing to do here.
        /// </summary>
        protected virtual void NotifyConfigChanged(TunerTarget target)
        {
        }

        // ----------------------------------------------------------------- draw

        /// <summary>
        /// Draws the panel: title, the scrolling list of rows, and the controls reminder at the bottom.
        /// Laid out at 1080p and scaled to the actual screen height, so it reads the same at any resolution.
        /// </summary>
        private void OnGUI()
        {
            Tab tab = CurrentTab;
            if (!_isOpen || tab == null) return;

            EnsureStyles();

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 2f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);

            float virtualWidth = Screen.width / scale;
            float virtualHeight = Screen.height / scale;

            // As tall as the tab being shown needs, so a short tab is a short panel.
            float listContentHeight = 0f;
            foreach (var row in tab.rows)
                listContentHeight += row.kind == RowKind.Header ? HeaderHeight : RowHeight;

            float contentHeight = TitleHeight + TabBarHeight + FooterHeight + 22f + listContentHeight;

            float maxHeight = virtualHeight - panelMargin.y * 2f;
            float panelHeight = Mathf.Min(contentHeight, maxHeight);

            float panelX = anchorRight ? virtualWidth - panelWidth - panelMargin.x : panelMargin.x;
            var panelRect = new Rect(panelX, panelMargin.y, panelWidth, panelHeight);

            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            var titleRect = new Rect(panelRect.x + 14f, panelRect.y + 8f, panelRect.width - 28f, TitleHeight);
            GUI.Label(titleRect, "CHEAT PANEL   <color=#8c9aa6>F1 to close</color>", _titleStyle);

            var tabBarRect = new Rect(panelRect.x + 14f, panelRect.y + TitleHeight + 2f, panelRect.width - 28f, TabBarHeight);
            DrawTabBar(tabBarRect);

            var listRect = new Rect(
                panelRect.x + 14f,
                tabBarRect.yMax + 6f,
                panelRect.width - 28f,
                panelHeight - TitleHeight - TabBarHeight - FooterHeight - 8f);

            DrawRows(tab, listRect, listContentHeight);

            var footerRect = new Rect(panelRect.x + 14f, panelRect.yMax - FooterHeight, panelRect.width - 28f, FooterHeight);
            GUI.Label(footerRect,
                "D-pad up/down select   left/right change, or change tab from the row of tabs\n" +
                "Hold RB (Shift) for x" + coarseStepMultiplier.ToString("0") + " steps   F1 or L2 + D-pad down + X close",
                _footerStyle);

            GUI.matrix = previousMatrix;
        }

        /// <summary>
        /// Draws every visible row: headings, buttons, and parameters as a label, a bar (or on/off pill for
        /// a bool) and the value. The selected row is highlighted and shows arrows round its value.
        /// </summary>
        private void DrawRows(Tab tab, Rect listRect, float listContentHeight)
        {
            UpdateScroll(tab, listRect.height, listContentHeight);

            GUI.BeginGroup(listRect);

            float y = -tab.scrollOffset;

            for (int i = 0; i < tab.rows.Count; i++)
            {
                Row row = tab.rows[i];
                float height = row.kind == RowKind.Header ? HeaderHeight : RowHeight;
                var rect = new Rect(0f, y, listRect.width, height);
                y += height;

                if (rect.yMax < 0f || rect.y > listRect.height) continue;

                if (row.kind == RowKind.Header)
                {
                    GUI.Label(new Rect(rect.x, rect.y + 10f, rect.width, rect.height - 10f), row.text.ToUpperInvariant(), _headerStyle);
                    continue;
                }

                // No line is picked out while the selection is up on the row of tabs.
                bool selected = !_onTabBar && i == tab.selectedRow;

                if (selected)
                {
                    GUI.color = new Color(0.25f, 0.62f, 0.94f, 0.28f);
                    GUI.DrawTexture(new Rect(rect.x - 6f, rect.y, rect.width + 12f, rect.height), _pixel);
                    GUI.color = new Color(0.35f, 0.78f, 1f, 1f);
                    GUI.DrawTexture(new Rect(rect.x - 6f, rect.y, 3f, rect.height), _pixel);
                    GUI.color = Color.white;
                }

                if (row.kind == RowKind.Action)
                {
                    GUI.Label(new Rect(rect.x + 4f, rect.y, rect.width - 8f, rect.height),
                        selected ? row.text + "   >" : row.text, _labelStyle);
                    continue;
                }

                TunerParameter parameter = row.parameter;

                float barWidth = 92f;
                float valueWidth = 84f;
                float labelWidth = rect.width - barWidth - valueWidth - 24f;

                GUI.Label(new Rect(rect.x + 4f, rect.y, labelWidth, rect.height), row.text, _labelStyle);

                var barRect = new Rect(rect.x + 4f + labelWidth + 8f, rect.y + rect.height * 0.5f - 3f, barWidth, 6f);

                if (parameter.IsBool)
                {
                    // A bool has no in-between value, so draw a small filled/empty pill
                    // instead of the numeric progress bar.
                    bool isOn = parameter.Get() != 0f;
                    var pillRect = new Rect(barRect.x, rect.y + rect.height * 0.5f - 5f, 34f, 10f);

                    GUI.color = new Color(1f, 1f, 1f, 0.14f);
                    GUI.DrawTexture(pillRect, _pixel);
                    GUI.color = isOn
                        ? new Color(0.45f, 0.85f, 0.45f, 0.95f)
                        : new Color(1f, 1f, 1f, 0.22f);
                    GUI.DrawTexture(new Rect(pillRect.x, pillRect.y, isOn ? pillRect.width : pillRect.width * 0.3f, pillRect.height), _pixel);
                    GUI.color = Color.white;
                }
                else
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.14f);
                    GUI.DrawTexture(barRect, _pixel);
                    GUI.color = selected ? new Color(0.45f, 0.85f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.45f);
                    GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width * parameter.Normalized, barRect.height), _pixel);
                    GUI.color = Color.white;
                }

                var valueRect = new Rect(barRect.xMax + 8f, rect.y, valueWidth, rect.height);
                string valueText = selected ? $"< {parameter.FormatValue()} >" : parameter.FormatValue();

                if (parameter.IsBool)
                {
                    GUIStyle toggleStyle = parameter.Get() != 0f ? _toggleOnStyle : _toggleOffStyle;
                    GUI.Label(valueRect, valueText, toggleStyle);
                }
                else
                {
                    GUI.Label(valueRect, valueText, _valueStyle);
                }
            }

            GUI.EndGroup();
        }

        // Scrolls just enough to keep the selected row — and the heading above it, where possible — on screen.
        private void UpdateScroll(Tab tab, float viewHeight, float contentHeight)
        {
            // Up on the row of tabs the list is shown from its top, which is what is next to the tabs.
            if (contentHeight <= viewHeight || _onTabBar)
            {
                tab.scrollOffset = 0f;
                return;
            }

            float selectedTop = 0f;
            for (int i = 0; i < tab.selectedRow && i < tab.rows.Count; i++)
                selectedTop += tab.rows[i].kind == RowKind.Header ? HeaderHeight : RowHeight;

            float selectedBottom = selectedTop + RowHeight;

            // Keep the header above the selection visible where possible.
            if (selectedTop - HeaderHeight < tab.scrollOffset)
                tab.scrollOffset = Mathf.Max(0f, selectedTop - HeaderHeight);
            else if (selectedBottom > tab.scrollOffset + viewHeight)
                tab.scrollOffset = selectedBottom - viewHeight;

            tab.scrollOffset = Mathf.Clamp(tab.scrollOffset, 0f, contentHeight - viewHeight);
        }

        /// <summary>
        /// The row of tabs: one cell each, the one being shown filled in and underlined. While the selection is
        /// on this row the cell is brighter and its name sits between arrows, as a selected value does in the
        /// list. Each cell is also a button for the mouse; the pad and the keys go through Update.
        /// </summary>
        private void DrawTabBar(Rect rect)
        {
            const float gap = 4f;
            FitTabBar(rect.width, gap);

            float x = rect.x;

            for (int i = 0; i < _tabs.Count; i++)
            {
                var cell = new Rect(x, rect.y, _tabCellWidths[i], rect.height);
                x += _tabCellWidths[i] + gap;
                bool current = i == _tabIndex;

                GUI.color = current
                    ? new Color(0.25f, 0.62f, 0.94f, _onTabBar ? 0.5f : 0.28f)
                    : new Color(1f, 1f, 1f, 0.07f);
                GUI.DrawTexture(cell, _pixel);

                if (current)
                {
                    GUI.color = new Color(0.35f, 0.78f, 1f, 1f);
                    GUI.DrawTexture(new Rect(cell.x, cell.yMax - 3f, cell.width, 3f), _pixel);
                }

                GUI.color = Color.white;

                string text = current && _onTabBar ? "<  " + _tabs[i].name + "  >" : _tabs[i].name;

                if (GUI.Button(cell, text, current ? _tabSelectedStyle : _tabStyle))
                {
                    _tabIndex = i;
                    _onTabBar = true;
                }
            }
        }

        /// <summary>
        /// Sizes the row of tabs to fit the bar: each cell as wide as its name between arrows needs, so that a long
        /// name ("Player Robot") is not cut off, and the room left over shared out evenly. Where even that does not
        /// fit, the tab text is made smaller, down to 11. Worked out again only when the bar's width or the tabs change.
        /// </summary>
        private void FitTabBar(float barWidth, float gap)
        {
            if (_tabCellWidths != null && _tabCellWidths.Length == _tabs.Count && Mathf.Approximately(_tabBarFittedTo, barWidth))
                return;

            _tabBarFittedTo = barWidth;
            _tabCellWidths = new float[_tabs.Count];

            const float padding = 10f;
            float room = barWidth - gap * (_tabs.Count - 1);
            float needed = 0f;

            for (int fontSize = 16; fontSize >= 11; fontSize--)
            {
                _tabStyle.fontSize = fontSize;
                _tabSelectedStyle.fontSize = fontSize;
                needed = 0f;

                for (int i = 0; i < _tabs.Count; i++)
                {
                    // Measured with the arrows, the widest the name is ever drawn, so the cells don't jump as the
                    // selection moves along the row.
                    _tabCellWidths[i] = _tabSelectedStyle.CalcSize(new GUIContent("<  " + _tabs[i].name + "  >")).x + padding;
                    needed += _tabCellWidths[i];
                }

                if (needed <= room) break;
            }

            float share = (room - needed) / _tabs.Count;
            for (int i = 0; i < _tabs.Count; i++)
                _tabCellWidths[i] = Mathf.Max(1f, _tabCellWidths[i] + share);
        }

        // Builds the GUI styles and textures the first time they are needed. GUI.skin only exists inside OnGUI.
        private void EnsureStyles()
        {
            if (_panelStyle != null && _pixel != null) return;

            _tabCellWidths = null; // The tab styles are made afresh below, at their full size: fit the row again.
            _pixel = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply();

            var panelBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            panelBackground.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.09f, 0.88f));
            panelBackground.Apply();

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = panelBackground;
            _panelStyle.border = new RectOffset(0, 0, 0, 0);

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                richText = true,
                alignment = TextAnchor.UpperLeft
            };
            _titleStyle.normal.textColor = Color.white;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerLeft
            };
            _headerStyle.normal.textColor = new Color(0.45f, 0.85f, 1f);

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleLeft
            };
            _labelStyle.normal.textColor = new Color(0.88f, 0.9f, 0.92f);

            _valueStyle = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleRight };

            _toggleOnStyle = new GUIStyle(_valueStyle) { fontStyle = FontStyle.Bold };
            _toggleOnStyle.normal.textColor = new Color(0.5f, 0.9f, 0.5f);

            _toggleOffStyle = new GUIStyle(_valueStyle);
            _toggleOffStyle.normal.textColor = new Color(0.6f, 0.64f, 0.68f);

            _footerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _footerStyle.normal.textColor = new Color(0.55f, 0.62f, 0.68f);

            // A label for a button: no box of its own, the cell is drawn underneath it.
            _tabStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter
            };
            _tabStyle.normal.textColor = new Color(0.62f, 0.68f, 0.74f);
            _tabStyle.hover.textColor = Color.white;
            _tabStyle.active.textColor = Color.white;

            _tabSelectedStyle = new GUIStyle(_tabStyle) { fontStyle = FontStyle.Bold };
            _tabSelectedStyle.normal.textColor = Color.white;
        }

        // ------------------------------------------------------------- defaults

        /// <summary>
        /// The panel's own rows, used when the Inspector's list is left empty: none here, every row comes from a settings
        /// asset's ticks. A subclass for assets with no ticks of their own lists them here (the octopus labs' crabs,
        /// piranhas and octopus, in <c>OctopusLabCheatPanel</c>), with <see cref="Param"/> and <see cref="BoolParam"/>,
        /// and binds them in <see cref="SourceFor"/>. Each entry names a category, a label, the config asset and the exact
        /// field name on it, and for numbers the range and step. Entries in the same category must be next to each other,
        /// or the category heading is repeated.
        /// </summary>
        protected virtual List<TunerParameter> BuildDefaultParameters()
        {
            return new List<TunerParameter>();
        }

        /// <summary>A number row, driven between min and max in steps of step.</summary>
        protected static TunerParameter Param(string category, string label, TunerTarget target,
            string fieldName, float min, float max, float step)
        {
            return new TunerParameter
            {
                category = category,
                label = label,
                target = target,
                fieldName = fieldName,
                min = min,
                max = max,
                step = step
            };
        }

        /// <summary>Convenience factory for a bool field - min/max/step don't apply, so they're left at their defaults.</summary>
        protected static TunerParameter BoolParam(string category, string label, TunerTarget target, string fieldName)
        {
            return new TunerParameter
            {
                category = category,
                label = label,
                target = target,
                fieldName = fieldName
            };
        }
    }
}