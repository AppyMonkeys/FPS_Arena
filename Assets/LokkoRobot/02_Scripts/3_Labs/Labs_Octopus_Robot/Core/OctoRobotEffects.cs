using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>
    /// A robot's particle effects: the impact where a punch lands, the burst when it is destroyed, the slam of its
    /// body hitting the ground as it falls dead, the crush when something heavy comes down on its top and destroys it
    /// (OctoRobot_CrushedFromAbove), the puff when it squashes something underfoot, and the activation
    /// effect that plays round it when a pilot boards, and again when the pilot gets out.
    /// <para>
    /// The impact, burst and squash systems are children of the robot prefab, as the Coop Robot's are, and are
    /// moved to wherever they are needed each time they play. They simulate in world space, so they stay where
    /// they went off while the robot moves on, and on unscaled time, so they keep moving through the hit stop
    /// that a landed punch brings with it.
    /// </para>
    /// <para>
    /// The activation effect is a prefab of its own, made once under the robot and replayed: the start-up
    /// smoke, OctoRobot_StartupSmoke, whose vents are placed for a robot standing in its parked pose.
    /// </para>
    /// <para>
    /// So is the burst where a punch lands, OctoRobot_PunchImpact (a few copies, used in turn): the glow of the contact,
    /// as big as the robot, on real time like the flash. Its sparks and dust are switched off in the prefab: they burst
    /// at the contact and hung there while the punched robot was knocked away; the hit blast below carries the debris.
    /// </para>
    /// <para>
    /// And, on the robot a punch lands on, pieces knocked loose: OctoRobot_HitBlast, gold shards bursting out of its back
    /// where the line of the punch comes through, on with the punch. A few at once, then a stream for a moment from the
    /// same spot. The shards live in this robot's own space, so they are carried along as it is
    /// knocked back and fly out of its body at their own speed, rather than being left where the punch landed. And, while the punch slides it back, OctoRobot_SkidDust kicked up at its feet. Both on game time,
    /// so the hit stop holds them and they go when it ends.
    /// </para>
    /// <para>
    /// The death slam is one too, OctoRobot_DeathSlam: dust, rubble and grit from the ground the body lands on. It
    /// runs on game time, since the body comes down after the destroying punch's hit stop is over.
    /// </para>
    /// <para>
    /// And so is the death of a robot that has fallen out of the level, OctoRobot_FallDeath: the Coop Robot's falling
    /// death (its PlayerFallingDeath), played where the robot goes in place of the destroyed burst, as an object of its own
    /// in the scene (see PlayFallDeath).
    /// </para>
    /// <para>
    /// When a punch lands on the robot its whole body also flashes white: every drawn part's emission is turned up
    /// for a moment through a property block, so the shared materials are never changed. The robots' materials have
    /// emission switched on, at black, for this. An NPC robot charging up glows with heat the same way (see
    /// SetChargeGlow, played by OctoRobotChargeUp), under any flash.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(OctoRobot))]
    public class OctoRobotEffects : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [FormerlySerializedAs("punchFlash")]
        [SerializeField]
        [TitleGroup("Punch impact")]
        [Tooltip("The flash at the point a punch lands.")]
        private ParticleSystem _punchFlash;

        [FormerlySerializedAs("punchWaves")]
        [SerializeField]
        [TitleGroup("Punch impact")]
        [Tooltip("The ring that spreads from the same point. Several copies, used in turn, so punches landing " +
                 "close together each get their own. Not on the hammer's blows: they show a broken ring of darker " +
                 "electricity of their own (OctoRobotHammerHitEffects' wave).")]
        private ParticleSystem[] _punchWaves;

        [FormerlySerializedAs("impactRetriggerDelay")]
        [SerializeField]
        [TitleGroup("Punch impact")]
        [SuffixLabel("s", true)]
        [Tooltip("The shortest time between two impact effects, in seconds of real time. Both fists of the " +
                 "looping punch can land within a few frames of each other. A punch that lands is held back only by " +
                 "another that landed, never by a fist's glancing impact on a wall or a blocked punch's flash just before it.")]
        [MinValue(0)] private float _impactRetriggerDelay = 0.08f;

        [SerializeField]
        [TitleGroup("Punch impact")]
        [AssetsOnly]
        [Tooltip("The burst where a punch lands on a robot: OctoRobot_PunchImpact, a copy of Voxel Arsenal's melee " +
                 "impact: the glow where the fist meets the body (its sparks and dust are switched off in the prefab; the hit " +
                 "blast carries the debris). Aimed on with the punch. Laid out for a robot " +
                 "of the size it was built at; it grows with the robot.")]
        private GameObject _impactBurstPrefab;

        [SerializeField]
        [TitleGroup("Punch impact")]
        [ShowIf(nameof(_impactBurstPrefab))]
        [Tooltip("How big that burst plays, for a robot as built (times its Size).")]
        [MinValue(0)] private float _impactBurstSize = 5f;

        [SerializeField]
        [TitleGroup("Punch impact")]
        [ShowIf(nameof(_impactBurstPrefab))]
        [Tooltip("And how much bigger for the punch that destroys a robot.")]
        [MinValue(1)] private float _finishingBurstScale = 1.6f;

        [SerializeField]
        [TitleGroup("Hit blast", "Gold shards knocked off this robot's body where a punch lands on it. Size and places: settings asset, Combat tab")]
        [AssetsOnly]
        [Tooltip("OctoRobot_HitBlast: a copy of Voxel Arsenal's SparkleExplosionYellow, a glow and gold shards in a cone " +
                 "along its forward, for a robot as built: a few at once, then a stream for 0.4 s. Played on the robot's back where " +
                 "the line of the punch comes through, aimed on with the punch, and " +
                 "carried along with it as it is knocked back (its particles live in the robot's space). On game time, so " +
                 "the shards sit through the hit stop and pour out when it ends.")]
        private GameObject _hitBlastPrefab;

        [SerializeField]
        [TitleGroup("Knockback dust", "Kicked up at the feet while a punch slides this robot back")]
        [AssetsOnly]
        [Tooltip("OctoRobot_SkidDust: a puff of sand-coloured dust (a copy of Voxel Arsenal's DustCircleBright puffs), " +
                 "thrown up and back against the slide, for a robot as built.")]
        private GameObject _skidDustPrefab;

        [SerializeField]
        [TitleGroup("Knockback dust")]
        [ShowIf(nameof(_skidDustPrefab))]
        [Tooltip("How big each puff is, for a robot as built (times its Size). 0 for none.")]
        [MinValue(0)] private float _skidDustSize = 1f;

        [SerializeField]
        [TitleGroup("Knockback dust")]
        [ShowIf(nameof(_skidDustPrefab))]
        [SuffixLabel("s", true)]
        [Tooltip("How often a puff is kicked up at each foot while it slides, in seconds of game time.")]
        [MinValue(0.02)] private float _skidDustInterval = 0.06f;

        [FormerlySerializedAs("destroyedBurst")]
        [SerializeField]
        [TitleGroup("Destroyed")]
        [Tooltip("The burst at the robot's chest as its death finishes: the moment it goes, to be removed or " +
                 "to respawn once its respawn delay is up.")]
        private ParticleSystem _destroyedBurst;

        [SerializeField]
        [TitleGroup("Death slam", "Played where the body hits the ground as the robot falls dead")]
        [AssetsOnly]
        [Tooltip("The dust, rubble and grit thrown up where the falling body hits the ground: OctoRobot_DeathSlam. " +
                 "Laid out for a robot of the size it was built at, lying along the effect's forward from where " +
                 "its chest comes down. How big it plays is the settings' Death Slam Size.")]
        private GameObject _deathSlamPrefab;

        [SerializeField]
        [TitleGroup("Fall death", "Played where it goes, after falling out of the level. Size and time: settings asset, Death tab")]
        [AssetsOnly]
        [Tooltip("The Coop Robot's falling death, OctoRobot_FallDeath: a copy of its PlayerFallingDeath (Voxel Arsenal's " +
                 "skull death: a burst of smoke with a glow and sparks, a skull, then a last puff of ash and fire 1.2 s " +
                 "on). Played at the robot's feet as it goes, as the Coop Robot plays it, in place of the destroyed burst. " +
                 "Laid out for a robot as built: the prefab's own scale is the Coop Robot's for a robot that size.")]
        private GameObject _fallDeathPrefab;

        [SerializeField]
        [TitleGroup("Crushed from above", "Played where something heavy came down on its top and destroyed it, as a pogo landing on it")]
        [AssetsOnly]
        [Tooltip("OctoRobot_CrushedFromAbove: the robot's own pieces bursting out sideways from under what came down on it " +
                 "(plates in its yellow, orange and red, dark bits of its frame), orange sparks cooling to red, a flat star of " +
                 "orange blades and a white flash at the contact (on real time, so they show through the hit stop), dark smoke " +
                 "rising off its top, and, a beat later, dust and grit at its feet, the blow reaching the ground. Laid out for a " +
                 "robot as built, at the contact, facing as the robot faces; its 'At Feet' part is moved to the feet. Played " +
                 "before its usual death, which goes on as ever.")]
        private GameObject _crushedPrefab;

        [SerializeField]
        [TitleGroup("Crushed from above")]
        [ShowIf(nameof(_crushedPrefab))]
        [Tooltip("How big it plays, for a robot as built (times its Size). 0 for none.")]
        [MinValue(0)] private float _crushedSize = 1f;

        [SerializeField]
        [TitleGroup("Crushed from above")]
        [LabelText("Hit Stop")]
        [Tooltip("The game holds still the moment it is come down on, as for the punch that destroys a robot (the scene's " +
                 "OctoHitStop, Finishing blow): the flash and the star show through it, and everything else bursts out as it ends.")]
        private bool _crushedHitStop = true;

        [SerializeField]
        [TitleGroup("Crushed from above")]
        [LabelText("Body Flash")]
        [Tooltip("Its whole body flashes the moment it is come down on, as when a punch lands on it (Combat tab, Hit Effects).")]
        private bool _crushedBodyFlash = true;

        [FormerlySerializedAs("squashPuffs")]
        [SerializeField]
        [TitleGroup("Squash")]
        [Tooltip("The puff where something is squashed underfoot. Several copies, used in turn.")]
        private ParticleSystem[] _squashPuffs;

        [FormerlySerializedAs("activationParent")]
        [SerializeField]
        [TitleGroup("Activation", "Played on the robot when a pilot boards it, when it respawns, and when the pilot gets out")]
        [ShowIf(nameof(PlaysActivation))]
        [InfoBox("OctoRobotActivationVfxCheat is on this robot. Its effect, size, height and duration are used in " +
                 "place of the four values below.", InfoMessageType.Warning, nameof(CheatIsPresent))]
        [Tooltip("Where the activation effect is made: an object at the robot's feet.")]
        private Transform _activationParent;

        [FormerlySerializedAs("activationVfxPrefab")]
        [SerializeField]
        [TitleGroup("Activation")]
        [ShowIf(nameof(PlaysActivation))]
        [AssetsOnly]
        [Tooltip("The effect played on the robot when a pilot boards it, again when it respawns, and when the " +
                 "pilot gets out: the start-up smoke.")]
        private GameObject _activationVfxPrefab;

        [FormerlySerializedAs("activationVfxScale")]
        [SerializeField]
        [TitleGroup("Activation")]
        [ShowIf(nameof(PlaysActivation))]
        [Tooltip("Size of the activation effect. The effect scales with its parent.")]
        [MinValue(0.01)] private float _activationVfxScale = 3f;

        [FormerlySerializedAs("activationVfxYOffset")]
        [SerializeField]
        [TitleGroup("Activation")]
        [ShowIf(nameof(PlaysActivation))]
        [SuffixLabel("m", true)]
        [Tooltip("Height of the activation effect above the robot's feet, in metres.")]
        private float _activationVfxYOffset = 0f;

        [FormerlySerializedAs("activationVfxDuration")]
        [SerializeField]
        [TitleGroup("Activation")]
        [ShowIf(nameof(PlaysActivation))]
        [SuffixLabel("s", true)]
        [Tooltip("How long the activation effect plays, in seconds. 0 keeps it on for as long as the robot is piloted.")]
        [MinValue(0)] private float _activationVfxDuration = 3f;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>
        /// The falling body counts as down once its chest has come down to this share of the height it was at when
        /// the robot was destroyed. Falling flat on its back, the chest passes half that height on the frame the
        /// back hits the ground, and comes to rest at about 40% of it.
        /// </summary>
        private const float FallenChestShare = 0.5f;

        /// <summary>
        /// How far the shockwave of the slam spreads over the ground, in metres, for a robot of the size it was built
        /// at: a little further than the body is long.
        /// </summary>
        private const float DeathSlamWaveRadius = 12f;

        /// <summary>How far below the chest the ground is looked for, in metres for a robot of the size it was built at.</summary>
        private const float DeathSlamGroundReach = 15f;

        /// <summary>The share of the body flash spent at full strength, before it fades.</summary>
        private const float BodyFlashHoldShare = 1f / 3f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        #endregion

        #region [ ===== Static Events ===== ]

        /// <summary>
        /// Raised when a robot's death slam plays: the robot, and the point on the ground its body hit. For effects
        /// that follow the level as a whole, such as the camera's (see OctoCameraEffectHandler).
        /// </summary>
        public static event Action<OctoRobot, Vector3> AnyDeathSlam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyDeathSlam = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;

        private int _nextWave;
        private int _nextPuff;
        private float _lastImpactAt = float.NegativeInfinity;

        /// <summary>When the last landed punch's impact played (see <see cref="PlayPunchImpact"/>), in real time.</summary>
        private float _lastLandedImpactAt = float.NegativeInfinity;

        /// <summary>The punch rings' scales as made, which the settings' Ring Size is times (see <see cref="SizeRings"/>).</summary>
        private Vector3[] _waveScales = new Vector3[0];

        /// <summary>The punch flash's own scale, as on the prefab: a blocked punch's flash is played at a share of it.</summary>
        private Vector3 _flashScale = Vector3.one;

        // The impact bursts: a few copies, used in turn, made the first time one plays, with the gravity each system
        // was made with (scaled with the burst, as the death slam's is). Never serialized: the Editor's script reload
        // would bring a null array back as an empty one, and they would never be made.
        [NonSerialized] private GameObject[] _impactBursts;
        [NonSerialized] private ParticleSystem[][] _impactBurstSystems;
        [NonSerialized] private float[][] _impactBurstGravity;
        private int _nextBurst;

        /// <summary>How many impact bursts can be playing at once.</summary>
        private const int ImpactBurstCopies = 3;

        // The hit blasts and the skid dust: copies used in turn, made the first time one plays, with each system's
        // gravity and drag as made (scaled with the copy, as the death slam's are). Never serialized, as the bursts.
        [NonSerialized] private PooledEffect[] _hitBlasts;
        private int _nextBlast;
        [NonSerialized] private PooledEffect[] _skidPuffs;
        private int _nextPuffCopy;
        private float _nextSkidAt;
        private readonly List<Vector3> _blastPoints = new List<Vector3>(8);
        private readonly List<Vector3> _blastDirections = new List<Vector3>(8);

        /// <summary>How many hit blasts can be playing at once: two punches' worth of a finishing blow's.</summary>
        private const int HitBlastCopies = 10;

        /// <summary>How many skid puffs can be playing at once.</summary>
        private const int SkidPuffCopies = 16;

        // The crush from above: copies used in turn, made the first time one plays, never serialized, as the blasts.
        [NonSerialized] private PooledEffect[] _crushes;
        [NonSerialized] private Transform[] _crushFeet;
        private int _nextCrush;

        /// <summary>How many crushes can be playing at once: the next destroyed from above while the last still hangs in the air.</summary>
        private const int CrushCopies = 2;

        /// <summary>The part of the crush that is moved to the robot's feet when it plays.</summary>
        private const string CrushFeetName = "At Feet";

        /// <summary>
        /// The puffs of skid dust a slam into a wall blows off it (see <see cref="PlayWallSlam"/>): how much bigger than a skid
        /// puff, and how far either side of where the back met the wall, in metres for the robot as built (times its Size).
        /// </summary>
        private const float WallSlamDustScale = 2f;
        private const float WallSlamDustSpread = 2f;

        /// <summary>The finishing blow's blast, as a share of a landed punch's.</summary>
        private const float FinishingBlastScale = 1.4f;

        private GameObject _activationInstance;
        private GameObject _activationInstanceSource;
        private ParticleSystem[] _activationSystems;
        private bool _activationPlaying;
        private float _activationStopAt;

        // The stomp's shockwave: a copy of the first punch wave, laid flat, made the first time it is needed.
        private ParticleSystem _stompWave;
        private bool _stompWaveMade;
        private float _stompWaveStartSize;

        // The death slam: made the first time it plays, with the gravity and drag each of its systems was made with.
        // Particles in world space speed up with their system's scale while gravity and drag do not, so these are
        // scaled with it each time, to keep the shape of the throw the same at any size.
        private GameObject _deathSlamInstance;
        private ParticleSystem[] _deathSlamSystems;
        private float[] _deathSlamGravity;
        private float[] _deathSlamDrag;

        // The falling death: made the first time it plays, an object of its own in the robot's scene (see PlayFallDeath),
        // and its top system, which plays the rest.
        private GameObject _fallDeathInstance;
        private ParticleSystem _fallDeathSystem;

        // Watching the destroyed robot's chest come down, to play the slam the moment its body hits the ground.
        private bool _watchingFall;
        private float _chestHeightAtDeath;
        private readonly RaycastHit[] _groundHits = new RaycastHit[8];

        // The body flash: the drawn parts, found the first time it plays (never serialized, as the bursts above), and
        // when the one showing started.
        [NonSerialized] private Renderer[] _bodyRenderers;
        private MaterialPropertyBlock _bodyFlashBlock;
        private bool _bodyFlashOn;
        private float _bodyFlashStartedAt;

        // The heat of an NPC robot charging up (see SetChargeGlow), and each drawn part's own glow as its material has
        // it, which the heat goes on top of. Found with the parts, never serialized.
        private Color _chargeGlow = Color.black;
        [NonSerialized] private Color[] _bodyOwnGlow;

        // What a tuning tool may put in place of the serialized activation values while it is present.
        private bool _hasOverride;
        private GameObject _overridePrefab;
        private float _overrideScale;
        private float _overrideYOffset;
        private float _overrideDuration;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>
        /// Whether a punch that lands shows the punch's own ring (Punch Waves): on, unless something shows a ring of its own
        /// in its place. The hammer's blows do (see <see cref="OctoRobotHammerHitEffects"/>): a broken ring of darker
        /// electricity, its wave.
        /// </summary>
        public bool ShowsPunchRing { get; set; } = true;

        /// <summary>For the Inspector: only the robot the player drives plays the activation effect.</summary>
        private bool PlaysActivation => !TryGetComponent(out OctoRobot __robot) || __robot.Team == RobotTeam.Player;

        /// <summary>
        /// For the Inspector: whether the temporary cheat is on this robot. Looked up by name, so that deleting the
        /// cheat's script leaves nothing here that refers to it.
        /// </summary>
        private bool CheatIsPresent => GetComponent("OctoRobotActivationVfxCheat") != null;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            if (_punchFlash != null) _flashScale = _punchFlash.transform.localScale;

            // The rings' sizes as made, which the settings' Ring Size is times.
            _waveScales = new Vector3[_punchWaves != null ? _punchWaves.Length : 0];
            for (int __i = 0; __i < _waveScales.Length; __i++)
            {
                _waveScales[__i] = _punchWaves[__i] != null ? _punchWaves[__i].transform.localScale : Vector3.one;
            }
        }

        private void OnEnable()
        {
            if (_robot == null) return;

            _robot.Activated += HandleActivated;
            _robot.Respawned += HandleRespawned;
            _robot.InputReleased += HandleInputReleased;
            _robot.Died += HandleDied;
            _robot.DestroyedFromAbove += HandleDestroyedFromAbove;
            _robot.Vanished += HandleVanished;
            _robot.Punched += HandlePunched;
        }

        private void OnDisable()
        {
            if (_robot == null) return;

            _robot.Activated -= HandleActivated;
            _robot.Respawned -= HandleRespawned;
            _robot.InputReleased -= HandleInputReleased;
            _robot.Died -= HandleDied;
            _robot.DestroyedFromAbove -= HandleDestroyedFromAbove;
            _robot.Vanished -= HandleVanished;
            _robot.Punched -= HandlePunched;

            EndBodyFlash();
            SetChargeGlow(Color.black);
        }

        private void OnDestroy()
        {
            // An object of its own in the scene, not one under the robot (see PlayFallDeath): it goes with the robot.
            if (_fallDeathInstance != null) Destroy(_fallDeathInstance);
        }

        private void Update()
        {
            if (_activationPlaying && Time.time >= _activationStopAt) StopActivation();
        }

        private void LateUpdate()
        {
            // After the Animator has posed the body for this frame.
            if (_watchingFall) TickFallWatch();
            if (_bodyFlashOn) TickBodyFlash();
            TickSkidDust();
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleActivated(OctoRobot __robot)
        {
            // Only a pilot boarding gets the fanfare. An NPC's brain taking hold of its robot is not an event.
            if (__robot.Team == RobotTeam.Player) PlayActivation();
        }

        private void HandleRespawned(OctoRobot __robot)
        {
            _watchingFall = false;
            if (__robot.Team == RobotTeam.Player) PlayActivation();
        }

        private void HandleInputReleased(OctoRobot __robot)
        {
            // The pilot has got out and left the robot standing: it steams as it shuts down, as it did starting
            // up. Let go of in any other way, it only stops.
            if (__robot.Team == RobotTeam.Player && __robot.State == RobotState.Parked && isActiveAndEnabled)
            {
                PlayActivation();
                return;
            }

            StopActivation();
        }

        private void HandleDied(OctoRobot __robot)
        {
            StopActivation();
            BeginFallWatch();
        }

        private void HandleDestroyedFromAbove(OctoRobot __robot, Vector3 __contact)
        {
            PlayCrushedFromAbove(__contact);
        }

        private void HandleVanished(OctoRobot __robot)
        {
            // Whatever has not come down by now never will: the body is gone.
            _watchingFall = false;

            // Fallen out of the level: it goes in the Coop Robot's falling death, as the Coop Robot does, not the burst.
            if (__robot.DiedFalling && _fallDeathPrefab != null)
            {
                PlayFallDeath();
                return;
            }

            if (_destroyedBurst == null) return;

            Vector3 __chest = __robot.Animation != null
                ? __robot.Animation.GetChestPosition(__robot.transform)
                : __robot.transform.position + Vector3.up * 8f;
            PlayAt(_destroyedBurst, __chest);
        }

        private void HandlePunched(OctoRobot __robot, RobotPunchInfo __info)
        {
            // Every punch that lands, the one that destroys it included. A blocked one is never raised here.
            PlayBodyFlash();

            // Raised before the robot dies of it: the last punch is the one that takes the count to the end.
            OctoRobotConfig __config = __robot != null ? __robot.Config : null;
            bool __finishing = __config != null && __robot.HitsTaken >= __config.hitsToKill;
            PlayHitBlast(__info.Point, __info.Direction, __finishing);
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// The flash and ring of a punch landing at <paramref name="__point"/> (the ring while <see cref="ShowsPunchRing"/>),
        /// and the burst driven on along <paramref name="__push"/>, the way the punch went, to behind the body it hit. Bigger
        /// for the punch that destroys a robot.
        /// Held back only by another landed punch's a moment before (Impact Retrigger Delay), not by a fist's glancing
        /// impact on a wall or a blocked punch's flash: a blow that grazes the top of the block a pogo stands on, on its way
        /// into the pogo, still shows where it lands.
        /// </summary>
        public void PlayPunchImpact(Vector3 __point, Vector3 __push, bool __finishing = false)
        {
            if (Time.unscaledTime - _lastLandedImpactAt < _impactRetriggerDelay) return;
            _lastLandedImpactAt = Time.unscaledTime;
            _lastImpactAt = Time.unscaledTime;

            if (_punchFlash != null) _punchFlash.transform.localScale = _flashScale * FlashSize;
            PlayAt(_punchFlash, __point);
            if (ShowsPunchRing)
            {
                SizeRings();
                PlayNext(_punchWaves, ref _nextWave, __point);
            }

            PlayImpactBurst(__point, __push, __finishing ? _finishingBurstScale : 1f);
        }

        /// <summary>
        /// A punch that reached a robot still shrugging off the last one, at <paramref name="__point"/>: the flash
        /// alone, at <paramref name="__size"/> of its size for a punch that lands, and no ring. Nothing at 0.
        /// </summary>
        public void PlayBlockedImpact(Vector3 __point, float __size)
        {
            if (_punchFlash == null || __size <= 0f) return;
            if (Time.unscaledTime - _lastImpactAt < _impactRetriggerDelay) return;
            _lastImpactAt = Time.unscaledTime;

            // The flash scales with its hierarchy, so its own scale sizes it.
            _punchFlash.transform.localScale = _flashScale * (FlashSize * __size);
            PlayAt(_punchFlash, __point);
        }

        /// <summary>
        /// A fist stopped on a wall at <paramref name="__point"/>: the flash, at <paramref name="__size"/> of its size for a
        /// punch that lands, and the burst of sparks and dust, as much smaller, thrown back off the wall along
        /// <paramref name="__outOfWall"/>, towards the robot that punched it. No ring. Nothing at 0.
        /// </summary>
        public void PlayWallImpact(Vector3 __point, Vector3 __outOfWall, float __size)
        {
            if (__size <= 0f) return;
            if (Time.unscaledTime - _lastImpactAt < _impactRetriggerDelay) return;
            _lastImpactAt = Time.unscaledTime;

            if (_punchFlash != null)
            {
                _punchFlash.transform.localScale = _flashScale * (FlashSize * __size);
                PlayAt(_punchFlash, __point);
            }

            PlayImpactBurst(__point, __outOfWall, __size);
        }

        /// <summary>
        /// The robot's back slammed into a wall at <paramref name="__point"/> (see OctoRobotCombat): the flash and the burst of
        /// sparks and dust, at <paramref name="__size"/> of a landed punch's, thrown back off the wall along
        /// <paramref name="__outOfWall"/>, and a puff of the skid dust either side of it, blown off the wall. Never held back
        /// by the punch's own impact a moment before: it is an impact of its own. Nothing at 0.
        /// </summary>
        public void PlayWallSlam(Vector3 __point, Vector3 __outOfWall, float __size)
        {
            if (__size <= 0f || _robot == null) return;
            _lastImpactAt = Time.unscaledTime;

            if (_punchFlash != null)
            {
                _punchFlash.transform.localScale = _flashScale * (FlashSize * __size);
                PlayAt(_punchFlash, __point);
            }

            PlayImpactBurst(__point, __outOfWall, __size);

            Vector3 __out = Vector3.ProjectOnPlane(__outOfWall, Vector3.up);
            if (_skidDustPrefab == null || _skidDustSize <= 0f || __out.sqrMagnitude < 0.0001f) return;
            if (_skidPuffs == null) _skidPuffs = MakePool(_skidDustPrefab, SkidPuffCopies);

            // The skid dust is thrown up and back against the way it is turned: turned into the wall, it blows off it.
            __out.Normalize();
            Vector3 __along = Vector3.Cross(Vector3.up, __out);
            Quaternion __turn = Quaternion.LookRotation(-__out, Vector3.up);
            float __puffSize = _skidDustSize * _robot.Size * __size * WallSlamDustScale;
            float __spread = WallSlamDustSpread * _robot.Size;
            for (int __side = -1; __side <= 1; __side += 2)
            {
                PooledEffect __puff = _skidPuffs[_nextPuffCopy % SkidPuffCopies];
                _nextPuffCopy = (_nextPuffCopy + 1) % SkidPuffCopies;
                PlayPooled(__puff, __point + __along * (__side * __spread), __turn, __puffSize);
            }
        }

        /// <summary>The puff of something squashed at <paramref name="__point"/>.</summary>
        public void PlaySquash(Vector3 __point)
        {
            PlayNext(_squashPuffs, ref _nextPuff, __point);
        }

        /// <summary>
        /// The shockwave of a stomp: a ring that spreads flat over the ground from <paramref name="__point"/> out
        /// to <paramref name="__radius"/>. It is the punch's ring, copied once and laid flat, so it needs no
        /// effect of its own on the prefab; nothing plays on a robot without punch rings.
        /// </summary>
        public void PlayStompWave(Vector3 __point, float __radius)
        {
            if (!_stompWaveMade)
            {
                _stompWaveMade = true;
                MakeStompWave();
            }

            if (_stompWave == null || _stompWaveStartSize <= 0f) return;

            // The ring's size is its start size times its scale (the systems scale with their hierarchy).
            Transform __wave = _stompWave.transform;
            float __parentScale = __wave.parent != null ? __wave.parent.lossyScale.x : 1f;
            float __scale = 2f * __radius / (_stompWaveStartSize * Mathf.Max(0.0001f, __parentScale));
            __wave.localScale = new Vector3(__scale, __scale, __scale);

            PlayAt(_stompWave, __point + Vector3.up * 0.3f);
        }

        /// <summary>
        /// Flashes the robot's whole body, as when a punch lands on it, with the strength, length and colour on its
        /// settings (Combat tab, Hit Effects page). Starts again from full if a flash is already showing; nothing with a
        /// strength or length of 0.
        /// </summary>
        public void PlayBodyFlash()
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            if (__config == null || __config.bodyFlashStrength <= 0f || __config.bodyFlashDuration <= 0f) return;

            _bodyFlashStartedAt = Time.unscaledTime;
            _bodyFlashOn = true;

            // At full at once, so it shows on the frame the punch lands even if no LateUpdate follows before the hit
            // stop's first slow frame is drawn.
            SetBodyGlow(__config.bodyFlashColor * __config.bodyFlashStrength);
        }

        /// <summary>
        /// The body's heat as an NPC robot charges up (see OctoRobotChargeUp): <paramref name="__glow"/> on every drawn
        /// part, on top of the part's own glow, until it is set again; black for none. A punch's flash shows on top of it.
        /// </summary>
        public void SetChargeGlow(Color __glow)
        {
            bool __had = HasChargeGlow;
            _chargeGlow = __glow;

            // The flash's next frame takes the heat in with it.
            if (_bodyFlashOn) return;

            if (HasChargeGlow) SetBodyGlow(Color.black);
            else if (__had) ClearBodyGlow();
        }

        #endregion

        #region [ ===== Body Flash ===== ]

        /// <summary>
        /// Runs the body flash on real time: full for the first third of its length, then easing out to nothing. Read
        /// from the settings every frame, so changing them while it plays takes hold at once.
        /// </summary>
        private void TickBodyFlash()
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            if (__config == null || __config.bodyFlashDuration <= 0f)
            {
                EndBodyFlash();
                return;
            }

            float __share = (Time.unscaledTime - _bodyFlashStartedAt) / __config.bodyFlashDuration;
            if (__share >= 1f)
            {
                EndBodyFlash();
                return;
            }

            float __fade = __share <= BodyFlashHoldShare ? 0f : (__share - BodyFlashHoldShare) / (1f - BodyFlashHoldShare);
            float __weight = 1f - Mathf.SmoothStep(0f, 1f, __fade);
            SetBodyGlow(__config.bodyFlashColor * (__config.bodyFlashStrength * __weight));
        }

        /// <summary>
        /// Takes the flash off every drawn part, leaving a charging robot's heat on them (see SetChargeGlow).
        /// </summary>
        private void EndBodyFlash()
        {
            if (!_bodyFlashOn) return;
            _bodyFlashOn = false;

            if (HasChargeGlow) SetBodyGlow(Color.black);
            else ClearBodyGlow();
        }

        /// <summary>
        /// Takes any glow off every drawn part. No other script puts a property block on the robot's drawn parts, so
        /// clearing the block puts them back exactly as their materials have them.
        /// </summary>
        private void ClearBodyGlow()
        {
            if (_bodyRenderers == null) return;
            foreach (Renderer __renderer in _bodyRenderers)
            {
                if (__renderer != null) __renderer.SetPropertyBlock(null);
            }
        }

        /// <summary>Whether a charging robot's heat is on its body.</summary>
        private bool HasChargeGlow => _chargeGlow.maxColorComponent > 0.0001f;

        /// <summary>
        /// Gives every drawn part of the robot <paramref name="__glow"/> as its emission. While it charges up, the heat
        /// (see SetChargeGlow) is added, and each part's own glow kept under both.
        /// </summary>
        private void SetBodyGlow(Color __glow)
        {
            if (_bodyRenderers == null) FindBodyRenderers();
            if (_bodyFlashBlock == null) _bodyFlashBlock = new MaterialPropertyBlock();

            bool __heat = HasChargeGlow;
            for (int __i = 0; __i < _bodyRenderers.Length; __i++)
            {
                Renderer __renderer = _bodyRenderers[__i];
                if (__renderer == null) continue;

                __renderer.GetPropertyBlock(_bodyFlashBlock);
                _bodyFlashBlock.SetColor(EmissionColorId, __heat ? _bodyOwnGlow[__i] + _chargeGlow + __glow : __glow);
                __renderer.SetPropertyBlock(_bodyFlashBlock);
            }
        }

        /// <summary>
        /// The robot's drawn parts: every mesh under its model, the object the Animator is on. Effects, the vision
        /// cone and the climbing colliders are elsewhere on the prefab and are left out.
        /// </summary>
        private void FindBodyRenderers()
        {
            Transform __model = _robot != null && _robot.Animation != null ? _robot.Animation.transform : null;
            if (__model == null)
            {
                _bodyRenderers = Array.Empty<Renderer>();
                _bodyOwnGlow = Array.Empty<Color>();
                return;
            }

            Renderer[] __all = __model.GetComponentsInChildren<Renderer>(true);
            int __count = 0;
            foreach (Renderer __renderer in __all)
            {
                if (__renderer is SkinnedMeshRenderer || __renderer is MeshRenderer) __all[__count++] = __renderer;
            }

            Array.Resize(ref __all, __count);
            _bodyRenderers = __all;

            // Each part's own glow, as its material has it: the red robot's lit panels keep theirs under the heat.
            _bodyOwnGlow = new Color[__count];
            for (int __i = 0; __i < __count; __i++)
            {
                Material __material = __all[__i].sharedMaterial;
                bool __glows = __material != null && __material.HasProperty(EmissionColorId) && __material.IsKeywordEnabled("_EMISSION");
                _bodyOwnGlow[__i] = __glows ? __material.GetColor(EmissionColorId) : Color.black;
            }
        }

        [TitleGroup("Body flash", "The whole body glows when a punch lands on it. Its strength, length and colour are on the settings asset, Combat tab")]
        [Button("Try It"), HideInEditorMode]
        private void TryBodyFlash()
        {
            PlayBodyFlash();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The flat copy of the first punch ring the stomp's shockwave is played with.</summary>
        private void MakeStompWave()
        {
            if (_punchWaves == null || _punchWaves.Length == 0 || _punchWaves[0] == null) return;

            ParticleSystem __template = _punchWaves[0];
            _stompWave = Instantiate(__template, __template.transform.parent);
            _stompWave.name = "StompWave";
            _stompWave.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var __renderer = _stompWave.GetComponent<ParticleSystemRenderer>();
            if (__renderer != null) __renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;

            _stompWaveStartSize = _stompWave.main.startSize.constantMax;
        }

        /// <summary>
        /// The impact burst at <paramref name="__point"/>: aimed on with the punch and a little up, so its sparks and dust
        /// go behind the robot that took it, the way the blow drove, and as big as the robot that threw the punch, times
        /// <paramref name="__scale"/>.
        /// </summary>
        private void PlayImpactBurst(Vector3 __point, Vector3 __push, float __scale)
        {
            if (_impactBurstPrefab == null || _robot == null || _impactBurstSize <= 0f) return;
            if (_impactBursts == null) MakeImpactBursts();

            int __index = _nextBurst % ImpactBurstCopies;
            _nextBurst = (__index + 1) % ImpactBurstCopies;
            GameObject __burst = _impactBursts[__index];
            if (__burst == null) return;

            Vector3 __on = __push;
            __on.y = 0f;
            if (__on.sqrMagnitude < 0.0001f) __on = transform.forward;
            Vector3 __aim = (__on.normalized + Vector3.up * 0.35f).normalized;

            float __size = _impactBurstSize * _robot.Size * __scale;
            Transform __transform = __burst.transform;
            __transform.SetPositionAndRotation(__point, Quaternion.LookRotation(__aim, Vector3.up));
            __transform.localScale = Vector3.one * __size;

            ParticleSystem[] __systems = _impactBurstSystems[__index];
            float[] __gravity = _impactBurstGravity[__index];
            for (int __i = 0; __i < __systems.Length; __i++)
            {
                ParticleSystem __system = __systems[__i];
                if (__system == null) continue;

                // Speeds grow with the burst's scale and gravity does not: it is scaled to match.
                ParticleSystem.MainModule __main = __system.main;
                __main.gravityModifierMultiplier = __gravity[__i] * __size;

                __system.Clear(false);
                __system.Play(false);
            }
        }

        /// <summary>Makes the impact bursts under the robot, unseen until they play, and notes each system's gravity.</summary>
        private void MakeImpactBursts()
        {
            _impactBursts = new GameObject[ImpactBurstCopies];
            _impactBurstSystems = new ParticleSystem[ImpactBurstCopies][];
            _impactBurstGravity = new float[ImpactBurstCopies][];

            for (int __c = 0; __c < ImpactBurstCopies; __c++)
            {
                GameObject __burst = Instantiate(_impactBurstPrefab, transform);
                __burst.name = _impactBurstPrefab.name + "_" + __c;
                _impactBursts[__c] = __burst;

                ParticleSystem[] __systems = __burst.GetComponentsInChildren<ParticleSystem>(true);
                var __gravity = new float[__systems.Length];
                for (int __i = 0; __i < __systems.Length; __i++)
                {
                    if (__systems[__i] == null) continue;

                    __gravity[__i] = __systems[__i].main.gravityModifierMultiplier;
                    __systems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                _impactBurstSystems[__c] = __systems;
                _impactBurstGravity[__c] = __gravity;
            }
        }

        /// <summary>
        /// Pieces knocked loose: gold shards bursting out of the robot's back where the line of a punch that landed at
        /// <paramref name="__hit"/> comes through and then, if the settings ask for more, the places on its back nearest
        /// to that, driven on with the push (<paramref name="__push"/>), fanned out. As big and as many as the settings say
        /// (Combat tab, Hit Blast); one more and bigger for the punch that destroys it. Played on game time, so they hold
        /// through the hit stop and pour out as it ends; the shards live in this robot's space (see CarryWithRobot), so
        /// they come out of the robot all the way back along the knockback.
        /// </summary>
        public void PlayHitBlast(Vector3 __hit, Vector3 __push, bool __finishing)
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            if (_hitBlastPrefab == null || __config == null || __config.hitBlastSize <= 0f) return;

            float __size = __config.hitBlastSize * _robot.Size * (__finishing ? FinishingBlastScale : 1f);
            int __count = __config.hitBlastPoints + (__finishing ? 1 : 0);

            if (_robot.Animation != null) _robot.Animation.GetBlastPoints(__hit, __push, __count, _blastPoints, _blastDirections);
            else
            {
                _blastPoints.Clear();
                _blastDirections.Clear();
            }

            // A robot without its punch shapes: one blast, out of its chest, straight on behind it.
            if (_blastPoints.Count == 0)
            {
                Vector3 __way = Vector3.ProjectOnPlane(__push, Vector3.up);
                if (__way.sqrMagnitude < 0.0001f) return;
                _blastPoints.Add(_robot.Animation != null ? _robot.Animation.GetChestPosition(transform) : __hit);
                _blastDirections.Add(__way.normalized);
            }

            if (_hitBlasts == null)
            {
                _hitBlasts = MakePool(_hitBlastPrefab, HitBlastCopies);
                CarryWithRobot(_hitBlasts);
            }

            for (int __i = 0; __i < _blastPoints.Count; __i++)
            {
                PooledEffect __blast = _hitBlasts[_nextBlast % HitBlastCopies];
                _nextBlast = (_nextBlast + 1) % HitBlastCopies;
                PlayPooled(__blast, _blastPoints[__i], Quaternion.LookRotation(_blastDirections[__i], Vector3.up), __size);
            }
        }

        /// <summary>
        /// Has the hit blasts' particles live in this robot's own space rather than the world's, so they are carried along
        /// as it is knocked back and fly out of its body at their own speed. In the world's space a robot knocked back
        /// faster than its shards fly (at the default knockback, about 600 m/s at the start) left them where the punch
        /// landed, and they were only behind it once it had stopped. The robot's own object is not scaled (the model under
        /// it is), so speeds, gravity and drag mean the same as in the world.
        /// </summary>
        private void CarryWithRobot(PooledEffect[] __pool)
        {
            for (int __c = 0; __c < __pool.Length; __c++)
            {
                PooledEffect __effect = __pool[__c];
                if (__effect == null) continue;

                for (int __i = 0; __i < __effect.systems.Length; __i++)
                {
                    ParticleSystem __system = __effect.systems[__i];
                    if (__system == null) continue;

                    ParticleSystem.MainModule __main = __system.main;
                    __main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                    __main.customSimulationSpace = transform;
                }
            }
        }

        /// <summary>
        /// While a punch slides the robot back along the ground, a puff of dust is kicked up at each foot every so often,
        /// thrown up and back against the slide.
        /// </summary>
        private void TickSkidDust()
        {
            if (_skidDustPrefab == null || _skidDustSize <= 0f || _robot == null || _robot.Motor == null || _robot.Animation == null) return;

            OctoRobotMotor __motor = _robot.Motor;
            if (!__motor.IsShoved || !__motor.IsGrounded || Time.time < _nextSkidAt) return;

            Vector3 __slide = Vector3.ProjectOnPlane(__motor.Velocity, Vector3.up);
            if (__slide.sqrMagnitude < 1f) return;

            _nextSkidAt = Time.time + _skidDustInterval;
            if (_skidPuffs == null) _skidPuffs = MakePool(_skidDustPrefab, SkidPuffCopies);

            Quaternion __turn = Quaternion.LookRotation(__slide.normalized, Vector3.up);
            float __size = _skidDustSize * _robot.Size;
            for (int __foot = 0; __foot < 2; __foot++)
            {
                PooledEffect __puff = _skidPuffs[_nextPuffCopy % SkidPuffCopies];
                _nextPuffCopy = (_nextPuffCopy + 1) % SkidPuffCopies;
                PlayPooled(__puff, _robot.Animation.GetFootPosition(__foot == 1, transform), __turn, __size);
            }
        }

        /// <summary>One copy of a pooled effect: its object, its systems, and each system's gravity and drag as made.</summary>
        private sealed class PooledEffect
        {
            public GameObject root;
            public ParticleSystem[] systems;
            public float[] gravity;
            public float[] drag;
        }

        /// <summary>Makes <paramref name="__count"/> copies of an effect under the robot, stopped, ready to be played in turn.</summary>
        private PooledEffect[] MakePool(GameObject __prefab, int __count)
        {
            var __pool = new PooledEffect[__count];
            for (int __c = 0; __c < __count; __c++)
            {
                GameObject __copy = Instantiate(__prefab, transform);
                __copy.name = __prefab.name + "_" + __c;

                ParticleSystem[] __systems = __copy.GetComponentsInChildren<ParticleSystem>(true);
                var __effect = new PooledEffect
                {
                    root = __copy,
                    systems = __systems,
                    gravity = new float[__systems.Length],
                    drag = new float[__systems.Length],
                };

                for (int __i = 0; __i < __systems.Length; __i++)
                {
                    if (__systems[__i] == null) continue;

                    __effect.gravity[__i] = __systems[__i].main.gravityModifierMultiplier;
                    __effect.drag[__i] = __systems[__i].limitVelocityOverLifetime.dragMultiplier;
                    __systems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                __pool[__c] = __effect;
            }

            return __pool;
        }

        /// <summary>
        /// Plays one copy of a pooled effect at a place, turned and scaled. Its particles speed up with its scale and
        /// gravity and speed-squared drag do not, so they are scaled to match, keeping the shape of the throw at any size.
        /// </summary>
        private static void PlayPooled(PooledEffect __effect, Vector3 __at, Quaternion __turn, float __scale)
        {
            if (__effect == null || __effect.root == null || __scale <= 0f) return;

            Transform __transform = __effect.root.transform;
            __transform.SetPositionAndRotation(__at, __turn);
            __transform.localScale = Vector3.one * __scale;

            for (int __i = 0; __i < __effect.systems.Length; __i++)
            {
                ParticleSystem __system = __effect.systems[__i];
                if (__system == null) continue;

                ParticleSystem.MainModule __main = __system.main;
                __main.gravityModifierMultiplier = __effect.gravity[__i] * __scale;

                ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = __effect.drag[__i] / __scale;

                __system.Clear(false);
                __system.Play(false);
            }
        }

        /// <summary>Plays the next system of a set that is not still playing, or the oldest one if they all are.</summary>
        private static void PlayNext(ParticleSystem[] __systems, ref int __next, Vector3 __point)
        {
            if (__systems == null || __systems.Length == 0) return;

            int __count = __systems.Length;
            int __start = __next % __count;

            for (int __i = 0; __i < __count; __i++)
            {
                int __index = (__start + __i) % __count;
                ParticleSystem __system = __systems[__index];
                if (__system == null || __system.isPlaying) continue;

                PlayAt(__system, __point);
                __next = (__index + 1) % __count;
                return;
            }

            PlayAt(__systems[__start], __point);
            __next = (__start + 1) % __count;
        }

        private static void PlayAt(ParticleSystem __system, Vector3 __point)
        {
            if (__system == null) return;

            __system.transform.position = __point;
            __system.Clear(true);
            __system.Play(true);
        }

        /// <summary>The settings' Flash Size (Combat tab, Punching, Impact): how much bigger than made the punch's flash is drawn.</summary>
        private float FlashSize => _robot != null && _robot.Config != null ? _robot.Config.punchFlashSize : 1f;

        /// <summary>The settings' Ring Size (Combat tab, Punching, Impact): how much bigger than made the punch's rings grow.</summary>
        private float RingSize => _robot != null && _robot.Config != null ? _robot.Config.punchRingSize : 1f;

        /// <summary>
        /// The punch's rings at the settings' Ring Size: their scale as made times it (they grow with their hierarchy). Set
        /// as each punch lands, so a change on the settings shows with the next one.
        /// </summary>
        private void SizeRings()
        {
            float __size = RingSize;
            for (int __i = 0; __i < _waveScales.Length; __i++)
            {
                if (_punchWaves[__i] != null) _punchWaves[__i].transform.localScale = _waveScales[__i] * __size;
            }
        }

        #endregion

        #region [ ===== Fall Death ===== ]

        /// <summary>
        /// The Coop Robot's falling death (see <see cref="_fallDeathPrefab"/>) at the robot's feet, turned as it stands, as
        /// the Coop Robot plays it where it goes; as big as the robot is (the prefab's own scale is for a robot as built),
        /// times the settings' Fall Death Size, and nothing at 0. An object of its own in the robot's scene, made the first
        /// time, not one under the robot: its last puff of ash goes on for a while after the robot is out of sight, longer
        /// than a robot removed for good stays switched on (see OctoRobot.Remove), which would have cut it short.
        /// </summary>
        [TitleGroup("Fall death")]
        [Button(SdfIconType.PlayFill, "Play At The Feet"), DisableInEditorMode]
        public void PlayFallDeath()
        {
            if (_robot == null || _fallDeathPrefab == null) return;

            float __scale = (_robot.Config != null ? _robot.Config.fallDeathSize : 1f) * _robot.Size;
            if (__scale <= 0f) return;

            if (_fallDeathInstance == null)
            {
                _fallDeathInstance = Instantiate(_fallDeathPrefab);
                _fallDeathInstance.name = _fallDeathPrefab.name + " (" + name + ")";
                if (gameObject.scene.IsValid() && _fallDeathInstance.scene != gameObject.scene)
                {
                    SceneManager.MoveGameObjectToScene(_fallDeathInstance, gameObject.scene);
                }

                // The top system plays the rest with it.
                _fallDeathSystem = _fallDeathInstance.GetComponent<ParticleSystem>();
            }

            if (_fallDeathSystem == null) return;

            Transform __root = _robot.transform;
            Transform __effect = _fallDeathInstance.transform;
            __effect.SetPositionAndRotation(__root.position, __root.rotation);
            __effect.localScale = _fallDeathPrefab.transform.localScale * __scale;

            _fallDeathSystem.Clear(true);
            _fallDeathSystem.Play(true);
        }

        #endregion

        #region [ ===== Crushed From Above ===== ]

        /// <summary>
        /// The crush of something heavy coming down on the robot's top at <paramref name="__contact"/> and destroying it (see
        /// <see cref="_crushedPrefab"/>): the hit stop and the body flash, as asked, then the effect at the contact, facing as
        /// the robot faces, as big as the robot times Crushed Size, with its 'At Feet' part at the robot's feet. Its usual
        /// death plays on from there. Nothing more with no effect or a size of 0.
        /// </summary>
        public void PlayCrushedFromAbove(Vector3 __contact)
        {
            if (_robot == null) return;

            if (_crushedHitStop) OctoHitStop.Request(HitStopKind.Finishing);
            if (_crushedBodyFlash) PlayBodyFlash();

            float __scale = _crushedSize * _robot.Size;
            if (_crushedPrefab == null || __scale <= 0f) return;

            if (_crushes == null)
            {
                _crushes = MakePool(_crushedPrefab, CrushCopies);
                _crushFeet = new Transform[CrushCopies];
                for (int __c = 0; __c < CrushCopies; __c++)
                {
                    _crushFeet[__c] = _crushes[__c] != null ? _crushes[__c].root.transform.Find(CrushFeetName) : null;
                }
            }

            Transform __root = _robot.transform;
            Vector3 __facing = Vector3.ProjectOnPlane(__root.forward, Vector3.up);
            if (__facing.sqrMagnitude < 0.0001f) __facing = Vector3.forward;

            int __index = _nextCrush;
            _nextCrush = (_nextCrush + 1) % CrushCopies;
            PooledEffect __crush = _crushes[__index];
            if (__crush == null || __crush.root == null) return;

            // Placed first, so its feet's part can be put at the feet before anything plays.
            Quaternion __turn = Quaternion.LookRotation(__facing.normalized, Vector3.up);
            Transform __effect = __crush.root.transform;
            __effect.SetPositionAndRotation(__contact, __turn);
            __effect.localScale = Vector3.one * __scale;
            if (_crushFeet[__index] != null) _crushFeet[__index].position = __root.position;

            PlayPooled(__crush, __contact, __turn, __scale);
        }

        /// <summary>
        /// For trying it out in Play mode: the crush on the top of the robot's drawn body (its settings' Body Shape), over its
        /// middle, without destroying it.
        /// </summary>
        [TitleGroup("Crushed from above")]
        [Button(SdfIconType.PlayFill, "Play On Its Top"), DisableInEditorMode]
        private void PlayCrushedOnItsTop()
        {
            if (_robot == null) return;

            Transform __root = _robot.transform;
            OctoRobotConfig __config = _robot.Config;
            CharacterBodyHull __shape = __config != null ? __config.bodyShape : null;
            float __top = 0f;
            if (__shape != null && __shape.HasShape)
            {
                for (int __i = 0; __i < __shape.slices.Length; __i++) __top = Mathf.Max(__top, __shape.slices[__i].top);
                __top *= _robot.Size;
            }
            else if (_robot.Animation != null)
            {
                __top = 1.5f * Vector3.Dot(_robot.Animation.GetChestPosition(__root) - __root.position, __root.up);
            }

            PlayCrushedFromAbove(__root.position + __root.up * __top);
        }

        #endregion

        #region [ ===== Death Slam ===== ]

        /// <summary>
        /// The slam of the robot's body hitting the ground: dust, rubble and grit thrown up from the ground under its
        /// chest, laid along the line from its feet to its chest, and the stomp's shockwave spreading from there.
        /// It is as big as the robot is, times the settings' Death Slam Size. Nothing at a size of 0, or with no
        /// ground under the chest, as for a robot destroyed by falling off the level.
        /// </summary>
        [TitleGroup("Death slam")]
        [Button(SdfIconType.PlayFill, "Play Under The Chest"), DisableInEditorMode]
        public void PlayDeathSlam()
        {
            if (_robot == null || _deathSlamPrefab == null) return;

            float __robotSize = _robot.Size;
            float __scale = (_robot.Config != null ? _robot.Config.deathSlamSize : 1f) * __robotSize;
            if (__scale <= 0f) return;

            Transform __root = _robot.transform;
            Vector3 __up = __root.up;
            Vector3 __chest = _robot.Animation != null
                ? _robot.Animation.GetChestPosition(__root)
                : __root.position + __up * (8f * __robotSize);

            if (!TryFindGround(__chest, __up, DeathSlamGroundReach * __robotSize, out Vector3 __ground)) return;

            // The body lies from its feet towards its chest; behind the robot while it is still standing.
            Vector3 __along = Vector3.ProjectOnPlane(__chest - __root.position, __up);
            if (__along.sqrMagnitude < 0.01f * __robotSize * __robotSize) __along = -__root.forward;

            if (!PlayGroundSlam(__ground, __along, __scale)) return;

            PlayStompWave(__ground, DeathSlamWaveRadius * __scale);
            AnyDeathSlam?.Invoke(_robot, __ground);
        }

        /// <summary>
        /// Dust, rubble and grit thrown up off the ground at <paramref name="__ground"/>, laid along
        /// <paramref name="__along"/>, <paramref name="__scale"/> times as big as made: what a destroyed robot's body throws
        /// up as it hits the ground (<see cref="PlayDeathSlam"/>), and, smaller, an NPC robot coming down from its leap
        /// (OctoRobotLeap). One copy, so a second one played while the first still hangs in the air takes its place. False
        /// with no such effect on the robot, or a size of nothing.
        /// </summary>
        public bool PlayGroundSlam(Vector3 __ground, Vector3 __along, float __scale)
        {
            if (_robot == null || _deathSlamPrefab == null || __scale <= 0f) return false;

            Vector3 __up = _robot.transform.up;
            __along = Vector3.ProjectOnPlane(__along, __up);
            if (__along.sqrMagnitude < 0.0001f) __along = _robot.transform.forward;

            if (_deathSlamInstance == null) MakeDeathSlam();
            if (_deathSlamInstance == null) return false;

            // The robot's root stays at scale 1, so this is the effect's size in the world.
            Transform __effect = _deathSlamInstance.transform;
            __effect.SetPositionAndRotation(__ground, Quaternion.LookRotation(__along.normalized, __up));
            __effect.localScale = Vector3.one * __scale;

            for (int __i = 0; __i < _deathSlamSystems.Length; __i++)
            {
                ParticleSystem __system = _deathSlamSystems[__i];
                if (__system == null) continue;

                ParticleSystem.MainModule __main = __system.main;
                __main.gravityModifierMultiplier = _deathSlamGravity[__i] * __scale;

                // Drag that goes with the speed squared has to come down as the speeds go up; plain drag does not.
                ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                if (__limit.enabled)
                {
                    __limit.dragMultiplier = __limit.multiplyDragByParticleVelocity
                        ? _deathSlamDrag[__i] / __scale
                        : _deathSlamDrag[__i];
                }

                __system.Clear(false);
                __system.Play(false);
            }

            return true;
        }

        /// <summary>Makes the death slam under the robot, and notes the gravity and drag its systems were made with.</summary>
        private void MakeDeathSlam()
        {
            _deathSlamInstance = Instantiate(_deathSlamPrefab, transform);
            _deathSlamInstance.name = _deathSlamPrefab.name;
            _deathSlamSystems = _deathSlamInstance.GetComponentsInChildren<ParticleSystem>(true);

            int __count = _deathSlamSystems.Length;
            _deathSlamGravity = new float[__count];
            _deathSlamDrag = new float[__count];

            for (int __i = 0; __i < __count; __i++)
            {
                ParticleSystem __system = _deathSlamSystems[__i];
                if (__system == null) continue;

                _deathSlamGravity[__i] = __system.main.gravityModifierMultiplier;
                _deathSlamDrag[__i] = __system.limitVelocityOverLifetime.dragMultiplier;
            }
        }

        /// <summary>Starts watching the body of a robot just destroyed come down, if there is a slam to play when it does.</summary>
        private void BeginFallWatch()
        {
            _watchingFall = false;
            if (_deathSlamPrefab == null || _robot == null || _robot.Animation == null) return;
            if (_robot.Config != null && _robot.Config.deathSlamSize <= 0f) return;

            _chestHeightAtDeath = ChestHeight();
            _watchingFall = _chestHeightAtDeath > 0f;
        }

        /// <summary>Plays the slam on the frame the chest comes down past its share of the height it fell from.</summary>
        private void TickFallWatch()
        {
            if (_robot.State != RobotState.Dead || _robot.IsGone)
            {
                _watchingFall = false;
                return;
            }

            if (ChestHeight() > _chestHeightAtDeath * FallenChestShare) return;

            _watchingFall = false;
            PlayDeathSlam();
        }

        /// <summary>How high the chest is above the robot's feet.</summary>
        private float ChestHeight()
        {
            Transform __root = _robot.transform;
            return Vector3.Dot(_robot.Animation.GetChestPosition(__root) - __root.position, __root.up);
        }

        /// <summary>
        /// The nearest ground straight below <paramref name="__from"/> within <paramref name="__reach"/>: anything
        /// solid that is not part of this robot.
        /// </summary>
        private bool TryFindGround(Vector3 __from, Vector3 __up, float __reach, out Vector3 __ground)
        {
            __ground = __from;
            int __count = Physics.RaycastNonAlloc(__from, -__up, _groundHits, __reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float __nearest = float.PositiveInfinity;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = _groundHits[__i];
                if (__hit.collider == null || __hit.collider.transform.IsChildOf(transform)) continue;
                if (__hit.distance >= __nearest) continue;

                __nearest = __hit.distance;
                __ground = __hit.point;
            }

            return __nearest < float.PositiveInfinity;
        }

        #endregion

        #region [ ===== Activation ===== ]

        /// <summary>Plays the activation effect round the robot from the start.</summary>
        [ShowIf(nameof(PlaysActivation))]
        [ButtonGroup("Activation/Try")]
        [Button(SdfIconType.PlayFill, "Play"), DisableInEditorMode]
        public void PlayActivation()
        {
            GameObject __prefab = _hasOverride ? _overridePrefab : _activationVfxPrefab;
            if (__prefab == null || _activationParent == null) return;

            if (_activationInstance == null || _activationInstanceSource != __prefab)
            {
                if (_activationInstance != null) Destroy(_activationInstance);

                _activationInstance = Instantiate(__prefab, _activationParent);
                _activationInstanceSource = __prefab;
                _activationSystems = _activationInstance.GetComponentsInChildren<ParticleSystem>(true);
            }

            float __scale = _hasOverride ? _overrideScale : _activationVfxScale;
            float __yOffset = _hasOverride ? _overrideYOffset : _activationVfxYOffset;
            float __duration = _hasOverride ? _overrideDuration : _activationVfxDuration;

            // The effect is laid out for a robot of the size it was built at, and grows with it.
            float __robotSize = _robot != null ? _robot.Size : 1f;

            Transform __effect = _activationInstance.transform;
            __effect.localPosition = new Vector3(0f, __yOffset * __robotSize, 0f);
            __effect.localRotation = Quaternion.identity;
            __effect.localScale = Vector3.one * (__scale * __robotSize);
            _activationInstance.SetActive(true);

            for (int __i = 0; __i < _activationSystems.Length; __i++)
            {
                ParticleSystem __system = _activationSystems[__i];
                if (__system == null) continue;

                __system.Clear(false);
                __system.Play(false);
            }

            _activationPlaying = true;
            _activationStopAt = __duration > 0f ? Time.time + __duration : float.PositiveInfinity;
        }

        /// <summary>
        /// Starts the activation effect's particles over without touching how long it has left. For effects made
        /// of one-off bursts, which need setting off again to stay visible.
        /// </summary>
        public void RestartActivationParticles()
        {
            if (!_activationPlaying || _activationSystems == null) return;

            for (int __i = 0; __i < _activationSystems.Length; __i++)
            {
                if (_activationSystems[__i] != null) _activationSystems[__i].Play(false);
            }
        }

        /// <summary>Lets the activation effect die away: it stops making new particles and the rest fade out.</summary>
        [ShowIf(nameof(PlaysActivation))]
        [ButtonGroup("Activation/Try")]
        [Button(SdfIconType.StopFill, "Stop"), DisableInEditorMode]
        public void StopActivation()
        {
            _activationPlaying = false;
            if (_activationSystems == null) return;

            for (int __i = 0; __i < _activationSystems.Length; __i++)
            {
                if (_activationSystems[__i] != null) _activationSystems[__i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        /// <summary>
        /// Puts other activation values in place of this component's own until <see cref="ClearActivationOverride"/>.
        /// For a tuning tool to try effects out with; nothing in the game itself calls it.
        /// </summary>
        public void SetActivationOverride(GameObject __prefab, float __scale, float __yOffset, float __duration)
        {
            _hasOverride = true;
            _overridePrefab = __prefab;
            _overrideScale = Mathf.Max(0.01f, __scale);
            _overrideYOffset = __yOffset;
            _overrideDuration = Mathf.Max(0f, __duration);
        }

        public void ClearActivationOverride()
        {
            _hasOverride = false;
            _overridePrefab = null;
        }

        /// <summary>Whether the activation effect is on right now.</summary>
        public bool IsActivationPlaying => _activationPlaying;

        #endregion
    }
}
