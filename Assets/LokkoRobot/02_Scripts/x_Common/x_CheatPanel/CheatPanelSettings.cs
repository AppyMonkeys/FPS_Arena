using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Sirenix.OdinInspector;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Octo.DebugTools
{
    /// <summary>
    /// A settings asset that picks, setting by setting, what the in-game Cheat Panel (<see cref="CheatPanel"/>) lists of it.
    /// <para>
    /// To give a settings class this, make it inherit from this instead of ScriptableObject: that is all. In the Inspector,
    /// each of its number, on/off and Vector2/Vector3 settings then has a box in a column at the right; a ticked one is
    /// listed in the Cheat Panel (a vector as a row for each of its parts). The ticks are saved on the asset, so each asset of
    /// the class (the player robot's and the red robots', say) has its own.
    /// </para>
    /// <para>
    /// The panel works out each ticked number's range itself, from what it is when the game starts (see
    /// <see cref="RangeFor"/>): tune it in the panel, then put the value that feels right on the asset. It lists an asset
    /// found on an object in the scene (a robot or a fly holding its settings, say), on the tab named Tab here, under the
    /// headings and names the settings have in the Inspector; tabs come in Tab Order. It looks when it is first opened, and
    /// takes up changed ticks each time it is opened.
    /// </para>
    /// </summary>
    public abstract class CheatPanelSettings : ScriptableObject
    {
        #region [ ===== Inspector Fields ===== ]

        private const string Box = "In-Game Cheat Panel";

        [SerializeField]
        [PropertyOrder(-1000)]
        [BoxGroup(Box)]
        [LabelText("Tab")]
        [Tooltip("The Cheat Panel tab this asset's ticked settings are listed on. Empty: the asset's name. Two assets given " +
                 "the same tab share it.")]
        private string _cheatPanelTab;

        [SerializeField]
        [PropertyOrder(-1000)]
        [BoxGroup(Box)]
        [LabelText("Tab Order")]
        [Tooltip("Where its tab comes in the Cheat Panel: lower first, before the panel's own tabs (Crabs, Piranhas, " +
                 "Octopus). Assets sharing a tab: the lower one's settings are listed first.")]
        private int _cheatPanelOrder;

        [SerializeField]
        [HideInInspector]
        private List<string> _cheatPanelFields = new List<string>();

        #endregion

        #region [ ===== Inspector Read-Outs ===== ]

        [ShowInInspector, DisplayAsString(false)]
        [PropertyOrder(-999)]
        [BoxGroup(Box)]
        [LabelText("Listed")]
        private string CheatPanelReadout
        {
            get
            {
                int __ticked = 0;
                int __tickable = 0;
                foreach (FieldInfo __field in CheatPanelFieldsOf(GetType()))
                {
                    __tickable++;
                    if (IsInCheatPanel(__field.Name)) __ticked++;
                }

                return __ticked + " of " + __tickable + " settings: tick the box at a setting's right (the Cheat column) to list it";
            }
        }

        [ButtonGroup(Box + "/Ticks", -998)]
        [Button(SdfIconType.CheckSquare, "Tick All")]
        private void TickAll()
        {
            Record("Tick All For The Cheat Panel");
            foreach (FieldInfo __field in CheatPanelFieldsOf(GetType()))
            {
                SetInCheatPanel(__field.Name, true);
            }

            MarkChanged();
        }

        [ButtonGroup(Box + "/Ticks")]
        [Button(SdfIconType.Square, "Untick All")]
        private void UntickAll()
        {
            Record("Untick All For The Cheat Panel");
            _cheatPanelFields.Clear();
            MarkChanged();
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The Cheat Panel tab its ticked settings are listed on: Tab, or the asset's name.</summary>
        public string CheatPanelTab => string.IsNullOrWhiteSpace(_cheatPanelTab) ? name : _cheatPanelTab.Trim();

        /// <summary>Where its tab comes in the Cheat Panel, lower first.</summary>
        public int CheatPanelOrder => _cheatPanelOrder;

        /// <summary>The names of the ticked settings, in the order they were ticked (the panel lists them in the class's order).</summary>
        public IReadOnlyList<string> CheatPanelFields => _cheatPanelFields;

        #endregion

        #region [ ===== Public Methods ===== ]

        /// <summary>Whether <paramref name="__fieldName"/> is ticked for the Cheat Panel.</summary>
        public bool IsInCheatPanel(string __fieldName)
        {
            return _cheatPanelFields.Contains(__fieldName);
        }

        /// <summary>Ticks or unticks <paramref name="__fieldName"/>. For the Inspector.</summary>
        public void SetInCheatPanel(string __fieldName, bool __listed)
        {
            if (!__listed)
            {
                _cheatPanelFields.RemoveAll(__name => __name == __fieldName || string.IsNullOrEmpty(__name));
                return;
            }

            if (!IsInCheatPanel(__fieldName)) _cheatPanelFields.Add(__fieldName);
        }

        #endregion

        #region [ ===== Static: what can be ticked, and how it is shown ===== ]

        /// <summary>
        /// The settings of <paramref name="__type"/> that can be ticked, in the order the Inspector shows them (so the panel
        /// lists them that way too): its own serialized float, int, bool, Vector2 and Vector3 fields shown in the Inspector
        /// (not this base's).
        /// </summary>
        public static IReadOnlyList<FieldInfo> CheatPanelFieldsOf(Type __type)
        {
            if (FieldCache.TryGetValue(__type, out List<FieldInfo> __cached)) return __cached;

            List<FieldInfo> __fields = InInspectorOrder(SettingsFieldsOf(__type)).FindAll(CanBeInCheatPanel);
            FieldCache[__type] = __fields;
            return __fields;
        }

        /// <summary>
        /// Whether <paramref name="__field"/> can be ticked: a serialized float, int, bool, Vector2 or Vector3 of a settings
        /// class, shown in the Inspector.
        /// </summary>
        public static bool CanBeInCheatPanel(FieldInfo __field)
        {
            if (!IsSettingsField(__field)) return false;

            Type __kind = __field.FieldType;
            return __kind == typeof(float) || __kind == typeof(int) || __kind == typeof(bool) || PartsOf(__field) > 0;
        }

        /// <summary>
        /// Whether <paramref name="__field"/> is one of a settings class's own settings shown in the Inspector (any kind):
        /// the Inspector gives each a place in the Cheat column, a box or a blank, so the column stays one column.
        /// </summary>
        public static bool IsSettingsField(FieldInfo __field)
        {
            if (__field == null || __field.IsStatic || __field.IsInitOnly) return false;
            if (__field.DeclaringType == null || __field.DeclaringType == typeof(CheatPanelSettings) ||
                !typeof(CheatPanelSettings).IsAssignableFrom(__field.DeclaringType)) return false;

            bool __serialized = (__field.IsPublic && !__field.IsNotSerialized) || __field.IsDefined(typeof(SerializeField), false);
            return __serialized && !__field.IsDefined(typeof(HideInInspector), false);
        }

        /// <summary>How many rows a ticked <paramref name="__field"/> is listed as, part by part: 2 for a Vector2, 3 for a Vector3, 0 for a single value.</summary>
        public static int PartsOf(FieldInfo __field)
        {
            if (__field.FieldType == typeof(Vector2)) return 2;
            if (__field.FieldType == typeof(Vector3)) return 3;
            return 0;
        }

        /// <summary>The path the panel's row for <paramref name="__part"/> of a vector setting drives (punchBoxSize.z); the field's name for a single value (-1).</summary>
        public static string RowPathFor(FieldInfo __field, int __part)
        {
            return __part < 0 ? __field.Name : __field.Name + "." + PartNames[__part];
        }

        /// <summary>
        /// The range the panel drives a ticked number (or <paramref name="__part"/> of a vector, -1 for a single value)
        /// through, worked out from the setting itself. Its Range (Unity's or Odin's), or a Min Max Slider's ends, if it has
        /// one. Otherwise from its Min Value (or 0) up to four times what it is now or what the class starts it at,
        /// whichever is more (or its Max Value), in about a hundred steps. Ints step by 1; an on/off setting just flips.
        /// </summary>
        public static void RangeFor(FieldInfo __field, int __part, CheatPanelSettings __asset, out float __min, out float __max, out float __step)
        {
            __step = 1f;
            if (__field.FieldType == typeof(bool))
            {
                __min = 0f;
                __max = 1f;
                return;
            }

            RangeAttribute __range = __field.GetCustomAttribute<RangeAttribute>();
            PropertyRangeAttribute __odinRange = __field.GetCustomAttribute<PropertyRangeAttribute>();
            MinMaxSliderAttribute __slider = __field.GetCustomAttribute<MinMaxSliderAttribute>();
            if (__range != null)
            {
                __min = __range.min;
                __max = __range.max;
            }
            else if (__odinRange != null && __odinRange.MinGetter == null && __odinRange.MaxGetter == null)
            {
                __min = (float)__odinRange.Min;
                __max = (float)__odinRange.Max;
            }
            else if (__slider != null && __slider.MinValueGetter == null && __slider.MaxValueGetter == null &&
                     __slider.MinMaxValueGetter == null)
            {
                __min = Convert.ToSingle(__slider.MinValue);
                __max = Convert.ToSingle(__slider.MaxValue);
            }
            else
            {
                float __now = ValueOf(__field, __part, __asset);
                float __start = CodeDefault(__asset.GetType(), __field, __part, __now);
                float __reach = Mathf.Max(Mathf.Abs(__now), Mathf.Abs(__start)) * 4f;

                MinValueAttribute __lowest = __field.GetCustomAttribute<MinValueAttribute>();
                MaxValueAttribute __highest = __field.GetCustomAttribute<MaxValueAttribute>();
                __min = __lowest != null && __lowest.Expression == null ? (float)__lowest.MinValue : __now < 0f || __start < 0f ? -__reach : 0f;
                __max = __highest != null && __highest.Expression == null ? (float)__highest.MaxValue : Mathf.Max(__min + 1f, __reach);
            }

            if (__max < __min) (__min, __max) = (__max, __min);
            if (__field.FieldType != typeof(int)) __step = RoundStep((__max - __min) / 100f);
        }

        /// <summary>
        /// The name a ticked setting has in the panel: its Inspector label, then for a vector the part (X, Y, Z; Min and
        /// Max on a Min Max Slider), with its unit after it in brackets (Fire Range (m from the robot), Punch Box Size Z (m)).
        /// </summary>
        public static string RowLabelFor(FieldInfo __field, int __part)
        {
            LabelTextAttribute __label = __field.GetCustomAttribute<LabelTextAttribute>();
            string __text = __label != null && IsPlainText(__label.Text) ? __label.Text : Nicify(__field.Name);

            if (__part >= 0)
            {
                bool __slider = __field.IsDefined(typeof(MinMaxSliderAttribute), false);
                __text += " " + (__slider ? (__part == 0 ? "Min" : "Max") : PartNames[__part].ToUpperInvariant());
            }

            SuffixLabelAttribute __suffix = __field.GetCustomAttribute<SuffixLabelAttribute>();
            if (__suffix != null && IsPlainText(__suffix.Label)) __text += " (" + __suffix.Label + ")";

            return __text;
        }

        /// <summary>
        /// The heading a ticked setting is listed under in the panel: where it is in the Inspector, its tab and its titled
        /// group (Hunt · Range), from its Odin group. Settings with no group are under General.
        /// </summary>
        public static string RowCategoryFor(FieldInfo __field)
        {
            string __path = GroupPathOf(__field);
            if (string.IsNullOrEmpty(__path)) return "General";

            // The tab groups' own names ("Tabs") are not shown in the Inspector: only their tabs and the groups inside them.
            HashSet<string> __tabGroups = TabGroupsOf(__field.DeclaringType);
            var __shown = new List<string>();
            string __sofar = null;
            foreach (string __segment in __path.Split('/'))
            {
                __sofar = __sofar == null ? __segment : __sofar + "/" + __segment;
                if (!__tabGroups.Contains(__sofar) && !string.IsNullOrWhiteSpace(__segment)) __shown.Add(__segment.Trim());
            }

            if (__shown.Count == 0) return "General";
            if (__shown.Count == 1) return __shown[0];
            return __shown[__shown.Count - 2] + " · " + __shown[__shown.Count - 1];
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private static readonly string[] PartNames = { "x", "y", "z" };

        private static readonly Dictionary<Type, List<FieldInfo>> FieldCache = new Dictionary<Type, List<FieldInfo>>();
        private static readonly Dictionary<Type, HashSet<string>> TabGroupCache = new Dictionary<Type, HashSet<string>>();
        private static readonly Dictionary<Type, Dictionary<string, float>> CodeDefaultCache = new Dictionary<Type, Dictionary<string, float>>();

        /// <summary>
        /// The settings of <paramref name="__type"/> and the settings classes it comes from shown in the Inspector (any
        /// kind), in the order the classes declare them, base class first.
        /// </summary>
        private static List<FieldInfo> SettingsFieldsOf(Type __type)
        {
            var __chain = new List<Type>();
            for (Type __on = __type; __on != null && __on != typeof(CheatPanelSettings); __on = __on.BaseType)
            {
                __chain.Insert(0, __on);
            }

            var __fields = new List<FieldInfo>();
            foreach (Type __on in __chain)
            {
                var __declared = new List<FieldInfo>();
                foreach (FieldInfo __field in __on.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                                                              BindingFlags.DeclaredOnly))
                {
                    if (IsSettingsField(__field)) __declared.Add(__field);
                }

                // GetFields gives no promised order: the order in the file is the metadata order.
                __declared.Sort((__a, __b) => __a.MetadataToken.CompareTo(__b.MetadataToken));
                __fields.AddRange(__declared);
            }

            return __fields;
        }

        /// <summary>
        /// <paramref name="__declared"/> as Odin lays them out: by Property Order, then as declared, each group (a tab, a page,
        /// a titled group) drawn where its first setting comes with all of its settings inside it. A class that adds settings
        /// to a group further down the file has them shown, and listed, with the rest of the group.
        /// </summary>
        private static List<FieldInfo> InInspectorOrder(List<FieldInfo> __declared)
        {
            // Property Order first, the order declared kept among equals.
            var __byOrder = new List<FieldInfo>(__declared);
            var __declaredAt = new Dictionary<FieldInfo, int>();
            for (int __i = 0; __i < __declared.Count; __i++) __declaredAt[__declared[__i]] = __i;
            __byOrder.Sort((__a, __b) =>
            {
                int __byProperty = OrderOf(__a).CompareTo(OrderOf(__b));
                return __byProperty != 0 ? __byProperty : __declaredAt[__a].CompareTo(__declaredAt[__b]);
            });

            // Where each group, and each group inside it, is first met.
            var __at = new Dictionary<FieldInfo, int>();
            var __levels = new Dictionary<FieldInfo, string[]>();
            var __firstMet = new Dictionary<string, int>();
            for (int __i = 0; __i < __byOrder.Count; __i++)
            {
                FieldInfo __field = __byOrder[__i];
                __at[__field] = __i;

                string __path = GroupPathOf(__field);
                string[] __segments = string.IsNullOrEmpty(__path) ? new string[0] : __path.Split('/');
                for (int __s = 1; __s < __segments.Length; __s++) __segments[__s] = __segments[__s - 1] + "/" + __segments[__s];
                __levels[__field] = __segments;

                foreach (string __group in __segments)
                {
                    if (!__firstMet.ContainsKey(__group)) __firstMet[__group] = __i;
                }
            }

            // Level by level: where its group at that level was first met (or the setting itself, outside any group).
            __byOrder.Sort((__a, __b) =>
            {
                string[] __inA = __levels[__a];
                string[] __inB = __levels[__b];
                for (int __level = 0; ; __level++)
                {
                    int __keyA = __level < __inA.Length ? __firstMet[__inA[__level]] : __at[__a];
                    int __keyB = __level < __inB.Length ? __firstMet[__inB[__level]] : __at[__b];
                    if (__keyA != __keyB) return __keyA.CompareTo(__keyB);
                    if (__level >= __inA.Length || __level >= __inB.Length) return __at[__a].CompareTo(__at[__b]);
                }
            });

            return __byOrder;
        }

        private static float OrderOf(FieldInfo __field)
        {
            PropertyOrderAttribute __order = __field.GetCustomAttribute<PropertyOrderAttribute>();
            return __order != null ? __order.Order : 0f;
        }

        /// <summary>
        /// The Odin group <paramref name="__field"/> is drawn in, the innermost, as a path (Tabs/Movement/Body for a titled
        /// group on the Movement tab); null outside any group.
        /// </summary>
        private static string GroupPathOf(FieldInfo __field)
        {
            string __path = null;
            foreach (PropertyGroupAttribute __group in __field.GetCustomAttributes<PropertyGroupAttribute>(false))
            {
                string __at = __group is TabGroupAttribute __tabs ? __tabs.GroupID + "/" + __tabs.TabName : __group.GroupID;
                if (__path == null || __at.Length > __path.Length) __path = __at;
            }

            return __path;
        }

        /// <summary>The setting's value on <paramref name="__owner"/> as a number: <paramref name="__part"/> of a vector, 1 or 0 for on/off.</summary>
        private static float ValueOf(FieldInfo __field, int __part, object __owner)
        {
            object __value = __field.GetValue(__owner);
            switch (__value)
            {
                case Vector2 __v2: return __part >= 0 ? __v2[__part] : 0f;
                case Vector3 __v3: return __part >= 0 ? __v3[__part] : 0f;
                case bool __on: return __on ? 1f : 0f;
                default: return Convert.ToSingle(__value);
            }
        }

        /// <summary>
        /// What the class starts <paramref name="__field"/> (or <paramref name="__part"/> of it) at, its initialiser, read off
        /// a fresh instance made once per class; <paramref name="__fallback"/> if it cannot be made.
        /// </summary>
        private static float CodeDefault(Type __type, FieldInfo __field, int __part, float __fallback)
        {
            if (!CodeDefaultCache.TryGetValue(__type, out Dictionary<string, float> __defaults))
            {
                __defaults = new Dictionary<string, float>();
                CodeDefaultCache[__type] = __defaults;

                if (!__type.IsAbstract && CreateInstance(__type) is CheatPanelSettings __fresh)
                {
                    foreach (FieldInfo __each in CheatPanelFieldsOf(__type))
                    {
                        int __parts = PartsOf(__each);
                        if (__parts == 0) __defaults[RowPathFor(__each, -1)] = ValueOf(__each, -1, __fresh);
                        for (int __p = 0; __p < __parts; __p++) __defaults[RowPathFor(__each, __p)] = ValueOf(__each, __p, __fresh);
                    }

                    if (Application.isPlaying) Destroy(__fresh);
                    else DestroyImmediate(__fresh);
                }
            }

            return __defaults.TryGetValue(RowPathFor(__field, __part), out float __start) ? __start : __fallback;
        }

        /// <summary>The ids of the tab groups declared on <paramref name="__type"/> and the classes it comes from.</summary>
        private static HashSet<string> TabGroupsOf(Type __type)
        {
            if (TabGroupCache.TryGetValue(__type, out HashSet<string> __found)) return __found;

            __found = new HashSet<string>();
            for (Type __on = __type; __on != null && __on != typeof(ScriptableObject); __on = __on.BaseType)
            {
                foreach (FieldInfo __field in __on.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                                                              BindingFlags.DeclaredOnly))
                {
                    foreach (TabGroupAttribute __tabs in __field.GetCustomAttributes<TabGroupAttribute>(false))
                    {
                        __found.Add(__tabs.GroupID);
                    }
                }
            }

            TabGroupCache[__type] = __found;
            return __found;
        }

        /// <summary>Text, not one of Odin's $member or @expression references.</summary>
        private static bool IsPlainText(string __text)
        {
            return !string.IsNullOrWhiteSpace(__text) && __text[0] != '$' && __text[0] != '@';
        }

        /// <summary>fireballSpeed as Fireball Speed, without a leading _ or m_.</summary>
        private static string Nicify(string __name)
        {
            if (__name.StartsWith("m_")) __name = __name.Substring(2);
            __name = __name.TrimStart('_');

            var __text = new StringBuilder();
            for (int __i = 0; __i < __name.Length; __i++)
            {
                char __c = __name[__i];
                if (__i > 0 && char.IsUpper(__c) && !char.IsUpper(__name[__i - 1])) __text.Append(' ');
                __text.Append(__i == 0 ? char.ToUpperInvariant(__c) : __c);
            }

            return __text.ToString();
        }

        /// <summary>A step rounded to 1, 2 or 5 of its power of ten.</summary>
        private static float RoundStep(float __step)
        {
            if (__step <= 0f) return 0.01f;

            int __exponent = Mathf.FloorToInt(Mathf.Log10(__step));
            float __power = Mathf.Pow(10f, __exponent);
            float __lead = __step / __power;
            float __rounded = (__lead <= 1f ? 1f : __lead <= 2f ? 2f : __lead <= 5f ? 5f : 10f) * __power;

            // 0.1, not the 0.09999999 a float power of ten gives.
            return (float)Math.Round(__rounded, Mathf.Clamp(-__exponent, 0, 7));
        }

        private void Record(string __undoName)
        {
#if UNITY_EDITOR
            Undo.RecordObject(this, __undoName);
#endif
        }

        private void MarkChanged()
        {
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
#endif
        }

        #endregion
    }
}
