namespace Octo.Robot
{
    /// <summary>
    /// Anything a robot's punch can land on: another robot, or a character on foot. Looked for on the collider
    /// the punch touches and on its parents.
    /// </summary>
    public interface IRobotPunchable
    {
        #region [ ===== Members ===== ]

        /// <summary>Takes a punch.</summary>
        /// <returns>
        /// False when the punch was ignored (the target is dead, still shrugging off the last one, or on the
        /// attacker's side), so the attacker plays no impact for it.
        /// </returns>
        bool ReceiveRobotPunch(in RobotPunchInfo __info);

        #endregion
    }
}
