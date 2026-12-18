using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>The power-ups the player's robot can pick up in the level: it can have every one of them at once.</summary>
    public enum RobotPowerUp
    {
        /// <summary>The hammer in its right hand (<see cref="OctoRobotHammer"/>).</summary>
        Hammer,

        /// <summary>The jetpack on its back (<see cref="OctoRobotJetpack"/>).</summary>
        Jetpack
    }

    /// <summary>
    /// A power-up the player's robot can pick up in the level: a component on the robot, its model hidden until a pickup
    /// lying in the level (<see cref="OctoRobotPowerUpPickup"/>) gives it, then kept from then on, through the robot being
    /// destroyed and coming back.
    /// <para>
    /// The other levels' ability pickups go through the one ability slot (PlayerCustomAbilityHandler): one ability at a
    /// time, a new one replacing the last. Here each power-up is its own component, so the robot has every one it has
    /// picked up, one of each kind, all working together. A new power-up is a new <see cref="RobotPowerUp"/> value and a
    /// component deriving from this one; a pickup set to that value gives it.
    /// </para>
    /// </summary>
    public abstract class OctoRobotPowerUp : MonoBehaviour
    {
        #region [ ===== Private State ===== ]

        /// <summary>The power-ups on a robot, looked through by <see cref="Find"/>.</summary>
        private static readonly List<OctoRobotPowerUp> OnRobot = new List<OctoRobotPowerUp>(4);

        private OctoRobot _robot;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Which power-up this is.</summary>
        public abstract RobotPowerUp Kind { get; }

        /// <summary>Whether the robot has this power-up: from the moment it picks it up, on.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Has It")]
        public bool IsHeld { get; protected set; }

        /// <summary>The robot this power-up is on.</summary>
        public OctoRobot Robot => _robot != null ? _robot : _robot = GetComponent<OctoRobot>();

        /// <summary>Whether its parts are set up on the robot (its model and where it sits), so that it can be taken.</summary>
        protected abstract bool IsSetUp { get; }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Offers the robot this power-up, from one lying in the level: taken by the player's robot while it is being
        /// driven and has none yet. True when taken, so the one in the level goes; false leaves it there.
        /// </summary>
        public bool TryPickUp()
        {
            OctoRobot __robot = Robot;
            if (IsHeld || __robot == null || __robot.Team != RobotTeam.Player || __robot.State != RobotState.Active) return false;
            if (!IsSetUp) return false;

            Take();
            return true;
        }

        /// <summary>The power-up of the kind <paramref name="__kind"/> on <paramref name="__robot"/>, held or not; null when it has none.</summary>
        public static OctoRobotPowerUp Find(OctoRobot __robot, RobotPowerUp __kind)
        {
            if (__robot == null) return null;

            __robot.GetComponents(OnRobot);
            OctoRobotPowerUp __found = null;
            for (int __i = 0; __i < OnRobot.Count; __i++)
            {
                if (OnRobot[__i] == null || OnRobot[__i].Kind != __kind) continue;

                __found = OnRobot[__i];
                break;
            }

            OnRobot.Clear();
            return __found;
        }

        #endregion

        #region [ ===== Protected Methods ===== ]

        /// <summary>Gives the robot this power-up: sets <see cref="IsHeld"/>, shows its model and switches it on.</summary>
        protected abstract void Take();

        #endregion
    }
}
