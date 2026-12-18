using UnityEngine;

namespace Arena.Refactor.UI
{
    /// <summary>
    /// A segmented fill bar drawn as a single UI Graphic: an optional rounded background frame, N rounded segments in
    /// a row, column or ring, and a fill that lights segments up in order. Everything is generated from this
    /// component's settings and RectTransform size; there are no child objects or layout groups.
    ///
    /// Drive it from code or UnityEvents with <see cref="SetFillAmount"/> (0..1), <see cref="SetFilledSegments"/>
    /// (a count), <see cref="ChangeFilledSegments"/>, <see cref="Fill"/>, <see cref="Clear"/> and
    /// <see cref="SetSegmentCount"/>.
    /// </summary>
    [AddComponentMenu("UI/Segmented Fill Bar")]
    public class SegmentedFillBar : UnityEngine.UI.MaskableGraphic
    {
        public enum BarLayout { Horizontal, Vertical, Radial }

        public enum SegmentFillMode
        {
            /// <summary>A segment is either fully lit or empty.</summary>
            WholeSegments,
            /// <summary>The segment at the fill edge is partly lit, so the fill moves smoothly.</summary>
            Continuous,
        }

        [Header("Segments")]
        [SerializeField] private BarLayout _layout = BarLayout.Horizontal;
        [Min(1)] [SerializeField] private int _segmentCount = 6;
        [Tooltip("Gap between segments, in pixels (radial: measured along the middle of the ring).")]
        [Min(0f)] [SerializeField] private float _spacing = 8f;
        [Tooltip("Fill from the other end: right-to-left, top-to-bottom, or counter-clockwise.")]
        [SerializeField] private bool _reverse;

        [Header("Shape")]
        [Tooltip("Corner radius of each segment, in pixels. Clamped to half the segment's smaller side.")]
        [Min(0f)] [SerializeField] private float _cornerRadius = 8f;
        [Tooltip("Points per rounded corner (or per 6° of arc for radial). Higher is smoother.")]
        [Range(1, 16)] [SerializeField] private int _cornerSmoothness = 6;
        [Tooltip("Space between the background frame's edge and the segments, in pixels.")]
        [Min(0f)] [SerializeField] private float _padding = 6f;

        [Header("Radial")]
        [Tooltip("Where the first segment starts, in degrees clockwise from the top.")]
        [SerializeField] private float _startAngle;
        [Tooltip("How much of the circle the bar covers, in degrees (360 = full ring).")]
        [Range(1f, 360f)] [SerializeField] private float _arcAngle = 360f;
        [Tooltip("Ring thickness of the segments, in pixels.")]
        [Min(1f)] [SerializeField] private float _ringThickness = 20f;

        [Header("Colours (multiplied by the Graphic colour)")]
        [SerializeField] private Color _fillColor = new Color(0.25f, 1f, 0f, 1f);
        [SerializeField] private Color _emptyColor = new Color(0.15f, 0.15f, 0.15f, 0.6f);
        [SerializeField] private bool _drawBackground = true;
        [SerializeField] private Color _backgroundColor = Color.white;

        [Header("Fill")]
        [Range(0f, 1f)] [SerializeField] private float _fillAmount = 1f;
        [SerializeField] private SegmentFillMode _fillMode = SegmentFillMode.WholeSegments;
        [Tooltip("Animation time per segment, in seconds: filling 3 segments at 0.1 takes 0.3 s. 0 = instant.")]
        [Min(0f)] [SerializeField] private float _secondsPerSegment;
        [SerializeField] private bool _useUnscaledTime = true;

        private float _displayedFill = 1f;
        // Empty colour as set in the Inspector, captured in Awake so ResetEmptyColor can restore it.
        private Color _initialEmptyColor;

        #region Public API (UnityEvent-friendly: one int/float/bool argument or none)

        /// <summary>Target fill, 0..1.</summary>
        public float FillAmount => _fillAmount;
        public int SegmentCount => _segmentCount;
        /// <summary>Segments currently (fully) filled according to the target fill.</summary>
        public int FilledSegments => Mathf.FloorToInt(_fillAmount * _segmentCount + 0.0001f);

        public BarLayout Layout
        {
            get => _layout;
            set { _layout = value; SetVerticesDirty(); }
        }

        /// <summary>Sets the fill as a fraction, 0..1. Animates if Seconds Per Segment is above 0.</summary>
        public void SetFillAmount(float __normalized)
        {
            _fillAmount = Mathf.Clamp01(__normalized);
            if (_secondsPerSegment <= 0f || !Application.isPlaying)
            {
                SetDisplayedFill(_fillAmount);
            }
        }

        /// <summary>Sets the fill without animating.</summary>
        public void SetFillAmountImmediate(float __normalized)
        {
            _fillAmount = Mathf.Clamp01(__normalized);
            SetDisplayedFill(_fillAmount);
        }

        /// <summary>Fills exactly this many segments (clamped to 0..SegmentCount).</summary>
        public void SetFilledSegments(int __count)
        {
            SetFillAmount((float)Mathf.Clamp(__count, 0, _segmentCount) / _segmentCount);
        }

        /// <summary>Adds (positive) or removes (negative) whole segments from the current target.</summary>
        public void ChangeFilledSegments(int __delta)
        {
            SetFilledSegments(FilledSegments + __delta);
        }

        public void Fill() => SetFillAmount(1f);

        public void Clear() => SetFillAmount(0f);

        /// <summary>Changes the number of segments, keeping the same number filled where possible.</summary>
        public void SetSegmentCount(int __count)
        {
            int __filled = FilledSegments;
            _segmentCount = Mathf.Max(1, __count);
            SetFillAmountImmediate((float)Mathf.Min(__filled, _segmentCount) / _segmentCount);
        }

        public void SetFillColorVector4(Vector4 __colorVector)
        {
            Color __color = new Color(__colorVector.x, __colorVector.y, __colorVector.z, __colorVector.w);
            SetFillColor(__color);
        }

        public void SetFillColor(Color __color)
        {
            _fillColor = __color;
            SetVerticesDirty();
        }
        
        public void SetEmptyColorVector4(Vector4 __colorVector)
        {
            Color __color = new Color(__colorVector.x, __colorVector.y, __colorVector.z, __colorVector.w);
            SetEmptyColor(__color);
        }

        public void SetEmptyColor(Color __color)
        {
            _emptyColor = __color;
            SetVerticesDirty();
        }

        /// <summary>Restores the empty colour the bar had when it woke up (its Inspector value on entering play).</summary>
        public void ResetEmptyColor()
        {
            SetEmptyColor(_initialEmptyColor);
        }

        #endregion

        #region Unity

        protected override void Awake()
        {
            base.Awake();
            _displayedFill = _fillAmount;
            _initialEmptyColor = _emptyColor;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false; // display only; don't block clicks
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            _segmentCount = Mathf.Max(1, _segmentCount);
            if (!Application.isPlaying)
            {
                _displayedFill = _fillAmount;
            }
        }
#endif

        private void Update()
        {
            if (Mathf.Approximately(_displayedFill, _fillAmount))
            {
                return;
            }
            if (_secondsPerSegment <= 0f)
            {
                SetDisplayedFill(_fillAmount);
                return;
            }

            // One segment is 1/count of the bar, so the fill moves 1/(count × secondsPerSegment) of the bar per second.
            float __dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float __barsPerSecond = 1f / (_segmentCount * _secondsPerSegment);
            SetDisplayedFill(Mathf.MoveTowards(_displayedFill, _fillAmount, __barsPerSecond * __dt));
        }

        private void SetDisplayedFill(float __value)
        {
            _displayedFill = __value;
            SetVerticesDirty();
        }

        #endregion

        #region Mesh

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vh)
        {
            vh.Clear();
            Rect __rect = GetPixelAdjustedRect();
            if (__rect.width <= 0f || __rect.height <= 0f)
            {
                return;
            }

            if (_layout == BarLayout.Radial)
            {
                PopulateRadial(vh, __rect);
            }
            else
            {
                PopulateLinear(vh, __rect);
            }
        }

        /// <summary>How much of segment <paramref name="__index"/> (in fill order) is lit, 0..1.</summary>
        private float SegmentFill(int __index)
        {
            float __filled = _displayedFill * _segmentCount;
            if (_fillMode == SegmentFillMode.WholeSegments)
            {
                return __index < Mathf.FloorToInt(__filled + 0.0001f) ? 1f : 0f;
            }
            return Mathf.Clamp01(__filled - __index);
        }

        private void PopulateLinear(UnityEngine.UI.VertexHelper vh, Rect __rect)
        {
            bool __horizontal = _layout == BarLayout.Horizontal;

            if (_drawBackground)
            {
                // Concentric corners: the frame's radius grows by the padding so the gap looks even.
                AddRoundedRect(vh, __rect, _cornerRadius + _padding, Tint(_backgroundColor));
            }

            Rect __inner = new Rect(__rect.xMin + _padding, __rect.yMin + _padding, __rect.width - 2f * _padding, __rect.height - 2f * _padding);
            float __length = (__horizontal ? __inner.width : __inner.height) - _spacing * (_segmentCount - 1);
            float __segment = __length / _segmentCount;
            if (__segment <= 0f || __inner.width <= 0f || __inner.height <= 0f)
            {
                return;
            }

            Color32 __empty = Tint(_emptyColor);
            Color32 __fill = Tint(_fillColor);
            for (int i = 0; i < _segmentCount; i++)
            {
                // Position i runs left→right / bottom→top; fill order runs the other way when reversed.
                float __start = i * (__segment + _spacing);
                Rect __seg = __horizontal
                    ? new Rect(__inner.xMin + __start, __inner.yMin, __segment, __inner.height)
                    : new Rect(__inner.xMin, __inner.yMin + __start, __inner.width, __segment);

                if (_emptyColor.a > 0f)
                {
                    AddRoundedRect(vh, __seg, _cornerRadius, __empty);
                }

                float __f = SegmentFill(_reverse ? _segmentCount - 1 - i : i);
                if (__f <= 0f)
                {
                    continue;
                }

                // A partly lit segment fills from the side the bar fills from.
                Rect __lit = __seg;
                if (__horizontal)
                {
                    __lit.width *= __f;
                    if (_reverse) __lit.x = __seg.xMax - __lit.width;
                }
                else
                {
                    __lit.height *= __f;
                    if (_reverse) __lit.y = __seg.yMax - __lit.height;
                }
                AddRoundedRect(vh, __lit, _cornerRadius, __fill);
            }
        }

        private void PopulateRadial(UnityEngine.UI.VertexHelper vh, Rect __rect)
        {
            Vector2 __center = __rect.center;
            float __outer = Mathf.Min(__rect.width, __rect.height) * 0.5f;
            float __segOuter = __outer - _padding;
            float __segInner = Mathf.Max(0f, __segOuter - _ringThickness);
            float __mid = (__segOuter + __segInner) * 0.5f;
            if (__segOuter <= 0f || __mid <= 0f)
            {
                return;
            }

            bool __fullCircle = _arcAngle >= 359.99f;
            // Pixel spacing → degrees at the middle of the ring. A full ring also has a gap between last and first.
            float __gap = _spacing / __mid * Mathf.Rad2Deg;
            int __gapCount = __fullCircle ? _segmentCount : _segmentCount - 1;
            float __segAngle = (_arcAngle - __gap * __gapCount) / _segmentCount;
            if (__segAngle <= 0f)
            {
                return;
            }
            // Centre the gaps of a full ring on the start angle, so segment 0 starts half a gap after it.
            float __arcStart = _startAngle + (__fullCircle ? __gap * 0.5f : 0f);

            if (_drawBackground)
            {
                float __bgInner = Mathf.Max(0f, __segInner - _padding);
                if (__fullCircle)
                {
                    AddArc(vh, __center, __bgInner, __outer, 0f, 360f, Tint(_backgroundColor));
                }
                else
                {
                    float __padAngle = _padding / ((__outer + __bgInner) * 0.5f) * Mathf.Rad2Deg;
                    AddArc(vh, __center, __bgInner, __outer, _startAngle - __padAngle, _startAngle + _arcAngle + __padAngle, Tint(_backgroundColor));
                }
            }

            Color32 __empty = Tint(_emptyColor);
            Color32 __fill = Tint(_fillColor);
            for (int i = 0; i < _segmentCount; i++)
            {
                // Position i runs clockwise from the start angle; reversed fill runs counter-clockwise.
                float __a0 = __arcStart + i * (__segAngle + __gap);
                float __a1 = __a0 + __segAngle;
                if (_emptyColor.a > 0f)
                {
                    AddArc(vh, __center, __segInner, __segOuter, __a0, __a1, __empty);
                }

                float __f = SegmentFill(_reverse ? _segmentCount - 1 - i : i);
                if (__f <= 0f)
                {
                    continue;
                }
                if (_reverse)
                {
                    AddArc(vh, __center, __segInner, __segOuter, __a1 - __segAngle * __f, __a1, __fill);
                }
                else
                {
                    AddArc(vh, __center, __segInner, __segOuter, __a0, __a0 + __segAngle * __f, __fill);
                }
            }
        }

        private Color32 Tint(Color __c) => __c * color;

        /// <summary>Rounded rectangle as a triangle fan around its centre (it's convex, so a fan is enough).</summary>
        private void AddRoundedRect(UnityEngine.UI.VertexHelper vh, Rect __r, float __radius, Color32 __color)
        {
            if (__r.width <= 0.01f || __r.height <= 0.01f)
            {
                return;
            }

            __radius = Mathf.Clamp(__radius, 0f, Mathf.Min(__r.width, __r.height) * 0.5f);
            int __centerIndex = vh.currentVertCount;
            AddVert(vh, __r.center, __color);

            int __perimeter = 0;
            if (__radius < 0.01f)
            {
                AddVert(vh, new Vector2(__r.xMax, __r.yMax), __color);
                AddVert(vh, new Vector2(__r.xMin, __r.yMax), __color);
                AddVert(vh, new Vector2(__r.xMin, __r.yMin), __color);
                AddVert(vh, new Vector2(__r.xMax, __r.yMin), __color);
                __perimeter = 4;
            }
            else
            {
                // Corner centres counter-clockwise from top-right, each sweeping 90°.
                Vector2[] __corners =
                {
                    new Vector2(__r.xMax - __radius, __r.yMax - __radius),
                    new Vector2(__r.xMin + __radius, __r.yMax - __radius),
                    new Vector2(__r.xMin + __radius, __r.yMin + __radius),
                    new Vector2(__r.xMax - __radius, __r.yMin + __radius),
                };
                for (int c = 0; c < 4; c++)
                {
                    for (int s = 0; s <= _cornerSmoothness; s++)
                    {
                        float __angle = (c * 90f + 90f * s / _cornerSmoothness) * Mathf.Deg2Rad;
                        AddVert(vh, __corners[c] + new Vector2(Mathf.Cos(__angle), Mathf.Sin(__angle)) * __radius, __color);
                        __perimeter++;
                    }
                }
            }

            for (int i = 0; i < __perimeter; i++)
            {
                vh.AddTriangle(__centerIndex, __centerIndex + 1 + i, __centerIndex + 1 + (i + 1) % __perimeter);
            }
        }

        /// <summary>Ring sector between two radii, angles in degrees clockwise from the top.</summary>
        private void AddArc(UnityEngine.UI.VertexHelper vh, Vector2 __center, float __inner, float __outer, float __fromDeg, float __toDeg, Color32 __color)
        {
            float __span = __toDeg - __fromDeg;
            if (__span <= 0.01f || __outer <= __inner)
            {
                return;
            }

            int __steps = Mathf.Max(1, Mathf.CeilToInt(__span / 6f * _cornerSmoothness / 6f));
            int __first = vh.currentVertCount;
            for (int s = 0; s <= __steps; s++)
            {
                float __a = (__fromDeg + __span * s / __steps) * Mathf.Deg2Rad;
                var __dir = new Vector2(Mathf.Sin(__a), Mathf.Cos(__a));
                AddVert(vh, __center + __dir * __inner, __color);
                AddVert(vh, __center + __dir * __outer, __color);
            }
            for (int s = 0; s < __steps; s++)
            {
                int __i = __first + s * 2;
                vh.AddTriangle(__i, __i + 1, __i + 3);
                vh.AddTriangle(__i, __i + 3, __i + 2);
            }
        }

        private static void AddVert(UnityEngine.UI.VertexHelper vh, Vector2 __position, Color32 __color)
        {
            UIVertex __v = UIVertex.simpleVert;
            __v.position = __position;
            __v.color = __color;
            vh.AddVert(__v);
        }

        #endregion
    }
}
