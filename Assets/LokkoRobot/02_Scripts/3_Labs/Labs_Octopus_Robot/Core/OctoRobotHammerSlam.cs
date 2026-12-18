using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Octo.Robot
{
    /// <summary>
    /// Which layer of a power slam's ring something is in, out from where the hammer's head came down to the nearest edge
    /// of its body: what the ring does to a red robot or a pogo there (the hammer settings' Hits page, see
    /// <see cref="OctoRobotHammerSettings.LayerAt"/>).
    /// </summary>
    public enum RobotSlamLayer
    {
        /// <summary>Beyond the ring's Reach, where Layer 3 ends: the ring never gets to it.</summary>
        None,

        /// <summary>Layer 1, nearest: destroyed at once, and pushed back.</summary>
        Inner,

        /// <summary>Layer 2: pushed back, unhurt.</summary>
        Middle,

        /// <summary>Layer 3, furthest out, to the ring's Reach: pushed back a little, unhurt.</summary>
        Outer
    }

    /// <summary>
    /// A power slam that has come down (see <see cref="OctoRobotHammerSlam.AnySlam"/>): the robot, where on the ground the
    /// hammer's head came down, the robot's size then, when, and the settings its ring spreads by.
    /// </summary>
    public readonly struct RobotHammerSlam
    {
        #region [ ===== Fields ===== ]

        public readonly OctoRobot Robot;

        /// <summary>Where the head came down, on the ground under it, in world space: the middle of the ring.</summary>
        public readonly Vector3 Point;

        /// <summary>The robot's Size as it came down: what the ring's lengths "at Size 1" are grown by.</summary>
        public readonly float Size;

        /// <summary>When it came down, in game time (<c>Time.time</c>): held still through a hit stop as everything else is.</summary>
        public readonly float Time;

        public readonly OctoRobotHammerSettings Settings;

        #endregion

        #region [ ===== Construction ===== ]

        public RobotHammerSlam(OctoRobot __robot, Vector3 __point, float __size, float __time, OctoRobotHammerSettings __settings)
        {
            Robot = __robot;
            Point = __point;
            Size = __size;
            Time = __time;
            Settings = __settings;
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How far out the ring spreads, in metres.</summary>
        public float Reach => Settings != null ? Settings.ringReach * Size : 0f;

        #endregion

        #region [ ===== Public Methods ===== ]

        /// <summary>How far out the ring has spread at <paramref name="__time"/>, in game time: 0 before it came down.</summary>
        public float RadiusAt(float __time)
        {
            return Settings != null && __time >= Time ? Settings.RingRadius(__time - Time, Size) : 0f;
        }

        /// <summary>When, in game time, the ring gets <paramref name="__distance"/> out: infinity beyond its reach.</summary>
        public float ReachesAt(float __distance)
        {
            return Settings != null ? Time + Settings.RingTime(__distance, Size) : float.PositiveInfinity;
        }

        /// <summary>Whether the ring has spread all the way by <paramref name="__time"/>, in game time.</summary>
        public bool HasSpread(float __time)
        {
            return Settings == null || __time > Time + Mathf.Max(0.01f, Settings.ringSpreadTime);
        }

        /// <summary>
        /// Which layer of the ring something whose body's nearest edge is <paramref name="__distance"/> metres out from
        /// where the head came down is in, at the robot's size then.
        /// </summary>
        public RobotSlamLayer LayerAt(float __distance)
        {
            return Settings != null ? Settings.LayerAt(__distance, Size) : RobotSlamLayer.None;
        }

        /// <summary>How far <paramref name="__layer"/> pushes back, against a punch's push; 0 for none.</summary>
        public float PushIn(RobotSlamLayer __layer)
        {
            return Settings != null ? Settings.LayerPush(__layer) : 0f;
        }

        #endregion
    }

    /// <summary>
    /// The hammer's power slam, on the player's robot, beside <see cref="OctoRobotHammer"/>: with the hammer in hand and the
    /// robot on the ground, hold the power button (L1; E on the keyboard) and press punch (R2; F), either one first, and the
    /// robot twirls the hammer over its head, round as many times as the settings' Twirl Turns say, then swings it back and
    /// brings it down on the ground in front of it (the HammerTwirl and HammerSlam states on the Upper Body layer, from the
    /// artists' power slam file, put there by Tools > Octopus Robot > Add Hammer). It stands where it is from the moment it
    /// starts until the hammer is back up, and while the power button is held the punch button does nothing else.
    /// <para>
    /// Where the head comes down (the frame its state reports: see <see cref="OctoRobotHammerSlamStateBehaviour"/>) there is
    /// a big burst of the hammer's electric impact, bolts leaping up and out, a flash, a puff of dust, a hit stop, the heavy
    /// stomp's sound and the camera's bounce. Then a ring of electricity spreads out over the ground from there, fast at
    /// first and slowing, in jagged pieces laid afresh as it goes, over the ground's ups and downs and broken where there is
    /// none. What it does to a robot of the other side it reaches, once a slam, is down to the layer of the ring the
    /// robot's body is in (<see cref="RobotSlamLayer"/>, the settings' Hits page), all away from where the head came down:
    /// in Layer 1, the nearest, it is destroyed at once, however many hits it has taken, and goes down pushed back; in
    /// Layer 2 it is pushed back and reels, unhurt; in Layer 3 it is pushed back a little, unhurt. The pogos take the same
    /// (Pogo.OctoRobotPogoHealth, which hears <see cref="AnySlam"/>). The blocks of a Slam Blocks platform bounce as it
    /// reaches them, with current running along their edges and down their sides (<see cref="OctoRobotSlamBlocks"/>).
    /// </para>
    /// <para>
    /// Its values are on the hammer's settings asset (<see cref="OctoRobotHammerSettings"/>, its Power Slam tab). How the
    /// power slam is to be earned is not settled yet: for now a robot holding the hammer has it.
    /// </para>
    /// </summary>
    [TypeInfoBox("The hammer's power slam: hold L1 (E) and press R2 (F) with the hammer in hand. The robot twirls the hammer " +
                 "over its head and brings it down on the ground, and a ring of electricity spreads out from it: red robots " +
                 "and pogos in its Layer 1 are destroyed " +
                 "and pushed back, in Layer 2 pushed back, in Layer 3 pushed back a little; the blocks of a Slam Blocks " +
                 "platform bounce. Its values are on the hammer's settings asset, on its Power Slam tab (the layers on Hits).")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(OctoRobotHammer))]
    [DefaultExecutionOrder(1000)]
    public class OctoRobotHammerSlam : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>
        /// The trigger that starts it, the twirl it starts with, the trigger that brings the twirl down at the end of its
        /// turn, and the slam, on the Upper Body layer (Tools > Octopus Robot > Add Hammer).
        /// </summary>
        public const string SlamTriggerName = "HammerSlam";
        public const string TwirlStateName = "HammerTwirl";
        public const string SlamDownTriggerName = "HammerSlamDown";
        public const string SlamStateName = "HammerSlam";

        private const string UpperBodyLayerName = "Upper Body";

        private static readonly int SlamTrigger = Animator.StringToHash(SlamTriggerName);
        private static readonly int TwirlState = Animator.StringToHash(TwirlStateName);
        private static readonly int SlamDownTrigger = Animator.StringToHash(SlamDownTriggerName);
        private static readonly int SlamState = Animator.StringToHash(SlamStateName);

        /// <summary>How long a slam asked for waits for the arms to start it before it is dropped, in seconds.</summary>
        private const float RequestLifetime = 0.3f;

        /// <summary>How many short bolts crackle round the spot itself, against the long ones.</summary>
        private const float ShortBoltShare = 0.5f;

        /// <summary>The share of its spread after which the ring fades out, to nothing at its end.</summary>
        private const float RingFadesFrom = 0.5f;

        /// <summary>The fewest pieces round the ring, however small it is.</summary>
        private const int FewestPieces = 6;

        /// <summary>The push sent for a layer's Push Back of 0: over 0, which a robot takes for a punch's.</summary>
        private const float NoPush = 0.0001f;

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Settings", "Every value of the power slam is on the asset, on its Power Slam tab")]
        [Required("The power slam needs the hammer's settings asset: OctoRobotHammerSettings.")]
        [AssetsOnly]
        [InlineEditor]
        [Tooltip("The hammer's settings, OctoRobotHammerSettings: the power slam's values are on its Power Slam tab (the " +
                 "hammer's electricity's on its Electricity tab).")]
        private OctoRobotHammerSettings _settings;

        #endregion

        #region [ ===== Static Events ===== ]

        /// <summary>
        /// Raised for every power slam that comes down, from any robot: where, how big, when, and its ring. For the camera
        /// (see OctoCameraEffectHandler) and the blocks that bounce to it (see <see cref="OctoRobotSlamBlocks"/>).
        /// </summary>
        public static event Action<RobotHammerSlam> AnySlam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnySlam = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotHammer _hammer;
        private OctoRobotCombat _combat;
        private OctoRobotEffects _effects;

        /// <summary>The hammer's throw: no slam while it aims (OctoRobotHammerThrow).</summary>
        private OctoRobotHammerThrow _throw;

        private Animator _animator;
        private int _upperLayer = -1;
        private bool _hasTrigger;
        private bool _hasDownTrigger;
        private bool _parametersRead;

        /// <summary>The twirl has been told to come down at the end of its turn (the HammerSlamDown trigger is set).</summary>
        private bool _downAsked;

        // The two buttons as they were last frame, for the press of one while the other is held.
        private bool _powerWas;
        private bool _punchWas;

        /// <summary>When the slam was asked for, in game time; below 0 with none waiting to start.</summary>
        private float _requestedAt = -1f;

        /// <summary>The head has come down this frame, to be shown once the robot is posed.</summary>
        private bool _landPending;

        // The burst's bolts and flash, and the ring: each drawn as one mesh.
        private ElectricArcs _bolts;
        private ElectricArcs _ringArcs;
        private bool _boltsShowing;
        private bool _ringShowing;
        private SlamBurst _burst;

        // The flash over where the head came down.
        private bool _flashing;
        private float _flashAge;
        private Vector3 _flashAt;
        private float _flashSize;

        // The ring under way.
        private bool _ringGoing;
        private RobotHammerSlam _ring;
        private float _nextRoundAt;
        private readonly HashSet<OctoRobot> _ringHit = new HashSet<OctoRobot>();
        private readonly List<OctoRobot> _targets = new List<OctoRobot>();

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The hammer's settings asset this reads.</summary>
        public OctoRobotHammerSettings Settings => _settings;

        /// <summary>
        /// Whether the arms are in the twirl or the slam, or on their way into either: the robot stands where it is
        /// meanwhile.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool IsSlamming
        {
            get
            {
                if (_animator == null || _upperLayer < 0 || !_animator.isActiveAndEnabled) return false;
                if (IsSlamState(_animator.GetCurrentAnimatorStateInfo(_upperLayer).shortNameHash)) return true;

                return _animator.IsInTransition(_upperLayer) && IsSlamState(_animator.GetNextAnimatorStateInfo(_upperLayer).shortNameHash);
            }
        }

        /// <summary>
        /// Whether the arms twirl the hammer round over the head, or are on their way into the twirl: not once they swing
        /// it back for the slam, nor on their way out of the twirl any other way. For the hammer's electricity, which leaves
        /// its streak round the twirl (see <see cref="OctoRobotHammerElectricity"/>).
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool IsTwirling
        {
            get
            {
                if (_animator == null || _upperLayer < 0 || !_animator.isActiveAndEnabled) return false;

                AnimatorStateInfo __state = _animator.IsInTransition(_upperLayer)
                    ? _animator.GetNextAnimatorStateInfo(_upperLayer)
                    : _animator.GetCurrentAnimatorStateInfo(_upperLayer);
                return __state.shortNameHash == TwirlState;
            }
        }

        /// <summary>
        /// Whether the power button is held with the hammer in hand, not thrown, and not aimed (aiming, the punch button
        /// throws it: see OctoRobotHammerThrow): the punch button is then for the power slam only.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool PowerHeld => _robot != null && _hammer != null && _hammer.IsInHand && !(_throw != null && _throw.IsAiming) &&
                                 _robot.InputSource is IRobotPowerSource __power && __power.PowerHeld;

        /// <summary>
        /// Whether the punch button is the power slam's now, not a swing's: while the power button is held with the hammer in
        /// hand, and while the slam plays (see OctoRobotCombat).
        /// </summary>
        public bool HoldsPunches => PowerHeld || IsSlamming;

        /// <summary>How far out the ring has spread, in metres, while it spreads.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [SuffixLabel("m", true)]
        private float RingRadius => _ringGoing ? _ring.RadiusAt(Time.time) : 0f;

        /// <summary>Whether it can start a slam now: driven, on the ground, the hammer in hand, not turning on the spot or already slamming.</summary>
        private bool CanSlam => _robot.State == RobotState.Active && _hammer.IsInHand && _hasTrigger && _upperLayer >= 0 &&
                                _animator != null && _animator.isActiveAndEnabled && _robot.Motor != null && _robot.Motor.IsGrounded &&
                                !_robot.IsTurningInPlace && !IsSlamming;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// The head has come down on the ground: from the slam state, at its land time (see
        /// <see cref="OctoRobotHammerSlamStateBehaviour"/>). Shown once the robot is posed this frame.
        /// </summary>
        public void Land()
        {
            if (_robot == null || _settings == null || _robot.State != RobotState.Active) return;

            _landPending = true;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _hammer = GetComponent<OctoRobotHammer>();
            _combat = GetComponent<OctoRobotCombat>();
            _effects = GetComponent<OctoRobotEffects>();
            _throw = GetComponent<OctoRobotHammerThrow>();
            _bolts = new ElectricArcs();
            _ringArcs = new ElectricArcs();
        }

        private void Start()
        {
            MakeBurst();
        }

        private void OnDisable()
        {
            Forget();
        }

        private void OnDestroy()
        {
            _bolts?.Dispose();
            _ringArcs?.Dispose();
            _bolts = null;
            _ringArcs = null;
        }

        private void Update()
        {
            if (_robot == null || _hammer == null || _settings == null) return;

            FindAnimator();

            IRobotInputSource __source = _robot.InputSource;
            bool __power = PowerHeld;
            bool __punch = __source != null && __source.PunchHeld;

            // One pressed while the other is held, either way round.
            if (__power && __punch && (!_powerWas || !_punchWas) && CanSlam) Request();
            _powerWas = __power;
            _punchWas = __punch;

            TickTwirl();

            // A slam asked for has started, or has waited too long and is dropped.
            if (_requestedAt < 0f) return;

            if (IsSlamming) _requestedAt = -1f;
            else if (Time.time - _requestedAt > RequestLifetime) DropRequest();
        }

        /// <summary>Late, after everything that poses the robot this frame: the head where it is drawn.</summary>
        private void LateUpdate()
        {
            if (_robot == null || _settings == null || _bolts == null) return;

            if (_landPending)
            {
                _landPending = false;
                ComeDown();
            }

            float __deltaTime = Time.deltaTime;
            TickRing(__deltaTime);
            TickBolts(__deltaTime);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The robot's Animator, its Upper Body layer and whether it has the slam's trigger, looked up again if it changes.</summary>
        private void FindAnimator()
        {
            Animator __animator = _robot.Animation != null ? _robot.Animation.Animator : null;
            if (__animator != _animator)
            {
                _animator = __animator;
                _upperLayer = _animator != null ? _animator.GetLayerIndex(UpperBodyLayerName) : -1;
                _parametersRead = false;
                _hasTrigger = false;
            }

            // Read once the Animator is running: a switched-off one has no parameters to read.
            if (_parametersRead || _animator == null || !_animator.isActiveAndEnabled) return;

            _parametersRead = true;
            _hasDownTrigger = false;
            foreach (AnimatorControllerParameter __parameter in _animator.parameters)
            {
                if (__parameter.type != AnimatorControllerParameterType.Trigger) continue;

                if (__parameter.nameHash == SlamTrigger) _hasTrigger = true;
                if (__parameter.nameHash == SlamDownTrigger) _hasDownTrigger = true;
            }
        }

        private static bool IsSlamState(int __shortNameHash)
        {
            return __shortNameHash == TwirlState || __shortNameHash == SlamState;
        }

        private void Request()
        {
            if (_hasDownTrigger) _animator.ResetTrigger(SlamDownTrigger);
            _downAsked = false;
            _animator.SetTrigger(SlamTrigger);
            _requestedAt = Time.time;
        }

        /// <summary>
        /// The twirl brought down once it has gone round Twirl Turns times: the HammerSlamDown trigger set as its last turn
        /// starts, which the controller takes at that turn's end, where the slam starts. Taken back if the twirl is left
        /// any other way, so that the next one is not cut short.
        /// </summary>
        private void TickTwirl()
        {
            if (!_hasDownTrigger || _animator == null || _upperLayer < 0 || !_animator.isActiveAndEnabled) return;

            AnimatorStateInfo __state = _animator.GetCurrentAnimatorStateInfo(_upperLayer);
            if (__state.shortNameHash != TwirlState)
            {
                if (!_downAsked) return;

                _animator.ResetTrigger(SlamDownTrigger);
                _downAsked = false;
                return;
            }

            if (_downAsked || __state.normalizedTime < Mathf.Max(1, _settings.slamTwirls) - 1) return;

            _animator.SetTrigger(SlamDownTrigger);
            _downAsked = true;
        }

        private void DropRequest()
        {
            if (_animator != null && _hasTrigger && _animator.isActiveAndEnabled) _animator.ResetTrigger(SlamTrigger);
            _requestedAt = -1f;
        }

        /// <summary>The head has come down: everything where it did, then the ring, and the word to the camera and the blocks.</summary>
        private void ComeDown()
        {
            float __size = Mathf.Max(0.01f, _robot.Size);
            Vector3 __point = GroundUnderHead(__size);

            PlayBurst(__point, __size);
            if (_settings.slamDust && _effects != null) _effects.PlaySquash(__point);
            Discharge(__point, __size);

            _flashing = _settings.slamFlash > 0f;
            _flashAge = 0f;
            _flashAt = __point + Vector3.up * (0.5f * __size);
            _flashSize = _settings.slamFlashSize * 0.5f * __size;

            if (_settings.slamHitStop > 0f) OctoHitStop.Request(_settings.slamHitStop);
            if (_settings.slamSound != null) _settings.slamSound.Raise();

            _ring = new RobotHammerSlam(_robot, __point, __size, Time.time, _settings);
            _ringGoing = true;
            _nextRoundAt = Time.time;
            _ringHit.Clear();

            AnySlam?.Invoke(_ring);
        }

        /// <summary>
        /// Where the head is, brought down onto the ground under it (the level's ground, as the robot stands on it), within
        /// Ground Up Or Down of it; level with the robot's feet with no ground there.
        /// </summary>
        private Vector3 GroundUnderHead(float __size)
        {
            Transform __model = _hammer.Model;
            Vector3 __head = __model != null
                ? __model.TransformPoint(_hammer.HeadCentre)
                : transform.position + transform.forward * (5f * __size);

            float __search = Mathf.Max(1f, _settings.ringGroundSearch * __size);
            if (TryGround(__head, __search, out Vector3 __ground)) return __ground;

            return new Vector3(__head.x, transform.position.y, __head.z);
        }

        /// <summary>The ground straight under or over <paramref name="__at"/>, no more than <paramref name="__search"/> above or below it.</summary>
        private bool TryGround(Vector3 __at, float __search, out Vector3 __ground)
        {
            LayerMask __layers = _robot.Config != null ? _robot.Config.standOnLayers : (LayerMask)Physics.DefaultRaycastLayers;
            if (Physics.Raycast(__at + Vector3.up * __search, Vector3.down, out RaycastHit __hit, __search * 2f, __layers,
                    QueryTriggerInteraction.Ignore))
            {
                __ground = __hit.point;
                return true;
            }

            __ground = __at;
            return false;
        }

        /// <summary>The burst where the head came down, thrown up off the ground, at its size.</summary>
        private void PlayBurst(Vector3 __point, float __size)
        {
            if (_burst == null) return;

            _burst.Play(__point, Quaternion.LookRotation(Vector3.up, transform.forward), __size * _settings.slamBurstSize);
        }

        /// <summary>
        /// Bolts leaping up and out from where the head came down, every which way round, forked; half as many short ones
        /// crackling low round the spot itself.
        /// </summary>
        private void Discharge(Vector3 __point, float __size)
        {
            float __reach = _settings.slamBoltReach * __size;
            float __width = _settings.slamBoltWidth * 0.5f * __size;
            if (__reach <= 0f) return;

            for (int __i = 0; __i < _settings.slamBolts; __i++)
            {
                Vector3 __way = Random.onUnitSphere;
                __way.y = Mathf.Abs(__way.y) * 1.5f + 0.25f;
                __way.Normalize();
                float __length = __reach * Random.Range(0.45f, 1f);

                _bolts.Add(new ElectricArcs.Bolt
                {
                    From = __point + __way * (__length * 0.06f),
                    To = __point + __way * __length,
                    Bow = Random.Range(0.08f, 0.22f),
                    Jagged = _settings.jagged * 1.15f,
                    Width = __width * Random.Range(0.7f, 1f),
                    Lifetime = _settings.slamBoltLasts * Random.Range(0.5f, 1f),
                    NewShapeEvery = _settings.newShapeEvery,
                    Forks = Random.Range(1, ElectricArcs.MaxForks + 1),
                    SpotSize = 1.4f,
                    Colour = BoltColour(_settings.colour, _settings.otherColour, 1f)
                });
            }

            int __short = Mathf.RoundToInt(_settings.slamBolts * ShortBoltShare);
            for (int __i = 0; __i < __short; __i++)
            {
                Vector2 __round = Random.insideUnitCircle.normalized;
                Vector3 __way = new Vector3(__round.x, Random.Range(0.1f, 0.35f), __round.y).normalized;
                float __length = __reach * Random.Range(0.12f, 0.3f);

                _bolts.Add(new ElectricArcs.Bolt
                {
                    From = __point + Vector3.up * (0.3f * __size),
                    To = __point + __way * __length,
                    Bow = Random.Range(0.05f, 0.15f),
                    Jagged = _settings.jagged,
                    Width = __width * 0.7f,
                    Lifetime = _settings.slamBoltLasts * Random.Range(0.3f, 0.6f),
                    NewShapeEvery = _settings.newShapeEvery,
                    Forks = Random.Range(0, 2),
                    SpotSize = 1.2f,
                    Colour = BoltColour(_settings.colour, _settings.otherColour, 0.9f)
                });
            }
        }

        /// <summary>The burst's bolts and the flash over where the head came down: aged, built and drawn.</summary>
        private void TickBolts(float __deltaTime)
        {
            _bolts.Advance(__deltaTime);

            bool __glowing = false;
            if (_flashing)
            {
                _flashAge += __deltaTime;
                float __left = 1f - _flashAge / Mathf.Max(0.02f, _settings.slamBoltLasts);
                if (__left <= 0f)
                {
                    _flashing = false;
                }
                else
                {
                    Color __glow = _settings.colour;
                    __glow.a = _settings.slamFlash * __left * __left;
                    _bolts.Glow(_flashAt, _flashSize, __glow, true);
                    __glowing = true;
                }
            }

            if (_bolts.Count > 0 || __glowing || _boltsShowing) _boltsShowing = _bolts.Rebuild();
            if (_boltsShowing) _bolts.Draw(_settings.arcMaterial, 0);
        }

        /// <summary>
        /// The ring while it spreads: every robot of the other side it has reached dealt with by the layer it is in, and a new
        /// round of pieces laid where it has got to every so often; then its last pieces fading. Aged, built and drawn every
        /// frame.
        /// </summary>
        private void TickRing(float __deltaTime)
        {
            _ringArcs.Advance(__deltaTime);

            if (_ringGoing)
            {
                float __now = Time.time;
                float __share = (__now - _ring.Time) / Mathf.Max(0.01f, _settings.ringSpreadTime);
                float __radius = _ring.RadiusAt(__now);

                if (_settings.ringHitsRobots) HitRobots(__radius);

                if (__share >= 1f)
                {
                    _ringGoing = false;
                }
                else if (__now >= _nextRoundAt)
                {
                    _nextRoundAt = __now + _settings.ringEvery;
                    LayRound(__radius, __share);
                }
            }

            if (_ringArcs.Count > 0 || _ringShowing) _ringShowing = _ringArcs.Rebuild();
            if (_ringShowing) _ringArcs.Draw(_settings.ringMaterial, 0);
        }

        /// <summary>
        /// A round of pieces <paramref name="__radius"/> out from where the head came down, <paramref name="__share"/> of
        /// the way through its spread: each between two points round the circle, each point on the ground there (within
        /// Ground Up Or Down of where the head came down) and lifted off it, bowed out with the circle; none where either
        /// end has no ground. Turned a little each round, so that the joins do not stay put.
        /// </summary>
        private void LayRound(float __radius, float __share)
        {
            float __size = _ring.Size;
            float __brightness = _settings.ringBrightness * (1f - Mathf.InverseLerp(RingFadesFrom, 1f, __share));
            if (__radius < 0.5f * __size || __brightness <= 0f) return;

            int __pieces = Mathf.CeilToInt(2f * Mathf.PI * __radius / Mathf.Max(0.01f, _settings.ringPieceLength * __size));
            __pieces = Mathf.Clamp(__pieces, FewestPieces, Mathf.Max(FewestPieces, _settings.ringMostPieces));
            float __step = Mathf.PI * 2f / __pieces;
            float __turn = Random.Range(0f, __step);
            float __bow = Mathf.Tan(__step * 0.25f) * 0.5f;
            float __search = _settings.ringGroundSearch * __size;
            Vector3 __lift = Vector3.up * (_settings.ringLift * __size);

            bool __firstOnGround = false;
            Vector3 __first = Vector3.zero;
            bool __lastOnGround = false;
            Vector3 __last = Vector3.zero;

            for (int __i = 0; __i <= __pieces; __i++)
            {
                bool __onGround;
                Vector3 __end;
                if (__i == __pieces)
                {
                    // Round to the first point again.
                    __onGround = __firstOnGround;
                    __end = __first;
                }
                else
                {
                    float __angle = __turn + __i * __step;
                    Vector3 __at = _ring.Point + new Vector3(Mathf.Cos(__angle), 0f, Mathf.Sin(__angle)) * __radius;
                    __onGround = TryGround(__at, __search, out __end);
                    __end += __lift;
                    if (__i == 0)
                    {
                        __firstOnGround = __onGround;
                        __first = __end;
                    }
                }

                if (__i > 0 && __onGround && __lastOnGround) AddRingPiece(__last, __end, __bow, __size, __brightness);

                __lastOnGround = __onGround;
                __last = __end;
            }
        }

        private void AddRingPiece(Vector3 __from, Vector3 __to, float __bow, float __size, float __brightness)
        {
            Vector3 __out = (__from + __to) * 0.5f - _ring.Point;
            __out.y = 0f;

            _ringArcs.Add(new ElectricArcs.Bolt
            {
                From = __from,
                To = __to,
                BowWay = __out,
                Bow = __bow,
                Jagged = _settings.ringJagged,
                Width = _settings.ringWidth * 0.5f * __size * Random.Range(0.8f, 1f),
                Lifetime = _settings.ringPieceLasts * Random.Range(0.8f, 1.2f),
                NewShapeEvery = _settings.newShapeEvery,
                Forks = Random.Range(0, _settings.ringForks + 1),
                SpotSize = 0f,
                Colour = BoltColour(_settings.ringColour, _settings.ringOtherColour, __brightness)
            });
        }

        /// <summary>
        /// Every robot of the other side the ring has reached, its feet within Feet Up Or Down of where the head came down,
        /// once a slam, by the layer of the ring its body is in (to its nearest edge), away from where the head came down:
        /// in Layer 1 destroyed at once and pushed back, as by a blow of the hammer that finishes it; in Layers 2 and 3
        /// pushed back and reeling, unhurt (<see cref="OctoRobot.StaggerBack"/>); beyond them, passed by.
        /// </summary>
        private void HitRobots(float __radius)
        {
            if (_combat == null) return;

            float __upDown = _settings.ringHitsUpDown * _ring.Size;
            _targets.Clear();
            _targets.AddRange(OctoRobot.All);

            foreach (OctoRobot __target in _targets)
            {
                if (__target == null || __target == _robot || __target.Team == _robot.Team || _ringHit.Contains(__target)) continue;

                Vector3 __feet = __target.transform.position;
                if (Mathf.Abs(__feet.y - _ring.Point.y) > __upDown) continue;

                Vector3 __away = __feet - _ring.Point;
                __away.y = 0f;
                float __itsRadius = __target.Config != null ? __target.Config.capsuleRadius * __target.Size : 0f;
                float __distance = __away.magnitude;
                float __edge = Mathf.Max(0f, __distance - __itsRadius);
                if (__edge > __radius) continue;

                _ringHit.Add(__target);
                RobotSlamLayer __layer = _ring.LayerAt(__edge);
                if (__layer == RobotSlamLayer.None) continue;

                Vector3 __push = __distance > 0.001f ? __away / __distance : transform.forward;
                float __height = __target.Config != null ? __target.Config.capsuleHeight * __target.Size : 0f;
                Vector3 __point = __feet - __push * Mathf.Min(__itsRadius, __distance) + Vector3.up * (__height * 0.2f);

                // A Knockback Scale of 0 reads as a punch's (a RobotPunchInfo made without one has 0), so a Push Back of 0
                // is sent as a hair over it: no push.
                float __pushScale = Mathf.Max(NoPush, _ring.PushIn(__layer));

                if (__layer == RobotSlamLayer.Inner) _combat.LandShock(__target, __point, __push, __pushScale);
                else __target.StaggerBack(new RobotPunchInfo(_robot, __point, __push, __pushScale, RobotBlowKind.Weapon));
            }

            _targets.Clear();
        }

        private static Color BoltColour(Color __one, Color __other, float __brightness)
        {
            Color __colour = Color.Lerp(__one, __other, Random.value);
            __colour.a = __brightness;
            return __colour;
        }

        /// <summary>The copy of the burst, stopped, under a holder of its own on the robot's object (which stays at scale 1).</summary>
        private void MakeBurst()
        {
            if (_burst != null || _settings == null || _settings.slamBurstPrefab == null) return;

            var __holder = new GameObject("Hammer Slam Burst").transform;
            __holder.SetParent(transform, false);
            GameObject __copy = Instantiate(_settings.slamBurstPrefab, __holder);
            __copy.name = _settings.slamBurstPrefab.name;
            _burst = new SlamBurst(__copy);
        }

        /// <summary>Everything let go: for a robot switched off.</summary>
        private void Forget()
        {
            if (_requestedAt >= 0f) DropRequest();
            if (_downAsked && _animator != null && _animator.isActiveAndEnabled) _animator.ResetTrigger(SlamDownTrigger);
            _downAsked = false;
            _landPending = false;
            _ringGoing = false;
            _flashing = false;
            _ringHit.Clear();
            _bolts?.Clear();
            _ringArcs?.Clear();
            _boltsShowing = false;
            _ringShowing = false;
        }

        #endregion

        #region [ ===== Types ===== ]

        /// <summary>
        /// The copy of the burst: its object, its systems, and each system's fall and drag as made, as a hammer blow's burst
        /// is played (see OctoRobotHammerHitEffects): its particles fly faster with its scale and its fall and speed-squared
        /// drag do not, so they are scaled to match, keeping the shape of the throw at any size.
        /// </summary>
        private sealed class SlamBurst
        {
            private readonly Transform _root;
            private readonly ParticleSystem[] _systems;
            private readonly float[] _gravity;
            private readonly float[] _drag;

            public SlamBurst(GameObject __root)
            {
                _root = __root.transform;
                _systems = __root.GetComponentsInChildren<ParticleSystem>(true);
                _gravity = new float[_systems.Length];
                _drag = new float[_systems.Length];

                for (int __i = 0; __i < _systems.Length; __i++)
                {
                    _gravity[__i] = _systems[__i].main.gravityModifierMultiplier;
                    _drag[__i] = _systems[__i].limitVelocityOverLifetime.dragMultiplier;
                    _systems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            public void Play(Vector3 __at, Quaternion __turn, float __scale)
            {
                if (_root == null) return;

                _root.SetPositionAndRotation(__at, __turn);
                _root.localScale = Vector3.one * __scale;

                for (int __i = 0; __i < _systems.Length; __i++)
                {
                    ParticleSystem __system = _systems[__i];
                    if (__system == null) continue;

                    ParticleSystem.MainModule __main = __system.main;
                    __main.gravityModifierMultiplier = _gravity[__i] * __scale;

                    ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                    if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = _drag[__i] / __scale;

                    __system.Clear(false);
                    __system.Play(false);
                }
            }
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        /// <summary>
        /// Where each layer of the ring ends, round the robot's feet, at its size: Layer 1 red, Layer 2 orange, and Layer 3
        /// yellow, at the ring's Reach, as far as it spreads.
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            if (_settings == null) return;

            OctoRobot __robot = _robot != null ? _robot : GetComponent<OctoRobot>();
            float __size = __robot != null ? Mathf.Max(0.01f, __robot.Size) : 1f;
            Vector3 __centre = transform.position;

            DrawCircle(__centre, _settings.InnerLayerEnd * __size, new Color(1f, 0.3f, 0.25f, 0.9f));
            DrawCircle(__centre, _settings.MiddleLayerEnd * __size, new Color(1f, 0.6f, 0.2f, 0.9f));
            DrawCircle(__centre, _settings.ringReach * __size, new Color(1f, 0.9f, 0.3f, 0.9f));
        }

        private static void DrawCircle(Vector3 __centre, float __radius, Color __colour)
        {
            if (__radius <= 0f) return;

            Gizmos.color = __colour;
            const int Steps = 64;
            Vector3 __last = __centre + new Vector3(__radius, 0f, 0f);
            for (int __i = 1; __i <= Steps; __i++)
            {
                float __angle = __i * Mathf.PI * 2f / Steps;
                Vector3 __next = __centre + new Vector3(Mathf.Cos(__angle), 0f, Mathf.Sin(__angle)) * __radius;
                Gizmos.DrawLine(__last, __next);
                __last = __next;
            }
        }

        #endregion
    }
}
