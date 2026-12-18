using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// An upright box no robot can enter, while everything else goes through it as if it were not there: the
    /// octopus, the crabs, the camera, and every sight line. Placed across the arena's exit door, so that the
    /// octopus has to leave its robot to reach the level's exit portal, and the NPC robots stay in the arena.
    /// <para>
    /// It is not a collider. The player's robot is on the player layer (7) and the NPC robots on the NPC layer
    /// (11), and in the lab's collision matrix the only layer the octopus passes through is its own, which the
    /// player's robot passes through too. So the robots' motor keeps them out instead (see
    /// <see cref="OctoRobotMotor"/>): each step, whatever part of a robot's velocity would carry its capsule into
    /// a fence is taken out, and it slides along the side as it would along a wall.
    /// </para>
    /// </summary>
    [TypeInfoBox("No robot can get into this box; the octopus, the crabs and the camera go through it as if it " +
                 "were not there. It is not a collider: the robots' motor keeps them out. The orange box in the " +
                 "Scene view shows it. It turns with this object about the vertical only.")]
    public class OctoRobotFence : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Fence")]
        [Tooltip("Size of the box, in metres, along this object's own right, up and forward, centred on it.")]
        private Vector3 _size = new Vector3(120f, 200f, 300f);

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>
        /// The fastest a robot already inside a fence is pushed back out, in metres per second. One only ever is
        /// by a hair, from the step it touched the side; this keeps one put down deep inside from being flung.
        /// </summary>
        private const float MaxPushOutSpeed = 60f;

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly List<OctoRobotFence> Fences = new List<OctoRobotFence>();

        /// <summary>A static list outlives Play mode when domain reload is off, so it is emptied on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Fences.Clear();
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// <paramref name="__velocity"/> with whatever part of it would take a robot's capsule into a fence over the
        /// next <paramref name="__deltaTime"/> seconds taken out; for a capsule already in one, a push back out by
        /// the nearest side. Unchanged in a scene with no fence.
        /// </summary>
        /// <param name="__feet">The bottom of the robot's capsule.</param>
        /// <param name="__radius">The capsule's radius.</param>
        /// <param name="__height">The capsule's height.</param>
        public static Vector3 KeepOut(Vector3 __feet, float __radius, float __height, Vector3 __velocity, float __deltaTime)
        {
            if (__deltaTime <= 0f) return __velocity;

            for (int __i = 0; __i < Fences.Count; __i++)
            {
                __velocity = Fences[__i].Restrict(__feet, __radius, __height, __velocity, __deltaTime);
            }

            return __velocity;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void OnEnable()
        {
            if (!Fences.Contains(this)) Fences.Add(this);
        }

        private void OnDisable()
        {
            Fences.Remove(this);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The box's turn: about the vertical only, whatever else the object has.</summary>
        private Quaternion Yaw => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        private Vector3 Restrict(Vector3 __feet, float __radius, float __height, Vector3 __velocity, float __deltaTime)
        {
            Vector3 __centre = transform.position;
            Vector3 __half = _size * 0.5f;

            // Over the top of it or under the bottom of it, the robot is nowhere near.
            if (__feet.y > __centre.y + __half.y || __feet.y + __height < __centre.y - __half.y) return __velocity;

            // In the box's own directions, level with the ground, with the box grown by the capsule's radius so
            // that the capsule's middle line can be tested against it.
            Quaternion __yaw = Yaw;
            Quaternion __toLocal = Quaternion.Inverse(__yaw);
            Vector3 __at = __toLocal * (__feet - __centre);
            Vector3 __move = __toLocal * __velocity;
            Vector3 __next = __at + __move * __deltaTime;

            float __reachX = __half.x + __radius;
            float __reachZ = __half.z + __radius;

            bool __inNow = Mathf.Abs(__at.x) < __reachX && Mathf.Abs(__at.z) < __reachZ;
            bool __inNext = Mathf.Abs(__next.x) < __reachX && Mathf.Abs(__next.z) < __reachZ;
            if (!__inNow && !__inNext) return __velocity;

            if (__inNow)
            {
                // Already in: out by the nearest side, and nothing further in meanwhile.
                float __outX = __reachX - Mathf.Abs(__at.x);
                float __outZ = __reachZ - Mathf.Abs(__at.z);

                if (__outX <= __outZ)
                {
                    float __side = __at.x >= 0f ? 1f : -1f;
                    __move.x = __side * Mathf.Max(__move.x * __side, Mathf.Min(__outX / __deltaTime, MaxPushOutSpeed));
                }
                else
                {
                    float __side = __at.z >= 0f ? 1f : -1f;
                    __move.z = __side * Mathf.Max(__move.z * __side, Mathf.Min(__outZ / __deltaTime, MaxPushOutSpeed));
                }

                return __yaw * __move;
            }

            // Coming in this step: across each side it is still outside of, only as far as that side, which leaves
            // it sliding along it.
            if (Mathf.Abs(__at.x) >= __reachX)
            {
                float __side = __at.x > 0f ? 1f : -1f;
                __move.x = (__side * __reachX - __at.x) / __deltaTime;
            }

            if (Mathf.Abs(__at.z) >= __reachZ)
            {
                float __side = __at.z > 0f ? 1f : -1f;
                __move.z = (__side * __reachZ - __at.z) / __deltaTime;
            }

            return __yaw * __move;
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            Matrix4x4 __before = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Yaw, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, _size);
            Gizmos.matrix = __before;
        }

        #endregion
    }
}
