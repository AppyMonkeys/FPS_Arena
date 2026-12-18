using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Something the blast at the end of an NPC robot's charge-up throws back (see OctoRobotChargeUp): so far the
    /// octopus on its own feet.
    /// </summary>
    public interface IRobotBlastable
    {
        #region [ ===== Members ===== ]

        /// <summary>
        /// The blast's rolling ring has reached it: it is thrown back at <paramref name="__velocity"/>, already weakened
        /// for how far it was from the robot. <paramref name="__info"/> is laid out as for a punch: the robot, where the
        /// ring met it, and the way from the robot to it. <paramref name="__closeness"/> is the share of the full throw
        /// it got, for anything else it plays: 1 right by the robot, down to the settings' Far Push at the danger
        /// circle's edge and beyond. False if it was not thrown (it is driving a robot, say).
        /// </summary>
        bool ReceiveRobotBlast(in RobotPunchInfo __info, Vector3 __velocity, float __closeness);

        #endregion
    }
}
