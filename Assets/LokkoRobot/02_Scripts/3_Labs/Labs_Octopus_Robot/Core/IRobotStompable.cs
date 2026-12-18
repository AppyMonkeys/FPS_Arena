using UnityEngine;

namespace Octo.Robot
{
    /// <summary>Something a robot's stomping foot can crush: so far the octopus on its own feet.</summary>
    public interface IRobotStompable
    {
        #region [ ===== Members ===== ]

        /// <summary>
        /// A robot's foot has come down on it. <paramref name="__info"/> is laid out as for a punch: the robot,
        /// where the foot came down, and the way from the foot to it. False if it was not crushed (it is driving a
        /// robot, say), so that nothing is played for it.
        /// </summary>
        bool ReceiveRobotStomp(in RobotPunchInfo __info);

        /// <summary>
        /// A robot's foot has come down near it, not on it: it is thrown back, at <paramref name="__velocity"/>.
        /// False if it was not (it is driving a robot, say).
        /// </summary>
        bool ReceiveRobotStompBounce(in RobotPunchInfo __info, Vector3 __velocity);

        #endregion
    }
}
