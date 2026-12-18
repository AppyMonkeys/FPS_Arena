namespace Octo.Robot
{
    /// <summary>
    /// Something a robot's dash knocks back as it runs into it (see OctoRobotCombat): a robot of the other side, or a
    /// pogo. Unhurt: a bump, not a blow. Looked for on the colliders in front of the dashing robot and on their parents.
    /// </summary>
    public interface IRobotRammable
    {
        #region [ ===== Members ===== ]

        /// <summary>
        /// A robot's dash has run into it. <paramref name="__info"/> is laid out as for a punch: the robot, where they met,
        /// the way it is knocked, and how far, as a multiple of how far a punch knocks it.
        /// </summary>
        /// <returns>
        /// False when it was not knocked back (it is on the dasher's side, or cannot be knocked about just now).
        /// </returns>
        bool ReceiveRobotRam(in RobotPunchInfo __info);

        #endregion
    }
}
