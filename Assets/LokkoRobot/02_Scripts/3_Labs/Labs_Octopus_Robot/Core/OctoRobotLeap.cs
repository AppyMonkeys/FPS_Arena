using System;
using System.Collections.Generic;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>How far a robot's leap has got (see <see cref="OctoRobotLeap"/>).</summary>
    public enum RobotLeapPhase
    {
        /// <summary>No leap under way.</summary>
        None,

        /// <summary>Crouching where it stands, turned to where it will come down: the warning.</summary>
        WindUp,

        /// <summary>In the air.</summary>
        Air,

        /// <summary>Down: skidding, sunk onto its legs, getting back up.</summary>
        Recover
    }

    /// <summary>
    /// A robot's leap: from where it stands, over whatever is in between, down on a chosen spot. An NPC robot leaps a
    /// line of pipes this way (its brain picks the spot and asks; see OctoRobotNpcBrain), in three beats, the way a big
    /// enemy in a game jumps at you:
    /// <list type="bullet">
    /// <item>The wind-up: it stops, turns to where it will come down, and sinks into a crouch for the settings' Wind-Up
    /// Time, a ring on the ground showing where it is going to land (Landing Marker). Then it springs.</item>
    /// <item>The leap: one arc through the air to the spot (<see cref="OctoRobotMotor.Launch"/>), as high and as long as
    /// the settings' Height and Time In The Air ask for its longest leap, lower and quicker for a shorter one, its legs
    /// drawn up under it. Dust is kicked up where its feet leave the ground.</item>
    /// <item>The landing: its legs reach down as the ground comes up, it lands in a cloud of dust and rubble with a
    /// shockwave ring and the thud of its weight (Landing Sound, for a player near enough to hear it), skids on a little,
    /// sinks onto its legs and gets back up over the Recover Time. What it lands on is the combat's business (Landing Kill
    /// Radius, and the Bounce Radius here); the jolt of it on the player's screen is raised for whoever shows it
    /// (<see cref="AnyLanded"/>).</item>
    /// </list>
    /// <para>
    /// The animation is the jump clip, one clip for the whole of it, which this plays by hand: the controller's Leap state
    /// stands wherever in the clip this puts it each frame (see <see cref="OctoRobotLeapStateBehaviour"/>), so the crouch
    /// lasts the wind-up, the hang lasts the flight, and the feet come down as the robot does.
    /// </para>
    /// <para>
    /// A punch that lands on it, its death, or anything else that takes it out of being driven ends the leap where it is.
    /// All its times are in the robot's own time, so in water it all plays slower, with everything else the robot does.
    /// </para>
    /// </summary>
    [TypeInfoBox("An NPC robot's leap over a line of pipes: crouch, leap, heavy landing. Its brain asks for it; every number " +
                 "is on the robot's settings asset (NPC tab, Leap page).")]
    [RequireComponent(typeof(OctoRobot))]
    [DisallowMultipleComponent]
    public class OctoRobotLeap : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Landing Marker", "The ring on the ground where it will come down (the settings' Landing Marker switches it)")]
        [AssetsOnly]
        [Tooltip("What the ring is drawn with: a ring on a see-through square, as the charge-up's danger circle " +
                 "(OctoRobot_DangerCircle). None: no ring is shown.")]
        private Material _markerMaterial;

        [SerializeField]
        [TitleGroup("Landing Marker")]
        [LabelText("Ring At")]
        [SuffixLabel("of the square's width", true)]
        [Tooltip("How far out from its middle the ring is drawn on that material's picture, as a share of the picture's " +
                 "width: the square is sized so that the ring lies on the Landing Kill Radius. 0.4 for the danger circle.")]
        [Range(0.1f, 0.5f)] private float _markerRingAt = 0.4f;

        [SerializeField]
        [TitleGroup("Sounds", "Played by the game's sound manager (only there when the game starts from Boot)")]
        [AssetsOnly]
        [Tooltip("Raised as it lands from its leap, when the player is near enough to hear it (the settings' Landing Heard " +
                 "Within, Leap page): SuperStompSoundEvent, the super stomp the Coop Robot and the player's robot land " +
                 "with. A sound-only event: nothing but the sound manager listens to it. None: it lands without a sound.")]
        private GameEvent _landingSound;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>A leap shorter than this many capsule radii is not worth leaping: it walks.</summary>
        private const float ShortestLeap = 1f;

        /// <summary>The shortest leap is this share as high, and takes this share as long, as the longest.</summary>
        private const float ShortLeapShare = 2f / 3f;

        /// <summary>How sharply it turns to where it will come down as it winds up (as the settings' Turn Sharpness).</summary>
        private const float WindUpTurnSharpness = 8f;

        /// <summary>The spring off the ground takes no more than this share of the wind-up, however short that is set.</summary>
        private const float SpringMostShare = 0.5f;

        /// <summary>Up into the hang takes no more than this share of the time in the air.</summary>
        private const float RiseMostShare = 0.3f;

        /// <summary>
        /// The legs reach down for the ground over this long, in seconds, at the end of the leap, and no more than
        /// <see cref="ReachMostShare"/> of the time in the air: a little longer than the clip has it, which is two frames.
        /// </summary>
        private const float ReachDownSeconds = 0.14f;
        private const float ReachMostShare = 0.25f;

        /// <summary>Sinking onto its legs takes no more than this share of the recover time.</summary>
        private const float SinkMostShare = 0.4f;

        /// <summary>
        /// Sunk onto its legs, it stays down for this share of the rest of the recover time before it rises: the weight of
        /// the landing. Up again at once, it bounced.
        /// </summary>
        private const float SunkHoldShare = 0.35f;

        /// <summary>The landing's dust and rubble, as a share of a destroyed robot's slam into the ground (which it is drawn with).</summary>
        private const float LandingSlamShare = 0.55f;

        /// <summary>How far above the ground the marker is drawn, in metres, so the ground does not cut through it.</summary>
        private const float MarkerLift = 0.4f;

        /// <summary>The closing ring starts this many times as wide as the ring it closes on.</summary>
        private const float MarkerClosingFrom = 2.2f;

        /// <summary>How far down from the landing spot the ground is looked for to lay the marker on, in metres for the robot as built, and as far up.</summary>
        private const float MarkerGroundReach = 6f;

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly List<OctoRobotLeap> UnderWay = new List<OctoRobotLeap>();

        /// <summary>Every leap under way right now, from its wind-up to the end of its landing.</summary>
        public static IReadOnlyList<OctoRobotLeap> Leaping => UnderWay;

        /// <summary>
        /// Raised as any robot comes down from a leap: the robot, and the ground under its feet. For what the landing does
        /// to the screen of whoever is near (see OctopusRobotPilot and OctoCameraEffectHandler).
        /// </summary>
        public static event Action<OctoRobot, Vector3> AnyLanded;

        /// <summary>Statics outlive Play mode when domain reload is off, so they are emptied on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            UnderWay.Clear();
            AnyLanded = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotMotor _motor;
        private OctoRobotEffects _effects;

        /// <summary>How long it has been in the phase it is in, in the robot's own time.</summary>
        private float _phaseTime;

        /// <summary>This leap's time in the air and the height of its top, worked out from how far it goes as it starts.</summary>
        private float _airTime;
        private float _apex;

        /// <summary>Whether it has been seen off the ground since it was launched: only then is being on the ground a landing.</summary>
        private bool _leftGround;

        /// <summary>What it faces through the leap under way, in place of where it comes down; null for that (see <see cref="TryBegin(Vector3, float, float, Transform)"/>).</summary>
        private Transform _faceTarget;

        // The marker: its two rings, made the first time one is shown.
        private Transform _marker;
        private Transform _markerClosing;
        private bool _markerMade;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How far the leap under way has got.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode, EnumToggleButtons]
        [BoxGroup("Live (Play mode)", order: 100)]
        public RobotLeapPhase Phase { get; private set; }

        /// <summary>Whether a leap is under way, from its wind-up to the end of its landing.</summary>
        public bool IsLeaping => Phase != RobotLeapPhase.None;

        /// <summary>Where the leap under way comes down, or the last one did.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public Vector3 Landing { get; private set; }

        /// <summary>Where the leap under way took off from, or the last one did.</summary>
        public Vector3 TookOffFrom { get; private set; }

        /// <summary>Whether the last leap got as far as its landing, rather than being cut short on the way.</summary>
        public bool LastLeapLanded { get; private set; }

        /// <summary>The furthest it leaps, in metres: the settings' Longest Leap at its size.</summary>
        public float LongestLeap => _robot != null && _robot.Config != null ? _robot.Config.leapMaxDistance * _robot.Size : 0f;

        /// <summary>
        /// Whether it could start a leap this instant: being driven, standing on the ground on its own feet (not knocked
        /// back, not still in a landing, not stomping, not turning on the spot), with the leap in its controller.
        /// </summary>
        public bool CanBegin
        {
            get
            {
                if (IsLeaping || _robot == null || _motor == null || _robot.Config == null) return false;
                if (_robot.State != RobotState.Active || _robot.IsTurningInPlace) return false;
                if (!_motor.IsGrounded || _motor.IsShoved || _motor.IsLandingStopped) return false;

                OctoRobotAnimationHandler __animation = _robot.Animation;
                return __animation != null && __animation.CanLeap && !__animation.IsStomping;
            }
        }

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised as a leap starts, with its wind-up.</summary>
        public event Action<OctoRobotLeap> Started;

        /// <summary>Raised as it leaves the ground.</summary>
        public event Action<OctoRobotLeap> TookOff;

        /// <summary>Raised as it comes down, before its landing plays out.</summary>
        public event Action<OctoRobotLeap> Landed;

        /// <summary>Raised when the leap is over: landed and back on its feet (true), or cut short (false).</summary>
        public event Action<OctoRobotLeap, bool> Ended;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Starts a leap from where it stands to come down at <paramref name="__landing"/>, a point on the ground: the
        /// wind-up first, then the rest by itself. Anything further off than its longest leap it leaps as far towards as that
        /// goes. False, with nothing started, when it cannot leap now (see <see cref="CanBegin"/>) or the spot is no leap
        /// away at all.
        /// </summary>
        public bool TryBegin(Vector3 __landing)
        {
            if (!CanBegin) return false;

            OctoRobotConfig __config = _robot.Config;
            Vector3 __from = transform.position;
            Vector3 __across = __landing - __from;
            float __rise = __across.y;
            __across.y = 0f;

            float __distance = __across.magnitude;
            float __longest = LongestLeap;
            if (__longest <= 0f || __distance < ShortestLeap * __config.capsuleRadius * _robot.Size) return false;

            if (__distance > __longest)
            {
                __across *= __longest / __distance;
                __distance = __longest;
                __landing = __from + __across + Vector3.up * __rise;
            }

            float __share = Mathf.Lerp(ShortLeapShare, 1f, __distance / __longest);
            return Begin(__landing, Mathf.Max(0.3f, __config.leapAirTime) * __share, __config.leapHeight * _robot.Size * __share);
        }

        /// <summary>
        /// Starts a leap from where it stands down on <paramref name="__landing"/>, however far off that is, its top
        /// <paramref name="__height"/> metres over where it takes off and <paramref name="__airTime"/> seconds in the air, in
        /// its own time: a leap the level sets rather than its settings, such as a lookout's from high on a wall down on to
        /// the way the player is coming (<see cref="OctoRobotLookout"/>). The wind-up, the marker and the landing are as ever.
        /// With <paramref name="__faceTarget"/> it turns to face that, not where it comes down, from its wind-up through the
        /// air to the end of its landing: the player it drops in on. False, with nothing started, when it cannot leap now
        /// (see <see cref="CanBegin"/>) or the spot is no leap away at all.
        /// </summary>
        public bool TryBegin(Vector3 __landing, float __height, float __airTime, Transform __faceTarget = null)
        {
            if (!CanBegin) return false;

            Vector3 __across = __landing - transform.position;
            __across.y = 0f;
            if (__across.magnitude < ShortestLeap * _robot.Config.capsuleRadius * _robot.Size) return false;

            if (!Begin(__landing, Mathf.Max(0.3f, __airTime), Mathf.Max(0f, __height))) return false;

            _faceTarget = __faceTarget;
            return true;
        }

        /// <summary>Ends the leap under way where it is: its legs are let go, and its marker goes. Wherever it is in the air, it falls from there.</summary>
        public void Cancel()
        {
            if (IsLeaping) End(false);
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _motor = GetComponent<OctoRobotMotor>();
            _effects = GetComponent<OctoRobotEffects>();
        }

        private void OnEnable()
        {
            if (_robot != null) _robot.StateChanged += HandleStateChanged;
        }

        private void OnDisable()
        {
            if (_robot != null) _robot.StateChanged -= HandleStateChanged;
            Cancel();
        }

        private void OnDestroy()
        {
            UnderWay.Remove(this);
            if (_marker != null) Destroy(_marker.gameObject);
        }

        private void Update()
        {
            if (!IsLeaping) return;

            OctoRobotAnimationHandler __animation = _robot.Animation;
            OctoRobotLeapStateBehaviour __moments = __animation != null ? __animation.LeapMoments : null;
            if (_robot.State != RobotState.Active || __animation == null || __moments == null || !__animation.IsLeaping)
            {
                // Punched, destroyed or let go of, or its legs taken from it: over where it is.
                End(false);
                return;
            }

            _phaseTime += Time.deltaTime * _motor.Pace;

            // Told what to face: turned to it in the air and through its landing too, the wind-up seeing to its own.
            if (_faceTarget != null && Phase != RobotLeapPhase.WindUp)
            {
                Vector3 __toTarget = _faceTarget.position - transform.position;
                __toTarget.y = 0f;
                if (__toTarget.sqrMagnitude > 0.01f) _motor.SetFacingOverrideInAir(__toTarget, WindUpTurnSharpness);
            }

            switch (Phase)
            {
                case RobotLeapPhase.WindUp:
                    TickWindUp(__animation, __moments);
                    break;
                case RobotLeapPhase.Air:
                    TickAir(__animation, __moments);
                    break;
                case RobotLeapPhase.Recover:
                    TickRecover(__animation, __moments);
                    break;
            }
        }

        /// <summary>After the robot has moved for the frame: the marker's rings close in on where it will land.</summary>
        private void LateUpdate()
        {
            if (_marker != null && _marker.gameObject.activeSelf) TickMarker();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Into the wind-up of a leap down on <paramref name="__landing"/>, this long in the air and this high: its legs taken, its marker shown.</summary>
        private bool Begin(Vector3 __landing, float __airTime, float __apex)
        {
            if (!_robot.Animation.BeginLeap()) return false;

            _airTime = __airTime;
            _apex = __apex;

            Landing = __landing;
            TookOffFrom = transform.position;
            LastLeapLanded = false;
            _leftGround = false;
            SetPhase(RobotLeapPhase.WindUp);
            UnderWay.Add(this);

            ShowMarker();
            Started?.Invoke(this);
            return true;
        }

        /// <summary>
        /// The wind-up: standing where it is, turning to where it will come down, sinking into its crouch over all of the
        /// wind-up but its end, and springing over that end as the clip has it. Then it is launched.
        /// </summary>
        private void TickWindUp(OctoRobotAnimationHandler __animation, OctoRobotLeapStateBehaviour __moments)
        {
            OctoRobotConfig __config = _robot.Config;

            // Held where it stands, whatever its stick says, facing where it is going, or what it was told to face.
            _motor.SetCarry(Vector3.zero);
            Vector3 __way = (_faceTarget != null ? _faceTarget.position : Landing) - transform.position;
            __way.y = 0f;
            if (__way.sqrMagnitude > 0.01f) _motor.SetFacingOverride(__way, WindUpTurnSharpness);

            float __windUp = Mathf.Max(0.05f, __config.leapWindUpTime);
            float __spring = Mathf.Min(__moments.TakeOff - __moments.Crouched, __windUp * SpringMostShare);
            float __crouch = __windUp - __spring;
            float __clip = _phaseTime < __crouch
                ? __moments.Crouched * (_phaseTime / Mathf.Max(0.01f, __crouch))
                : Mathf.Lerp(__moments.Crouched, __moments.TakeOff, (_phaseTime - __crouch) / Mathf.Max(0.01f, __spring));
            __animation.SetLeapSeconds(__clip);

            if (_phaseTime < __windUp) return;

            // Knocked off the ground meanwhile, or held by something: no leap after all.
            if (!_motor.Launch(Landing, _apex, _airTime))
            {
                End(false);
                return;
            }

            TookOffFrom = transform.position;
            SetPhase(RobotLeapPhase.Air);
            PlayFootDust(__config.leapImpactSize);
            TookOff?.Invoke(this);
        }

        /// <summary>
        /// In the air: up into the hang as the clip has it, hanging there, its legs drawn up, for as long as the leap lasts,
        /// and reaching down for the ground over the last moment before it lands. Back on the ground, it has landed.
        /// </summary>
        private void TickAir(OctoRobotAnimationHandler __animation, OctoRobotLeapStateBehaviour __moments)
        {
            if (!_motor.IsGrounded) _leftGround = true;
            else if (_leftGround)
            {
                Land(__animation, __moments);
                return;
            }

            // How long until it lands: the motor's word while it is on its arc; counted here if it has been knocked off it.
            float __left = _motor.IsLaunched ? _motor.LaunchTimeLeft : Mathf.Max(0f, _airTime - _phaseTime);
            float __rise = Mathf.Min(__moments.AirFrom - __moments.TakeOff, _airTime * RiseMostShare);
            float __reach = Mathf.Min(ReachDownSeconds, _airTime * ReachMostShare);

            float __clip;
            if (__left <= __reach)
            {
                __clip = Mathf.Lerp(__moments.TouchDown, __moments.AirTo, __left / Mathf.Max(0.01f, __reach));
            }
            else if (_phaseTime < __rise)
            {
                __clip = Mathf.Lerp(__moments.TakeOff, __moments.AirFrom, _phaseTime / Mathf.Max(0.01f, __rise));
            }
            else
            {
                float __hang = Mathf.Max(0.01f, _airTime - __rise - __reach);
                __clip = Mathf.Lerp(__moments.AirFrom, __moments.AirTo, Mathf.Clamp01((_phaseTime - __rise) / __hang));
            }

            __animation.SetLeapSeconds(__clip);

            // Never off the ground at all, long after it should have been: something held it. Over.
            if (!_leftGround && _phaseTime > 0.5f) End(false);
        }

        /// <summary>Down: the landing's dust, shockwave and sound, and the word of it to whoever shakes a screen. The combat hears the motor land, and crushes what is under it.</summary>
        private void Land(OctoRobotAnimationHandler __animation, OctoRobotLeapStateBehaviour __moments)
        {
            OctoRobotConfig __config = _robot.Config;
            LastLeapLanded = true;
            SetPhase(RobotLeapPhase.Recover);
            __animation.SetLeapSeconds(__moments.TouchDown);
            HideMarker();

            Vector3 __feet = transform.position;
            if (_effects != null && __config.leapImpactSize > 0f)
            {
                Vector3 __forward = transform.forward;
                __forward.y = 0f;
                _effects.PlayGroundSlam(__feet, __forward, LandingSlamShare * __config.leapImpactSize * _robot.Size);
                PlayFootDust(__config.leapImpactSize);

                float __ring = Mathf.Max(__config.leapBounceRadius, __config.landingKillRadius) * _robot.Size;
                if (__ring > 0f) _effects.PlayStompWave(__feet, __ring);
            }

            if (_landingSound != null && IsHeardAt(__feet, __config.leapSoundRange)) _landingSound.Raise();

            Landed?.Invoke(this);
            AnyLanded?.Invoke(_robot, __feet);
        }

        /// <summary>
        /// Whether the player is near enough to <paramref name="__point"/> to hear something there: the game's camera, which
        /// the player hears from, is within <paramref name="__range"/> metres of it. The robots' sounds are not placed in
        /// the level, so they play as loud wherever they come from: this is what keeps a robot far across the level from
        /// sounding as if it were beside the player. With no camera to measure from, it is heard.
        /// </summary>
        private static bool IsHeardAt(Vector3 __point, float __range)
        {
            if (__range <= 0f) return false;

            Camera __camera = Camera.main;
            return __camera == null || (__camera.transform.position - __point).sqrMagnitude <= __range * __range;
        }

        /// <summary>
        /// The landing playing out: it sinks onto its legs as the clip has it, stays down there a moment under its own
        /// weight (<see cref="SunkHoldShare"/> of what is left of the recover time), and gets back up over the rest, slowly
        /// at first. The motor holds it meanwhile.
        /// </summary>
        private void TickRecover(OctoRobotAnimationHandler __animation, OctoRobotLeapStateBehaviour __moments)
        {
            float __recover = Mathf.Max(0.05f, _robot.Config.leapRecoverTime);
            float __sink = Mathf.Min(__moments.Sunk - __moments.TouchDown, __recover * SinkMostShare);
            float __hold = (__recover - __sink) * SunkHoldShare;
            float __rise = Mathf.Max(0.01f, __recover - __sink - __hold);

            float __clip;
            if (_phaseTime < __sink)
            {
                __clip = Mathf.Lerp(__moments.TouchDown, __moments.Sunk, _phaseTime / Mathf.Max(0.01f, __sink));
            }
            else if (_phaseTime < __sink + __hold)
            {
                __clip = __moments.Sunk;
            }
            else
            {
                float __up = Mathf.Clamp01((_phaseTime - __sink - __hold) / __rise);
                __clip = Mathf.Lerp(__moments.Sunk, __moments.ClipLength, __up * __up * (3f - 2f * __up));
            }

            __animation.SetLeapSeconds(__clip);

            if (_phaseTime >= __recover) End(true);
        }

        private void SetPhase(RobotLeapPhase __phase)
        {
            Phase = __phase;
            _phaseTime = 0f;
        }

        private void End(bool __completed)
        {
            Phase = RobotLeapPhase.None;
            _phaseTime = 0f;
            _faceTarget = null;
            UnderWay.Remove(this);
            HideMarker();
            if (_robot != null && _robot.Animation != null) _robot.Animation.EndLeap();

            Ended?.Invoke(this, __completed);
        }

        /// <summary>Dust kicked up under each foot: the squash puff, as under a stomping foot.</summary>
        private void PlayFootDust(float __size)
        {
            if (_effects == null || __size <= 0f || _robot.Animation == null) return;

            _effects.PlaySquash(_robot.Animation.GetFootPosition(false, transform));
            _effects.PlaySquash(_robot.Animation.GetFootPosition(true, transform));
        }

        #endregion

        #region [ ===== Landing Marker ===== ]

        /// <summary>
        /// Shows the marker where it will come down, lying on the ground there: one ring on the Landing Kill Radius, and one
        /// that starts wide and closes on it as the landing comes. Nothing with the settings' Landing Marker off, no
        /// material, or no radius to show.
        /// </summary>
        private void ShowMarker()
        {
            OctoRobotConfig __config = _robot.Config;
            float __radius = __config.landingKillRadius * _robot.Size;
            if (!__config.showLeapMarker || _markerMaterial == null || __radius <= 0f) return;

            if (!_markerMade)
            {
                _markerMade = true;
                _marker = MakeRing("Leap Landing Marker", null);
                _markerClosing = MakeRing("Closing", _marker);
            }

            if (_marker == null) return;

            // On the ground under the spot, where there is any; else level with the spot.
            Vector3 __at = Landing;
            float __reach = MarkerGroundReach * _robot.Size;
            if (Physics.Raycast(Landing + Vector3.up * __reach, Vector3.down, out RaycastHit __ground, 2f * __reach,
                    __config.standOnLayers, QueryTriggerInteraction.Ignore))
            {
                __at = __ground.point;
            }

            float __width = __radius / Mathf.Max(0.1f, _markerRingAt);
            _marker.SetPositionAndRotation(__at + Vector3.up * MarkerLift, Quaternion.Euler(90f, 0f, 0f));
            _marker.localScale = new Vector3(__width, __width, 1f);
            _marker.gameObject.SetActive(true);
            TickMarker();
        }

        /// <summary>The closing ring: from wide at the start of the wind-up down onto the ring as it lands.</summary>
        private void TickMarker()
        {
            if (_markerClosing == null || _robot.Config == null) return;

            float __windUp = Mathf.Max(0.05f, _robot.Config.leapWindUpTime);
            float __whole = __windUp + _airTime;
            float __done = Phase == RobotLeapPhase.WindUp ? _phaseTime : Phase == RobotLeapPhase.Air ? __windUp + _phaseTime : __whole;
            float __scale = Mathf.Lerp(MarkerClosingFrom, 1f, Mathf.Clamp01(__done / Mathf.Max(0.01f, __whole)));
            _markerClosing.localScale = new Vector3(__scale, __scale, 1f);
        }

        private void HideMarker()
        {
            if (_marker != null) _marker.gameObject.SetActive(false);
        }

        /// <summary>One ring: a square with the marker's material and no collider, in the robot's scene, not under the robot (it lies where the robot is going).</summary>
        private Transform MakeRing(string __name, Transform __parent)
        {
            GameObject __ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            __ring.name = __name;

            Collider __collider = __ring.GetComponent<Collider>();
            if (__collider != null) Destroy(__collider);

            var __renderer = __ring.GetComponent<MeshRenderer>();
            __renderer.sharedMaterial = _markerMaterial;
            __renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            __renderer.receiveShadows = false;

            Transform __transform = __ring.transform;
            if (__parent != null)
            {
                __transform.SetParent(__parent, false);

                // A hair over the ring it closes on, so the two do not fight over the same pixels.
                __transform.localPosition = new Vector3(0f, 0f, -0.02f);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(__ring, gameObject.scene);
                __ring.SetActive(false);
            }

            return __transform;
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>Reeling, destroyed or parked: the leap is over where it is.</summary>
        private void HandleStateChanged(OctoRobot __robot, RobotState __previous)
        {
            if (IsLeaping && __robot.State != RobotState.Active) End(false);
        }

        #endregion
    }
}
