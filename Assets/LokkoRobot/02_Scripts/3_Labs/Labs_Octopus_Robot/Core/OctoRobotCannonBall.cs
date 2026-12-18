using System.Collections.Generic;
using FMODUnity;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// A ball an NPC robot fires from its cannon (<see cref="OctoRobotCannon"/>): the Red Robot Boss's rolling ball, made
    /// for the robots. It is thrown out of the cannon in a short arc, comes down in front of the robot and rolls on along
    /// the ground the way it was fired, as the boss's does, then bursts.
    /// <para>
    /// Reaching the player's robot (the ball meeting the robot's capsule) it is one hit on it, as from a punch, and bursts.
    /// Reaching the octopus on its own feet it crushes it, as a stomp does, and bursts. A robot's blow landing on it, a
    /// thrown hammer or a fist, bursts it where it is. It bursts too on running into a wall, after rolling its way out, or
    /// after falling off an edge for a while. NPC robots it rolls through.
    /// </para>
    /// <para>
    /// It moves itself (no physics): its arc, then along the ground it finds under it on the robots' Stand On Layers, falling
    /// where there is none. Its Hit Body is on the Block layer, which the robots' bodies pass through and their blows find.
    /// </para>
    /// </summary>
    [TypeInfoBox("An NPC robot's cannon ball (the Red Robot Boss's rolling ball, for the robots). Fired by an " +
                 "OctoRobotCannon; its size, speed and how far it rolls are on the robot's settings (NPC tab, Cannon " +
                 "page).")]
    [DisallowMultipleComponent]
    public class OctoRobotCannonBall : MonoBehaviour, IRobotPunchable
    {
        #region [ ===== Types ===== ]

        /// <summary>What one shot asks of the ball: set by the cannon as it fires.</summary>
        public struct Shot
        {
            public OctoRobot Shooter;
            public IRobotPilot Target;
            public Vector3 From;
            public Vector3 Landing;
            public Vector3 Way;
            public float Radius;
            public float FlightTime;
            public float ArcHeight;
            public float RollSpeed;
            public float RollDistance;
            public float Knockback;
            public LayerMask Ground;
        }

        private enum Phase
        {
            Idle,
            Flying,
            Rolling,
            Burst
        }

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TabGroup("Tabs", "Parts", SdfIconType.CircleFill, TextColor = "#79C0FF")]
        [TitleGroup("Tabs/Parts/Body", "What is drawn and what is hit")]
        [LabelText("Model")]
        [Required]
        [ChildGameObjectsOnly]
        [Tooltip("The spiked ball's mesh: spun as it rolls, hidden as it bursts.")]
        private Transform _model;

        [SerializeField]
        [TitleGroup("Tabs/Parts/Body")]
        [LabelText("Hit Body")]
        [Required]
        [Tooltip("A solid sphere round the ball on the Block layer: what a thrown hammer or a fist lands on (the robots' bodies " +
                 "pass through it). Its size, with the ball's scale, is the ball's size for rolling and for hitting.")]
        private SphereCollider _hitBody;

        [SerializeField]
        [TabGroup("Tabs", "Effects", SdfIconType.BrightnessHighFill, TextColor = "#FFA657")]
        [TitleGroup("Tabs/Effects/Flight", "While it is in play")]
        [LabelText("Fire")]
        [Tooltip("Played from when it leaves the cannon until it bursts: the flames on the ball.")]
        private ParticleSystem[] _fire;

        [SerializeField]
        [TitleGroup("Tabs/Effects/Flight")]
        [LabelText("Roll Trail")]
        [Tooltip("Played from when it comes down until it bursts: the streak it leaves along the ground.")]
        private ParticleSystem[] _rollTrail;

        [SerializeField]
        [TitleGroup("Tabs/Effects/Burst", "As it bursts")]
        [LabelText("Burst")]
        [Tooltip("Its explosion: it rolled into something, hit the player or ran its way out.")]
        private ParticleSystem _burst;

        [SerializeField]
        [TitleGroup("Tabs/Effects/Burst")]
        [LabelText("Burst When Hit")]
        [Tooltip("Its explosion when a robot's blow (a thrown hammer or a fist) lands on it. None: the Burst.")]
        private ParticleSystem _burstWhenHit;

        [SerializeField]
        [TabGroup("Tabs", "Sound", SdfIconType.Broadcast, TextColor = "#D2A8FF")]
        [TitleGroup("Tabs/Sound/Sounds", "The boss ball's")]
        [LabelText("While In Play")]
        [Tooltip("Its looping flames, from when it leaves the cannon until it bursts.")]
        private StudioEventEmitter _loopSound;

        [SerializeField]
        [TitleGroup("Tabs/Sound/Sounds")]
        [LabelText("Burst")]
        private StudioEventEmitter _burstSound;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>Falling with no ground under it for this long, in seconds, it bursts.</summary>
        private const float FallLongest = 2f;

        /// <summary>A surface this steep or steeper in its way is a wall it bursts on (the up of its normal at most this).</summary>
        private const float WallUp = 0.5f;

        /// <summary>Gravity on it once it falls off an edge, in its radii a second squared.</summary>
        private const float FallGravity = 6f;

        /// <summary>How far above its middle the look down for ground starts, and how far below its bottom it still finds it, in radii.</summary>
        private const float GroundLookFrom = 1f;
        private const float GroundSnapBelow = 0.6f;

        #endregion

        #region [ ===== Private State ===== ]

        private Phase _phase;
        private Shot _shot;
        private float _time;
        private float _rolled;
        private float _fallSpeed;
        private float _fallingFor;
        private float _hitBodyRadius = 1f;
        private float _burstUntil;
        private ParticleSystem[] _allEffects;

        /// <summary>Robots looked at this frame, copied off the robots' list so a hit cannot change it mid-loop.</summary>
        private static readonly List<OctoRobot> Robots = new List<OctoRobot>();

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether it is out of the cannon and not yet burst.</summary>
        public bool IsInPlay => isActiveAndEnabled && (_phase == Phase.Flying || _phase == Phase.Rolling);

        /// <summary>Whether it can be fired again: back in its robot's pool.</summary>
        public bool IsFree => !gameObject.activeSelf;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _allEffects = GetComponentsInChildren<ParticleSystem>(true);
            if (_hitBody != null) _hitBodyRadius = Mathf.Max(0.01f, _hitBody.radius);
        }

        private void OnDisable()
        {
            if (_loopSound != null) _loopSound.Stop();
            _phase = Phase.Idle;
        }

        private void Update()
        {
            float __deltaTime = Time.deltaTime;
            if (__deltaTime <= 0f) return;

            switch (_phase)
            {
                case Phase.Flying:
                    TickFlight(__deltaTime);
                    break;
                case Phase.Rolling:
                    TickRoll(__deltaTime);
                    break;
                case Phase.Burst:
                    if (Time.time >= _burstUntil) gameObject.SetActive(false);
                    return;
                default:
                    return;
            }

            if (IsInPlay) TouchPlayer();
        }

        #endregion

        #region [ ===== Public Methods ===== ]

        /// <summary>Out of the cannon: sized, put at the muzzle and sent on its arc.</summary>
        public void Fire(in Shot __shot)
        {
            _shot = __shot;
            _time = 0f;
            _rolled = 0f;
            _fallSpeed = 0f;
            _fallingFor = 0f;

            transform.localScale = Vector3.one * (__shot.Radius / _hitBodyRadius);
            transform.SetPositionAndRotation(__shot.From, Quaternion.LookRotation(__shot.Way, Vector3.up));
            gameObject.SetActive(true);

            foreach (ParticleSystem __effect in _allEffects)
                if (__effect != null) __effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (_model != null) _model.gameObject.SetActive(true);
            if (_hitBody != null) _hitBody.enabled = true;
            Play(_fire);
            if (_loopSound != null) _loopSound.Play();

            _phase = Phase.Flying;
        }

        #endregion

        #region [ ===== IRobotPunchable ===== ]

        /// <summary>A robot's blow, the thrown hammer's or a fist's: it bursts where it is.</summary>
        public bool ReceiveRobotPunch(in RobotPunchInfo __info)
        {
            if (!IsInPlay) return false;

            Burst(true);
            return true;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The arc out of the cannon to where it comes down, a little higher in the middle; then it rolls.</summary>
        private void TickFlight(float __deltaTime)
        {
            _time += __deltaTime;
            float __t = _shot.FlightTime > 0f ? Mathf.Clamp01(_time / _shot.FlightTime) : 1f;

            Vector3 __to = _shot.Landing + Vector3.up * _shot.Radius;
            Vector3 __at = Vector3.Lerp(_shot.From, __to, __t) + Vector3.up * (_shot.ArcHeight * 4f * __t * (1f - __t));
            Spin(Vector3.Distance(transform.position, __at));
            transform.position = __at;

            if (__t >= 1f)
            {
                _phase = Phase.Rolling;
                Play(_rollTrail);
            }
        }

        /// <summary>On along the ground the way it was fired, over what it finds under it, until it has rolled its way out.</summary>
        private void TickRoll(float __deltaTime)
        {
            float __radius = _shot.Radius;
            float __step = _shot.RollSpeed * __deltaTime;
            Vector3 __at = transform.position;

            // A wall in its way: it bursts against it.
            if (Physics.SphereCast(__at, __radius * 0.9f, _shot.Way, out RaycastHit __wall, __step, _shot.Ground, QueryTriggerInteraction.Ignore) &&
                __wall.normal.y <= WallUp)
            {
                transform.position = __at + _shot.Way * __wall.distance;
                Burst(false);
                return;
            }

            __at += _shot.Way * __step;
            _rolled += __step;
            Spin(__step);

            // On the ground under it, or falling where there is none.
            Vector3 __lookFrom = __at + Vector3.up * (__radius * GroundLookFrom);
            float __lookDown = __radius * (GroundLookFrom + 1f + GroundSnapBelow) + Mathf.Max(0f, _fallSpeed) * __deltaTime;
            if (Physics.Raycast(__lookFrom, Vector3.down, out RaycastHit __ground, __lookDown, _shot.Ground, QueryTriggerInteraction.Ignore))
            {
                __at.y = __ground.point.y + __radius;
                _fallSpeed = 0f;
                _fallingFor = 0f;
            }
            else
            {
                _fallSpeed += FallGravity * __radius * __deltaTime;
                __at.y -= _fallSpeed * __deltaTime;
                _fallingFor += __deltaTime;
            }

            transform.position = __at;

            if (_rolled >= _shot.RollDistance || _fallingFor >= FallLongest) Burst(false);
        }

        /// <summary>
        /// The player's robot its ball meets (the robot's capsule): one hit on it, as from a punch, shoved on along the ball's
        /// way. The octopus on its own feet, its target, within the ball: crushed, as by a stomp. Either way the ball bursts.
        /// </summary>
        private void TouchPlayer()
        {
            Vector3 __centre = transform.position;
            float __radius = _shot.Radius;

            Robots.Clear();
            Robots.AddRange(OctoRobot.All);
            foreach (OctoRobot __robot in Robots)
            {
                if (!CanBeHit(__robot)) continue;

                float __size = __robot.Size;
                float __itsRadius = __robot.Config.capsuleRadius * __size;
                float __height = __robot.Config.capsuleHeight * __size;

                Vector3 __feet = __robot.transform.position;
                float __low = __feet.y + Mathf.Min(__itsRadius, __height * 0.5f);
                float __high = Mathf.Max(__low, __feet.y + __height - __itsRadius);
                Vector3 __axis = new Vector3(__feet.x, Mathf.Clamp(__centre.y, __low, __high), __feet.z);

                Vector3 __between = __axis - __centre;
                float __reach = __radius + __itsRadius;
                if (__between.sqrMagnitude > __reach * __reach) continue;

                float __distance = __between.magnitude;
                Vector3 __toward = __distance > 0.001f ? __between / __distance : _shot.Way;
                Vector3 __onRobot = __axis - __toward * Mathf.Min(__itsRadius, __distance);
                __robot.ReceiveRobotPunch(new RobotPunchInfo(_shot.Shooter, __onRobot, _shot.Way, _shot.Knockback));
                Robots.Clear();
                Burst(false);
                return;
            }

            Robots.Clear();

            IRobotPilot __target = _shot.Target;
            if (__target == null || __target.Robot != null || !__target.IsTargetable || __target.PilotTransform == null) return;

            Vector3 __octopus = __target.PilotTransform.position;
            Vector3 __flat = __octopus - __centre;
            __flat.y = 0f;
            if (__flat.sqrMagnitude > __radius * __radius || Mathf.Abs(__octopus.y - (__centre.y - __radius)) > __radius * 1.5f) return;

            IRobotStompable __stompable = __target.PilotTransform.GetComponentInParent<IRobotStompable>();
            if (__stompable == null) return;

            if (__stompable.ReceiveRobotStomp(new RobotPunchInfo(_shot.Shooter, __octopus, _shot.Way, _shot.Knockback))) Burst(false);
        }

        /// <summary>A robot of the player's team there to be hit: in play and being driven.</summary>
        private static bool CanBeHit(OctoRobot __robot)
        {
            return __robot != null && __robot.isActiveAndEnabled && __robot.Team == RobotTeam.Player && !__robot.IsGone &&
                   !__robot.IsRemoved && __robot.Config != null &&
                   (__robot.State == RobotState.Active || __robot.State == RobotState.Staggered);
        }

        /// <summary>Bursts where it is: the model and the hit body go, the explosion plays, and it goes back to its pool after.</summary>
        private void Burst(bool __hit)
        {
            if (_phase == Phase.Burst || _phase == Phase.Idle) return;
            _phase = Phase.Burst;

            if (_hitBody != null) _hitBody.enabled = false;
            if (_model != null) _model.gameObject.SetActive(false);
            Stop(_fire);
            Stop(_rollTrail);
            if (_loopSound != null) _loopSound.Stop();

            ParticleSystem __burst = __hit && _burstWhenHit != null ? _burstWhenHit : _burst;
            float __for = 0.1f;
            if (__burst != null)
            {
                __burst.Play(true);
                __for = __burst.main.duration + __burst.main.startLifetime.constantMax;
            }

            if (_burstSound != null) _burstSound.Play();
            _burstUntil = Time.time + __for;
        }

        /// <summary>Turns the model over as it goes, so it rolls along rather than slides.</summary>
        private void Spin(float __distance)
        {
            if (_model == null || _shot.Radius <= 0f || __distance <= 0f) return;

            Vector3 __axis = Vector3.Cross(Vector3.up, _shot.Way);
            if (__axis.sqrMagnitude < 0.0001f) return;
            _model.Rotate(__axis.normalized, __distance / _shot.Radius * Mathf.Rad2Deg, Space.World);
        }

        private static void Play(ParticleSystem[] __effects)
        {
            if (__effects == null) return;
            foreach (ParticleSystem __effect in __effects)
                if (__effect != null) __effect.Play(true);
        }

        private static void Stop(ParticleSystem[] __effects)
        {
            if (__effects == null) return;
            foreach (ParticleSystem __effect in __effects)
                if (__effect != null) __effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        #endregion
    }
}
