using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// A character that can sit in a robot and drive it. The robot knows nothing about what kind of character
    /// that is: there is one small implementation of this per kind, living with that character's own code, and
    /// it is the only thing that has to be written to let a new character pilot a robot.
    /// </summary>
    public interface IRobotPilot
    {
        #region [ ===== Members ===== ]

        /// <summary>Where the character is. While it is seated, this is kept at the robot's feet.</summary>
        Transform PilotTransform { get; }

        /// <summary>What the robot reads its stick and buttons from once this character is seated.</summary>
        IRobotInputSource Input { get; }

        /// <summary>The robot this character is driving, or null while it is on its own feet.</summary>
        OctoRobot Robot { get; }

        /// <summary>Whether the character could sit down right now: alive, standing on something, not already seated.</summary>
        bool CanBoard { get; }

        /// <summary>
        /// Whether enemies may go for this character at the moment. False while it is hidden or waiting to
        /// respawn, which is what makes an NPC robot lose interest.
        /// </summary>
        bool IsTargetable { get; }

        /// <summary>True once after the board button was pressed, and false again until the next press.</summary>
        bool ConsumeBoardRequest();

        /// <summary>
        /// Sits the character in <paramref name="__robot"/> at <paramref name="__seatAnchor"/> and takes it out of
        /// play in whatever way that character supports.
        /// </summary>
        /// <returns>False, with nothing changed, when the character cannot sit down after all.</returns>
        bool TrySeat(OctoRobot __robot, Transform __seatAnchor);

        /// <summary>Puts the character back on its own feet at the given spot.</summary>
        void Unseat(Vector3 __exitPosition, Quaternion __exitRotation);

        /// <summary>The robot this character is driving has just been put back at its start.</summary>
        void OnRobotRespawned(OctoRobot __robot);

        #endregion
    }
}
