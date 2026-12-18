using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace Octo.Robot
{
    /// <summary>
    /// The hammer throw's crosshair (OctoRobot_HammerCrosshair, shown by <see cref="OctoRobotHammerThrow"/>): a ring as wide
    /// as its rect, with a dot in the middle, drawn as one mesh in the graphic's colour. The edges of the ring and of the dot
    /// fade out over a pixel, so it stays smooth at any size and needs no texture. While it shows, the throw sets the ring's
    /// width, the dot's size and the colour from the hammer's settings (Throw tab, Aim page, Crosshair), red while it is on an
    /// enemy.
    /// </summary>
    [TypeInfoBox("The hammer throw's crosshair: a ring as wide as this rect, with a dot in the middle. While it shows, the " +
                 "throw sets the ring's width, the dot's size and the colour from the hammer's settings (Throw tab, Aim " +
                 "page, Crosshair).")]
    [RequireComponent(typeof(CanvasRenderer))]
    [DisallowMultipleComponent]
    public class OctoRobotCrosshairGraphic : MaskableGraphic
    {
        #region [ ===== Constants ===== ]

        /// <summary>How many straight pieces the ring and the dot are drawn in: 5 degrees each, round to well under a pixel at any size a crosshair is.</summary>
        private const int Pieces = 72;

        /// <summary>Over how much an edge fades out, in the canvas's units: a pixel on a screen 1080 pixels high.</summary>
        private const float SoftEdge = 1f;

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Shape", "Set by the throw from the hammer's settings while it shows")]
        [LabelText("Ring Width")]
        [SuffixLabel("px at 1080p", true)]
        [Tooltip("How thick the ring is drawn, in the canvas's units: pixels on a screen 1080 pixels high. 0: no ring.")]
        [MinValue(0)]
        private float _ringWidth = 2.5f;

        [SerializeField]
        [TitleGroup("Shape")]
        [LabelText("Dot Size")]
        [SuffixLabel("px at 1080p", true)]
        [Tooltip("How big the dot in the middle is across, in the canvas's units. 0: no dot.")]
        [MinValue(0)]
        private float _dotSize = 5f;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How thick the ring is drawn, in the canvas's units; 0, no ring.</summary>
        public float RingWidth
        {
            get => _ringWidth;
            set => SetShape(ref _ringWidth, value);
        }

        /// <summary>How big the dot in the middle is across, in the canvas's units; 0, no dot.</summary>
        public float DotSize
        {
            get => _dotSize;
            set => SetShape(ref _dotSize, value);
        }

        #endregion

        #region [ ===== Mesh ===== ]

        protected override void OnPopulateMesh(VertexHelper __mesh)
        {
            __mesh.Clear();

            Rect __rect = GetPixelAdjustedRect();
            float __radius = Mathf.Min(__rect.width, __rect.height) * 0.5f;
            if (__radius <= 0f) return;

            // The ring's outer edge fades out on the rect's own edge; the dot is never bigger than the ring.
            Vector2 __centre = __rect.center;
            float __outside = __radius - SoftEdge * 0.5f;
            if (_ringWidth > 0f) AddBand(__mesh, __centre, Mathf.Max(0f, __outside - _ringWidth), __outside);
            if (_dotSize > 0f) AddBand(__mesh, __centre, 0f, Mathf.Min(_dotSize * 0.5f, __outside));
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>A size of the shape set, redrawn if it changed.</summary>
        private void SetShape(ref float __field, float __value)
        {
            __value = Mathf.Max(0f, __value);
            if (Mathf.Approximately(__field, __value)) return;

            __field = __value;
            SetVerticesDirty();
        }

        /// <summary>
        /// The band round <paramref name="__centre"/> between the radii <paramref name="__from"/> and <paramref name="__to"/>
        /// (from 0, a disc), in the graphic's colour. Each of its edges fades out over <see cref="SoftEdge"/>, half inside
        /// the edge and half outside; a band narrower than that is drawn as faint as it is narrow.
        /// </summary>
        private void AddBand(VertexHelper __mesh, Vector2 __centre, float __from, float __to)
        {
            float __width = __to - __from;
            if (__width <= 0f) return;

            float __half = SoftEdge * 0.5f;
            bool __disc = __from <= 0f;
            bool __wide = __width > SoftEdge;
            float __middle = __disc ? 0f : (__from + __to) * 0.5f;

            // Four circles, out from the middle: where the inner edge has faded out (for a disc, its middle, shown), where
            // it is fully shown, where the outer edge starts to fade, and where it has faded out.
            float __innerFaded = __disc ? 0f : Mathf.Max(0f, __from - __half);
            float __innerShown = __wide ? (__disc ? 0f : __from + __half) : __middle;
            float __outerShown = __wide ? __to - __half : __middle;
            float __outerFaded = __to + __half;

            Color32 __shown = color;
            __shown.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(color.a * Mathf.Clamp01(__width / SoftEdge)) * 255f);
            Color32 __faded = __shown;
            __faded.a = 0;
            Color32 __inner = __disc ? __shown : __faded;

            int __first = __mesh.currentVertCount;
            for (int __i = 0; __i < Pieces; __i++)
            {
                float __angle = __i * (2f * Mathf.PI / Pieces);
                Vector2 __way = new Vector2(Mathf.Cos(__angle), Mathf.Sin(__angle));
                __mesh.AddVert(__centre + __way * __innerFaded, __inner, Vector4.zero);
                __mesh.AddVert(__centre + __way * __innerShown, __shown, Vector4.zero);
                __mesh.AddVert(__centre + __way * __outerShown, __shown, Vector4.zero);
                __mesh.AddVert(__centre + __way * __outerFaded, __faded, Vector4.zero);
            }

            // Each piece: three quads between the four circles, to the next piece round.
            for (int __i = 0; __i < Pieces; __i++)
            {
                int __here = __first + __i * 4;
                int __next = __first + (__i + 1) % Pieces * 4;
                for (int __k = 0; __k < 3; __k++)
                {
                    __mesh.AddTriangle(__here + __k, __next + __k, __next + __k + 1);
                    __mesh.AddTriangle(__here + __k, __next + __k + 1, __here + __k + 1);
                }
            }
        }

        #endregion
    }
}
