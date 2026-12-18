using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Scenery soft enough for a robot's arms to go through, such as seaweed. Nothing under the object carrying this bends
    /// a robot's arms (see <see cref="CharacterArmGuard"/>) or its back (see <see cref="CharacterLeanGuard"/>): they swing
    /// through it as animated, instead of being drawn bent round its colliders, and a punch into it does not stop on it
    /// as on a wall. Put it on a piece, or on the object holding a group of them.
    /// <para>
    /// Only how a robot is drawn changes. The colliders are still there for everything else, the robot's own body and
    /// feet included, as before.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [TypeInfoBox("A robot's arms and back go through everything under this object, as through seaweed, instead of " +
                 "bending round its colliders, and a punch into it does not stop on it. Only how the robot is drawn " +
                 "changes: the colliders are still solid for everything else, the robot's body and feet included.")]
    public sealed class OctoRobotSoftScenery : MonoBehaviour
    {
        #region [ ===== Static State ===== ]

        /// <summary>Whether each collider asked about so far is under one, so it is looked up once.</summary>
        private static readonly Dictionary<Collider, bool> Known = new Dictionary<Collider, bool>(256);

        /// <summary>A static outlives Play mode when domain reload is off; the colliders it knows do not.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Known.Clear();
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Whether <paramref name="__collider"/> is on an object carrying one, or under one.</summary>
        public static bool Holds(Collider __collider)
        {
            if (__collider == null) return false;
            if (Known.Count > 4096) Known.Clear();

            if (!Known.TryGetValue(__collider, out bool __soft))
            {
                __soft = __collider.GetComponentInParent<OctoRobotSoftScenery>(true) != null;
                Known[__collider] = __soft;
            }

            return __soft;
        }

        #endregion
    }
}
