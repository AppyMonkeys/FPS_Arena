using System;
using System.Reflection;
using UnityEngine;

namespace Octo.DebugTools
{
    /// <summary>
    /// Which config asset a <see cref="TunerParameter"/> reads and writes.
    /// </summary>
    public enum TunerTarget
    {
        AIConfig = 0,

        /// <summary>The red crabs' own tuning. Named CrabConfig from before there were two kinds.</summary>
        CrabConfig = 1,

        OctoConfig = 2,

        /// <summary>The yellow crabs' own tuning, kept apart from the red crabs' so the two can be
        /// balanced independently.</summary>
        YellowCrabConfig = 3,

        /// <summary>
        /// The yellow crabs' AIConfig — a separate asset from the red crabs' <see cref="AIConfig"/>,
        /// so their movement speeds can be tuned without touching the red crabs.
        /// </summary>
        YellowCrabAIConfig = 4,

        /// <summary>The piranha schools' own tuning — patrol, chase, search and the proximity sphere.</summary>
        PiranhaSchoolConfig = 5,

        /// <summary>
        /// The piranha schools' AIConfig — their own asset again, so their speeds and range can be tuned
        /// without touching either kind of crab.
        /// </summary>
        PiranhaAIConfig = 6,

        /// <summary>
        /// How a school looks and swims rather than what it decides: the sphere, the arrow, the ring it makes
        /// round the octopus, and the flocking underneath all of it.
        /// </summary>
        PiranhaSphereConfig = 7,

        // 8 to 11 were the Octopus Robot level's robots, hammer and jetpack, which now tick their own settings
        // (TickedOnAsset). Not to be used again: an old serialized row would come back aimed at the wrong asset.

        /// <summary>
        /// A setting a <see cref="CheatPanelSettings"/> asset ticked for the panel itself (a robot's or the hunter fly's,
        /// say): bound straight to that asset and listed on its tab. Made by the panel from the ticks; not for a
        /// hand-written row.
        /// </summary>
        TickedOnAsset = 12,
    }

    /// <summary>
    /// One tunable field on a config asset, together with the range the on-screen
    /// menu is allowed to drive it through. Supports float, int and bool fields;
    /// bool fields ignore min/max/step and simply flip on either left or right.
    /// </summary>
    [Serializable]
    public class TunerParameter
    {
        [Tooltip("Section the parameter is listed under in the menu")]
        public string category = "Misc";

        [Tooltip("Name shown in the menu")]
        public string label = "Parameter";

        [Tooltip("Config asset that owns the field")]
        public TunerTarget target = TunerTarget.AIConfig;

        [Tooltip("Exact name of the public float/int/bool field on the config asset")]
        public string fieldName;

        [Tooltip("Ignored for bool fields")]
        public float min;
        [Tooltip("Ignored for bool fields")]
        public float max = 100f;

        [Tooltip("Ignored for bool fields")]
        [Min(0.0001f)] public float step = 1f;

        /// <summary>The tab a row ticked on a settings asset is listed on (its asset's Tab). Null: the tab its target goes on.</summary>
        [NonSerialized] public string tab;

        private FieldInfo _field;

        /// <summary>
        /// The struct field on the asset that <see cref="_field"/> lives inside, for a nested
        /// <see cref="fieldName"/> like <c>groundAttack.attackDelay</c>. Null for a plain field.
        /// </summary>
        private FieldInfo _containerField;

        private ScriptableObject _source;

        /// <summary>The value the field had when bound — what "Reset all to defaults" puts back.</summary>
        private float _defaultValue;

        /// <summary>Hooked up to a real field. Unbound parameters are left out of the menu.</summary>
        public bool IsBound => _field != null && _source != null;
        public bool IsInt => _field != null && _field.FieldType == typeof(int);
        public bool IsBool => _field != null && _field.FieldType == typeof(bool);
        public float DefaultValue => _defaultValue;

        /// <summary>
        /// Resolves the field on the given config asset and caches its start value.
        /// Returns false (and logs) when the field name does not match a float, int or bool field.
        /// </summary>
        public bool Bind(ScriptableObject source)
        {
            _source = source;
            _field = null;
            _containerField = null;

            if (_source == null || string.IsNullOrEmpty(fieldName))
                return false;

            // "groundAttack.attackDelay" reaches a field inside a serialized struct on the asset.
            // One level only, which covers the attack structs without turning this into a general
            // path resolver.
            string[] parts = fieldName.Split('.');
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            if (parts.Length == 2)
            {
                _containerField = _source.GetType().GetField(parts[0], flags);

                if (_containerField == null)
                {
                    Debug.LogWarning($"[Tuner] '{parts[0]}' not found on {_source.GetType().Name} (parameter '{label}').");
                    return false;
                }

                _field = _containerField.FieldType.GetField(parts[1], flags);
            }
            else
            {
                _field = _source.GetType().GetField(fieldName, flags);
            }

            if (_field == null)
            {
                Debug.LogWarning($"[Tuner] '{fieldName}' not found on {_source.GetType().Name} (parameter '{label}').");
                return false;
            }

            if (_field.FieldType != typeof(float) && _field.FieldType != typeof(int) && _field.FieldType != typeof(bool))
            {
                Debug.LogWarning($"[Tuner] '{fieldName}' on {_source.GetType().Name} is {_field.FieldType.Name}, only float, int and bool are supported.");
                _field = null;
                return false;
            }

            if (max < min)
                (min, max) = (max, min);

            _defaultValue = Get();
            return true;
        }

        /// <summary>
        /// Whatever the leaf field is read from: the asset itself, or the struct held in a field on
        /// it. Boxed for the nested case, because a struct pulled out of a field is a copy and the
        /// only way to write through to the original is to put the box back — see <see cref="Write"/>.
        /// </summary>
        private object Owner => _containerField != null ? _containerField.GetValue(_source) : _source;

        /// <summary>Stores a leaf value, putting a modified struct back on the asset if needed.</summary>
        private void Write(object owner, object value)
        {
            _field.SetValue(owner, value);

            if (_containerField != null) _containerField.SetValue(_source, owner);
        }

        /// <summary>Bool fields report as 0 (false) or 1 (true).</summary>
        public float Get()
        {
            if (!IsBound) return 0f;

            object owner = Owner;
            if (IsBool) return (bool)_field.GetValue(owner) ? 1f : 0f;
            return IsInt ? (int)_field.GetValue(owner) : (float)_field.GetValue(owner);
        }

        /// <summary>
        /// Writes the value (clamped to the configured range for float/int; any
        /// nonzero value counts as true for bool fields, min/max are ignored).
        /// Returns true only when the stored value actually changed.
        /// </summary>
        public bool Set(float value)
        {
            if (!IsBound) return false;

            object owner = Owner;

            if (IsBool)
            {
                bool boolValue = value != 0f;
                if (boolValue == (bool)_field.GetValue(owner)) return false;
                Write(owner, boolValue);
                return true;
            }

            value = Mathf.Clamp(value, min, max);
            float current = Get();

            if (IsInt)
            {
                int rounded = Mathf.RoundToInt(value);
                if (rounded == (int)current) return false;
                Write(owner, rounded);
                return true;
            }

            if (Mathf.Approximately(current, value)) return false;
            Write(owner, value);
            return true;
        }

        /// <summary>
        /// For float/int this steps by <paramref name="direction"/> * step * stepMultiplier.
        /// For bool there is no "amount" to step by, so either direction just flips it -
        /// that way left and right both act as a single toggle button.
        /// </summary>
        public bool Nudge(int direction, float stepMultiplier)
        {
            if (IsBool)
                return Set(Get() != 0f ? 0f : 1f);

            float delta = step * stepMultiplier * direction;
            return Set(Get() + delta);
        }

        /// <summary>Puts the value back to what it was when bound. True if that changed anything.</summary>
        public bool ResetToDefault() => Set(_defaultValue);

        /// <summary>0..1 position of the current value inside the range, for the bar. For bool this is just 0 or 1.</summary>
        public float Normalized => IsBool
            ? Get()
            : (Mathf.Approximately(max, min) ? 0f : Mathf.Clamp01(Mathf.InverseLerp(min, max, Get())));

        /// <summary>The value as the menu shows it: ON/OFF, a whole number, or a decimal to the step's precision.</summary>
        public string FormatValue()
        {
            if (IsBool) return Get() != 0f ? "ON" : "OFF";

            float value = Get();
            if (IsInt) return Mathf.RoundToInt(value).ToString();

            // Enough decimals to make a single step visible.
            if (step >= 1f) return value.ToString("0.##");
            if (step >= 0.1f) return value.ToString("0.0");
            return value.ToString("0.00");
        }
    }
}