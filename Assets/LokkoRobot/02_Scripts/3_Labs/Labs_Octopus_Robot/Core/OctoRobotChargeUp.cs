using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Octo.Robot
{
    /// <summary>
    /// An NPC robot's power surge as it charges up, and the one blast that ends it. Its brain (OctoRobotNpcBrain) says
    /// when: <see cref="Begin"/> as the charge-up starts, <see cref="Release"/> when it has run its full time, and
    /// <see cref="End"/> when it is cut short. How big, how hot and how hard are on the settings asset, NPC tab, Charge Up.
    /// <list type="bullet">
    /// <item>While it charges up, all of it building towards the end: energy pulled in from all round into its reactor
    /// (the glowing red eye in the ring on its head), where a glow swells; flame cubes rising round its body from a ring at
    /// its feet; electric crackle running over its drawn parts; stones lifting off the ground round it and hanging there,
    /// sand stirred out along the ground; and its body glowing hotter.</item>
    /// <item>When it has charged up it lets go, once: a white-hot flash at its reactor and a column of light, a ring of
    /// flame cubes and sand blown out flat, the shockwave ring out to the blast radius, the hanging stones thrown out,
    /// its body flaring and cooling; the camera bounces (OctoCameraEffectHandler, its ground slam).</item>
    /// <item>All the while, the danger circle (the Red Robot Boss's) lies on the ground round it, as wide as the Blast
    /// Radius: it pops in as the charge-up starts and pulses faster and brighter as the charge builds, a second ring grows
    /// out from the robot to meet it, and embers rise along its edge so it reads from the octopus's low camera. The two
    /// rings meet as it lets go. Then the circle flashes white-hot and rolls out over the ground (Ring Speed), leaving a
    /// wall of embers where it passes, out to the octopus however far off it is, a little past it, and fades. The
    /// purple pipes it rolls through shake as it reaches them (see <see cref="RingRolled"/>).</item>
    /// <item>The octopus on its own feet inside the circle as it lets go is thrown back at once; further out, the moment
    /// the rolling ring reaches it, so long as it is not high above the ground the robot stands on (Ring Height). Away
    /// from the robot, hardest at its feet and less with the distance, down to the Far Push at the Blast Radius and
    /// beyond (see <see cref="IRobotBlastable"/>). Its push goes on whether the circle is shown or not.</item>
    /// <item>A charge-up cut short, by a punch landing or its target getting away, lets go of nothing: it dies away.</item>
    /// </list>
    /// <para>
    /// The effect is OctoRobot_ChargeUp, made once under the robot the first time it charges up and played again each
    /// time, made for the robot as built (Size 1) and sized by the settings and the robot's Size. Its Build half lives
    /// in the robot's own space, so it stays round the robot as it turns to face its target, all but the stones and the
    /// sand, which stay where they are when it runs off; its Release half is left where it went off. What is centred on
    /// the reactor (the energy pulled in, its glow, the flash at the blast) is kept on it every frame as the animation
    /// moves it: it rises as the robot comes up out of its stare into its charging loop and bobs with it, then rears up
    /// and dips with it as the release, the cannon ball attack, thrusts the head down to fire.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(OctoRobot))]
    [DefaultExecutionOrder(110)]
    public class OctoRobotChargeUp : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Charge Up", "Size, heat and the blast are on the settings asset, NPC tab")]
        [AssetsOnly]
        [Tooltip("OctoRobot_ChargeUp: the power surge (Build) and the blast (Release), made of copies of Voxel Arsenal's " +
                 "charge aura, flamethrower, lightning and ground slam and of the robot's own death slam dust and rubble. " +
                 "Made for the robot as built, and sized by the settings and the robot's Size as it plays.")]
        private GameObject _effectPrefab;

        [SerializeField]
        [TitleGroup("Reactor", "Where the energy is pulled in, its glow swells and the blast flashes")]
        [Tooltip("The bone the robot's reactor moves with: the glowing red eye in the ring on its head.")]
        private HumanBodyBones _reactorBone = HumanBodyBones.Head;

        [SerializeField]
        [TitleGroup("Reactor")]
        [Tooltip("The front of the reactor in that bone's own space: the red robot's eye is a ball (part Cube.187, 1.7 m " +
                 "across as built) in the ring on its head, and this is the middle of its front, where the ring looks out. " +
                 "The effect's Intake marks this point; it and the glow and flash round it are kept here as the robot moves. " +
                 "Measure again if the model changes.")]
        private Vector3 _reactorPoint = new Vector3(-0.012f, 0.0477f, 0.4961f);

        [SerializeField]
        [TitleGroup("Reactor")]
        [Tooltip("The way the reactor faces in that bone's own space: straight out through the ring round the eye, " +
                 "measured with it. What sits in front of the eye (its glow) is kept in front of it along this, so it " +
                 "stays there as the robot bends over in its cannon ball attack, the eye looking at the ground.")]
        private Vector3 _reactorFacing = new Vector3(-0.0091f, 0.0543f, 0.9985f);

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>What the blast reaches: the octopus's layer (7) and the robots' (11), as for a stomp.</summary>
        private const int BlastMask = (1 << 7) | (1 << 11);

        /// <summary>Crackles a second over the body, as the charge-up starts and at its end.</summary>
        private const float ArcRateStart = 10f;
        private const float ArcRateEnd = 60f;

        /// <summary>Crackles all at once as it lets go.</summary>
        private const int ArcBurstAtBlast = 30;

        /// <summary>Each crackle is a little fork of this many sparks from one spot.</summary>
        private const int ArcFork = 3;

        /// <summary>How fast a crackle's sparks shoot off across the body, in m/s for the robot as built.</summary>
        private const float ArcSpeed = 22f;

        /// <summary>How fast the blast throws the hanging stones out, level with the ground and up, least and most, in m/s for the robot as built.</summary>
        private const float DebrisThrowLow = 18f;
        private const float DebrisThrowHigh = 35f;
        private const float DebrisLiftLow = 5f;
        private const float DebrisLiftHigh = 12f;

        /// <summary>The thrown stones' gravity, for the robot as built, and their drag once thrown, a share of their speed a second.</summary>
        private const float DebrisGravity = 2.5f;
        private const float DebrisDragThrown = 0.6f;

        /// <summary>
        /// The effect's systems centred on the reactor, kept on it as it moves. The first is the reactor itself; the others
        /// keep the place they have from it in the prefab.
        /// </summary>
        private static readonly string[] OnReactor = { "Build/Intake", "Build/Core", "Build/CoreHot", "Release/Flash", "Release/FlashRed" };

        /// <summary>How long after the charge-up is over its leftovers round the reactor are still kept on it, in seconds.</summary>
        private const float FollowAfter = 1f;

        /// <summary>The body's heat flaring as it lets go, as a share of the full heat, and how long it then takes to cool, in seconds.</summary>
        private const float HeatFlare = 2f;
        private const float HeatCoolTime = 0.6f;

        /// <summary>How much the heat flickers as it builds, as a share of it, and how fast.</summary>
        private const float HeatFlicker = 0.3f;
        private const float HeatFlickerRate = 14f;

        /// <summary>
        /// Where the danger circle's ring sits on its quad, as a share of the quad's width out from its middle: the
        /// texture's ring (aura_damage02) runs from 0.36 to 0.44 of the way out.
        /// </summary>
        private const float DangerRingShare = 0.42f;

        /// <summary>How far over the ground at its feet the danger circle lies, in metres for the robot as built.</summary>
        private const float DangerLift = 0.08f;

        /// <summary>How long the danger circle takes to pop in to its full width, in seconds.</summary>
        private const float DangerPopTime = 0.25f;

        /// <summary>How often the danger circle pulses as the charge-up starts, and as it ends, a second.</summary>
        private const float DangerPulseSlow = 1.5f;
        private const float DangerPulseFast = 7f;

        /// <summary>The danger circle's strength as the charge-up starts and as it ends; its pulse dips it by this share.</summary>
        private const float DangerAlphaLow = 0.4f;
        private const float DangerAlphaHigh = 1f;
        private const float DangerPulseDepth = 0.35f;

        /// <summary>How strong the ring growing out to meet the circle is.</summary>
        private const float DangerFillAlpha = 0.85f;

        /// <summary>How long the rolling ring takes to go from white-hot back to its red, in seconds.</summary>
        private const float RingCoolTime = 0.2f;

        /// <summary>The rolling ring fades over the last part of its roll: from this share of the way on.</summary>
        private const float RingFadeFrom = 0.6f;

        /// <summary>
        /// How far the ring rolls past the furthest one it can reach: this share further, and this many metres more for
        /// the robot as built (times its Size). With nobody to reach, it rolls this many times the circle's width.
        /// </summary>
        private const float RingPastShare = 1.15f;
        private const float RingPastMargin = 6f;
        private const float RingWithNobody = 1.5f;

        /// <summary>
        /// How far behind the ring's front, in metres for the robot as built, it still catches someone this frame: one who
        /// was running out ahead of it as it went by.
        /// </summary>
        private const float RingFrontDepth = 2f;

        /// <summary>How long the circle takes to fade once it has rolled its way, or when the charge-up is cut short, in seconds.</summary>
        private const float DangerFadeTime = 0.25f;

        /// <summary>
        /// Embers a second for each metre of the circle's edge (as built) at the end of the charge-up, and all at once at
        /// the blast; along the rolling ring as well, at most this many a second.
        /// </summary>
        private const float DangerEmbersPerMetre = 2.5f;
        private const float DangerBurstPerMetre = 2f;
        private const float RingEmbersMost = 900f;

        /// <summary>The danger circle's colours, through the material's own (Particles/Standard Unlit): its red, the growing ring's orange, and the flash.</summary>
        private static readonly Color DangerRed = new Color(2f, 0.28f, 0.05f, 1f);
        private static readonly Color DangerFillColour = new Color(2f, 0.65f, 0.12f, 1f);
        private static readonly Color DangerFlash = new Color(2f, 1.9f, 1.5f, 1f);

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        #endregion

        #region [ ===== Types ===== ]

        /// <summary>What the danger circle is doing.</summary>
        private enum DangerState
        {
            Off,
            Charging,
            Rolling,
            Fading
        }

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>
        /// Raised each frame the ring rolls on after the blast, whether the circle is shown or not, for what the level
        /// does as it goes by (the purple pipes shake: OctopusAdapter.OctoRobotPipeShaker). In order: where it rolls out
        /// from (the robot's feet as it let go); how far out its front was before this step, less than 0 on its first
        /// step, which reaches all inside the circle at once; how far out it is now, in metres across the ground; and
        /// how strong it is now, 0 to 1, as the circle is drawn: full as it sets off, fading over the last of its roll.
        /// </summary>
        public event Action<Vector3, float, float, float> RingRolled;

        #endregion

        #region [ ===== Static Events ===== ]

        /// <summary>
        /// Raised when a robot lets go of its charge-up: the robot, and the point at its feet the blast went off from. For
        /// effects that follow the level as a whole, such as the camera's (see OctoCameraEffectHandler).
        /// </summary>
        public static event Action<OctoRobot, Vector3> AnyBlast;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyBlast = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotEffects _effects;

        // The effect: made the first time it charges up, and its two halves' systems. Never serialized: the Editor's
        // script reload would bring a null array back as an empty one.
        [NonSerialized] private GameObject _instance;
        [NonSerialized] private ParticleSystem[] _buildSystems;
        [NonSerialized] private ParticleSystem[] _releaseSystems;
        [NonSerialized] private ParticleSystem _arcs;
        [NonSerialized] private ParticleSystem _debris;
        [NonSerialized] private ParticleSystem.Particle[] _debrisParticles;
        private float _debrisGravityAsMade;
        private float _debrisDragAsMade;

        // What is kept on the reactor, and each one's place from it as the prefab has it (where the reactor faces the
        // prefab's +Z); the reactor's bone, found the first time; and until when the leftovers are kept on it once the
        // charge-up is over.
        [NonSerialized] private Transform[] _onReactor;
        [NonSerialized] private Vector3[] _fromReactor;
        [NonSerialized] private Transform _reactor;
        private float _followUntil;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Charging Up")]
        private bool _charging;
        private float _startedAt;
        private float _chargeTime = 1f;
        private float _arcsOwed;

        // The body's heat: what it is now, and, once the charge-up is over, what it cools from and since when.
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Body Heat")]
        private float _heat;
        private bool _cooling;
        private float _coolFrom;
        private float _coolingSince;

        // Room for every robot and character part within the ring's reach.
        private readonly Collider[] _hits = new Collider[128];

        // The ring rolling out after the blast, whether the circle is shown or not: where it started from (the robot's
        // feet as it let go), how wide it is now, how wide it started and how wide it goes, when it was let go, whether
        // its first step is still to come, and those it has thrown.
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Ring Rolling")]
        private bool _ringOn;
        private Vector3 _ringCentre;
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Ring Radius"), SuffixLabel("m", true)]
        private float _ringRadius;
        private float _ringStart;
        private float _ringEnd;
        private float _ringLaunchedAt;
        private bool _ringFirstStep;
        private float _ringEmbersOwed;
        private readonly List<IRobotBlastable> _ringHit = new List<IRobotBlastable>(4);

        // The danger circle: its group (moved under the robot itself, so the effect's size leaves it alone), the ring, the
        // ring growing out to meet it, the embers along its edge; what it is doing and since when; the quads' scale for
        // the ring to sit at the blast radius; where its pulse is; and the block its colours go through.
        [NonSerialized] private Transform _danger;
        [NonSerialized] private MeshRenderer _dangerCircle;
        [NonSerialized] private MeshRenderer _dangerFill;
        [NonSerialized] private ParticleSystem _dangerEdge;
        [NonSerialized] private MaterialPropertyBlock _dangerBlock;
        private DangerState _dangerState;
        private float _dangerSince;
        private float _dangerFull;
        private float _dangerPulse;
        private float _dangerAlphaAtEnd;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether it is charging up right now.</summary>
        public bool IsCharging => _charging;

        /// <summary>How long the charge-up under way, or the last one, was to take, in seconds (see <see cref="Begin"/>).</summary>
        public float ChargeTime => _chargeTime;

        /// <summary>How big the effect plays: the settings' Effect Size times the robot's Size. 0 for none.</summary>
        private float EffectScale => _robot != null && _robot.Config != null ? _robot.Config.chargeUpEffectSize * _robot.Size : 0f;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _effects = GetComponent<OctoRobotEffects>();
        }

        private void OnEnable()
        {
            if (_robot == null) return;

            _robot.Died += HandleStopped;
            _robot.Vanished += HandleStopped;
            _robot.Respawned += HandleStopped;
        }

        private void OnDisable()
        {
            if (_robot != null)
            {
                _robot.Died -= HandleStopped;
                _robot.Vanished -= HandleStopped;
                _robot.Respawned -= HandleStopped;
            }

            StopAll();
        }

        /// <summary>The circle rolls on in the world, away from the robot; it goes with the robot when the robot goes.</summary>
        private void OnDestroy()
        {
            if (_danger != null && _danger.parent != transform) Destroy(_danger.gameObject);
        }

        private void Update()
        {
            if (_charging) TickCharge();
            TickHeat();
            if (_ringOn) TickRing();
            if (_dangerState != DangerState.Off) TickDanger();
        }

        /// <summary>After the Animator has posed the robot and its feet have been put on the ground (OctoRobotAnimationHandler).</summary>
        private void LateUpdate()
        {
            if (_charging || Time.time < _followUntil) FollowReactor();
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// The charge-up has started, to last <paramref name="__chargeTime"/> seconds: the surge plays round the robot,
        /// building towards the end. Started again from nothing if it was already going.
        /// </summary>
        public void Begin(float __chargeTime)
        {
            if (_robot == null) return;

            _charging = true;
            _startedAt = Time.time;
            _chargeTime = Mathf.Max(0.05f, __chargeTime);
            _arcsOwed = 0f;
            _cooling = false;

            // A ring still rolling from the last one stops where it is.
            _ringOn = false;

            if (!MakeEffect()) return;

            BeginDanger();

            float __scale = EffectScale;
            if (__scale <= 0f) return;

            // Made for the robot as built, at its feet, turned with it.
            Transform __effect = _instance.transform;
            __effect.localPosition = Vector3.zero;
            __effect.localRotation = Quaternion.identity;
            __effect.localScale = Vector3.one * __scale;
            FollowReactor();

            if (_debris != null)
            {
                ParticleSystem.MainModule __main = _debris.main;
                __main.gravityModifierMultiplier = _debrisGravityAsMade;
                ParticleSystem.LimitVelocityOverLifetimeModule __limit = _debris.limitVelocityOverLifetime;
                __limit.drag = _debrisDragAsMade;
            }

            // Each runs once over the charge-up's length: its rates and sizes build along that.
            foreach (ParticleSystem __system in _buildSystems)
            {
                if (__system == null) continue;

                __system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule __main = __system.main;
                __main.duration = _chargeTime;
                __system.Play(false);
            }
        }

        /// <summary>
        /// The charge-up has run its full time: it lets go in one blast, and the danger circle rolls out over the ground.
        /// The octopus on its own feet inside the circle is thrown back at once, and further out when the ring reaches it,
        /// harder the nearer it is. Nothing if it was not charging up.
        /// </summary>
        public void Release()
        {
            if (!_charging || _robot == null) return;

            _charging = false;
            _followUntil = Time.time + FollowAfter;
            StopBuild();

            OctoRobotConfig __config = _robot.Config;
            Vector3 __feet = transform.position;
            float __scale = EffectScale;
            float __radius = __config != null ? __config.chargeBlastRadius * _robot.Size : 0f;

            if (__scale > 0f && _instance != null)
            {
                // The flash goes off where the reactor is now.
                FollowReactor();

                foreach (ParticleSystem __system in _releaseSystems)
                {
                    if (__system == null) continue;

                    __system.Clear(false);
                    __system.Play(false);
                }

                ThrowDebris(__scale);
                EmitArcs(ArcBurstAtBlast);
            }

            // The shockwave out to the circle, and the circle rolling on out from there.
            if (_effects != null && __radius > 0f) _effects.PlayStompWave(__feet, __radius);
            LaunchRing(__feet);
            ReleaseDanger();

            // The body flares and cools.
            _coolFrom = (__config != null ? __config.chargeUpGlowStrength : 0f) * HeatFlare;
            _cooling = true;
            _coolingSince = Time.time;

            AnyBlast?.Invoke(_robot, __feet);
        }

        /// <summary>The charge-up is over without a blast, cut short: the surge dies away and the body cools.</summary>
        public void End()
        {
            if (!_charging) return;

            _charging = false;
            _followUntil = Time.time + FollowAfter;
            StopBuild();
            EndDanger();

            _coolFrom = _heat;
            _cooling = true;
            _coolingSince = Time.time;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Makes the effect under the robot the first time, stopped. False with no effect to make.</summary>
        private bool MakeEffect()
        {
            if (_instance != null) return true;
            if (_effectPrefab == null) return false;

            _instance = Instantiate(_effectPrefab, transform);
            _instance.name = _effectPrefab.name;

            Transform __build = _instance.transform.Find("Build");
            Transform __release = _instance.transform.Find("Release");
            _buildSystems = __build != null ? __build.GetComponentsInChildren<ParticleSystem>(true) : Array.Empty<ParticleSystem>();
            _releaseSystems = __release != null ? __release.GetComponentsInChildren<ParticleSystem>(true) : Array.Empty<ParticleSystem>();

            Transform __arcs = __build != null ? __build.Find("Arcs") : null;
            _arcs = __arcs != null ? __arcs.GetComponent<ParticleSystem>() : null;

            Transform __debris = __build != null ? __build.Find("Debris") : null;
            _debris = __debris != null ? __debris.GetComponent<ParticleSystem>() : null;
            if (_debris != null)
            {
                _debrisGravityAsMade = _debris.main.gravityModifierMultiplier;
                _debrisDragAsMade = _debris.limitVelocityOverLifetime.drag.constant;
                _debrisParticles = new ParticleSystem.Particle[_debris.main.maxParticles];
            }

            // The danger circle goes under the robot itself: it is as wide as the blast reaches, whatever the effect's size.
            _danger = _instance.transform.Find("Danger");
            if (_danger != null)
            {
                _danger.SetParent(transform, false);
                Transform __circle = _danger.Find("Circle");
                Transform __fill = _danger.Find("Fill");
                Transform __edge = _danger.Find("Edge");
                _dangerCircle = __circle != null ? __circle.GetComponent<MeshRenderer>() : null;
                _dangerFill = __fill != null ? __fill.GetComponent<MeshRenderer>() : null;
                _dangerEdge = __edge != null ? __edge.GetComponent<ParticleSystem>() : null;
                _dangerBlock = new MaterialPropertyBlock();
                HideDanger();
            }

            // What is kept on the reactor, each with its place from the reactor (the first one) as the prefab has it.
            _onReactor = new Transform[OnReactor.Length];
            _fromReactor = new Vector3[OnReactor.Length];
            Transform __mark = _instance.transform.Find(OnReactor[0]);
            for (int __i = 0; __i < OnReactor.Length; __i++)
            {
                Transform __system = _instance.transform.Find(OnReactor[__i]);
                _onReactor[__i] = __system;
                if (__system != null && __mark != null) _fromReactor[__i] = __system.localPosition - __mark.localPosition;
            }

            foreach (ParticleSystem __system in _instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (__system != null) __system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            return true;
        }

        /// <summary>
        /// Puts what is centred on the reactor where the reactor is this frame, and what sits in front of it (the glow)
        /// in front of it the way it faces now: forward as the robot stands, down at the ground as it bends over to fire.
        /// They live in the effect's space, so the energy on its way in and the glow move with it. Left where the prefab
        /// has them on a robot without the bone.
        /// </summary>
        private void FollowReactor()
        {
            if (_instance == null || _onReactor == null) return;

            if (_reactor == null)
            {
                Animator __animator = _robot != null && _robot.Animation != null ? _robot.Animation.Animator : null;
                if (__animator == null || !__animator.isHuman) return;

                _reactor = __animator.GetBoneTransform(_reactorBone);
                if (_reactor == null) return;
            }

            // The groups the systems are in sit at the effect's origin, so its space is theirs.
            Transform __effect = _instance.transform;
            Vector3 __reactor = __effect.InverseTransformPoint(_reactor.TransformPoint(_reactorPoint));
            Vector3 __facing = __effect.InverseTransformDirection(_reactor.TransformDirection(_reactorFacing));
            Quaternion __turn = __facing.sqrMagnitude > 0.0001f ? Quaternion.FromToRotation(Vector3.forward, __facing.normalized) : Quaternion.identity;

            for (int __i = 0; __i < _onReactor.Length; __i++)
            {
                if (_onReactor[__i] != null) _onReactor[__i].localPosition = __reactor + __turn * _fromReactor[__i];
            }
        }

        /// <summary>The surge stops coming; what is already out dies away.</summary>
        private void StopBuild()
        {
            if (_buildSystems == null) return;

            foreach (ParticleSystem __system in _buildSystems)
            {
                if (__system != null) __system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        /// <summary>Everything off at once, the body's heat too: the robot is dead, gone or back at its start.</summary>
        private void StopAll()
        {
            _charging = false;
            _cooling = false;
            _followUntil = 0f;
            _ringOn = false;
            HideDanger();

            if (_instance != null)
            {
                foreach (ParticleSystem __system in _instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (__system != null) __system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (_heat > 0f && _effects != null) _effects.SetChargeGlow(Color.black);
            _heat = 0f;
        }

        /// <summary>While it charges up: the crackle over its body, more of it as the charge-up goes on.</summary>
        private void TickCharge()
        {
            if (_arcs == null || EffectScale <= 0f) return;

            float __share = Mathf.Clamp01((Time.time - _startedAt) / _chargeTime);
            _arcsOwed += Mathf.Lerp(ArcRateStart, ArcRateEnd, __share) * Time.deltaTime;

            int __count = (int)_arcsOwed;
            _arcsOwed -= __count;
            EmitArcs(__count);
        }

        /// <summary>
        /// Crackles on the drawn body (the punch shapes, measured by Tools > Octopus Robot > Measure Punch Shapes:
        /// without them, none): each a little fork of sparks from a point on the surface of a part picked at random,
        /// shooting off across it. The system bends their paths and its trails draw them.
        /// </summary>
        private void EmitArcs(int __count)
        {
            OctoRobotAnimationHandler __animation = _robot != null ? _robot.Animation : null;
            if (_arcs == null || __animation == null || __animation.PartCount == 0) return;

            // The sparks live in the effect's own space, which is the robot's as built.
            Transform __space = _arcs.transform;
            for (int __i = 0; __i < __count; __i++)
            {
                Vector3 __out = Random.onUnitSphere;
                if (!__animation.TryGetPartSurface(Random.Range(0, __animation.PartCount), __out, out Vector3 __point)) continue;

                Vector3 __at = __space.InverseTransformPoint(__point);
                for (int __k = 0; __k < ArcFork; __k++)
                {
                    Vector3 __across = Vector3.ProjectOnPlane(Random.onUnitSphere, __out).normalized + __out * 0.3f;
                    var __emit = new ParticleSystem.EmitParams
                    {
                        position = __at,
                        velocity = __space.InverseTransformDirection(__across.normalized) * ArcSpeed,
                        applyShapeToPosition = false,
                    };
                    _arcs.Emit(__emit, 1);
                }
            }
        }

        /// <summary>
        /// The stones hanging round it are thrown out by the blast, away from the robot and up, and fall. They live in
        /// the world, where their speed grows with the effect's scale and gravity does not, so both are given at that scale.
        /// </summary>
        private void ThrowDebris(float __scale)
        {
            if (_debris == null || _debrisParticles == null) return;

            int __count = _debris.GetParticles(_debrisParticles);
            Vector3 __middle = transform.position;
            for (int __i = 0; __i < __count; __i++)
            {
                Vector3 __away = _debrisParticles[__i].position - __middle;
                __away.y = 0f;
                if (__away.sqrMagnitude < 0.0001f) __away = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));

                _debrisParticles[__i].velocity = __away.normalized * (Random.Range(DebrisThrowLow, DebrisThrowHigh) * __scale) +
                                                 Vector3.up * (Random.Range(DebrisLiftLow, DebrisLiftHigh) * __scale);
            }

            _debris.SetParticles(_debrisParticles, __count);

            ParticleSystem.MainModule __main = _debris.main;
            __main.gravityModifierMultiplier = DebrisGravity * __scale;
            ParticleSystem.LimitVelocityOverLifetimeModule __limit = _debris.limitVelocityOverLifetime;
            __limit.drag = DebrisDragThrown;
        }

        /// <summary>
        /// The body's heat, handed to the robot's effects as a glow: building with a flicker over the charge-up, then,
        /// once it is over, cooling to nothing from its flare at the blast or from wherever it had got to.
        /// </summary>
        private void TickHeat()
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            float __heat = 0f;

            if (__config != null && _charging)
            {
                float __share = Mathf.Clamp01((Time.time - _startedAt) / _chargeTime);
                float __flicker = 1f + HeatFlicker * (2f * Mathf.PerlinNoise(Time.time * HeatFlickerRate, 0.37f) - 1f);
                __heat = __config.chargeUpGlowStrength * __share * __flicker;
            }
            else if (_cooling)
            {
                float __share = (Time.time - _coolingSince) / HeatCoolTime;
                if (__share >= 1f) _cooling = false;
                else __heat = _coolFrom * (1f - __share) * (1f - __share);
            }

            if (__heat <= 0f && _heat <= 0f) return;

            _heat = Mathf.Max(0f, __heat);
            if (_effects != null && __config != null) _effects.SetChargeGlow(__config.chargeUpGlowColor * _heat);
        }

        #endregion

        #region [ ===== Rolling Ring ===== ]

        /// <summary>
        /// Sets the ring rolling from the robot's feet as it lets go: from the danger circle's width out to a little past
        /// the furthest one it can reach, within the Ring Reach, at the Ring Speed. Whoever is inside the circle is
        /// thrown on its first step, at once.
        /// </summary>
        private void LaunchRing(Vector3 __feet)
        {
            OctoRobotConfig __config = _robot.Config;
            if (__config == null) return;

            _ringCentre = __feet;
            _ringStart = Mathf.Max(0f, __config.chargeBlastRadius * _robot.Size);
            _ringRadius = _ringStart;
            _ringEnd = RingEnd(__config);
            _ringLaunchedAt = Time.time;
            _ringFirstStep = true;
            _ringEmbersOwed = 0f;
            _ringHit.Clear();
            _ringOn = true;

            TickRing();
        }

        /// <summary>
        /// The ring this frame: how wide it has rolled by now, whoever it has reached on the way, and the embers it kicks
        /// up along its edge. Worked out from the time it was let go, so a second call in the same frame changes nothing.
        /// </summary>
        private void TickRing()
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            if (__config == null)
            {
                _ringOn = false;
                return;
            }

            // On its first step it catches everyone inside the circle; after that, whoever its front has gone past since
            // the last frame, and one running out just ahead of it.
            float __before = _ringFirstStep ? 0f : _ringRadius - RingFrontDepth * _robot.Size;
            float __frontBefore = _ringFirstStep ? -1f : _ringRadius;
            _ringRadius = Mathf.Min(_ringEnd, _ringStart + __config.chargeRingSpeed * (Time.time - _ringLaunchedAt));
            _ringFirstStep = false;
            ThrowReached(__config, __before, _ringRadius);

            // The circle goes off at full strength as it lets go, however far it then rolls.
            RingRolled?.Invoke(_ringCentre, __frontBefore, _ringRadius, __frontBefore < 0f ? 1f : RingStrength());

            if (_dangerState == DangerState.Rolling) EmitRingEmbers();
            if (_ringRadius >= _ringEnd) _ringOn = false;
        }

        /// <summary>
        /// How far the ring rolls: a little past the furthest one it can reach from where it starts, within the Ring
        /// Reach; with nobody about, a little past the circle.
        /// </summary>
        private float RingEnd(OctoRobotConfig __config)
        {
            float __reach = Mathf.Max(_ringStart, __config.chargeRingReach);
            float __height = __config.chargeRingHeight * _robot.Size;
            float __furthest = -1f;

            int __count = Physics.OverlapSphereNonAlloc(_ringCentre, __reach + __height, _hits, BlastMask, QueryTriggerInteraction.Ignore);
            for (int __i = 0; __i < __count; __i++)
            {
                Collider __hit = _hits[__i];
                _hits[__i] = null;
                if (__hit == null || __hit.transform.IsChildOf(transform)) continue;
                if (__hit.GetComponentInParent<IRobotBlastable>() == null) continue;

                Vector3 __away = __hit.bounds.center - _ringCentre;
                if (Mathf.Abs(__away.y) > __height) continue;

                __away.y = 0f;
                float __distance = __away.magnitude;
                if (__distance <= __reach) __furthest = Mathf.Max(__furthest, __distance);
            }

            float __end = __furthest >= 0f
                ? __furthest * RingPastShare + RingPastMargin * _robot.Size
                : _ringStart * RingWithNobody;
            return Mathf.Clamp(__end, _ringStart, __reach);
        }

        /// <summary>How strong the ring is where it has rolled to, 0 to 1: full until it fades over the last of its roll.</summary>
        private float RingStrength()
        {
            float __rolled = _ringEnd > _ringStart ? (_ringRadius - _ringStart) / (_ringEnd - _ringStart) : 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RingFadeFrom, 1f, __rolled));
        }

        /// <summary>
        /// Throws back whatever the ring has reached: anything that can be thrown standing, level with the ground, between
        /// <paramref name="__from"/> and <paramref name="__to"/> from where it started, and no higher above or lower
        /// below the ground it started on than the Ring Height. Away from the robot, at the Blast Push and Lift right by
        /// its feet, falling off with the distance to the Far Push at the circle's edge and beyond. Each once. Triggers
        /// are left out, as for a stomp.
        /// </summary>
        private void ThrowReached(OctoRobotConfig __config, float __from, float __to)
        {
            float __height = __config.chargeRingHeight * _robot.Size;
            int __count = Physics.OverlapSphereNonAlloc(_ringCentre, __to + __height, _hits, BlastMask, QueryTriggerInteraction.Ignore);

            for (int __i = 0; __i < __count; __i++)
            {
                Collider __hit = _hits[__i];
                _hits[__i] = null;
                if (__hit == null || __hit.transform.IsChildOf(transform)) continue;

                IRobotBlastable __target = __hit.GetComponentInParent<IRobotBlastable>();
                if (__target == null || _ringHit.Contains(__target)) continue;

                Vector3 __away = __hit.bounds.center - _ringCentre;
                if (Mathf.Abs(__away.y) > __height) continue;

                __away.y = 0f;
                float __distance = __away.magnitude;
                if (__distance > __to || __distance < __from) continue;

                _ringHit.Add(__target);

                float __share = Mathf.Max(__config.chargeFarPushShare, _ringStart > 0f ? 1f - __distance / _ringStart : 0f);
                Vector3 __direction = __away.sqrMagnitude > 0.0001f ? __away.normalized : transform.forward;
                Vector3 __velocity = __direction * (__config.chargeBlastSpeed * __share) + Vector3.up * (__config.chargeBlastLift * __share);
                __target.ReceiveRobotBlast(new RobotPunchInfo(_robot, __hit.ClosestPoint(_ringCentre), __direction), __velocity, __share);
            }
        }

        /// <summary>
        /// Embers kicked up along the rolling ring: as many for each metre of its edge as along the circle while it
        /// charged, up to a most a second, left where they rise as the ring rolls on.
        /// </summary>
        private void EmitRingEmbers()
        {
            if (_dangerEdge == null || _danger == null) return;

            // The danger group is at the robot's size: its space is the robot's as built.
            float __radius = _ringRadius / Mathf.Max(0.0001f, _danger.lossyScale.x);
            float __perSecond = Mathf.Min(RingEmbersMost, DangerEmbersPerMetre * 2f * Mathf.PI * __radius);
            _ringEmbersOwed += __perSecond * Time.deltaTime;

            int __count = (int)_ringEmbersOwed;
            _ringEmbersOwed -= __count;
            for (int __i = 0; __i < __count; __i++)
            {
                float __angle = Random.value * 2f * Mathf.PI;
                var __emit = new ParticleSystem.EmitParams
                {
                    position = new Vector3(Mathf.Cos(__angle) * __radius, 0f, Mathf.Sin(__angle) * __radius),
                    applyShapeToPosition = false,
                };
                _dangerEdge.Emit(__emit, 1);
            }
        }

        #endregion

        #region [ ===== Danger Circle ===== ]

        /// <summary>
        /// The charge-up has started: the danger circle pops in on the ground round the robot, as wide as the Blast
        /// Radius, with the embers along its edge. Not with the settings' Danger Circle off.
        /// </summary>
        private void BeginDanger()
        {
            OctoRobotConfig __config = _robot.Config;
            if (_danger == null || __config == null || !__config.showChargeDangerCircle || __config.chargeBlastRadius <= 0f)
            {
                HideDanger();
                return;
            }

            // Back under the robot from wherever the last one rolled out, in its space at its size: the ring's numbers
            // are for the robot as built.
            if (_danger.parent != transform) _danger.SetParent(transform, false);
            _danger.localPosition = new Vector3(0f, DangerLift * _robot.Size, 0f);
            _danger.localRotation = Quaternion.identity;
            _danger.localScale = Vector3.one * _robot.Size;
            _dangerFull = __config.chargeBlastRadius / DangerRingShare;

            _dangerState = DangerState.Charging;
            _dangerSince = Time.time;
            _dangerPulse = 0f;
            if (_dangerCircle != null) _dangerCircle.enabled = true;
            if (_dangerFill != null) _dangerFill.enabled = true;
            TickDanger();

            if (_dangerEdge == null) return;

            // Along the whole edge, building over the charge-up as the rest does.
            _dangerEdge.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule __main = _dangerEdge.main;
            __main.loop = false;
            __main.duration = _chargeTime;
            ParticleSystem.ShapeModule __shape = _dangerEdge.shape;
            __shape.radius = __config.chargeBlastRadius;
            ParticleSystem.EmissionModule __emission = _dangerEdge.emission;
            __emission.rateOverTimeMultiplier = DangerEmbersPerMetre * EdgeLength(__config);
            _dangerEdge.Play(false);
        }

        /// <summary>
        /// The blast: the embers along the circle's edge burst up, and the circle flashes white-hot and rolls out with the
        /// ring (see TickRing), left in the world where it was let go while the robot goes after its target.
        /// </summary>
        private void ReleaseDanger()
        {
            if (_dangerState != DangerState.Charging) return;

            _dangerState = DangerState.Rolling;
            _dangerSince = Time.time;
            if (_dangerFill != null) _dangerFill.enabled = false;
            _danger.SetParent(null, true);

            OctoRobotConfig __config = _robot.Config;
            if (_dangerEdge == null || __config == null) return;

            // From here on the embers are put out along the rolling ring by code, for as long as it rolls.
            ParticleSystem.EmissionModule __emission = _dangerEdge.emission;
            __emission.rateOverTimeMultiplier = 0f;
            ParticleSystem.MainModule __main = _dangerEdge.main;
            __main.loop = true;
            if (!_dangerEdge.isPlaying) _dangerEdge.Play(false);
            _dangerEdge.Emit(Mathf.RoundToInt(DangerBurstPerMetre * EdgeLength(__config)));
        }

        /// <summary>The charge-up is cut short: the circle fades away from where it had got to.</summary>
        private void EndDanger()
        {
            if (_dangerState != DangerState.Charging) return;

            _dangerState = DangerState.Fading;
            _dangerSince = Time.time;
            if (_dangerEdge != null) _dangerEdge.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>The danger circle off at once, its embers too.</summary>
        private void HideDanger()
        {
            HideRings();
            if (_dangerEdge != null) _dangerEdge.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>The rings off; any embers still rising die away as they would.</summary>
        private void HideRings()
        {
            _dangerState = DangerState.Off;
            if (_dangerCircle != null) _dangerCircle.enabled = false;
            if (_dangerFill != null) _dangerFill.enabled = false;
        }

        /// <summary>
        /// The danger circle this frame. Charging: popped in, pulsing faster and stronger as the charge builds, the
        /// growing ring speeding up as it closes on it. Rolling: as wide as the ring has rolled, from white-hot back to
        /// red, fading over the last of its roll. Fading: as it was, dying away.
        /// </summary>
        private void TickDanger()
        {
            float __since = Time.time - _dangerSince;

            switch (_dangerState)
            {
                case DangerState.Charging:
                {
                    float __share = Mathf.Clamp01(__since / _chargeTime);
                    _dangerPulse += Mathf.Lerp(DangerPulseSlow, DangerPulseFast, __share * __share) * Time.deltaTime;
                    float __beat = 0.5f + 0.5f * Mathf.Cos(_dangerPulse * 2f * Mathf.PI);
                    float __alpha = Mathf.Lerp(DangerAlphaLow, DangerAlphaHigh, __share) * (1f - DangerPulseDepth * (1f - __beat));
                    _dangerAlphaAtEnd = __alpha;

                    SetRing(_dangerCircle, _dangerFull * EaseOutBack(Mathf.Clamp01(__since / DangerPopTime)), DangerRed, __alpha);
                    SetRing(_dangerFill, _dangerFull * __share * __share, DangerFillColour, DangerFillAlpha * Mathf.Clamp01(__share * 4f));
                    break;
                }
                case DangerState.Rolling:
                {
                    // Rolled its way: what is left of it dies away, and the embers stop.
                    if (!_ringOn)
                    {
                        _dangerState = DangerState.Fading;
                        _dangerSince = Time.time;
                        if (_dangerFill != null) _dangerFill.enabled = false;
                        if (_dangerEdge != null) _dangerEdge.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                        break;
                    }

                    float __alpha = RingStrength();
                    _dangerAlphaAtEnd = __alpha;

                    float __width = _ringRadius / Mathf.Max(0.0001f, _danger.lossyScale.x) / DangerRingShare;
                    SetRing(_dangerCircle, __width, Color.Lerp(DangerFlash, DangerRed, Mathf.Clamp01(__since / RingCoolTime)), __alpha);
                    break;
                }
                case DangerState.Fading:
                {
                    float __share = __since / DangerFadeTime;
                    if (__share >= 1f)
                    {
                        HideRings();
                        return;
                    }

                    if (_dangerCircle != null) SetRing(_dangerCircle, _dangerCircle.transform.localScale.x, DangerRed, _dangerAlphaAtEnd * (1f - __share));
                    if (_dangerFill != null) SetRing(_dangerFill, _dangerFill.transform.localScale.x, DangerFillColour, DangerFillAlpha * (1f - __share));
                    break;
                }
            }
        }

        /// <summary>One ring: its quad's scale, and its colour at a strength, through the property block.</summary>
        private void SetRing(MeshRenderer __ring, float __scale, Color __colour, float __alpha)
        {
            if (__ring == null) return;

            __ring.transform.localScale = new Vector3(__scale, __scale, __scale);
            __ring.GetPropertyBlock(_dangerBlock);
            __colour.a = Mathf.Clamp01(__alpha);
            _dangerBlock.SetColor(ColorId, __colour);
            __ring.SetPropertyBlock(_dangerBlock);
        }

        /// <summary>The length of the danger circle's edge, in metres for the robot as built.</summary>
        private static float EdgeLength(OctoRobotConfig __config)
        {
            return 2f * Mathf.PI * __config.chargeBlastRadius;
        }

        /// <summary>0 to 1, past 1 on the way and back: the circle's pop as it appears.</summary>
        private static float EaseOutBack(float __t)
        {
            const float __Overshoot = 1.70158f;
            float __x = __t - 1f;
            return 1f + (__Overshoot + 1f) * __x * __x * __x + __Overshoot * __x * __x;
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>Destroyed, gone or back at its start: whatever was playing stops at once.</summary>
        private void HandleStopped(OctoRobot __robot)
        {
            StopAll();
        }

        #endregion
    }
}
