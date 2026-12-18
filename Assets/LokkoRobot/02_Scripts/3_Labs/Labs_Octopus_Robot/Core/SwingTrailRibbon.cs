using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Octo.Robot
{
    /// <summary>
    /// The ribbon a swung weapon leaves behind it: a band across the path its head takes, recorded once a frame (see
    /// <see cref="Add"/>), kept for a set time and drawn as one mesh (<see cref="Mesh"/>). Used by
    /// <see cref="OctoRobotHammerElectricity"/> for its streak.
    /// <para>
    /// A hammer blow crosses a quarter turn and more between two frames, so straight lines from frame to frame would draw
    /// a fan of cuts. Between two frames the band follows a curve through the frames on either side instead (centripetal
    /// Catmull-Rom, which never loops or overshoots however unevenly the frames are spaced), in steps no longer than it is
    /// asked for. Its oldest end is cut off exactly where it reaches its lifetime, so it shortens smoothly rather than a
    /// frame at a time.
    /// </para>
    /// <para>
    /// As it ages it narrows (the taper), or spreads (a taper below 0, as smoke does), and takes its colour and fade from a
    /// table over its age, from the newest end (the first entry) to the oldest (the last). How strongly each part shows is
    /// the strength it was recorded with, so it fades in and out along its length as the weapon speeds up and slows down.
    /// </para>
    /// <para>
    /// The mesh is in world space, to be drawn at the origin, unturned. It is a line of points down the band's middle, two
    /// vertices to a point, one for each side; the shader (Octo/Robot Electric Trail) lays each out to its side, so that it
    /// can turn the band to face the camera where it would be seen edge on. Per vertex: the band's middle (position); its
    /// age, 0 at the newest end to 1 at the oldest, its side, -1 or 1, and when that part was laid down, in the ribbon's
    /// own seconds, going round every <see cref="TimeWrap"/> (UV0: x, y, z), so what the shader draws in it (bolts) stays
    /// with the part of the path it was laid down on; its half width, as a vector across the band (UV1); the way the path runs there
    /// (UV2); its colour, and in alpha how strongly it shows (colour).
    /// </para>
    /// </summary>
    public sealed class SwingTrailRibbon : IDisposable
    {
        #region [ ===== Constants ===== ]

        /// <summary>The most frames it remembers: a lifetime's worth of half a second at 250 frames a second.</summary>
        private const int MaxSamples = 128;

        /// <summary>The most points down its middle it draws.</summary>
        private const int MaxPoints = 1024;

        /// <summary>The most steps it takes along its curve between two frames.</summary>
        private const int MaxStepsPerFrame = 24;

        /// <summary>
        /// The time each part was laid down at goes round every so many seconds of the ribbon's own time, so that it stays
        /// small enough for the shader to work with exactly (its flames come round seamlessly with it).
        /// </summary>
        public const float TimeWrap = 256f;

        #endregion

        #region [ ===== Types ===== ]

        /// <summary>One frame's band: its two edges in the world, when it was recorded (in the ribbon's own time) and how strongly it shows.</summary>
        private struct Sample
        {
            public Vector3 Inner;
            public Vector3 Outer;
            public float Time;
            public float Strength;
        }

        #endregion

        #region [ ===== Private State ===== ]

        // The frames, in a ring: the newest at _newest, the ones before it behind it.
        private readonly Sample[] _samples = new Sample[MaxSamples];
        private int _newest = -1;
        private int _count;
        private float _clock;
        private float _lifetime = 1f;

        // The points down its middle, built afresh each time, newest first.
        private readonly Vector3[] _middles = new Vector3[MaxPoints];
        private readonly Vector3[] _halfWidths = new Vector3[MaxPoints];
        private readonly float[] _ages = new float[MaxPoints];
        private readonly float[] _times = new float[MaxPoints];
        private readonly float[] _strengths = new float[MaxPoints];
        private int _points;

        // The vertices, two to a point.
        private readonly Vector3[] _positions = new Vector3[MaxPoints * 2];
        private readonly Vector4[] _ageSides = new Vector4[MaxPoints * 2];
        private readonly Vector4[] _acrosses = new Vector4[MaxPoints * 2];
        private readonly Vector4[] _alongs = new Vector4[MaxPoints * 2];
        private readonly Color32[] _colours = new Color32[MaxPoints * 2];
        private readonly int[] _indices = new int[(MaxPoints - 1) * 6];

        #endregion

        #region [ ===== Construction ===== ]

        public SwingTrailRibbon()
        {
            Mesh = new Mesh { name = "Swing Trail" };
            Mesh.MarkDynamic();

            // Two triangles from each point to the next: the same for every length, so laid out once.
            for (int __i = 0; __i < MaxPoints - 1; __i++)
            {
                int __at = __i * 6;
                int __vertex = __i * 2;
                _indices[__at] = __vertex;
                _indices[__at + 1] = __vertex + 2;
                _indices[__at + 2] = __vertex + 1;
                _indices[__at + 3] = __vertex + 1;
                _indices[__at + 4] = __vertex + 2;
                _indices[__at + 5] = __vertex + 3;
            }
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The ribbon as last built (see <see cref="Rebuild"/>), in world space.</summary>
        public Mesh Mesh { get; }

        /// <summary>The space the ribbon as last built takes up, in world space, with room for its sides however they are turned.</summary>
        public Bounds Bounds { get; private set; }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Lets time go by, in the ribbon's own time: everything it holds ages by that much.</summary>
        public void Advance(float __deltaTime)
        {
            _clock += Mathf.Max(0f, __deltaTime);
        }

        /// <summary>
        /// This frame's band, from its <paramref name="__inner"/> edge to its <paramref name="__outer"/> edge in the world,
        /// and how strongly it shows, 0 to 1.
        /// </summary>
        public void Add(Vector3 __inner, Vector3 __outer, float __strength)
        {
            _newest = (_newest + 1) % MaxSamples;
            _count = Mathf.Min(_count + 1, MaxSamples);
            _samples[_newest] = new Sample { Inner = __inner, Outer = __outer, Time = _clock, Strength = Mathf.Clamp01(__strength) };
        }

        /// <summary>Forgets everything it holds: for a weapon that has been put somewhere new.</summary>
        public void Clear()
        {
            _count = 0;
            _newest = -1;
            _points = 0;
            Mesh.Clear();
        }

        /// <summary>
        /// Builds the mesh from what it holds, first dropping what has outlived <paramref name="__lifetime"/>. False, with
        /// an empty mesh, when none of it shows.
        /// </summary>
        /// <param name="__lifetime">How long each part lasts, in the ribbon's own time.</param>
        /// <param name="__taper">
        /// How much narrower it is at its oldest end: 0 as wide, 1 down to nothing; below 0 it spreads instead, -1 to twice as wide.
        /// </param>
        /// <param name="__stepLength">The longest step along its curve between two frames, in metres.</param>
        /// <param name="__colourOverAge">Its colour and fade over its age, newest end first. None: white.</param>
        public bool Rebuild(float __lifetime, float __taper, float __stepLength, Color32[] __colourOverAge)
        {
            _lifetime = Mathf.Max(0.001f, __lifetime);
            Forget();

            _points = 0;
            if (_count >= 2 && AnyShows()) LayPoints(Mathf.Max(0.001f, __stepLength));

            if (_points < 2)
            {
                Mesh.Clear();
                return false;
            }

            FillMesh(Mathf.Clamp(__taper, -1f, 1f), __colourOverAge);
            return true;
        }

        public void Dispose()
        {
            if (Mesh == null) return;

            if (Application.isPlaying) Object.Destroy(Mesh);
            else Object.DestroyImmediate(Mesh);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The frame <paramref name="__back"/> frames before the newest.</summary>
        private Sample At(int __back)
        {
            return _samples[(_newest - __back + MaxSamples) % MaxSamples];
        }

        /// <summary>
        /// Drops the frames that have outlived the lifetime, all but the newest of them: the tail end is cut on the way to
        /// that one, where it reaches its lifetime.
        /// </summary>
        private void Forget()
        {
            for (int __i = 0; __i < _count; __i++)
            {
                if (_clock - At(__i).Time < _lifetime) continue;

                _count = __i + 1;
                return;
            }
        }

        private bool AnyShows()
        {
            for (int __i = 0; __i < _count; __i++)
            {
                if (At(__i).Strength > 0f) return true;
            }

            return false;
        }

        /// <summary>The points down its middle, from the newest frame back, along the curve through the frames.</summary>
        private void LayPoints(float __stepLength)
        {
            float __cutTime = _clock - _lifetime;

            for (int __span = 0; __span < _count - 1; __span++)
            {
                // From frame a back to frame b, curving through the frames either side of them (or, at the ends, through
                // where the path would go on in a straight line).
                Sample __a = At(__span);
                Sample __b = At(__span + 1);
                Sample __beforeA = __span > 0 ? At(__span - 1) : Mirror(__a, __b);
                Sample __afterB = __span + 2 < _count ? At(__span + 2) : Mirror(__b, __a);

                // How far along it still shows: all the way, or, on the last span only, to where it reaches its lifetime.
                float __end = __b.Time > __cutTime ? 1f : Mathf.InverseLerp(__a.Time, __b.Time, __cutTime);

                float __length = Mathf.Max(Vector3.Distance(__a.Outer, __b.Outer), Vector3.Distance(__a.Inner, __b.Inner));
                int __steps = Mathf.Clamp(Mathf.CeilToInt(__length / __stepLength), 1, MaxStepsPerFrame);

                for (int __step = 0; __step < __steps; __step++)
                {
                    float __t = __step / (float)__steps;
                    if (__t >= __end) break;

                    AddPoint(__beforeA, __a, __b, __afterB, __t);
                }

                if (__end < 1f)
                {
                    AddPoint(__beforeA, __a, __b, __afterB, __end);
                    return;
                }
            }

            // The oldest frame itself: the ribbon has not been going for its whole lifetime yet.
            Sample __oldest = At(_count - 1);
            AddPointAt(__oldest.Inner, __oldest.Outer, __oldest.Time, __oldest.Strength);
        }

        /// <summary>The point <paramref name="__t"/> of the way from frame a back to frame b, on the curve through all four.</summary>
        private void AddPoint(in Sample __beforeA, in Sample __a, in Sample __b, in Sample __afterB, float __t)
        {
            Vector3 __inner = CurvePoint(__beforeA.Inner, __a.Inner, __b.Inner, __afterB.Inner, __t);
            Vector3 __outer = CurvePoint(__beforeA.Outer, __a.Outer, __b.Outer, __afterB.Outer, __t);
            float __time = Mathf.Lerp(__a.Time, __b.Time, __t);
            AddPointAt(__inner, __outer, __time, Mathf.Lerp(__a.Strength, __b.Strength, __t));
        }

        /// <summary>A point down its middle, between the band's edges, laid down at <paramref name="__time"/> in the ribbon's own time.</summary>
        private void AddPointAt(Vector3 __inner, Vector3 __outer, float __time, float __strength)
        {
            if (_points >= MaxPoints) return;

            _middles[_points] = (__inner + __outer) * 0.5f;
            _halfWidths[_points] = (__outer - __inner) * 0.5f;
            _ages[_points] = (_clock - __time) / _lifetime;
            _times[_points] = __time;
            _strengths[_points] = __strength;
            _points++;
        }

        /// <summary>The vertices from the points: each laid out at its age, narrowed, coloured, and the mesh set from them.</summary>
        private void FillMesh(float __taper, Color32[] __colourOverAge)
        {
            var __min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 __max = -__min;
            int __lastColour = __colourOverAge != null ? __colourOverAge.Length - 1 : -1;
            Vector3 __along = Vector3.zero;

            for (int __i = 0; __i < _points; __i++)
            {
                // The way the path runs here: from the next older point to the next newer one.
                Vector3 __way = _middles[Mathf.Max(0, __i - 1)] - _middles[Mathf.Min(_points - 1, __i + 1)];
                float __wayLength = __way.magnitude;
                if (__wayLength > 1e-5f) __along = __way / __wayLength;

                float __age = Mathf.Clamp01(_ages[__i]);
                Vector3 __half = _halfWidths[__i] * (1f - __taper * __age * __age);
                float __laidDown = Mathf.Repeat(_times[__i], TimeWrap);

                Color32 __colour = __lastColour >= 0
                    ? __colourOverAge[Mathf.RoundToInt(__age * __lastColour)]
                    : new Color32(255, 255, 255, 255);
                __colour.a = (byte)Mathf.RoundToInt(__colour.a * Mathf.Clamp01(_strengths[__i]));

                for (int __side = 0; __side < 2; __side++)
                {
                    int __vertex = __i * 2 + __side;
                    _positions[__vertex] = _middles[__i];
                    _ageSides[__vertex] = new Vector4(__age, __side == 0 ? -1f : 1f, __laidDown, 0f);
                    _acrosses[__vertex] = __half;
                    _alongs[__vertex] = __along;
                    _colours[__vertex] = __colour;
                }

                float __reach = __half.magnitude;
                var __extent = new Vector3(__reach, __reach, __reach);
                __min = Vector3.Min(__min, _middles[__i] - __extent);
                __max = Vector3.Max(__max, _middles[__i] + __extent);
            }

            int __vertices = _points * 2;
            Mesh.Clear();
            Mesh.SetVertices(_positions, 0, __vertices);
            Mesh.SetUVs(0, _ageSides, 0, __vertices);
            Mesh.SetUVs(1, _acrosses, 0, __vertices);
            Mesh.SetUVs(2, _alongs, 0, __vertices);
            Mesh.SetColors(_colours, 0, __vertices);
            Mesh.SetIndices(_indices, 0, (_points - 1) * 6, MeshTopology.Triangles, 0, false);

            Bounds = new Bounds((__min + __max) * 0.5f, __max - __min);
            Mesh.bounds = Bounds;
        }

        /// <summary>Frame <paramref name="__from"/> mirrored through frame <paramref name="__at"/>: where the path would go on in a straight line.</summary>
        private static Sample Mirror(in Sample __at, in Sample __from)
        {
            return new Sample
            {
                Inner = 2f * __at.Inner - __from.Inner,
                Outer = 2f * __at.Outer - __from.Outer,
                Time = __at.Time,
                Strength = __at.Strength
            };
        }

        /// <summary>
        /// The point <paramref name="__t"/> of the way from <paramref name="__p1"/> to <paramref name="__p2"/> on the
        /// centripetal Catmull-Rom curve through all four points (Barry and Goldman's form).
        /// </summary>
        private static Vector3 CurvePoint(Vector3 __p0, Vector3 __p1, Vector3 __p2, Vector3 __p3, float __t)
        {
            // The knots spaced by the square root of the distance between the points: centripetal.
            float __k1 = Knot(__p0, __p1);
            float __k2 = __k1 + Knot(__p1, __p2);
            float __k3 = __k2 + Knot(__p2, __p3);
            float __u = Mathf.Lerp(__k1, __k2, __t);

            Vector3 __a1 = Mix(__p0, __p1, 0f, __k1, __u);
            Vector3 __a2 = Mix(__p1, __p2, __k1, __k2, __u);
            Vector3 __a3 = Mix(__p2, __p3, __k2, __k3, __u);
            Vector3 __b1 = Mix(__a1, __a2, 0f, __k2, __u);
            Vector3 __b2 = Mix(__a2, __a3, __k1, __k3, __u);
            return Mix(__b1, __b2, __k1, __k2, __u);
        }

        private static float Knot(Vector3 __from, Vector3 __to)
        {
            return Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(__from, __to)));
        }

        /// <summary>The point at <paramref name="__u"/> on the line from <paramref name="__from"/> at knot <paramref name="__fromKnot"/> to <paramref name="__to"/> at <paramref name="__toKnot"/>.</summary>
        private static Vector3 Mix(Vector3 __from, Vector3 __to, float __fromKnot, float __toKnot, float __u)
        {
            float __span = __toKnot - __fromKnot;
            return __span > 1e-6f ? Vector3.LerpUnclamped(__from, __to, (__u - __fromKnot) / __span) : __from;
        }

        #endregion
    }
}
