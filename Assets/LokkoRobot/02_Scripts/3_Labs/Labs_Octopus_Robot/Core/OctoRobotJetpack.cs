using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>Where the jetpack is between glides (see <see cref="OctoRobotJetpack.Phase"/>).</summary>
    public enum JetpackPhase
    {
        /// <summary>Not gliding: it fires up on Circle, with what is left in the meter, which refills on the ground.</summary>
        Ready = 0,

        /// <summary>Gliding: the thrust on, the meter running down.</summary>
        Gliding = 1,

        /// <summary>Run dry in the air: falling as when let go early, until it lands.</summary>
        FlamedOut = 2,

        /// <summary>Down after running dry: the cooldown runs, the meter filling with it.</summary>
        Cooling = 3
    }

    /// <summary>
    /// The jetpack the player's robot can wear: on its back, switched off until the robot picks one up in the level (an
    /// <see cref="OctoRobotPowerUpPickup"/> set to Jetpack, beside the hammer's on the bridge into the Hammer Area). One of
    /// its power-ups (<see cref="OctoRobotPowerUp"/>): it has it along with the hammer, and keeps it through being
    /// destroyed and coming back, with a full meter.
    /// <para>
    /// Held, Circle glides on it: it fires up, off the ground or from a jump or a fall, and the robot is flown
    /// (<see cref="IRobotFlight"/>, through its motor) at the settings' Glide Height over the ground below it, looking
    /// ahead to rise before what is higher and sinking slowly where the ground drops away, so it glides across gaps. It is
    /// steered as on foot, faster and with more weight, and leans into the way it goes and banks into its turns, the body
    /// swinging about the jetpack (the hips turned about it after the Animator has posed them). A meter runs down as it
    /// glides: let go early, it drops as from a jump and keeps what is left, which refills on the ground; run dry, it
    /// flames out and drops the same way, landing as from a jump, and the cooldown runs before it can fire up again.
    /// A knockback, a stagger, a death, a Go To or the octopus getting out ends a glide, keeping the meter; a pause holds
    /// it as it is.
    /// </para>
    /// <para>
    /// The hammer is aimed and thrown in a glide as on the ground (L2, then R2: see OctoRobotHammerThrow). Meanwhile it glides
    /// on at the settings' Speed While Aiming, facing where the camera looks and turning to it as quickly as on foot. The
    /// camera's aim takes over from the glide's view as it comes in.
    /// </para>
    /// <para>
    /// Its effects are on <see cref="OctoRobotJetpackEffects"/> (read from here: <see cref="Thrust"/>, the events), its
    /// meter, drawn just above it, is <see cref="OctoRobotJetpackMeter"/>, and the camera pulls back and widens with
    /// <see cref="CameraWeight"/> (OctopusRobotPilot and OctoCameraEffectHandler). Its wings open and fold and the fan on its
    /// back spins with it on <see cref="OctoRobotJetpackRig"/>.
    /// There is no glide animation yet: it holds its jump's hang (see OctoRobotAnimationHandler).
    /// </para>
    /// </summary>
    [TypeInfoBox("The jetpack on the robot's back. Picked up in the level (a power-up pickup set to Jetpack), Circle glides " +
                 "on it. Its numbers are on its settings asset (OctoRobotJetpackSettings).")]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    public class OctoRobotJetpack : OctoRobotPowerUp, IRobotFlight
    {
        #region [ ===== Inspector Fields ===== ]

        [TitleGroup("Settings")]
        [Required, AssetsOnly, InlineEditor(InlineEditorObjectFieldModes.Foldout)]
        [Tooltip("The jetpack's settings: OctoRobotJetpackSettings.")]
        [SerializeField] private OctoRobotJetpackSettings _settings;

        [TitleGroup("On its back", "Shown once the robot picks the jetpack up (Tools > Octopus Robot > Add Jetpack)")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The jetpack's model, on the robot's back under the Jetpack Mount on its chest. Switched off until the " +
                 "robot picks a jetpack up. The body leans and banks about it.")]
        [SerializeField] private GameObject _model;

        [TitleGroup("On its back")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The mouth of the nozzle under the jetpack, pointing the way the flame goes (its forward): the thruster's " +
                 "effects are under it.")]
        [SerializeField] private Transform _nozzle;

        [TitleGroup("On its back")]
        [ChildGameObjectsOnly]
        [Tooltip("The tips of the jetpack's wings, where the streaks come off at speed.")]
        [SerializeField] private Transform[] _wingTips = new Transform[0];

        [TitleGroup("On its back")]
        [ChildGameObjectsOnly]
        [Tooltip("The top middle of the jetpack, on its back face: the meter is drawn just above it, turned to face the " +
                 "camera. With none, there is no meter.")]
        [SerializeField] private Transform _meterPoint;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How quickly its rise or fall takes up the speed the height asks for, in seconds of its own time: a little lag, for weight.</summary>
        private const float VerticalResponse = 0.12f;

        /// <summary>How long <see cref="GlideWeight"/> takes to come in as it takes off, and to go as the thrust stops, in seconds.</summary>
        private const float GlideWeightTime = 0.35f;

        /// <summary>A turn this fast at glide speed, in degrees a second, banks it all the way (the settings' Bank Into Turns).</summary>
        private const float FullBankTurn = 120f;

        /// <summary>How quickly the turn its bank goes by is followed, as a rate a second: a turn, not every twitch of the stick.</summary>
        private const float TurnRateSharpness = 8f;

        /// <summary>The ball the ground below is looked for with, as a share of its capsule's radius.</summary>
        private const float ProbeBallShare = 0.5f;

        /// <summary>How far past the glide height the ground below is looked for, in its heights: further down is a drop it glides over.</summary>
        private const float ProbeBeyond = 4f;

        /// <summary>
        /// With the settings' Ease times: the share of that time a speed or a lean is eased over (the smoothing time of a
        /// critically damped spring, which is all but there after about 2.4 of them).
        /// </summary>
        private const float EaseSmoothShare = 0.42f;

        #endregion

        #region [ ===== Private State ===== ]

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private OctoRobotHammerSlam _hammerSlam;
        private OctoRobotHammerThrow _hammerThrow;
        private OctoRobotJetpackMeter _meter;

        /// <summary>Until the glide button is let go, holding it does nothing: after a flame-out, an interrupted glide, or a press with too little in the meter.</summary>
        private bool _waitForRelease;

        private float _refillWait;
        private float _cooldownLeft;
        private float _bobTime;
        private bool _thrustSoundOn;

        // The camera's move to the glide's view, from 0 to 1, before it is smoothed (see CameraWeight).
        private float _cameraBlend;

        // The glide along the ground: how fast its speed is changing, kept from step to step.
        private Vector3 _planarEase;

        // The lean: where the top of the body tips to, as a level vector whose length is the angle in degrees, how fast
        // that is changing, the turn rate the bank goes by, and the way the robot faced on the last frame.
        private Vector3 _tilt;
        private Vector3 _tiltEase;
        private float _turnRate;
        private Vector3 _lastFacing;

        // The hips as the Animator posed them, put back before the next frame in case it does not pose them again.
        private Transform _hips;
        private Vector3 _hipsPosition;
        private Quaternion _hipsRotation;
        private bool _leanApplied;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The jetpack the camera follows: the last one picked up and switched on, on the player's robot. Null for none.</summary>
        public static OctoRobotJetpack Current { get; private set; }

        /// <summary>Which power-up this is: the jetpack.</summary>
        public override RobotPowerUp Kind => RobotPowerUp.Jetpack;

        /// <summary>The jetpack's settings.</summary>
        public OctoRobotJetpackSettings Settings => _settings;

        /// <summary>The jetpack's model on the robot's back.</summary>
        public Transform Model => _model != null ? _model.transform : null;

        /// <summary>The mouth of the nozzle, pointing the way the flame goes (its forward).</summary>
        public Transform Nozzle => _nozzle;

        /// <summary>The tips of its wings, where the streaks come off at speed.</summary>
        public Transform[] WingTips => _wingTips;

        /// <summary>Where it is between glides.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public JetpackPhase Phase { get; private set; }

        /// <summary>How much is in the meter, from 0 for empty to 1 for full.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1)]
        public float Fuel { get; private set; } = 1f;

        /// <summary>How far through the cooldown after running dry it is, from 0 as it lands to 1 as it is over; 1 when there is none.</summary>
        public float CooldownDone => Phase != JetpackPhase.Cooling || _settings == null || _settings.cooldown <= 0f
            ? 1f
            : 1f - Mathf.Clamp01(_cooldownLeft / _settings.cooldown);

        /// <summary>Whether the meter is low while it glides (the settings' Low At).</summary>
        public bool IsLow => Phase == JetpackPhase.Gliding && _settings != null && Fuel < _settings.lowAt;

        /// <summary>Whether the meter holds enough to fire up (the settings' Least To Start) and nothing is stopping it.</summary>
        public bool IsReady => Phase == JetpackPhase.Ready && _settings != null && Fuel >= _settings.leastToStart;

        /// <summary>How hard the thruster is firing: 1 while it glides, 0 otherwise. What the flame goes by.</summary>
        public float Thrust => Phase == JetpackPhase.Gliding ? 1f : 0f;

        /// <summary>How far into a glide it is, easing from 0 to 1 as it takes off and back as the thrust stops: what the meter's glow goes by.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1)]
        public float GlideWeight { get; private set; }

        /// <summary>
        /// How far the camera is into the glide's view, from 0 to 1: in over the settings' Ease In as it takes off, back out
        /// over Ease Out once the thrust stops, smoothed at both ends. What it pulls back by (Zoom Out, OctopusRobotPilot) and
        /// widens by (Widen By, OctoCameraEffectHandler).
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1)]
        public float CameraWeight => Mathf.SmoothStep(0f, 1f, _cameraBlend);

        /// <summary>
        /// How fast it is going along the ground against its glide speed, 0 to 1: 0 hovering on the spot, 1 at full glide
        /// speed or more. What the fan's spin goes by (OctoRobotJetpackRig).
        /// </summary>
        public float TravelShare
        {
            get
            {
                OctoRobot __robot = Robot;
                if (__robot == null || __robot.Motor == null || __robot.Config == null || _settings == null) return 0f;

                float __glideSpeed = _settings.glideSpeed * __robot.Config.maxGroundSpeed * __robot.Motor.Pace;
                if (__glideSpeed <= 0.01f) return 0f;

                return Mathf.Clamp01(Vector3.ProjectOnPlane(__robot.Motor.Velocity, Vector3.up).magnitude / __glideSpeed);
            }
        }

        /// <summary>How far below its feet the ground was on its last step of flight, in metres; infinity over nothing.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [SuffixLabel("m", true)]
        public float HeightOverGround { get; private set; } = float.PositiveInfinity;

        /// <summary>How high the ground right below its feet was on its last step of flight (world height); negative infinity over nothing.</summary>
        public float GroundBelow { get; private set; } = float.NegativeInfinity;

        /// <summary>Whether what was right below its feet on its last step of flight was water rather than ground.</summary>
        public bool IsOverWater { get; private set; }

        /// <summary>The robot's height (its capsule's), what the settings' heights go by; 0 without one.</summary>
        public float BodyHeight
        {
            get
            {
                OctoRobot __robot = Robot;
                KinematicCharacterController.KinematicCharacterMotor __character = __robot != null && __robot.Motor != null ? __robot.Motor.Motor : null;
                return __character != null && __character.Capsule != null ? __character.Capsule.height : 0f;
            }
        }

        /// <summary>
        /// Whether it is flying the robot now: while it glides (see <see cref="IRobotFlight"/>). Not once it has let go or
        /// run dry: then it falls as from a jump, and its landing is a landing from a fall (the dust, the stop).
        /// </summary>
        public bool IsFlying => Phase == JetpackPhase.Gliding && Robot != null && Robot.State == RobotState.Active;

        /// <summary>
        /// How sharply the robot turns while flying, against on foot: the settings' Turn; as on foot while it aims the hammer,
        /// so that it faces where the camera looks as quickly as it does on the ground.
        /// </summary>
        public float TurnShare => _settings == null || HammerAimed ? 1f : _settings.turnShare;

        /// <summary>Whether the robot is aiming or throwing its hammer (see OctoRobotHammerThrow.HoldsRobot): it glides slower meanwhile, facing where the camera looks.</summary>
        private bool HammerAimed => _hammerThrow != null && _hammerThrow.HoldsRobot;

        protected override bool IsSetUp => _settings != null && _model != null && _nozzle != null;

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised as the robot picks the jetpack up.</summary>
        public event Action<OctoRobotJetpack> PickedUp;

        /// <summary>Raised as it fires up into a glide.</summary>
        public event Action<OctoRobotJetpack> Ignited;

        /// <summary>Raised as a glide ends without running dry: let go, or interrupted.</summary>
        public event Action<OctoRobotJetpack> CutOut;

        /// <summary>Raised as the meter runs dry in the air.</summary>
        public event Action<OctoRobotJetpack> FlamedOut;

        /// <summary>Raised as the cooldown after running dry is over: it can fire up again.</summary>
        public event Action<OctoRobotJetpack> Readied;

        /// <summary>Raised as Circle is pressed with too little in the meter to fire up.</summary>
        public event Action<OctoRobotJetpack> Denied;

        /// <summary>Raised as any robot's jetpack fires up, for the camera.</summary>
        public static event Action<OctoRobotJetpack> AnyIgnited;

        /// <summary>Raised as any robot's jetpack runs dry in the air, for the camera.</summary>
        public static event Action<OctoRobotJetpack> AnyFlamedOut;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _hammerSlam = GetComponent<OctoRobotHammerSlam>();
            _hammerThrow = GetComponent<OctoRobotHammerThrow>();
            if (_model != null && !IsHeld) _model.SetActive(false);
        }

        // The meter just above the jetpack, for the player's robot only: made here, from the settings, so nothing is added
        // to the scene. It is not parented to the jetpack: it follows the jetpack, but turns to face the camera rather than
        // with the robot. It is hidden until the jetpack is picked up.
        private void Start()
        {
            OctoRobot __robot = Robot;
            if (_settings == null || _settings.meterPrefab == null || _meterPoint == null || __robot == null || __robot.Team != RobotTeam.Player) return;

            _meter = Instantiate(_settings.meterPrefab);
            _meter.name = _settings.meterPrefab.name;
            _meter.Bind(this, _meterPoint);
        }

        private void OnDestroy()
        {
            if (_meter != null) Destroy(_meter.gameObject);
        }

        // The motor is looked up here rather than through the robot, whose Awake may not have run yet.
        private void OnEnable()
        {
            OctoRobot __robot = Robot;
            if (__robot != null) __robot.Respawned += HandleRespawned;

            OctoRobotMotor __motor = GetComponent<OctoRobotMotor>();
            if (__motor != null) __motor.Flight = this;

            if (IsHeld) Current = this;
        }

        private void OnDisable()
        {
            RestoreLean();
            EndThrustSound();

            OctoRobot __robot = Robot;
            if (__robot != null) __robot.Respawned -= HandleRespawned;

            OctoRobotMotor __motor = GetComponent<OctoRobotMotor>();
            if (__motor != null && ReferenceEquals(__motor.Flight, this)) __motor.Flight = null;

            if (Phase == JetpackPhase.Gliding) Phase = JetpackPhase.Ready;
            GlideWeight = 0f;
            _cameraBlend = 0f;
            if (Current == this) Current = null;
        }

        private void Update()
        {
            RestoreLean();
            if (!IsHeld || _settings == null) return;

            OctoRobot __robot = Robot;
            OctoRobotMotor __motor = __robot != null ? __robot.Motor : null;
            if (__motor == null) return;

            // Paused: held as it is, rather than the button reading as let go.
            if (OctoHitStop.IsGamePaused) return;

            float __deltaTime = Time.deltaTime;
            bool __held = __robot.InputSource is IRobotGlideSource __glide && __glide.GlideHeld;
            if (!__held) _waitForRelease = false;

            bool __canFly = CanFly(__robot, __motor);
            switch (Phase)
            {
                case JetpackPhase.Gliding:
                    Fuel = Mathf.Max(0f, Fuel - __deltaTime / _settings.glideTime);
                    if (!__canFly) EndGlide(true);
                    else if (!__held) EndGlide(false);
                    else if (Fuel <= 0f) FlameOut();
                    break;

                case JetpackPhase.FlamedOut:
                    if (__motor.IsGrounded) StartCooldown();
                    break;

                case JetpackPhase.Cooling:
                    _cooldownLeft -= __deltaTime;
                    Fuel = CooldownDone;
                    if (_cooldownLeft <= 0f) BeReady();
                    break;

                default:
                    Refill(__motor, __deltaTime);
                    if (__held && !_waitForRelease && __canFly && !IsBusy(__robot))
                    {
                        if (Fuel >= _settings.leastToStart) Ignite(__motor);
                        else Deny();
                    }

                    break;
            }

            bool __gliding = Phase == JetpackPhase.Gliding;
            GlideWeight = Mathf.MoveTowards(GlideWeight, __gliding ? 1f : 0f, __deltaTime / GlideWeightTime);

            float __cameraTime = __gliding ? _settings.cameraEaseIn : _settings.cameraEaseOut;
            _cameraBlend = __cameraTime > 0f
                ? Mathf.MoveTowards(_cameraBlend, __gliding ? 1f : 0f, __deltaTime / __cameraTime)
                : (__gliding ? 1f : 0f);

            _bobTime += __deltaTime * __motor.Pace;
        }

        // After the Animator has posed the robot, and before its animation handler keeps it out of walls and measures it
        // (this runs ahead of it): the body leaned and banked about the jetpack.
        private void LateUpdate()
        {
            if (!IsHeld || _settings == null) return;

            OctoRobot __robot = Robot;
            OctoRobotMotor __motor = __robot != null ? __robot.Motor : null;
            if (__motor == null || _model == null) return;

            float __deltaTime = Time.deltaTime;
            Vector3 __tiltWanted = IsFlying ? TiltWanted(__robot, __motor, __deltaTime) : Vector3.zero;
            if (!IsFlying) _lastFacing = Vector3.zero;

            if (__deltaTime > 0f)
            {
                _tilt = Vector3.SmoothDamp(_tilt, __tiltWanted, ref _tiltEase, EaseSmoothShare * _settings.leanEase, Mathf.Infinity, __deltaTime);
            }

            if (_tilt.sqrMagnitude < 0.0001f)
            {
                _tilt = Vector3.zero;
                return;
            }

            Lean(__robot);
        }

        #endregion

        #region [ ===== IRobotFlight ===== ]

        /// <summary>
        /// The glide's velocity this step. Along the ground, eased towards the stick at glide speed (slower to stop than to
        /// start). Up and down, eased towards the glide height over the ground below and just ahead (water counts),
        /// rising no faster than the settings' Rise Speed and sinking no faster than their Sink Speed, with a slow bob.
        /// </summary>
        public Vector3 FlyVelocity(Vector3 __velocity, Vector3 __stick, float __deltaTime, float __pace)
        {
            OctoRobot __robot = Robot;
            KinematicCharacterController.KinematicCharacterMotor __character = __robot != null && __robot.Motor != null ? __robot.Motor.Motor : null;
            if (__character == null || _settings == null || __robot.Config == null) return __velocity;

            float __ownDeltaTime = __deltaTime * __pace;
            if (__ownDeltaTime <= 0f) return __velocity;

            Vector3 __up = __character.CharacterUp;
            float __height = __character.Capsule.height;
            Vector3 __planar = Vector3.ProjectOnPlane(__velocity, __up);
            float __vertical = Vector3.Dot(__velocity, __up);

            // Along the ground: towards the stick at glide speed, its own time's worth; slower while the hammer is aimed.
            float __speed = _settings.glideSpeed * __robot.Config.maxGroundSpeed * (HammerAimed ? _settings.speedWhileAiming : 1f);
            Vector3 __wanted = Vector3.ProjectOnPlane(__stick, __up) * (__speed * __pace);
            float __ease = __wanted.sqrMagnitude >= __planar.sqrMagnitude ? _settings.speedUpTime : _settings.slowDownTime;
            __planar = Vector3.SmoothDamp(__planar, __wanted, ref _planarEase, EaseSmoothShare * __ease, Mathf.Infinity, __ownDeltaTime);

            // Up and down.
            Vector3 __feet = __character.TransientPosition;
            float __ground = GroundHeight(__feet, __planar / __pace, __height, __character.Capsule.radius, __robot);
            HeightOverGround = float.IsNegativeInfinity(__ground) ? float.PositiveInfinity : Mathf.Max(0f, __feet.y - __ground);
            float __bob = _settings.bobHeight * 0.01f * __height * Mathf.Sin(2f * Mathf.PI * _bobTime / Mathf.Max(0.1f, _settings.bobEvery));
            float __toGo = __ground + _settings.glideHeight * __height + __bob - __feet.y;
            float __rise = Mathf.Clamp(__toGo / _settings.heightEase * __pace, -_settings.sinkSpeed * __height * __pace,
                _settings.riseSpeed * __height * __pace);

            __vertical = Mathf.Lerp(__vertical, __rise, 1f - Mathf.Exp(-__ownDeltaTime / VerticalResponse));
            return __planar + __up * __vertical;
        }

        /// <summary>A knockback or a teleport has taken the robot over: a glide is over, keeping the meter.</summary>
        public void Interrupt()
        {
            if (Phase == JetpackPhase.Gliding) EndGlide(true);
        }

        #endregion

        #region [ ===== Protected Methods ===== ]

        protected override void Take()
        {
            IsHeld = true;
            _model.SetActive(true);
            ResetMeter();
            if (isActiveAndEnabled) Current = this;
            PickedUp?.Invoke(this);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Whether it can fly the robot now: being driven, and not knocked about, going down or run on another machine.</summary>
        private static bool CanFly(OctoRobot __robot, OctoRobotMotor __motor)
        {
            return __robot.State == RobotState.Active && __robot.InputSource != null && !__robot.IsNetworkFollower &&
                   !__motor.IsShoved && !__motor.IsKnockedAbout && !__motor.IsGoingDown;
        }

        /// <summary>
        /// Whether it is busy with something that holds it where it stands: the hammer's power slam, or a turn on the spot.
        /// Aiming and throwing the hammer are not: it fires up and glides on while it aims.
        /// </summary>
        private bool IsBusy(OctoRobot __robot)
        {
            return __robot.IsTurningInPlace || (_hammerSlam != null && _hammerSlam.IsSlamming);
        }

        private void Ignite(OctoRobotMotor __motor)
        {
            Phase = JetpackPhase.Gliding;
            _planarEase = Vector3.zero;
            __motor.TakeOff();
            StartThrustSound();

            Ignited?.Invoke(this);
            AnyIgnited?.Invoke(this);
        }

        /// <summary>A glide over without running dry: let go, or, <paramref name="__interrupted"/>, taken over by something else.</summary>
        private void EndGlide(bool __interrupted)
        {
            Phase = JetpackPhase.Ready;
            _refillWait = _settings != null ? _settings.refillDelay : 0f;
            if (__interrupted) _waitForRelease = true;
            EndThrustSound();

            CutOut?.Invoke(this);
        }

        /// <summary>
        /// Run dry in the air: the thrust stops and it falls from there as when let go early (the motor's own fall, so the
        /// landing has its dust and its stop); the cooldown starts as it lands.
        /// </summary>
        private void FlameOut()
        {
            Phase = JetpackPhase.FlamedOut;
            Fuel = 0f;
            _waitForRelease = true;
            EndThrustSound();

            FlamedOut?.Invoke(this);
            AnyFlamedOut?.Invoke(this);
        }

        private void StartCooldown()
        {
            Phase = JetpackPhase.Cooling;
            Fuel = 0f;
            _cooldownLeft = _settings != null ? _settings.cooldown : 0f;
            if (_cooldownLeft <= 0f) BeReady();
        }

        private void BeReady()
        {
            Phase = JetpackPhase.Ready;
            Fuel = 1f;
            _cooldownLeft = 0f;
            Readied?.Invoke(this);
        }

        private void Deny()
        {
            _waitForRelease = true;
            Denied?.Invoke(this);
        }

        /// <summary>The meter refilling between glides: on the ground (or anywhere, with the settings' Refills In The Air), after their Refill Delay.</summary>
        private void Refill(OctoRobotMotor __motor, float __deltaTime)
        {
            if (Fuel >= 1f) return;

            if (!__motor.IsGrounded && !_settings.refillsInAir)
            {
                _refillWait = _settings.refillDelay;
                return;
            }

            if (_refillWait > 0f)
            {
                _refillWait -= __deltaTime;
                return;
            }

            Fuel = Mathf.Min(1f, Fuel + __deltaTime / _settings.refillTime);
        }

        /// <summary>A full meter, nothing under way: picked up, and come back after being destroyed.</summary>
        private void ResetMeter()
        {
            if (Phase == JetpackPhase.Gliding) CutOut?.Invoke(this);

            Phase = JetpackPhase.Ready;
            Fuel = 1f;
            _cooldownLeft = 0f;
            _refillWait = 0f;
            _waitForRelease = true;
            GlideWeight = 0f;
            _cameraBlend = 0f;
            EndThrustSound();
        }

        private void HandleRespawned(OctoRobot __robot)
        {
            if (IsHeld) ResetMeter();
        }

        /// <summary>
        /// The height of the ground under the robot to glide over: the higher of what is below its feet and what is below
        /// where it will be after the settings' Look Ahead, and the top of any water there. Negative infinity over nothing
        /// within reach.
        /// </summary>
        private float GroundHeight(Vector3 __feet, Vector3 __planarVelocity, float __height, float __radius, OctoRobot __robot)
        {
            float __below = ProbeGround(__feet, __height, __radius, __robot, out bool __overWater);
            GroundBelow = __below;
            IsOverWater = __overWater;
            if (_settings.lookAhead <= 0f || __planarVelocity.sqrMagnitude < 0.01f) return __below;

            return Mathf.Max(__below, ProbeGround(__feet + __planarVelocity * _settings.lookAhead, __height, __radius, __robot, out _));
        }

        /// <summary>
        /// The top of what it can stand on, or of water, below <paramref name="__at"/>, looked for from as high as its head:
        /// a ball cast straight down, not stopped by the robot itself or by any robot. Negative infinity over nothing within
        /// reach. <paramref name="__overWater"/>: the top is water's.
        /// </summary>
        private float ProbeGround(Vector3 __at, float __height, float __radius, OctoRobot __robot, out bool __overWater)
        {
            __overWater = false;
            Vector3 __from = __at + Vector3.up * __height;
            float __ball = Mathf.Max(0.01f, __radius * ProbeBallShare);
            float __length = __height * (1f + _settings.glideHeight + ProbeBeyond);
            float __best = float.NegativeInfinity;

            int __count = Physics.SphereCastNonAlloc(__from, __ball, Vector3.down, Hits, __length, __robot.Config.standOnLayers,
                QueryTriggerInteraction.Ignore);
            float __nearest = float.PositiveInfinity;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = Hits[__i];

                // Already touching at the start (what it is inside, or its own parts) says nothing of below.
                if (__hit.collider == null || __hit.distance <= 0f || __hit.distance >= __nearest) continue;
                if (__hit.collider.transform.IsChildOf(__robot.transform) || OctoRobot.IsRobotBody(__hit.collider)) continue;

                __nearest = __hit.distance;
                __best = __hit.point.y;
            }

            if (_settings.waterLayers.value != 0 &&
                Physics.Raycast(__from, Vector3.down, out RaycastHit __water, __length, _settings.waterLayers, QueryTriggerInteraction.Collide) &&
                __water.point.y > __best)
            {
                __best = __water.point.y;
                __overWater = true;
            }

            return __best;
        }

        /// <summary>
        /// Where the top of the body is to tip to while it flies, as a level vector whose length is the angle in degrees:
        /// into the way it goes, as far as it is up to glide speed, and into the way it is turning.
        /// </summary>
        private Vector3 TiltWanted(OctoRobot __robot, OctoRobotMotor __motor, float __deltaTime)
        {
            Vector3 __facing = Vector3.ProjectOnPlane(__robot.transform.forward, Vector3.up);
            if (__facing.sqrMagnitude < 0.0001f) return Vector3.zero;
            __facing.Normalize();

            float __turn = 0f;
            if (_lastFacing != Vector3.zero && __deltaTime > 0f) __turn = Vector3.SignedAngle(_lastFacing, __facing, Vector3.up) / __deltaTime;
            _lastFacing = __facing;
            _turnRate = Mathf.Lerp(_turnRate, __turn, 1f - Mathf.Exp(-TurnRateSharpness * __deltaTime));

            float __glideSpeed = Mathf.Max(0.01f, _settings.glideSpeed * __robot.Config.maxGroundSpeed * __motor.Pace);
            Vector3 __travel = Vector3.ProjectOnPlane(__motor.Velocity, Vector3.up) / __glideSpeed;
            __travel = Vector3.ClampMagnitude(__travel, 1f);

            Vector3 __right = Vector3.Cross(Vector3.up, __facing);
            float __bank = Mathf.Clamp(_turnRate / FullBankTurn, -1f, 1f) * __travel.magnitude * _settings.bankIntoTurns;
            return __travel * _settings.leanForward + __right * __bank;
        }

        /// <summary>
        /// Leans the posed body by <see cref="_tilt"/>: its hips, and all of it with them, turned about the jetpack, so it
        /// tips and the legs swing out behind. Put back before the next frame (<see cref="RestoreLean"/>).
        /// </summary>
        private void Lean(OctoRobot __robot)
        {
            if (_hips == null)
            {
                Animator __animator = __robot.Animation != null ? __robot.Animation.Animator : null;
                if (__animator == null || !__animator.isHuman) return;

                _hips = __animator.GetBoneTransform(HumanBodyBones.Hips);
                if (_hips == null) return;
            }

            float __angle = _tilt.magnitude;
            Vector3 __axis = Vector3.Cross(Vector3.up, _tilt / __angle);
            Quaternion __turn = Quaternion.AngleAxis(__angle, __axis);
            Vector3 __pivot = _model.transform.position;

            _hipsPosition = _hips.localPosition;
            _hipsRotation = _hips.localRotation;
            _leanApplied = true;
            _hips.SetPositionAndRotation(__pivot + __turn * (_hips.position - __pivot), __turn * _hips.rotation);
        }

        /// <summary>The hips back as the Animator posed them, in case it does not pose them again before they are leaned anew.</summary>
        private void RestoreLean()
        {
            if (!_leanApplied) return;

            _leanApplied = false;
            if (_hips == null) return;

            _hips.localPosition = _hipsPosition;
            _hips.localRotation = _hipsRotation;
        }

        private void StartThrustSound()
        {
            if (_thrustSoundOn || _settings == null || _settings.thrustSound == null) return;

            _thrustSoundOn = true;
            _settings.thrustSound.Raise(true);
        }

        private void EndThrustSound()
        {
            if (!_thrustSoundOn) return;

            _thrustSoundOn = false;
            if (_settings != null && _settings.thrustSound != null) _settings.thrustSound.Raise(false);
        }

        #endregion

        #region [ ===== Inspector Buttons ===== ]

        [Button("Give Jetpack (Cheat)", ButtonSizes.Medium, Icon = SdfIconType.Wind), DisableInEditorMode]
        [PropertyTooltip("Play mode: puts the jetpack on the robot's back without going to the bridge for it.")]
        private void GiveJetpackCheat()
        {
            if (!IsHeld && IsSetUp) Take();
        }

        [Button("Fill The Meter (Cheat)", ButtonSizes.Medium, Icon = SdfIconType.BatteryFull), DisableInEditorMode]
        [PropertyTooltip("Play mode: a full meter, any cooldown over.")]
        private void FillMeterCheat()
        {
            if (!IsHeld) return;

            if (Phase == JetpackPhase.Gliding) Fuel = 1f;
            else BeReady();
        }

        #endregion
    }
}
