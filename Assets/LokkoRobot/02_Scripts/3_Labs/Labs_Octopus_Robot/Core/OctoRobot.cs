using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>
    /// A robot: the hub its other parts talk through. It holds what the robot is doing (parked, being driven,
    /// reeling from a punch, dead, respawning), which side it is on, who is steering it and how many punches it
    /// has taken, and it raises an event for each change so the animation, the effects, the seat and the NPC
    /// brain can follow along without knowing about each other.
    /// <para>
    /// One body, two brains: the player's robot and the NPC robots are this same component on the same prefab
    /// base. The body takes its orders through <see cref="IRobotInputSource"/> and cannot tell a pilot's stick
    /// from an NPC brain's, so they move, punch, stagger and die the same way. That is also what lets some
    /// other character pilot a robot later: it only has to be an input source.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(OctoRobotMotor))]
    public class OctoRobot : MonoBehaviour, IRobotPunchable, IRobotRammable
    {
        #region [ ===== Inspector Fields ===== ]

        [FormerlySerializedAs("config")]
        [SerializeField]
        [TitleGroup("Settings", "Every number of this robot is on the asset: open it here, or in the Project window")]
        [Required("A robot needs its settings asset: OctoRobotConfig_Player or OctoRobotConfig_Npc.")]
        [InlineEditor]
        [Tooltip("The robot's tuning: speeds, punch reach, how many punches it takes, what happens when it dies.")]
        private OctoRobotConfig _config;

        [FormerlySerializedAs("team")]
        [SerializeField]
        [TitleGroup("Settings")]
        [EnumToggleButtons]
        [Tooltip("Which side it is on. A punch never lands on a robot of the attacker's own side.")]
        private RobotTeam _team = RobotTeam.Player;

        [FormerlySerializedAs("animationHandler")]
        [SerializeField]
        [TitleGroup("Model")]
        [ChildGameObjectsOnly]
        [Tooltip("The animation handler on the model. Found in the children when left empty.")]
        private OctoRobotAnimationHandler _animationHandler;

        [FormerlySerializedAs("model")]
        [SerializeField]
        [TitleGroup("Model")]
        [ChildGameObjectsOnly]
        [Tooltip("The object holding the visible model. Switched off when the robot is destroyed: for good if " +
                 "it does not respawn, until it comes back if it does.")]
        private GameObject _model;

        [FormerlySerializedAs("modelScaleAsBuilt")]
        [SerializeField]
        [TitleGroup("Model")]
        [MinValue(0.01)]
        [Tooltip("The scale the model had when this robot was built: the scale at which the capsule, punch reach, " +
                 "seat and camera numbers on its settings fit it. The settings' Size is the scale the model is " +
                 "given; Size divided by this is how far those numbers are stretched to match. Not for tuning: it " +
                 "changes only if the model is swapped for one of another size.")]
        private float _modelScaleAsBuilt = 1f;

        #endregion

        #region [ ===== Inspector Read-Outs ===== ]

        /// <summary>For the Inspector: what the settings' Size comes to on this robot.</summary>
        [ShowInInspector, DisplayAsString]
        [TitleGroup("Model")]
        [LabelText("Size Now")]
        private string SizeReadout => _config == null
            ? "no settings"
            : "model scale " + Mathf.Max(MinSize, _config.size).ToString("0.###") + ", which is x" + SizeAskedFor.ToString("0.##") +
              " of as built: about " + (_config.capsuleHeight * SizeAskedFor).ToString("0.#") + " m tall";

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How long a destroyed robot's object stays switched on, hidden, so its last effect can play out.</summary>
        private const float RemovalLinger = 2f;

        /// <summary>
        /// A turn on the spot starts once the robot has slowed to this share of its top speed: it stops for it, near
        /// enough, rather than turning on the spot while it is still walking.
        /// </summary>
        private const float TurnStartSpeedShare = 0.15f;

        /// <summary>
        /// The least push on the stick, as a share of a full one, that turns the robot on the spot to go its way: a nudge
        /// smaller than this, as from robots crowding it on all sides, is steered as it always was.
        /// </summary>
        private const float TurnLeastStick = 0.1f;

        /// <summary>
        /// The layer of a box round the drawn body of a robot that is not one of these, for arms to bend at (see
        /// <see cref="AddOtherRobotBody"/>): Ignore Raycast, which the collision matrix has meet nothing and casts that ask
        /// for no layer in particular pass through, so the box is in the way of nothing but what looks for it.
        /// </summary>
        public const int DrawnBodyLayer = 2;

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly List<OctoRobot> AllRobots = new List<OctoRobot>();
        private static readonly Dictionary<Collider, OctoRobot> Bodies = new Dictionary<Collider, OctoRobot>();
        private static readonly HashSet<Collider> OtherBodies = new HashSet<Collider>();

        /// <summary>Every robot switched on in the scene right now.</summary>
        public static IReadOnlyList<OctoRobot> All => AllRobots;

        /// <summary>Statics outlive Play mode when domain reload is off, so they are emptied on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AllRobots.Clear();
            Bodies.Clear();
            OtherBodies.Clear();
            AnyRespawned = null;
        }

        /// <summary>Raised when any robot has respawned, after its own <see cref="Respawned"/>.</summary>
        public static event Action<OctoRobot> AnyRespawned;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobotMotor _motor;
        private Collider _body;
        private OctoRobotWater _water;
        private IRobotFacingSource _facingSource;
        private IRobotDashSource _dashSource;

        /// <summary>The hammer's power slam, on the player's robot: it stands where it is while that plays.</summary>
        private OctoRobotHammerSlam _hammerSlam;

        /// <summary>The hammer's throw, on the player's robot: it stands where it is, turned the camera's way, while it aims and throws.</summary>
        private OctoRobotHammerThrow _hammerThrow;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        /// <summary>
        /// The height its Fall Kill Depth is measured down from: its start, or the lowest it has stood since, unless
        /// <see cref="MeasureFallFrom"/> says otherwise.
        /// </summary>
        private float _fallFromHeight;

        /// <summary>Where it respawns: its start, until a checkpoint moves it (see <see cref="SetRespawnPoint"/>).</summary>
        private Vector3 _respawnPosition;
        private Quaternion _respawnRotation;

        private float _stateTimer;
        private int _hitCount;
        private float _hitCountClearsAt;
        private float _invulnerableUntil;

        private bool _removed;
        private float _removalTimer;

        /// <summary>
        /// A robot that respawns, in the wait between its death having played and its coming back. It is still
        /// <see cref="RobotState.Dead"/> to everything else, so nothing can punch it or steer it.
        /// </summary>
        private bool _gone;

        /// <summary>The smallest a robot is ever made, whatever its settings say.</summary>
        private const float MinSize = 0.1f;

        // The model's proportions and its place as the prefab has them, and how big the robot has been made,
        // against the size it was built at.
        private Vector3 _modelShape = Vector3.one;
        private Vector3 _modelBasePosition;
        private float _appliedSize = 1f;
        private bool _sizeApplied;

        #endregion

        #region [ ===== Properties ===== ]

        [ShowInInspector, ReadOnly, HideInEditorMode, EnumToggleButtons]
        [BoxGroup("Live (Play mode)", order: 100)]
        public RobotState State { get; private set; } = RobotState.Parked;

        public OctoRobotConfig Config => _config;
        public RobotTeam Team => _team;
        public OctoRobotMotor Motor => _motor;
        public OctoRobotAnimationHandler Animation => _animationHandler;

        /// <summary>Whatever is steering the robot, or null when nothing is.</summary>
        public IRobotInputSource InputSource { get; private set; }

        /// <summary>
        /// Where it stood when the level started. A fall this far below it (the settings' Fall Kill Depth), or below the
        /// lowest it has stood since, destroys it, wherever it respawns, unless <see cref="MeasureFallFrom"/> has moved the
        /// height that is measured from.
        /// </summary>
        public Vector3 SpawnPosition => _spawnPosition;

        /// <summary>Where it respawns: where it started, or the last checkpoint it reached (see <see cref="SetRespawnPoint"/>).</summary>
        public Vector3 RespawnPosition => _respawnPosition;

        /// <summary>
        /// How big the robot is, as a multiple of the size it was built at, as it has been applied. Everything
        /// measured against the robot's body multiplies by this: the reach of its punch, what its feet squash,
        /// how near its seat a character has to be, and so on. It is not the number on the settings: that one,
        /// <see cref="OctoRobotConfig.size"/>, is the model's scale, and this is that scale over the scale the
        /// model was built at.
        /// </summary>
        public float Size => Application.isPlaying ? _appliedSize : SizeAskedFor;

        /// <summary>What <see cref="Size"/> should be, going by the settings as they are this instant.</summary>
        private float SizeAskedFor => _config != null ? Mathf.Max(MinSize, _config.size) / Mathf.Max(0.01f, _modelScaleAsBuilt) : 1f;

        /// <summary>For the Inspector: the kind of thing that is steering the robot right now.</summary>
        [ShowInInspector, DisplayAsString, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Steered By")]
        private string SteeredByReadout => InputSource == null ? "nothing" : InputSource.GetType().Name;

        /// <summary>Punches taken that still count towards destroying it.</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Punches Taken")]
        [ProgressBar(0, "@_config != null ? _config.hitsToKill : 1", 0.9f, 0.35f, 0.3f, Segmented = true)]
        public int HitsTaken => _hitCount;

        /// <summary>
        /// Whether a punch from the other side would land on it this instant. Not while it is parked, dead or
        /// coming back, and not while it is still shrugging punches off after the last one.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool CanBePunched =>
            enabled && !_removed &&
            State != RobotState.Parked && State != RobotState.Dead && State != RobotState.Respawning &&
            Time.time >= _invulnerableUntil;

        /// <summary>
        /// Whether it has been destroyed and is waiting out its <see cref="OctoRobotConfig.respawnDelay"/>: out
        /// of sight, and held where it was destroyed. Whoever is driving it is to stay out of sight as long.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Gone (Waiting To Respawn)")]
        public bool IsGone => _gone;

        /// <summary>
        /// Whether its last death was falling out of the level (<see cref="OctoRobotConfig.fallKillDepth"/>) rather than a
        /// punch: it stops dead in the air for that death, which takes the settings' Fall Death Duration, and goes in the Coop
        /// Robot's falling death (see OctoRobotEffects). As it was until it dies again.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Last Death Was A Fall")]
        public bool DiedFalling { get; private set; }

        /// <summary>
        /// Whether it is turning on the spot, or stopping to (see <see cref="OctoRobotConfig.turnInPlace"/>): from the
        /// moment it is asked to go or face a way far enough round until its turn animation has played. It neither walks
        /// nor punches meanwhile.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Turning On The Spot")]
        public bool IsTurningInPlace { get; private set; }

        /// <summary>
        /// Online co-op only (NetworkSyncedOctoRobotNpc, on the NPC robot's online variant): the robot is run on the other
        /// player's machine and this copy only shows it. It decides nothing: it is not steered, its timers do not run, no
        /// punch lands on it and it does not fall to its death, and its character motor is off, its pose coming off the
        /// network. What happens to it there is handed to it (<see cref="ApplyNetworkPunch"/>, <see cref="ApplyNetworkDeath"/>,
        /// <see cref="ApplyNetworkVanish"/>, <see cref="ApplyNetworkRespawn"/>, <see cref="ApplyNetworkState"/>) and raises
        /// the same events, so its effects play here as they do there. Never set offline.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Shown For The Network")]
        public bool IsNetworkFollower { get; private set; }

        /// <summary>Whether it has been destroyed for good: hidden, and about to be switched off.</summary>
        public bool IsRemoved => _removed;

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised when the robot has been brought to another size, with its model and capsule already there.</summary>
        public event Action<OctoRobot> SizeChanged;

        /// <summary>Raised on every change of <see cref="State"/>, with the state it was in before.</summary>
        public event Action<OctoRobot, RobotState> StateChanged;

        /// <summary>Raised when something starts steering a parked robot.</summary>
        public event Action<OctoRobot> Activated;

        /// <summary>Raised when whatever was steering it lets go.</summary>
        public event Action<OctoRobot> InputReleased;

        /// <summary>Raised when a punch lands on it, whether it only reels or is destroyed.</summary>
        public event Action<OctoRobot, RobotPunchInfo> Punched;

        /// <summary>Raised the moment it is destroyed, before its death plays.</summary>
        public event Action<OctoRobot> Died;

        /// <summary>
        /// Raised when something heavy that came down on top of it has destroyed it (see <see cref="DestroyFromAbove"/>), just
        /// after <see cref="Died"/>: the robot, and where on its top it was come down on. Its effects play the crush there.
        /// </summary>
        public event Action<OctoRobot, Vector3> DestroyedFromAbove;

        /// <summary>Raised once it is back at its start, for a robot that respawns.</summary>
        public event Action<OctoRobot> Respawned;

        /// <summary>
        /// Raised once its death has played out, while it is still standing where it died: the moment it goes.
        /// A robot that does not respawn is hidden for good. One that does is moved to its start, straight
        /// after or once its respawn delay is up; <see cref="Respawned"/> is raised when it is there.
        /// </summary>
        public event Action<OctoRobot> Vanished;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Whether a collider is a robot's own body capsule, as opposed to anything else on its layer: one of these
        /// robots', or another kind of robot's registered with <see cref="AddOtherRobotBody"/>.
        /// </summary>
        public static bool IsRobotBody(Collider __collider)
        {
            return __collider != null && (Bodies.ContainsKey(__collider) || OtherBodies.Contains(__collider));
        }

        /// <summary>
        /// Makes the body capsule of a robot that is not one of these (the Coop Robot) count as a robot's body: these
        /// robots' capsules then stop against it as they do against each other's, as long as its layer is on their
        /// config's Robot Body Layers. A box round its drawn body, on <see cref="DrawnBodyLayer"/>, goes on the same list.
        /// Take it off again with <see cref="RemoveOtherRobotBody"/>.
        /// </summary>
        public static void AddOtherRobotBody(Collider __body)
        {
            if (__body != null) OtherBodies.Add(__body);
        }

        /// <summary>Undoes <see cref="AddOtherRobotBody"/>.</summary>
        public static void RemoveOtherRobotBody(Collider __body)
        {
            if (__body != null) OtherBodies.Remove(__body);
        }

        /// <summary>
        /// Hands the robot to something that will steer it: a pilot who has just sat down, or an NPC brain. A
        /// parked robot comes to life at once. One that is dead or reeling is taken over when that ends.
        /// </summary>
        public void Activate(IRobotInputSource __source)
        {
            if (__source == null || !enabled) return;

            InputSource = __source;
            _facingSource = __source as IRobotFacingSource;
            _dashSource = __source as IRobotDashSource;

            if (State != RobotState.Parked) return;

            if (_animationHandler != null) _animationHandler.SetParked(false);
            SetState(RobotState.Active);
            Activated?.Invoke(this);
        }

        /// <summary>
        /// Whatever was steering has let go. The robot stops and stands parked, where it cannot be hurt, until
        /// something takes it over again.
        /// </summary>
        public void ReleaseInput()
        {
            if (InputSource == null) return;

            InputSource = null;
            _facingSource = null;
            _dashSource = null;

            if (State == RobotState.Active || State == RobotState.Staggered)
            {
                SetState(RobotState.Parked);
                if (_animationHandler != null) _animationHandler.SetParked(true);
            }

            InputReleased?.Invoke(this);
        }

        /// <summary>
        /// Whether a punch from <paramref name="__attacker"/> would be shrugged off only because one landed on this
        /// robot a moment ago (<see cref="OctoRobotConfig.postHitInvulnerability"/>): it could be punched otherwise.
        /// Such a punch is shown as blocked (see <see cref="OctoRobotConfig.blockedImpactSize"/>).
        /// </summary>
        public bool IsShruggingOff(OctoRobot __attacker)
        {
            if (!enabled || _removed) return false;
            if (State == RobotState.Parked || State == RobotState.Dead || State == RobotState.Respawning) return false;
            if (__attacker != null && __attacker._team == _team) return false;

            return Time.time < _invulnerableUntil;
        }

        #endregion

        #region [ ===== Online Follower ===== ]

        /// <summary>
        /// Starts or stops showing a robot run on the other player's machine (see <see cref="IsNetworkFollower"/>). Its
        /// character motor is switched off for it, and on again where it stands when this machine takes the robot over.
        /// </summary>
        public void SetNetworkFollower(bool __follower)
        {
            if (IsNetworkFollower == __follower || _motor == null) return;

            IsNetworkFollower = __follower;
            _motor.SetNetworkDriven(__follower);
            if (__follower) IsTurningInPlace = false;

            if (_motor.Motor == null) return;

            _motor.Motor.enabled = !__follower && !_gone && !_removed;
            if (_motor.Motor.enabled) _motor.Teleport(transform.position, transform.rotation);
        }

        /// <summary>A punch has landed on it on the machine that runs it, its count of punches taken now <paramref name="__hitsTaken"/>.</summary>
        public void ApplyNetworkPunch(in RobotPunchInfo __info, int __hitsTaken)
        {
            if (!IsNetworkFollower || _removed) return;

            _hitCount = __hitsTaken;
            Punched?.Invoke(this, __info);
        }

        /// <summary>It has been destroyed on the machine that runs it.</summary>
        public void ApplyNetworkDeath()
        {
            if (!IsNetworkFollower || _removed || State == RobotState.Dead) return;

            SetState(RobotState.Dead);
            Died?.Invoke(this);
        }

        /// <summary>Its death has played out there: it goes, for good (<paramref name="__forGood"/>) or until it respawns.</summary>
        public void ApplyNetworkVanish(bool __forGood)
        {
            if (!IsNetworkFollower || _removed) return;

            Vanished?.Invoke(this);
            if (__forGood) Remove();
            else SetGone(true);
        }

        /// <summary>It is back at its start there, to play its respawn.</summary>
        public void ApplyNetworkRespawn()
        {
            if (!IsNetworkFollower || _removed) return;

            if (_gone) SetGone(false);
            _hitCount = 0;

            SetState(RobotState.Respawning);
            Respawned?.Invoke(this);
            AnyRespawned?.Invoke(this);
        }

        /// <summary>
        /// What it is doing there in between: driven, parked, reeling or coming back. A death comes in through
        /// <see cref="ApplyNetworkDeath"/>, and only a respawn brings it back from one.
        /// </summary>
        public void ApplyNetworkState(RobotState __state)
        {
            if (!IsNetworkFollower || _removed || State == __state) return;
            if (__state == RobotState.Dead)
            {
                ApplyNetworkDeath();
                return;
            }

            if (State == RobotState.Dead) return;
            SetState(__state);
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _motor = GetComponent<OctoRobotMotor>();
            _body = GetComponent<Collider>();
            _water = GetComponent<OctoRobotWater>();
            _hammerSlam = GetComponent<OctoRobotHammerSlam>();
            _hammerThrow = GetComponent<OctoRobotHammerThrow>();

            if (_animationHandler == null) _animationHandler = GetComponentInChildren<OctoRobotAnimationHandler>(true);

            if (_config == null || _motor == null)
            {
                Debug.LogError($"{name}: OctoRobot needs an OctoRobotConfig and an OctoRobotMotor. Switched off.", this);
                enabled = false;
                return;
            }

            _motor.Init(_config);
            if (_animationHandler != null) _animationHandler.Init(this, _motor, _config);

            // Recorded before anything moves it: for the player's robot this is its parking spot in the building.
            _spawnPosition = transform.position;
            _fallFromHeight = _spawnPosition.y;
            _spawnRotation = transform.rotation;
            _respawnPosition = _spawnPosition;
            _respawnRotation = _spawnRotation;

            if (_model != null)
            {
                // Of the scale the prefab gives the model only the proportions are kept: how big it is comes
                // from the settings. Its place was set with the model at the scale it was built at.
                Vector3 __scale = _model.transform.localScale;
                _modelShape = __scale.y > 0.0001f ? __scale / __scale.y : Vector3.one;
                _modelBasePosition = _model.transform.localPosition;
            }
        }

        private void OnEnable()
        {
            if (!AllRobots.Contains(this)) AllRobots.Add(this);
            if (_body != null) Bodies[_body] = this;
        }

        private void OnDisable()
        {
            AllRobots.Remove(this);
            if (_body != null) Bodies.Remove(_body);
        }

        private void Start()
        {
            _motor.ApplyConfig();
            ApplySizeIfChanged();

            // An NPC's brain may already have taken hold by now; only a robot still waiting is stood still.
            if (State == RobotState.Parked && _animationHandler != null) _animationHandler.SetParked(true, true);
        }

        private void Update()
        {
            float __deltaTime = Time.deltaTime;

            // Reeling, dying and coming back take as long as their animations play: in the robot's own time, slower in water.
            float __ownDeltaTime = __deltaTime * (_motor != null ? _motor.Pace : 1f);

            if (_removed)
            {
                _removalTimer -= __deltaTime;
                if (_removalTimer <= 0f) gameObject.SetActive(false);
                return;
            }

            ApplySizeIfChanged();

            // Run on the other player's machine: everything it does is handed to it from there.
            if (IsNetworkFollower) return;

            // The run of punches is broken by a quiet spell.
            if (_hitCount > 0 && Time.time >= _hitCountClearsAt) _hitCount = 0;

            switch (State)
            {
                case RobotState.Active:
                    TickActive();
                    break;

                case RobotState.Staggered:
                    HoldStill();
                    _stateTimer -= __ownDeltaTime;
                    if (_stateTimer <= 0f) ResumeControl();
                    break;

                case RobotState.Dead:
                    HoldStill();

                    // The wait while it is gone is the game's, not the robot's.
                    _stateTimer -= _gone ? __deltaTime : __ownDeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        // Either the death has played, or the wait after it is over.
                        if (_gone) Respawn();
                        else FinishDeath();
                    }

                    break;

                case RobotState.Respawning:
                    HoldStill();
                    _stateTimer -= __ownDeltaTime;
                    if (_stateTimer <= 0f) ResumeControl();
                    break;

                default:
                    HoldStill();
                    break;
            }

            // Standing on something, it has not left the level, however far down it has walked: from then on the fall is
            // measured from the lowest it has stood. Measured only from where it was placed, a robot walking its patrol
            // down the road round Cylinder (1) was destroyed as fallen, on the road, 100 m below where it started.
            if (State != RobotState.Dead && _motor.IsGrounded && transform.position.y < _fallFromHeight)
            {
                _fallFromHeight = transform.position.y;
            }

            // Kill planes look for the octopus's own respawn handler and do not see a robot. One on its way down to water
            // gets there first, and goes in with its splash.
            if (State != RobotState.Dead && transform.position.y < _fallFromHeight - _config.fallKillDepth &&!IsFallingIntoWater())
            {
                Die(true);
            }
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Brings the robot to the size its settings ask for: once at the start, and after that whenever the
        /// settings change, which is looked at every frame so the size can be changed while the game is playing.
        /// The model is given the settings' Size as its scale, whatever scale the prefab left it at, and is kept
        /// standing on the robot's feet; the capsule is resized to match; the root itself stays at scale 1.
        /// Whatever else goes by the robot's size reads <see cref="Size"/> as it works, or hears
        /// <see cref="SizeChanged"/>.
        /// </summary>
        private void ApplySizeIfChanged()
        {
            float __wanted = SizeAskedFor;
            if (_sizeApplied && Mathf.Approximately(__wanted, _appliedSize)) return;

            _sizeApplied = true;
            _appliedSize = __wanted;

            if (_model != null)
            {
                Transform __modelTransform = _model.transform;
                __modelTransform.localScale = _modelShape * (__wanted * _modelScaleAsBuilt);
                __modelTransform.localPosition = _modelBasePosition * __wanted;
            }

            _motor.ApplyConfig(__wanted);
            SizeChanged?.Invoke(this);
        }

        /// <summary>Reads this frame's stick, jump and dash from whatever is steering, and hands them to the motor.</summary>
        private void TickActive()
        {
            IRobotInputSource __source = InputSource;
            if (__source == null)
            {
                ReleaseInput();
                return;
            }

            Vector2 __stick = Vector2.ClampMagnitude(__source.Move, 1f);
            Vector3 __move;

            Transform __space = __source.InputSpace;
            if (__space != null)
            {
                // Forward on the stick is away from the camera, flattened onto the ground.
                Vector3 __forward = Vector3.ProjectOnPlane(__space.forward, Vector3.up);
                if (__forward.sqrMagnitude < 0.0001f) __forward = Vector3.ProjectOnPlane(__space.up, Vector3.up);
                __forward.Normalize();

                Vector3 __right = Vector3.Cross(Vector3.up, __forward);
                __move = __forward * __stick.y + __right * __stick.x;
            }
            else
            {
                __move = new Vector3(__stick.x, 0f, __stick.y);
            }

            Vector3 __facing = _facingSource != null ? _facingSource.FaceDirection : Vector3.zero;

            // The hammer's power slam holds it where it stands, facing as it was, until the hammer is back up: out of a dash.
            if (_hammerSlam != null && _hammerSlam.IsSlamming)
            {
                _motor.StopDash();
                HoldStill();
                return;
            }

            // Aiming the hammer, and throwing it, hold it where it stands, turned the way the camera looks: out of a dash. Flown
            // on its jetpack, it glides on, steered as ever, at the jetpack's Speed While Aiming (see OctoRobotJetpack).
            if (_hammerThrow != null && _hammerThrow.HoldsRobot)
            {
                _motor.StopDash();
                _motor.SetMoveInput(_motor.IsFlying ? __move : Vector3.zero, _hammerThrow.FaceWay);
                __source.ConsumeJumpPressed();
                _dashSource?.ConsumeDashPressed();
                return;
            }

            // Flown on its jetpack (see OctoRobotJetpack): steered as on foot, and a jump or a dash does nothing until it is down.
            if (_motor.IsFlying)
            {
                _motor.SetMoveInput(__move, __facing);
                __source.ConsumeJumpPressed();
                _dashSource?.ConsumeDashPressed();
                return;
            }

            // A turn on the spot holds it where it stands until it is over.
            IsTurningInPlace = TickTurnInPlace(__move, __facing);
            if (IsTurningInPlace)
            {
                HoldStill();
                return;
            }

            _motor.SetMoveInput(__move, __facing);

            // Square for a player (see IRobotDashSource): a dash the way the stick points, or the way it faces. One the motor
            // cannot start now (its cooldown, a dash in the air used up) is dropped, not saved up.
            if (_dashSource != null && _dashSource.ConsumeDashPressed()) _motor.TryDash(__move);

            if (__source.ConsumeJumpPressed()) _motor.RequestJump();
        }

        /// <summary>
        /// A turn on the spot (see <see cref="OctoRobotConfig.turnInPlace"/>). Asked to face a way, or else to go one, at
        /// least Turn On The Spot From round from where it faces, the robot stops; once it all but has, with its arms down,
        /// it turns with its turn animation (see <see cref="OctoRobotAnimationHandler.TryTurnInPlace"/>), and the way it is
        /// to end up facing is kept up to date while it turns. True while it is held where it stands for that. False to
        /// steer as it always has: the setting off, no turns in the controller, off the ground, or busy with something its
        /// legs do not turn on the spot from (charging up, letting go, stomping, reeling).
        /// </summary>
        private bool TickTurnInPlace(Vector3 __move, Vector3 __facing)
        {
            OctoRobotAnimationHandler __animation = _animationHandler;
            if (!_config.turnInPlace || __animation == null || !__animation.CanTurnInPlace) return false;

            // Where it is to end up facing: the way it is told to face, or else the way it is to go, if it is pushed that
            // way hard enough.
            Vector3 __aim = __facing;
            __aim.y = 0f;
            if (__aim.sqrMagnitude < 0.0001f)
            {
                __aim = new Vector3(__move.x, 0f, __move.z);
                if (__aim.sqrMagnitude < TurnLeastStick * TurnLeastStick) __aim = Vector3.zero;
            }

            if (__animation.IsTurningInPlace)
            {
                __animation.SetTurnAim(__aim);
                return true;
            }

            if (__aim.sqrMagnitude < 0.0001f || !_motor.IsGrounded || !__animation.LegsCanTurnInPlace) return false;

            float __degrees = Vector3.SignedAngle(_motor.FacingAfterPendingTurn, __aim, Vector3.up);
            if (Mathf.Abs(__degrees) < _config.turnInPlaceFrom) return false;

            // Not until it has all but stopped: it does not walk while it turns. Until then, and until its arms are down
            // and its legs settled, it stands and waits.
            if (_motor.PlanarSpeed <= _motor.TopGroundSpeed * TurnStartSpeedShare)
            {
                __animation.TryTurnInPlace(__aim, __degrees);
            }

            return true;
        }

        /// <summary>No steering this frame. A jump or a dash pressed meanwhile is thrown away rather than saved up.</summary>
        private void HoldStill()
        {
            _motor.SetMoveInput(Vector3.zero, Vector3.zero);
            InputSource?.ConsumeJumpPressed();
            _dashSource?.ConsumeDashPressed();
        }

        /// <summary>Back to being driven after a stagger or a respawn, or back to parked if nothing is steering any more.</summary>
        private void ResumeControl()
        {
            if (InputSource != null)
            {
                SetState(RobotState.Active);
                return;
            }

            SetState(RobotState.Parked);
            if (_animationHandler != null) _animationHandler.SetParked(true);
        }

        private void SetState(RobotState __next)
        {
            if (State == __next) return;

            // Only a robot being driven turns on the spot; a stagger or a death breaks into the turn.
            if (__next != RobotState.Active) IsTurningInPlace = false;

            RobotState __previous = State;
            State = __next;
            StateChanged?.Invoke(this, __previous);
        }

        private void Stagger(in RobotPunchInfo __info)
        {
            SetState(RobotState.Staggered);
            _stateTimer = _config.staggerLockTime;

            // Left alone until it has been back on its feet for its recovery time, where it has one. A robot
            // punched again the moment its reeling ends never moves between punches, and the first punch to
            // land decides the fight. The reeling is in its own time, longer in water.
            if (_config.staggerRecoveryTime > 0f)
            {
                float __pace = _motor != null ? _motor.Pace : 1f;
                _invulnerableUntil = Mathf.Max(_invulnerableUntil,
                    Time.time + _config.staggerLockTime / __pace + _config.staggerRecoveryTime);
            }

            if (_animationHandler != null) _animationHandler.PlayStagger();

            KnockBack(__info, 1f);
        }

        /// <summary>
        /// Knocks the robot back along the punch: it slides away at the settings' Knockback Speed times
        /// <paramref name="__scale"/>, slowing to a stop over Knockback Time, and is lifted off its feet by Knockback
        /// Lift. The slide is the motor's (see <see cref="OctoRobotMotor.Shove"/>), so the robot's braking does not take
        /// it straight back out.
        /// </summary>
        private void KnockBack(in RobotPunchInfo __info, float __scale)
        {
            Vector3 __push = __info.Direction;
            __push.y = 0f;
            if (__push.sqrMagnitude < 0.0001f) __push = -transform.forward;
            __push.Normalize();

            // A hammer blow shoves further than a punch (RobotPunchInfo.KnockbackScale; never 0, which a default one has).
            if (__info.KnockbackScale > 0f) __scale *= __info.KnockbackScale;

            _motor.Shove(__push * (_config.knockbackSpeed * __scale), _config.knockbackTime);
            if (_config.knockbackLift > 0f) _motor.AddVelocity(Vector3.up * _config.knockbackLift);
        }

        /// <summary>
        /// Whether the robot, gone past the depth at which a fall counts as leaving the level, is still in the air on its
        /// way down to water under it and not in it yet (<see cref="OctoRobotWater"/>). The fall counts once it is in, which
        /// is after its splash: a robot knocked off a ledge over a pool goes into the water and dies there, rather than
        /// stopping dead just above it with no splash, as one on a high ledge over deep water did when the depth ran out
        /// before the surface. Never for a robot without the water component, or one standing on something.
        /// </summary>
        private bool IsFallingIntoWater()
        {
            if (_water == null || !_water.isActiveAndEnabled || _water.InWater || _motor.IsGrounded) return false;
            return _water.IsOverWater();
        }

        /// <summary>
        /// Destroyed: by punches, by something heavy coming down on top of it (<see cref="DestroyFromAbove"/>), or by falling
        /// out of the level (<paramref name="__fell"/>). Fallen, its death is the Coop Robot's: it stops dead in
        /// the air where it is, its character motor stopped as while it is gone, and dies there, going after the settings'
        /// Fall Death Duration, its 0.8 s, in place of Death Duration, which is timed for a body coming down dead on the
        /// ground. Gone, it plays the Coop Robot's falling death where it hangs (OctoRobotEffects). Falling on at full speed
        /// through its death, it went over a kilometre further down, its effect far below the camera that trailed it.
        /// </summary>
        private void Die(bool __fell = false)
        {
            if (State == RobotState.Dead) return;

            DiedFalling = __fell;
            SetState(RobotState.Dead);
            _stateTimer = __fell ? _config.fallDeathDuration : _config.deathDuration;

            // Held where it is till it goes: hidden then, or removed, both with the motor still stopped, and Respawn starts it.
            if (__fell && _motor.Motor != null)
            {
                _motor.Motor.BaseVelocity = Vector3.zero;
                _motor.Motor.enabled = false;
            }

            if (_animationHandler != null) _animationHandler.SetDead(true);
            Died?.Invoke(this);
        }

        /// <summary>
        /// The death has played. A robot that does not respawn is hidden and, a moment later, switched off. One
        /// that does goes back to where it started, with whoever is steering it still in charge: at once, or
        /// after being gone for its respawn delay.
        /// <para>Runs from Update, so the teleport is not undone by a motor step in progress.</para>
        /// </summary>
        private void FinishDeath()
        {
            // Raised first, while the body is still where it died, so the last effect has somewhere to play.
            Vanished?.Invoke(this);

            if (!_config.respawnsAfterDeath)
            {
                Remove();
                return;
            }

            if (_config.respawnDelay > 0f)
            {
                SetGone(true);
                _stateTimer = _config.respawnDelay;
                return;
            }

            Respawn();
        }

        /// <summary>
        /// Takes the robot out of the level for the wait before it respawns, and puts it back: its model out of
        /// sight, its body out of everything's way, and its character motor stopped, which holds it where it
        /// is. A motor left running would go on moving a robot nobody can see. One destroyed by falling off the
        /// level would keep falling for the whole wait, and the camera, which follows its driver, with it.
        /// </summary>
        private void SetGone(bool __gone)
        {
            _gone = __gone;

            if (_model != null) _model.SetActive(!__gone);
            if (_body != null) _body.enabled = !__gone;
            if (_motor.Motor != null) _motor.Motor.enabled = !__gone && !IsNetworkFollower;
        }

        /// <summary>
        /// Measures its Fall Kill Depth down from this height from now on, in place of where it started (until it stands
        /// lower still): for one that
        /// starts high above the floor it is meant to jump down to, as the red robots in the Hammer Area's pipes do
        /// (OctoRobotPipeAmbush). Without it, a drop from a pipe deeper than the Fall Kill Depth destroyed it.
        /// </summary>
        public void MeasureFallFrom(float __height)
        {
            _fallFromHeight = __height;
        }

        /// <summary>The height its Fall Kill Depth is measured down from now (see <see cref="MeasureFallFrom"/>).</summary>
        public float FallMeasuredFrom => _fallFromHeight;

        /// <summary>
        /// From now on it respawns here, facing this way, in place of where it started: a checkpoint it has reached
        /// (OctoRobotCheckpoints). Its Fall Kill Depth is not moved by this.
        /// </summary>
        public void SetRespawnPoint(Vector3 __position, Quaternion __rotation)
        {
            _respawnPosition = __position;
            _respawnRotation = Quaternion.Euler(0f, __rotation.eulerAngles.y, 0f);
        }

        /// <summary>Puts it back at its respawn point, whole again, to play its respawn before it can be steered.</summary>
        private void Respawn()
        {
            // Back in the level before it is moved: the motor has to be running to be told where to go. One held in the air
            // where it fell out of the level (see Die) and back with no wait was never gone, and is started here.
            bool __wasGone = _gone;
            if (__wasGone) SetGone(false);
            else if (_motor.Motor != null) _motor.Motor.enabled = !IsNetworkFollower;

            _motor.Teleport(_respawnPosition, _respawnRotation);

            _hitCount = 0;
            _invulnerableUntil = 0f;

            if (_animationHandler != null)
            {
                _animationHandler.SetDead(false);
                _animationHandler.TriggerRespawn(__wasGone);
            }

            SetState(RobotState.Respawning);
            _stateTimer = _config.respawnDuration;

            Respawned?.Invoke(this);
            AnyRespawned?.Invoke(this);
        }

        private void Remove()
        {
            _removed = true;
            _removalTimer = RemovalLinger;

            if (_model != null) _model.SetActive(false);
            if (_body != null)
            {
                Bodies.Remove(_body);
                _body.enabled = false;
            }

            if (_motor.Motor != null) _motor.Motor.enabled = false;
        }

        #endregion

        #region [ ===== Knocked About ===== ]

        /// <summary>
        /// Staggers the robot back along <paramref name="__info"/> as a punch that lands does (it reels, and slides back at
        /// the settings' Knockback Speed times the info's Knockback Scale), without counting towards Hits To Kill: for
        /// something that knocks it about without hurting it, such as a pogo's stomp landing near it (Octo.Robot.Pogo), or
        /// Layers 2 and 3 of the ring of the hammer's power slam (OctoRobotHammerSlam).
        /// False, and nothing happens, while it cannot be knocked about: parked, destroyed, coming back, or still getting
        /// over the last blow.
        /// </summary>
        public bool StaggerBack(in RobotPunchInfo __info)
        {
            if (!enabled || _removed || IsNetworkFollower) return false;
            if (State == RobotState.Parked || State == RobotState.Dead || State == RobotState.Respawning) return false;
            if (Time.time < _invulnerableUntil) return false;

            _invulnerableUntil = Time.time + _config.postHitInvulnerability;
            Stagger(__info);
            return true;
        }

        /// <summary>
        /// A blow that destroys it at once, however many hits it has taken and however lately: Layer 1 of the ring of the
        /// hammer's power slam, the nearest (OctoRobotHammerSlam, through OctoRobotCombat.LandShock). It counts as the last
        /// of its Hits To Kill, so that whatever hears its punches sees the blow that destroyed it, and it goes down sliding
        /// back along <paramref name="__info"/> at the settings' Knockback Speed times the info's Knockback Scale (not times
        /// Finishing Knockback: the slam says how far). False, and nothing happens, while it cannot be hit: parked,
        /// destroyed already, coming back, of the attacker's side, or a copy that follows the network.
        /// </summary>
        public bool ReceiveKillingBlow(in RobotPunchInfo __info)
        {
            if (!enabled || _removed || IsNetworkFollower) return false;
            if (State == RobotState.Parked || State == RobotState.Dead || State == RobotState.Respawning) return false;
            if (__info.Attacker != null && __info.Attacker._team == _team) return false;

            _hitCount = Mathf.Max(_hitCount + 1, _config.hitsToKill);
            _hitCountClearsAt = _config.hitResetTime > 0f ? Time.time + _config.hitResetTime : float.PositiveInfinity;
            _invulnerableUntil = Time.time + _config.postHitInvulnerability;

            Punched?.Invoke(this, __info);

            Die();
            KnockBack(__info, 1f);
            return true;
        }

        /// <summary>
        /// Destroyed by something heavy that has come down on top of it, such as a pogo landing on it (Octo.Robot.Pogo): at
        /// once, however many hits it has taken and however lately. Its death is its usual one, as from its last punch but
        /// with no push: its body comes down dead, its death slam, its burst, and it comes back at its respawn point. And
        /// first the crush where it was come down on, <paramref name="__contact"/>, on its top (<see cref="DestroyedFromAbove"/>).
        /// False, and nothing happens, while it cannot be: parked, destroyed already, or coming back.
        /// </summary>
        public bool DestroyFromAbove(Vector3 __contact)
        {
            if (!enabled || _removed || IsNetworkFollower) return false;
            if (State == RobotState.Parked || State == RobotState.Dead || State == RobotState.Respawning) return false;

            Die();
            DestroyedFromAbove?.Invoke(this, __contact);
            return true;
        }

        #endregion

        #region [ ===== IRobotPunchable ===== ]

        /// <summary>
        /// Takes a punch from another robot. Counted towards <see cref="OctoRobotConfig.hitsToKill"/>: the last
        /// one destroys it, any other makes it reel and slides it back.
        /// </summary>
        public bool ReceiveRobotPunch(in RobotPunchInfo __info)
        {
            if (!enabled || _removed || IsNetworkFollower) return false;
            if (State == RobotState.Parked || State == RobotState.Dead || State == RobotState.Respawning) return false;
            if (__info.Attacker != null && __info.Attacker._team == _team) return false;
            if (Time.time < _invulnerableUntil) return false;

            _hitCount++;
            _hitCountClearsAt = _config.hitResetTime > 0f ? Time.time + _config.hitResetTime : float.PositiveInfinity;
            _invulnerableUntil = Time.time + _config.postHitInvulnerability;

            Punched?.Invoke(this, __info);

            if (_hitCount >= _config.hitsToKill)
            {
                // The destroying punch sends it further: it goes down sliding back.
                Die();
                KnockBack(__info, _config.finishingKnockbackScale);
            }
            else
            {
                Stagger(__info);
            }

            return true;
        }

        #endregion

        #region [ ===== IRobotRammable ===== ]

        /// <summary>
        /// Run into by another robot's dash (OctoRobotCombat): it reels and slides back along <paramref name="__info"/> as
        /// from a punch, unhurt (see <see cref="StaggerBack"/>). False, and nothing happens, for a robot on the dasher's side,
        /// and while it cannot be knocked about.
        /// </summary>
        public bool ReceiveRobotRam(in RobotPunchInfo __info)
        {
            if (__info.Attacker != null && __info.Attacker._team == _team) return false;

            return StaggerBack(__info);
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        /// <summary>
        /// The boxes its drawn body is kept out of walls with: the settings' Body Shape in blue, while Keep Body Out Of Walls
        /// is on, at the size the model is drawn at (in the scene the prefab's, while the game runs the settings' Size); and,
        /// while the game runs with Body Out When Knocked Back on, the body as it is posed this frame in orange.
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            if (_config == null) return;

            float __size = _model != null && _modelScaleAsBuilt > 0f ? _model.transform.localScale.y / _modelScaleAsBuilt : Size;
            if (_config.keepBodyOutOfWalls && _config.bodyShape != null)
            {
                Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.9f);
                _config.bodyShape.DrawGizmos(transform.position, transform.rotation, __size, _config.bodyGap * __size);
            }

            if (Application.isPlaying && _config.bodyOutOfWallsWhenKnockedBack && _motor != null && _motor.PoseHull != null)
            {
                Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);
                _motor.PoseHull.DrawGizmos(transform.position, transform.rotation, __size, _config.bodyGap * __size);
            }
        }

        #endregion
    }
}
