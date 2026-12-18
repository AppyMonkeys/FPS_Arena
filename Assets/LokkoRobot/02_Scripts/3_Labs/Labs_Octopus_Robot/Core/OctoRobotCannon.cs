using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Whether an NPC robot fires: the Red Robot Boss's cannon, for the robots. Switched on per robot (Can Fire), on the
    /// robot as placed in the level. How it fires (the ball, the rest between shots, sizes, speeds, where the ball comes
    /// out) is on the robot's settings, <see cref="OctoRobotConfig"/> (OctoRobotConfig_Npc, NPC tab, Cannon page), the
    /// same for every robot on them.
    /// <para>
    /// A robot that can fire only fires: on noticing the player in range it charges up on the spot, once, and fires as it
    /// lets go; then, standing where it is and facing them, it fires again every Rest Between Shots while they are in range,
    /// each time with its cannon ball attack alone. It never chases them or punches them. Its brain
    /// (<see cref="OctoRobotNpcBrain"/>) calls <see cref="Fire"/> at the moment the attack fires. A robot that cannot fire
    /// has no charge-up: it gives chase straight after its stare, and fights as before.
    /// </para>
    /// <para>
    /// Each shot is one ball or a fan of them (<see cref="OctoRobotCannonBall"/>), out of the reactor on its head in a short
    /// arc to the ground in front of it, then rolling on at the player along the ground. Sizes and distances go with the
    /// robot's height, speeds with its top speed, so they suit a robot of any Size.
    /// </para>
    /// </summary>
    [TypeInfoBox("Can Fire: on noticing the player, this robot charges up once and fires its cannon, then keeps firing " +
                 "from where it stands while they are in range; it never chases or punches. Off: no charge-up, it chases " +
                 "and fights. Switch it on per robot in the level. How it fires is on the robot's settings " +
                 "(OctoRobotConfig_Npc, NPC tab, Cannon page), the same for every robot.")]
    [RequireComponent(typeof(OctoRobot))]
    [DisallowMultipleComponent]
    public class OctoRobotCannon : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [LabelText("Can Fire")]
        [Tooltip("On: on noticing the player in range it charges up once and fires its cannon as it lets go, then keeps " +
                 "firing from where it stands while they are in range, and never chases or punches them. Off: it has no " +
                 "charge-up, and chases and fights straight after its stare. Its shot is set on the robot's settings " +
                 "(NPC tab, Cannon page).")]
        private bool _canFire;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private Transform _muzzle;
        private readonly List<OctoRobotCannonBall> _balls = new List<OctoRobotCannonBall>();

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether this robot charges up and fires on noticing someone: Can Fire on, and a ball on its settings to fire.</summary>
        public bool CanFire => isActiveAndEnabled && _canFire && Settings != null && Settings.cannonBall != null;

        /// <summary>How long it stands after a shot before the next, in seconds (its settings' Rest Between Shots).</summary>
        public float RestBetweenShots => Settings != null ? Settings.cannonRestBetweenShots : 0f;

        /// <summary>The robot's settings, which hold how it fires.</summary>
        private OctoRobotConfig Settings
        {
            get
            {
                if (_robot == null) _robot = GetComponent<OctoRobot>();
                return _robot != null ? _robot.Config : null;
            }
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
        }

        private void OnDestroy()
        {
            foreach (OctoRobotCannonBall __ball in _balls)
                if (__ball != null) Destroy(__ball.gameObject);
            _balls.Clear();
        }

        #endregion

        #region [ ===== Public Methods ===== ]

        /// <summary>
        /// The shot: its balls out of the reactor, each to the ground in front of it along its line (the middle one's at
        /// <paramref name="__target"/>), and on along the ground from there. Nothing without Can Fire or a target.
        /// </summary>
        public void Fire(IRobotPilot __target)
        {
            if (!CanFire || __target == null || __target.PilotTransform == null) return;

            OctoRobotConfig __config = Settings;
            float __height = __config.capsuleHeight * _robot.Size;
            Vector3 __from = MuzzlePosition(__config);
            Vector3 __at = __target.PilotTransform.position;

            Vector3 __toTarget = __at - transform.position;
            __toTarget.y = 0f;
            float __distance = __toTarget.magnitude;
            Vector3 __middle = __distance > 0.01f ? __toTarget / __distance : Flat(transform.forward);

            float __topSpeed = _robot.Motor != null ? _robot.Motor.TopGroundSpeed : __config.maxGroundSpeed;
            float __landAhead = Mathf.Min(__config.cannonLandAhead * __height, __distance);

            int __count = Mathf.Max(1, __config.cannonBallsPerShot);
            for (int __i = 0; __i < __count; __i++)
            {
                float __angle = (__i - (__count - 1) * 0.5f) * __config.cannonSpread;
                Vector3 __way = Quaternion.AngleAxis(__angle, Vector3.up) * __middle;

                OctoRobotCannonBall __ball = FreeBall(__config.cannonBall);
                if (__ball == null) return;

                Vector3 __landing = GroundUnder(transform.position + __way * __landAhead, __from.y, __config);
                __ball.Fire(new OctoRobotCannonBall.Shot
                {
                    Shooter = _robot,
                    Target = __target,
                    From = __from,
                    Landing = __landing,
                    Way = __way,
                    Radius = __config.cannonBallSize * __height * 0.5f,
                    FlightTime = __config.cannonFlightTime,
                    ArcHeight = __config.cannonArcHeight * __height,
                    RollSpeed = __config.cannonRollSpeed * __topSpeed,
                    RollDistance = Mathf.Max(0f, __distance - __landAhead) + __config.cannonRollPast * __height,
                    Knockback = __config.cannonKnockback,
                    Ground = __config.standOnLayers
                });
            }
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The reactor's front, as the animation has moved it; the top of the robot without one.</summary>
        private Vector3 MuzzlePosition(OctoRobotConfig __config)
        {
            if (_muzzle == null)
            {
                Animator __animator = _robot.Animation != null ? _robot.Animation.Animator : null;
                if (__animator != null && __animator.isHuman) _muzzle = __animator.GetBoneTransform(__config.cannonMuzzleBone);
            }

            if (_muzzle != null) return _muzzle.TransformPoint(__config.cannonMuzzlePoint);
            return transform.position + Vector3.up * (__config.capsuleHeight * _robot.Size);
        }

        /// <summary>A ball back in this robot's pool, or a new one. Made at the scene's root, so they do not move with the robot.</summary>
        private OctoRobotCannonBall FreeBall(OctoRobotCannonBall __prefab)
        {
            foreach (OctoRobotCannonBall __ball in _balls)
                if (__ball != null && __ball.IsFree) return __ball;

            OctoRobotCannonBall __made = Instantiate(__prefab);
            __made.name = __prefab.name + " (" + name + ")";
            __made.gameObject.SetActive(false);
            _balls.Add(__made);
            return __made;
        }

        /// <summary>The ground under <paramref name="__point"/>, looked for from the muzzle's height down; the point at the robot's feet' height if there is none.</summary>
        private Vector3 GroundUnder(Vector3 __point, float __fromHeight, OctoRobotConfig __config)
        {
            Vector3 __from = new Vector3(__point.x, Mathf.Max(__fromHeight, __point.y) + 1f, __point.z);
            float __height = __config.capsuleHeight * _robot.Size;
            if (Physics.Raycast(__from, Vector3.down, out RaycastHit __hit, __from.y - __point.y + __height, __config.standOnLayers, QueryTriggerInteraction.Ignore))
                return __hit.point;

            return new Vector3(__point.x, transform.position.y, __point.z);
        }

        private static Vector3 Flat(Vector3 __vector)
        {
            __vector.y = 0f;
            return __vector.sqrMagnitude > 0.0001f ? __vector.normalized : Vector3.forward;
        }

        #endregion
    }
}
