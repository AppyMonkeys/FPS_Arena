using System;
using System.Collections.Generic;
using MoreMountains.Feedbacks;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>
    /// A robot's punch. Works the way the Coop Robot's does: the whole thing is one switch, on for as long as the
    /// punch button is held. The Animator throws a single punch when it goes on and runs on into the looping
    /// punch while it stays on, so a tap is one punch and a hold is a flurry.
    /// <para>
    /// One thing is added to that. The Coop Robot's switch follows the button exactly, so a tap that comes while
    /// the arms are still on their way back from the last punch is over before they can start another, and
    /// nothing happens. Here each press is owed a punch: the switch stays on until the arms have started on
    /// one, however short the tap was.
    /// </para>
    /// <para>
    /// A punch on another robot lands where it is drawn landing. The punch states report each strike, the stretch of
    /// the swing in which a fist comes in; on every frame of it, each fist on its way in is followed from where it was
    /// last frame to where it is now, and the punch lands on the first frame one of its corners meets a drawn part of a
    /// robot of the other side (the robots' punch shapes, see OctoRobotAnimationHandler), right there on its surface;
    /// or a frame early, if it is about to meet it in the first half of its way next frame, so the frame the hit stop
    /// holds on never shows the fist far into the body. Once per robot per strike. A punch that reaches a robot still shrugging off the last one does no damage and is
    /// shown as blocked: a smaller flash and a shorter hit stop. A swing that meets nothing does neither.
    /// </para>
    /// <para>
    /// As a punch starts, it is helped onto a robot of the other side that is near enough and roughly ahead: the
    /// robot turns onto it as the punch comes in, and steps in with the punch when the fist would fall a little short
    /// (Aim Assist and Lunge on the settings' Combat tab).
    /// </para>
    /// <para>
    /// Anything else a punch can land on, a character on its own feet, is looked for in the punch box in front of the
    /// robot at the hit time, as before; and so are robots whose punch shapes have not been measured. A character
    /// holding on to a wall high up in front of the robot is the exception: the punch lands on the frame a fist reaches
    /// the wall, crushing it if the fist lands on it and shaking it off the wall if not (Wall Punch, NPC tab). That
    /// needs the fists' punch shapes measured, as both robots have.
    /// </para>
    /// <para>
    /// A punch thrown at a wall, or any other solid part of the level, stops on it where the robot's arms bend at walls
    /// (<see cref="OctoRobotConfig.armsBendAtWalls"/>), and lands on it there: the fist's arm reports it held back, and
    /// the punch plays as one on something hard, with a flash, a burst of dust and sparks off the wall and a short hit
    /// stop (Hitting a wall, Combat tab). Once per strike.
    /// </para>
    /// <para>
    /// A robot knocked back into a wall fast enough slams into it (<see cref="OctoRobotConfig.wallSlam"/>; the motor tells,
    /// see <see cref="OctoRobotMotor.ShoveStopped"/>): a flash and a burst of dust and grit off the wall where its back
    /// meets it, a short hit stop, the hit sound, its back rocking forward off the wall and a bounce off it, and the camera
    /// (Slammed into a wall, Combat tab, Getting Hit page).
    /// </para>
    /// <para>
    /// A dash that runs into a robot of the other side or a pogo (an <see cref="IRobotRammable"/>, found as the punch box
    /// finds what it lands on) knocks it back, away from the robot and along the dash, unhurt: the settings' Knock Back
    /// (Pilot tab, Dash). Once each a dash, with a short hit stop (Dash hit, Hit Stop); its impact is played by
    /// OctoRobotDashEffects, which hears it (<see cref="Rammed"/>).
    /// </para>
    /// <para>
    /// Someone as big as a robot who is not one of these robots (an <see cref="IRobotSizedTarget"/>: the Coop Robot) is
    /// punched as a robot is, on the frame a fist on its way in gets into their body, but their body is an upright
    /// cylinder as wide and as tall as they are drawn, not their colliders, which may be on any layer and much thinner
    /// than they are drawn. Once per strike, and not while they are still reeling from the last punch. A robot whose
    /// fists cannot be followed looks for them in the punch box at the hit time instead.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(OctoRobot))]
    public class OctoRobotCombat : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>
        /// What a punch can land on: the player layer (7) and the NPC layer (11), in this lab's own numbering.
        /// By number, not by name: the names the project gives these layers mean something else.
        /// </summary>
        private const int PunchMask = (1 << 7) | (1 << 11);

        /// <summary>
        /// How far past the middle of the fist a punch reaches, in metres for the robot as built (times its Size):
        /// about half the drawn fist, so a punch counts where the fist is drawn touching.
        /// </summary>
        private const float FistReachPast = 1f;

        /// <summary>The most steps a fist's path from one frame to the next is followed in.</summary>
        private const int MaxSweepSteps = 6;

        /// <summary>
        /// How far above or below its feet someone can be and still be crushed by its landing (Landing Kill Radius), in
        /// metres for the robot as built (times its Size): on the ground it came down on, not below a pipe it came down on.
        /// </summary>
        private const float LandingKillUpDown = 2f;

        /// <summary>
        /// How far ahead, as a share of the way it came this frame, a fist is looked ahead along its path. At these robots'
        /// size a fist covers several metres a frame: one that will meet a body early on its way next frame lands now, a
        /// little short of it, rather than next frame, deep in it. Either way the frame the hit stop holds on shows the
        /// fist within half a frame's travel of the surface.
        /// </summary>
        private const float LookAheadShare = 0.5f;

        /// <summary>
        /// A fist this far out, as a share of its full reach, can land even when it has stopped coming in: it is at
        /// full stretch, and a robot that steps into it is hit.
        /// </summary>
        private const float FullStretchShare = 0.85f;

        /// <summary>
        /// How much of the fist's reach a lunge aims to bring to the target's near side: a little short of full stretch,
        /// so the fist meets the body on the way in and does not only graze it at the end.
        /// </summary>
        private const float LungeReachShare = 0.9f;

        /// <summary>How far either side of straight ahead a punch reaches someone holding on to a wall, in degrees.</summary>
        private const float WallPunchAngle = 45f;

        /// <summary>
        /// Where the tip of the right fist is at the hit time of the single punch, which is thrown with it, until the
        /// robot has thrown one and it is known: in the robot's own space for the robot as built, x to its right, y up,
        /// z ahead. Measured on the NPC robot with the single punch of its own file (Yellow_Robot_Single_Punch_Anims_Mesh,
        /// 2026-10-19); it was (4.8, 9.5, 12.5) when the single punch was cut out of the continuous one.
        /// </summary>
        private static readonly Vector3 DefaultSinglePunchTip = new Vector3(6.5f, 9.3f, 12.9f);

        /// <summary>How far either side of straight ahead a target is lunged at when the aim assist is off, in degrees.</summary>
        private const float LungeOnlyAngle = 15f;

        /// <summary>
        /// How far a fist has to be held back out of a wall in a strike for the punch to land on the wall, in metres for the
        /// robot as built (times its Size): one that only grazes it does not.
        /// </summary>
        private const float FistOnWallDepth = 0.2f;

        /// <summary>
        /// The Knockback Scale a punch is sent with when its Knockback is 0: a scale of 0 reads as 1 (a RobotPunchInfo made
        /// without one has 0), so this, a hair over it, is no slide.
        /// </summary>
        private const float NoPunchPush = 0.0001f;

        /// <summary>
        /// How far past its body's farthest reach a dash looks for what it runs into, in metres for the robot as built (times
        /// its Size), on top of the way it goes in a frame: what its body is about to meet is knocked back now, not left to
        /// the frame after the dash has stopped on it.
        /// </summary>
        private const float RamReachPast = 0.5f;

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [FormerlySerializedAs("punchHitFeedback")]
        [SerializeField]
        [TitleGroup("Feedback", "Optional. Punch reach and timing are on the settings asset, Combat tab")]
        [Tooltip("Optional. Played when a punch lands on something, and when a stomp crushes or throws back the " +
                 "octopus: the punch feedback of the Jungle levels (lens distortion and a field of view kick).")]
        private MMF_Player _punchHitFeedback;

        [SerializeField]
        [TitleGroup("Sounds", "The Coop Robot's punch sounds, played by the game's sound manager (only there when the game starts from Boot)")]
        [AssetsOnly]
        [Tooltip("Raised as each punch starts, single or looping: the swing. The Coop Robot's PilotPunchSoundEvent.")]
        private GameEvent _swingSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [AssetsOnly]
        [Tooltip("Raised when a punch lands on a robot, or is blocked by one: the hit. The Coop Robot's " +
                 "CooptRobotPunchHitSound.")]
        private GameEvent _hitSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [AssetsOnly]
        [Tooltip("Raised, with where it stands, when this robot reels from a punch. The Coop Robot's CoopRobotStaggerEvent.")]
        private Vector3GameEvent _staggerSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [AssetsOnly]
        [Tooltip("Raised each time a stomping foot comes down, whether or not it lands on anyone: the stomp. " +
                 "SuperStompSoundEvent is the heavy one (Lokko's super stomp, which the Coop Robot lands with); " +
                 "StompSoundEvent is the lighter one. None: the stomp makes no sound. Set on the NPC robot, the only " +
                 "one that stomps.")]
        private GameEvent _stompSound;

        #endregion

        #region [ ===== Static Events ===== ]

        /// <summary>
        /// Raised for every punch that lands, from any robot: the robot that threw it, what it landed on, and
        /// where. For effects that follow the fight as a whole, such as the camera's (see OctoCameraEffectHandler).
        /// </summary>
        public static event Action<OctoRobot, IRobotPunchable, Vector3> AnyPunchLanded;

        /// <summary>
        /// Raised for every punch that meets another robot, from any robot: landed, the one that destroyed it, or
        /// blocked. For the camera and screen effects.
        /// </summary>
        public static event Action<RobotImpact> AnyPunchImpact;

        /// <summary>
        /// Raised for every punch that comes down on a wall someone is holding on to, from any robot: the robot,
        /// where its fist met the wall, and whether that crushed them (true) or shook them off (false).
        /// </summary>
        public static event Action<OctoRobot, Vector3, bool> AnyWallPunch;

        /// <summary>
        /// Raised for every punch whose fist is stopped on a wall, pipe or anything else solid of the level (see
        /// <see cref="OctoRobotConfig.armsBendAtWalls"/>), from any robot: the robot, where its fist met it and the way out
        /// of it. For the camera.
        /// </summary>
        public static event Action<OctoRobot, Vector3, Vector3> AnyFistOnWall;

        /// <summary>
        /// Raised for every robot knocked back into a wall fast enough to slam into it (see <see cref="OctoRobotConfig.wallSlam"/>):
        /// the robot, where its back met the wall and the way out of it. For the camera.
        /// </summary>
        public static event Action<OctoRobot, Vector3, Vector3> AnyWallSlam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyPunchLanded = null;
            AnyPunchImpact = null;
            AnyWallPunch = null;
            AnyFistOnWall = null;
            AnyWallSlam = null;
        }

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>
        /// Raised for each one this robot's dash knocks back (see <see cref="Ram"/>): what it knocked back, where it met it,
        /// and the way it was knocked. For the dash's impact (see OctoRobotDashEffects).
        /// </summary>
        public event Action<IRobotRammable, Vector3, Vector3> Rammed;

        #endregion

        #region [ ===== Private State ===== ]

        private static readonly RaycastHit[] WallHits = new RaycastHit[16];

        private OctoRobot _robot;
        private OctoRobotAnimationHandler _animation;

        /// <summary>The robot's motor, as listened to for a knockback stopped by a wall.</summary>
        private OctoRobotMotor _motor;
        private OctoRobotEffects _effects;

        /// <summary>The hammer's power slam, on the player's robot: the punch button is its while it says so.</summary>
        private OctoRobotHammerSlam _slam;

        /// <summary>The hammer's throw, on the player's robot: the punch button is its while it aims and throws.</summary>
        private OctoRobotHammerThrow _throw;

        private bool _started;
        private bool _subscribed;
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Punch Switch On")]
        private bool _punching;
        private float _heldUntil;

        // A press that has not been answered with a punch yet.
        private bool _wasHeld;
        private bool _pressPending;
        private int _pressFrame;
        private float _pressExpiresAt;

        private readonly Collider[] _hits = new Collider[24];

        /// <summary>For a landing, and a dash's bump, whose reach takes in more than a fist's: crabs and all.</summary>
        private readonly Collider[] _landingHits = new Collider[64];
        private readonly List<IRobotPunchable> _landedOn = new List<IRobotPunchable>(8);

        /// <summary>The robot's own <see cref="IRobotPunchReach"/> components, gathered for the punch landing this frame.</summary>
        private readonly List<IRobotPunchReach> _punchReaches = new List<IRobotPunchReach>(2);
        private readonly List<IRobotStompable> _stompedOn = new List<IRobotStompable>(4);

        // The strike the fists are in, and the robots, and the others as big as a robot, it has met so far; the last
        // strike that reached a wall someone was holding on to; and the last that a fist was stopped on a wall in.
        private int _strikeId = -1;
        private readonly List<OctoRobot> _struck = new List<OctoRobot>(4);
        private readonly List<IRobotSizedTarget> _struckSized = new List<IRobotSizedTarget>(2);
        private int _wallStrikeId = -1;
        private int _fistOnWallStrikeId = -1;

        /// <summary>See <see cref="SinglePunchTip"/>.</summary>
        private Vector3 _singlePunchTip = DefaultSinglePunchTip;

        // Each fist as it was last frame: its bone's place and turn, its middle, and how far ahead of the robot's
        // middle that was. Followed every frame, striking or not, so a strike starts from where the fist really was.
        private Vector3[] _fistWasAt = new Vector3[0];
        private Quaternion[] _fistWasTurned = new Quaternion[0];
        private Vector3[] _fistMiddleWas = new Vector3[0];
        private float[] _fistAheadWas = new float[0];
        private bool[] _fistKnown = new bool[0];

        /// <summary>How big each fist is, in its bone's space: the furthest corner from its middle.</summary>
        private float[] _fistSize = new float[0];

        // The aim assist: the robot the punch is turned onto, and until when; and the lunge, its velocity and end.
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Aiming At")]
        private OctoRobot _assistTarget;
        private float _assistUntil = float.NegativeInfinity;
        private Vector3 _lungeVelocity;
        private float _lungeUntil = float.NegativeInfinity;

        // The dash it last knocked things back in (OctoRobotMotor.DashCount), and what it knocked back in it: each once.
        private int _ramDash = -1;
        private readonly List<IRobotRammable> _rammed = new List<IRobotRammable>(4);

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>
        /// How far ahead of the robot's middle its punch reaches, in metres as it stands: the drawn fists at full stretch
        /// where the punch shapes are measured, and the depth of the punch box otherwise.
        /// </summary>
        public float PunchReach
        {
            get
            {
                // With a hammer in its hand, as far as the hammer's head reaches (see OctoRobotHammer).
                if (_animation != null && _animation.HasPunchShapes && _animation.FistReach > 0f) return _animation.WeaponReach;

                OctoRobot __robot = _robot != null ? _robot : GetComponent<OctoRobot>();
                OctoRobotConfig __config = __robot != null ? __robot.Config : null;
                return __config != null ? __config.punchBoxSize.z * __robot.Size : 0f;
            }
        }

        /// <summary>
        /// How many times as far as what they land on is knocked back by a punch of its own settings this robot's blows
        /// shove it, a robot or a pogo alike: the settings' Hammer Knockback while it holds a hammer (see
        /// <see cref="OctoRobotHammer"/>), whose blows are all its punches then; its punches' Knockback otherwise. A
        /// Knockback of 0 is sent as a hair over it (<see cref="NoPunchPush"/>): a scale of 0 reads as 1.
        /// </summary>
        private float KnockbackScale
        {
            get
            {
                OctoRobotConfig __config = _robot != null ? _robot.Config : null;
                if (__config == null) return 1f;
                if (_animation != null && _animation.HasWeapon) return __config.hammerKnockbackScale;
                return Mathf.Max(NoPunchPush, __config.punchKnockbackScale);
            }
        }

        /// <summary>
        /// What this robot's blows are dealt with, for what they land on to tell apart: the hammer while it holds one (see
        /// <see cref="OctoRobotHammer"/>), whose blows are all its punches then; a bare fist otherwise.
        /// </summary>
        private RobotBlowKind BlowKind => _animation != null && _animation.HasWeapon ? RobotBlowKind.Weapon : RobotBlowKind.Fist;

        /// <summary>
        /// Where the tip of the right fist is at the hit time of a punch thrown with it, the single punch among them,
        /// in the robot's own space for the robot as built (times Size for metres): x to its right, y up, z ahead.
        /// Taken afresh from every such punch; a measured default until the first. An NPC robot stands by it to
        /// punch someone high up a wall, so that the fist comes down on them (see OctoRobotNpcBrain).
        /// </summary>
        public Vector3 SinglePunchTip => _singlePunchTip;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Stomps with the right foot, or the left: the foot comes up and back down where it stood beside the
        /// robot, wherever the robot has been carried meanwhile (an NPC jumps with it: see OctoRobotNpcBrain), and
        /// crushes whatever can be crushed under it then (see <see cref="OctoRobotConfig.stompKillRadius"/>).
        /// False when it cannot now: the robot is not being driven, is already stomping, or its controller has
        /// no stomps.
        /// </summary>
        public bool TryStomp(bool __right)
        {
            if (_robot == null || _animation == null || _robot.State != RobotState.Active) return false;
            if (!_animation.CanStomp || _animation.IsStomping) return false;

            _animation.PlayStomp(__right);
            return true;
        }

        /// <summary>
        /// Whether someone holding on to a wall at <paramref name="__onWall"/> is high enough up it for
        /// <paramref name="__robot"/> to punch rather than stomp on: at least Punch Above (Wall Punch, NPC tab) over the
        /// robot's feet. Lower down, a stomp reaches them, and they are treated as on the ground.
        /// </summary>
        public static bool IsHighOnWall(OctoRobot __robot, Vector3 __onWall)
        {
            if (__robot == null || __robot.Config == null) return false;

            return __onWall.y - __robot.transform.position.y >= __robot.Config.wallPunchMinHeight * __robot.Size;
        }

        /// <summary>
        /// A blow of this robot's that reaches <paramref name="__target"/> without a fist or the hammer's head meeting it, and
        /// destroys it at once, however many hits it has taken and however lately (<see cref="OctoRobot.ReceiveKillingBlow"/>):
        /// Layer 1 of the ring of the hammer's power slam, the nearest (see <see cref="OctoRobotHammerSlam"/>). It goes down
        /// pushed along <paramref name="__push"/> <paramref name="__knockbackScale"/> times as far as a punch, and what follows
        /// a finishing blow landing at <paramref name="__point"/> plays, but for the hit stop: the slam has its own. False
        /// when it takes nothing (on this robot's side, or gone).
        /// </summary>
        public bool LandShock(OctoRobot __target, Vector3 __point, Vector3 __push, float __knockbackScale)
        {
            if (__target == null || _robot == null) return false;
            if (!__target.ReceiveKillingBlow(new RobotPunchInfo(_robot, __point, __push, __knockbackScale, RobotBlowKind.Weapon))) return false;

            Landed(__target, __point, __push, RobotImpactKind.Finishing, false);
            return true;
        }

        /// <summary>
        /// Whether a blow of this robot's thrown hammer is landing right now (see <see cref="LandThrownBlow"/>): for whatever
        /// hears it land to tell it from a fist's, the hammer being out of the hand (the camera's HAMMER HIT settings).
        /// </summary>
        public bool IsLandingThrownBlow { get; private set; }

        /// <summary>
        /// A blow of this robot's hammer, thrown (see <see cref="OctoRobotHammerThrow"/>), landing on <paramref name="__target"/>
        /// at <paramref name="__point"/> as it flies: a hit as a blow of the hammer in the hand is, pushing along
        /// <paramref name="__push"/> <paramref name="__knockbackScale"/> times as far as a punch, and what follows a blow
        /// landing (the impact, the sound, the feedbacks, the camera), with a hit stop <paramref name="__hitStopShare"/> times a
        /// landed punch's, or the finishing blow's own for the one that destroys a robot. A robot still shrugging off the last
        /// blow takes nothing and shows as blocked, as it does for a fist. False when it takes nothing.
        /// </summary>
        public bool LandThrownBlow(IRobotPunchable __target, Vector3 __point, Vector3 __push, float __knockbackScale, float __hitStopShare)
        {
            if (__target == null || _robot == null || ReferenceEquals(__target, _robot)) return false;

            IsLandingThrownBlow = true;
            try
            {
                if (!__target.ReceiveRobotPunch(new RobotPunchInfo(_robot, __point, __push, __knockbackScale, RobotBlowKind.Weapon)))
                {
                    if (__target is OctoRobot __shrugging && __shrugging.IsShruggingOff(_robot) && __shrugging.Config != null)
                    {
                        if (_effects != null) _effects.PlayBlockedImpact(__point, __shrugging.Config.blockedImpactSize);
                        OctoHitStop.Request(__shrugging.Config.blockedHitStopLength);
                        if (_hitSound != null) _hitSound.Raise();
                        AnyPunchImpact?.Invoke(new RobotImpact(_robot, __shrugging, __point, __push, RobotImpactKind.Blocked));
                    }

                    return false;
                }

                bool __finishing = __target is OctoRobot __hitRobot && __hitRobot.State == RobotState.Dead;
                if (_effects != null) _effects.PlayPunchImpact(__point, __push, __finishing);
                if (__finishing) OctoHitStop.Request(HitStopKind.Finishing);
                else if (__hitStopShare > 0f) OctoHitStop.Request(__hitStopShare);
                if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
                if (_hitSound != null) _hitSound.Raise();

                AnyPunchLanded?.Invoke(_robot, __target, __point);
                if (__target is OctoRobot __robotHit)
                {
                    AnyPunchImpact?.Invoke(new RobotImpact(_robot, __robotHit, __point, __push,
                        __finishing ? RobotImpactKind.Finishing : RobotImpactKind.Landed));
                }

                return true;
            }
            finally
            {
                IsLandingThrownBlow = false;
            }
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _effects = GetComponent<OctoRobotEffects>();
            _slam = GetComponent<OctoRobotHammerSlam>();
            _throw = GetComponent<OctoRobotHammerThrow>();
        }

        private void Start()
        {
            // The robot hands out its animation handler from its own Awake, which may have run after this one's.
            _animation = _robot != null ? _robot.Animation : null;
            _started = true;
            Subscribe();
        }

        private void OnEnable()
        {
            if (_started) Subscribe();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                if (_animation != null)
                {
                    _animation.PunchHitFrame -= HandlePunchHitFrame;
                    _animation.StompHitFrame -= HandleStompHitFrame;
                    _animation.PunchStarted -= HandlePunchStarted;
                }

                if (_robot != null) _robot.Punched -= HandlePunched;
                if (_motor != null)
                {
                    _motor.ShoveStopped -= HandleShoveStopped;
                    _motor.Landed -= HandleLanded;
                    _motor.DashStopped -= HandleDashStopped;
                }
            }

            _subscribed = false;
            _motor = null;
            _assistTarget = null;
            _lungeUntil = float.NegativeInfinity;
            for (int __i = 0; __i < _fistKnown.Length; __i++) _fistKnown[__i] = false;
        }

        private void Update()
        {
            if (_robot == null || _animation == null || _robot.Config == null) return;

            // Only a robot that is being driven punches: not one that is parked, reeling, dead or respawning, nor one
            // turning on the spot or stopping to, which turns first and punches after. Running and being in the air are
            // fine. The punch is on the arms; the legs carry on.
            IRobotInputSource __source = _robot.InputSource;
            bool __allowed = _robot.State == RobotState.Active && __source != null && !_robot.IsTurningInPlace;

            // With the power button held, or through the power slam, the punch button is the slam's (OctoRobotHammerSlam);
            // while aiming the hammer and throwing it, the throw's (OctoRobotHammerThrow).
            bool __held = __allowed && __source.PunchHeld && !(_slam != null && _slam.HoldsPunches) &&
                          !(_throw != null && _throw.HoldsPunches);

            if (!__allowed)
            {
                // Reeling, dead or parked: whatever was owed is dropped. A button still held when the robot
                // comes round counts as a fresh press.
                _pressPending = false;
            }
            else if (__held && !_wasHeld)
            {
                _pressPending = true;
                _pressFrame = Time.frameCount;
                _pressExpiresAt = Time.time + _robot.Config.punchBufferTime;
            }

            _wasHeld = __held;

            // Answered once the arms have started on a punch since the press. The Animator takes its transitions
            // after this Update, so that shows up here a frame later.
            if (_pressPending && (_animation.LastPunchStartFrame >= _pressFrame || Time.time >= _pressExpiresAt))
            {
                _pressPending = false;
            }

            // Kept on for a moment after the press as well, so the shortest tap is still seen by the Animator.
            if (__held) _heldUntil = Time.time + _robot.Config.minPunchHold;

            bool __punching = __allowed && (__held || _pressPending || Time.time < _heldUntil);
            if (__punching == _punching) return;

            _punching = __punching;
            _animation.SetPunch(__punching);
        }

        // After every robot has been posed for the frame (this runs after their animation handlers): the fists are
        // followed and the strikes looked at here.
        private void LateUpdate()
        {
            if (_robot == null || _animation == null || _robot.Config == null) return;

            KeepAssisting();
            FollowFists();
            if (_motor != null && _motor.IsDashing) Ram();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void Subscribe()
        {
            if (_subscribed || _animation == null) return;

            _subscribed = true;
            _animation.PunchHitFrame += HandlePunchHitFrame;
            _animation.StompHitFrame += HandleStompHitFrame;
            _animation.PunchStarted += HandlePunchStarted;
            if (_robot != null) _robot.Punched += HandlePunched;

            _motor = _robot != null ? _robot.Motor : null;
            if (_motor != null)
            {
                _motor.ShoveStopped += HandleShoveStopped;
                _motor.Landed += HandleLanded;
                _motor.DashStopped += HandleDashStopped;
            }
        }

        /// <summary>
        /// The space a punch reaches, for a robot of that size: how big it is, and how high its middle is above
        /// the robot's feet. The settings' box is for a robot of the size it was built at. A bigger robot's is
        /// wider, reaches further forward and goes higher, all in proportion. Its underside is the exception: it
        /// stays as near the ground as it is on the robot as built. Raised in proportion as well, it passed
        /// clean over a character on its own feet once the robot was a little over twice its built size.
        /// </summary>
        /// <summary>
        /// The punch box raised to the top of the hammer's head where that is higher at the hit, so a hammer blow reaches
        /// as high as the hammer is drawn; its underside stays where it is. The box stops at the shoulders otherwise.
        /// </summary>
        private void RaiseToWeaponHead(Transform __body, ref Vector3 __size, ref float __centreHeight)
        {
            float __bottom = __centreHeight - __size.y * 0.5f;
            float __top = __centreHeight + __size.y * 0.5f;

            for (int __i = 0; __i < _animation.FistCount; __i++)
            {
                if (!_animation.IsWeapon(__i) || !_animation.TryGetFist(__i, out Transform __bone, out Vector3[] __points, out _)) continue;

                for (int __p = 0; __p < __points.Length; __p++)
                {
                    __top = Mathf.Max(__top, Vector3.Dot(__bone.TransformPoint(__points[__p]) - __body.position, __body.up));
                }
            }

            __size.y = __top - __bottom;
            __centreHeight = (__top + __bottom) * 0.5f;
        }

        private static void PunchBox(OctoRobotConfig __config, float __robotSize, out Vector3 __size, out float __centreHeight)
        {
            __size = __config.punchBoxSize * __robotSize;

            float __top = (__config.punchBoxCentreHeight + __config.punchBoxSize.y * 0.5f) * __robotSize;
            float __bottom = (__config.punchBoxCentreHeight - __config.punchBoxSize.y * 0.5f) * Mathf.Min(__robotSize, 1f);

            __size.y = Mathf.Max(__top - __bottom, 0f);
            __centreHeight = (__top + __bottom) * 0.5f;
        }

        /// <summary>
        /// Whether a punch of this robot's is looked for by where its fists meet <paramref name="__target"/>'s drawn
        /// body: both robots have their punch shapes measured. Otherwise it is looked for in the punch box.
        /// </summary>
        private bool LandsByContact(OctoRobot __target)
        {
            return _animation != null && _animation.HasPunchShapes &&
                   __target != null && __target.Animation != null && __target.Animation.HasPunchShapes;
        }

        /// <summary>
        /// Whether <paramref name="__target"/> is a robot this robot's fists can meet right now: on the other side,
        /// up and about, its punch shapes measured. One that is reeling or still shrugging off the last punch counts:
        /// meeting it shows the punch blocked, or lands, as the target decides.
        /// </summary>
        private bool CanMeet(OctoRobot __target)
        {
            if (__target == null || __target == _robot || !__target.isActiveAndEnabled) return false;
            if (__target.Team == _robot.Team || __target.IsGone) return false;

            RobotState __state = __target.State;
            if (__state != RobotState.Active && __state != RobotState.Staggered) return false;

            return LandsByContact(__target);
        }

        /// <summary>
        /// Every fist, followed from where it was last frame to where it is now; and, while a strike is on, each one on
        /// its way in is looked at for meeting another robot along that path.
        /// </summary>
        private void FollowFists()
        {
            int __fists = _animation.FistCount;
            if (__fists == 0) return;

            if (_fistKnown.Length != __fists) MakeFistMemory(__fists);

            int __strike = _animation.StrikeId;
            bool __striking = __strike >= 0 && _robot.State == RobotState.Active;
            if (__striking && __strike != _strikeId)
            {
                _strikeId = __strike;
                _struck.Clear();
                _struckSized.Clear();
            }

            Transform __root = _robot.transform;
            float __reach = _animation.FistReach;

            for (int __i = 0; __i < __fists; __i++)
            {
                if (!_animation.TryGetFist(__i, out Transform __bone, out Vector3[] __points, out Vector3 __centre))
                {
                    _fistKnown[__i] = false;
                    continue;
                }

                Vector3 __at = __bone.position;
                Quaternion __turned = __bone.rotation;
                Vector3 __middle = __bone.TransformPoint(__centre);
                float __ahead = Vector3.Dot(__middle - __root.position, __root.forward);

                if (__striking && _fistKnown[__i])
                {
                    // Only a fist on its way in, or out at full stretch, lands: not one being pulled back. A hammer's head
                    // (see OctoRobotHammer) lands on its way forward or on its way down, as a blow does; the fists' full
                    // stretch is nothing to it, being out far beyond them.
                    bool __comingIn = _animation.IsWeapon(__i)
                        ? __ahead > _fistAheadWas[__i] || __middle.y < _fistMiddleWas[__i].y
                        : __ahead > _fistAheadWas[__i] || (__reach > 0f && __ahead >= __reach * FullStretchShare);
                    if (__comingIn)
                    {
                        // The way it came this frame, and then the first half of the way it is going next frame, if it
                        // keeps going as it is: turning as much again, and moving as far again.
                        Vector3 __wasAt = _fistWasAt[__i];
                        Quaternion __wasTurned = _fistWasTurned[__i];
                        Vector3 __willBeAt = __at + (__at - __wasAt);
                        Quaternion __willBeTurned = __turned * (Quaternion.Inverse(__wasTurned) * __turned);

                        Vector3 __going = __middle - _fistMiddleWas[__i];
                        Sweep(__i, __points, __bone.lossyScale, __wasAt, __wasTurned, __at, __turned, __middle, __going, 1f);
                        Sweep(__i, __points, __bone.lossyScale, __at, __turned, __willBeAt, __willBeTurned, __middle + __going, __going, LookAheadShare);
                        ReachWalls(__points, __bone.lossyScale, __at, __turned, __willBeAt, __willBeTurned);
                    }
                    else
                    {
                        // From right up against someone as big as a robot, its arm bending at them, a fist gets no further
                        // (see CoopAdapter.CoopRobotFighter): where it is held, it has landed on them.
                        Sweep(__i, __points, __bone.lossyScale, __at, __turned, __at, __turned, __middle, Vector3.zero, 1f, true);
                    }

                    // Stopped on a wall by its arm bending there, it comes in no further: it has landed on the wall.
                    HitWallWith(__i);
                }

                _fistWasAt[__i] = __at;
                _fistWasTurned[__i] = __turned;
                _fistMiddleWas[__i] = __middle;
                _fistAheadWas[__i] = __ahead;
                _fistKnown[__i] = true;
            }
        }

        private void MakeFistMemory(int __fists)
        {
            _fistWasAt = new Vector3[__fists];
            _fistWasTurned = new Quaternion[__fists];
            _fistMiddleWas = new Vector3[__fists];
            _fistAheadWas = new float[__fists];
            _fistKnown = new bool[__fists];
            _fistSize = new float[__fists];

            for (int __i = 0; __i < __fists; __i++)
            {
                if (!_animation.TryGetFist(__i, out _, out Vector3[] __points, out Vector3 __centre)) continue;

                float __size = 0f;
                foreach (Vector3 __point in __points) __size = Mathf.Max(__size, (__point - __centre).magnitude);
                _fistSize[__i] = __size;
            }
        }

        /// <summary>
        /// Follows one fist's bone from one place and turn to another, up to <paramref name="__share"/> of the way, in
        /// steps no longer than half the fist, and lands the punch on every robot one of the fist's corners meets on the
        /// way, once each per strike; and on anyone as big as a robot who is not one of these robots (an
        /// <see cref="IRobotSizedTarget"/>) whose body a corner gets into. <paramref name="__middle"/> is about where the
        /// fist is on the way, for telling which robots are anywhere near; <paramref name="__going"/> is how far it goes
        /// in a frame. With <paramref name="__sizedOnly"/>, only those who are not one of these robots.
        /// </summary>
        private void Sweep(int __fist, Vector3[] __points, Vector3 __scale, Vector3 __fromAt, Quaternion __fromTurned,
            Vector3 __toAt, Quaternion __toTurned, Vector3 __middle, Vector3 __going, float __share, bool __sizedOnly = false)
        {
            IReadOnlyList<OctoRobot> __robots = OctoRobot.All;
            float __margin = _robot.Config.punchContactMargin * _robot.Size;

            float __travel = __going.magnitude * __share;
            float __stepLength = Mathf.Max(0.01f, _fistSize[__fist] * Mathf.Abs(__scale.x) * 0.5f);
            int __steps = Mathf.Clamp(Mathf.CeilToInt(__travel / __stepLength), 1, MaxSweepSteps);

            // The way the fist is going, level with the ground, for the way the punch pushes.
            Vector3 __pushing = Vector3.ProjectOnPlane(__going, Vector3.up);

            for (int __r = 0; !__sizedOnly && __r < __robots.Count; __r++)
            {
                OctoRobot __target = __robots[__r];
                if (!CanMeet(__target) || _struck.Contains(__target)) continue;

                // Nowhere near: everything drawn of a robot is within its height of its middle.
                Vector3 __targetMiddle = TargetMiddle(__target);
                float __near = __target.Config.capsuleHeight * __target.Size + __margin + __going.magnitude;
                if ((__middle - __targetMiddle).sqrMagnitude > __near * __near) continue;

                OctoRobotAnimationHandler __body = __target.Animation;
                for (int __s = 1; __s <= __steps; __s++)
                {
                    float __t = __share * __s / __steps;
                    Matrix4x4 __place = Matrix4x4.TRS(
                        Vector3.Lerp(__fromAt, __toAt, __t),
                        Quaternion.Slerp(__fromTurned, __toTurned, __t),
                        __scale);

                    if (!Meets(__body, __place, __points, __margin, out Vector3 __point)) continue;

                    Meet(__target, __point, __pushing);
                    break;
                }
            }

            // Anyone as big as a robot who is not one of these: their body is an upright cylinder on their feet.
            IReadOnlyList<IRobotPilot> __pilots = RobotPilotRegistry.Pilots;
            for (int __p = 0; __p < __pilots.Count; __p++)
            {
                if (!(__pilots[__p] is IRobotSizedTarget __sized) || _struckSized.Contains(__sized) || !__sized.CanBePunched) continue;

                Transform __feet = __pilots[__p].PilotTransform;
                if (__feet == null) continue;

                // Nowhere near: everything of it is within its width and its height of its feet.
                float __near = __sized.BodyRadius + __sized.BodyHeight + __margin + __going.magnitude;
                if ((__middle - __feet.position).sqrMagnitude > __near * __near) continue;

                for (int __s = 1; __s <= __steps; __s++)
                {
                    float __t = __share * __s / __steps;
                    Matrix4x4 __place = Matrix4x4.TRS(
                        Vector3.Lerp(__fromAt, __toAt, __t),
                        Quaternion.Slerp(__fromTurned, __toTurned, __t),
                        __scale);

                    if (!MeetsSized(__sized, __feet.position, __place, __points, __margin, out Vector3 __point)) continue;

                    MeetSized(__sized, __feet, __point, __pushing);
                    break;
                }
            }
        }

        /// <summary>
        /// Whether any corner of the fist, placed by <paramref name="__place"/>, is in or against the body of someone as
        /// big as a robot standing at <paramref name="__feet"/>: no higher than they stand, no further out from their
        /// middle than their body reaches. And where on that body's side, at the corner's height.
        /// </summary>
        private static bool MeetsSized(IRobotSizedTarget __target, Vector3 __feet, Matrix4x4 __place, Vector3[] __points,
            float __margin, out Vector3 __point)
        {
            float __radius = Mathf.Max(0f, __target.BodyRadius);
            float __height = Mathf.Max(0f, __target.BodyHeight);

            for (int __p = 0; __p < __points.Length; __p++)
            {
                Vector3 __corner = __place.MultiplyPoint3x4(__points[__p]);
                float __up = __corner.y - __feet.y;
                if (__up < -__margin || __up > __height + __margin) continue;

                Vector3 __out = Vector3.ProjectOnPlane(__corner - __feet, Vector3.up);
                float __distance = __out.magnitude;
                if (__distance > __radius + __margin) continue;

                __point = __distance > 0.01f ? __feet + __out * (__radius / __distance) : __feet;
                __point.y = Mathf.Clamp(__corner.y, __feet.y, __feet.y + __height);
                return true;
            }

            __point = Vector3.zero;
            return false;
        }

        /// <summary>
        /// A fist has met <paramref name="__target"/>, someone as big as a robot who is not one of these, at
        /// <paramref name="__point"/>. As <see cref="Meet"/> does a robot, it pushes partly the way the fist was going
        /// and partly straight away from this robot, and what follows a punch landing plays: the impact, the hit stop
        /// and the sound. One that is still reeling from the last punch takes nothing, and nothing is shown.
        /// </summary>
        private void MeetSized(IRobotSizedTarget __target, Transform __feet, Vector3 __point, Vector3 __going)
        {
            _struckSized.Add(__target);

            // Arrived: no stepping on into it.
            _lungeUntil = float.NegativeInfinity;

            Vector3 __away = Vector3.ProjectOnPlane(__feet.position - _robot.transform.position, Vector3.up);
            __away = __away.sqrMagnitude > 0.0001f ? __away.normalized : _robot.transform.forward;
            Vector3 __push = __going.sqrMagnitude > 0.0001f ? (__going.normalized + __away).normalized : __away;
            if (__push.sqrMagnitude < 0.0001f) __push = __away;

            if (!__target.ReceiveRobotPunch(new RobotPunchInfo(_robot, __point, __push, KnockbackScale, BlowKind))) return;

            if (_effects != null) _effects.PlayPunchImpact(__point, __push, false);
            RequestLandedHitStop(false);
            if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
            if (_hitSound != null) _hitSound.Raise();
            AnyPunchLanded?.Invoke(_robot, __target, __point);
        }

        /// <summary>Whether any corner of the fist, placed by <paramref name="__place"/>, is in or against the body; and where on its surface.</summary>
        private static bool Meets(OctoRobotAnimationHandler __body, Matrix4x4 __place, Vector3[] __points, float __margin, out Vector3 __point)
        {
            for (int __p = 0; __p < __points.Length; __p++)
            {
                if (__body.TouchesBody(__place.MultiplyPoint3x4(__points[__p]), __margin, out __point)) return true;
            }

            __point = Vector3.zero;
            return false;
        }

        /// <summary>The middle of a robot, halfway up its body.</summary>
        private static Vector3 TargetMiddle(OctoRobot __target)
        {
            Transform __root = __target.transform;
            return __root.position + __root.up * (__target.Config.capsuleHeight * __target.Size * 0.5f);
        }

        /// <summary>
        /// A fist has met <paramref name="__target"/> at <paramref name="__point"/>. It pushes partly the way the fist
        /// was going and partly straight away from this robot, so a hook sends the target sideways and a jab back.
        /// </summary>
        private void Meet(OctoRobot __target, Vector3 __point, Vector3 __going)
        {
            _struck.Add(__target);

            // Arrived: no stepping on into it.
            _lungeUntil = float.NegativeInfinity;

            Vector3 __away = Vector3.ProjectOnPlane(__target.transform.position - _robot.transform.position, Vector3.up);
            __away = __away.sqrMagnitude > 0.0001f ? __away.normalized : _robot.transform.forward;
            Vector3 __push = __going.sqrMagnitude > 0.0001f ? (__going.normalized + __away).normalized : __away;
            if (__push.sqrMagnitude < 0.0001f) __push = __away;

            if (__target.ReceiveRobotPunch(new RobotPunchInfo(_robot, __point, __push, KnockbackScale, BlowKind)))
            {
                bool __finishing = __target.State == RobotState.Dead;
                Landed(__target, __point, __push, __finishing ? RobotImpactKind.Finishing : RobotImpactKind.Landed);
                return;
            }

            // Reached a robot that is still shrugging off the last punch: no damage, but not nothing either. A
            // smaller flash where it reached, and a shorter hit stop, as the robot that was reached has them set.
            if (!__target.IsShruggingOff(_robot) || __target.Config == null) return;

            OctoRobotConfig __targetConfig = __target.Config;
            if (_effects != null) _effects.PlayBlockedImpact(__point, __targetConfig.blockedImpactSize);
            OctoHitStop.Request(__targetConfig.blockedHitStopLength);
            if (_hitSound != null) _hitSound.Raise();
            AnyPunchImpact?.Invoke(new RobotImpact(_robot, __target, __point, __push, RobotImpactKind.Blocked));
        }

        /// <summary>
        /// Everything that follows a punch landing on another robot: the impact, the hit stop (not with
        /// <paramref name="__hitStop"/> off), the sound and the camera.
        /// </summary>
        private void Landed(OctoRobot __target, Vector3 __point, Vector3 __push, RobotImpactKind __kind, bool __hitStop = true)
        {
            bool __finishing = __kind == RobotImpactKind.Finishing;

            if (_effects != null) _effects.PlayPunchImpact(__point, __push, __finishing);
            if (__hitStop) RequestLandedHitStop(__finishing);
            if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
            if (_hitSound != null) _hitSound.Raise();

            AnyPunchLanded?.Invoke(_robot, __target, __point);
            AnyPunchImpact?.Invoke(new RobotImpact(_robot, __target, __point, __push, __kind));
        }

        /// <summary>
        /// The hit stop of a blow of this robot's that landed, on a robot, a pogo or anything else: the finishing blow's own
        /// for the one that destroyed a robot; otherwise a landed punch's, or for a blow of the hammer the hammer's own
        /// (OctoHitStop, in the scene: Hit stop and Hammer blow, Freeze Length).
        /// </summary>
        private void RequestLandedHitStop(bool __finishing)
        {
            if (__finishing) OctoHitStop.Request(HitStopKind.Finishing);
            else OctoHitStop.Request(BlowKind == RobotBlowKind.Weapon ? HitStopKind.Hammer : HitStopKind.Landed);
        }

        /// <summary>
        /// The robot of the other side this punch is helped onto, if any: within reach of the fist or a lunge away, and
        /// no further either side of straight ahead than the aim assist allows, the nearest and most nearly ahead first.
        /// Also how far short of it the fist would fall.
        /// </summary>
        private OctoRobot PickTarget(out float __shortBy)
        {
            __shortBy = 0f;
            OctoRobotConfig __config = _robot.Config;
            float __angle = __config.aimAssistAngle > 0f ? __config.aimAssistAngle : LungeOnlyAngle;
            float __lunge = __config.lungeDistance * _robot.Size;
            float __reach = PunchReach * LungeReachShare;
            if (__reach <= 0f) return null;

            Transform __root = _robot.transform;
            Vector3 __forward = Vector3.ProjectOnPlane(__root.forward, Vector3.up).normalized;

            OctoRobot __best = null;
            float __bestScore = float.PositiveInfinity;
            IReadOnlyList<OctoRobot> __robots = OctoRobot.All;

            for (int __r = 0; __r < __robots.Count; __r++)
            {
                OctoRobot __target = __robots[__r];
                if (!CanMeet(__target)) continue;

                Vector3 __to = Vector3.ProjectOnPlane(__target.transform.position - __root.position, Vector3.up);
                float __distance = __to.magnitude;
                float __short = __distance - __target.Config.capsuleRadius * __target.Size - __reach;
                if (__short > __lunge) continue;

                float __off = __distance > 0.01f ? Vector3.Angle(__forward, __to) : 0f;
                if (__off > __angle) continue;

                float __score = __off / __angle + Mathf.Max(0f, __short) / __reach;
                if (__score >= __bestScore) continue;

                __bestScore = __score;
                __best = __target;
                __shortBy = __short;
            }

            return __best;
        }

        /// <summary>Keeps the robot turning onto the target its punch was helped onto, and stepping in, for as long as each lasts.</summary>
        private void KeepAssisting()
        {
            if (_robot.State != RobotState.Active)
            {
                _assistTarget = null;
                _lungeUntil = float.NegativeInfinity;
                return;
            }

            OctoRobotConfig __config = _robot.Config;

            if (_assistTarget != null)
            {
                if (Time.time >= _assistUntil || !CanMeet(_assistTarget))
                {
                    _assistTarget = null;
                }
                else
                {
                    Vector3 __to = _assistTarget.transform.position - _robot.transform.position;
                    _robot.Motor.SetFacingOverride(__to, __config.aimAssistTurnSharpness);
                }
            }

            if (Time.time < _lungeUntil) _robot.Motor.SetCarry(_lungeVelocity);
        }

        /// <summary>
        /// The fists against someone holding on to a wall high up (see <see cref="IRobotWallClinger"/> and
        /// <see cref="IsHighOnWall"/>), roughly ahead (within <see cref="WallPunchAngle"/>) and near enough for a fist
        /// to get to the wall: the punch lands on the first frame a corner of a fist on its way in reaches the face of
        /// that wall, or a frame early when it is about to in the first half of its way next frame, as on a robot's
        /// body. Once per strike. See <see cref="PunchWall"/> for what it does.
        /// </summary>
        private void ReachWalls(Vector3[] __points, Vector3 __scale, Vector3 __at, Quaternion __turned, Vector3 __willBeAt,
            Quaternion __willBeTurned)
        {
            if (_wallStrikeId == _strikeId) return;

            float __margin = _robot.Config.punchContactMargin * _robot.Size;
            Matrix4x4 __now = Matrix4x4.TRS(__at, __turned, __scale);
            Matrix4x4 __soon = Matrix4x4.TRS(Vector3.Lerp(__at, __willBeAt, LookAheadShare),
                Quaternion.Slerp(__turned, __willBeTurned, LookAheadShare), __scale);

            IReadOnlyList<IRobotPilot> __pilots = RobotPilotRegistry.Pilots;
            for (int __i = 0; __i < __pilots.Count; __i++)
            {
                if (!(__pilots[__i] is IRobotWallClinger __clinger)) continue;
                if (!__clinger.TryGetWall(out Vector3 __normal, out Vector3 __onWall) || !IsHighOnWall(_robot, __onWall)) continue;
                if (!WithinWallReach(__onWall)) continue;

                if (!ReachesWall(__now, __points, __normal, __onWall, __margin, out Vector3 __point) &&
                    !ReachesWall(__soon, __points, __normal, __onWall, __margin, out __point))
                {
                    continue;
                }

                _wallStrikeId = _strikeId;
                PunchWall(__clinger, __normal, __onWall, __point);
                return;
            }
        }

        /// <summary>
        /// A fist in a strike whose arm has been bent back out of a wall this frame, far enough that it is not a graze (see
        /// <see cref="OctoRobotConfig.armsBendAtWalls"/>): the punch lands on the wall, once per strike, as a punch on
        /// something hard does. The flash where the fist meets the wall and a burst of dust and sparks off it, a short hit
        /// stop, the hit sound, a bounce back off the wall, and the camera (Combat tab, Punching page, Hitting a wall). Not
        /// in a strike that has already come down on a wall someone is holding on to, which lands as that.
        /// </summary>
        private void HitWallWith(int __fist)
        {
            if (_fistOnWallStrikeId == _strikeId || _wallStrikeId == _strikeId) return;
            if (!_animation.TryGetFistOnWall(__fist, out CharacterArmGuard.Contact __wall)) return;
            if (__wall.moved < FistOnWallDepth * _robot.Size) return;

            _fistOnWallStrikeId = _strikeId;

            // Arrived: no stepping on into it.
            _lungeUntil = float.NegativeInfinity;

            OctoRobotConfig __config = _robot.Config;
            if (_effects != null) _effects.PlayWallImpact(__wall.point, __wall.normal, __config.wallHitImpactSize);
            OctoHitStop.Request(__config.wallHitStopLength);
            if (_hitSound != null) _hitSound.Raise();

            // Bounced back off it, as far as the fist was held back short of where it was thrown, and no further than the
            // settings' Recoil: from right up against a wall, the arm has room for the next punch.
            float __recoil = Mathf.Min(__wall.moved, __config.wallHitRecoil * _robot.Size);
            Vector3 __away = Vector3.ProjectOnPlane(__wall.normal, Vector3.up);
            if (__recoil > 0f && __config.wallHitRecoilTime > 0f && __away.sqrMagnitude > 0.01f)
            {
                // A shove covers a third of its speed times its time; one off a wall never slams into another.
                _robot.Motor.Shove(__away.normalized * (3f * __recoil / __config.wallHitRecoilTime), __config.wallHitRecoilTime, false);
            }

            AnyFistOnWall?.Invoke(_robot, __wall.point, __wall.normal);
        }

        /// <summary>
        /// The robot's knockback has been stopped by a wall at speed (see <see cref="OctoRobotMotor.ShoveStopped"/>): it has
        /// slammed into it (Combat tab, Getting Hit page, Slammed into a wall). A flash and a burst of dust and grit off the
        /// wall where its back meets it, a short hit stop, the hit sound, its back rocking forward off the wall, a bounce off
        /// it (not as it goes down), and the camera.
        /// </summary>
        private void HandleShoveStopped(Vector3 __outOfWall, float __speed)
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            if (__config == null || !__config.wallSlam || _robot.IsGone) return;

            RobotState __state = _robot.State;
            if (__state != RobotState.Staggered && __state != RobotState.Dead && __state != RobotState.Active) return;

            Vector3 __point = WallPointBehind(__outOfWall);
            if (_effects != null) _effects.PlayWallSlam(__point, __outOfWall, __config.wallSlamImpactSize);
            OctoHitStop.Request(__config.wallSlamStopLength);
            if (_hitSound != null) _hitSound.Raise();
            if (_animation != null) _animation.PlayWallBounce(__outOfWall);

            float __rebound = __config.wallSlamRebound * _robot.Size;
            if (__state != RobotState.Dead && __rebound > 0f && _motor != null)
            {
                // A shove covers a third of its speed times its time; one off a wall never slams into another.
                _motor.Shove(__outOfWall * (3f * __rebound / __config.wallSlamReboundTime), __config.wallSlamReboundTime, false);
            }

            AnyWallSlam?.Invoke(_robot, __point, __outOfWall);
        }

        /// <summary>
        /// Where the robot's back meets the wall whose way out is <paramref name="__outOfWall"/>: straight back from its chest
        /// to the wall's face, through the back of a face as well (the robot building's ring wall faces inward); or, with no
        /// face within reach, a capsule's width behind its chest.
        /// </summary>
        private Vector3 WallPointBehind(Vector3 __outOfWall)
        {
            Transform __root = _robot.transform;
            OctoRobotConfig __config = _robot.Config;
            float __size = _robot.Size;
            Vector3 __chest = _animation != null ? _animation.GetChestPosition(__root) : __root.position + __root.up * (8f * __size);
            Vector3 __point = __chest - __outOfWall * (__config.capsuleRadius * __size);

            UnityEngine.SceneManagement.Scene __scene = gameObject.scene;
            PhysicsScene __physics = __scene.IsValid() ? __scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
            bool __backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            int __count;
            try
            {
                __count = __physics.Raycast(__chest, -__outOfWall, WallHits, __config.capsuleHeight * __size, __config.standOnLayers,
                    QueryTriggerInteraction.Ignore);
            }
            finally
            {
                Physics.queriesHitBackfaces = __backfaces;
            }

            float __nearest = float.MaxValue;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = WallHits[__i];
                if (__hit.distance >= __nearest || !CharacterArmGuard.IsInTheWay(__hit.collider, __root)) continue;

                __nearest = __hit.distance;
                __point = __hit.point;
            }

            return __point;
        }

        /// <summary>
        /// At a punch's hit time: the tip of the fist furthest ahead, the one throwing the punch, kept as
        /// <see cref="SinglePunchTip"/> when it is the right one.
        /// </summary>
        private void RememberPunchTip()
        {
            if (_animation == null || _animation.FistCount == 0) return;

            Transform __root = _robot.transform;
            float __bestAhead = float.NegativeInfinity;
            Vector3 __best = Vector3.zero;

            for (int __i = 0; __i < _animation.FistCount; __i++)
            {
                if (!_animation.TryGetFist(__i, out Transform __bone, out Vector3[] __points, out _)) continue;

                for (int __p = 0; __p < __points.Length; __p++)
                {
                    Vector3 __local = __root.InverseTransformPoint(__bone.TransformPoint(__points[__p]));
                    if (__local.z <= __bestAhead) continue;

                    __bestAhead = __local.z;
                    __best = __local;
                }
            }

            if (float.IsNegativeInfinity(__bestAhead) || __best.x < 0f) return;

            _singlePunchTip = __best / Mathf.Max(0.01f, _robot.Size);
        }

        /// <summary>Roughly ahead, and no further off, level with the ground, than a fist reaches.</summary>
        private bool WithinWallReach(Vector3 __onWall)
        {
            Transform __root = _robot.transform;
            Vector3 __to = Vector3.ProjectOnPlane(__onWall - __root.position, Vector3.up);
            if (__to.magnitude > PunchReach + FistReachPast * _robot.Size) return false;

            return __to.sqrMagnitude < 0.0001f || Vector3.Angle(Vector3.ProjectOnPlane(__root.forward, Vector3.up), __to) <= WallPunchAngle;
        }

        /// <summary>
        /// Whether any corner of the fist, placed by <paramref name="__place"/>, is at or past the face of the wall
        /// through <paramref name="__onWall"/>; and, for the one furthest in, where on that face it is.
        /// </summary>
        private static bool ReachesWall(Matrix4x4 __place, Vector3[] __points, Vector3 __normal, Vector3 __onWall,
            float __margin, out Vector3 __point)
        {
            float __deepest = float.PositiveInfinity;
            __point = Vector3.zero;

            for (int __p = 0; __p < __points.Length; __p++)
            {
                Vector3 __corner = __place.MultiplyPoint3x4(__points[__p]);
                float __out = Vector3.Dot(__corner - __onWall, __normal);
                if (__out >= __deepest) continue;

                __deepest = __out;
                __point = __corner - __normal * __out;
            }

            return __deepest <= __margin;
        }

        /// <summary>
        /// A fist has reached the wall someone is holding on to, at <paramref name="__point"/>. Crushed if they are
        /// within the Kill Radius (Wall Punch, NPC tab) of it, which is at the height of the robot's hand; shaken off
        /// the wall otherwise, wherever they are up or down it, and thrown out from it (Shake Off Speed and Lift).
        /// Either way the fist is seen landing there, with the hit stop, the sound and the camera of a punch.
        /// </summary>
        private void PunchWall(IRobotWallClinger __clinger, Vector3 __normal, Vector3 __onWall, Vector3 __point)
        {
            OctoRobotConfig __config = _robot.Config;
            Vector3 __ahead = Vector3.ProjectOnPlane(_robot.transform.forward, Vector3.up).normalized;
            bool __crushed = (__onWall - __point).magnitude <= __config.wallPunchKillRadius * _robot.Size;

            // Thrown out from the wall, level with the ground; from under a ceiling, back the way the punch came.
            Vector3 __out = Vector3.ProjectOnPlane(__normal, Vector3.up);
            __out = __out.sqrMagnitude > 0.01f ? __out.normalized : -__ahead;
            Vector3 __shakeOff = __out * __config.wallShakeOffSpeed + Vector3.up * __config.wallShakeOffLift;

            if (!__clinger.ReceiveWallPunch(new RobotPunchInfo(_robot, __point, __ahead), __crushed, __shakeOff)) return;

            // Arrived: no stepping on into it.
            _lungeUntil = float.NegativeInfinity;

            if (_effects != null) _effects.PlayPunchImpact(__point, __ahead);
            RequestLandedHitStop(false);
            if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
            if (_hitSound != null) _hitSound.Raise();

            if (__crushed && __clinger is IRobotPunchable __punchable) AnyPunchLanded?.Invoke(_robot, __punchable, __point);
            AnyWallPunch?.Invoke(_robot, __point, __crushed);
        }

        /// <summary>
        /// The punch at its hit time on anyone as big as a robot who is not one of these robots (an
        /// <see cref="IRobotSizedTarget"/>: the Coop Robot), skipping any it has landed on already: for a robot whose
        /// fists cannot be followed, which otherwise punches them where a fist gets into their body (see Sweep). Each
        /// one's body is an upright capsule on its feet, and the punch lands on it if the punch box reaches that capsule
        /// anywhere: on its surface, on the side the fist comes from, at the fist's height. It pushes them straight away
        /// from this robot. True when it landed on any.
        /// </summary>
        private bool LandOnSizedTargets(in RobotPunchBox __box)
        {
            bool __landed = false;
            Vector3 __from = _robot.transform.position;

            IReadOnlyList<IRobotPilot> __pilots = RobotPilotRegistry.Pilots;
            for (int __i = 0; __i < __pilots.Count; __i++)
            {
                if (!(__pilots[__i] is IRobotSizedTarget __target) || _landedOn.Contains(__target)) continue;

                Transform __feet = __pilots[__i].PilotTransform;
                if (__feet == null) continue;

                // The point of its middle line nearest the box, kept a body's width off its feet and the top of its head.
                Vector3 __base = __feet.position;
                float __radius = Mathf.Max(0f, __target.BodyRadius);
                float __height = Mathf.Max(0f, __target.BodyHeight);
                float __low = __base.y + Mathf.Min(__radius, __height * 0.5f);
                float __high = Mathf.Max(__low, __base.y + __height - __radius);
                Vector3 __middle = new Vector3(__base.x, Mathf.Clamp(__box.Centre.y, __low, __high), __base.z);
                if (!__box.Reaches(__middle, __radius)) continue;

                _landedOn.Add(__target);

                Vector3 __push = Vector3.ProjectOnPlane(__base - __from, Vector3.up);
                __push = __push.sqrMagnitude > 0.0001f ? __push.normalized : __box.Push;

                Vector3 __toFist = Vector3.ProjectOnPlane(__box.Fist - __middle, Vector3.up);
                Vector3 __point = __middle + (__toFist.sqrMagnitude > 0.0001f ? __toFist.normalized : -__push) * __radius;
                __point.y = Mathf.Clamp(__box.Fist.y, __base.y, __base.y + __height);

                if (!__target.ReceiveRobotPunch(new RobotPunchInfo(_robot, __point, __push, KnockbackScale, BlowKind))) continue;

                __landed = true;
                if (_effects != null) _effects.PlayPunchImpact(__point, __push, false);
                AnyPunchLanded?.Invoke(_robot, __target, __point);
            }

            return __landed;
        }

        /// <summary>
        /// The dash's bump (the settings' Knock Back, Pilot tab, Dash): whatever a dash knocks back (an
        /// <see cref="IRobotRammable"/>: a robot of the other side, a pogo) in front of the robot, out to its body's farthest
        /// reach (Body Shape) and a little past it, as wide as that either side and as high as it is tall, is knocked back
        /// away from it and along the dash, unhurt, Knock Back times as far as a punch knocks it. Once each a dash; one that
        /// cannot be knocked about just now is tried again while the dash lasts. Nothing at a Knock Back of 0.
        /// <para>
        /// Each one knocked back is told (<see cref="Rammed"/>: its impact), and a frame that knocks any back gets the
        /// settings' Hit Stop (Pilot tab, Dash hit).
        /// </para>
        /// </summary>
        private void Ram()
        {
            OctoRobotConfig __config = _robot.Config;
            if (_motor == null || _robot.State != RobotState.Active || __config.dashKnockback <= 0f) return;

            if (_ramDash != _motor.DashCount)
            {
                _ramDash = _motor.DashCount;
                _rammed.Clear();
            }

            Transform __body = _robot.transform;
            float __size = _robot.Size;
            CharacterBodyHull __shape = __config.bodyShape;
            float __reach = __shape != null && __shape.HasShape
                ? __shape.FarthestReach(__size, __config.bodyGap * __size)
                : __config.capsuleRadius * __size;

            Vector3 __way = _motor.DashWay;
            __way.y = 0f;
            __way = __way.sqrMagnitude > 0.0001f ? __way.normalized : Vector3.ProjectOnPlane(__body.forward, Vector3.up).normalized;
            if (__way.sqrMagnitude < 0.0001f) return;

            float __ahead = __reach + RamReachPast * __size + _motor.PlanarSpeed * Time.deltaTime;
            float __height = __config.capsuleHeight * __size;
            Vector3 __middle = __body.position + Vector3.up * (__height * 0.5f);
            Vector3 __centre = __middle + __way * (__ahead * 0.5f);
            var __half = new Vector3(__reach, __height * 0.5f, __ahead * 0.5f);

            // Triggers are left out, as for the punch box: the crabs' sound triggers are spheres tens of metres across. The
            // landing's room for what it finds: the box is as wide as the body reaches, and takes in more than a fist's.
            int __count = Physics.OverlapBoxNonAlloc(__centre, __half, _landingHits, Quaternion.LookRotation(__way, Vector3.up),
                PunchMask, QueryTriggerInteraction.Ignore);

            bool __knocked = false;
            for (int __i = 0; __i < __count; __i++)
            {
                Collider __hit = _landingHits[__i];
                _landingHits[__i] = null;
                if (__hit == null) continue;

                IRobotRammable __target = __hit.GetComponentInParent<IRobotRammable>();
                if (__target == null || ReferenceEquals(__target, _robot) || _rammed.Contains(__target)) continue;

                // Away from the robot, and along the dash: one met head on goes straight on ahead of it, one caught at the
                // side goes off at a slant.
                Vector3 __away = __hit.bounds.center - __body.position;
                __away.y = 0f;
                Vector3 __push = (__away.sqrMagnitude > 0.0001f ? __away.normalized : __way) + __way;
                __push = __push.sqrMagnitude > 0.0001f ? __push.normalized : __way;

                Vector3 __point = __hit.bounds.ClosestPoint(__middle);
                if (!__target.ReceiveRobotRam(new RobotPunchInfo(_robot, __point, __push, __config.dashKnockback))) continue;

                _rammed.Add(__target);
                __knocked = true;
                Rammed?.Invoke(__target, __point, __push);
            }

            if (__knocked) OctoHitStop.RequestFreeze(__config.dashHitStop);
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>
        /// A punch has started: the swing sounds, and it is helped onto a robot of the other side that is near enough
        /// and roughly ahead. From inside the Animator's update; the turning and the lunge are done from LateUpdate.
        /// </summary>
        private void HandlePunchStarted()
        {
            if (_robot == null || _robot.State != RobotState.Active || _robot.Config == null) return;

            if (_swingSound != null) _swingSound.Raise();

            OctoRobotConfig __config = _robot.Config;
            OctoRobot __target = PickTarget(out float __shortBy);
            if (__target == null) return;

            // Both at the punch's own pace, as the punch they go with: longer and slower in water.
            float __pace = _robot.Motor != null ? _robot.Motor.PunchPace : 1f;

            if (__config.aimAssistAngle > 0f && __config.aimAssistTime > 0f)
            {
                _assistTarget = __target;
                _assistUntil = Time.time + __config.aimAssistTime / __pace;
            }

            // Short of it, but only by as much as a lunge covers: step in, on the ground only.
            if (__shortBy > 0f && __config.lungeDistance > 0f && _robot.Motor != null && _robot.Motor.IsGrounded)
            {
                Vector3 __to = Vector3.ProjectOnPlane(__target.transform.position - _robot.transform.position, Vector3.up).normalized;
                float __time = Mathf.Max(0.01f, __config.lungeTime) / __pace;
                _lungeVelocity = __to * (__shortBy / __time);
                _lungeUntil = Time.time + __time;
            }
        }

        /// <summary>A punch has landed on this robot: the stagger sound, unless it was the one that destroyed it.</summary>
        private void HandlePunched(OctoRobot __robot, RobotPunchInfo __info)
        {
            if (_staggerSound == null || __robot == null || __robot.Config == null) return;
            if (__robot.HitsTaken >= __robot.Config.hitsToKill) return;

            _staggerSound.Raise(__robot.transform.position);
        }

        /// <summary>
        /// A fist has reached the point in its swing where it lands. What is looked for in the punch box: anything a
        /// punch can land on that is not a robot whose punch lands where the fists meet its body (see the class notes),
        /// nor someone holding on to a wall high up, on whom the punch comes down through the wall (see ReachWalls).
        /// Then whatever the robot's own <see cref="IRobotPunchReach"/> components land it on, which the box cannot find
        /// by colliders: the fish in the water, say.
        /// </summary>
        private void HandlePunchHitFrame()
        {
            if (_robot == null || _robot.State != RobotState.Active) return;

            RememberPunchTip();

            OctoRobotConfig __config = _robot.Config;
            Transform __body = _robot.transform;

            // From the robot's middle forward, and from near its feet up to its shoulders, so the punch also
            // reaches something small on the ground in front of it.
            PunchBox(__config, _robot.Size, out Vector3 __size, out float __centreHeight);

            // And never short of the fist. The box is a setting, the fist is where the animation has it: on a
            // robot grown past its built size the fist came down about 6 m beyond the box, on something that was
            // drawn struck and took no hit.
            Vector3 __fist = _animation != null ? _animation.GetLeadingFistPosition(__body) : Vector3.zero;
            if (_animation != null)
            {
                float __fistReach = Vector3.Dot(__fist - __body.position, __body.forward) + FistReachPast * _robot.Size;
                __size.z = Mathf.Max(__size.z, __fistReach);

                // And never lower than the hammer's head (see OctoRobotHammer): a swing that brings it up high lands up
                // there, on a pogo coming down from the air, say.
                if (_animation.HasWeapon) RaiseToWeaponHead(__body, ref __size, ref __centreHeight);
            }

            Vector3 __centre = __body.position + __body.up * __centreHeight + __body.forward * (__size.z * 0.5f);
            if (_animation == null) __fist = __centre;

            // Triggers are left out: the crabs' sound triggers are spheres tens of metres across.
            int __count = Physics.OverlapBoxNonAlloc(__centre, __size * 0.5f, _hits, __body.rotation, PunchMask,
                QueryTriggerInteraction.Ignore);

            // And what it can reach that the box does not find by colliders (the fish in the water, say), asked for
            // afresh each punch.
            GetComponents(_punchReaches);
            var __box = new RobotPunchBox(_robot, __centre, __size * 0.5f, __body.rotation, __fist, __body.forward);

            bool __landed = false;
            bool __finishing = false;

            // A robot still shrugging off the last punch, which this one reached: shown as blocked if none landed.
            OctoRobot __blockedBy = null;
            Vector3 __blockedAt = Vector3.zero;

            _landedOn.Clear();
            for (int __i = 0; __i < __count; __i++)
            {
                Collider __hit = _hits[__i];
                _hits[__i] = null;
                if (__hit == null) continue;

                IRobotPunchable __target = __hit.GetComponentInParent<IRobotPunchable>();
                if (__target == null || ReferenceEquals(__target, _robot) || _landedOn.Contains(__target)) continue;

                // A robot whose body the fists can meet is punched where they meet it, not here.
                if (__target is OctoRobot __robotTarget && LandsByContact(__robotTarget)) continue;

                // Someone holding on to a wall high up: punched where the fists reach the wall (see ReachWalls).
                if (__target is IRobotWallClinger __clinger && __clinger.TryGetWall(out _, out Vector3 __onWall) &&
                    IsHighOnWall(_robot, __onWall)) continue;

                _landedOn.Add(__target);

                Vector3 __point = __hit.ClosestPoint(__fist);

                Vector3 __push = __hit.bounds.center - __body.position;
                __push.y = 0f;
                __push = __push.sqrMagnitude > 0.0001f ? __push.normalized : __body.forward;

                if (!__target.ReceiveRobotPunch(new RobotPunchInfo(_robot, __point, __push, KnockbackScale, BlowKind)))
                {
                    if (__blockedBy == null && __target is OctoRobot __shrugging && __shrugging.IsShruggingOff(_robot))
                    {
                        __blockedBy = __shrugging;
                        __blockedAt = __point;
                    }

                    continue;
                }

                __landed = true;
                if (__target is OctoRobot __robotHit)
                {
                    bool __destroyed = __robotHit.State == RobotState.Dead;
                    __finishing |= __destroyed;
                    AnyPunchImpact?.Invoke(new RobotImpact(_robot, __robotHit, __point, __push,
                        __destroyed ? RobotImpactKind.Finishing : RobotImpactKind.Landed));
                }

                if (_effects != null) _effects.PlayPunchImpact(__point, __push, __finishing);
                AnyPunchLanded?.Invoke(_robot, __target, __point);
            }

            // Anyone as big as a robot who is not one of these, by their body, when the fists cannot be followed to them
            // (see Sweep): after the colliders, so none is punched twice by the one swing.
            if (_animation == null || _animation.FistCount == 0)
            {
                if (LandOnSizedTargets(__box)) __landed = true;
            }

            _landedOn.Clear();

            if (_punchReaches.Count > 0)
            {
                for (int __i = 0; __i < _punchReaches.Count; __i++)
                {
                    IRobotPunchReach __reach = _punchReaches[__i];
                    if (__reach == null || (__reach is Behaviour __behaviour && (__behaviour == null || !__behaviour.isActiveAndEnabled))) continue;
                    if (!__reach.LandPunch(__box, out Vector3 __at)) continue;

                    __landed = true;
                    if (_effects != null) _effects.PlayPunchImpact(__at, __body.forward, false);
                }

                _punchReaches.Clear();
            }

            if (__landed)
            {
                RequestLandedHitStop(__finishing);
                if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
                if (_hitSound != null) _hitSound.Raise();
                return;
            }

            // Reached a robot that is still shrugging off the last punch: no damage, but not nothing either. A
            // smaller flash where it reached, and a shorter hit stop, as the robot that was reached has them set.
            if (__blockedBy != null && __blockedBy.Config != null)
            {
                OctoRobotConfig __blockedConfig = __blockedBy.Config;
                if (_effects != null) _effects.PlayBlockedImpact(__blockedAt, __blockedConfig.blockedImpactSize);
                OctoHitStop.Request(__blockedConfig.blockedHitStopLength);
                if (_hitSound != null) _hitSound.Raise();
                AnyPunchImpact?.Invoke(new RobotImpact(_robot, __blockedBy, __blockedAt, __body.forward, RobotImpactKind.Blocked));
            }
        }

        /// <summary>
        /// A stomping foot has come down. Dust where it lands, the shockwave ring out to the bounce radius, and the
        /// stomp's sound, every time. Whatever can be crushed within the kill radius of the middle of the foot is crushed; what is
        /// further off but within the bounce radius is thrown back, away from the foot. Triggers are left out, as
        /// for a punch.
        /// </summary>
        private void HandleStompHitFrame(bool __right)
        {
            if (_robot == null || _animation == null || _robot.State != RobotState.Active || _robot.Config == null) return;

            OctoRobotConfig __config = _robot.Config;
            Vector3 __foot = _animation.GetFootPosition(__right, _robot.transform);
            float __killRadius = __config.stompKillRadius * _robot.Size;
            float __bounceRadius = Mathf.Max(__config.stompBounceRadius, __config.stompKillRadius) * _robot.Size;

            if (_effects != null)
            {
                _effects.PlaySquash(__foot);
                if (__config.showStompWave) _effects.PlayStompWave(__foot, __bounceRadius);
            }

            if (_stompSound != null) _stompSound.Raise();

            int __count = Physics.OverlapSphereNonAlloc(__foot, __bounceRadius, _hits, PunchMask, QueryTriggerInteraction.Ignore);
            bool __crushed = false;
            bool __bounced = false;

            _stompedOn.Clear();
            for (int __i = 0; __i < __count; __i++)
            {
                Collider __hit = _hits[__i];
                _hits[__i] = null;
                if (__hit == null) continue;

                IRobotStompable __target = __hit.GetComponentInParent<IRobotStompable>();
                if (__target == null || _stompedOn.Contains(__target)) continue;

                _stompedOn.Add(__target);

                Vector3 __point = __hit.ClosestPoint(__foot);
                Vector3 __away = __hit.bounds.center - __foot;
                __away.y = 0f;
                __away = __away.sqrMagnitude > 0.0001f ? __away.normalized : _robot.transform.forward;
                var __info = new RobotPunchInfo(_robot, __point, __away);

                if ((__point - __foot).magnitude <= __killRadius)
                {
                    if (__target.ReceiveRobotStomp(__info)) __crushed = true;
                }
                else
                {
                    Vector3 __velocity = __away * __config.stompBounceSpeed + Vector3.up * __config.stompBounceLift;
                    if (__target.ReceiveRobotStompBounce(__info, __velocity)) __bounced = true;
                }
            }

            _stompedOn.Clear();
            if (!__crushed && !__bounced) return;

            OctoHitStop.Request();
            if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
        }

        /// <summary>
        /// A dash has been stopped head on (see <see cref="OctoRobotMotor.DashStopped"/>), which may be by something a dash
        /// knocks back that the looks ahead while it lasted had not got to: the motor stops it within its own steps, which
        /// may come between two frames. Looked for once more, now (see <see cref="Ram"/>).
        /// </summary>
        private void HandleDashStopped(Vector3 __out, float __speed)
        {
            if (_robot == null || _robot.Config == null) return;

            Ram();
        }

        /// <summary>
        /// The robot has come down onto ground from a jump or a fall (an NPC robot's leap over pipes, say): whatever can be
        /// crushed within the settings' Landing Kill Radius of its middle, across the ground, on the ground it came down on
        /// (<see cref="LandingKillUpDown"/>), is crushed, as under a stomping foot. Not for a moment's lift over a step, nor
        /// the hop of a stomp, whose foot does the crushing. Nothing with the radius at 0.
        /// <para>
        /// Down from a leap of its own (see <see cref="OctoRobotLeap"/>), whoever is further off than that but within the
        /// settings' leap Bounce Radius is thrown back, away from where it landed, as from a stomping foot (Bounce Speed and
        /// Bounce Lift): the leap misses by a little, and they are knocked flying rather than untouched.
        /// </para>
        /// </summary>
        private void HandleLanded()
        {
            if (_robot == null || _motor == null || _robot.State != RobotState.Active || _robot.Config == null) return;
            if (_motor.LastAirTime < OctoRobotMotor.HardLandingAirTime || (_animation != null && _animation.IsStomping)) return;

            OctoRobotConfig __config = _robot.Config;
            float __size = _robot.Size;
            float __radius = __config.landingKillRadius * __size;
            float __bounceRadius = _motor.LandedFromLaunch ? __config.leapBounceRadius * __size : 0f;
            float __furthest = Mathf.Max(__radius, __bounceRadius);
            if (__furthest <= 0f) return;

            Vector3 __feet = _robot.transform.position;
            Vector3 __reach = new Vector3(__furthest, LandingKillUpDown * __size, __furthest);
            int __count = Physics.OverlapBoxNonAlloc(__feet, __reach, _landingHits, Quaternion.identity, PunchMask, QueryTriggerInteraction.Ignore);
            bool __hitSomeone = false;

            // Those it crushes first, by whichever part of them is within the radius; then, of the rest, those it throws back.
            _stompedOn.Clear();
            for (int __pass = 0; __pass < 2; __pass++)
            {
                bool __crushing = __pass == 0;
                float __within = __crushing ? __radius : __bounceRadius;
                if (__within <= 0f) continue;

                for (int __i = 0; __i < __count; __i++)
                {
                    Collider __hit = _landingHits[__i];
                    if (__hit == null) continue;

                    IRobotStompable __target = __hit.GetComponentInParent<IRobotStompable>();
                    if (__target == null || _stompedOn.Contains(__target)) continue;

                    // The box's corners reach past the radius: only someone within it across the ground.
                    Vector3 __point = __hit.ClosestPoint(__feet);
                    Vector3 __away = __point - __feet;
                    __away.y = 0f;
                    if (__away.magnitude > __within) continue;

                    _stompedOn.Add(__target);
                    __away = __away.sqrMagnitude > 0.0001f ? __away.normalized : _robot.transform.forward;
                    var __info = new RobotPunchInfo(_robot, __point, __away);

                    if (!__crushing)
                    {
                        if (__target.ReceiveRobotStompBounce(__info, __away * __config.stompBounceSpeed + Vector3.up * __config.stompBounceLift)) __hitSomeone = true;
                        continue;
                    }

                    if (!__target.ReceiveRobotStomp(__info)) continue;

                    __hitSomeone = true;
                    if (_effects != null) _effects.PlaySquash(__point);
                }
            }

            for (int __i = 0; __i < __count; __i++) _landingHits[__i] = null;

            _stompedOn.Clear();
            if (!__hitSomeone) return;

            OctoHitStop.Request();
            if (_punchHitFeedback != null) _punchHitFeedback.PlayFeedbacks();
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        private void OnDrawGizmosSelected()
        {
            OctoRobot __robot = GetComponent<OctoRobot>();
            OctoRobotConfig __config = __robot != null ? __robot.Config : null;
            if (__config == null) return;

            // The space a punch reaches.
            PunchBox(__config, __robot.Size, out Vector3 __size, out float __centreHeight);
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.9f);
            Gizmos.matrix = Matrix4x4.TRS(
                transform.position + transform.up * __centreHeight + transform.forward * (__size.z * 0.5f),
                transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, __size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        #endregion
    }
}
