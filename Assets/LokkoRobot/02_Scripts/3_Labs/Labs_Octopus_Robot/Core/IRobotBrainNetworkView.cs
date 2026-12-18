namespace Octo.Robot
{
    /// <summary>
    /// What an NPC robot's brain shows of itself, for the online co-op scene (NetworkSyncedOctoRobotNpc): whether it has
    /// noticed someone, and its vision cone on the other player's machine, where the robot is only shown (see
    /// <see cref="OctoRobot.IsNetworkFollower"/>) and the brain is switched off.
    /// </summary>
    public interface IRobotBrainNetworkView
    {
        /// <summary>Whether it has noticed someone: its vision cone has the alert look meanwhile.</summary>
        bool IsAlert { get; }

        /// <summary>The vision cone as the machine running the robot shows it: the alert look, and whether it shows at all.</summary>
        void SetNetworkCone(bool __alert, bool __visible);
    }
}
