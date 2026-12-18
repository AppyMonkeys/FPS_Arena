using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Whatever is steering a robot this frame: a pilot sitting in it, or an NPC brain. The robot's body does not
    /// know which. It asks this for a stick, a punch button and a jump button, and moves, punches and jumps the
    /// same way for either.
    /// </summary>
    public interface IRobotInputSource
    {
        #region [ ===== Members ===== ]

        /// <summary>The stick, each axis from -1 to 1: x is right, y is forward.</summary>
        Vector2 Move { get; }

        /// <summary>True for as long as the punch button is down.</summary>
        bool PunchHeld { get; }

        /// <summary>True once for each press of the jump button, and false again until the next one.</summary>
        bool ConsumeJumpPressed();

        /// <summary>
        /// What "forward" on the stick is measured against: the camera, for a player. Null means the world's own
        /// axes, which is what an NPC steers by.
        /// </summary>
        Transform InputSpace { get; }

        #endregion
    }

    /// <summary>
    /// An optional extra for an input source that wants the robot to face something while it stands still, as an
    /// NPC does when it squares up to the player. Without it a robot turns the way it is moving.
    /// </summary>
    public interface IRobotFacingSource
    {
        #region [ ===== Members ===== ]

        /// <summary>The direction to face, in world space. Zero means no preference: face the movement.</summary>
        Vector3 FaceDirection { get; }

        #endregion
    }

    /// <summary>
    /// An optional extra for an input source with a power button, held with the punch button for a power move: the
    /// hammer's power slam, for a player (L1 with R2). Without it a robot has no power moves.
    /// </summary>
    public interface IRobotPowerSource
    {
        #region [ ===== Members ===== ]

        /// <summary>True for as long as the power button is down.</summary>
        bool PowerHeld { get; }

        #endregion
    }

    /// <summary>
    /// An optional extra for an input source with an aim button: held, the robot takes aim with its hammer, and the
    /// punch button throws it (L2, then R2, for a player); with the hammer settings' Zoom In To Aim off, a press of it
    /// throws at once (OctoRobotHammerThrow). Without it a robot never throws its hammer.
    /// </summary>
    public interface IRobotAimSource
    {
        #region [ ===== Members ===== ]

        /// <summary>True for as long as the aim button is down.</summary>
        bool AimHeld { get; }

        #endregion
    }

    /// <summary>
    /// An optional extra for an input source with a glide button: held, a robot with a jetpack glides on it (Circle for a
    /// player, see OctoRobotJetpack). Without it a robot never glides.
    /// </summary>
    public interface IRobotGlideSource
    {
        #region [ ===== Members ===== ]

        /// <summary>True for as long as the glide button is down.</summary>
        bool GlideHeld { get; }

        #endregion
    }

    /// <summary>
    /// An optional extra for an input source with a dash button: a press dashes the robot the way the stick points, or
    /// the way it faces (Square for a player, the octopus's Dash; see OctoRobotMotor.TryDash). Without it a robot never
    /// dashes.
    /// </summary>
    public interface IRobotDashSource
    {
        #region [ ===== Members ===== ]

        /// <summary>True once for each press of the dash button, and false again until the next one.</summary>
        bool ConsumeDashPressed();

        #endregion
    }
}
