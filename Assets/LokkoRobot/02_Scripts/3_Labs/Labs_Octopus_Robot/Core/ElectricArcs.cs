using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Octo.Robot
{
    /// <summary>
    /// Bolts of electricity, drawn together as one mesh (<see cref="Mesh"/>): each a crooked line of light between two
    /// points, with bright spots where it touches, lasting a moment. Used by <see cref="OctoRobotHammerElectricity"/>
    /// (crackling over the hammer's head as it is carried and swung) and <see cref="OctoRobotHammerHitEffects"/> (thrown
    /// out from where a blow lands).
    /// <para>
    /// A bolt runs between its two ends, each either fixed in a transform's own space (on the hammer's head, so that it
    /// goes where the head goes) or in the world. Between them it bows out a little and is broken into kinks by midpoint
    /// displacement: its middle pushed aside at random, square to it, then the middle of each half half as far, and so on,
    /// so that it is crooked at every scale, as lightning is. It takes a new shape several times while it lasts, its
    /// brightness jumping with each (now and then all but out), so it crackles rather than hangs. It can fork: thinner
    /// crooked forks off its middle part, dying away to a point. It comes on at once and fades out over the end of its life.
    /// </para>
    /// <para>
    /// The mesh is in world space, to be drawn at the origin, unturned, with the Octo/Robot Electric Arc shader, which lays
    /// each part out to face the camera. Per vertex: a point down a bolt's middle (position); in UV0 how far along it that
    /// is (x, 0 to 1), its side (y, -1 or 1), its half width (z) and 0 (w); the way the bolt runs there (UV1). A spot is
    /// four vertices at its middle, with its corner in UV0 (x, y: -1 or 1), its size (z), and in w 1, or 2 for a glow with
    /// no white middle. Its colour is the glow's, and in alpha how strongly it shows.
    /// </para>
    /// </summary>
    public sealed class ElectricArcs : IDisposable
    {
        #region [ ===== Constants ===== ]

        /// <summary>The most bolts it holds at once: another replaces the one nearest its end.</summary>
        public const int MaxBolts = 128;

        /// <summary>The most forks a bolt has.</summary>
        public const int MaxForks = 3;

        /// <summary>The most glows it draws in one build (see <see cref="Glow"/>).</summary>
        private const int MaxGlows = 8;

        /// <summary>Points down a long bolt's middle are 2^4 + 1; down a short one's or a fork's, 2^3 + 1.</summary>
        private const int LongLevels = 4;
        private const int ShortLevels = 3;
        private const int MaxPoints = (1 << LongLevels) + 1;

        /// <summary>A bolt longer than this many times its half width is laid with the long bolt's points.</summary>
        private const float LongFrom = 30f;

        /// <summary>How far each finer kink is pushed aside against the one before it: lower is smoother.</summary>
        private const float Roughness = 0.5f;

        /// <summary>The share of its life a bolt takes to come on, at its start, and to fade out, at its end.</summary>
        private const float FadeInShare = 0.08f;
        private const float FadeOutShare = 0.45f;

        /// <summary>How often a new shape of a bolt's leaves it all but out, and how bright it is then.</summary>
        private const float DropOutChance = 0.12f;
        private const float DropOutBrightness = 0.2f;

        private const int MaxVertices = 12288;
        private const int MaxIndices = MaxVertices * 3;

        #endregion

        #region [ ===== Types ===== ]

        /// <summary>A bolt to add: where it runs between, how it looks and how long it lasts.</summary>
        public struct Bolt
        {
            /// <summary>Where it starts: in <see cref="FromSpace"/>'s own space, or in the world when that is none.</summary>
            public Vector3 From;

            /// <summary>What <see cref="From"/> and <see cref="BowWay"/> are fixed in, so that they go where it goes. None: the world.</summary>
            public Transform FromSpace;

            /// <summary>Where it ends: in <see cref="ToSpace"/>'s own space, or in the world when that is none.</summary>
            public Vector3 To;

            /// <summary>What <see cref="To"/> is fixed in. None: the world.</summary>
            public Transform ToSpace;

            /// <summary>Which way it bows out, in <see cref="FromSpace"/>'s space (or the world's). None: a way of its own.</summary>
            public Vector3 BowWay;

            /// <summary>How far its middle bows out, against its length.</summary>
            public float Bow;

            /// <summary>How far its kinks push it aside, against its length: 0 straight, 0.2 as lightning.</summary>
            public float Jagged;

            /// <summary>Half its width, glow and all, in metres.</summary>
            public float Width;

            /// <summary>How long it lasts, in seconds of whatever time it is advanced in.</summary>
            public float Lifetime;

            /// <summary>How often it takes a new shape, in seconds. 0: never.</summary>
            public float NewShapeEvery;

            /// <summary>How many forks it has, up to <see cref="MaxForks"/>.</summary>
            public int Forks;

            /// <summary>How big the bright spots at its ends are, against its half width. 0: none.</summary>
            public float SpotSize;

            /// <summary>Its glow's colour, and in alpha how strongly it shows, 0 to 1. Its middle is white.</summary>
            public Color Colour;
        }

        private struct Live
        {
            public Bolt Bolt;
            public float Age;
            public uint Seed;
        }

        /// <summary>A small, quick source of random numbers of its own, so that a bolt's shape comes out the same from the same seed.</summary>
        private struct Rng
        {
            private uint _state;

            public Rng(uint __seed)
            {
                _state = Hash(__seed) | 1u;
            }

            /// <summary>0 to just under 1.</summary>
            public float Value()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xFFFFFF) / 16777216f;
            }

            public float Range(float __min, float __max)
            {
                return __min + (__max - __min) * Value();
            }

            /// <summary>A way, any way at all, as likely as any other.</summary>
            public Vector3 OnSphere()
            {
                float __z = Range(-1f, 1f);
                float __turn = Range(0f, Mathf.PI * 2f);
                float __round = Mathf.Sqrt(Mathf.Max(0f, 1f - __z * __z));
                return new Vector3(__round * Mathf.Cos(__turn), __round * Mathf.Sin(__turn), __z);
            }
        }

        #endregion

        #region [ ===== Private State ===== ]

        private readonly Live[] _bolts = new Live[MaxBolts];
        private int _count;
        private uint _nextSeed = 1;

        // Glows for the next build only.
        private readonly Vector3[] _glowAt = new Vector3[MaxGlows];
        private readonly float[] _glowSize = new float[MaxGlows];
        private readonly Color[] _glowColour = new Color[MaxGlows];
        private readonly bool[] _glowWhite = new bool[MaxGlows];
        private int _glows;

        // Working space for laying a bolt and its forks out.
        private readonly Vector3[] _points = new Vector3[MaxPoints];
        private readonly Vector3[] _forkPoints = new Vector3[MaxPoints];
        private readonly Vector3[] _offsets = new Vector3[MaxPoints];

        // The vertices as last built.
        private readonly Vector3[] _positions = new Vector3[MaxVertices];
        private readonly Vector4[] _shapes = new Vector4[MaxVertices];
        private readonly Vector4[] _alongs = new Vector4[MaxVertices];
        private readonly Color32[] _colours = new Color32[MaxVertices];
        private readonly int[] _indices = new int[MaxIndices];
        private int _vertices;
        private int _indexCount;
        private Vector3 _min;
        private Vector3 _max;
        private bool _showing;

        #endregion

        #region [ ===== Construction ===== ]

        public ElectricArcs()
        {
            Mesh = new Mesh { name = "Electric Arcs" };
            Mesh.MarkDynamic();
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The bolts as last built (see <see cref="Rebuild"/>), in world space.</summary>
        public Mesh Mesh { get; }

        /// <summary>The space the bolts as last built take up, in world space.</summary>
        public Bounds Bounds { get; private set; }

        /// <summary>How many bolts it holds now.</summary>
        public int Count => _count;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>A new bolt, from now on, for as long as it lasts.</summary>
        public void Add(in Bolt __bolt)
        {
            if (__bolt.Lifetime <= 0f) return;

            int __at = _count < MaxBolts ? _count++ : NearestItsEnd();
            _bolts[__at] = new Live { Bolt = __bolt, Age = 0f, Seed = Hash(_nextSeed++) };
        }

        /// <summary>
        /// A glow facing the camera for the next build only: <paramref name="__size"/> its half width in metres,
        /// <paramref name="__colour"/>'s alpha how strongly it shows, with a white middle or none.
        /// </summary>
        public void Glow(Vector3 __at, float __size, Color __colour, bool __whiteMiddle)
        {
            if (_glows >= MaxGlows || __size <= 0f || __colour.a <= 0f) return;

            _glowAt[_glows] = __at;
            _glowSize[_glows] = __size;
            _glowColour[_glows] = __colour;
            _glowWhite[_glows] = __whiteMiddle;
            _glows++;
        }

        /// <summary>Lets time go by: every bolt ages by that much, and those that have outlived their lifetime go.</summary>
        public void Advance(float __deltaTime)
        {
            if (__deltaTime <= 0f) return;

            for (int __i = _count - 1; __i >= 0; __i--)
            {
                _bolts[__i].Age += __deltaTime;
                if (_bolts[__i].Age < _bolts[__i].Bolt.Lifetime) continue;

                _bolts[__i] = _bolts[--_count];
            }
        }

        /// <summary>Forgets every bolt and glow: for a weapon that has been put somewhere new, or put away.</summary>
        public void Clear()
        {
            _count = 0;
            _glows = 0;
            _showing = false;
            Mesh.Clear();
        }

        /// <summary>Builds the mesh from the bolts and glows it holds, where their ends are now. False, with an empty mesh, when none shows.</summary>
        public bool Rebuild()
        {
            _vertices = 0;
            _indexCount = 0;
            _min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            _max = -_min;

            for (int __i = 0; __i < _count; __i++) LayBolt(_bolts[__i]);
            for (int __i = 0; __i < _glows; __i++) AddSpot(_glowAt[__i], _glowSize[__i], _glowColour[__i], _glowWhite[__i]);
            _glows = 0;

            _showing = _vertices > 0;
            Mesh.Clear();
            if (!_showing) return false;

            Mesh.SetVertices(_positions, 0, _vertices);
            Mesh.SetUVs(0, _shapes, 0, _vertices);
            Mesh.SetUVs(1, _alongs, 0, _vertices);
            Mesh.SetColors(_colours, 0, _vertices);
            Mesh.SetIndices(_indices, 0, _indexCount, MeshTopology.Triangles, 0, false);
            Bounds = new Bounds((_min + _max) * 0.5f, _max - _min);
            Mesh.bounds = Bounds;
            return true;
        }

        /// <summary>Draws the bolts as last built with <paramref name="__material"/> (Octo/Robot Electric Arc), on <paramref name="__layer"/>. Nothing while none shows.</summary>
        public void Draw(Material __material, int __layer)
        {
            if (!_showing || __material == null) return;

            var __params = new RenderParams(__material)
            {
                layer = __layer,
                worldBounds = Bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
            };

            Graphics.RenderMesh(__params, Mesh, 0, Matrix4x4.identity);
        }

        public void Dispose()
        {
            if (Mesh == null) return;

            if (Application.isPlaying) Object.Destroy(Mesh);
            else Object.DestroyImmediate(Mesh);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The bolt nearest the end of its life, to make way for a new one.</summary>
        private int NearestItsEnd()
        {
            int __nearest = 0;
            float __most = -1f;
            for (int __i = 0; __i < _count; __i++)
            {
                float __share = _bolts[__i].Age / Mathf.Max(1e-4f, _bolts[__i].Bolt.Lifetime);
                if (__share <= __most) continue;

                __most = __share;
                __nearest = __i;
            }

            return __nearest;
        }

        /// <summary>A bolt where its ends are now, in its shape of the moment, with its forks and spots.</summary>
        private void LayBolt(in Live __live)
        {
            Bolt __bolt = __live.Bolt;
            Vector3 __from = __bolt.FromSpace != null ? __bolt.FromSpace.TransformPoint(__bolt.From) : __bolt.From;
            Vector3 __to = __bolt.ToSpace != null ? __bolt.ToSpace.TransformPoint(__bolt.To) : __bolt.To;
            Vector3 __bowWay = __bolt.FromSpace != null ? __bolt.FromSpace.TransformDirection(__bolt.BowWay) : __bolt.BowWay;

            // Its shape of the moment: the same all through one, a new one with each.
            int __shape = __bolt.NewShapeEvery > 0f ? Mathf.FloorToInt(__live.Age / __bolt.NewShapeEvery) : 0;
            var __rng = new Rng(__live.Seed ^ Hash((uint)__shape * 2654435761u + 0x51ED27u));

            // On at once, out over the end of its life, its brightness jumping with each new shape.
            float __life = __live.Age / Mathf.Max(1e-4f, __bolt.Lifetime);
            float __flicker = __rng.Value() < DropOutChance ? DropOutBrightness : __rng.Range(0.6f, 1f);
            float __fade = Mathf.Clamp01(__life / FadeInShare) * Mathf.Clamp01((1f - __life) / FadeOutShare) * __flicker;
            Color __colour = __bolt.Colour;
            __colour.a = Mathf.Clamp01(__colour.a * __fade);
            if (__colour.a <= 0.004f) return;

            float __width = Mathf.Max(1e-4f, __bolt.Width);
            float __length = Vector3.Distance(__from, __to);
            int __levels = __length > __width * LongFrom ? LongLevels : ShortLevels;
            int __points = Lay(__from, __to, __bowWay, __bolt.Bow, __bolt.Jagged, __levels, ref __rng, _points);
            Color32 __colour32 = __colour;
            AddStrip(_points, __points, __width, 0.55f, 0.55f, __colour32);

            // Forks: off its middle part, out to one side of the way it runs, thinner and dimmer, dying away to a point.
            int __forks = Mathf.Clamp(__bolt.Forks, 0, MaxForks);
            for (int __f = 0; __f < __forks && __points > 2; __f++)
            {
                int __at = Mathf.Clamp(Mathf.RoundToInt(__rng.Range(0.25f, 0.7f) * (__points - 1)), 1, __points - 2);
                Vector3 __start = _points[__at];
                Vector3 __run = (_points[__at + 1] - _points[__at - 1]).normalized;
                Vector3 __out = (__run + Square(__run, ref __rng) * __rng.Range(0.7f, 1.4f)).normalized;
                Vector3 __end = __start + __out * (__length * __rng.Range(0.2f, 0.4f));
                int __forkPoints = Lay(__start, __end, Vector3.zero, 0f, __bolt.Jagged * 1.2f, ShortLevels, ref __rng, _forkPoints);

                Color __forkColour = __colour;
                __forkColour.a *= 0.7f;
                AddStrip(_forkPoints, __forkPoints, __width * 0.6f, 1f, 0.1f, __forkColour);
            }

            if (__bolt.SpotSize <= 0f) return;

            AddSpot(__from, __width * __bolt.SpotSize, __colour, true);
            AddSpot(__to, __width * __bolt.SpotSize * 0.8f, __colour, true);
        }

        /// <summary>
        /// The points down a bolt's middle into <paramref name="__into"/>, from <paramref name="__from"/> to
        /// <paramref name="__to"/>: bowed out its way, then kinked, 2^<paramref name="__levels"/> + 1 of them. How many.
        /// </summary>
        private int Lay(Vector3 __from, Vector3 __to, Vector3 __bowWay, float __bow, float __jagged, int __levels, ref Rng __rng, Vector3[] __into)
        {
            int __count = (1 << __levels) + 1;
            Vector3 __chord = __to - __from;
            float __length = __chord.magnitude;
            Vector3 __way = __length > 1e-5f ? __chord / __length : Vector3.up;

            // Bowed: a curve through its ends whose middle stands Bow lengths out its way, square to it.
            Vector3 __bowDirection = __bowWay - __way * Vector3.Dot(__bowWay, __way);
            __bowDirection = __bowDirection.sqrMagnitude > 1e-8f ? __bowDirection.normalized : Square(__way, ref __rng);
            Vector3 __control = (__from + __to) * 0.5f + __bowDirection * (__bow * __length * 2f);

            // Kinked: its middle pushed aside, then the middle of each half half as far, and so on, its ends kept.
            for (int __i = 0; __i < __count; __i++) _offsets[__i] = Vector3.zero;

            float __reach = __jagged * __length;
            for (int __step = (__count - 1) / 2; __step >= 1; __step /= 2)
            {
                for (int __i = __step; __i < __count - 1; __i += __step * 2)
                    _offsets[__i] = (_offsets[__i - __step] + _offsets[__i + __step]) * 0.5f + Square(__way, ref __rng) * (__reach * __rng.Range(-1f, 1f));

                __reach *= Roughness;
            }

            for (int __i = 0; __i < __count; __i++)
            {
                float __t = __i / (float)(__count - 1);
                float __u = 1f - __t;
                __into[__i] = __u * __u * __from + 2f * __u * __t * __control + __t * __t * __to + _offsets[__i];
            }

            return __count;
        }

        /// <summary>
        /// A strip down <paramref name="__count"/> points, <paramref name="__width"/> its half width in the middle, from
        /// <paramref name="__startScale"/> of that at its start up to all of it a quarter of the way along, and down to
        /// <paramref name="__endScale"/> over its last quarter.
        /// </summary>
        private void AddStrip(Vector3[] __points, int __count, float __width, float __startScale, float __endScale, Color32 __colour)
        {
            if (__count < 2 || _vertices + __count * 2 > MaxVertices || _indexCount + (__count - 1) * 6 > MaxIndices) return;

            int __first = _vertices;
            for (int __i = 0; __i < __count; __i++)
            {
                Vector3 __run = __points[Mathf.Min(__i + 1, __count - 1)] - __points[Mathf.Max(__i - 1, 0)];
                float __runLength = __run.magnitude;
                __run = __runLength > 1e-6f ? __run / __runLength : Vector3.up;

                float __along = __i / (float)(__count - 1);
                float __scale = Mathf.Lerp(Mathf.Lerp(__startScale, 1f, Mathf.Clamp01(__along * 4f)), __endScale, Mathf.Clamp01(__along * 4f - 3f));
                float __half = __width * __scale;

                for (int __side = 0; __side < 2; __side++)
                {
                    int __vertex = _vertices++;
                    _positions[__vertex] = __points[__i];
                    _shapes[__vertex] = new Vector4(__along, __side == 0 ? -1f : 1f, __half, 0f);
                    _alongs[__vertex] = __run;
                    _colours[__vertex] = __colour;
                }

                Grow(__points[__i], __half);
            }

            for (int __i = 0; __i < __count - 1; __i++)
            {
                int __vertex = __first + __i * 2;
                _indices[_indexCount++] = __vertex;
                _indices[_indexCount++] = __vertex + 2;
                _indices[_indexCount++] = __vertex + 1;
                _indices[_indexCount++] = __vertex + 1;
                _indices[_indexCount++] = __vertex + 2;
                _indices[_indexCount++] = __vertex + 3;
            }
        }

        /// <summary>A spot facing the camera at <paramref name="__at"/>, <paramref name="__size"/> its half width, with a white middle or none.</summary>
        private void AddSpot(Vector3 __at, float __size, Color32 __colour, bool __whiteMiddle)
        {
            if (_vertices + 4 > MaxVertices || _indexCount + 6 > MaxIndices) return;

            int __first = _vertices;
            float __kind = __whiteMiddle ? 1f : 2f;
            for (int __corner = 0; __corner < 4; __corner++)
            {
                int __vertex = _vertices++;
                _positions[__vertex] = __at;
                _shapes[__vertex] = new Vector4((__corner & 1) == 0 ? -1f : 1f, (__corner & 2) == 0 ? -1f : 1f, __size, __kind);
                _alongs[__vertex] = Vector4.zero;
                _colours[__vertex] = __colour;
            }

            _indices[_indexCount++] = __first;
            _indices[_indexCount++] = __first + 2;
            _indices[_indexCount++] = __first + 1;
            _indices[_indexCount++] = __first + 1;
            _indices[_indexCount++] = __first + 2;
            _indices[_indexCount++] = __first + 3;
            Grow(__at, __size);
        }

        private void Grow(Vector3 __point, float __reach)
        {
            var __extent = new Vector3(__reach, __reach, __reach);
            _min = Vector3.Min(_min, __point - __extent);
            _max = Vector3.Max(_max, __point + __extent);
        }

        /// <summary>A way at random square to <paramref name="__way"/>, which is of length 1.</summary>
        private static Vector3 Square(Vector3 __way, ref Rng __rng)
        {
            for (int __try = 0; __try < 4; __try++)
            {
                Vector3 __any = __rng.OnSphere();
                Vector3 __square = __any - __way * Vector3.Dot(__any, __way);
                float __length = __square.magnitude;
                if (__length > 1e-3f) return __square / __length;
            }

            return Vector3.Cross(__way, Mathf.Abs(__way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        }

        /// <summary>A well-mixed number from another (PCG's), so that seeds next to each other give shapes nothing alike.</summary>
        private static uint Hash(uint __value)
        {
            uint __state = __value * 747796405u + 2891336453u;
            uint __word = ((__state >> (int)((__state >> 28) + 4u)) ^ __state) * 277803737u;
            return (__word >> 22) ^ __word;
        }

        #endregion
    }
}
