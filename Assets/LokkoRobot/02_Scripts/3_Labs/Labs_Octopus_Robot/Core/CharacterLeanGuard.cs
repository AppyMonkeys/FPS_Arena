using System.Collections.Generic;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Keeps a character's upper body out of walls, pipes and the rest of the level's solid geometry by bending its back,
    /// as <see cref="CharacterArmGuard"/> bends its arms: after everything that poses the character has run for the frame,
    /// what is drawn from its waist up (its spine, chest, shoulders, neck and head, and whatever rides on them) is looked
    /// at against the level, and where any of it would be inside something solid, the back is bent away from it, up the
    /// spine, until it is out. A character reeling back against a wall leans on it rather than into it, and one that
    /// sways or turns about next to one sways clear of it. Where the character stands is not changed, nor its hips and
    /// legs: those are its character controller's to keep out of walls (see <see cref="CharacterBodyHull"/>).
    /// <para>
    /// The back is boxes in its bones' spaces, one round everything drawn on each bone from the spine up: for the robots,
    /// their punch shapes (Tools > Octopus Robot > Measure Punch Shapes). The bend is shared out up the spine (the spine,
    /// the chest and the upper chest, those the model has), as a real back bends, about the line along the wall, so the
    /// body tips straight away from it. Its arms ride along and are bent out of the wall afterwards, by their own guard.
    /// Nothing that is part of a robot bends it, nor soft scenery such as seaweed (see <see cref="OctoRobotSoftScenery"/>).
    /// Not tied to the robots otherwise: any humanoid with such boxes can carry one.
    /// </para>
    /// </summary>
    public sealed class CharacterLeanGuard
    {
        #region [ ===== Types ===== ]

        /// <summary>What the back was up against this frame.</summary>
        public struct Contact
        {
            /// <summary>Whether the back was bent away from something solid this frame.</summary>
            public bool held;

            /// <summary>Where the back is against it: the point of the box that was deepest in, on its surface.</summary>
            public Vector3 point;

            /// <summary>The way out of what the back is against, level with the ground, of length 1.</summary>
            public Vector3 normal;

            /// <summary>How far the back was bent away from it this frame, in degrees.</summary>
            public float degrees;
        }

        /// <summary>A box in a bone's space, round everything drawn on the bone: its middle and half its size, before the bone's scale.</summary>
        private struct BackBox
        {
            public Transform bone;
            public Vector3 centre;
            public Vector3 half;

            /// <summary>For each bone the bend goes on, whether it carries this box: the bone itself or one below it.</summary>
            public bool[] carriedBy;
        }

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How near a box is let come to a face on top of the gap asked for, in metres for a character at size 1.</summary>
        private const float Skin = 0.02f;

        /// <summary>A box less than this far in, in metres for a character at size 1, is out.</summary>
        private const float LeastDepth = 0.01f;

        /// <summary>How many times the back is bent and looked at again, at most, for a corner or a box the first bend left in.</summary>
        private const int Passes = 3;

        /// <summary>The most the back is ever bent off a wall in a frame, in degrees: past that it would fold double.</summary>
        private const float MostBend = 60f;

        /// <summary>How much further than the lever says a bend goes, so the boxes come out with the next pass to spare.</summary>
        private const float Overshoot = 1.05f;

        /// <summary>
        /// A way out that points up or down more steeply than this (the size of its upward part) is a floor or a ceiling, not
        /// a wall: the back is not bent for it.
        /// </summary>
        private const float FloorOrCeiling = 0.7f;

        /// <summary>
        /// A way out that points further away from the character's own vertical axis than this (as a share of how far off the
        /// axis the box is) is through the far side of something thin: the back is never bent through a wall.
        /// </summary>
        private const float ThroughTheWall = 0.25f;

        /// <summary>
        /// The bones the bend goes on, from the waist up, and the share of it each takes. A bone the model does not have is
        /// left out and the others share its part.
        /// </summary>
        private static readonly HumanBodyBones[] BendBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
        private static readonly float[] BendShares = { 0.4f, 0.35f, 0.25f };

        /// <summary>The bones whose drawn parts are the back: everything from the spine up but the arms.</summary>
        private static readonly HumanBodyBones[] BackBones =
        {
            HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.Jaw, HumanBodyBones.LeftEye, HumanBodyBones.RightEye,
        };

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly Collider[] Overlaps = new Collider[16];
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>The physics scene of the character being looked at: the level's, or an editor tool's preview scene.</summary>
        private static PhysicsScene _physics;

        #endregion

        #region [ ===== Private State ===== ]

        private readonly Transform[] _bendBones;
        private readonly float[] _bendShares;
        private readonly BackBox[] _boxes;

        // As the last bend left the bones: a back still turned exactly so has not been posed again since.
        private bool _bent;
        private readonly Quaternion[] _bentRotations;

        private Contact _contact;

        #endregion

        #region [ ===== Construction ===== ]

        /// <summary>
        /// The back of a humanoid <paramref name="__animator"/>, made of the parts in <paramref name="__parts"/> on its bones
        /// from the spine up, the arms left out. Nothing to look after for a model without a spine, or nothing drawn on it.
        /// </summary>
        public CharacterLeanGuard(Animator __animator, IReadOnlyList<OctoRobotBodyPart> __parts)
        {
            var __bones = new List<Transform>(BendBones.Length);
            var __shares = new List<float>(BendBones.Length);
            var __boxes = new List<BackBox>(BackBones.Length);

            if (__animator != null && __animator.isHuman && __parts != null)
            {
                float __total = 0f;
                for (int __i = 0; __i < BendBones.Length; __i++)
                {
                    Transform __bone = __animator.GetBoneTransform(BendBones[__i]);
                    if (__bone == null) continue;

                    __bones.Add(__bone);
                    __shares.Add(BendShares[__i]);
                    __total += BendShares[__i];
                }

                for (int __i = 0; __i < __shares.Count; __i++) __shares[__i] /= __total;

                for (int __i = 0; __i < BackBones.Length && __bones.Count > 0; __i++)
                {
                    Transform __bone = __animator.GetBoneTransform(BackBones[__i]);
                    if (__bone == null || !BoxOf(__parts, BackBones[__i], out Vector3 __centre, out Vector3 __half)) continue;

                    var __carriedBy = new bool[__bones.Count];
                    bool __carried = false;
                    for (int __b = 0; __b < __bones.Count; __b++)
                    {
                        __carriedBy[__b] = __bone == __bones[__b] || __bone.IsChildOf(__bones[__b]);
                        __carried |= __carriedBy[__b];
                    }

                    // Something drawn below the bend (on the hips) does not move with it.
                    if (!__carried) continue;

                    __boxes.Add(new BackBox { bone = __bone, centre = __centre, half = __half, carriedBy = __carriedBy });
                }
            }

            _bendBones = __bones.ToArray();
            _bendShares = __shares.ToArray();
            _boxes = __boxes.ToArray();
            _bentRotations = new Quaternion[_bendBones.Length];
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether it has a back to look after: a spine, and something drawn on it.</summary>
        public bool HasBack => _boxes.Length > 0;

        /// <summary>What the back was up against this frame.</summary>
        public Contact LastContact => _contact;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Bends the back out of anything solid, as the character is posed right now. Call once a frame, after everything
        /// that poses the character has run, and before its arms are bent (they ride on the back).
        /// </summary>
        /// <param name="__self">The character: nothing that is part of it bends its back.</param>
        /// <param name="__feet">Where the character stands: the bottom of its vertical axis.</param>
        /// <param name="__up">Its up.</param>
        /// <param name="__solid">The layers of what bends its back.</param>
        /// <param name="__gap">Room kept between the back and what it is against, in metres.</param>
        /// <param name="__size">The character's size, as a multiple of the size it was built at.</param>
        public void Solve(Transform __self, Vector3 __feet, Vector3 __up, LayerMask __solid, float __gap, float __size)
        {
            if (_boxes.Length == 0) return;

            // Not posed again since the last bend (its Animator did not update this frame): still out of the wall, and
            // bending it again would bend it twice.
            if (_bent && StillAsBent()) return;

            _bent = false;
            _contact = default;

            UnityEngine.SceneManagement.Scene __scene = __self != null ? __self.gameObject.scene : default;
            _physics = __scene.IsValid() ? __scene.GetPhysicsScene() : Physics.defaultPhysicsScene;

            float __grow = __gap + Skin * __size;
            float __least = LeastDepth * __size;

            // Nothing solid anywhere near the back: the usual case, out in the open.
            if (!AnySolidNear(__self, __solid, __grow)) return;

            // The ring wall of the robot building faces inward from inside it: its back faces count too.
            bool __backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                float __bentSoFar = 0f;
                for (int __pass = 0; __pass < Passes && __bentSoFar < MostBend; __pass++)
                {
                    if (!Deepest(__self, __feet, __up, __solid, __grow, out int __box, out Vector3 __out, out float __depth)) break;
                    if (__depth < __least) break;

                    // How far the box moves along the way out for each radian of bend: each bone that carries it tips it
                    // over by its share, times how high the box is above that bone.
                    Place(_boxes[__box], out Vector3 __centre, out _);
                    float __lever = 0f;
                    for (int __b = 0; __b < _bendBones.Length; __b++)
                    {
                        if (!_boxes[__box].carriedBy[__b]) continue;
                        __lever += _bendShares[__b] * Mathf.Max(0f, Vector3.Dot(__centre - _bendBones[__b].position, __up));
                    }

                    if (__lever < __least) break;

                    float __degrees = Mathf.Min(Mathf.Atan2(__depth, __lever) * Mathf.Rad2Deg * Overshoot, MostBend - __bentSoFar);
                    Bend(__up, __out, __degrees);
                    __bentSoFar += __degrees;

                    _contact = new Contact
                    {
                        held = true,
                        point = SurfacePoint(__self, __solid, _boxes[__box], __out),
                        normal = __out,
                        degrees = __bentSoFar,
                    };
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = __backfaces;
            }

            if (!_contact.held) return;

            _bent = true;
            for (int __b = 0; __b < _bendBones.Length; __b++) _bentRotations[__b] = _bendBones[__b].localRotation;
        }

        /// <summary>Forgets what the back was up against: for a character whose back is left as animated.</summary>
        public void Clear()
        {
            _contact = default;
            _bent = false;
        }

        /// <summary>For the Inspector: what the back is up against, in a line.</summary>
        public string Describe()
        {
            if (_boxes.Length == 0) return "no back measured";
            return _contact.held ? "bent " + _contact.degrees.ToString("0") + " degrees off a wall" : "free";
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The box round every part on <paramref name="__bone"/>, in its space: their hulls' reach along its three axes.</summary>
        private static bool BoxOf(IReadOnlyList<OctoRobotBodyPart> __parts, HumanBodyBones __bone, out Vector3 __centre, out Vector3 __half)
        {
            var __low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var __high = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool __any = false;

            for (int __i = 0; __i < __parts.Count; __i++)
            {
                OctoRobotBodyPart __part = __parts[__i];
                if (__part.bone != __bone || !OctoRobotHull.IsValid(__part)) continue;

                // The hull's first three directions are the bone's own axes.
                __low = Vector3.Min(__low, new Vector3(__part.lows[0], __part.lows[1], __part.lows[2]));
                __high = Vector3.Max(__high, new Vector3(__part.highs[0], __part.highs[1], __part.highs[2]));
                __any = true;
            }

            __centre = __any ? (__low + __high) * 0.5f : Vector3.zero;
            __half = __any ? (__high - __low) * 0.5f : Vector3.zero;
            return __any;
        }

        /// <summary>Whether the bend bones are still turned exactly as the last bend left them.</summary>
        private bool StillAsBent()
        {
            for (int __b = 0; __b < _bendBones.Length; __b++)
            {
                if (_bendBones[__b].localRotation != _bentRotations[__b]) return false;
            }

            return true;
        }

        /// <summary>
        /// Of every box, the one deepest in something solid, measured level with the ground, and the way out of it: level,
        /// of length 1, never through the far side of what it is in. False when none is in anything.
        /// </summary>
        private bool Deepest(Transform __self, Vector3 __feet, Vector3 __up, LayerMask __solid, float __grow, out int __box,
            out Vector3 __out, out float __depth)
        {
            __box = -1;
            __out = Vector3.zero;
            __depth = 0f;

            for (int __i = 0; __i < _boxes.Length; __i++)
            {
                Place(_boxes[__i], out Vector3 __centre, out Vector3 __half);
                Quaternion __turn = _boxes[__i].bone.rotation;
                Vector3 __grown = __half + new Vector3(__grow, __grow, __grow);

                // How far off the character's axis the box is, level: a way out further off it goes through the wall.
                Vector3 __offAxis = Vector3.ProjectOnPlane(__centre - __feet, __up);
                float __offLength = __offAxis.magnitude;

                int __count = _physics.OverlapBox(__centre, __grown, Overlaps, __turn, __solid, QueryTriggerInteraction.Ignore);
                for (int __j = 0; __j < __count; __j++)
                {
                    Collider __other = Overlaps[__j];
                    if (!CharacterArmGuard.Bends(__other, __self)) continue;
                    if (!CharacterBodyHull.BoxPenetration(__centre, __grown, __turn, __other, out Vector3 __way, out float __distance)) continue;
                    if (Mathf.Abs(Vector3.Dot(__way, __up)) > FloorOrCeiling) continue;

                    Vector3 __level = Vector3.ProjectOnPlane(__way, __up);
                    float __levelLength = __level.magnitude;
                    if (__levelLength < 0.01f) continue;

                    __level /= __levelLength;
                    if (__offLength > 0.01f && Vector3.Dot(__level, __offAxis) > ThroughTheWall * __offLength) continue;

                    // As far as it takes to get out going level along the way out.
                    float __needed = __distance / __levelLength;
                    if (__needed <= __depth) continue;

                    __box = __i;
                    __out = __level;
                    __depth = __needed;
                }
            }

            return __box >= 0;
        }

        /// <summary>
        /// Tips the back over by <paramref name="__degrees"/> along <paramref name="__out"/>, about the level line square to
        /// it, each bend bone its share, from the waist up.
        /// </summary>
        private void Bend(Vector3 __up, Vector3 __out, float __degrees)
        {
            Vector3 __axis = Vector3.Cross(__up, __out);
            if (__axis.sqrMagnitude < 0.000001f) return;

            __axis.Normalize();
            for (int __b = 0; __b < _bendBones.Length; __b++)
            {
                Transform __bone = _bendBones[__b];
                __bone.rotation = Quaternion.AngleAxis(__degrees * _bendShares[__b], __axis) * __bone.rotation;
            }
        }

        /// <summary>Where a box is against what it was bent away from: straight back from its middle against the way out, on that face.</summary>
        private Vector3 SurfacePoint(Transform __self, LayerMask __solid, in BackBox __box, Vector3 __out)
        {
            Place(__box, out Vector3 __centre, out Vector3 __half);
            Quaternion __turn = __box.bone.rotation;
            Vector3 __local = Quaternion.Inverse(__turn) * __out;
            float __reach = Mathf.Abs(__local.x) * __half.x + Mathf.Abs(__local.y) * __half.y + Mathf.Abs(__local.z) * __half.z;

            int __count = _physics.Raycast(__centre, -__out, Hits, __reach * 3f, __solid, QueryTriggerInteraction.Ignore);
            float __nearest = float.MaxValue;
            Vector3 __point = __centre - __out * __reach;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = Hits[__i];
                if (__hit.distance >= __nearest || !CharacterArmGuard.Bends(__hit.collider, __self)) continue;

                __nearest = __hit.distance;
                __point = __hit.point;
            }

            return __point;
        }

        /// <summary>Whether anything solid is in or near the box round the whole back.</summary>
        private bool AnySolidNear(Transform __self, LayerMask __solid, float __grow)
        {
            var __bounds = new Bounds(_boxes[0].bone.position, Vector3.zero);
            for (int __i = 0; __i < _boxes.Length; __i++)
            {
                Place(_boxes[__i], out Vector3 __centre, out Vector3 __half);
                Quaternion __turn = _boxes[__i].bone.rotation;
                Vector3 __x = __turn * Vector3.right * __half.x;
                Vector3 __y = __turn * Vector3.up * __half.y;
                Vector3 __z = __turn * Vector3.forward * __half.z;
                var __extents = new Vector3(Mathf.Abs(__x.x) + Mathf.Abs(__y.x) + Mathf.Abs(__z.x),
                    Mathf.Abs(__x.y) + Mathf.Abs(__y.y) + Mathf.Abs(__z.y),
                    Mathf.Abs(__x.z) + Mathf.Abs(__y.z) + Mathf.Abs(__z.z));
                __bounds.Encapsulate(new Bounds(__centre, __extents * 2f));
            }

            __bounds.Expand(2f * __grow);

            int __count = _physics.OverlapBox(__bounds.center, __bounds.extents, Overlaps, Quaternion.identity, __solid, QueryTriggerInteraction.Ignore);
            for (int __i = 0; __i < __count; __i++)
            {
                if (CharacterArmGuard.Bends(Overlaps[__i], __self)) return true;
            }

            return false;
        }

        /// <summary>Where a box is in the world now: its middle, and half its size with its bone's scale.</summary>
        private static void Place(in BackBox __box, out Vector3 __centre, out Vector3 __half)
        {
            __centre = __box.bone.TransformPoint(__box.centre);
            Vector3 __scale = __box.bone.lossyScale;
            __half = new Vector3(Mathf.Abs(__box.half.x * __scale.x), Mathf.Abs(__box.half.y * __scale.y), Mathf.Abs(__box.half.z * __scale.z));
        }

        #endregion
    }
}
