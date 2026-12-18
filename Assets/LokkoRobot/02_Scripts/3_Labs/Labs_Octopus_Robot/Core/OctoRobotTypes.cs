using UnityEngine;

namespace Octo.Robot
{
    /// <summary>Which side a robot fights on. A punch never lands on a robot of the attacker's own team.</summary>
    public enum RobotTeam
    {
        Player,
        Npc
    }

    /// <summary>
    /// The button prompts the robots put on screen. Each one is its own prompt object in the scene. They all sit in
    /// the same spot, so only one shows at a time: of those wanted, the first in this list.
    /// </summary>
    public enum RobotPrompt
    {
        /// <summary>"Press Square to Enter Robot": standing on the seat of a parked robot.</summary>
        Enter,

        /// <summary>"Press Square to Exit Robot": driving a robot where the level lets its pilot out.</summary>
        Exit,

        /// <summary>"Press R2 to Punch": for a few seconds after a pilot has got into a robot.</summary>
        Punch
    }

    /// <summary>What a robot is doing. Owned by <see cref="OctoRobot"/>; everything else only reads it.</summary>
    public enum RobotState
    {
        /// <summary>Standing empty, with nothing driving it. Cannot be hurt.</summary>
        Parked,

        /// <summary>Being driven, by a pilot or by an NPC brain.</summary>
        Active,

        /// <summary>Just been punched: reeling, with its input locked until it recovers.</summary>
        Staggered,

        /// <summary>Playing its death. A robot that respawns goes on to <see cref="Respawning"/>; one that does not is removed.</summary>
        Dead,

        /// <summary>Back where it started, playing the respawn animation.</summary>
        Respawning
    }

    /// <summary>How a robot's punch on another robot went, for the effects that follow it.</summary>
    public enum RobotImpactKind
    {
        /// <summary>It landed, and the robot reels.</summary>
        Landed,

        /// <summary>It landed, and it was the punch that destroyed the robot.</summary>
        Finishing,

        /// <summary>It reached a robot still shrugging off the last punch, and did nothing.</summary>
        Blocked
    }

    /// <summary>
    /// What a robot's blow is dealt with, for whatever it lands on to tell apart: a pogo dies to the hammer and is only
    /// knocked back by a fist, say (Pogo.OctoRobotPogoHealth).
    /// </summary>
    public enum RobotBlowKind
    {
        /// <summary>A bare fist: a punch.</summary>
        Fist,

        /// <summary>A weapon in the hand: the hammer (<see cref="OctoRobotHammer"/>), whose blows are all the robot's punches while it holds it.</summary>
        Weapon
    }

    /// <summary>A robot's punch meeting another robot: who threw it, who it met, where, which way, and how it went.</summary>
    public readonly struct RobotImpact
    {
        #region [ ===== Fields ===== ]

        public readonly OctoRobot Attacker;
        public readonly OctoRobot Target;

        /// <summary>Where the fist met the target's drawn body, on its surface, in world space.</summary>
        public readonly Vector3 Point;

        /// <summary>The way it pushed: level with the ground, length 1.</summary>
        public readonly Vector3 Direction;

        public readonly RobotImpactKind Kind;

        #endregion

        #region [ ===== Construction ===== ]

        public RobotImpact(OctoRobot __attacker, OctoRobot __target, Vector3 __point, Vector3 __direction, RobotImpactKind __kind)
        {
            Attacker = __attacker;
            Target = __target;
            Point = __point;
            Direction = __direction;
            Kind = __kind;
        }

        #endregion
    }

    /// <summary>One punch, as whatever it lands on sees it.</summary>
    public readonly struct RobotPunchInfo
    {
        #region [ ===== Fields ===== ]

        /// <summary>The robot that threw it.</summary>
        public readonly OctoRobot Attacker;

        /// <summary>Where on the target it landed, in world space.</summary>
        public readonly Vector3 Point;

        /// <summary>The way it pushes: level with the ground, from the attacker towards the target.</summary>
        public readonly Vector3 Direction;

        /// <summary>
        /// How much further than a punch it shoves the target: 1 for a punch, more for a blow of the hammer
        /// (<see cref="OctoRobotHammer"/>, the settings' Hammer Knockback). A count of one hit all the same. The robot
        /// that strikes sets it, and what it lands on scales its own shove by it (a robot its Knockback, a pogo its
        /// Knocked Back): anything that makes a robot's blows stronger, a power-up say, belongs in it.
        /// </summary>
        public readonly float KnockbackScale;

        /// <summary>What it is dealt with: a bare fist, or a weapon in the hand (the hammer).</summary>
        public readonly RobotBlowKind Blow;

        #endregion

        #region [ ===== Construction ===== ]

        public RobotPunchInfo(OctoRobot __attacker, Vector3 __point, Vector3 __direction, float __knockbackScale = 1f,
            RobotBlowKind __blow = RobotBlowKind.Fist)
        {
            Attacker = __attacker;
            Point = __point;
            Direction = __direction;
            KnockbackScale = __knockbackScale;
            Blow = __blow;
        }

        #endregion
    }
}
