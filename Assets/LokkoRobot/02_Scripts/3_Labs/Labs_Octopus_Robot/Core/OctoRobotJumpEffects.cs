using System;
using PrimeTween;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The Coop Robot's jump and landing effects, on one of these robots (scene 09: CoopRobotEffectHandler, CoopRobot and
    /// CoopRobotCameraEffectHandler). It goes on an object at the robot's feet that holds copies of the Coop Robot's own
    /// effects.
    /// <list type="bullet">
    /// <item>Taking off from the ground: a puff of dust at its feet (the Coop Robot's JumpStartParticle) and its jump
    /// sound; the camera shakes a little (OctoCameraEffectHandler, JUMP SETTINGS).</item>
    /// <item>In the air after a jump: the Coop Robot's jump assist marker on the ground straight below it, with a beam
    /// up towards it. White over ground, its ring pulsing as ground comes back under it; red, a little below it, with no
    /// ground under it within reach.</item>
    /// <item>Coming down from a jump or a fall (<see cref="OctoRobotMotor.HardLandingAirTime"/> in the air or more):
    /// a cloud of dust and a ring of dust round its feet (LandParticles, StompStartParticles), a beam and sparks off the
    /// ground (StompStartBeam), a spray of voxel cubes with a flash (StompParticle), and its landing sound (the super
    /// stomp). The camera shakes harder and the screen's colours split and the picture wobbles (OctoCameraEffectHandler,
    /// LANDING SETTINGS), and it stands where it came down for a moment (the settings' Stop On Landing).</item>
    /// </list>
    /// <para>
    /// The copies are as big as on the Coop Robot for a robot of Size As Made, and grow with the robot's
    /// <see cref="OctoRobot.Size"/> and the settings' Jump Effects Size: this object is scaled for them, and their gravity
    /// and speed limits with it, so they fly as they do on the Coop Robot, only bigger. Under water there is no dust.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [TypeInfoBox("The Coop Robot's jump and landing effects: dust on take-off, the landing marker in the air, and dust, " +
                 "cubes and a beam on landing. Sizes, Stop On Landing and the marker switch are on the settings asset " +
                 "(Movement tab); the camera's shakes are on the camera's Octo Camera Effect Handler. A dash gets the " +
                 "take-off's dust too, and Lokko's dash sound (the settings' Dash look, Pilot tab).")]
    public class OctoRobotJumpEffects : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Take-off", "Played as it leaves the ground in a jump")]
        [Tooltip("The Coop Robot's JumpStartParticle: a puff of dust at its feet.")]
        private ParticleSystem[] _takeOff = Array.Empty<ParticleSystem>();

        [SerializeField]
        [TitleGroup("Landing", "Played as it comes down from a jump or a fall")]
        [Tooltip("The Coop Robot's LandParticles (its own landing), and the three CoopRobot plays with it: " +
                 "StompStartParticles, StompStartBeam and StompParticle.")]
        private ParticleSystem[] _landing = Array.Empty<ParticleSystem>();

        [SerializeField]
        [TitleGroup("Landing Marker", "The Coop Robot's jump assist marker, on the ground below it in the air")]
        [LabelText("Over Ground")]
        [Tooltip("JumpAssistMarkerWhite: shown on the ground straight below the robot.")]
        private GameObject _markerOverGround;

        [SerializeField]
        [TitleGroup("Landing Marker")]
        [LabelText("Over Ground Beam")]
        [Tooltip("Its beam up towards the robot (LootRay), stretched to go part of the way up.")]
        private Transform _markerOverGroundBeam;

        [SerializeField]
        [TitleGroup("Landing Marker")]
        [LabelText("Over Ground Ring")]
        [Tooltip("Its ring (Outline), which pulses as ground comes back under the robot.")]
        private Transform _markerOverGroundRing;

        [SerializeField]
        [TitleGroup("Landing Marker")]
        [LabelText("No Ground")]
        [Tooltip("JumpAssistMarkerRed: shown a little below the robot when there is no ground under it within reach.")]
        private GameObject _markerNoGround;

        [SerializeField]
        [TitleGroup("Landing Marker")]
        [LabelText("No Ground Beam")]
        private Transform _markerNoGroundBeam;

        [SerializeField]
        [TitleGroup("Landing Marker")]
        [LabelText("Reach")]
        [SuffixLabel("m at Size As Made", true)]
        [Tooltip("How far down it looks for ground, in metres for a robot of Size As Made (the Coop Robot's 50); it grows " +
                 "with the robot's Size.")]
        [MinValue(0)] private float _markerReach = 50f;

        [SerializeField]
        [TitleGroup("Size")]
        [Tooltip("The robot Size these copies are made for: that of the coop robot level's NPC robots, which are as big as " +
                 "the Coop Robot. Bigger robots get bigger effects, smaller ones smaller.")]
        [MinValue(0.01)] private float _sizeAsMade = 1.287f;

        [SerializeField]
        [TitleGroup("Sounds", "The Coop Robot's, played by the game's sound manager (only there when the game starts from Boot)")]
        [Tooltip("Raised as it jumps: JumpPerformed, the jump sound the Coop Robot (and Lokko) raise.")]
        private GameEvent _jumpSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [Tooltip("Raised as it lands from a jump or a fall: CoopRobotLandedEvent, the Coop Robot's super stomp.")]
        private GameEvent _landSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [Tooltip("Raised as it sets off on a dash (OctoRobotMotor.TryDash): DashSoundEvent, the dash sound Lokko raises " +
                 "(SFX_PA_Dash). None: the dash makes no sound.")]
        private GameEvent _dashSound;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>As the Coop Robot's marker: shown from this long after the jump, in seconds.</summary>
        private const float MarkerDelay = 0.1f;

        /// <summary>How far up towards the robot its beam goes, as a share of its height over the ground.</summary>
        private const float MarkerBeamShare = 0.6f;

        /// <summary>How far below the robot the red marker goes, and how long its beam is, for a robot of Size As Made.</summary>
        private const float NoGroundDrop = 10f;
        private const float NoGroundBeam = 7f;

        /// <summary>The ring's pulse as ground comes back under it: how far it grows, and how long it takes to grow and to shrink back.</summary>
        private const float RingPulseScale = 1.5f;
        private const float RingPulseTime = 0.1f;

        /// <summary>How many things one look down for ground can meet before the nearest is picked.</summary>
        private const int MaxGroundHits = 8;

        #endregion

        #region [ ===== Static Events ===== ]

        /// <summary>Raised when a robot with these effects jumps. For the camera (OctoCameraEffectHandler).</summary>
        public static event Action<OctoRobot> AnyJumped;

        /// <summary>Raised when a robot with these effects lands from a jump or a fall: the robot, and the point at its feet.</summary>
        public static event Action<OctoRobot, Vector3> AnyLanded;

        /// <summary>Raised when a robot with these effects sets off on a dash. For the camera (OctoCameraEffectHandler).</summary>
        public static event Action<OctoRobot> AnyDashed;

        /// <summary>
        /// Raised when a wall, a pipe or another robot stops the dash of a robot with these effects head on: the robot, and the
        /// point at its feet. For the camera (OctoCameraEffectHandler).
        /// </summary>
        public static event Action<OctoRobot, Vector3> AnyDashStopped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyJumped = null;
            AnyLanded = null;
            AnyDashed = null;
            AnyDashStopped = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotMotor _motor;
        private OctoRobotWater _water;

        // Every system here, and the gravity and speed limit each was made with, for the robot as made.
        [NonSerialized] private ParticleSystem[] _systems;
        [NonSerialized] private float[] _gravityAsMade;
        [NonSerialized] private float[] _limitAsMade;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Marker Showing")]
        private bool _markerOn;
        private float _markerFrom;
        private bool _hadGround = true;
        private Vector3 _ringScale = Vector3.one;
        private Sequence _ringPulse;

        private readonly RaycastHit[] _groundHits = new RaycastHit[MaxGroundHits];

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How big the copies play: the robot's Size against Size As Made, times the settings' Jump Effects Size.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Scale")]
        private float Scale => _robot != null && _robot.Config != null
            ? _robot.Size / _sizeAsMade * _robot.Config.jumpEffectsSize
            : 1f;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponentInParent<OctoRobot>();
            _motor = GetComponentInParent<OctoRobotMotor>();
            _water = GetComponentInParent<OctoRobotWater>();

            _systems = GetComponentsInChildren<ParticleSystem>(true);
            _gravityAsMade = new float[_systems.Length];
            _limitAsMade = new float[_systems.Length];
            for (int __i = 0; __i < _systems.Length; __i++)
            {
                ParticleSystem __system = _systems[__i];
                _gravityAsMade[__i] = __system.main.gravityModifierMultiplier;
                _limitAsMade[__i] = __system.limitVelocityOverLifetime.limitMultiplier;
            }

            if (_markerOverGroundRing != null) _ringScale = _markerOverGroundRing.localScale;
            HideMarker();
        }

        private void OnEnable()
        {
            if (_motor == null) return;

            _motor.Jumped += HandleJumped;
            _motor.Landed += HandleLanded;
            _motor.Dashed += HandleDashed;
            _motor.DashStopped += HandleDashStopped;
        }

        private void OnDisable()
        {
            if (_motor != null)
            {
                _motor.Jumped -= HandleJumped;
                _motor.Landed -= HandleLanded;
                _motor.Dashed -= HandleDashed;
                _motor.DashStopped -= HandleDashStopped;
            }

            HideMarker();
        }

        /// <summary>After the robot has moved this frame: the marker goes under where it is now.</summary>
        private void LateUpdate()
        {
            if (_markerOn) TickMarker();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Whether what it does now gets the effects: driven, or reeling from a punch, and not under water for the dust.</summary>
        private bool CanPlay => _robot != null && !_robot.IsGone &&
                                (_robot.State == RobotState.Active || _robot.State == RobotState.Staggered);

        private bool InWater => _water != null && _water.InWater;

        /// <summary>
        /// Sizes this object and its systems for the robot as it is now, <paramref name="__size"/> times as big again (a dash's
        /// Dust): the copies grow, and fly as on the Coop Robot.
        /// </summary>
        private void FitToRobot(float __size = 1f)
        {
            float __scale = Scale * __size;
            transform.localScale = Vector3.one * __scale;

            // Their speeds grow with the scale they play at, and their gravity and speed limits do not: grown with it.
            for (int __i = 0; __i < _systems.Length; __i++)
            {
                ParticleSystem __system = _systems[__i];
                if (__system == null) continue;

                ParticleSystem.MainModule __main = __system.main;
                __main.gravityModifierMultiplier = _gravityAsMade[__i] * __scale;
                ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                if (__limit.enabled) __limit.limitMultiplier = _limitAsMade[__i] * __scale;
            }
        }

        private void Play(ParticleSystem[] __systems, float __size = 1f)
        {
            if (Scale * __size <= 0f || InWater) return;

            FitToRobot(__size);
            foreach (ParticleSystem __system in __systems)
            {
                if (__system == null) continue;

                __system.Clear(true);
                __system.Play(true);
            }
        }

        /// <summary>
        /// The marker this frame, as the Coop Robot's: gone once it touches ground; otherwise on the ground straight below
        /// it (white, its beam reaching part of the way up), or, with no ground within reach, a little below it (red).
        /// </summary>
        private void TickMarker()
        {
            if (Time.time < _markerFrom) return;

            KinematicCharacterController.KinematicCharacterMotor __kcc = _motor != null ? _motor.Motor : null;
            if (__kcc == null || __kcc.GroundingStatus.FoundAnyGround || !CanPlay)
            {
                HideMarker();
                return;
            }

            float __scale = Scale;
            if (__scale <= 0f)
            {
                HideMarker();
                return;
            }

            FitToRobot();
            Vector3 __at = _robot.transform.position;
            if (TryFindGround(__at, _markerReach * __scale, out Vector3 __ground))
            {
                // Ground coming back under it after none: the ring pulses.
                if (!_hadGround) PulseRing();
                _hadGround = true;

                if (_markerNoGround != null) _markerNoGround.SetActive(false);
                if (_markerOverGround != null)
                {
                    _markerOverGround.SetActive(true);
                    _markerOverGround.transform.position = new Vector3(__at.x, __ground.y, __at.z);
                }

                SetBeam(_markerOverGroundBeam, Mathf.Abs(__at.y - __ground.y) * MarkerBeamShare / __scale);
            }
            else
            {
                _hadGround = false;
                if (_markerOverGround != null) _markerOverGround.SetActive(false);
                if (_markerNoGround != null)
                {
                    _markerNoGround.SetActive(true);
                    _markerNoGround.transform.position = __at - Vector3.up * (NoGroundDrop * __scale);
                }

                SetBeam(_markerNoGroundBeam, NoGroundBeam);
            }
        }

        /// <summary>Stretches a marker's beam to <paramref name="__length"/> along its own Z, as the Coop Robot's code does.</summary>
        private static void SetBeam(Transform __beam, float __length)
        {
            if (__beam == null) return;

            Vector3 __scale = __beam.localScale;
            __beam.localScale = new Vector3(__scale.x, __scale.y, Mathf.Max(0.1f, __length));
        }

        /// <summary>The nearest ground straight below <paramref name="__from"/> within <paramref name="__reach"/>, on what the robot stands on, not itself.</summary>
        private bool TryFindGround(Vector3 __from, float __reach, out Vector3 __point)
        {
            __point = __from;
            if (_robot.Config == null || __reach <= 0f) return false;

            int __count = Physics.RaycastNonAlloc(__from, Vector3.down, _groundHits, __reach, _robot.Config.standOnLayers,
                QueryTriggerInteraction.Ignore);

            float __nearest = float.MaxValue;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = _groundHits[__i];
                if (__hit.collider == null || __hit.collider.transform.IsChildOf(_robot.transform)) continue;
                if (__hit.distance >= __nearest) continue;

                __nearest = __hit.distance;
                __point = __hit.point;
            }

            return __nearest < float.MaxValue;
        }

        private void PulseRing()
        {
            if (_markerOverGroundRing == null) return;

            if (_ringPulse.isAlive) _ringPulse.Stop();
            _markerOverGroundRing.localScale = _ringScale;
            _ringPulse = Sequence.Create()
                .Chain(Tween.Scale(_markerOverGroundRing, _ringScale * RingPulseScale, RingPulseTime))
                .Chain(Tween.Scale(_markerOverGroundRing, _ringScale, RingPulseTime));
        }

        private void HideMarker()
        {
            _markerOn = false;
            _hadGround = true;
            if (_ringPulse.isAlive) _ringPulse.Stop();
            if (_markerOverGroundRing != null) _markerOverGroundRing.localScale = _ringScale;
            if (_markerOverGround != null) _markerOverGround.SetActive(false);
            if (_markerNoGround != null) _markerNoGround.SetActive(false);
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>
        /// The robot has jumped: dust if it left from the ground (not from the coyote time after an edge), the jump
        /// sound, the camera's shake, and the marker from a moment on.
        /// </summary>
        private void HandleJumped()
        {
            if (!CanPlay) return;

            if (_motor.LastJumpFromGround) Play(_takeOff);
            if (_jumpSound != null) _jumpSound.Raise();
            AnyJumped?.Invoke(_robot);

            if (_robot.Config != null && _robot.Config.showLandingMarker)
            {
                _markerOn = true;
                _markerFrom = Time.time + MarkerDelay;
                _hadGround = true;
            }
        }

        /// <summary>
        /// The robot has come down onto ground: the marker goes; after a jump or a fall, the landing's dust, cubes and
        /// beam, its sound and the camera's shake and screen. Not for a moment's lift over a pipe or a step.
        /// </summary>
        private void HandleLanded()
        {
            HideMarker();
            if (!CanPlay || _motor.LastAirTime < OctoRobotMotor.HardLandingAirTime) return;

            Play(_landing);
            if (_landSound != null) _landSound.Raise();
            AnyLanded?.Invoke(_robot, _robot.transform.position);
        }

        /// <summary>
        /// The robot has set off on a dash: on the ground, the take-off's dust at its feet at the settings' Dust times as big
        /// (none in the air or in water); the dash sound, and the camera's shake and widening.
        /// </summary>
        private void HandleDashed()
        {
            if (!CanPlay) return;

            float __dust = _robot.Config != null ? _robot.Config.dashDustSize : 0f;
            if (__dust > 0f && _motor.IsGrounded) Play(_takeOff, __dust);
            if (_dashSound != null) _dashSound.Raise();
            AnyDashed?.Invoke(_robot);
        }

        /// <summary>A wall, a pipe or another robot has stopped the robot's dash head on: the camera's jolt.</summary>
        private void HandleDashStopped(Vector3 __out, float __speed)
        {
            if (!CanPlay) return;

            AnyDashStopped?.Invoke(_robot, _robot.transform.position);
        }

        #endregion
    }
}
