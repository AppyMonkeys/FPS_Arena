using System;
using System.Collections.Generic;
using System.Globalization;
using Sirenix.OdinInspector;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Octo.Robot
{
    /// <summary>
    /// The room a character's drawn body takes up, as a stack of upright boxes, and what keeps that body out of walls,
    /// pipes and the rest of the level's solid geometry (<see cref="KeepOut"/>), where the character capsule alone lets
    /// whatever stands out of the capsule go in. The robots' shoulders, legs and feet stand well out of their capsules,
    /// so with the capsule alone a robot knocked back against a wall went into it with half its body, and its feet into a
    /// pipe. Their arms are not in it: an arm bends where it meets a wall (see <see cref="CharacterArmGuard"/>).
    /// <para>
    /// Each box (<see cref="slices"/>) is either one slice of the body's height, reaching as far left, right, back and
    /// front as the drawn body does at that height in any of the poses it was measured in (for the robots, every moment of
    /// their idle and of their walk: Tools > Octopus Robot > Measure Body), or one drawn part as it is posed right now, set
    /// afresh every frame by whatever poses it (the robots' animation handler, while a robot is knocked about). Measured
    /// over the walk, a standing robot stops a little way off a wall: about a quarter of its stride in front. The boxes
    /// turn with the character about the vertical, and are for the character at size 1: the caller scales them.
    /// </para>
    /// <para>
    /// Only what is solid and steep stops a box. Where a box meets something at a slope the character could stand on,
    /// that is ground, and left to the capsule. Low things are solid too: a pipe lying on the ground stops the feet where
    /// they meet its side, where the capsule's round bottom rode up over it with the legs going through; it can be jumped
    /// over. The bottom slice starts a little above the soles, so the floor under the character is never in the way.
    /// </para>
    /// <para>
    /// The boxes are flat-bottomed and reach well in front of the feet, so on a slope their front digs into whatever is
    /// as high as the slope will have climbed by then: the side of a block a ramp runs up onto. So a steep face counts
    /// only where what it belongs to stands taller, at that spot, than the ground the character stands on would be
    /// there if it went on as it is (plus a little, see <see cref="StepAllowance"/>). On flat ground that changes
    /// nothing: a pipe or a wall still stops it.
    /// </para>
    /// <para>
    /// In a jump, what the jump is taking the character up onto is not a wall either: the caller says how high its feet
    /// will get (see <see cref="KeepOut(Transform, Vector3, Quaternion, Vector3, float, float, float, LayerMask, float, Vector3, float, out Vector3)"/>),
    /// and a steep face whose top, where it is met, is no higher than that is left to the capsule, which jumps up onto it
    /// or meets its side. Held off it, a body that reaches well in front of its capsule could only ever get onto what it
    /// cleared with all of its body before it got there: a robot stood at a platform as high as half its jump and hopped.
    /// The legs may brush the edge on the way up. A wall, standing taller than the jump, still holds it off. A hop is the
    /// same (a stomp's); and what a hop carries the body up onto or over, a pipe on the ground, the body is then not
    /// pushed off, but gets down off it as it goes (see the KeepOut that keeps account of what the body is getting off).
    /// </para>
    /// <para>
    /// What stops a box is what is on the layers the caller names, and also anything registered with
    /// <see cref="AddSolid"/>, whatever its layer: a body that is not part of the level but that a character's drawn body
    /// should keep out of as out of a wall (a pogo's, while it is alive), on a layer the character's capsule meets only
    /// by being told to. Nothing else on that layer stops a box.
    /// </para>
    /// <para>
    /// Not tied to the robots: anything moved by a velocity every step can carry one, measured from its own model.
    /// </para>
    /// </summary>
    [Serializable]
    public class CharacterBodyHull
    {
        #region [ ===== Types ===== ]

        /// <summary>
        /// One slice of the body's height: how far up it goes, and how far the drawn body reaches within it from the
        /// character's vertical axis, in the character's own directions, in metres for the character at size 1.
        /// </summary>
        [Serializable]
        public struct Slice
        {
            [Tooltip("Bottom of the slice, above the character's feet.")]
            public float bottom;

            [Tooltip("Top of the slice, above the character's feet.")]
            public float top;

            [Tooltip("How far the drawn body reaches to the character's left, at this height.")]
            public float left;

            [Tooltip("How far the drawn body reaches to the character's right, at this height.")]
            public float right;

            [Tooltip("How far the drawn body reaches behind the character, at this height.")]
            public float back;

            [Tooltip("How far the drawn body reaches in front of the character, at this height.")]
            public float front;
        }

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>
        /// The fastest a body already in something is pushed back out, in metres per second for the character at size 1:
        /// it is by a turn next to a wall, a change of size, or a stagger leaning a body posed as it is into one, and this
        /// keeps one put down deep inside from being flung.
        /// </summary>
        private const float MaxPushOutSpeed = 60f;

        /// <summary>How near a box is let come to what stops it, in metres for the character at size 1.</summary>
        private const float Skin = 0.02f;

        /// <summary>
        /// How much of the speed taken out against a wall is also taken off the speed along it: pushed straight at a wall
        /// that curves, or that a box meets corner first, the rest of the push would otherwise slide it along the wall.
        /// </summary>
        private const float WallGrip = 0.2f;

        /// <summary>Surfaces a velocity is cut back against in one step: a wall, a second one at a corner, and a third.</summary>
        private const int SweepPasses = 3;

        /// <summary>
        /// Two ways out that point further apart than this (the cosine of the angle between them) are opposite sides: a
        /// body caught between them is squeezed, and pushing it out of one would only push it into the other.
        /// </summary>
        private const float OppositeSides = -0.5f;

        /// <summary>
        /// How much higher than the ground under the feet (carried on along its slope) something may stand and still be
        /// left to the capsule rather than held off as a wall, in metres for the character at size 1.
        /// </summary>
        public const float StepAllowance = 0.5f;

        /// <summary>
        /// How far into what a box met its top is looked for, in metres: in from the face met, so the look down lands on
        /// its top and not just past its side.
        /// </summary>
        private const float TopLookIn = 0.25f;

        /// <summary>Where the collider that penetration is measured with is kept: far below anything in a level.</summary>
        private static readonly Vector3 ProbeParking = new Vector3(0f, -100000f, 0f);

        #endregion

        #region [ ===== Fields ===== ]

        [TableList(IsReadOnly = true, AlwaysExpanded = true, ShowPaging = false)]
        [Tooltip("The drawn body, a slice of its height at a time, as far as it reaches standing or walking, for the " +
                 "character at size 1. Measured from the model; not for tuning by hand.")]
        public Slice[] slices = new Slice[0];

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly Collider[] Overlaps = new Collider[32];
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        /// <summary>This step's ways out of what the body is in, each as long as it takes to get out.</summary>
        private static readonly List<Vector3> Pushes = new List<Vector3>(8);

        /// <summary>
        /// The ways out of everything the body is in or up against this step, level and of length 1: what it may not go
        /// any further into. Kept to the end of the step, so that sliding along one wall never takes it into another.
        /// </summary>
        private static readonly List<Vector3> Holds = new List<Vector3>(8);

        /// <summary>What the sweep met this step, and how fast it may still go into each, to come up to it.</summary>
        private static readonly Vector3[] MetNormals = new Vector3[SweepPasses];
        private static readonly float[] MetAllowed = new float[SweepPasses];
        private static int _metCount;

        /// <summary>
        /// This step's feet and the ground under them, and the height its feet will get up to in a jump, for
        /// <see cref="StandsTall"/>.
        /// </summary>
        private static Vector3 _feet;
        private static Vector3 _groundNormal = Vector3.up;
        private static float _stepAllowance;
        private static float _bodyHeight;
        private static float _climbTo = float.NegativeInfinity;

        /// <summary>
        /// What the body is getting down off, for the step under way: the caller's list, kept from step to step (see
        /// <see cref="KeepOut(Transform, Vector3, Quaternion, Vector3, float, float, float, LayerMask, float, Vector3, float, List{Collider}, out Vector3)"/>).
        /// Null when the caller keeps no such account. And of it, what the body is still in this step.
        /// </summary>
        private static List<Collider> _gettingOff;
        private static readonly List<Collider> StillOn = new List<Collider>(4);

        /// <summary>The highest top of what is on <see cref="_gettingOff"/>, as a world height; negative infinity for nothing on it.</summary>
        private static float _gettingOffTop = float.NegativeInfinity;

        /// <summary>The physics scene of the character this step is for: the level's, or an editor tool's preview scene.</summary>
        private static PhysicsScene _physics;

        private static BoxCollider _probe;

        /// <summary>
        /// What holds a body off as a wall does whatever layer it is on (see <see cref="AddSolid"/>), and the layers those
        /// are on, which the looks for what is in the way take in on top of the caller's.
        /// </summary>
        private static readonly HashSet<Collider> ExtraSolids = new HashSet<Collider>();
        private static int _extraLayers;

        /// <summary>The caller's own solid layers this step: what is on them is in the way; what is on the others only if registered.</summary>
        private static int _ownSolid = ~0;

        /// <summary>A static outlives Play mode when domain reload is off; the probe itself does not, and is made again.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _probe = null;
            ExtraSolids.Clear();
            _extraLayers = 0;
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether anything has been measured.</summary>
        public bool HasShape => slices != null && slices.Length > 0;

        /// <summary>
        /// The collider penetration is measured with. Physics.ComputePenetration only measures with a collider that is
        /// switched on, and one on the character would be in the way of other characters' and the camera's casts, so
        /// this one is kept far below the level, where nothing meets it; the poses it is measured at are handed in.
        /// </summary>
        private static BoxCollider Probe
        {
            get
            {
                if (_probe != null) return _probe;

                GameObject __probeObject;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    // In edit mode (an editor tool trying it out) it must not end up in the open scene.
                    __probeObject = UnityEditor.EditorUtility.CreateGameObjectWithHideFlags("Character Body Hull Probe", HideFlags.HideAndDontSave);
                }
                else
#endif
                {
                    __probeObject = new GameObject("Character Body Hull Probe") { hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable };
                    Object.DontDestroyOnLoad(__probeObject);
                }

                __probeObject.transform.position = ProbeParking;
                _probe = __probeObject.AddComponent<BoxCollider>();
                return _probe;
            }
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Has <paramref name="__body"/> hold every character's body off as a wall does, whatever layer it is on, though
        /// that layer is not one the character's body is kept out of: a body that moves about the level and should not be
        /// walked into (a pogo's, while it is alive). Nothing else on its layer does. Taken off with <see cref="RemoveSolid"/>.
        /// </summary>
        public static void AddSolid(Collider __body)
        {
            if (__body == null || !ExtraSolids.Add(__body)) return;

            _extraLayers |= 1 << __body.gameObject.layer;
        }

        /// <summary>Undoes <see cref="AddSolid"/>.</summary>
        public static void RemoveSolid(Collider __body)
        {
            if (__body == null || !ExtraSolids.Remove(__body)) return;

            // The layers of what is left.
            _extraLayers = 0;
            foreach (Collider __solid in ExtraSolids)
            {
                if (__solid != null) _extraLayers |= 1 << __solid.gameObject.layer;
            }
        }

        /// <summary>
        /// <paramref name="__velocity"/> with whatever part of it would take the body into something solid over the next
        /// <paramref name="__deltaTime"/> seconds taken out, which leaves it sliding along a wall's side, and stopped when
        /// caught between two; and for a body already in something, a push back out the shortest way, level with the
        /// ground. Up and down it is left as it is. Unchanged with nothing measured, or nothing solid within reach.
        /// </summary>
        /// <param name="__self">The character: nothing that is part of it gets in its way, and what does is looked for in its
        /// scene's physics.</param>
        /// <param name="__position">The character's feet, where it is at the start of this step.</param>
        /// <param name="__rotation">The way it faces this step. Only its turn about the vertical is used.</param>
        /// <param name="__size">The character's size, as a multiple of the size it was measured at.</param>
        /// <param name="__gap">Room kept between the body and what stops it, in metres.</param>
        /// <param name="__solid">The layers of what stops it.</param>
        /// <param name="__maxStableSlope">The steepest slope it can stand on, in degrees: anything flatter is ground.</param>
        public Vector3 KeepOut(Transform __self, Vector3 __position, Quaternion __rotation, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope)
        {
            return KeepOut(__self, __position, __rotation, __velocity, __deltaTime, __size, __gap, __solid, __maxStableSlope, out _);
        }

        /// <summary>
        /// As <see cref="KeepOut(Transform, Vector3, Quaternion, Vector3, float, float, float, LayerMask, float)"/>, and what
        /// the body is up against this step: the way out of the first thing it was held out of or stopped by, level with the
        /// ground and of length 1; zero for nothing.
        /// </summary>
        public Vector3 KeepOut(Transform __self, Vector3 __position, Quaternion __rotation, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope, out Vector3 __against)
        {
            return KeepOut(__self, __position, __rotation, __velocity, __deltaTime, __size, __gap, __solid, __maxStableSlope,
                Vector3.up, out __against);
        }

        /// <summary>
        /// As <see cref="KeepOut(Transform, Vector3, Quaternion, Vector3, float, float, float, LayerMask, float, out Vector3)"/>,
        /// for a character standing on ground that faces <paramref name="__groundNormal"/> (up when it is in the air): what
        /// stands no taller than that ground, carried on along its slope, is not a wall (see the class remarks).
        /// </summary>
        public Vector3 KeepOut(Transform __self, Vector3 __position, Quaternion __rotation, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope, Vector3 __groundNormal, out Vector3 __against)
        {
            return KeepOut(__self, __position, __rotation, __velocity, __deltaTime, __size, __gap, __solid, __maxStableSlope,
                __groundNormal, float.NegativeInfinity, out __against);
        }

        /// <summary>
        /// As <see cref="KeepOut(Transform, Vector3, Quaternion, Vector3, float, float, float, LayerMask, float, Vector3, out Vector3)"/>,
        /// for a character whose feet will get up to <paramref name="__climbTo"/> in a jump under way: what stands no higher
        /// than that where it is met is what the jump is taking it up onto, and not a wall (see the class remarks).
        /// </summary>
        /// <param name="__climbTo">How high its feet will get, as a world height; negative infinity on the ground, falling,
        /// or knocked about.</param>
        public Vector3 KeepOut(Transform __self, Vector3 __position, Quaternion __rotation, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope, Vector3 __groundNormal, float __climbTo,
            out Vector3 __against)
        {
            return KeepOut(__self, __position, __rotation, __velocity, __deltaTime, __size, __gap, __solid, __maxStableSlope,
                __groundNormal, __climbTo, null, out __against);
        }

        /// <summary>
        /// As <see cref="KeepOut(Transform, Vector3, Quaternion, Vector3, float, float, float, LayerMask, float, Vector3, float, out Vector3)"/>,
        /// keeping account of what the body is getting down off: whatever only <paramref name="__climbTo"/> lets it over goes
        /// on <paramref name="__gettingOff"/>, and nothing on that list holds the body off or pushes it out until the body is
        /// clear of it, when it comes off the list. For a hop that comes down on top of a pipe or astride it: held to the
        /// rule on the ground again once it lands, its body is in the pipe, and without this it was pushed off it at once,
        /// a lurch of tens of metres in a frame or two, as soon as its feet were below the pipe's top. Meanwhile anything
        /// else no taller that it is in, the next pipe along that a turn there swings it into, it is kept from going
        /// further into but not pushed out of either; what it walks into still stops it.
        /// </summary>
        /// <param name="__gettingOff">The caller's own list, kept from step to step; null to keep no such account.</param>
        public Vector3 KeepOut(Transform __self, Vector3 __position, Quaternion __rotation, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope, Vector3 __groundNormal, float __climbTo,
            List<Collider> __gettingOff, out Vector3 __against)
        {
            __against = Vector3.zero;
            Holds.Clear();
            _metCount = 0;
            _feet = __position;
            _groundNormal = __groundNormal.y > 0.1f ? __groundNormal.normalized : Vector3.up;
            _stepAllowance = StepAllowance * __size;
            _bodyHeight = LocalBounds(__size, __gap).max.y;
            _climbTo = __climbTo;
            _gettingOff = __gettingOff;
            _gettingOffTop = float.NegativeInfinity;
            if (__gettingOff != null)
            {
                for (int __i = 0; __i < __gettingOff.Count; __i++)
                {
                    if (__gettingOff[__i] != null) _gettingOffTop = Mathf.Max(_gettingOffTop, __gettingOff[__i].bounds.max.y);
                }
            }

            __velocity = KeepOutOnce(__self, __position, __rotation, __velocity, __deltaTime, __size, __gap, __solid, __maxStableSlope);
            _gettingOff = null;

            if (Holds.Count > 0) __against = Holds[0];
            else if (_metCount > 0) __against = MetNormals[0];
            return __velocity;
        }

        private Vector3 KeepOutOnce(Transform __self, Vector3 __position, Quaternion __rotation, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope)
        {
            if (!HasShape || __deltaTime <= 0f || __size <= 0f) return __velocity;

            __solid = WithExtraSolids(__solid);
            UnityEngine.SceneManagement.Scene __scene = __self != null ? __self.gameObject.scene : default;
            _physics = __scene.IsValid() ? __scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
            Quaternion __yaw = Quaternion.Euler(0f, __rotation.eulerAngles.y, 0f);
            float __skin = Skin * __size;
            float __travel = Flat(__velocity).magnitude * __deltaTime + MaxPushOutSpeed * __size * __deltaTime;

            // Nothing solid anywhere near the whole body and where it could go this step: nothing to do. The usual case,
            // out in the open.
            Bounds __reach = LocalBounds(__size, __gap);
            __reach.Expand(new Vector3(2f * (__travel + __skin), 0f, 2f * (__travel + __skin)));
            if (!AnySolidIn(__self, __position + __yaw * __reach.center, __reach.extents, __yaw, __solid))
            {
                // Clear of everything, and so of whatever it was getting off.
                _gettingOff?.Clear();
                return __velocity;
            }

            Holds.Clear();
            __velocity = PushOut(__self, __position, __yaw, __velocity, __deltaTime, __size, __gap, __solid, __maxStableSlope);
            if (!HoldBack(ref __velocity)) return __velocity;
            return Sweep(__self, __position, __yaw, __velocity, __deltaTime, __size, __gap, __skin, __solid, __maxStableSlope);
        }

        /// <summary>
        /// Whether anything solid is in the room the body takes up, from <paramref name="__clearHeight"/> above its feet to
        /// its top, between where it stands and <paramref name="__ahead"/> past its farthest reach, the way
        /// <paramref name="__way"/> points: what a jump lifting its feet that high could not carry it over. Low things, a
        /// pipe on the ground, are not; a wall is.
        /// </summary>
        /// <param name="__position">The character's feet.</param>
        /// <param name="__way">The way it would go. Only its part along the ground is used.</param>
        /// <param name="__clearHeight">How high above its feet anything counts, in metres.</param>
        /// <param name="__ahead">How far past its farthest reach to look, in metres.</param>
        public bool AnySolidAbove(Transform __self, Vector3 __position, Vector3 __way, float __size, float __gap, float __clearHeight,
            float __ahead, LayerMask __solid)
        {
            if (!HasShape || __size <= 0f) return false;

            Bounds __body = LocalBounds(__size, __gap);
            float __top = __body.max.y;
            Vector3 __flat = Flat(__way);
            if (__clearHeight >= __top || __flat.sqrMagnitude < 0.0001f) return false;

            __flat.Normalize();
            float __reach = Mathf.Max(Mathf.Max(-__body.min.x, __body.max.x), Mathf.Max(-__body.min.z, __body.max.z));
            float __length = __reach + Mathf.Max(0f, __ahead);
            var __half = new Vector3(__reach, (__top - __clearHeight) * 0.5f, __length * 0.5f);
            Vector3 __centre = __position + __flat * (__length * 0.5f) + Vector3.up * ((__top + __clearHeight) * 0.5f);

            UnityEngine.SceneManagement.Scene __scene = __self != null ? __self.gameObject.scene : default;
            _physics = __scene.IsValid() ? __scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
            return AnySolidIn(__self, __centre, __half, Quaternion.LookRotation(__flat), WithExtraSolids(__solid));
        }

        /// <summary>
        /// The farthest the body reaches out from the character's vertical axis, at any height, corner to corner of its
        /// boxes, in metres: how far off a wall it can be held, facing it at a slant.
        /// </summary>
        public float FarthestReach(float __size, float __gap)
        {
            float __farthest = 0f;
            for (int __i = 0; __i < slices.Length; __i++)
            {
                float __side = Mathf.Max(slices[__i].left, slices[__i].right) * __size + __gap;
                float __ahead = Mathf.Max(slices[__i].front, slices[__i].back) * __size + __gap;
                __farthest = Mathf.Max(__farthest, Mathf.Sqrt(__side * __side + __ahead * __ahead));
            }

            return __farthest;
        }

        /// <summary>Draws the boxes as wire boxes, for a character standing at <paramref name="__position"/>.</summary>
        public void DrawGizmos(Vector3 __position, Quaternion __rotation, float __size, float __gap)
        {
            if (!HasShape) return;

            Quaternion __yaw = Quaternion.Euler(0f, __rotation.eulerAngles.y, 0f);
            Matrix4x4 __before = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(__position, __yaw, Vector3.one);
            for (int __i = 0; __i < slices.Length; __i++)
            {
                if (!LocalBox(__i, __size, __gap, out Vector3 __centre, out Vector3 __half)) continue;
                Gizmos.DrawWireCube(__centre, __half * 2f);
            }

            Gizmos.matrix = __before;
        }

        /// <summary>For the Inspector: what was measured, in a line.</summary>
        public string Describe(float __capsuleRadius)
        {
            if (!HasShape) return "nothing measured: run Tools > Octopus Robot > Measure Body";

            float __side = 0f, __frontBack = 0f;
            for (int __i = 0; __i < slices.Length; __i++)
            {
                __side = Mathf.Max(__side, Mathf.Max(slices[__i].left, slices[__i].right));
                __frontBack = Mathf.Max(__frontBack, Mathf.Max(slices[__i].back, slices[__i].front));
            }

            return slices.Length + " slices, " + Metres(slices[0].bottom) + " to " + Metres(slices[slices.Length - 1].top) +
                   " up, out to " + Metres(__side) + " to the side and " + Metres(__frontBack) + " in front or behind, where the " +
                   "capsule reaches " + Metres(__capsuleRadius) + ".";
        }

        /// <summary>
        /// How far a box at this pose is into <paramref name="__other"/>, and the way out, the shortest: as the push out of a
        /// body is worked out, for whatever else measures against the level the same way (an arm, see CharacterArmGuard).
        /// False when it is not in it.
        /// </summary>
        internal static bool BoxPenetration(Vector3 __centre, Vector3 __half, Quaternion __turn, Collider __other,
            out Vector3 __direction, out float __distance)
        {
            BoxCollider __probe = Probe;
            __probe.size = __half * 2f;
            Transform __otherTransform = __other.transform;
            return Physics.ComputePenetration(__probe, __centre, __turn, __other, __otherTransform.position, __otherTransform.rotation,
                out __direction, out __distance);
        }

        /// <summary>Whether <paramref name="__collider"/> is the one penetration is measured with, which nothing is ever stopped by.</summary>
        internal static bool IsProbe(Collider __collider)
        {
            return __collider != null && __collider == _probe;
        }

        /// <summary>Removes the collider penetration is measured with: for an editor tool that tried this out in edit mode.</summary>
        public static void ReleaseProbe()
        {
            if (_probe == null) return;

            if (Application.isPlaying) Object.Destroy(_probe.gameObject);
            else Object.DestroyImmediate(_probe.gameObject);
            _probe = null;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Out of whatever the body is already in, the shortest way, level with the ground: as fast as that needs over this
        /// step, up to <see cref="MaxPushOutSpeed"/> times its size, in place of the part of the velocity going that way, if slower; but
        /// not when it is in things on opposite sides of it, squeezed between them, where pushing it out of one would only
        /// push it into the other. Every way out goes into <see cref="Holds"/>, for it to go no further into.
        /// </summary>
        private Vector3 PushOut(Transform __self, Vector3 __position, Quaternion __yaw, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, LayerMask __solid, float __maxStableSlope)
        {
            Pushes.Clear();
            StillOn.Clear();

            for (int __i = 0; __i < slices.Length; __i++)
            {
                if (!LocalBox(__i, __size, __gap, out Vector3 __local, out Vector3 __half)) continue;

                Vector3 __centre = __position + __yaw * __local;
                int __count = _physics.OverlapBox(__centre, __half, Overlaps, __yaw, __solid, QueryTriggerInteraction.Ignore);

                for (int __j = 0; __j < __count; __j++)
                {
                    Collider __other = Overlaps[__j];
                    if (!IsInTheWay(__other, __self)) continue;

                    // Getting off it: neither held off nor pushed out of it while the body is still in it. The same for what
                    // only the jump's height lets it into, which goes on the list as it does (see StandsTall).
                    bool __wasGettingOff = _gettingOff != null && _gettingOff.Contains(__other);
                    if (__wasGettingOff || !WayOut(__centre, __half, __yaw, __other, __maxStableSlope, out Vector3 __out, out float __needed))
                    {
                        if ((__wasGettingOff || (_gettingOff != null && _gettingOff.Contains(__other))) && !StillOn.Contains(__other)) StillOn.Add(__other);
                        continue;
                    }

                    // Getting off something, and in something else no taller: held, not pushed.
                    if (__other.bounds.max.y <= _gettingOffTop + _stepAllowance)
                    {
                        Holds.Add(__out);
                        continue;
                    }

                    Pushes.Add(__out * __needed);
                    Holds.Add(__out);
                }
            }

            // Clear of what it was getting off: off the list.
            if (_gettingOff != null)
            {
                for (int __i = _gettingOff.Count - 1; __i >= 0; __i--)
                {
                    if (!StillOn.Contains(_gettingOff[__i])) _gettingOff.RemoveAt(__i);
                }
            }

            if (Pushes.Count == 0) return __velocity;

            Vector3 __push = Vector3.zero;
            for (int __i = 0; __i < Pushes.Count; __i++)
            {
                Vector3 __out = Pushes[__i].normalized;
                for (int __j = 0; __j < __i; __j++)
                {
                    if (Vector3.Dot(__out, Pushes[__j].normalized) < OppositeSides) return __velocity;
                }

                // Only what the pushes so far do not already give.
                float __needed = Pushes[__i].magnitude;
                float __given = Vector3.Dot(__push, __out);
                if (__given < __needed) __push += __out * (__needed - __given);
            }

            float __pushLength = __push.magnitude;
            if (__pushLength < 0.0001f) return __velocity;

            Vector3 __way = __push / __pushLength;
            float __speed = Mathf.Min(__pushLength / __deltaTime, MaxPushOutSpeed * __size);
            float __along = Vector3.Dot(__velocity, __way);
            if (__along < __speed) __velocity += __way * (__speed - __along);
            return __velocity;
        }

        /// <summary>
        /// Cut back so that no box goes further into what it meets this step than up to it: the part of the velocity into
        /// it beyond that is taken out, which leaves the rest going along its side. Again for what the new way meets, a
        /// second wall at a corner; and where going along one would take it back into one met before, or into something
        /// it is already up against (<see cref="Holds"/>), it is caught between them, and goes no further along the ground
        /// this step.
        /// </summary>
        private Vector3 Sweep(Transform __self, Vector3 __position, Quaternion __yaw, Vector3 __velocity, float __deltaTime,
            float __size, float __gap, float __skin, LayerMask __solid, float __maxStableSlope)
        {
            int __met = 0;

            for (int __pass = 0; __pass < SweepPasses; __pass++)
            {
                Vector3 __level = Flat(__velocity);
                float __speed = __level.magnitude;
                float __travel = __speed * __deltaTime;
                if (__travel < 0.001f) break;

                Vector3 __way = __level / __speed;
                float __nearest = float.MaxValue;
                Vector3 __normal = Vector3.zero;

                for (int __i = 0; __i < slices.Length; __i++)
                {
                    if (!LocalBox(__i, __size, __gap, out Vector3 __local, out Vector3 __half)) continue;

                    int __count = _physics.BoxCast(__position + __yaw * __local, __half, __way, Hits, __yaw, __travel + __skin,
                        __solid, QueryTriggerInteraction.Ignore);

                    for (int __j = 0; __j < __count; __j++)
                    {
                        RaycastHit __hit = Hits[__j];

                        // In it from the start: the push out deals with that. Getting off it: not in the way.
                        if (__hit.distance <= 0f) continue;
                        if (__hit.distance >= __nearest || !IsInTheWay(__hit.collider, __self)) continue;
                        if (_gettingOff != null && _gettingOff.Contains(__hit.collider)) continue;
                        if (IsGround(__hit.normal, __maxStableSlope)) continue;
                        if (!StandsTall(__hit.collider, __hit.point - Flat(__hit.normal).normalized * TopLookIn)) continue;

                        __nearest = __hit.distance;
                        __normal = __hit.normal;
                    }
                }

                if (__nearest == float.MaxValue) break;

                Vector3 __out = Flat(__normal);
                if (__out.sqrMagnitude < 0.0001f) break;
                __out.Normalize();

                float __into = -Vector3.Dot(__level, __out);
                if (__into <= 0f) break;

                // As far as up to it this step, and no further.
                float __room = __nearest * -Vector3.Dot(__way, __out);
                float __allowed = Mathf.Max(0f, __room - __skin) / __deltaTime;
                if (__into <= __allowed) break;

                __velocity += __out * (__into - __allowed);

                // A little grip on what it is pushed into, so that pushing straight at a curved wall, or at one a box meets
                // corner first, does not slide it along the wall; pushed at a slant, it still slides.
                Vector3 __leftLevel = Flat(__velocity);
                Vector3 __slide = __leftLevel - __out * Vector3.Dot(__leftLevel, __out);
                float __slideSpeed = __slide.magnitude;
                if (__slideSpeed > 0.0001f)
                {
                    __velocity -= __slide / __slideSpeed * Mathf.Min(__slideSpeed, WallGrip * (__into - __allowed));
                }

                // Along this one, but back into something it is up against, or further into one met before than up to
                // it: caught between them.
                if (!HoldBack(ref __velocity)) return __velocity;
                Vector3 __along = Flat(__velocity);
                for (int __j = 0; __j < __met; __j++)
                {
                    if (-Vector3.Dot(__along, MetNormals[__j]) <= MetAllowed[__j] + 0.01f) continue;

                    __velocity.x = 0f;
                    __velocity.z = 0f;
                    return __velocity;
                }

                MetNormals[__met] = __out;
                MetAllowed[__met] = __allowed;
                __met++;
                _metCount = __met;
            }

            return __velocity;
        }

        /// <summary>
        /// Nothing further into anything in <see cref="Holds"/>: whatever part of the velocity along the ground goes into
        /// one is taken out. Where that would take it back into another, it is caught between them: it is stopped along the
        /// ground, and false is returned.
        /// </summary>
        private static bool HoldBack(ref Vector3 __velocity)
        {
            if (Holds.Count == 0) return true;

            for (int __i = 0; __i < Holds.Count; __i++)
            {
                float __into = -Vector3.Dot(Flat(__velocity), Holds[__i]);
                if (__into > 0f) __velocity += Holds[__i] * __into;
            }

            Vector3 __level = Flat(__velocity);
            for (int __i = 0; __i < Holds.Count; __i++)
            {
                if (-Vector3.Dot(__level, Holds[__i]) <= 0.01f) continue;

                __velocity.x = 0f;
                __velocity.z = 0f;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Whether a box at this pose is in <paramref name="__other"/> other than sitting on ground, and if so the way out,
        /// level and of length 1, and how far along it the box has to go to be out.
        /// </summary>
        private static bool WayOut(Vector3 __centre, Vector3 __half, Quaternion __yaw, Collider __other, float __maxStableSlope,
            out Vector3 __out, out float __needed)
        {
            __out = Vector3.zero;
            __needed = 0f;

            BoxCollider __probe = Probe;
            __probe.size = __half * 2f;
            Transform __otherTransform = __other.transform;
            if (!Physics.ComputePenetration(__probe, __centre, __yaw, __other, __otherTransform.position, __otherTransform.rotation,
                    out Vector3 __direction, out float __distance)) return false;

            // Sat on something it could stand on: ground, the capsule's business.
            if (IsGround(__direction, __maxStableSlope)) return false;

            Vector3 __level = Flat(__direction);
            float __levelLength = __level.magnitude;
            if (__levelLength < 0.01f) return false;

            // Level with the ground, as far as it takes to get out along the way out.
            __out = __level / __levelLength;
            __needed = __distance / __levelLength;

            // Where the box is in it: in from the box's side that faces it, half as deep as the box is in.
            Vector3 __right = __yaw * Vector3.right;
            Vector3 __forward = __yaw * Vector3.forward;
            float __reach = Mathf.Abs(Vector3.Dot(__right, __out)) * __half.x + Mathf.Abs(Vector3.Dot(__forward, __out)) * __half.z;
            Vector3 __spot = __centre - __out * (__reach - __needed * 0.5f);
            return StandsTall(__other, __spot);
        }

        /// <summary>
        /// Whether <paramref name="__other"/>, at <paramref name="__spot"/>, stands taller than the ground the character
        /// stands on would be there, carried on along its slope, plus <see cref="StepAllowance"/>, and taller than a jump
        /// under way gets its feet (<see cref="_climbTo"/>): a wall. Not if its top there is found at or below that:
        /// ground the capsule rides up onto, or what the jump takes it up onto. Where neither is found (no top to it at
        /// all), it is taken for a wall. Nor if all of it is that low, wherever it is met: a pipe lying on the ground,
        /// met on its round side or with the body already over it, where the spot looked at can miss its top.
        /// <para>
        /// What only the jump's height lets it over, with what it is getting off being kept account of (see
        /// <see cref="_gettingOff"/>), goes on that list.
        /// </para>
        /// </summary>
        private static bool StandsTall(Collider __other, Vector3 __spot)
        {
            Vector3 __across = Flat(__spot - _feet);
            float __rise = -(_groundNormal.x * __across.x + _groundNormal.z * __across.z) / _groundNormal.y;
            float __onGround = _feet.y + Mathf.Max(0f, __rise) + _stepAllowance;
            float __allowed = Mathf.Max(__onGround, _climbTo);
            float __look = Mathf.Max(_bodyHeight, 1f);

            float __highest = __other.bounds.max.y;
            if (__highest <= __allowed)
            {
                if (__highest > __onGround && _gettingOff != null && !_gettingOff.Contains(__other)) _gettingOff.Add(__other);
                return false;
            }

            // Anything of it from the body's height above that down to the allowed height: it stands taller.
            var __down = new Ray(new Vector3(__spot.x, __allowed + __look, __spot.z), Vector3.down);
            if (__other.Raycast(__down, out _, __look)) return true;

            // Its top at or below the allowed height, facing up: low enough to be ground.
            var __belowAllowed = new Ray(new Vector3(__spot.x, __allowed, __spot.z), Vector3.down);
            float __depth = __allowed - _feet.y + __look;
            return !(__other.Raycast(__belowAllowed, out RaycastHit __top, __depth) && __top.normal.y > 0.5f);
        }

        /// <summary>Whether anything solid that is not part of the character is in this box.</summary>
        private static bool AnySolidIn(Transform __self, Vector3 __centre, Vector3 __half, Quaternion __yaw, LayerMask __solid)
        {
            int __count = _physics.OverlapBox(__centre, __half, Overlaps, __yaw, __solid, QueryTriggerInteraction.Ignore);
            for (int __i = 0; __i < __count; __i++)
            {
                if (IsInTheWay(Overlaps[__i], __self)) return true;
            }

            return false;
        }

        /// <summary>Slice <paramref name="__index"/> as a box in the character's own space: its middle and half its size.</summary>
        private bool LocalBox(int __index, float __size, float __gap, out Vector3 __centre, out Vector3 __half)
        {
            Slice __slice = slices[__index];
            float __width = __slice.left + __slice.right;
            float __depth = __slice.back + __slice.front;
            float __height = __slice.top - __slice.bottom;

            if (__width <= 0f || __depth <= 0f || __height <= 0f)
            {
                __centre = __half = Vector3.zero;
                return false;
            }

            __centre = new Vector3((__slice.right - __slice.left) * 0.5f, (__slice.top + __slice.bottom) * 0.5f, (__slice.front - __slice.back) * 0.5f) * __size;
            __half = new Vector3(__width * 0.5f * __size + __gap, __height * 0.5f * __size, __depth * 0.5f * __size + __gap);
            return true;
        }

        /// <summary>All the boxes together, in the character's own space.</summary>
        private Bounds LocalBounds(float __size, float __gap)
        {
            var __bounds = new Bounds();
            bool __first = true;
            for (int __i = 0; __i < slices.Length; __i++)
            {
                if (!LocalBox(__i, __size, __gap, out Vector3 __centre, out Vector3 __half)) continue;

                var __box = new Bounds(__centre, __half * 2f);
                if (__first) __bounds = __box;
                else __bounds.Encapsulate(__box);
                __first = false;
            }

            return __bounds;
        }

        /// <summary>
        /// The layers to look on for what is in the way: the caller's, and those of what is registered as solid
        /// (<see cref="AddSolid"/>). The caller's are kept for <see cref="IsInTheWay"/>, which lets nothing else on the
        /// others through.
        /// </summary>
        private static LayerMask WithExtraSolids(LayerMask __solid)
        {
            _ownSolid = __solid.value;
            return __solid.value | _extraLayers;
        }

        /// <summary>
        /// Whether <paramref name="__other"/> stops the body: not a trigger, not the probe, not part of the character, and on
        /// one of the caller's solid layers or registered as solid (<see cref="AddSolid"/>).
        /// </summary>
        private static bool IsInTheWay(Collider __other, Transform __self)
        {
            if (__other == null || __other.isTrigger || __other == _probe || (__self != null && __other.transform.IsChildOf(__self))) return false;

            return (_ownSolid & (1 << __other.gameObject.layer)) != 0 || ExtraSolids.Contains(__other);
        }

        private static bool IsGround(Vector3 __normal, float __maxStableSlope)
        {
            return Vector3.Angle(__normal, Vector3.up) <= __maxStableSlope;
        }

        private static Vector3 Flat(Vector3 __vector)
        {
            __vector.y = 0f;
            return __vector;
        }

        private static string Metres(float __value)
        {
            return __value.ToString("0.0", CultureInfo.InvariantCulture) + " m";
        }

        #endregion
    }
}
