using UnityEngine;
using UnityEngine.UI;

namespace Arena.Refactor.UI
{
    /// <summary>
    /// Anime-style speed lines: thin wedges pointing at the centre of the rect, leaving an empty oval in the middle.
    /// Each line keeps flying outwards (its inner tip slides towards the edge and it fades), then respawns at a new
    /// angle, so the lines stream towards the edges of the screen. <see cref="Intensity"/> (0-1) fades the whole
    /// effect and widens the empty centre as it drops; at 0 nothing is drawn.
    /// Stretch it over the whole screen; it ignores raycasts.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SpeedLinesGraphic : MaskableGraphic
    {
        [Header("Lines")]
        [Range(4, 256)]
        [SerializeField] private int _lineCount = 70;
        [Tooltip("Width of a line at the screen edge, in canvas units.")]
        [SerializeField] private Vector2 _lineWidthRange = new Vector2(3f, 14f);

        [Header("Shape")]
        [Tooltip("Where lines start, as a fraction of the distance from the centre to the edge (an oval matching the " +
                 "rect's shape). Lower means the lines reach further into the middle.")]
        [SerializeField] private Vector2 _innerRadiusRange = new Vector2(0.45f, 0.75f);
        [Tooltip("How far out the inner tip slides over a line's life (added to its start radius).")]
        [SerializeField] private float _travel = 0.35f;

        [Header("Animation")]
        [Tooltip("Lifetimes of a line, in seconds. Shorter is faster streaming.")]
        [SerializeField] private Vector2 _lifetimeRange = new Vector2(0.25f, 0.6f);
        [SerializeField] private bool _useUnscaledTime = true;

        [Header("Intensity")]
        [Tooltip("0 hides the effect, 1 is full. Usually driven from code.")]
        [Range(0f, 1f)]
        [SerializeField] private float _intensity = 1f;
        [Tooltip("How much further out the lines start at low intensity, as a fraction of the distance to the edge.")]
        [SerializeField] private float _lowIntensityPushOut = 0.3f;

        private struct Line
        {
            public float Angle;
            public float Width;
            public float StartRadius;
            public float Age;
            public float Lifetime;
        }

        private Line[] _lines;

        /// <summary>0 hides the effect, 1 shows it fully.</summary>
        public float Intensity
        {
            get => _intensity;
            set
            {
                float __clamped = Mathf.Clamp01(value);
                if (!Mathf.Approximately(__clamped, _intensity))
                {
                    _intensity = __clamped;
                    SetVerticesDirty();
                }
            }
        }

        /// <summary>For UnityEvents (e.g. a slider or another script's event).</summary>
        public void SetIntensity(float __intensity) => Intensity = __intensity;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureLines();
        }

        private void Update()
        {
            if (_intensity <= 0f)
            {
                return;
            }
            EnsureLines();

            float __dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            for (int i = 0; i < _lines.Length; i++)
            {
                _lines[i].Age += __dt;
                if (_lines[i].Age >= _lines[i].Lifetime)
                {
                    Respawn(ref _lines[i], false);
                }
            }
            SetVerticesDirty();
        }

        private void EnsureLines()
        {
            if (_lines != null && _lines.Length == _lineCount)
            {
                return;
            }
            _lines = new Line[_lineCount];
            for (int i = 0; i < _lines.Length; i++)
            {
                // Spread the starting ages so the lines don't all respawn together.
                Respawn(ref _lines[i], true);
            }
        }

        private void Respawn(ref Line __line, bool __randomAge)
        {
            __line.Angle = Random.Range(0f, Mathf.PI * 2f);
            __line.Width = Random.Range(_lineWidthRange.x, _lineWidthRange.y);
            __line.StartRadius = Random.Range(_innerRadiusRange.x, _innerRadiusRange.y);
            __line.Lifetime = Mathf.Max(0.01f, Random.Range(_lifetimeRange.x, _lifetimeRange.y));
            __line.Age = __randomAge ? Random.Range(0f, __line.Lifetime) : 0f;
        }

        protected override void OnPopulateMesh(VertexHelper __vh)
        {
            __vh.Clear();
            if (_intensity <= 0f || _lines == null)
            {
                return;
            }

            Rect __rect = GetPixelAdjustedRect();
            Vector2 __centre = __rect.center;
            Vector2 __halfSize = __rect.size * 0.5f;
            // Lines end beyond the corners (corners sit at radius ~1.41 in this oval space).
            const float OuterRadius = 1.6f;
            float __pushOut = (1f - _intensity) * _lowIntensityPushOut;

            foreach (Line __line in _lines)
            {
                float __life = __line.Age / __line.Lifetime;
                // Fade in fast, fade out over the second half, so respawns don't pop.
                float __alpha = Mathf.Clamp01(__life * 8f) * Mathf.Clamp01((1f - __life) * 2f) * _intensity;
                if (__alpha <= 0.001f)
                {
                    continue;
                }

                Vector2 __direction = new Vector2(Mathf.Cos(__line.Angle), Mathf.Sin(__line.Angle));
                Vector2 __ovalDirection = Vector2.Scale(__direction, __halfSize);
                float __innerRadius = __line.StartRadius + _travel * __life + __pushOut;
                if (__innerRadius >= OuterRadius)
                {
                    continue;
                }

                Vector2 __tip = __centre + __ovalDirection * __innerRadius;
                Vector2 __outer = __centre + __ovalDirection * OuterRadius;
                Vector2 __across = new Vector2(-(__outer - __tip).y, (__outer - __tip).x).normalized * (__line.Width * 0.5f);

                Color32 __edgeColor = color;
                __edgeColor.a = (byte)(color.a * __alpha * 255f);
                // The thin inner end is nearly transparent, so lines fade into the empty centre.
                Color32 __tipColor = __edgeColor;
                __tipColor.a = (byte)(__edgeColor.a * 0.15f);

                int __start = __vh.currentVertCount;
                __vh.AddVert(__tip, __tipColor, Vector4.zero);
                __vh.AddVert(__outer + __across, __edgeColor, Vector4.zero);
                __vh.AddVert(__outer - __across, __edgeColor, Vector4.zero);
                __vh.AddTriangle(__start, __start + 1, __start + 2);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            raycastTarget = false;
            _lineWidthRange.x = Mathf.Max(0.1f, _lineWidthRange.x);
            _lineWidthRange.y = Mathf.Max(_lineWidthRange.x, _lineWidthRange.y);
            _innerRadiusRange.y = Mathf.Max(_innerRadiusRange.x, _innerRadiusRange.y);
            _lifetimeRange.y = Mathf.Max(_lifetimeRange.x, _lifetimeRange.y);
            _lines = null; // rebuild with the new settings
            EnsureLines();
        }
#endif
    }
}
