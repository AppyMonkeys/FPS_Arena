using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Someone an NPC robot goes for who is as big as a robot without being one of these robots: the Coop Robot, in the
    /// coop robot level (see CoopAdapter.CoopRobotFighter). Goes on the same object as its <see cref="IRobotPilot"/>.
    /// <para>
    /// An NPC robot punches it rather than stomping on it, and stops for that where its fist meets the body. Its punch
    /// lands wherever the punch box reaches that body, whatever layers its colliders are on (see OctoRobotCombat). The
    /// body is taken as an upright capsule standing on <see cref="IRobotPilot.PilotTransform"/>, as wide as the drawn
    /// body reaches out and as tall as it stands.
    /// </para>
    /// </summary>
    public interface IRobotSizedTarget : IRobotPunchable
    {
        #region [ ===== Members ===== ]

        /// <summary>How far out from its middle its drawn body reaches, level with the ground, in metres.</summary>
        float BodyRadius { get; }

        /// <summary>How tall it stands from its feet, in metres.</summary>
        float BodyHeight { get; }

        /// <summary>Whether a punch would land on it this instant: false while it is still reeling from the last one.</summary>
        bool CanBePunched { get; }

        /// <summary>
        /// <paramref name="__velocity"/>, for a robot with its feet at <paramref name="__at"/> and turned
        /// <paramref name="__turn"/>, with whatever part of it would take that robot's drawn body into this one's over
        /// <paramref name="__deltaTime"/> seconds taken out; and for a robot already in it, a way back out.
        /// </summary>
        Vector3 KeepRobotOff(Vector3 __at, Quaternion __turn, Vector3 __velocity, float __deltaTime);

        #endregion
    }
}
