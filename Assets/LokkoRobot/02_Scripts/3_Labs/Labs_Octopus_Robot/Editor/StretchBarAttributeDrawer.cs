using System.Globalization;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

namespace Octo.Robot.EditorTools
{
    /// <summary>
    /// Draws <see cref="StretchBarAttribute"/>: the setting as it is drawn anyway, then a bar under it from 0 to where the
    /// most the setting can be would take the value it changes. Grey up to that value as it is now, with a white mark
    /// there; in colour for the stretch the setting adds, ending in a taller mark; the two numbers written on it. Click or
    /// drag along the bar to set the setting (in its Step); Odin records it for Undo like any change in the Inspector.
    /// <para>
    /// At wrapper priority, so the bar goes under everything the field draws, its suffix included, on a line of its own.
    /// </para>
    /// </summary>
    [DrawerPriority(0, 1, 0)]
    public sealed class StretchBarAttributeDrawer : OdinAttributeDrawer<StretchBarAttribute, float>
    {
        #region [ ===== Constants ===== ]

        /// <summary>The bar's height, in points.</summary>
        private const float BarHeight = 18f;

        /// <summary>The gap between the field and the bar under it, in points.</summary>
        private const float GapAbove = 1f;

        /// <summary>The gap between a number on the bar and the mark it goes with, in points.</summary>
        private const float TextPad = 5f;

        #endregion

        #region [ ===== Private State ===== ]

        private static GUIStyle _textStyle;

        private ValueResolver<float> _now;
        private Color _colour;

        #endregion

        #region [ ===== Odin ===== ]

        protected override void Initialize()
        {
            _now = ValueResolver.Get(Property, Attribute.Now, float.NaN);
            if (!ColorUtility.TryParseHtmlString(Attribute.Colour, out _colour)) _colour = new Color(0.62f, 0.85f, 1f);
        }

        protected override void DrawPropertyLayout(GUIContent __label)
        {
            CallNextDrawer(__label);

            if (_now.HasError)
            {
                _now.DrawError();
                return;
            }

            GUILayout.Space(GapAbove);
            Rect __bar = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false, BarHeight));
            DrawBar(__bar, _now.GetValue(0));
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void DrawBar(Rect __bar, float __now)
        {
            StretchBarAttribute __attribute = Attribute;
            bool __known = !float.IsNaN(__now) && !float.IsInfinity(__now) && __now > 0f;

            // Where the stretch starts, and where the bar ends: where the most the setting can be would take it. Not knowing
            // the value as it is now, a percentage stretches 100%, and an addition starts from 0.
            float __from = __known ? __now : (__attribute.By == StretchBy.Percent ? 100f : 0f);
            float __end = Mathf.Max(Stretch(__from, __attribute.Most), Stretch(__from, ValueEntry.SmartValue), 0.0001f);

            HandleMouse(__bar, __from, __end);

            // Read after the mouse, which may have just changed it.
            float __setting = ValueEntry.SmartValue;
            if (Event.current.type == EventType.Repaint) Paint(__bar, __known, __from, Stretch(__from, __setting), __end, __setting);

            GUI.Label(__bar, new GUIContent(string.Empty, Tooltip(__known)));
            if (GUI.enabled) EditorGUIUtility.AddCursorRect(__bar, MouseCursor.SlideArrow);
        }

        /// <summary>A click on the bar, or a drag that began on it, sets the setting to where the mouse is along it.</summary>
        private void HandleMouse(Rect __bar, float __from, float __end)
        {
            int __id = GUIUtility.GetControlID(FocusType.Passive, __bar);
            Event __event = Event.current;

            switch (__event.GetTypeForControl(__id))
            {
                case EventType.MouseDown:
                    if (__event.button != 0 || !GUI.enabled || !__bar.Contains(__event.mousePosition)) return;

                    // Out of any number box being typed in, which would go on showing its old text.
                    GUIUtility.keyboardControl = 0;
                    EditorGUIUtility.editingTextField = false;
                    GUIUtility.hotControl = __id;
                    SetFromMouse(__event.mousePosition.x, __bar, __from, __end);
                    __event.Use();
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != __id) return;
                    SetFromMouse(__event.mousePosition.x, __bar, __from, __end);
                    __event.Use();
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl != __id) return;
                    GUIUtility.hotControl = 0;
                    __event.Use();
                    break;
            }
        }

        private void SetFromMouse(float __mouseX, Rect __bar, float __from, float __end)
        {
            StretchBarAttribute __attribute = Attribute;
            float __at = Mathf.Clamp01((__mouseX - __bar.x) / Mathf.Max(1f, __bar.width)) * __end;
            float __setting = Unstretch(__from, __at);
            if (__attribute.Step > 0f) __setting = Mathf.Round(__setting / __attribute.Step) * __attribute.Step;
            __setting = Mathf.Clamp(__setting, 0f, __attribute.Most);
            if (Mathf.Approximately(__setting, ValueEntry.SmartValue)) return;

            ValueEntry.SmartValue = __setting;
            GUIHelper.RequestRepaint();
        }

        private void Paint(Rect __bar, bool __known, float __from, float __to, float __end, float __setting)
        {
            bool __dark = EditorGUIUtility.isProSkin;
            float __xFrom = __bar.x + __bar.width * Mathf.Clamp01(__from / __end);
            float __xTo = __bar.x + __bar.width * Mathf.Clamp01(__to / __end);

            // The track, the value as it is now in grey, and the stretch in colour.
            EditorGUI.DrawRect(__bar, __dark ? new Color(0f, 0f, 0f, 0.35f) : new Color(0f, 0f, 0f, 0.14f));
            if (__xFrom > __bar.x)
            {
                Color __grey = __dark ? new Color(0.5f, 0.5f, 0.53f, 0.55f) : new Color(0.42f, 0.42f, 0.45f, 0.45f);
                EditorGUI.DrawRect(new Rect(__bar.x, __bar.y, __xFrom - __bar.x, __bar.height), __grey);
            }

            if (__xTo > __xFrom) EditorGUI.DrawRect(new Rect(__xFrom, __bar.y, __xTo - __xFrom, __bar.height), new Color(_colour.r, _colour.g, _colour.b, 0.8f));
            Border(__bar, __dark ? new Color(0f, 0f, 0f, 0.6f) : new Color(0f, 0f, 0f, 0.3f));

            // The mark where it is now, and the end of the stretch, a little taller: what a drag moves.
            if (__known) EditorGUI.DrawRect(new Rect(__xFrom - 1f, __bar.y, 2f, __bar.height), new Color(1f, 1f, 1f, 0.9f));
            EditorGUI.DrawRect(new Rect(Mathf.Clamp(__xTo - 1.5f, __bar.x, __bar.xMax - 3f), __bar.y - 2f, 3f, __bar.height + 4f), _colour);

            PaintNumbers(__bar, __known, __from, __to, __xFrom, __xTo, __setting);
        }

        /// <summary>
        /// The numbers, each by its own mark: the value as it is now just left of the white mark, in the grey, and where the
        /// setting takes it just right of the end of the stretch, on the track, or just inside the stretch where the track
        /// has no room. Where neither fits, or the value as it is now is not known, one line across the middle.
        /// </summary>
        private void PaintNumbers(Rect __bar, bool __known, float __from, float __to, float __xFrom, float __xTo, float __setting)
        {
            StretchBarAttribute __attribute = Attribute;
            GUIStyle __style = TextStyle();

            if (__known)
            {
                string __nowText = __attribute.NowLabel + " " + Number(__from) + __attribute.Unit;
                string __toText = __attribute.StretchedLabel + " " + Number(__to) + __attribute.Unit;
                float __nowWidth = __style.CalcSize(new GUIContent(__nowText)).x;
                float __toWidth = __style.CalcSize(new GUIContent(__toText)).x;

                var __nowRect = new Rect(__xFrom - TextPad - __nowWidth, __bar.y, __nowWidth, __bar.height);
                bool __nowFits = __nowRect.x >= __bar.x + 2f;

                var __toRect = new Rect(__xTo + TextPad, __bar.y, __toWidth, __bar.height);
                bool __onStretch = __toRect.xMax > __bar.xMax - 2f;
                if (__onStretch) __toRect.x = __xTo - TextPad - __toWidth;
                bool __toFits = __toRect.x >= (__onStretch ? __xFrom + TextPad : __bar.x + 2f);

                if (__nowFits && __toFits)
                {
                    PaintText(__nowRect, __nowText, false);
                    PaintText(__toRect, __toText, __onStretch);
                    return;
                }

                PaintText(__bar, __nowText + "   →   " + __toText, false);
                return;
            }

            string __unit = __attribute.By == StretchBy.Percent ? "%" : __attribute.Unit;
            PaintText(__bar, __attribute.StretchedLabel + ": +" + Number(__setting) + __unit + "   (" +
                             __attribute.NowLabel.ToLowerInvariant() + ": not in the open scenes)", false);
        }

        /// <summary>Text in the middle of <paramref name="__rect"/>: white with a shadow, or dark on the stretch's light colour.</summary>
        private static void PaintText(Rect __rect, string __text, bool __onColour)
        {
            GUIStyle __style = TextStyle();
            if (__onColour)
            {
                __style.normal.textColor = new Color(0.08f, 0.08f, 0.1f, 1f);
                GUI.Label(__rect, __text, __style);
                return;
            }

            __style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(__rect.x + 1f, __rect.y + 1f, __rect.width, __rect.height), __text, __style);
            __style.normal.textColor = Color.white;
            GUI.Label(__rect, __text, __style);
        }

        private string Tooltip(bool __known)
        {
            StretchBarAttribute __attribute = Attribute;
            string __from = string.IsNullOrEmpty(__attribute.NowFrom) ? string.Empty : " (" + __attribute.NowFrom + ")";
            string __what = __known
                ? "Grey: as it is now" + __from + ". In colour: how far this setting takes it."
                : "The value as it is now is not in the open scenes" + __from + ": open its level to see it.";
            return __what + " Click or drag along the bar to set it.";
        }

        private float Stretch(float __from, float __setting)
        {
            return Attribute.By == StretchBy.Percent ? __from * (1f + __setting / 100f) : __from + __setting;
        }

        private float Unstretch(float __from, float __at)
        {
            if (Attribute.By != StretchBy.Percent) return __at - __from;
            return __from > 0f ? (__at / __from - 1f) * 100f : 0f;
        }

        private static string Number(float __value)
        {
            return __value.ToString(Mathf.Abs(__value) >= 100f ? "0" : "0.#", CultureInfo.InvariantCulture);
        }

        private static void Border(Rect __rect, Color __colour)
        {
            EditorGUI.DrawRect(new Rect(__rect.x, __rect.y, __rect.width, 1f), __colour);
            EditorGUI.DrawRect(new Rect(__rect.x, __rect.yMax - 1f, __rect.width, 1f), __colour);
            EditorGUI.DrawRect(new Rect(__rect.x, __rect.y, 1f, __rect.height), __colour);
            EditorGUI.DrawRect(new Rect(__rect.xMax - 1f, __rect.y, 1f, __rect.height), __colour);
        }

        private static GUIStyle TextStyle()
        {
            return _textStyle ??= new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
        }

        #endregion
    }
}
