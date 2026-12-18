using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Something on a robot that its punches can land on beyond what the punch box finds by its solid colliders: the
    /// fish in this lab's water, say, which have none (see OctopusAdapter.OctoRobotFishPuncher). Found on the robot by
    /// its <see cref="OctoRobotCombat"/> and asked on every punch's hit frame, after the box has been looked through.
    /// A punch that lands here plays as one that landed on anything: the impact, the hit stop, the hit sound.
    /// </summary>
    public interface IRobotPunchReach
    {
        #region [ ===== Members ===== ]

        /// <summary>
        /// Lands the punch on whatever of its own <paramref name="__box"/> reaches. True when it landed on anything,
        /// with the point to show the impact at.
        /// </summary>
        bool LandPunch(in RobotPunchBox __box, out Vector3 __point);

        #endregion
    }

    /// <summary>
    /// A punch at its hit frame: the robot throwing it, the box it reaches (its middle, half its size, turned as the
    /// robot is), where the fist is, and the way it pushes, level and length 1.
    /// </summary>
    public readonly struct RobotPunchBox
    {
        #region [ ===== Fields ===== ]

        public readonly OctoRobot Attacker;
        public readonly Vector3 Centre;
        public readonly Vector3 HalfSize;
        public readonly Quaternion Rotation;
        public readonly Vector3 Fist;
        public readonly Vector3 Push;

        #endregion

        #region [ ===== Constructor ===== ]

        public RobotPunchBox(OctoRobot __attacker, Vector3 __centre, Vector3 __halfSize, Quaternion __rotation, Vector3 __fist, Vector3 __push)
        {
            Attacker = __attacker;
            Centre = __centre;
            HalfSize = __halfSize;
            Rotation = __rotation;
            Fist = __fist;
            Push = __push;
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Whether a ball at <paramref name="__point"/>, <paramref name="__radius"/> round, is in the box anywhere.</summary>
        public bool Reaches(Vector3 __point, float __radius)
        {
            Vector3 __local = Quaternion.Inverse(Rotation) * (__point - Centre);
            Vector3 __inside = new Vector3(
                Mathf.Clamp(__local.x, -HalfSize.x, HalfSize.x),
                Mathf.Clamp(__local.y, -HalfSize.y, HalfSize.y),
                Mathf.Clamp(__local.z, -HalfSize.z, HalfSize.z));
            return (__inside - __local).sqrMagnitude <= __radius * __radius;
        }

        /// <summary>How far round the box's middle it reaches at most: anything further than this plus its own size is out of it.</summary>
        public float Extent => HalfSize.magnitude;

        #endregion
    }
}
