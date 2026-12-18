using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// A pilot on its own feet that can cling to walls: so far the octopus. While it is high up a wall an NPC robot
    /// punches it rather than stomping on it (see OctoRobotNpcBrain), and the punch lands on the wall where the fist
    /// reaches it (see OctoRobotCombat): crushed if the fist comes down on it, shaken off the wall otherwise.
    /// </summary>
    public interface IRobotWallClinger
    {
        #region [ ===== Members ===== ]

        /// <summary>
        /// Whether it is on a wall this moment: holding on to something too steep for it to stand on, a ceiling
        /// included, rather than standing on the ground or in the air. <paramref name="__wallNormal"/> is the way
        /// out of that surface, and <paramref name="__onWall"/> where it is on it.
        /// </summary>
        bool TryGetWall(out Vector3 __wallNormal, out Vector3 __onWall);

        /// <summary>
        /// A robot's punch has come down on the wall it is on. <paramref name="__crushed"/>: the fist came down on
        /// it, and it loses all its health. Otherwise the blow shakes it off: it lets go, is thrown out at
        /// <paramref name="__shakeOffVelocity"/>, and cannot take hold of a wall again until it is down on the
        /// ground. False if nothing happened to it (it is no longer on a wall, say), so that nothing is played for it.
        /// </summary>
        bool ReceiveWallPunch(in RobotPunchInfo __info, bool __crushed, Vector3 __shakeOffVelocity);

        #endregion
    }
}
