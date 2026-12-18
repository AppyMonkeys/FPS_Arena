using System.Collections.Generic;
using Octo.Robot.Pogo;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace Octo.Robot
{
    /// <summary>
    /// Throwing the hammer, on the player's robot, beside <see cref="OctoRobotHammer"/>. With the hammer in hand and the robot
    /// on the ground or gliding on its jetpack (it glides on meanwhile, slower: see OctoRobotJetpack), hold the aim button
    /// (L2; the right mouse button) and the camera eases in over the robot's shoulder, a
    /// crosshair shows (a ring with a dot in it, red while it is on an enemy: see <see cref="IsOnEnemy"/>), and the robot
    /// stands drawn back with the hammer, turned the way the camera looks (the HammerAim state on the Upper Body layer).
    /// Press punch (R2; F) and it throws (HammerThrow): the hammer leaves the hand as the arm snaps forward (the frame that
    /// state reports: see <see cref="OctoRobotHammerThrowStateBehaviour"/>) and flies, spinning end over end, towards
    /// whatever is under the crosshair, out to its Range. The first thing its head meets turns it back: a red robot, a pogo,
    /// a glass block or a spiked ball takes a blow of the hammer
    /// (<see cref="OctoRobotCombat.LandThrownBlow"/>, with a hit stop, the hammer's electric burst and the hit sound), the
    /// level's floors and walls the burst only. Then it flies back to the hand, bowing out to one side, hitting what it
    /// passes on the way (Hits On The Way Back), and the robot holds its hand out for it (HammerRecall), timed so that the
    /// hammer reaches the hand on the frame the animation catches it.
    /// <para>
    /// The real hammer flies, not a copy, so its electricity (<see cref="OctoRobotHammerElectricity"/>) goes with it. While it
    /// is away the robot punches with its fists and walks as with nothing in its hands; the camera stays in for as long as the
    /// aim button is held, so that the hammer caught with it held is aimed again at once. It comes back into the hand at once
    /// if the robot is destroyed or left, if it ends up more than twice its Range away (a jump across the level), or after
    /// five seconds; and without the catch animation if the robot cannot play it (reeling, say) when the hammer arrives.
    /// </para>
    /// <para>
    /// With the settings' Zoom In To Aim off, there is no aiming and no zoom: the crosshair is on the screen all the time
    /// the robot is driven with its hammer, raised to Crosshair Height so that it sits clear of the robot (the camera looks
    /// at the top of its head), and a press of the aim button (L2; the right mouse button) throws at once at what is under
    /// it, the arms drawing the hammer back on their way into the throw. Held, it throws once. A press while the arms
    /// finish a punch or a swing waits for them, up to a second. Everything after the throw starts is as above; the camera
    /// stays as it is.
    /// </para>
    /// <para>
    /// With the settings' Aim Assist on, the crosshair locks onto an enemy near it: one whose middle comes within Lock-On
    /// Area of where the crosshair sits on the screen, within Lock-On Range of the robot and in clear sight. It slides onto
    /// that middle, follows it, and a throw goes there (see <see cref="LockedOn"/>).
    /// </para>
    /// <para>
    /// Its values are on the hammer's settings asset (<see cref="OctoRobotHammerSettings"/>, its Throw tab). The camera's
    /// side of the aim is <c>OctoCameraEffectHandler</c>'s, which reads <see cref="Current"/>.
    /// </para>
    /// </summary>
    [TypeInfoBox("Throwing the hammer: hold L2 (the right mouse button) with the hammer in hand to aim, and press R2 (F) to " +
                 "throw; or, with the settings' Zoom In To Aim off, press L2 (the right mouse button) to throw at once, no zoom, the crosshair " +
                 "always up. It flies to what the crosshair is on, out to its Range, hits the first thing it meets and comes " +
                 "back to the hand. Its values are on the hammer's settings asset, on its Throw tab.")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(OctoRobotHammer))]
    [DefaultExecutionOrder(1000)]
    public class OctoRobotHammerThrow : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>The bool held on while aiming, the triggers that throw and call back, and their states, on the Upper Body layer (Tools > Octopus Robot > Add Hammer).</summary>
        public const string AimParameterName = "HammerAim";
        public const string ThrowTriggerName = "HammerThrow";
        public const string RecallTriggerName = "HammerRecall";
        public const string AimStateName = "HammerAim";
        public const string ThrowStateName = "HammerThrow";
        public const string RecallStateName = "HammerRecall";

        private const string UpperBodyLayerName = "Upper Body";
        private const string PunchPaceParameterName = "PunchPace";

        /// <summary>The Upper Body layer's resting state, the arms as the legs carry them.</summary>
        private const string RestStateName = "Empty";

        private static readonly int AimParameter = Animator.StringToHash(AimParameterName);
        private static readonly int ThrowTrigger = Animator.StringToHash(ThrowTriggerName);
        private static readonly int RecallTrigger = Animator.StringToHash(RecallTriggerName);
        private static readonly int AimState = Animator.StringToHash(AimStateName);
        private static readonly int ThrowState = Animator.StringToHash(ThrowStateName);
        private static readonly int RecallState = Animator.StringToHash(RecallStateName);
        private static readonly int RestState = Animator.StringToHash(RestStateName);
        private static readonly int PunchPaceParameter = Animator.StringToHash(PunchPaceParameterName);

        /// <summary>What a thrown head can land a blow on: the player layer (7) and the NPC layer (11), as a punch can.</summary>
        private const int TargetLayers = (1 << 7) | (1 << 11);

        /// <summary>How long a throw asked for waits for the arms to start it before it is dropped, in seconds.</summary>
        private const float RequestLifetime = 0.3f;

        /// <summary>
        /// How long a throw asked for with a press of L2 (Zoom In To Aim off) waits for the arms to finish a punch or a swing, which have no way
        /// into the throw, before it is dropped, in seconds.
        /// </summary>
        private const float TapWaitsForArms = 1f;

        /// <summary>The longest the hammer is away before it is put back in the hand at once, in seconds.</summary>
        private const float LongestAway = 5f;

        /// <summary>How far away, in Ranges, the hammer is put back in the hand at once: the robot has jumped across the level.</summary>
        private const float FurthestAway = 2f;

        /// <summary>How long the hammer waits in the hand for the recall's catch frame before it is caught anyway, in seconds.</summary>
        private const float CatchLate = 0.25f;

        /// <summary>Over how long before the catch the spinning hammer turns to sit in the hand as it is held, in seconds.</summary>
        private const float TurnToHandSeconds = 0.15f;

        /// <summary>
        /// From what share of the way home the arc comes down to the hand's own height; before it, towards the highest the hand
        /// has been since the hammer turned, at least where it left the hand, as the arm hangs low on the way and swings up for
        /// the recall (see FlyBack).
        /// </summary>
        private const float HandHeightFrom = 0.8f;

        /// <summary>
        /// Where on the way home the arc is at its top: 90% of the way, so it climbs gently out of the turn and drops into the
        /// hand at the end. Sooner, it has to climb steeply where it turns, which jerks (seen in Play); later, the drop is
        /// squeezed into the last few frames and it plunges into the hand (at 100% it could not come down at all).
        /// </summary>
        private const float HighestAt = 0.9f;

        /// <summary>What Arc Upwards 1 is, as a share of the way home: its top a tenth of the way home up.</summary>
        private const float ArcUpwardsPerOne = 0.1f;

        /// <summary>
        /// How fast a Vertical or Horizontal Spin Style turns the hammer into the plane it spins in once it has left the hand,
        /// in degrees a second: at most a quarter turn, so it spins cleanly within a tenth of a second.
        /// </summary>
        private const float IntoSpinPlaneDegreesPerSecond = 900f;

        /// <summary>The most colliders one frame's sweep of the head takes in.</summary>
        private const int MostHits = 32;

        /// <summary>The most of the robot's own colliders the crosshair's line steps past before it gives up (see UnderCrosshair).</summary>
        private const int MostOwnPartsUnderCrosshair = 16;

        /// <summary>How far past one of the robot's own colliders the crosshair's line starts again, in metres.</summary>
        private const float StepPastOwnPart = 0.01f;

        /// <summary>
        /// How much wider than Lock-On Area the circle is that an enemy the crosshair is locked onto must leave to let it go,
        /// so that one on the area's edge doesn't lock on and let go frame after frame.
        /// </summary>
        private const float KeepLockShare = 1.25f;

        /// <summary>The screen height the settings' sizes in pixels are given at.</summary>
        private const float ReferenceScreenHeight = 1080f;

        /// <summary>How the ring showing Lock-On Area is drawn (the settings' Show Area): thin and faint, under the crosshair.</summary>
        private const float AreaRingWidth = 1.5f;
        private static readonly Color AreaRingColour = new Color(1f, 1f, 1f, 0.35f);

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Settings", "Every value of the throw is on the asset, on its Throw tab")]
        [Required("The throw needs the hammer's settings asset: OctoRobotHammerSettings.")]
        [AssetsOnly]
        [InlineEditor]
        [Tooltip("The hammer's settings, OctoRobotHammerSettings: the throw's values are on its Throw tab.")]
        private OctoRobotHammerSettings _settings;

        #endregion

        #region [ ===== Static ===== ]

        /// <summary>The throw of the robot the player drives, for the camera's aim (OctoCameraEffectHandler): the last one switched on.</summary>
        public static OctoRobotHammerThrow Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        /// <summary>Where the hammer is in a throw.</summary>
        private enum Phase
        {
            /// <summary>In the hand, aimed or not.</summary>
            InHand,

            /// <summary>Thrown: the arms are starting the throw, the hammer not let go yet.</summary>
            Throwing,

            /// <summary>Flying out, to its Range or to the first thing it meets.</summary>
            Out,

            /// <summary>Flying back to the hand.</summary>
            Back
        }

        private OctoRobot _robot;
        private OctoRobotHammer _hammer;
        private OctoRobotCombat _combat;
        private OctoRobotHammerSlam _slam;
        private OctoRobotHammerHitEffects _hitEffects;
        private OctoRobotEffects _effects;

        private Animator _animator;
        private int _upperLayer = -1;
        private bool _parametersRead;
        private bool _hasParameters;
        private bool _hasPunchPace;

        /// <summary>The catch's time in the recall, in seconds at a pace of 1 (from its state's reporter); below 0 until found.</summary>
        private float _catchSeconds = -1f;

        private Phase _phase = Phase.InHand;
        private bool _aiming;
        private bool _punchWas;

        /// <summary>When the throw was asked for, in game time.</summary>
        private float _requestedAt = -1f;

        // Reported by the states this frame, acted on once the robot is posed.
        private bool _releasePending;
        private bool _catchPending;

        // The flight: where the middle of the head is drawn; the height it left the hand at; out, the way it flies, how far it
        // has gone and may go; back, its place on the straight way home (the arc is laid over that), the side the arc bows
        // to, the height it turned at, the highest the hand has been since (at least where it left it) and how far it has come.
        private Vector3 _head;
        private float _releaseHeight;
        private Vector3 _way;
        private float _travelled;
        private float _range;
        private Vector3 _home;
        private Vector3 _side;
        private float _turnHeight;
        private float _handHighest;
        private float _cameBack;
        private Quaternion _turn = Quaternion.identity;
        private float _awayFor;

        /// <summary>The recall has been asked for, and the hammer is timed to reach the hand at <see cref="_catchAt"/>, in game time.</summary>
        private bool _recalled;
        private float _catchAt;

        /// <summary>What this throw has landed a blow on: each once.</summary>
        private readonly HashSet<IRobotPunchable> _struck = new HashSet<IRobotPunchable>();
        private readonly RaycastHit[] _hits = new RaycastHit[MostHits];

        // The camera's aim, 0 to 1, and the way the robot is turned while it aims.
        private float _aimWeight;
        private Vector3 _faceWay;

        // With Zoom In To Aim off: the aim button as it was, when a press of it asked for a throw still waiting for the arms
        // (below 0 for none), and how far the crosshair, always up, is shown, 0 to 1.
        private bool _aimWas;
        private float _tapAt = -1f;
        private float _upWeight;

        // The crosshair: its copy, faded as a whole, its shape, sized, its ring and dot, drawn as the settings say, and its
        // parts, coloured; and whether it is on an enemy.
        private CanvasGroup _crosshair;
        private RectTransform _crosshairShape;
        private OctoRobotCrosshairGraphic _crosshairGraphic;
        private Graphic[] _crosshairParts = new Graphic[0];
        private bool _onEnemy;

        // The aim assist: the enemy the crosshair is locked onto (a red robot or a pogo; null for none), where on the screen
        // the crosshair is drawn (sliding onto it and back) and how fast it is sliding, whether it has been put anywhere since
        // it last showed, its canvas, and the faint ring showing Lock-On Area (Show Area), made when first wanted.
        private Component _lockedOn;
        private Vector2 _crosshairAt;
        private Vector2 _crosshairSlide;
        private bool _crosshairPlaced;
        private Canvas _crosshairCanvas;
        private RectTransform _areaRing;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The hammer's settings asset this reads.</summary>
        public OctoRobotHammerSettings Settings => _settings;

        /// <summary>The robot it is on.</summary>
        public OctoRobot Robot => _robot;

        /// <summary>Whether the robot is aiming the hammer: the arms drawn back with it, the robot standing turned the camera's way.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool IsAiming => _aiming;

        /// <summary>Whether the robot is throwing: the throw asked for, or its arms in it, until they are done.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool IsThrowing => _phase == Phase.Throwing || InThrowState;

        /// <summary>Whether the punch button is the throw's now, not a swing's or a punch's: while aiming and throwing (see OctoRobotCombat).</summary>
        public bool HoldsPunches => _aiming || IsThrowing;

        /// <summary>Whether the robot stands where it is (gliding on, slower, in a glide), turned <see cref="FaceWay"/>: while aiming and throwing (see OctoRobot).</summary>
        public bool HoldsRobot => _robot != null && _robot.State == RobotState.Active && (_aiming || IsThrowing);

        /// <summary>The way the robot turns while it aims and throws: the camera's, level with the ground.</summary>
        public Vector3 FaceWay => _faceWay;

        /// <summary>
        /// How far the camera is in over the shoulder, 0 to 1, eased (see OctoCameraEffectHandler); the crosshair shows as
        /// much. Always 0 with Zoom In To Aim off.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1)]
        public float AimWeight => Mathf.SmoothStep(0f, 1f, _aimWeight);

        /// <summary>
        /// Whether a throw is aimed with the camera zoomed in (hold L2, press R2), not thrown at once with a press of L2 and
        /// the crosshair always up: the settings' Zoom In To Aim.
        /// </summary>
        public bool ZoomsIn => _settings == null || _settings.zoomInToAim;

        /// <summary>
        /// How far the crosshair is shown, 0 to 1: as far as the camera is in, zoomed in; with Zoom In To Aim off, all the
        /// time the robot is driven with its hammer, eased in and out (Blend In and Out).
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1)]
        public float CrosshairWeight => Mathf.Max(AimWeight, Mathf.SmoothStep(0f, 1f, _upWeight));

        /// <summary>
        /// Where the crosshair is on the screen, up from its bottom as a share of its height: the middle, zoomed in (the
        /// camera is over the shoulder then); with Zoom In To Aim off, Crosshair Height, clear above the robot. A throw
        /// goes to what is under it.
        /// </summary>
        public float CrosshairHeight => ZoomsIn ? 0.5f : Mathf.Clamp(_settings.quickThrowCrosshairHeight, 0.05f, 0.95f);

        /// <summary>
        /// Whether the crosshair is on an enemy, and so drawn in the settings' On An Enemy colour (red): the first thing under
        /// the crosshair past the hand, however far, is a red robot in the fight or a pogo still alive (see
        /// <see cref="IsEnemy"/>). Only while the crosshair shows.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Crosshair On An Enemy")]
        public bool IsOnEnemy => _onEnemy;

        /// <summary>
        /// The enemy the aim assist has locked the crosshair onto (a red robot or a pogo), or null: the crosshair slides onto
        /// its middle and a throw goes there (see TickLockOn). Only while the crosshair shows.
        /// </summary>
        public Component LockedOn => _lockedOn;

        /// <summary>The enemy the crosshair is locked onto, for the Inspector.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Crosshair Locked On")]
        private string LockedOnName => _lockedOn != null ? _lockedOn.name : "none";

        /// <summary>Where the crosshair sits with nothing locked on, as shares of the screen's width and height: across its middle, at <see cref="CrosshairHeight"/>.</summary>
        private Vector2 RestAt => new Vector2(0.5f, CrosshairHeight);

        /// <summary>Whether the aim assist locks the crosshair onto enemies near it: the settings' Aim Assist, with an area and a range.</summary>
        private bool AssistsAim => _settings != null && _settings.aimAssist && _settings.aimAssistArea > 0f && _settings.aimAssistRange > 0f;

        /// <summary>Where the hammer is in a throw, for the Inspector.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Hammer")]
        private string PhaseName => _phase.ToString();

        /// <summary>The level's floors and walls, which stop the hammer on its way out and the camera's move over the shoulder.</summary>
        public LayerMask WorldLayers => 1 | (_robot != null && _robot.Config != null ? (int)_robot.Config.standOnLayers : 0);

        /// <summary>Everything a thrown head is swept against: what it can land a blow on, and the level.</summary>
        private int HitLayers => TargetLayers | WorldLayers;

        /// <summary>Whether the arms are in the throw, or on their way into it.</summary>
        private bool InThrowState
        {
            get
            {
                if (_animator == null || _upperLayer < 0 || !_animator.isActiveAndEnabled) return false;
                if (_animator.GetCurrentAnimatorStateInfo(_upperLayer).shortNameHash == ThrowState) return true;

                return _animator.IsInTransition(_upperLayer) && _animator.GetNextAnimatorStateInfo(_upperLayer).shortNameHash == ThrowState;
            }
        }

        /// <summary>
        /// Whether it can start aiming, or a throw with a press of L2: driven, on the ground or flown on its jetpack (a glide,
        /// or the way down after it runs dry), the hammer in hand, not turning on the spot, slamming or throwing.
        /// </summary>
        private bool CanStartAiming => CanKeepAiming && _robot.Motor != null && (_robot.Motor.IsGrounded || _robot.Motor.IsFlying) &&
                                       !_robot.IsTurningInPlace && !(_slam != null && _slam.IsSlamming);

        /// <summary>
        /// Whether the arms can go into the aim, and so into a throw, now: the Upper Body layer at rest, in the recall or in
        /// the aim, and in no transition. A punch or a swing has no way into the aim, so it plays out first; and the throw
        /// asked for while the arms blend into rest would wait out that blend as well as the aim's.
        /// </summary>
        private bool ArmsFree
        {
            get
            {
                if (_animator == null || _upperLayer < 0 || !_animator.isActiveAndEnabled || _animator.IsInTransition(_upperLayer))
                {
                    return false;
                }

                int __now = _animator.GetCurrentAnimatorStateInfo(_upperLayer).shortNameHash;
                return __now == RestState || __now == RecallState || __now == AimState;
            }
        }

        /// <summary>Whether it can go on aiming: driven, the hammer in hand, and the arms there to aim it.</summary>
        private bool CanKeepAiming => _robot.State == RobotState.Active && _hammer.IsInHand && _phase == Phase.InHand && _hasParameters &&
                                      _upperLayer >= 0 && _animator != null && _animator.isActiveAndEnabled;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// A moment of the throw has come, from its state (see <see cref="OctoRobotHammerThrowStateBehaviour"/>): the hammer
        /// leaves the hand, or comes back into it. Acted on once the robot is posed this frame.
        /// </summary>
        public void Reached(HammerThrowMoment __moment)
        {
            if (__moment == HammerThrowMoment.Release) _releasePending = true;
            else _catchPending = true;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _hammer = GetComponent<OctoRobotHammer>();
            _combat = GetComponent<OctoRobotCombat>();
            _slam = GetComponent<OctoRobotHammerSlam>();
            _hitEffects = GetComponentInChildren<OctoRobotHammerHitEffects>(true);
            _effects = GetComponent<OctoRobotEffects>();
        }

        private void OnEnable()
        {
            Current = this;
        }

        private void Start()
        {
            MakeCrosshair();
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
            Forget();
        }

        private void Update()
        {
            if (_robot == null || _hammer == null || _settings == null) return;

            FindAnimator();

            // Back in the hand at once: the robot destroyed or left, the hammer gone too far or away too long, or left away
            // when the robot was switched off (see Forget).
            if (_hammer.IsThrown && (_phase == Phase.InHand || MustComeBackNow())) Catch();

            IRobotInputSource __source = _robot.InputSource;
            bool __zoomsIn = ZoomsIn;
            bool __aimHeld = __zoomsIn && __source is IRobotAimSource __aim && __aim.AimHeld;
            bool __punch = __source != null && __source.PunchHeld;
            bool __tapped = AimPressed(__source) && !__zoomsIn;

            // The arms drawn back while the button is held; held there through a throw on its way until the hammer leaves.
            bool __aiming = _phase == Phase.Throwing
                ? _hammer.IsInHand
                : __aimHeld && (_aiming ? CanKeepAiming : CanStartAiming);
            SetAiming(__aiming);

            // With Zoom In To Aim off, a press of the aim button asks for a throw. It waits, as long as Tap Waits For Arms,
            // for the arms to finish a punch or a swing; dropped if the robot can no longer throw meanwhile.
            if (__tapped && _phase == Phase.InHand && CanStartAiming) _tapAt = Time.time;
            if (_tapAt >= 0f && (_phase != Phase.InHand || !CanStartAiming || Time.time - _tapAt > TapWaitsForArms)) _tapAt = -1f;

            // Punch pressed while aiming: thrown. A tap's throw, once the arms are free: thrown at once, the arms drawing
            // the hammer back on their way into the throw (its state is reached only through the aim's).
            if (_phase == Phase.InHand)
            {
                if (_aiming && __punch && !_punchWas)
                {
                    RequestThrow();
                }
                else if (_tapAt >= 0f && ArmsFree)
                {
                    _tapAt = -1f;
                    RequestThrow();
                    SetAiming(true);
                }
            }

            _punchWas = __punch;

            // A throw that never got going, or was cut short before the hammer left the hand (a stagger): dropped.
            if (_phase == Phase.Throwing && Time.time - _requestedAt > RequestLifetime && !InThrowState) DropThrow();

            // The camera in while aiming and throwing, and kept in with the button held while the hammer is away; never
            // with Zoom In To Aim off.
            bool __view = __zoomsIn && _robot.State == RobotState.Active &&
                          (_aiming || _phase == Phase.Throwing || (__aimHeld && _hammer.IsThrown));
            _aimWeight = Ease(_aimWeight, __view);

            // With Zoom In To Aim off, the crosshair up all the time the robot is driven with its hammer, reeling or not.
            bool __up = !__zoomsIn && _hammer.IsHolding &&
                        (_robot.State == RobotState.Active || _robot.State == RobotState.Staggered);
            _upWeight = Ease(_upWeight, __up);

            _faceWay = CameraFlatForward();
        }

        /// <summary>Late, after everything that poses the robot this frame: the hand where it is drawn.</summary>
        private void LateUpdate()
        {
            if (_robot == null || _hammer == null || _settings == null) return;

            float __deltaTime = Time.deltaTime;

            if (_releasePending)
            {
                _releasePending = false;
                if (_phase == Phase.Throwing) LetGo();
            }

            if (_phase == Phase.Out) FlyOut(__deltaTime);
            else if (_phase == Phase.Back) FlyBack(__deltaTime);

            if (_catchPending)
            {
                _catchPending = false;
                if (_hammer.IsThrown) Catch();
            }

            TickCrosshair();
        }

        #endregion

        #region [ ===== Private Methods: Aim and Throw ===== ]

        /// <summary>The robot's Animator, its Upper Body layer and whether it has the throw's parameters, looked up again if it changes.</summary>
        private void FindAnimator()
        {
            Animator __animator = _robot.Animation != null ? _robot.Animation.Animator : null;
            if (__animator != _animator)
            {
                _animator = __animator;
                _upperLayer = _animator != null ? _animator.GetLayerIndex(UpperBodyLayerName) : -1;
                _parametersRead = false;
                _hasParameters = false;
                _hasPunchPace = false;
                _catchSeconds = -1f;
            }

            // Read once the Animator is running: a switched-off one has no parameters to read.
            if (_parametersRead || _animator == null || !_animator.isActiveAndEnabled) return;

            _parametersRead = true;
            int __found = 0;
            foreach (AnimatorControllerParameter __parameter in _animator.parameters)
            {
                if (__parameter.nameHash == AimParameter && __parameter.type == AnimatorControllerParameterType.Bool) __found++;
                if (__parameter.nameHash == ThrowTrigger && __parameter.type == AnimatorControllerParameterType.Trigger) __found++;
                if (__parameter.nameHash == RecallTrigger && __parameter.type == AnimatorControllerParameterType.Trigger) __found++;
                if (__parameter.nameHash == PunchPaceParameter && __parameter.type == AnimatorControllerParameterType.Float) _hasPunchPace = true;
            }

            _hasParameters = __found == 3;

            foreach (OctoRobotHammerThrowStateBehaviour __reporter in _animator.GetBehaviours<OctoRobotHammerThrowStateBehaviour>())
            {
                if (__reporter.Moment == HammerThrowMoment.Catch) _catchSeconds = __reporter.Seconds;
            }
        }

        /// <summary>The arms' aim bool, set every frame: anything that starts the Animator afresh puts it back as it starts.</summary>
        private void SetAiming(bool __aiming)
        {
            _aiming = __aiming;
            if (_hasParameters && _animator != null && _animator.isActiveAndEnabled) _animator.SetBool(AimParameter, __aiming);
        }

        private void RequestThrow()
        {
            _animator.SetTrigger(ThrowTrigger);
            _phase = Phase.Throwing;
            _requestedAt = Time.time;
            _releasePending = false;
        }

        private void DropThrow()
        {
            if (_hasParameters && _animator != null && _animator.isActiveAndEnabled) _animator.ResetTrigger(ThrowTrigger);
            _phase = Phase.InHand;
            _requestedAt = -1f;
        }

        /// <summary>
        /// Whether the aim button (L2) has just gone down: with Zoom In To Aim off, that press throws, at once. Held, it throws
        /// once. Never while the game is paused (the pilot reads the button as up then).
        /// </summary>
        private bool AimPressed(IRobotInputSource __source)
        {
            bool __aim = __source is IRobotAimSource __aimSource && __aimSource.AimHeld;
            bool __pressed = __aim && !_aimWas;

            _aimWas = __aim;
            return __pressed;
        }

        /// <summary><paramref name="__weight"/> a frame nearer 1 if <paramref name="__on"/>, or else 0, over Blend In or Blend Out.</summary>
        private float Ease(float __weight, bool __on)
        {
            float __blend = __on ? _settings.aimBlendIn : _settings.aimBlendOut;
            float __to = __on ? 1f : 0f;
            return __blend > 0f ? Mathf.MoveTowards(__weight, __to, Time.deltaTime / __blend) : __to;
        }

        /// <summary>
        /// The camera's view through the crosshair: through the middle of the enemy the aim assist has it locked onto, as it
        /// is now, or else through where it sits, at <see cref="CrosshairHeight"/> across the screen's middle (see
        /// <see cref="AimAt"/>).
        /// </summary>
        private Ray CrosshairRay(Camera __camera)
        {
            Vector2 __at = AimAt(__camera);
            return __camera.ViewportPointToRay(new Vector3(__at.x, __at.y, 0f));
        }

        /// <summary>
        /// Where on the screen a throw aims, as shares of its width and height: the middle of the enemy the crosshair is
        /// locked onto, as it is now, while it is still an enemy in front of the camera; else where the crosshair sits.
        /// </summary>
        private Vector2 AimAt(Camera __camera)
        {
            if (_lockedOn != null && IsLockable(_lockedOn) && TryGetMiddle(_lockedOn, out Vector3 __middle))
            {
                Vector3 __on = __camera.WorldToViewportPoint(__middle);
                if (__on.z > 0f) return new Vector2(__on.x, __on.y);
            }

            return RestAt;
        }

        /// <summary>The way the camera looks, level with the ground; the robot's own forward with no camera.</summary>
        private Vector3 CameraFlatForward()
        {
            Camera __camera = Camera.main;
            Vector3 __forward = __camera != null ? __camera.transform.forward : _robot.transform.forward;
            __forward.y = 0f;
            return __forward.sqrMagnitude > 0.0001f ? __forward.normalized : _robot.transform.forward;
        }

        #endregion

        #region [ ===== Private Methods: Flight ===== ]

        /// <summary>
        /// The hammer leaves the hand, at the throw's release: let go where it is drawn, and sent towards what the crosshair
        /// is on.
        /// </summary>
        private void LetGo()
        {
            Transform __model = _hammer.Model;
            if (__model == null || !_hammer.LetGo())
            {
                _phase = Phase.InHand;
                return;
            }

            float __size = Mathf.Max(0.01f, _robot.Size);
            _head = __model.TransformPoint(_hammer.HeadCentre);
            _releaseHeight = _head.y;
            _turn = __model.rotation;
            _range = Mathf.Max(1f, _settings.throwRange * __size);
            _way = ThrowWay(_head);
            _travelled = 0f;
            _awayFor = 0f;
            _recalled = false;
            _struck.Clear();
            _phase = Phase.Out;

            if (SweepBeforeRelease()) TurnBack();
        }

        /// <summary>
        /// The stretch the swing carried the head over in the hand, which no flight sweeps: at the hammer's size the head
        /// leaves the hand far out in front, past a red robot that stands close. Swept level from the robot's centre line, at
        /// the head's height, out to where it was let go; whatever stands there stops the throw as on the way out (a red robot
        /// takes the blow, pushed the way the throw goes), and the hammer turns for home from where it left the hand. True
        /// when something did.
        /// </summary>
        private bool SweepBeforeRelease()
        {
            Vector3 __from = _robot.transform.position;
            __from.y = _head.y;
            if (Vector3.Dot(_head - __from, _robot.transform.forward) <= 0f) return false;

            return Sweep(__from, _head, true, _way, out _);
        }

        /// <summary>
        /// The way from <paramref name="__from"/> (the head, in the hand) to what the crosshair is on: along the camera's
        /// view through the crosshair (see <see cref="CrosshairRay"/>), past the robot and its pilot, to the first thing
        /// there that is past the hand, or else to the point a Range on from the hand along it.
        /// </summary>
        private Vector3 ThrowWay(Vector3 __from)
        {
            Camera __camera = Camera.main;
            if (__camera == null) return _robot.transform.forward;

            Ray __ray = CrosshairRay(__camera);
            float __start = Mathf.Max(0f, Vector3.Dot(__from - __ray.origin, __ray.direction));
            float __end = __start + _range;
            Vector3 __target = __ray.GetPoint(__end);

            int __count = Physics.RaycastNonAlloc(__ray, _hits, __end, HitLayers, QueryTriggerInteraction.Ignore);
            float __nearest = __end;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = _hits[__i];
                _hits[__i] = default;
                if (__hit.collider == null || __hit.distance <= __start || __hit.distance >= __nearest || IsOwn(__hit.collider)) continue;

                __nearest = __hit.distance;
                __target = __hit.point;
            }

            Vector3 __way = __target - __from;
            return __way.sqrMagnitude > 0.0001f ? __way.normalized : __ray.direction;
        }

        /// <summary>One frame out: on along its way, spinning, until its Range or the first thing its head meets turns it back.</summary>
        private void FlyOut(float __deltaTime)
        {
            if (__deltaTime <= 0f)
            {
                Place(_turn);
                return;
            }

            _awayFor += __deltaTime;
            float __size = Mathf.Max(0.01f, _robot.Size);
            float __step = _settings.throwSpeedOut * __size * __deltaTime;
            bool __turnBack = false;
            if (_travelled + __step >= _range)
            {
                __step = Mathf.Max(0f, _range - _travelled);
                __turnBack = true;
            }

            Vector3 __to = _head + _way * __step;
            if (Sweep(_head, __to, true, _way, out Vector3 __stoppedAt))
            {
                __to = __stoppedAt;
                __turnBack = true;
            }

            _travelled += Vector3.Distance(_head, __to);
            _head = __to;
            Spin(__deltaTime, _way);
            Place(_turn);

            if (__turnBack) TurnBack();
        }

        /// <summary>Turned for home: from where it is, arcing out to the side and up as Arc Sideways and Arc Upwards say.</summary>
        private void TurnBack()
        {
            _phase = Phase.Back;
            _home = _head;
            _turnHeight = _head.y;
            _handHighest = _releaseHeight;
            _cameBack = 0f;

            // Arc Sideways is to the right of the way home as the robot looks out at the hammer: positive right, negative left.
            Vector3 __out = _head - _hammer.HeadInHand;
            __out.y = 0f;
            _side = __out.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, __out.normalized) : _robot.transform.right;
        }

        /// <summary>
        /// One frame back: straight for the hand as it is drawn now, at Speed Back, the arc laid over that. Once it is as far
        /// off as the recall takes to reach its catch, the recall is asked for and the hammer timed to reach the hand on that
        /// frame. Arrived, it waits in the hand for the catch, or is caught at once if no recall plays.
        /// </summary>
        private void FlyBack(float __deltaTime)
        {
            Vector3 __hand = _hammer.HeadInHand;
            if (__deltaTime <= 0f)
            {
                Place(TurnNow());
                return;
            }

            _awayFor += __deltaTime;
            float __size = Mathf.Max(0.01f, _robot.Size);
            Vector3 __toHand = __hand - _home;
            float __remaining = __toHand.magnitude;
            float __speed = Mathf.Max(0.01f, _settings.throwSpeedBack * __size);

            if (!_recalled && CanRecall)
            {
                float __catchIn = CatchSeconds();
                if (__catchIn >= 0f && __remaining <= __speed * __catchIn)
                {
                    _animator.SetTrigger(RecallTrigger);
                    _recalled = true;
                    _catchAt = Time.time + __catchIn;
                }
            }

            // Timed to arrive on the catch frame, once the recall is under way.
            if (_recalled)
            {
                float __left = _catchAt - Time.time;
                __speed = __left > __deltaTime ? __remaining / __left : float.MaxValue;
            }

            float __step = Mathf.Min(__speed * __deltaTime, __remaining);
            _home = __remaining > 0.0001f ? _home + __toHand * (__step / __remaining) : __hand;
            _cameBack += __step;
            float __stillToGo = __remaining - __step;
            // The arc. Out to the side of the straight way home by Arc Sideways, widest halfway. Up from the height it turned at
            // to its top 90% of the way home (HighestAt), then down into the hand: the top is Arc Upwards (a tenth of the way
            // home at 1) above where it turned or where it left the hand, whichever is higher, so it comes down into the
            // hand. (The hand is high up and the hammer mostly turns
            // lower, so a rise over the straight way home stays under the hand and climbs all the way in.) The hand's own
            // height is left out until the last of the way: on the way the arm hangs low, then swings up for the recall,
            // past where it ends and back, and a path that followed it would kink. So it comes down towards the highest the
            // hand has been since it turned, at least where it left the hand, and over the last of the way to the hand
            // itself. (The hand catches higher than it let go, so aimed at where it let go, a low arc came down under the
            // hand and climbed back into it.) Each times the way home (what it has come and what is still to go to the hand
            // as it is now), so it keeps its shape however far it flew.
            float __wayHome = _cameBack + __stillToGo;
            float __share = _cameBack / Mathf.Max(0.0001f, __wayHome);
            float __top = Mathf.Max(_turnHeight, _releaseHeight) + _settings.throwArcUpwards * ArcUpwardsPerOne * __wayHome;
            _handHighest = Mathf.Max(_handHighest, __hand.y);
            float __handsOwn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HandHeightFrom, 1f, __share));
            float __handHeight = Mathf.Lerp(_handHighest, __hand.y, __handsOwn);
            Vector3 __drawn = _home + _side * (_settings.throwArc * __wayHome * Mathf.Sin(Mathf.PI * __share));
            __drawn.y = HeightBack(__share, _turnHeight, __top, __handHeight);

            if (_settings.throwHitsOnWayBack) Sweep(_head, __drawn, false, __drawn - _head, out _);

            Vector3 __went = __drawn - _head;
            _head = __drawn;
            if (__went.sqrMagnitude > 0.000001f) Spin(__deltaTime, __went.normalized);
            Place(TurnNow());

            if (__stillToGo > 0.001f) return;

            // Arrived.
            if (!_recalled || Time.time > _catchAt + CatchLate) Catch();
        }

        /// <summary>
        /// The height of the way back at <paramref name="__share"/> of the way home: up from the height it turned at
        /// (<paramref name="__from"/>) to <paramref name="__top"/> at <see cref="HighestAt"/>, then down to the hand's
        /// (<paramref name="__to"/>), easing over the top: a quarter of a sine wave up and a quarter down.
        /// </summary>
        private static float HeightBack(float __share, float __from, float __top, float __to)
        {
            return __share <= HighestAt
                ? Mathf.Lerp(__from, __top, Mathf.Sin(0.5f * Mathf.PI * __share / HighestAt))
                : Mathf.Lerp(__to, __top, Mathf.Cos(0.5f * Mathf.PI * (__share - HighestAt) / (1f - HighestAt)));
        }

        /// <summary>How the model is turned now: as it spins, turned to sit in the hand over the last moment before the catch.</summary>
        private Quaternion TurnNow()
        {
            if (!_recalled) return _turn;

            float __in = 1f - Mathf.Clamp01((_catchAt - Time.time) / TurnToHandSeconds);
            return __in > 0f ? Quaternion.Slerp(_turn, _hammer.TurnInHand, __in) : _turn;
        }

        /// <summary>Whether the arms can take the recall now: the robot driven, and the Animator there to play it.</summary>
        private bool CanRecall => _robot.State == RobotState.Active && _hasParameters && _upperLayer >= 0 && _animator != null &&
                                  _animator.isActiveAndEnabled;

        /// <summary>How long the recall takes from its start to its catch frame now, in seconds; below 0 when not known.</summary>
        private float CatchSeconds()
        {
            if (_catchSeconds < 0f || _animator == null) return -1f;

            float __pace = _animator.speed * (_hasPunchPace ? _animator.GetFloat(PunchPaceParameter) : 1f);
            return __pace > 0.01f ? _catchSeconds / __pace : -1f;
        }

        /// <summary>The hammer back in the hand, caught: as the recall catches it, or at once.</summary>
        private void Catch()
        {
            if (_recalled && _hasParameters && _animator != null && _animator.isActiveAndEnabled) _animator.ResetTrigger(RecallTrigger);

            _hammer.CatchBack();
            _phase = Phase.InHand;
            _recalled = false;
            _requestedAt = -1f;
            _struck.Clear();
        }

        /// <summary>Whether the hammer is to come back into the hand at once: the robot destroyed or left, the hammer too far, or away too long.</summary>
        private bool MustComeBackNow()
        {
            RobotState __state = _robot.State;
            if (__state == RobotState.Dead || __state == RobotState.Parked || __state == RobotState.Respawning) return true;
            if (_awayFor > LongestAway) return true;

            float __far = FurthestAway * _settings.throwRange * Mathf.Max(0.01f, _robot.Size);
            return (_head - _robot.transform.position).sqrMagnitude > __far * __far;
        }

        /// <summary>
        /// Turned on at Spin, the way Spin Style says, flying along <paramref name="__way"/>. Vertical and As Thrown spin about
        /// the level line across the way it flies, the top going forward; Horizontal spins flat, seen from above anticlockwise
        /// on the way out, as a throw from the right side spins it, and clockwise on the way back. Vertical and Horizontal also
        /// turn the hammer, quickly, until its flat side (the plane of its handle and its head's two faces) is the plane it
        /// spins in: end over end, or flat. As Thrown spins it as it left the hand, so it tumbles at whatever angle the throw
        /// let it go.
        /// </summary>
        private void Spin(float __deltaTime, Vector3 __way)
        {
            if (_settings.throwSpin <= 0f) return;

            HammerThrowSpin __style = _settings.throwSpinStyle;
            Vector3 __axis;
            if (__style == HammerThrowSpin.Horizontal)
            {
                // Seen from above: anticlockwise on the way out, as a throw from the right side spins it, and clockwise on the
                // way back. A turn about the upright is clockwise seen from above, so out it turns about the line straight down.
                __axis = _phase == Phase.Out ? Vector3.down : Vector3.up;
            }
            else
            {
                __axis = Vector3.Cross(Vector3.up, __way);
                __axis = __axis.sqrMagnitude > 0.0001f ? __axis.normalized : _robot.transform.right;
            }

            if (__style != HammerThrowSpin.AsThrown) _turn = IntoSpinPlane(_turn, __axis, __deltaTime);
            _turn = Quaternion.AngleAxis(_settings.throwSpin * 360f * __deltaTime, __axis) * _turn;
        }

        /// <summary>
        /// <paramref name="__turn"/> a step nearer to spinning in its own plane about <paramref name="__axis"/>: the normal of
        /// the hammer's flat side (the model's z, "through" the head, see <see cref="OctoRobotHammer.HeadSize"/>) turned
        /// towards the axis, whichever end of it is nearer, at <see cref="IntoSpinPlaneDegreesPerSecond"/>.
        /// </summary>
        private static Quaternion IntoSpinPlane(Quaternion __turn, Vector3 __axis, float __deltaTime)
        {
            Vector3 __normal = __turn * Vector3.forward;
            Vector3 __onto = Vector3.Dot(__normal, __axis) >= 0f ? __axis : -__axis;
            Vector3 __turned = Vector3.RotateTowards(__normal, __onto, IntoSpinPlaneDegreesPerSecond * Mathf.Deg2Rad * __deltaTime, 0f);
            return Quaternion.FromToRotation(__normal, __turned) * __turn;
        }

        /// <summary>The model drawn turned <paramref name="__turn"/>, with the middle of its head where the flight has it.</summary>
        private void Place(Quaternion __turn)
        {
            Transform __model = _hammer.Model;
            if (__model == null) return;

            __model.rotation = __turn;
            __model.position += _head - __model.TransformPoint(_hammer.HeadCentre);
        }

        #endregion

        #region [ ===== Private Methods: Hits ===== ]

        /// <summary>
        /// The head swept from <paramref name="__from"/> to <paramref name="__to"/>, as big as it is drawn. On the way out the
        /// nearest thing it meets stops it, at <paramref name="__stoppedAt"/>: a red robot, a pogo, glass or a spiked ball takes
        /// a blow first, the level the burst only. On the way back every one of those it passes takes a blow, once a throw,
        /// and nothing stops it. A blow pushes along <paramref name="__push"/>, the way the hammer flies. True when it was
        /// stopped.
        /// </summary>
        private bool Sweep(Vector3 __from, Vector3 __to, bool __outward, Vector3 __push, out Vector3 __stoppedAt)
        {
            __stoppedAt = __to;
            Vector3 __path = __to - __from;
            float __length = __path.magnitude;
            if (__length < 0.0001f) return false;

            Vector3 __way = __path / __length;
            int __count = Physics.SphereCastNonAlloc(__from, HeadRadius(), __way, _hits, __length, __outward ? HitLayers : TargetLayers,
                QueryTriggerInteraction.Ignore);

            if (!__outward)
            {
                for (int __i = 0; __i < __count; __i++)
                {
                    RaycastHit __hit = _hits[__i];
                    _hits[__i] = default;
                    if (__hit.collider == null || IsOwn(__hit.collider)) continue;

                    IRobotPunchable __target = __hit.collider.GetComponentInParent<IRobotPunchable>();
                    if (__target == null || IsOwn(__target) || _struck.Contains(__target)) continue;

                    Vector3 __point = PointOf(__hit, __from);
                    Strike(__target, __point, __push);
                    ShowBlow(__point);
                }

                return false;
            }

            int __nearest = -1;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = _hits[__i];
                if (__hit.collider == null || IsOwn(__hit.collider)) continue;
                if (__nearest < 0 || __hit.distance < _hits[__nearest].distance) __nearest = __i;
            }

            if (__nearest < 0)
            {
                System.Array.Clear(_hits, 0, __count);
                return false;
            }

            RaycastHit __first = _hits[__nearest];
            System.Array.Clear(_hits, 0, __count);

            Vector3 __at = PointOf(__first, __from);
            IRobotPunchable __struck = __first.collider.GetComponentInParent<IRobotPunchable>();
            if (__struck != null && !IsOwn(__struck) && !_struck.Contains(__struck)) Strike(__struck, __at, __push);
            ShowBlow(__at);

            __stoppedAt = __from + __way * __first.distance;
            return true;
        }

        /// <summary>Where a sweep met a collider; for one the head was already in at the start of the sweep, its point nearest the head.</summary>
        private static Vector3 PointOf(RaycastHit __hit, Vector3 __from)
        {
            return __hit.distance <= 0f && __hit.point == Vector3.zero ? __hit.collider.ClosestPoint(__from) : __hit.point;
        }

        /// <summary>
        /// A blow of the thrown hammer landing on <paramref name="__target"/> at <paramref name="__point"/>, pushing the way it
        /// flies, level. It shows the hammer's electric wave (see <see cref="ShowBlow"/>), not the punch's white ring, as a blow
        /// of the hammer in the hand does: the ring is off for this blow alone, so fists landing while the hammer is away keep it.
        /// </summary>
        private void Strike(IRobotPunchable __target, Vector3 __point, Vector3 __way)
        {
            _struck.Add(__target);
            if (_combat == null) return;

            Vector3 __push = Vector3.ProjectOnPlane(__way, Vector3.up);
            if (__push.sqrMagnitude < 0.0001f) __push = Vector3.ProjectOnPlane(__point - _robot.transform.position, Vector3.up);
            __push = __push.sqrMagnitude > 0.0001f ? __push.normalized : _robot.transform.forward;

            bool __ringHidden = _effects != null && _effects.ShowsPunchRing && _hitEffects != null && _hitEffects.ShowsWave;
            if (__ringHidden) _effects.ShowsPunchRing = false;
            _combat.LandThrownBlow(__target, __point, __push, _settings.throwKnockback, _settings.throwHitStop);
            if (__ringHidden) _effects.ShowsPunchRing = true;
        }

        /// <summary>The hammer's electric burst where the head met something (see OctoRobotHammerHitEffects), at Burst Size.</summary>
        private void ShowBlow(Vector3 __point)
        {
            if (_hitEffects != null) _hitEffects.ShowBlowAt(__point, _settings.throwBurstSize);
        }

        /// <summary>How big the head is, as a ball: the average of its half-sizes, as drawn.</summary>
        private float HeadRadius()
        {
            Transform __model = _hammer.Model;
            Vector3 __scale = __model != null ? __model.lossyScale : Vector3.one;
            Vector3 __size = Vector3.Scale(_hammer.HeadSize, new Vector3(Mathf.Abs(__scale.x), Mathf.Abs(__scale.y), Mathf.Abs(__scale.z)));
            return Mathf.Max(0.01f, (__size.x + __size.y + __size.z) / 6f);
        }

        /// <summary>Whether a collider is the robot's own (its body, the hammer) or its pilot's.</summary>
        private bool IsOwn(Collider __collider)
        {
            Transform __transform = __collider.transform;
            if (__transform.IsChildOf(_robot.transform)) return true;

            return _robot.InputSource is Component __pilot && __pilot != null && __transform.IsChildOf(__pilot.transform);
        }

        /// <summary>Whether something that takes blows is the robot itself or its pilot.</summary>
        private bool IsOwn(IRobotPunchable __target)
        {
            return ReferenceEquals(__target, _robot) || ReferenceEquals(__target, _robot.InputSource);
        }

        #endregion

        #region [ ===== Private Methods: Crosshair ===== ]

        /// <summary>The copy of the crosshair, hidden, under the robot's own object.</summary>
        private void MakeCrosshair()
        {
            if (_crosshair != null || _settings == null || _settings.crosshairPrefab == null) return;

            GameObject __copy = Instantiate(_settings.crosshairPrefab, transform);
            __copy.name = _settings.crosshairPrefab.name;

            _crosshair = __copy.GetComponent<CanvasGroup>();
            if (_crosshair == null) _crosshair = __copy.AddComponent<CanvasGroup>();
            _crosshair.alpha = 0f;
            _crosshair.interactable = false;
            _crosshair.blocksRaycasts = false;

            _crosshairShape = __copy.transform.childCount > 0 ? __copy.transform.GetChild(0) as RectTransform : null;
            _crosshairGraphic = __copy.GetComponentInChildren<OctoRobotCrosshairGraphic>(true);
            _crosshairParts = __copy.GetComponentsInChildren<Graphic>(true);
            _crosshairCanvas = __copy.GetComponent<Canvas>();
            __copy.SetActive(false);
        }

        /// <summary>
        /// The crosshair shown as far as <see cref="CrosshairWeight"/> says, at <see cref="CrosshairHeight"/> or slid onto the
        /// enemy the aim assist has locked it onto (see <see cref="TickLockOn"/>), at its size, in its colour, or red on an
        /// enemy.
        /// </summary>
        private void TickCrosshair()
        {
            if (_crosshair == null) return;

            // Not over the pause menu: the aim cannot ease out while the game is stopped.
            float __shown = CrosshairWeight;
            bool __showing = __shown > 0.001f && !OctoHitStop.IsGamePaused;
            if (_crosshair.gameObject.activeSelf != __showing) _crosshair.gameObject.SetActive(__showing);

            Camera __camera = __showing ? Camera.main : null;
            TickLockOn(__camera);
            _onEnemy = __showing && AimsAtEnemy();
            if (!__showing)
            {
                _crosshairPlaced = false;
                return;
            }

            _crosshair.alpha = __shown;
            if (_crosshairShape != null)
            {
                _crosshairShape.sizeDelta = Vector2.one * _settings.crosshairSize;

                Vector2 __at = SlideCrosshair(__camera);
                if (_crosshairShape.anchorMin != __at || _crosshairShape.anchorMax != __at)
                {
                    _crosshairShape.anchorMin = __at;
                    _crosshairShape.anchorMax = __at;
                }
            }

            TickAreaRing();

            if (_crosshairGraphic != null)
            {
                _crosshairGraphic.RingWidth = _settings.crosshairRingWidth;
                _crosshairGraphic.DotSize = _settings.crosshairDotSize;
            }

            Color __colour = _onEnemy ? _settings.crosshairEnemyColour : _settings.crosshairColour;
            for (int __i = 0; __i < _crosshairParts.Length; __i++)
            {
                if (_crosshairParts[__i] != null) _crosshairParts[__i].color = __colour;
            }
        }

        /// <summary>
        /// Whether the crosshair is on an enemy (see <see cref="IsEnemy"/>): the nearest thing under the crosshair past the
        /// hand, however far (see <see cref="UnderCrosshair"/>). Not past a wall or the floor in front of it. Not held to
        /// the throw's Range: counted from the hand drawn back in the aim, a Range fell short of where a throw reaches (the
        /// hammer leaves the hand far further forward), so red robots a throw would hit stayed white until R2 swung the arm.
        /// </summary>
        private bool AimsAtEnemy()
        {
            Camera __camera = Camera.main;
            if (__camera == null || _robot == null || _hammer == null) return false;

            Collider __on = UnderCrosshair(__camera);
            return __on != null && IsEnemy(__on);
        }

        /// <summary>
        /// The nearest collider along the camera's view through the crosshair, from the depth of the hand on (so nothing
        /// between the robot and the camera, as for a throw), skipping the robot's own and its pilot's, as far as the camera
        /// sees; null if none. One nearest hit at a time, stepping past the robot's own parts, so the nearest is never lost
        /// however many things lie further along the line.
        /// </summary>
        private Collider UnderCrosshair(Camera __camera)
        {
            return FirstAlong(CrosshairRay(__camera), __camera.farClipPlane);
        }

        /// <summary>
        /// The nearest collider along <paramref name="__view"/>, from the depth of the hand on, within
        /// <paramref name="__length"/> of the view's start, skipping the robot's own and its pilot's; null if none (see
        /// <see cref="UnderCrosshair"/>).
        /// </summary>
        private Collider FirstAlong(Ray __view, float __length)
        {
            float __start = Mathf.Max(0f, Vector3.Dot(_hammer.HeadInHand - __view.origin, __view.direction));
            Vector3 __from = __view.GetPoint(__start);
            float __left = __length - __start;

            for (int __i = 0; __i < MostOwnPartsUnderCrosshair && __left > 0f; __i++)
            {
                if (!Physics.Raycast(__from, __view.direction, out RaycastHit __hit, __left, HitLayers, QueryTriggerInteraction.Ignore))
                {
                    return null;
                }

                if (!IsOwn(__hit.collider)) return __hit.collider;

                float __past = __hit.distance + StepPastOwnPart;
                __from += __view.direction * __past;
                __left -= __past;
            }

            return null;
        }

        /// <summary>
        /// Whether a collider is an enemy's: a robot of the other side in the fight (driven, or reeling; not parked, being
        /// destroyed or coming back), or a pogo still alive. Not glass, a spiked ball, the level, or the robot's own.
        /// </summary>
        private bool IsEnemy(Collider __collider)
        {
            IRobotPunchable __target = __collider.GetComponentInParent<IRobotPunchable>();
            if (__target == null || IsOwn(__target)) return false;

            if (__target is OctoRobot __robot) return IsEnemyRobot(__robot);

            return __target is OctoRobotPogoHealth __pogo && __pogo.enabled && !__pogo.IsDead &&
                   __pogo.TryGetComponent(out OctoRobotPogo __body) && !__body.IsDead;
        }

        /// <summary>Whether a robot is an enemy: of the other side in the fight, driven or reeling (not parked, being destroyed or coming back).</summary>
        private bool IsEnemyRobot(OctoRobot __robot)
        {
            return __robot != null && __robot != _robot && __robot.Team != _robot.Team && __robot.enabled && !__robot.IsRemoved &&
                   !__robot.IsGone && (__robot.State == RobotState.Active || __robot.State == RobotState.Staggered);
        }

        /// <summary>Whether a pogo is an enemy: switched on and alive, its health too.</summary>
        private static bool IsLivePogo(OctoRobotPogo __pogo)
        {
            return __pogo != null && __pogo.isActiveAndEnabled && !__pogo.IsDead &&
                   __pogo.TryGetComponent(out OctoRobotPogoHealth __health) && __health.enabled && !__health.IsDead;
        }

        /// <summary>Whether the aim assist may lock onto <paramref name="__target"/>, or stay on it: an enemy robot or a live pogo.</summary>
        private bool IsLockable(Component __target)
        {
            if (__target is OctoRobot __robot) return IsEnemyRobot(__robot);
            return __target is OctoRobotPogo __pogo && IsLivePogo(__pogo);
        }

        /// <summary>The middle of an enemy's body in the world: a robot's capsule's middle, a pogo's colliders'. False for anything else.</summary>
        private static bool TryGetMiddle(Component __target, out Vector3 __middle)
        {
            if (__target is OctoRobot __robot)
            {
                CapsuleCollider __capsule = __robot.Motor != null && __robot.Motor.Motor != null ? __robot.Motor.Motor.Capsule : null;
                __middle = __capsule != null ? __capsule.transform.TransformPoint(__capsule.center) : __robot.transform.position;
                return true;
            }

            if (__target is OctoRobotPogo __pogo)
            {
                __middle = __pogo.BodyCentre;
                return true;
            }

            __middle = default;
            return false;
        }

        #endregion

        #region [ ===== Private Methods: Aim Assist ===== ]

        /// <summary>
        /// The aim assist (the settings' Aim Assist), while the crosshair shows: keeps the crosshair locked onto the enemy (a
        /// red robot in the fight or a pogo still alive) whose middle is nearest where the crosshair sits on the screen,
        /// within Lock-On Area of it (a quarter wider for the one it is locked onto already, see <see cref="KeepLockShare"/>),
        /// within Lock-On Range of the robot and in clear sight (see <see cref="InSight"/>); none if there is no such enemy.
        /// A null camera (the crosshair hidden) lets go.
        /// </summary>
        private void TickLockOn(Camera __camera)
        {
            if (__camera == null || !AssistsAim || _robot == null || _hammer == null)
            {
                _lockedOn = null;
                return;
            }

            float __area = _settings.aimAssistArea * Screen.height / ReferenceScreenHeight;
            float __reach = _settings.aimAssistRange * _settings.throwRange * Mathf.Max(0.01f, _robot.Size);
            Vector2 __rest = RestAt;

            // Scored as a share of the circle it must be in: under 1 is inside, and the nearest wins.
            Component __best = null;
            float __bestScore = 1f;

            IReadOnlyList<OctoRobot> __robots = OctoRobot.All;
            for (int __i = 0; __i < __robots.Count; __i++)
            {
                OctoRobot __robot = __robots[__i];
                if (IsEnemyRobot(__robot)) Weigh(__robot, __camera, __rest, __area, __reach, ref __best, ref __bestScore);
            }

            IReadOnlyList<OctoRobotPogo> __pogos = OctoRobotPogo.All;
            for (int __i = 0; __i < __pogos.Count; __i++)
            {
                OctoRobotPogo __pogo = __pogos[__i];
                if (IsLivePogo(__pogo)) Weigh(__pogo, __camera, __rest, __area, __reach, ref __best, ref __bestScore);
            }

            _lockedOn = __best;
        }

        /// <summary>
        /// Takes <paramref name="__target"/> as the best so far if its middle is within <paramref name="__reach"/> of the robot,
        /// in front of the camera, nearer <paramref name="__rest"/> on the screen, as a share of its circle
        /// (<paramref name="__area"/> pixels round, wider for the one locked onto already), than the best so far, and in sight.
        /// </summary>
        private void Weigh(Component __target, Camera __camera, Vector2 __rest, float __area, float __reach, ref Component __best, ref float __bestScore)
        {
            if (!TryGetMiddle(__target, out Vector3 __middle)) return;
            if ((__middle - _robot.transform.position).sqrMagnitude > __reach * __reach) return;

            Vector3 __on = __camera.WorldToViewportPoint(__middle);
            if (__on.z <= 0f) return;

            Vector2 __off = new Vector2((__on.x - __rest.x) * Screen.width, (__on.y - __rest.y) * Screen.height);
            float __circle = __target == _lockedOn ? __area * KeepLockShare : __area;
            float __score = __off.magnitude / __circle;
            if (__score >= __bestScore || !InSight(__camera, __middle, __target)) return;

            __best = __target;
            __bestScore = __score;
        }

        /// <summary>
        /// Whether the middle of <paramref name="__target"/> is in clear sight from the camera: along its view to that middle,
        /// from the depth of the hand on (as the crosshair's own check, see <see cref="FirstAlong"/>), the first thing there
        /// past the robot's own parts is the target's own, or there is nothing.
        /// </summary>
        private bool InSight(Camera __camera, Vector3 __middle, Component __target)
        {
            Vector3 __origin = __camera.transform.position;
            Vector3 __to = __middle - __origin;
            float __length = __to.magnitude;
            if (__length < 0.01f) return true;

            Collider __first = FirstAlong(new Ray(__origin, __to / __length), __length);
            if (__first == null) return true;

            return __first.GetComponentInParent<IRobotPunchable>() is Component __part && __part.gameObject == __target.gameObject;
        }

        /// <summary>
        /// Where the crosshair is drawn this frame, as shares of the screen's width and height: sliding towards where a throw
        /// aims (see <see cref="AimAt"/>) over Slide Time, or put there at once as it first shows.
        /// </summary>
        private Vector2 SlideCrosshair(Camera __camera)
        {
            Vector2 __wanted = __camera != null ? AimAt(__camera) : RestAt;
            float __time = _settings.aimAssistSlideTime;
            if (!_crosshairPlaced || __time <= 0f)
            {
                _crosshairAt = __wanted;
                _crosshairSlide = Vector2.zero;
                _crosshairPlaced = true;
                return _crosshairAt;
            }

            _crosshairAt = Vector2.SmoothDamp(_crosshairAt, __wanted, ref _crosshairSlide, __time, Mathf.Infinity, Time.unscaledDeltaTime);
            return _crosshairAt;
        }

        /// <summary>
        /// The faint ring showing Lock-On Area round where the crosshair sits (the settings' Show Area): made under the
        /// crosshair's canvas the first time it is wanted, as big as the area is on this screen.
        /// </summary>
        private void TickAreaRing()
        {
            bool __wanted = AssistsAim && _settings.showAimAssistArea;
            if (!__wanted)
            {
                if (_areaRing != null && _areaRing.gameObject.activeSelf) _areaRing.gameObject.SetActive(false);
                return;
            }

            if (_areaRing == null)
            {
                var __ring = new GameObject("Lock-On Area", typeof(RectTransform), typeof(CanvasRenderer), typeof(OctoRobotCrosshairGraphic));
                _areaRing = (RectTransform)__ring.transform;
                _areaRing.SetParent(_crosshair.transform, false);
                _areaRing.SetAsFirstSibling();

                var __graphic = __ring.GetComponent<OctoRobotCrosshairGraphic>();
                __graphic.raycastTarget = false;
                __graphic.RingWidth = AreaRingWidth;
                __graphic.DotSize = 0f;
                __graphic.color = AreaRingColour;
            }

            if (!_areaRing.gameObject.activeSelf) _areaRing.gameObject.SetActive(true);

            float __canvasScale = _crosshairCanvas != null && _crosshairCanvas.scaleFactor > 0f ? _crosshairCanvas.scaleFactor : 1f;
            float __across = 2f * _settings.aimAssistArea * Screen.height / ReferenceScreenHeight / __canvasScale;
            _areaRing.sizeDelta = new Vector2(__across, __across);

            Vector2 __rest = RestAt;
            _areaRing.anchorMin = __rest;
            _areaRing.anchorMax = __rest;
            _areaRing.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Everything let go, for a robot switched off. A hammer still away is left where it is: nothing may be moved about
        /// the robot's hierarchy while the robot is being switched off. It is caught on the first frame the robot runs again
        /// (see Update).
        /// </summary>
        private void Forget()
        {
            _phase = Phase.InHand;
            _aiming = false;
            _aimWeight = 0f;
            _upWeight = 0f;
            _aimWas = true; // a button already held when the robot runs again is no press
            _tapAt = -1f;
            _recalled = false;
            _releasePending = false;
            _catchPending = false;
            _requestedAt = -1f;
            _struck.Clear();
            _onEnemy = false;
            _lockedOn = null;
            _crosshairPlaced = false;
            if (_crosshair != null) _crosshair.gameObject.SetActive(false);
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        /// <summary>The throw's Range round the robot, and while the hammer is away, the head as a ball.</summary>
        private void OnDrawGizmosSelected()
        {
            if (_settings == null) return;

            OctoRobot __robot = _robot != null ? _robot : GetComponent<OctoRobot>();
            float __size = __robot != null ? Mathf.Max(0.01f, __robot.Size) : 1f;
            Gizmos.color = new Color(1f, 0.5f, 0.66f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, _settings.throwRange * __size);

            if (!Application.isPlaying || _hammer == null || !_hammer.IsThrown) return;

            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            Gizmos.DrawWireSphere(_head, HeadRadius());
        }

        #endregion
    }
}
