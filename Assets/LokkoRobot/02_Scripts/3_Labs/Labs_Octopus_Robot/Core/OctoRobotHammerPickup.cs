namespace Octo.Robot
{
    /// <summary>
    /// A hammer lying in the level for the player's robot to pick up (see <see cref="OctoRobotHammer"/>): the power-up
    /// pickup (<see cref="OctoRobotPowerUpPickup"/>) that always gives the hammer. The robot walks into it and has it;
    /// only the player's robot, while it is being driven, takes it, and only one that has none yet.
    /// </summary>
    public class OctoRobotHammerPickup : OctoRobotPowerUpPickup
    {
        #region [ ===== Properties ===== ]

        /// <summary>Always the hammer.</summary>
        public override RobotPowerUp Kind => RobotPowerUp.Hammer;

        protected override bool KindIsFixed => true;

        #endregion
    }
}
