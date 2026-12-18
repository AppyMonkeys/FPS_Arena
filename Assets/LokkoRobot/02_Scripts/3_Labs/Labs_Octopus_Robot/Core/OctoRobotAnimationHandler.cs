using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Drives the robot's Animator. Sits on the model, beside the Animator, and turns what the robot is doing
    /// into the controller's parameters: how fast it is going, whether it is on the ground, and the one-off
    /// moments (a jump, a stagger, dying, coming back). It also hears the punch states report their hit frames
    /// and passes them on.
    /// <para>
    /// The Animator moves the robot only to turn it on the spot. Every other clip has its root's travel and turn baked
    /// into its pose: the character motor does that moving, and the animation only has to look right on top of it.
    /// </para>
    /// <para>
    /// Turning on the spot (<see cref="OctoRobotConfig.turnInPlace"/>, the NPC robots) is the red robot's turn animations:
    /// Turn Left and Turn Right for a part turn, the Turn Around for a big one, always to the right as it was made. Those
    /// clips keep their root's turn and travel as root motion, which this hands to the motor as the Animator plays them
    /// (see <see cref="TryTurnInPlace"/>): the robot turns as far as its feet step round, stretched or shrunk a little to
    /// end facing just the way it is to, and moves only as far as its steps take it.
    /// </para>
    /// <para>
    /// The Animator plays at the robot's own pace (<see cref="OctoRobotMotor.TimeScale"/>): in water everything the
    /// robot does, from the stomps to the stagger, plays slower with the same clips. The walk plays at a speed of its
    /// own instead, through the controller's LegPace: in step with the ground going by under its feet, on the ground
    /// and in water alike (see <see cref="TargetWalkSpeed"/>). The punch states play at its punch pace
    /// (<see cref="OctoRobotMotor.PunchTimeScale"/>), through the controller's PunchPace.
    /// </para>
    /// <para>
    /// The punches play on the Upper Body layer, over whatever the legs are doing. The single punch also moves the whole
    /// body while the robot stands (<see cref="OctoRobotConfig.wholeBodyPunchUpTo"/>): the hips turn, sway and dip as
    /// animated, and the knees bend to keep the feet planted. That is the Whole Body layer (<see cref="WholeBodyLayerName"/>),
    /// which runs the Upper Body layer's states with the punch's hips and upper body, whose weight is set here from how
    /// fast the legs are going.
    /// </para>
    /// <para>
    /// It also keeps the feet on the ground (<see cref="OctoRobotConfig.keepFeetOnGround"/>): after the Animator has
    /// posed the robot, this object, which carries the whole drawn robot, is raised or lowered so that the lowest
    /// point of the soles is level with the robot's feet, where the character motor stands it on the ground. The
    /// soles are corners of the drawn parts fixed to the foot and toe bones, measured once in the Editor by
    /// Tools > Octopus Robot > Measure Feet, since the meshes cannot be read in a build.
    /// </para>
    /// <para>
    /// It holds the robot's punch shapes too (see <see cref="OctoRobotBodyPart"/>): the space each drawn part fills
    /// and the corners of each fist, measured by Tools > Octopus Robot > Measure Punch Shapes. A punch lands where a
    /// fist meets another robot's drawn part (see OctoRobotCombat).
    /// </para>
    /// <para>
    /// And when a punch lands on the robot, it takes it: its back bends away from the blow and twists with it, for a
    /// moment, on top of whatever the Animator is playing, and the whole drawn robot shakes along the blow while the
    /// hit stop holds the game still (<see cref="OctoRobotConfig.flinchAngle"/>, <see cref="OctoRobotConfig.hitShakeAmount"/>).
    /// </para>
    /// <para>
    /// Last of all, the drawn robot is kept out of the walls, with its punch shapes: its back bends where its upper body
    /// would lean into one (<see cref="OctoRobotConfig.backBendsAtWalls"/>, see <see cref="CharacterLeanGuard"/>); its arms
    /// bend where they meet one, so the hand stays on its face (<see cref="OctoRobotConfig.armsBendAtWalls"/>, see
    /// <see cref="CharacterArmGuard"/>); and the rest of its body, as it is posed this frame, is handed to the motor, which
    /// keeps it out in the air and as the robot goes down (see <see cref="OctoRobotMotor.PoseHull"/>). The shake of a punch
    /// never jolts it towards a wall its body is up against, and a robot slammed into one rocks forward off it
    /// (<see cref="PlayWallBounce"/>).
    /// </para>
    /// </summary>
    [TypeInfoBox("Drives the Animator beside it from what the robot is doing. Nothing to set here: the Animator " +
                 "Controller is built by Tools > Octopus Robot.")]
    [RequireComponent(typeof(Animator))]
    public class OctoRobotAnimationHandler : MonoBehaviour, IRobotPunchFrameReceiver, IRobotStompFrameReceiver
    {
        #region [ ===== Constants ===== ]

        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int GroundedParam = Animator.StringToHash("Grounded");
        private static readonly int JumpParam = Animator.StringToHash("Jump");
        private static readonly int PunchParam = Animator.StringToHash("Punch");
        private static readonly int StaggerParam = Animator.StringToHash("Stagger");
        private static readonly int DeadParam = Animator.StringToHash("Dead");
        private static readonly int RespawnParam = Animator.StringToHash("Respawn");
        private static readonly int AlertParam = Animator.StringToHash("Alert");
        private static readonly int ChargeUpParam = Animator.StringToHash("ChargeUp");
        private static readonly int LegPaceParam = Animator.StringToHash("LegPace");
        private static readonly int StompLeftParam = Animator.StringToHash("StompLeft");
        private static readonly int StompRightParam = Animator.StringToHash("StompRight");
        private static readonly int PunchPaceParam = Animator.StringToHash("PunchPace");
        private static readonly int ChargeReleaseParam = Animator.StringToHash("ChargeRelease");

        private static readonly int LocomotionState = Animator.StringToHash("Locomotion");
        private static readonly int RespawnState = Animator.StringToHash("Respawn");
        private static readonly int EmptyState = Animator.StringToHash("Empty");
        private static readonly int StompLeftState = Animator.StringToHash("StompLeft");
        private static readonly int StompRightState = Animator.StringToHash("StompRight");
        private static readonly int ActionIdleState = Animator.StringToHash("ActionIdle");
        private static readonly int ChargeUpState = Animator.StringToHash("ChargeUp");
        private static readonly int ChargeReleaseState = Animator.StringToHash("ChargeRelease");
        private static readonly int StaggerState = Animator.StringToHash("Stagger");

        private static readonly int TurnLeftParam = Animator.StringToHash("TurnLeft");
        private static readonly int TurnRightParam = Animator.StringToHash("TurnRight");
        private static readonly int TurnAroundParam = Animator.StringToHash("TurnAround");
        private static readonly int TurnPaceParam = Animator.StringToHash("TurnPace");

        /// <summary>
        /// The leap (see <see cref="BeginLeap"/>, and Tools > Octopus Robot > Add Leap): the bool that holds the legs in the
        /// Leap state, the float that state's place in its clip is set by, and the state.
        /// </summary>
        private static readonly int LeapingParam = Animator.StringToHash(LeapingParameterName);
        private static readonly int LeapTimeParam = Animator.StringToHash(LeapTimeParameterName);
        private static readonly int LeapState = Animator.StringToHash(LeapStateName);

        /// <summary>The base layer's fall, which the robot's own jump hands over to when it turns into a long way down (see <see cref="TickJumpLegs"/>).</summary>
        private static readonly int FallState = Animator.StringToHash("Fall");

        public const string LeapingParameterName = "Leaping";
        public const string LeapTimeParameterName = "LeapTime";
        public const string LeapStateName = "Leap";

        /// <summary>How fast a hop's lift (see <see cref="SetHopLift"/>) comes back down once nothing asks for it any more, in metres per second for the robot as built.</summary>
        private const float HopLiftSettleSpeed = 20f;

        /// <summary>
        /// With the settings' Ease Starts And Stops: rolling on at more than this share of its top speed with the stick let
        /// go, it is still walking, coming to a stop, and its legs go on stepping.
        /// </summary>
        private const float CoastingLeastShare = 0.02f;

        private static readonly int TurnLeftState = Animator.StringToHash("TurnLeft");
        private static readonly int TurnRightState = Animator.StringToHash("TurnRight");
        private static readonly int TurnAroundState = Animator.StringToHash("TurnAround");

        /// <summary>
        /// How far round each turn on the spot turns the robot as it was made, in degrees, to its right for more than 0,
        /// measured off the red robot's takes: Red_Robot_Boss_Turn_Left and Red_Robot_Boss_Turn_Right (25 frames, 0.83 s,
        /// a step and a pivot), and Co-op_Robot_TurnAround (52 frames, 1.73 s, a crouch and a pivot to the right, a little
        /// past and back). Tools > Octopus Robot > Add Turns checks the takes against these.
        /// </summary>
        public const float TurnLeftDegrees = -88.5f;
        public const float TurnRightDegrees = 87.5f;
        public const float TurnAroundDegrees = 180f;

        /// <summary>
        /// How long a turn on the spot that has been asked for may wait to start, in seconds, as a stomp: one the Animator
        /// could not start in that time is dropped.
        /// </summary>
        private const float TurnRequestLifetime = 0.3f;

        /// <summary>
        /// The least and the most a turn on the spot is ever stretched by, against how far its animation was made to turn:
        /// wide enough to end facing any way from Turn On The Spot From round, narrow enough that the feet still look
        /// planted as they step round.
        /// </summary>
        private const float MinTurnStretch = 0.35f;
        private const float MaxTurnStretch = 1.8f;

        /// <summary>
        /// While more of a turn's animation than this is still to come, in degrees, its stretch is worked out again every
        /// frame, so that a robot turning to something that moves still ends facing it. The last few degrees, and the Turn
        /// Around's settle back from just past where it ends, are made at the stretch it has by then.
        /// </summary>
        private const float TurnStretchSettle = 10f;

        /// <summary>
        /// How far into the walk the idle-to-walk blend may still be for a turn on the spot to start, 0 standing and 1 the
        /// full jog: a robot that has just stopped turns from a standing pose, not from mid-stride.
        /// </summary>
        private const float TurnFromRunBlend = 0.25f;

        /// <summary>How fast keeping the feet on the ground comes in and goes out, a share per second.</summary>
        private const float FeetOnGroundBlendRate = 5f;

        /// <summary>
        /// Where in the release's clip the shot goes off, in seconds of the clip: the red robot's cannon ball attack
        /// (Red_Robot_Boss_Attack_CannonBall, 14 frames at 30 a second) rears up, thrusts its head cannon down at the
        /// ground and fires on frame 10. The release is started this long (at the robot's pace) before the charge-up
        /// runs out, so the shot goes off as the robot lets go; Tools > Octopus Robot > Add Charge Release checks the
        /// take's length against it.
        /// </summary>
        public const float ChargeReleaseFireSeconds = 10f / 30f;

        /// <summary>
        /// The controller's layer that plays the single punch on the whole body: synced to the Upper Body layer, so it is
        /// always in the same state at the same time, it takes the hips and the upper body from the punch's whole take, not
        /// the one turned at the waist, while the legs stay as the layers below have them and Foot IK keeps the feet
        /// planted (Tools > Octopus Robot > Add Whole Body Punch). Its weight is how much of the punch the whole body takes.
        /// </summary>
        public const string WholeBodyLayerName = "Whole Body";

        /// <summary>
        /// The hammer (see <see cref="OctoRobotHammer"/>, and Tools > Octopus Robot > Add Hammer): the bool that has the
        /// Upper Body layer swing the hammer in place of the punches; the float the Locomotion state goes over on, from the
        /// robot's own idle and walk at 0 to the hammer's at 1; and the layer, under Upper Body, that has both arms hold the
        /// hammer as the hammer's idle does while the robot is off its walk. That layer's weight is how much they hold it so.
        /// </summary>
        public const string HammerParameterName = "Hammer";
        public const string HammerBlendParameterName = "HammerBlend";
        public const string HammerHoldLayerName = "Hammer Hold";
        private static readonly int HammerParam = Animator.StringToHash(HammerParameterName);
        private static readonly int HammerBlendParam = Animator.StringToHash(HammerBlendParameterName);

        /// <summary>
        /// The most the drawn robot is ever raised or lowered to keep its feet on the ground, in metres for the
        /// robot as built: a pose that seems to need more is not one standing on the ground.
        /// </summary>
        private const float MaxFeetShift = 3f;

        /// <summary>
        /// Telling when a foot is put down in a step (see <see cref="FootDown"/>): how high over the robot's feet the lowest
        /// point of a foot's soles has to come for that foot to be up in a step, and how low it has to come back to be put
        /// down, in metres for the robot as built (times its Size). Measured on the red robot's walk (OctoRobot_Walk, as
        /// drawn): each foot goes up 1.4 to 1.6 for its step and comes down to 0 to 0.4; between its steps it swings
        /// forward low, up to 0.8, which is not a step.
        /// </summary>
        private const float FootLiftedHeight = 1f;
        private const float FootDownHeight = 0.4f;

        /// <summary>
        /// How long after a jump the robot is reported as off the ground whatever the motor says. The motor still
        /// counts as grounded for the step it jumps on, and the Animator would take that as the landing.
        /// </summary>
        private const float JumpGroundedBlackout = 0.15f;

        /// <summary>
        /// The robot's own jump, played through the Leap state (see <see cref="BeginJumpLegs"/>): how fast the legs blend
        /// into it, as they did into the Jump state; how long they sink onto the legs after landing while the Animator blends
        /// them back to standing or walking (the Leap state's way out takes 0.2 s); how fast they blend into the Fall state
        /// when the jump turns into a long way down, as from standing; how far below the feet the ground is looked for, in
        /// metres; and how fast the legs' place in the clip may move, in clip seconds per second of the robot's own time, so
        /// that ground changing under the robot from one frame to the next (an edge passed over) moves its legs smoothly.
        /// </summary>
        private const float JumpLegsInSeconds = 0.05f;
        private const float JumpLandSeconds = 0.2f;
        private const float JumpToFallSeconds = 0.15f;
        private const float JumpGroundLook = 5000f;
        private const float JumpClipMostRate = 4f;

        /// <summary>
        /// As the red robots' leap has it (OctoRobotLeap): up into the hang takes no more than this share of the time in the
        /// air, and the legs reach down for the ground over this long at the end of it, and no more than this share of it.
        /// </summary>
        private const float JumpRiseMostShare = 0.3f;
        private const float JumpReachDownSeconds = 0.14f;
        private const float JumpReachMostShare = 0.25f;

        /// <summary>The ground below is looked for with a ball this share of the robot's capsule, so it lands on an edge it is over as it sees it.</summary>
        private const float JumpGroundBallShare = 0.9f;

        /// <summary>
        /// Flown on its jetpack (see <see cref="BeginGlideLegs"/>): how fast the legs blend into the jump's hang from standing
        /// or walking, and where in the hang they are held, as a share of the way from its first moment in the air to its last.
        /// </summary>
        private const float GlideLegsInSeconds = 0.25f;
        private const float GlideHangShare = 0.5f;

        /// <summary>How long a robot left standing takes to settle into its idle before it is frozen there.</summary>
        private const float ParkSettleTime = 0.5f;

        /// <summary>The slowest and the fastest the walk is ever played at, against the clips as made.</summary>
        private const float MinWalkSpeed = 0.05f;
        private const float MaxWalkSpeed = 8f;

        /// <summary>How quickly the walk's speed follows the one it should have, as a rate per second: a start or a stop, not a jolt.</summary>
        private const float WalkSpeedSharpness = 10f;

        /// <summary>
        /// How long a stomp that has been asked for may wait to start, in seconds. One the Animator could not
        /// start in that time (it was in the air, say) is dropped, rather than going off later out of the blue.
        /// </summary>
        private const float StompRequestLifetime = 0.3f;

        /// <summary>
        /// The bones that rattle in a hit shake, and how much of the settings' Hit Shake Rattle each takes: the arms
        /// fully, loose on their joints, and the head a little (the yellow robot's head bone carries its whole body,
        /// which rocks with the rest anyway).
        /// </summary>
        private static readonly HumanBodyBones[] RattleBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.Head,
        };

        private static readonly float[] RattleShares = { 1.5f, 1.5f, 1.2f, 1.2f, 0.3f };

        /// <summary>How many times the back swings past straight on its way back from a punch: a little, once.</summary>
        private const float FlinchSwings = 0.75f;

        /// <summary>How quickly the body leans into a dash and comes back up, in seconds (the smoothing time of a critically damped spring).</summary>
        private const float DashLeanTime = 0.08f;

        /// <summary>How much of the rock forward off a wall (see <see cref="PlayWallBounce"/>) goes into tipping out, at the start.</summary>
        private const float WallBounceRiseShare = 0.15f;

        /// <summary>How much of the bend away from a punch is a twist, at most, for a punch that lands at the side of the body.</summary>
        private const float FlinchTwistShare = 0.6f;

        /// <summary>
        /// The bones the bend away from a punch is spread over, from the hips up, and the share each takes. A bone the
        /// model does not have is left out and the others share its part. The yellow robot's head bone carries its whole
        /// boxy body, so it takes the most.
        /// </summary>
        private static readonly HumanBodyBones[] FlinchBones =
        {
            HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
        };

        private static readonly float[] FlinchShares = { 0.2f, 0.2f, 0.2f, 0.1f, 0.3f };

        /// <summary>
        /// Looking about with the upper body (see <see cref="SetLookAround"/>): the waist bones that turn it like a turret,
        /// the legs staying where they stand, and the share of the turn each takes; and the neck and head, which lead.
        /// </summary>
        private static readonly HumanBodyBones[] LookBodyBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
        private static readonly float[] LookBodyShares = { 0.45f, 0.35f, 0.2f };
        private static readonly HumanBodyBones[] LookHeadBones = { HumanBodyBones.Neck, HumanBodyBones.Head };
        private static readonly float[] LookHeadShares = { 0.4f, 0.6f };

        /// <summary>The share of a look the waist takes, the neck and head making up the rest.</summary>
        private const float LookBodyShare = 0.7f;

        /// <summary>
        /// The bones whose drawn parts are the arms, which bend at a wall (see <see cref="CharacterArmGuard"/>) and are left
        /// out of the body that is kept out of walls as a whole. Fingers count as the hand.
        /// </summary>
        private static readonly HumanBodyBones[] ArmBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        };

        /// <summary>
        /// A drawn part smaller than this share of the biggest, by the ball round it, is left out of the body kept out of
        /// walls as posed: a bolt or a toe tip is inside a bigger part's box anyway, and each box is a query a step.
        /// </summary>
        private const float PoseHullSmallestPart = 0.2f;

        /// <summary>
        /// How far above the feet the body kept out of walls as posed starts, as a share of the robot's height, as the
        /// measured one does (see Tools > Octopus Robot > Measure Body): the floor under it is never in its way.
        /// </summary>
        private const float PoseHullGroundClearance = 0.03f;

        /// <summary>The most the upper body turns at the waist, and the most the head turns on top of that, in degrees.</summary>
        private const float LookBodyMost = 45f;
        private const float LookHeadMost = 30f;

        /// <summary>How long the head takes to come round to a new look, and the body to follow it, in seconds: the head leads.</summary>
        private const float LookHeadTime = 0.15f;
        private const float LookBodyTime = 0.4f;

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField, HideInInspector]
        private OctoRobotSole[] _soles = new OctoRobotSole[0];

        [SerializeField, HideInInspector]
        private OctoRobotBodyPart[] _bodyParts = new OctoRobotBodyPart[0];

        [SerializeField, HideInInspector]
        private OctoRobotFistShape[] _fists = new OctoRobotFistShape[0];

        /// <summary>How far ahead of the robot's middle its fists reach at full stretch, over the model's scale.</summary>
        [SerializeField, HideInInspector]
        private float _fistReach;

        #endregion

        #region [ ===== Private State ===== ]

        private Animator _animator;
        private OctoRobot _robot;
        private OctoRobotMotor _motor;
        private OctoRobotConfig _config;

        private int _upperBodyLayer = -1;
        private int _wholeBodyLayer = -1;
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Run Blend"), ProgressBar(0, 1)]
        private float _speed;

        /// <summary>How much of the single punch the whole body takes: the Whole Body layer's weight. See <see cref="WholeBodyLayerName"/>.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Whole Body Punch"), ProgressBar(0, 1)]
        private float _wholeBody;
        private float _ignoreGroundUntil;

        /// <summary>
        /// How fast the walk is being played, against the clips as made, in real time: the Animator's speed (the robot's
        /// own pace) times the controller's LegPace, which the Locomotion state plays at. See <see cref="TargetWalkSpeed"/>.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Walk Playing At"), SuffixLabel("× as made", true)]
        private float _walkSpeed = 1f;
        private bool _legPaceChecked;
        private bool _hasLegPaceParam;
        private readonly List<AnimatorClipInfo> _clipInfos = new List<AnimatorClipInfo>(4);

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Parked (Held On Its Idle)")]
        private bool _parked;
        private float _freezeAt;
        private bool _subscribed;

        private Transform _leftHand;
        private Transform _rightHand;
        private Transform _chest;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private Transform _leftToes;
        private Transform _rightToes;

        private bool _hasStompParams;

        /// <summary>Whether the punch states have a pace of their own (Tools > Octopus Robot > Add Punch Pace).</summary>
        private bool _hasPunchPaceParam;

        /// <summary>Whether the charge-up ends in a release of its own, the cannon ball attack (Tools > Octopus Robot > Add Charge Release).</summary>
        private bool _hasChargeReleaseParam;

        /// <summary>When a stomp was last asked for; below 0 once it has started, or been dropped.</summary>
        private float _stompRequestedAt = -1f;

        /// <summary>Whether the controller has the turns on the spot (Tools > Octopus Robot > Add Turns).</summary>
        private bool _hasTurnParams;

        // A turn on the spot: when it was asked for (below 0 once it has started, or been dropped); the state that plays
        // it, 0 when there is none; how far that state's animation turns as made, and has turned so far, in degrees; what
        // its turning is multiplied by to end facing the way it is to (see TryTurnInPlace); and that way, flat.
        private float _turnRequestedAt = -1f;
        private int _turnState;
        private float _turnMade;
        private float _turnDone;
        private float _turnStretch = 1f;
        private Vector3 _turnAim;

        /// <summary>Whether the turn under way goes the long way round to its aim: a Turn Around to an aim behind on the left.</summary>
        private bool _turnLongWay;

        /// <summary>For the Inspector: the turn on the spot under way, if any.</summary>
        [ShowInInspector, DisplayAsString, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Turning On The Spot")]
        private string TurnReadout => _turnState == 0
            ? "no"
            : TurnStateName(_turnState) + ": " + Mathf.Abs(_turnDone).ToString("0") + " of its " + Mathf.Abs(_turnMade).ToString("0") +
              " degrees, x" + _turnStretch.ToString("0.00") + (_turnRequestedAt >= 0f ? " (waiting to start)" : "");

        /// <summary>The stomp states' behaviours, this Animator's own copies: where in each the foot lifts and comes down.</summary>
        private OctoRobotStompStateBehaviour[] _stompBehaviours;

        /// <summary>
        /// Whether the controller has the hammer (Tools > Octopus Robot > Add Hammer): its bool, the blend its Locomotion state
        /// goes over to the hammer's idle and walk on, and its Hammer Hold layer.
        /// </summary>
        private bool _hasHammerParam;
        private bool _hasHammerBlendParam;
        private int _hammerHoldLayer = -1;

        // The hammer in its hand (see SetHammer, SetWeapon): whether it holds one, how far it has gone over to carrying it
        // (the hammer's idle and walk, and its arms holding it while off its walk), and the hammer's head as one more
        // striking shape: the bone it moves with (the hand it is held in), the head's corners and middle in that bone's space.
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Holds Hammer")]
        private bool _holdingHammer;
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Carrying Hammer"), ProgressBar(0, 1)]
        private float _hammerHold;
        private Transform _weaponBone;
        private Vector3[] _weaponPoints = new Vector3[0];
        private Vector3 _weaponCentre;

        /// <summary>Whether the controller has the leap (Tools > Octopus Robot > Add Leap), and the Leap state's moments, once looked for.</summary>
        private bool _hasLeapParams;
        private OctoRobotLeapStateBehaviour _leapBehaviour;
        private bool _leapBehaviourLookedFor;

        /// <summary>Whether a leap holds the legs (see <see cref="BeginLeap"/>).</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("In Its Leap")]
        private bool _leaping;

        /// <summary>
        /// Whether the robot's own jump holds the legs in the Leap state (see <see cref="BeginJumpLegs"/>); whether it has
        /// landed; how long since it took off, or since it landed, in its own time; where in the clip the legs are, in
        /// seconds; and how high its feet were as it took off.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("In Its Jump")]
        private bool _jumpLegs;
        private bool _jumpLanded;
        private float _jumpTime;
        private float _jumpClip;
        private float _jumpFromHeight;
        private readonly RaycastHit[] _jumpGroundHits = new RaycastHit[32];

        /// <summary>
        /// Whether its jetpack's glide holds the legs in the jump's hang (see <see cref="BeginGlideLegs"/>), and whether the
        /// motor had it flying on the last frame.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("In Its Glide")]
        private bool _glideLegs;
        private bool _wasFlying;

        /// <summary>
        /// How far the drawn robot is lifted off the ground by a hop (see <see cref="SetHopLift"/>), in metres; the frame it
        /// was last asked for on; and how far it was lifted on the last frame, which is in what the soles then measure.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Hop Lift"), SuffixLabel("m", true)]
        private float _hopLift;
        private int _hopLiftFrame = -1;
        private float _hopLiftApplied;

        // Keeping the feet on the ground: the bone each sole is on, where this object sits under the model as the
        // prefab has it, and how much of the keeping is on and how far the drawn robot is moved, right now.
        private Transform[] _soleBones = new Transform[0];
        private Vector3 _restLocalPosition;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Feet On The Ground"), ProgressBar(0, 1)]
        private float _feetWeight;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Drawn Robot Moved Up By"), SuffixLabel("m", true)]
        private float _feetShift;

        // Telling when a foot is put down in a step (see TrackFootfalls): which foot each sole is on, and for each foot
        // (0 the left, 1 the right) whether it is up in a step, the highest it has been since it went up, and how high it
        // was on the frame before, if that was a frame it was watched on.
        private bool[] _soleOnRight = new bool[0];
        private readonly bool[] _footUp = new bool[2];
        private readonly float[] _footPeak = new float[2];
        private readonly float[] _footLastHeight = new float[2];
        private readonly bool[] _footWatched = new bool[2];

        // The punch shapes: the bone each drawn part and each fist moves with, and where each part's bone was put
        // into its own space on the frame that was last worked out.
        private Transform[] _bodyPartBones = new Transform[0];
        private Matrix4x4[] _bodyPartToBone = new Matrix4x4[0];
        private int _bodyPartFrame = -1;
        private Transform[] _fistBones = new Transform[0];

        /// <summary>The strike the punch states reported this frame, or -1 for none (see <see cref="StrikeId"/>).</summary>
        private int _strikeId = -1;

        // Working space for picking where a punch blasts out of the body (see GetBlastPoints). Never serialized: the
        // Editor's script reload would bring them back empty.
        [NonSerialized] private Vector3[] _blastCandidates = new Vector3[0];
        [NonSerialized] private Vector3[] _blastOut = new Vector3[0];
        [NonSerialized] private float[] _blastSize = new float[0];
        [NonSerialized] private bool[] _blastPicked = new bool[0];

        // Taking a punch: the bend away from it, on game time so the hit stop holds it at its fullest (and at the
        // robot's own pace, slower in water), and the
        // shake, either on real time so it plays through the hit stop, or waiting for the freeze to end and then on
        // game time (OctoRobotConfig.hitShakeAfterHitStop, read as the punch lands). The shake is undone each frame
        // before the drawn robot is placed again.
        private float _flinchTime = float.PositiveInfinity;
        private Vector3 _flinchAxis;
        private float _flinchBend;
        private float _flinchTwist;
        private Transform[] _flinchBones = new Transform[0];
        private float[] _flinchShares = new float[0];

        // Leaning into a dash (see ApplyDashLean), on the flinch's bones: how far forward it leans now, in degrees, and how
        // fast that is changing.
        private float _dashLean;
        private float _dashLeanSpeed;

        // Looking about with the upper body: where it is to look, how far round the head and the body are now and how
        // fast each is coming round, and the bones that turn, with their shares.
        private float _lookTarget;
        private float _lookHead;
        private float _lookBody;
        private float _lookHeadSpeed;
        private float _lookBodySpeed;
        private Transform[] _lookBodyBones = new Transform[0];
        private float[] _lookBodyShares = new float[0];
        private Transform[] _lookHeadBones = new Transform[0];
        private float[] _lookHeadShares = new float[0];
        private float _shakeStartedAt = float.NegativeInfinity;
        private bool _shakeOnGameTime;
        private bool _shakeWaiting;
        private Vector3 _shakeDirection;
        private Vector3 _shakeOffset;

        // The rocking of the whole drawn robot on its feet, taken back out each frame as the offset is, and the bones
        // that rattle. A new start in each wave's step every punch, so no two shakes look the same.
        private bool _shakeRocked;
        private Quaternion _shakeRestLocalRotation = Quaternion.identity;
        private float _shakeSeed;
        private Transform[] _rattleBones = new Transform[0];
        private float[] _rattleShares = new float[0];

        // Keeping the drawn robot out of the walls: its back and its arms, which bend; the rest of its drawn parts, by their
        // number, and the box each is in this frame, which the motor keeps out of walls in the air and as it goes down.
        // Never serialized: made from the punch shapes as the robot wakes.
        [NonSerialized] private CharacterLeanGuard _leanGuard;
        [NonSerialized] private CharacterArmGuard _armGuard;
        [NonSerialized] private CharacterBodyHull _poseHull;
        [NonSerialized] private int[] _bodyCoreParts = new int[0];
        [NonSerialized] private CharacterBodyHull.Slice[] _poseSlices = new CharacterBodyHull.Slice[0];

        // Rocking forward off a wall it has been slammed into (see PlayWallBounce): when it started, on game time, and the
        // line it rocks about, level along the wall.
        private float _wallBounceStartedAt = float.NegativeInfinity;
        private Vector3 _wallBounceAxis;

        /// <summary>For the Inspector: what the back is up against (see <see cref="OctoRobotConfig.backBendsAtWalls"/>).</summary>
        [ShowInInspector, DisplayAsString, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Back At Walls")]
        private string BackReadout => _leanGuard == null || !_leanGuard.HasBack
            ? "no back measured: run Tools > Octopus Robot > Measure Punch Shapes"
            : _config != null && !_config.backBendsAtWalls ? "off" : _leanGuard.Describe();

        /// <summary>For the Inspector: what each arm is up against (see <see cref="OctoRobotConfig.armsBendAtWalls"/>).</summary>
        [ShowInInspector, DisplayAsString, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Arms At Walls")]
        private string ArmsReadout => _armGuard == null || _armGuard.ArmCount == 0
            ? "no arms measured: run Tools > Octopus Robot > Measure Punch Shapes"
            : _config != null && !_config.armsBendAtWalls ? "off" : _armGuard.Describe();

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised on the frame of a punch where a fist lands.</summary>
        public event Action PunchHitFrame;

        /// <summary>Raised on the frame of a stomp where the foot comes down: true for the right foot.</summary>
        public event Action<bool> StompHitFrame;

        /// <summary>
        /// Raised as a foot is put down on the ground in a step, while the robot is up and about on the ground: true for
        /// the right foot, and the middle of that foot's soles, on the ground under it. From LateUpdate, with the robot
        /// posed for the frame. Worked out only while something listens, from the sole points (Tools > Octopus Robot >
        /// Measure Feet): see <see cref="TrackFootfalls"/>.
        /// </summary>
        public event Action<bool, Vector3> FootDown;

        /// <summary>
        /// Raised as the arms start on a punch: the single punch or the looping one entered, or the looping one come
        /// round again. From inside the Animator's update.
        /// </summary>
        public event Action PunchStarted;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>
        /// The frame (<see cref="Time.frameCount"/>) on which the arms last started on a punch: the single
        /// punch, the looping one, or another time round the loop. -1 until the first.
        /// </summary>
        public int LastPunchStartFrame { get; private set; } = -1;

        public Animator Animator => _animator;

        /// <summary>How far the drawn robot is raised this frame to keep its feet on the ground; below 0 lowered.</summary>
        public float FeetShift => _feetShift;

        /// <summary>For the Inspector: the sole points the feet are kept on the ground by.</summary>
        [ShowInInspector, DisplayAsString]
        [LabelText("Sole Points")]
        [PropertyTooltip("Corners of the drawn parts fixed to the foot and toe bones, which keep the feet on the " +
                         "ground. Measured by Tools > Octopus Robot > Measure Feet: run it again after the model is " +
                         "replaced.")]
        private string SolesReadout
        {
            get
            {
                if (_soles == null || _soles.Length == 0) return "none: run Tools > Octopus Robot > Measure Feet";

                int __points = 0;
                for (int __i = 0; __i < _soles.Length; __i++) __points += _soles[__i].points != null ? _soles[__i].points.Length : 0;
                return __points + " on " + _soles.Length + " parts of the feet";
            }
        }

        /// <summary>For the Inspector: the punch shapes the punches land by.</summary>
        [ShowInInspector, DisplayAsString]
        [LabelText("Punch Shapes")]
        [PropertyTooltip("The space each drawn part fills and the corners of each fist, which punches land by. Measured " +
                         "by Tools > Octopus Robot > Measure Punch Shapes: run it again after the model is replaced.")]
        private string PunchShapesReadout
        {
            get
            {
                if (_bodyParts == null || _bodyParts.Length == 0 || _fists == null || _fists.Length == 0)
                {
                    return "none: run Tools > Octopus Robot > Measure Punch Shapes";
                }

                return _bodyParts.Length + " drawn parts, " + _fists.Length + " fists reaching " +
                       _fistReach.ToString("0.##") + " x the model's scale ahead";
            }
        }

        /// <summary>
        /// Whether the robot's punch shapes have been measured, so its punches land where its fists meet another robot's
        /// drawn parts. Without them, they land as they used to: anywhere in the punch box at the hit time.
        /// </summary>
        public bool HasPunchShapes => _bodyPartBones.Length > 0 && _fistBones.Length > 0;

        /// <summary>
        /// The strike a fist is in this frame (see <see cref="IRobotPunchFrameReceiver.OnPunchStriking"/>): a number
        /// that stays the same through one strike, or -1 between strikes. Good from LateUpdate on.
        /// </summary>
        public int StrikeId => _strikeId;

        /// <summary>How far ahead of the robot's middle its fists reach at full stretch, in metres as it stands. 0 if not measured.</summary>
        public float FistReach => _fistReach * transform.lossyScale.y;

        /// <summary>
        /// How many fists it has measured: two, as a rule, the left and then the right; and, while it holds a hammer,
        /// the hammer's head after them, which a blow lands with as a fist does (see <see cref="SetWeapon"/>).
        /// </summary>
        public int FistCount => _fistBones.Length + (_weaponBone != null ? 1 : 0);

        /// <summary>Whether it holds a hammer whose head lands blows (see <see cref="SetWeapon"/>).</summary>
        public bool HasWeapon => _weaponBone != null;

        /// <summary>
        /// Whether the arms are playing a move of their own on the Upper Body layer, settled in it: a punch, a hammer swing.
        /// Not while that layer stands empty, the arms only swinging, hanging or carrying the hammer with whatever the legs
        /// do (walking, jumping, landing); and not while it blends from one thing to the next, when the arms go between two
        /// poses rather than as anything animated (a hammer's head goes fast from carrying it into the wind-up, but that is
        /// no swing). See <see cref="OctoRobotHammerElectricity"/>.
        /// </summary>
        public bool IsUpperBodyActing => _animator != null && _upperBodyLayer >= 0 && _animator.isActiveAndEnabled &&
                                         !_animator.IsInTransition(_upperBodyLayer) &&
                                         _animator.GetCurrentAnimatorStateInfo(_upperBodyLayer).shortNameHash != EmptyState;

        /// <summary>Whether the fist at <paramref name="__index"/> in <see cref="FistCount"/> is the hammer's head.</summary>
        public bool IsWeapon(int __index)
        {
            return _weaponBone != null && __index == _fistBones.Length;
        }

        /// <summary>
        /// How far ahead of the robot's middle the hammer's head reaches, in metres as it stands: the fists' reach and the
        /// hammer's length from the hand on. The fists' reach with no hammer.
        /// </summary>
        public float WeaponReach => _weaponBone != null
            ? FistReach + _weaponCentre.magnitude * Mathf.Abs(_weaponBone.lossyScale.x)
            : FistReach;

        /// <summary>Whether the controller has the stomps (see Tools > Octopus Robot > Add Stomps).</summary>
        public bool CanStomp
        {
            get
            {
                CheckParameters();
                return _hasStompParams;
            }
        }

        /// <summary>
        /// How long after <see cref="PlayChargeRelease"/> its shot goes off, in seconds, at the pace the robot moves at
        /// now (slower in water). 0 when the controller has no release (Tools > Octopus Robot > Add Charge Release):
        /// the charge-up then lets go without one.
        /// </summary>
        public float ChargeReleaseLead
        {
            get
            {
                CheckParameters();
                if (!_hasChargeReleaseParam) return 0f;

                float __pace = _motor != null ? _motor.Pace : 1f;
                return ChargeReleaseFireSeconds / Mathf.Max(0.01f, __pace);
            }
        }

        /// <summary>
        /// True from the moment a stomp is asked for until the robot is back on its feet: while it waits to start,
        /// plays, or blends back out.
        /// </summary>
        public bool IsStomping
        {
            get
            {
                if (_animator == null || !_hasStompParams || !_animator.isActiveAndEnabled) return false;
                if (_stompRequestedAt >= 0f) return true;
                if (IsStompState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash)) return true;
                return _animator.IsInTransition(0) && IsStompState(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
            }
        }

        /// <summary>Whether the controller has the leap (see Tools > Octopus Robot > Add Leap) and its Leap state says where its moments are.</summary>
        public bool CanLeap
        {
            get
            {
                CheckParameters();
                return _hasLeapParams && LeapMoments != null;
            }
        }

        /// <summary>Whether a leap holds the legs: from <see cref="BeginLeap"/> to <see cref="EndLeap"/>.</summary>
        public bool IsLeaping => _leaping;

        /// <summary>
        /// The moments of the leap's clip, off the Leap state (see <see cref="OctoRobotLeapStateBehaviour"/>): where in it the
        /// robot is crouched, leaves the ground, hangs in the air, comes down and is back on its feet. Null with no such state.
        /// </summary>
        public OctoRobotLeapStateBehaviour LeapMoments
        {
            get
            {
                if (!_leapBehaviourLookedFor && _animator != null && _animator.isInitialized)
                {
                    _leapBehaviourLookedFor = true;
                    _leapBehaviour = _animator.GetBehaviour<OctoRobotLeapStateBehaviour>();
                }

                return _leapBehaviour;
            }
        }

        /// <summary>Whether the controller has the turns on the spot (see Tools > Octopus Robot > Add Turns).</summary>
        public bool CanTurnInPlace
        {
            get
            {
                CheckParameters();
                return _hasTurnParams;
            }
        }

        /// <summary>
        /// True from the moment a turn on the spot is asked for until its animation has played: while it waits to start,
        /// blends in and turns. Not once it blends back out at its end, when the robot may set off again.
        /// </summary>
        public bool IsTurningInPlace
        {
            get
            {
                if (_animator == null || !_hasTurnParams || !_animator.isActiveAndEnabled) return false;
                if (_turnRequestedAt >= 0f) return true;
                if (_animator.IsInTransition(0)) return IsTurnState(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
                return IsTurnState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
            }
        }

        /// <summary>
        /// Whether the legs are where a turn on the spot starts from, or on their way there: the idle-to-walk blend or the
        /// stare (ActionIdle). Not while the robot charges up, lets go, stomps, reels, is in the air or dies: it turns as it
        /// goes then. See <see cref="ReadyToTurnInPlace"/> for whether one can start this instant.
        /// </summary>
        public bool LegsCanTurnInPlace
        {
            get
            {
                if (!CanTurnInPlace || !_animator.isActiveAndEnabled) return false;

                int __state = _animator.IsInTransition(0)
                    ? _animator.GetNextAnimatorStateInfo(0).shortNameHash
                    : _animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
                return __state == LocomotionState || __state == ActionIdleState;
            }
        }

        /// <summary>
        /// Whether a turn on the spot can start this instant: the legs stand in the idle-to-walk blend, all but stopped, or
        /// in the stare, on their way into or out of nothing, and the arms are down (no punch on the upper body).
        /// </summary>
        public bool ReadyToTurnInPlace
        {
            get
            {
                if (!LegsCanTurnInPlace || _animator.IsInTransition(0)) return false;
                if (_animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionState && _speed > TurnFromRunBlend) return false;
                if (_upperBodyLayer < 0) return true;

                return !_animator.IsInTransition(_upperBodyLayer) &&
                       _animator.GetCurrentAnimatorStateInfo(_upperBodyLayer).shortNameHash == EmptyState;
            }
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Takes its references from the robot. Called by <see cref="OctoRobot"/> from its Awake, before this
        /// component's own Awake has necessarily run, so nothing here relies on that.
        /// </summary>
        public void Init(OctoRobot __robot, OctoRobotMotor __motor, OctoRobotConfig __config)
        {
            _robot = __robot;
            _motor = __motor;
            _config = __config;

            _animator = GetComponent<Animator>();
            if (_animator == null) return;

            // The motor moves the robot; left on, the clips' own travel would be added on top.
            _animator.applyRootMotion = false;

            _upperBodyLayer = _animator.GetLayerIndex("Upper Body");
            _wholeBodyLayer = _animator.GetLayerIndex(WholeBodyLayerName);
            _hammerHoldLayer = _animator.GetLayerIndex(HammerHoldLayerName);

            if (_animator.isHuman)
            {
                _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
                _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _leftToes = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
                _rightToes = _animator.GetBoneTransform(HumanBodyBones.RightToes);

                int __soleCount = _soles != null ? _soles.Length : 0;
                _soleBones = new Transform[__soleCount];
                _soleOnRight = new bool[__soleCount];
                for (int __i = 0; __i < __soleCount; __i++)
                {
                    _soleBones[__i] = _animator.GetBoneTransform(_soles[__i].bone);
                    _soleOnRight[__i] = _soles[__i].bone.ToString().StartsWith("Right", StringComparison.Ordinal);
                }

                FindPunchShapeBones();
                MakeWallGuards();
                FindFlinchBones();
                FindRattleBones();
                FindBones(LookBodyBones, LookBodyShares, out _lookBodyBones, out _lookBodyShares);
                FindBones(LookHeadBones, LookHeadShares, out _lookHeadBones, out _lookHeadShares);
            }

            _restLocalPosition = transform.localPosition;
            Subscribe();
        }

        /// <summary>
        /// Stands the robot still on its idle pose (true) or lets it animate again (false). Straight away on
        /// <paramref name="__immediate"/>, for a robot that starts the level parked; otherwise after a short blend,
        /// for one whose pilot has just left it mid-stride.
        /// </summary>
        public void SetParked(bool __parked, bool __immediate = false)
        {
            if (_animator == null) return;

            _parked = __parked;

            // Switched off: a destroyed robot's model is hidden, and everything is on its way out when the scene
            // closes. There is nothing to pose, and the Animator logs a warning for every call made to it then.
            if (!_animator.gameObject.activeInHierarchy) return;

            if (!__parked)
            {
                _animator.speed = 1f;
                return;
            }

            _speed = 0f;
            _animator.speed = 1f;
            _animator.SetFloat(SpeedParam, 0f);

            // It settles into its idle at its own pace, not at the speed its walk last had.
            _walkSpeed = 1f;
            if (_hasLegPaceParam) _animator.SetFloat(LegPaceParam, 1f);

            _animator.SetBool(GroundedParam, true);
            _animator.SetBool(PunchParam, false);
            _animator.SetBool(AlertParam, false);
            _animator.SetBool(ChargeUpParam, false);
            ResetChargeRelease();
            DropTurn();
            EndLeap();

            if (__immediate)
            {
                _animator.Play(LocomotionState, 0, 0f);
                if (_upperBodyLayer >= 0) _animator.Play(EmptyState, _upperBodyLayer, 0f);
                _animator.Update(0f);
                _animator.speed = 0f;
                _freezeAt = 0f;

                // Standing on the ground from the first frame, rather than seen sinking onto it.
                if (_config != null && _config.keepFeetOnGround && _soleBones.Length > 0) _feetWeight = 1f;
            }
            else
            {
                _animator.CrossFadeInFixedTime(LocomotionState, 0.25f, 0);
                if (_upperBodyLayer >= 0) _animator.CrossFadeInFixedTime(EmptyState, 0.1f, _upperBodyLayer);
                _freezeAt = Time.time + ParkSettleTime;
            }
        }

        public void SetPunch(bool __punching)
        {
            if (_animator != null) _animator.SetBool(PunchParam, __punching);
        }

        /// <summary>
        /// Whether it holds the hammer (see <see cref="OctoRobotHammer"/>): from then on the punch button swings it, the
        /// two-handed swing once on a tap and again and again held, and it carries it in both hands, standing and walking as
        /// the hammer's idle and walk do and holding it as that idle does while off its walk (gone over to over the settings'
        /// Hammer Raise Time). Kept on through being destroyed and coming back. Nothing on a controller without the hammer
        /// (Tools > Octopus Robot > Add Hammer).
        /// </summary>
        public void SetHammer(bool __holding)
        {
            _holdingHammer = __holding;
            CheckParameters();
            if (_animator != null && _hasHammerParam && _animator.gameObject.activeInHierarchy) _animator.SetBool(HammerParam, __holding);
        }

        /// <summary>
        /// Gives the robot one more striking shape, after its fists: a held hammer's head, which moves with
        /// <paramref name="__bone"/> (the hand that holds it), its corners and middle in that bone's space. Its blows land
        /// as punches do, where the head meets another robot's drawn body (see OctoRobotCombat), and reach as far as it
        /// does. Null to take it away again.
        /// </summary>
        public void SetWeapon(Transform __bone, Vector3[] __points, Vector3 __centre)
        {
            bool __any = __bone != null && __points != null && __points.Length > 0;
            _weaponBone = __any ? __bone : null;
            _weaponPoints = __any ? __points : new Vector3[0];
            _weaponCentre = __any ? __centre : Vector3.zero;
        }

        /// <summary>Drops whatever the arms are doing: for a punch cut short by a stagger or a death.</summary>
        public void CancelUpperBody()
        {
            if (_animator == null || !_animator.gameObject.activeInHierarchy) return;

            _animator.SetBool(PunchParam, false);
            if (_upperBodyLayer >= 0) _animator.CrossFadeInFixedTime(EmptyState, 0.1f, _upperBodyLayer);
        }

        public void PlayStagger()
        {
            if (_animator == null) return;

            CancelUpperBody();
            ResetChargeRelease();
            DropTurn();
            EndLeap();
            _animator.SetTrigger(StaggerParam);
        }

        public void SetDead(bool __dead)
        {
            if (_animator == null) return;

            if (__dead)
            {
                CancelUpperBody();

                // A stagger asked for on the same frame would otherwise go off once the death had played.
                _animator.ResetTrigger(StaggerParam);
                _animator.ResetTrigger(JumpParam);
                DropStompRequest();
                ResetChargeRelease();
                DropTurn();
                EndLeap();
            }

            _animator.SetBool(DeadParam, __dead);
        }

        /// <summary>
        /// Starts the respawn animation. As a rule the Animator is sitting at the end of its death and leaves
        /// it on a trigger. A robot that was gone for a while had its model switched off, and an Animator that
        /// is switched off and on again starts over from its idle. The trigger has no way out of there and
        /// would lie in wait for the next death, so with <paramref name="__modelWasOff"/> the respawn is played
        /// outright instead.
        /// </summary>
        public void TriggerRespawn(bool __modelWasOff = false)
        {
            if (_animator == null) return;

            _speed = 0f;
            _animator.SetFloat(SpeedParam, 0f);
            DropTurn();

            if (__modelWasOff) _animator.Play(RespawnState, 0, 0f);
            else _animator.SetTrigger(RespawnParam);
        }

        /// <summary>The NPC's "noticed something" stance: on while it stands and stares.</summary>
        public void SetAlert(bool __alert)
        {
            if (_animator != null) _animator.SetBool(AlertParam, __alert);
        }

        /// <summary>
        /// The NPC charging up, the red robot's charging loop, as the energy is pulled into its reactor: on from the end
        /// of its stare until it lets go. A release still to come when it goes off plays on (see <see cref="PlayChargeRelease"/>).
        /// </summary>
        public void SetChargingUp(bool __chargingUp)
        {
            if (_animator == null) return;

            // A release left over from a charge-up that was cut short never goes off at the start of the next one.
            if (__chargingUp) ResetChargeRelease();
            _animator.SetBool(ChargeUpParam, __chargingUp);
        }

        /// <summary>
        /// Out of the charging loop into the release, the red robot's cannon ball attack: it rears up, thrusts its head
        /// cannon down at the ground and fires <see cref="ChargeReleaseLead"/> seconds later, then stands. Nothing with
        /// a controller that has no release.
        /// </summary>
        public void PlayChargeRelease()
        {
            CheckParameters();
            if (_animator == null || !_hasChargeReleaseParam) return;

            _animator.SetTrigger(ChargeReleaseParam);
        }

        /// <summary>
        /// Turns the upper body to look <paramref name="__degrees"/> round from the way the robot faces (to its right for
        /// more than 0), its legs staying where they stand: the waist turns like a turret and the neck and head make up the
        /// rest, the head coming round first and the body following. 0 looks straight ahead again. An NPC that has lost
        /// sight of someone looks about this way.
        /// </summary>
        public void SetLookAround(float __degrees)
        {
            _lookTarget = __degrees;
        }

        /// <summary>How far round the upper body has been asked to look (see <see cref="SetLookAround"/>), in degrees.</summary>
        public float LookAroundTarget => _lookTarget;

        /// <summary>
        /// Where the punching fist is: whichever hand is further out in front of the robot at this moment. The
        /// looping punch throws the left and the right in turn. With a hammer in its hand, the hammer's head when that is
        /// further out still.
        /// </summary>
        public Vector3 GetLeadingFistPosition(Transform __robot)
        {
            Vector3 __leading;
            if (_leftHand == null && _rightHand == null) __leading = __robot.position + __robot.forward * 4f + __robot.up * 6f;
            else if (_rightHand == null) __leading = _leftHand.position;
            else if (_leftHand == null) __leading = _rightHand.position;
            else
            {
                float __left = Vector3.Dot(_leftHand.position - __robot.position, __robot.forward);
                float __right = Vector3.Dot(_rightHand.position - __robot.position, __robot.forward);
                __leading = __left >= __right ? _leftHand.position : _rightHand.position;
            }

            // A held hammer's head, where it is further out in front than either hand: the hammer is what lands.
            if (_weaponBone == null) return __leading;

            Vector3 __head = _weaponBone.TransformPoint(_weaponCentre);
            return Vector3.Dot(__head - __robot.position, __robot.forward) > Vector3.Dot(__leading - __robot.position, __robot.forward)
                ? __head
                : __leading;
        }

        /// <summary>The middle of the robot's body, for effects centred on it.</summary>
        public Vector3 GetChestPosition(Transform __robot)
        {
            return _chest != null ? _chest.position : __robot.position + __robot.up * 8f;
        }

        /// <summary>
        /// One of the fists, by its place in <see cref="FistCount"/>: the bone it moves with, its corners and its
        /// middle in that bone's space. False when there is no such fist.
        /// </summary>
        public bool TryGetFist(int __index, out Transform __bone, out Vector3[] __points, out Vector3 __centre)
        {
            __bone = null;
            __points = null;
            __centre = Vector3.zero;

            // The hammer's head, after the fists.
            if (IsWeapon(__index))
            {
                __bone = _weaponBone;
                __points = _weaponPoints;
                __centre = _weaponCentre;
                return __points != null && __points.Length > 0;
            }

            if (__index < 0 || __index >= _fistBones.Length || _fistBones[__index] == null) return false;

            __bone = _fistBones[__index];
            __points = _fists[__index].points;
            __centre = _fists[__index].centre;
            return __points != null && __points.Length > 0;
        }

        /// <summary>
        /// Whether the arm of one of the fists, by its place in <see cref="FistCount"/>, was bent back out of a wall this
        /// frame (see <see cref="OctoRobotConfig.armsBendAtWalls"/>), and where its hand is against it. Good from LateUpdate
        /// on, after this component's own.
        /// </summary>
        public bool TryGetFistOnWall(int __index, out CharacterArmGuard.Contact __contact)
        {
            __contact = default;
            if (_armGuard == null || __index < 0 || __index >= _fistBones.Length) return false;

            return _armGuard.TryGetContact(_fists[__index].bone, out __contact) && __contact.held;
        }

        /// <summary>
        /// Whether the back was bent away from a wall this frame (see <see cref="OctoRobotConfig.backBendsAtWalls"/>), and
        /// where it is against it. Good from LateUpdate on, after this component's own.
        /// </summary>
        public bool TryGetBackOnWall(out CharacterLeanGuard.Contact __contact)
        {
            __contact = _leanGuard != null ? _leanGuard.LastContact : default;
            return __contact.held;
        }

        /// <summary>
        /// The robot has been slammed into a wall whose way out is <paramref name="__outOfWall"/>: its back rocks forward off
        /// it, by the settings' Bounce and back over Bounce Time (Combat tab, Getting Hit page, Slammed into a wall), on top
        /// of whatever it is playing, on game time, so the hit stop holds it.
        /// </summary>
        public void PlayWallBounce(Vector3 __outOfWall)
        {
            Vector3 __up = _robot != null ? _robot.transform.up : Vector3.up;
            Vector3 __axis = Vector3.Cross(__up, Vector3.ProjectOnPlane(__outOfWall, __up));
            if (__axis.sqrMagnitude < 0.000001f) return;

            _wallBounceAxis = __axis.normalized;
            _wallBounceStartedAt = Time.time;
        }

        /// <summary>How many measured drawn parts there are, numbered from 0 for <see cref="TryGetPartBall"/>.</summary>
        public int PartCount => _bodyPartBones.Length;

        /// <summary>The bone a drawn part moves with, by its number. <see cref="HumanBodyBones.LastBone"/> for a number that is not a part.</summary>
        public HumanBodyBones PartBone(int __part)
        {
            return __part >= 0 && __part < _bodyPartBones.Length ? _bodyParts[__part].bone : HumanBodyBones.LastBone;
        }

        /// <summary>
        /// A drawn part, by its number: its shape, in its bone's space, and the bone. False for a number that is not a part,
        /// or one on a bone the model lacks.
        /// </summary>
        public bool TryGetPart(int __part, out OctoRobotBodyPart __shape, out Transform __bone)
        {
            __shape = default;
            __bone = null;
            if (__part < 0 || __part >= _bodyPartBones.Length || _bodyPartBones[__part] == null) return false;

            __shape = _bodyParts[__part];
            __bone = _bodyPartBones[__part];
            return true;
        }

        /// <summary>
        /// How many times the robot has been posed in full, at the end of this component's LateUpdate, once a frame: where
        /// its drawn parts are, taken after this goes up, is where they are drawn this frame.
        /// </summary>
        public int PoseCount { get; private set; }

        /// <summary>
        /// The biggest of the measured drawn parts that move with <paramref name="__bone"/>, by the ball round it, as
        /// its number for <see cref="TryGetPartBall"/> and <see cref="TryGetPartSurface"/>. -1 when the punch shapes
        /// are not measured or no part moves with that bone.
        /// </summary>
        public int FindBiggestPart(HumanBodyBones __bone)
        {
            int __best = -1;
            float __bestRadius = 0f;
            for (int __i = 0; __i < _bodyPartBones.Length; __i++)
            {
                if (_bodyPartBones[__i] == null || _bodyParts[__i].bone != __bone) continue;
                if (__best >= 0 && _bodyParts[__i].radius <= __bestRadius) continue;

                __best = __i;
                __bestRadius = _bodyParts[__i].radius;
            }

            return __best;
        }

        /// <summary>
        /// The ball round a drawn part, by its number: where its middle is right now and how far round it reaches, in
        /// metres as the robot stands. False for a number that is not a part, or one on a bone the model lacks.
        /// </summary>
        public bool TryGetPartBall(int __part, out Vector3 __centre, out float __radius)
        {
            __centre = Vector3.zero;
            __radius = 0f;
            if (__part < 0 || __part >= _bodyPartBones.Length || _bodyPartBones[__part] == null) return false;

            Transform __bone = _bodyPartBones[__part];
            __centre = __bone.TransformPoint(_bodyParts[__part].centre);
            __radius = _bodyParts[__part].radius * __bone.lossyScale.x;
            return true;
        }

        /// <summary>
        /// Where a line from the middle of a drawn part, by its number, going along <paramref name="__direction"/>
        /// (in the world), comes out of the part's drawn shape: a point on its surface right now. False for a number
        /// that is not a part.
        /// </summary>
        public bool TryGetPartSurface(int __part, Vector3 __direction, out Vector3 __point)
        {
            __point = Vector3.zero;
            if (__part < 0 || __part >= _bodyPartBones.Length || _bodyPartBones[__part] == null) return false;

            Transform __bone = _bodyPartBones[__part];
            OctoRobotBodyPart __shape = _bodyParts[__part];
            Vector3 __from = __shape.centre;
            Vector3 __along = __bone.InverseTransformDirection(__direction);
            if (__along.sqrMagnitude < 0.000001f) __along = Vector3.up;
            __along.Normalize();

            // Out through whichever of its 26 sides the line meets first, and never past the ball round it.
            float __reach = __shape.radius;
            for (int __k = 0; __k < OctoRobotHull.AxisCount; __k++)
            {
                Vector3 __axis = OctoRobotHull.Axes[__k];
                float __rate = Vector3.Dot(__axis, __along);
                if (Mathf.Abs(__rate) < 0.0001f) continue;

                float __at = Vector3.Dot(__axis, __from);
                float __side = __rate > 0f ? __shape.highs[__k] : __shape.lows[__k];
                __reach = Mathf.Min(__reach, (__side - __at) / __rate);
            }

            __point = __bone.TransformPoint(__from + __along * Mathf.Max(0f, __reach));
            return true;
        }

        /// <summary>
        /// Places on the back of the robot's drawn body, as a punch that landed at <paramref name="__hit"/> pushing along
        /// <paramref name="__push"/> drives through it, where pieces knocked loose burst out: first the point where the
        /// line of the punch comes out of the body (of the points on the far sides of its bigger parts, the one furthest
        /// on along the punch for how close it is to that line), then up to <paramref name="__count"/> in all, the far-side
        /// points nearest to it. Played on the back, the shards are behind the robot from the start, whatever its size or
        /// however fast it is knocked away; from inside the body they took longer to get out than the knockback lasts.
        /// Each with the way the pieces go: on with the push, fanned out to the side of the body the point is on and a
        /// little up. Nothing without the punch shapes. Only call once the robot is posed for the frame.
        /// </summary>
        public void GetBlastPoints(Vector3 __hit, Vector3 __push, int __count, List<Vector3> __points, List<Vector3> __directions)
        {
            __points.Clear();
            __directions.Clear();
            if (_bodyPartBones.Length == 0 || __count <= 0 || _robot == null) return;

            __push.y = 0f;
            if (__push.sqrMagnitude < 0.0001f) return;
            __push.Normalize();

            Vector3 __middle = GetChestPosition(_robot.transform);

            // Each part's point on its far side from the punch, how big the part is, and which side of the body it is on.
            int __parts = _bodyPartBones.Length;
            if (_blastCandidates.Length < __parts)
            {
                _blastCandidates = new Vector3[__parts];
                _blastOut = new Vector3[__parts];
                _blastSize = new float[__parts];
                _blastPicked = new bool[__parts];
            }

            float __biggest = 0f;
            for (int __i = 0; __i < __parts; __i++)
            {
                _blastSize[__i] = 0f;
                _blastPicked[__i] = false;
                Transform __bone = _bodyPartBones[__i];
                if (__bone == null) continue;

                OctoRobotBodyPart __part = _bodyParts[__i];
                Vector3 __localPush = __bone.InverseTransformDirection(__push).normalized;
                _blastCandidates[__i] = __bone.TransformPoint(SurfaceAlong(__part, __localPush));
                _blastSize[__i] = __part.radius * Mathf.Abs(__bone.lossyScale.x);
                __biggest = Mathf.Max(__biggest, _blastSize[__i]);

                Vector3 __outward = Vector3.ProjectOnPlane(_blastCandidates[__i] - __middle, Vector3.up);
                _blastOut[__i] = __outward.sqrMagnitude > 0.0001f ? __outward.normalized : Vector3.zero;
            }

            // Where the line of the punch comes out of the back: as far on along the punch as the body goes, and near the
            // line through the hit (half as much: an arm held out beside the body is not its back). Small bits (fingers,
            // toes) are left out: the blow is taken by the body.
            float __smallest = __biggest * 0.3f;
            int __first = -1;
            float __firstScore = float.NegativeInfinity;
            for (int __i = 0; __i < __parts; __i++)
            {
                if (_blastSize[__i] < __smallest || _blastSize[__i] <= 0f) continue;

                Vector3 __fromHit = _blastCandidates[__i] - __hit;
                float __behind = Vector3.Dot(__fromHit, __push);
                float __offLine = Vector3.ProjectOnPlane(__fromHit, __push).magnitude;
                float __score = __behind - __offLine * 0.5f;
                if (__score <= __firstScore) continue;

                __firstScore = __score;
                __first = __i;
            }

            if (__first < 0) return;

            _blastPicked[__first] = true;
            __points.Add(_blastCandidates[__first]);
            __directions.Add(BlastDirection(__push, _blastOut[__first]));

            while (__points.Count < __count)
            {
                int __best = -1;
                float __bestScore = float.NegativeInfinity;
                for (int __i = 0; __i < __parts; __i++)
                {
                    if (_blastPicked[__i] || _blastSize[__i] < __smallest || _blastSize[__i] <= 0f) continue;

                    // The nearest to the first: the blow bursts out round where it came through, not out of a foot.
                    float __score = -(_blastCandidates[__i] - _blastCandidates[__first]).sqrMagnitude;
                    if (__score <= __bestScore) continue;

                    __bestScore = __score;
                    __best = __i;
                }

                if (__best < 0) break;

                _blastPicked[__best] = true;
                __points.Add(_blastCandidates[__best]);
                __directions.Add(BlastDirection(__push, _blastOut[__best]));
            }
        }

        /// <summary>
        /// The way pieces knocked loose fly: on with the punch, away behind the robot that took it, and up, so they rise into
        /// sight over it from the puncher's side. Pieces from one side of the body (<paramref name="__outward"/>, flat, from
        /// its middle) fan out to that side, square to the punch; from the middle they go straight.
        /// </summary>
        private static Vector3 BlastDirection(Vector3 __push, Vector3 __outward)
        {
            Vector3 __side = Vector3.ProjectOnPlane(__outward, __push);
            return (__push * 0.8f + __side * 0.5f + Vector3.up * 0.45f).normalized;
        }

        /// <summary>
        /// The point on a part's hull, in its bone's space, straight out from its middle along <paramref name="__direction"/>:
        /// through the side most square to that direction, no further than the ball round the part.
        /// </summary>
        private static Vector3 SurfaceAlong(in OctoRobotBodyPart __part, Vector3 __direction)
        {
            float __reach = __part.radius;
            for (int __k = 0; __k < OctoRobotHull.AxisCount; __k++)
            {
                Vector3 __axis = OctoRobotHull.Axes[__k];
                float __along = Vector3.Dot(__axis, __direction);
                if (Mathf.Abs(__along) < 0.0001f) continue;

                float __side = __along > 0f ? __part.highs[__k] : __part.lows[__k];
                float __t = (__side - Vector3.Dot(__axis, __part.centre)) / __along;
                if (__t >= 0f && __t < __reach) __reach = __t;
            }

            return __part.centre + __direction * __reach;
        }

        /// <summary>
        /// Whether <paramref name="__point"/> is inside one of the robot's drawn parts, or within
        /// <paramref name="__margin"/> metres of one, as the robot is posed right now. If it is, also the nearest point
        /// on the part's surface, which is where the punch is shown to land. Only call once the robot is posed for the
        /// frame, from LateUpdate.
        /// </summary>
        public bool TouchesBody(Vector3 __point, float __margin, out Vector3 __surface)
        {
            __surface = __point;
            if (_bodyPartBones.Length == 0) return false;

            if (_bodyPartFrame != Time.frameCount) PlaceBodyParts();

            bool __touched = false;
            float __best = float.PositiveInfinity;

            for (int __i = 0; __i < _bodyPartBones.Length; __i++)
            {
                Transform __bone = _bodyPartBones[__i];
                if (__bone == null) continue;

                OctoRobotBodyPart __part = _bodyParts[__i];
                Vector3 __local = _bodyPartToBone[__i].MultiplyPoint3x4(__point);

                // In the bone's space, where the model's scale has been taken out: the margin is too.
                float __scale = Mathf.Max(0.0001f, __bone.lossyScale.x);
                float __localMargin = __margin / __scale;
                if ((__local - __part.centre).sqrMagnitude > (__part.radius + __localMargin) * (__part.radius + __localMargin)) continue;

                float __outside = OctoRobotHull.Outside(__part, __local, out Vector3 __wayOut, out float __depth);
                if (__outside > __localMargin || __outside >= __best) continue;

                __best = __outside;
                __touched = true;

                // On the surface: out through the nearest side from inside, back in to it from just outside.
                Vector3 __onSurface = __outside <= 0f ? __local + __wayOut * __depth : __local;
                __surface = __bone.localToWorldMatrix.MultiplyPoint3x4(__onSurface);
            }

            return __touched;
        }

        /// <summary>
        /// Takes the legs into the leap (the controller's Leap state, which plays the jump from its crouch to getting back
        /// up), at the start of it. From then on the state plays nothing by itself: whoever runs the leap says where in its
        /// clip it is every frame (<see cref="SetLeapSeconds"/>), so the crouch lasts as long as the wind-up, the hang as
        /// long as the robot is in the air, and the landing comes as it lands; and lets go with <see cref="EndLeap"/>.
        /// False without the leap in the controller (<see cref="CanLeap"/>).
        /// </summary>
        public bool BeginLeap()
        {
            if (_animator == null || !CanLeap || !_animator.isActiveAndEnabled) return false;

            // The leap takes the Leap state over from a jump of its own that has it (see BeginJumpLegs).
            _jumpLegs = false;
            CancelUpperBody();
            DropStompRequest();
            DropTurn();
            _animator.ResetTrigger(JumpParam);
            _animator.SetFloat(LeapTimeParam, 0f);
            _animator.SetBool(LeapingParam, true);
            _leaping = true;
            return true;
        }

        /// <summary>Where in the leap's clip the legs are this frame, in seconds from its start (see <see cref="BeginLeap"/>).</summary>
        public void SetLeapSeconds(float __seconds)
        {
            OctoRobotLeapStateBehaviour __moments = LeapMoments;
            if (_animator == null || !_leaping || __moments == null) return;

            _animator.SetFloat(LeapTimeParam, Mathf.Clamp01(__seconds / Mathf.Max(0.01f, __moments.ClipLength)));
        }

        /// <summary>
        /// Lets the legs go from the leap: they blend back to standing or walking. Also for a leap cut short, and for the
        /// robot's own jump or its jetpack's glide cut short (a stagger, a death, being parked).
        /// </summary>
        public void EndLeap()
        {
            _glideLegs = false;
            EndJumpLegs();
            if (!_leaping) return;

            _leaping = false;
            if (_animator != null && _hasLeapParams && _animator.gameObject.activeInHierarchy) _animator.SetBool(LeapingParam, false);
        }

        /// <summary>
        /// Lifts the drawn robot <paramref name="__metres"/> off the ground for this frame, its body staying where the motor
        /// has it: the hop of a stomp, which carries an NPC robot over the ground (see OctoRobotNpcBrain). Call it every
        /// frame for as long as the hop lasts; left alone, the lift comes back down by itself.
        /// </summary>
        public void SetHopLift(float __metres)
        {
            _hopLift = Mathf.Max(0f, __metres);
            _hopLiftFrame = Time.frameCount;
        }

        /// <summary>Stomps with the right foot, or the left. Nothing without the stomps in the controller.</summary>
        public void PlayStomp(bool __right)
        {
            if (_animator == null || !CanStomp) return;

            _animator.ResetTrigger(__right ? StompLeftParam : StompRightParam);
            _animator.SetTrigger(__right ? StompRightParam : StompLeftParam);
            _stompRequestedAt = Time.time;
        }

        /// <summary>
        /// How far a stomp that is playing has got: the seconds until the stomping foot comes down, 0 once it is
        /// down, and whether that foot has left the ground yet. False while no stomp is playing, as while one has
        /// only been asked for.
        /// </summary>
        public bool TryGetStompTiming(out float __secondsToFootDown, out bool __footLifted)
        {
            __secondsToFootDown = 0f;
            __footLifted = false;
            if (_animator == null || !_hasStompParams || !_animator.isActiveAndEnabled) return false;

            // Blending in from the legs' other states counts: the stomp is then the next state.
            AnimatorStateInfo __state = _animator.GetCurrentAnimatorStateInfo(0);
            if (!IsStompState(__state.shortNameHash))
            {
                if (!_animator.IsInTransition(0)) return false;

                __state = _animator.GetNextAnimatorStateInfo(0);
                if (!IsStompState(__state.shortNameHash)) return false;
            }

            OctoRobotStompStateBehaviour __behaviour = FindStompBehaviour(__state.shortNameHash == StompRightState);
            float __hitTime = __behaviour != null ? __behaviour.HitTime : OctoRobotStompStateBehaviour.DefaultHitTime;
            float __liftTime = __behaviour != null ? __behaviour.LiftTime : OctoRobotStompStateBehaviour.DefaultLiftTime;

            float __playSpeed = Mathf.Max(0.01f, _animator.speed);
            __secondsToFootDown = Mathf.Max(0f, (__hitTime - __state.normalizedTime) * __state.length / __playSpeed);
            __footLifted = __state.normalizedTime >= __liftTime;
            return true;
        }

        /// <summary>
        /// The middle of a foot, between the ankle and the toes: where a stomp comes down, since the foot comes
        /// back down where it stood beside the robot, wherever the robot has been carried meanwhile. Off to that
        /// side of the robot when the model has no foot bones.
        /// </summary>
        public Vector3 GetFootPosition(bool __right, Transform __robot)
        {
            Transform __foot = __right ? _rightFoot : _leftFoot;
            Transform __toes = __right ? _rightToes : _leftToes;
            if (__foot == null) return __robot.position + __robot.right * ((__right ? 4.8f : -4.8f) * (_robot != null ? _robot.Size : 1f));

            Vector3 __middle = __toes != null ? (__foot.position + __toes.position) * 0.5f : __foot.position;
            __middle.y = __robot.position.y;
            return __middle;
        }

        /// <summary>
        /// Starts a turn on the spot round to face <paramref name="__aim"/>, which is <paramref name="__degrees"/> round from
        /// where the robot faces, to its right for more than 0: Turn Left or Turn Right, or from the settings' Turn Around
        /// From on, the Turn Around. As its animation plays, the turn it makes is handed to the motor (see OnAnimatorMove),
        /// multiplied by how far the robot still has to turn over how far the animation still turns, so that it ends
        /// facing the aim; <see cref="SetTurnAim"/> keeps that up to date. False when no turn can start this instant (see
        /// <see cref="ReadyToTurnInPlace"/>).
        /// <para>
        /// The Turn Around is only ever played as it was made, pivoting to the right, and so goes the long way round to an
        /// aim behind the robot on its left. The robot stands with its left foot back, as the take starts and ends; played
        /// mirrored, it started and ended with the right foot back, and the feet shuffled across a seventh of the hips'
        /// height as it blended in and out.
        /// </para>
        /// </summary>
        public bool TryTurnInPlace(Vector3 __aim, float __degrees)
        {
            if (_config == null || !ReadyToTurnInPlace) return false;

            int __trigger;
            _turnLongWay = false;
            if (Mathf.Abs(__degrees) >= _config.turnAroundFrom)
            {
                _turnState = TurnAroundState;
                _turnMade = TurnAroundDegrees;
                __trigger = TurnAroundParam;
                if (__degrees < 0f)
                {
                    __degrees += 360f;
                    _turnLongWay = true;
                }
            }
            else
            {
                bool __right = __degrees > 0f;
                _turnState = __right ? TurnRightState : TurnLeftState;
                _turnMade = __right ? TurnRightDegrees : TurnLeftDegrees;
                __trigger = __right ? TurnRightParam : TurnLeftParam;
            }

            ResetTurnTriggers();
            _animator.SetTrigger(__trigger);
            _turnRequestedAt = Time.time;
            _turnDone = 0f;
            _turnStretch = Mathf.Clamp(__degrees / _turnMade, MinTurnStretch, MaxTurnStretch);
            SetTurnAim(__aim);
            return true;
        }

        /// <summary>The way a turn on the spot under way is to end up facing: kept up to date while what it turns to moves.</summary>
        public void SetTurnAim(Vector3 __aim)
        {
            __aim.y = 0f;
            if (__aim.sqrMagnitude > 0.0001f) _turnAim = __aim.normalized;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            // A shake left on would be left in the drawn robot's place for good.
            RemoveHitShake();
            _shakeStartedAt = float.NegativeInfinity;
            _shakeWaiting = false;
            _flinchTime = float.PositiveInfinity;
            _strikeId = -1;

            // Nothing drawn, nothing against a wall.
            if (_armGuard != null) _armGuard.Clear();
            if (_leanGuard != null) _leanGuard.Clear();
            _wallBounceStartedAt = float.NegativeInfinity;
            if (_motor != null)
            {
                _motor.IsKnockedAbout = false;
                _motor.IsGoingDown = false;
            }

            // Switched off, the Animator starts over from its idle: a turn under way is over, and so is a leap.
            _turnRequestedAt = -1f;
            _turnState = 0;
            _leaping = false;
            _jumpLegs = false;
            _glideLegs = false;
            _wasFlying = false;
            _hopLift = 0f;

            if (!_subscribed) return;

            _subscribed = false;
            if (_motor != null) _motor.Jumped -= HandleJumped;
            if (_robot != null) _robot.Punched -= HandlePunched;
        }

        private void Update()
        {
            // Ahead of the Animator's update, in which the punch states report the strike they are in, if any.
            _strikeId = -1;

            if (_animator == null || _robot == null || _motor == null || _config == null) return;

            if (_parked)
            {
                // Held on its idle pose once it has had time to blend there, so the climbing colliders, which
                // were shaped to that pose, go on matching what is drawn.
                if (_animator.speed > 0f && Time.time >= _freezeAt) _animator.speed = 0f;
                return;
            }

            // Played at the robot's own pace: everything it does slows together in water, and the punches and stomps,
            // which land on their animation's frames, still land when the fist or the foot does.
            float __pace = _motor.Pace;
            _animator.speed = __pace;

            // No stick, no run: a robot sliding to a stop, or being shoved, stands rather than runs on the spot. Measured
            // against the top speed it has where it is, so wading at its lower top speed through water is the full walk.
            // With Ease Starts And Stops it is still walking while it rolls to a stop with the stick let go (see IsCoasting):
            // its legs step it to a halt. A dash is not a run: its legs go to its idle over the settings' Into The Pose (Pilot
            // tab) and hold it, one pose, the walk standing still (LegPace, below) until the dash is over.
            bool __dashing = _robot.State == RobotState.Active && _motor.IsDashing;
            float __target = 0f;
            float __topSpeed = _motor.TopGroundSpeed;
            if (_robot.State == RobotState.Active && (_motor.HasMoveInput || IsCoasting) && !__dashing && __topSpeed > 0f)
            {
                __target = Mathf.Clamp01(_motor.PlanarSpeed / __topSpeed);
            }

            if (__dashing && _config.dashPoseBlend <= 0f)
            {
                _speed = __target;
            }
            else
            {
                float __rate = __dashing ? __pace / _config.dashPoseBlend : _config.animationSpeedChangeRate * __pace;
                _speed = Mathf.MoveTowards(_speed, __target, __rate * Time.deltaTime);
            }

            _animator.SetFloat(SpeedParam, _speed);
            bool __grounded = Time.time >= _ignoreGroundUntil && _motor.IsGrounded;
            _animator.SetBool(GroundedParam, __grounded);

            // Flown on its jetpack: held in the jump's hang for as long as it is, and its own jump's from there (see
            // BeginGlideLegs and EndGlideLegs).
            bool __flying = _motor.IsFlying && _robot.State == RobotState.Active;
            if (__flying && !_wasFlying) BeginGlideLegs();
            else if (!__flying && _wasFlying) EndGlideLegs();
            _wasFlying = __flying;
            if (_glideLegs) TickGlideLegs();
            __grounded = Time.time >= _ignoreGroundUntil && _motor.IsGrounded;

            // The robot's own jump, for as long as it is really in the air (see BeginJumpLegs).
            if (_jumpLegs) TickJumpLegs(__grounded);

            // The single punch on the whole body while the legs stand: on the ground, in the idle-to-run blend and as good
            // as standing in it. Doing anything else (in the air, a stagger, a stomp), the upper body alone.
            if (_wholeBodyLayer >= 0)
            {
                float __whole = 0f;
                if (_config.wholeBodyPunchUpTo > 0f && _robot.State == RobotState.Active && __grounded &&
                    _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionState)
                {
                    __whole = 1f - Mathf.Clamp01(_speed / _config.wholeBodyPunchUpTo);
                }

                _wholeBody = Mathf.MoveTowards(_wholeBody, __whole, Time.deltaTime / Mathf.Max(0.01f, _config.wholeBodyPunchFade));
                _animator.SetLayerWeight(_wholeBodyLayer, _wholeBody);
            }

            // The walk at a speed of its own, in step with the ground (see TargetWalkSpeed): the Animator already plays
            // everything at the robot's pace, so the Locomotion state is played at the share of that which makes it up. A
            // controller built before the legs were paced has no LegPace, and is left alone.
            CheckParameters();

            if (_hasLegPaceParam)
            {
                // Dashing, the walk stands still, so the pose it blends to is held, not played.
                _walkSpeed = Mathf.Lerp(_walkSpeed, TargetWalkSpeed(__pace), 1f - Mathf.Exp(-WalkSpeedSharpness * Time.deltaTime));
                _animator.SetFloat(LegPaceParam, __dashing ? 0f : _walkSpeed * LocomotionAnimationSpeed() / __pace);
            }

            // The punches at their own pace: the Animator already plays everything at the robot's pace, so the punch
            // states are played at the share of that which makes up their own.
            if (_hasPunchPaceParam) _animator.SetFloat(PunchPaceParam, _motor.PunchPace / __pace);

            // The hammer, while it holds one (see SetHammer): the Upper Body layer swings it in place of the punches, the
            // Locomotion state stands and walks with the hammer's idle and walk, and the Hammer Hold layer has both arms hold
            // it as that idle does while the robot is off its walk (a leap, a fall, a stagger). It goes over to carrying it
            // over the settings' Hammer Raise Time, and off it only while it is destroyed. Set every frame, as anything that
            // starts the Animator afresh (its model hidden and shown again round a death) puts the parameters back as they
            // start.
            if (_hasHammerParam) _animator.SetBool(HammerParam, _holdingHammer);
            float __carried = _holdingHammer && _robot.State != RobotState.Dead ? 1f : 0f;
            _hammerHold = Mathf.MoveTowards(_hammerHold, __carried, Time.deltaTime / Mathf.Max(0.01f, _config.hammerHoldBlend));
            if (_hasHammerBlendParam) _animator.SetFloat(HammerBlendParam, _hammerHold);
            if (_hammerHoldLayer >= 0)
            {
                // On its walk, the hammer's own idle and walk carry it: the layer has the arms only as far as it is off it.
                float __offWalk = _hasHammerBlendParam ? 1f - LocomotionShare() : 1f;
                _animator.SetLayerWeight(_hammerHoldLayer, _hammerHold * __offWalk);
            }

            // A stomp asked for has started, or has waited too long and is dropped.
            if (_stompRequestedAt >= 0f)
            {
                bool __started = IsStompState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash) ||
                                 (_animator.IsInTransition(0) && IsStompState(_animator.GetNextAnimatorStateInfo(0).shortNameHash));
                if (__started) _stompRequestedAt = -1f;
                else if (Time.time - _stompRequestedAt > StompRequestLifetime) DropStompRequest();
            }

            if (_hasTurnParams)
            {
                // The turns at the settings' Turn Speed, and in water at its Turn Speed In Water: the Animator already plays
                // everything at the robot's pace, so the turn states are played at the share of that which makes up theirs.
                _animator.SetFloat(TurnPaceParam, _config.turnInPlaceSpeed * _motor.TurnPace / __pace);
                TickTurnInPlace();
            }
        }

        /// <summary>
        /// The Animator's root motion, which only the turns on the spot have (see <see cref="TryTurnInPlace"/>): the turn it
        /// has made this frame goes to the motor, multiplied by how far the robot still has to turn to face the turn's aim
        /// over how far the animation still turns, so that it ends facing the aim; and the steps' own travel goes to it as
        /// it is, for the robot to be moved exactly that far over the ground. Every other clip has its root's travel and
        /// turn baked into its pose, so they have nothing here.
        /// </summary>
        private void OnAnimatorMove()
        {
            if (_turnState == 0 || _animator == null || _motor == null) return;

            // Blending back out at its end, or broken into, the turn has nothing more to give: the robot may set off.
            if (_animator.IsInTransition(0) && !IsTurnState(_animator.GetNextAnimatorStateInfo(0).shortNameHash)) return;

            Vector3 __turned = _animator.deltaRotation * Vector3.forward;
            float __degrees = Mathf.Atan2(__turned.x, __turned.z) * Mathf.Rad2Deg;

            float __left = _turnMade - _turnDone;
            if (Mathf.Abs(__left) > TurnStretchSettle && _turnAim.sqrMagnitude > 0f)
            {
                // An aim it has turned past, or that has gone round the other way, it turns no further towards: what is
                // left of it is a turn of its own, once this one is over. Going the long way round, an aim still well
                // behind on the other side is that much further on.
                float __toGo = Vector3.SignedAngle(_motor.FacingAfterPendingTurn, _turnAim, Vector3.up);
                if (_turnLongWay && __toGo * __left < 0f && Mathf.Abs(__toGo) > 90f) __toGo += Mathf.Sign(__left) * 360f;
                _turnStretch = __toGo * __left > 0f ? Mathf.Clamp(__toGo / __left, MinTurnStretch, MaxTurnStretch) : 0f;
            }

            _turnDone += __degrees;
            _motor.TurnBy(__degrees * _turnStretch, _animator.deltaPosition);
        }

        private void LateUpdate()
        {
            // After the Animator has posed the robot for this frame. Last frame's shake comes out first, so the feet
            // are measured where the robot really stands, and a foot put down in a step is told of before anything
            // jolts the body; the bend away from a punch goes on the bones the Animator
            // has just posed, and the new shake goes on after it, then the rock forward off a wall it has been slammed
            // into. Then, with the robot posed in full, its back is bent out of the walls, its body is measured for the
            // motor, and its arms, which ride on its back, are bent out of the walls last.
            RemoveHitShake();
            KeepFeetOnGround();
            TrackFootfalls();
            ApplyFlinch();
            ApplyDashLean();
            ApplyLookAround();
            ApplyHitShake();
            ApplyWallBounce();
            GuardBack();
            ShapePoseHull();
            GuardArms();
            PoseCount++;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Listens to the motor. From both OnEnable and <see cref="Init"/>, since either can come first: Init is
        /// called from the robot's Awake, which may run before or after this component is enabled.
        /// </summary>
        private void Subscribe()
        {
            if (_subscribed || _motor == null || !isActiveAndEnabled) return;

            _subscribed = true;
            _motor.Jumped += HandleJumped;
            if (_robot != null) _robot.Punched += HandlePunched;
        }

        /// <summary>Finds the bone each measured drawn part and fist moves with. Parts on a bone the model lacks are left without one.</summary>
        private void FindPunchShapeBones()
        {
            int __parts = _bodyParts != null ? _bodyParts.Length : 0;
            _bodyPartBones = new Transform[__parts];
            _bodyPartToBone = new Matrix4x4[__parts];
            bool __anyPart = false;

            for (int __i = 0; __i < __parts; __i++)
            {
                if (!OctoRobotHull.IsValid(_bodyParts[__i])) continue;

                _bodyPartBones[__i] = _animator.GetBoneTransform(_bodyParts[__i].bone);
                __anyPart |= _bodyPartBones[__i] != null;
            }

            if (!__anyPart)
            {
                _bodyPartBones = new Transform[0];
                _bodyPartToBone = new Matrix4x4[0];
            }

            int __fists = _fists != null ? _fists.Length : 0;
            var __fistBones = new Transform[__fists];
            bool __anyFist = false;
            for (int __i = 0; __i < __fists; __i++)
            {
                __fistBones[__i] = _animator.GetBoneTransform(_fists[__i].bone);
                __anyFist |= __fistBones[__i] != null && _fists[__i].points != null && _fists[__i].points.Length > 0;
            }

            _fistBones = __anyFist ? __fistBones : new Transform[0];
        }

        /// <summary>
        /// What keeps the drawn robot out of walls, from its punch shapes: its back (see <see cref="CharacterLeanGuard"/>), its
        /// arms (see <see cref="CharacterArmGuard"/>), and the rest of its drawn parts but the smallest, whose boxes the motor
        /// keeps out of walls as posed.
        /// </summary>
        private void MakeWallGuards()
        {
            _leanGuard = new CharacterLeanGuard(_animator, _bodyParts);
            _armGuard = new CharacterArmGuard(_animator, _bodyParts);

            float __biggest = 0f;
            for (int __i = 0; __i < _bodyPartBones.Length; __i++)
            {
                if (_bodyPartBones[__i] != null) __biggest = Mathf.Max(__biggest, _bodyParts[__i].radius);
            }

            var __core = new List<int>(_bodyPartBones.Length);
            for (int __i = 0; __i < _bodyPartBones.Length; __i++)
            {
                if (_bodyPartBones[__i] == null || Array.IndexOf(ArmBones, _bodyParts[__i].bone) >= 0) continue;
                if (_bodyParts[__i].radius < __biggest * PoseHullSmallestPart) continue;

                __core.Add(__i);
            }

            _bodyCoreParts = __core.ToArray();
            _poseSlices = new CharacterBodyHull.Slice[_bodyCoreParts.Length];
            _poseHull = new CharacterBodyHull { slices = _poseSlices };
            if (_motor != null) _motor.PoseHull = _bodyCoreParts.Length > 0 ? _poseHull : null;
        }

        /// <summary>
        /// The drawn body but for its arms, as it is posed this frame, its back already bent out of the walls, for the motor
        /// to keep out of walls in the air (see <see cref="OctoRobotConfig.keepBodyOutOfWalls"/>), as the robot goes down,
        /// and while it is knocked about without Keep Body Out Of Walls (see <see cref="OctoRobotConfig.bodyOutOfWallsWhenKnockedBack"/>):
        /// each part's box, as the upright box round it in the robot's own space, for the robot at size 1, from a little above
        /// the feet up, so the floor is never in its way. Also tells the motor whether the robot is being knocked about,
        /// reeling or going down, and whether it is going down.
        /// </summary>
        private void ShapePoseHull()
        {
            if (_motor == null) return;

            bool __wanted = _poseHull != null && _robot != null && _config != null &&
                            (_config.bodyOutOfWallsWhenKnockedBack || _config.keepBodyOutOfWalls) &&
                            !_parked && !_robot.IsGone && _bodyCoreParts.Length > 0;
            _motor.IsKnockedAbout = __wanted && (_robot.State == RobotState.Staggered || _robot.State == RobotState.Dead);
            _motor.IsGoingDown = __wanted && _robot.State == RobotState.Dead;
            if (!__wanted) return;

            Transform __root = _robot.transform;
            float __perMetre = 1f / Mathf.Max(0.01f, _robot.Size);
            float __floor = PoseHullGroundClearance * _config.capsuleHeight;

            for (int __p = 0; __p < _bodyCoreParts.Length; __p++)
            {
                int __i = _bodyCoreParts[__p];
                Transform __bone = _bodyPartBones[__i];
                OctoRobotBodyPart __part = _bodyParts[__i];
                if (__bone == null)
                {
                    _poseSlices[__p] = default;
                    continue;
                }

                // The part's box, by the hull's first three directions, which are the bone's own axes: its eight corners in
                // the robot's space.
                var __low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var __high = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                for (int __c = 0; __c < 8; __c++)
                {
                    var __corner = new Vector3(
                        (__c & 1) == 0 ? __part.lows[0] : __part.highs[0],
                        (__c & 2) == 0 ? __part.lows[1] : __part.highs[1],
                        (__c & 4) == 0 ? __part.lows[2] : __part.highs[2]);
                    Vector3 __local = __root.InverseTransformPoint(__bone.TransformPoint(__corner)) * __perMetre;
                    __low = Vector3.Min(__low, __local);
                    __high = Vector3.Max(__high, __local);
                }

                // A part wholly under the line, a toe tip on the floor, is no box at all: one with no height is left out.
                _poseSlices[__p] = new CharacterBodyHull.Slice
                {
                    bottom = Mathf.Max(__low.y, __floor),
                    top = Mathf.Max(__high.y, __floor),
                    left = -__low.x,
                    right = __high.x,
                    back = -__low.z,
                    front = __high.z,
                };
            }
        }

        /// <summary>
        /// Bends the back out of whatever solid the upper body leans into, as the robot is posed this frame (see
        /// <see cref="OctoRobotConfig.backBendsAtWalls"/>). Not while it is parked, when it stands as its climbing colliders
        /// were made, nor while it is gone, nor as it goes down, when the motor keeps its body out of walls as it falls.
        /// </summary>
        private void GuardBack()
        {
            if (_leanGuard == null || _robot == null || _config == null) return;

            if (!_config.backBendsAtWalls || _parked || _robot.IsGone || _robot.State == RobotState.Dead || _animator == null ||
                !_animator.isActiveAndEnabled)
            {
                _leanGuard.Clear();
                return;
            }

            Transform __root = _robot.transform;
            float __size = _robot.Size;
            _leanGuard.Solve(__root, __root.position, __root.up, _config.standOnLayers, _config.bodyGap * __size, __size);
        }

        /// <summary>
        /// The rock forward off a wall the robot has been slammed into (see <see cref="PlayWallBounce"/>): its back tips away
        /// from the wall at once and comes back over the settings' Bounce Time, a little past upright, on the bones the bend
        /// away from a punch goes on, on top of whatever it is playing.
        /// </summary>
        private void ApplyWallBounce()
        {
            if (_config == null || _flinchBones.Length == 0 || _config.wallSlamBounceAngle <= 0f) return;

            float __length = Mathf.Max(0.01f, _config.wallSlamBounceTime);
            float __share = (Time.time - _wallBounceStartedAt) / __length;
            if (__share < 0f || __share >= 1f) return;

            // Out fast, then back, swinging a little past upright as the flinch does.
            float __rise = Mathf.Clamp01(__share / WallBounceRiseShare);
            float __after = Mathf.Max(0f, (__share - WallBounceRiseShare) / (1f - WallBounceRiseShare));
            float __weight = Mathf.Sin(__rise * Mathf.PI * 0.5f) * Mathf.Cos(__after * Mathf.PI * FlinchSwings) * (1f - __after) * (1f - __after);
            float __degrees = _config.wallSlamBounceAngle * __weight;
            if (Mathf.Abs(__degrees) < 0.01f) return;

            for (int __i = 0; __i < _flinchBones.Length; __i++)
            {
                Transform __bone = _flinchBones[__i];
                if (__bone != null) __bone.rotation = Quaternion.AngleAxis(__degrees * _flinchShares[__i], _wallBounceAxis) * __bone.rotation;
            }
        }

        /// <summary>
        /// Bends the arms out of whatever solid they are in, as the robot is posed this frame (see
        /// <see cref="OctoRobotConfig.armsBendAtWalls"/>). Not while it is parked, when it stands as its climbing colliders
        /// were made, nor while it is gone. With Arms Keep Their Room, the room its arms at ease need beside it goes to its
        /// motor, which keeps it from the next step on (see <see cref="OctoRobotConfig.armsKeepRoom"/>).
        /// </summary>
        private void GuardArms()
        {
            if (_armGuard == null || _robot == null || _config == null)
            {
                if (_motor != null) _motor.ArmRoom = default;
                return;
            }

            if (!_config.armsBendAtWalls || _parked || _robot.IsGone || _animator == null || !_animator.isActiveAndEnabled)
            {
                _armGuard.Clear();
                if (_motor != null) _motor.ArmRoom = default;
                return;
            }

            Transform __root = _robot.transform;
            float __size = _robot.Size;
            float __radius = _config.capsuleRadius * __size;
            float __top = Mathf.Max(__radius, _config.capsuleHeight * __size - __radius);
            // A slope it can stand on is ground it walks up, not a wall its arms are kept in from.
            float __steepestGround = _motor != null && _motor.Motor != null ? _motor.Motor.MaxStableSlopeAngle : 0f;
            // Its elbows bend only as elbows do, where an arm is bent out of a wall.
            _armGuard.Solve(__root, __root.position, __root.up, __radius, __top, _config.standOnLayers, _config.bodyGap * __size, __size,
                _config.armsBendAbove * __size, Time.deltaTime, _config.armLetGoTime, !ArmsAreAtEase(), __steepestGround,
                __hingedElbows: true, __keepRoom: _config.armsKeepRoom);
            if (_motor != null) _motor.ArmRoom = _armGuard.Room;
        }

        /// <summary>
        /// Whether its arms are only swinging or hanging: standing, walking, staring, turning on the spot, with nothing on
        /// the upper body. An arm is then tucked in at the shoulder beside a wall, the whole arm as one, its hand on its
        /// forearm as animated (see <see cref="CharacterArmGuard"/>). Throwing a punch, charging up, reeling, stomping,
        /// leaping or going down, its arms are not tucked and its hands keep the turn they are animated with where an arm is
        /// bent out of a wall, as a fist must to land flat on it.
        /// </summary>
        private bool ArmsAreAtEase()
        {
            if (_robot.State != RobotState.Active) return false;

            if (_upperBodyLayer >= 0 &&
                (_animator.IsInTransition(_upperBodyLayer) || _animator.GetCurrentAnimatorStateInfo(_upperBodyLayer).shortNameHash != EmptyState))
            {
                return false;
            }

            // On its way from one of those to another it is still at ease: a turn on the spot begun, the stare taken up.
            if (!IsAtEaseState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash)) return false;

            return !_animator.IsInTransition(0) || IsAtEaseState(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
        }

        /// <summary>Whether a base layer state is one its arms only swing or hang in (see <see cref="ArmsAreAtEase"/>).</summary>
        private static bool IsAtEaseState(int __shortNameHash)
        {
            return __shortNameHash == LocomotionState || __shortNameHash == ActionIdleState || IsTurnState(__shortNameHash);
        }

        /// <summary>Puts every drawn part's bone into its own space for this frame, once, for <see cref="TouchesBody"/>.</summary>
        private void PlaceBodyParts()
        {
            _bodyPartFrame = Time.frameCount;
            for (int __i = 0; __i < _bodyPartBones.Length; __i++)
            {
                if (_bodyPartBones[__i] != null) _bodyPartToBone[__i] = _bodyPartBones[__i].worldToLocalMatrix;
            }
        }

        /// <summary>The bones the bend away from a punch goes on, and the share of it each takes, out of those the model has.</summary>
        private void FindFlinchBones()
        {
            var __bones = new List<Transform>(FlinchBones.Length);
            var __shares = new List<float>(FlinchBones.Length);
            float __total = 0f;

            for (int __i = 0; __i < FlinchBones.Length; __i++)
            {
                Transform __bone = _animator.GetBoneTransform(FlinchBones[__i]);
                if (__bone == null) continue;

                __bones.Add(__bone);
                __shares.Add(FlinchShares[__i]);
                __total += FlinchShares[__i];
            }

            if (__total > 0f)
            {
                for (int __i = 0; __i < __shares.Count; __i++) __shares[__i] /= __total;
            }

            _flinchBones = __bones.ToArray();
            _flinchShares = __shares.ToArray();
        }

        /// <summary>
        /// Of <paramref name="__wanted"/>, the bones the model has, each with its share of <paramref name="__shares"/>,
        /// the shares of those found scaled up to make the whole between them.
        /// </summary>
        private void FindBones(HumanBodyBones[] __wanted, float[] __shares, out Transform[] __bones, out float[] __found)
        {
            var __boneList = new List<Transform>(__wanted.Length);
            var __shareList = new List<float>(__wanted.Length);
            float __total = 0f;

            for (int __i = 0; __i < __wanted.Length; __i++)
            {
                Transform __bone = _animator.GetBoneTransform(__wanted[__i]);
                if (__bone == null) continue;

                __boneList.Add(__bone);
                __shareList.Add(__shares[__i]);
                __total += __shares[__i];
            }

            if (__total > 0f)
            {
                for (int __i = 0; __i < __shareList.Count; __i++) __shareList[__i] /= __total;
            }

            __bones = __boneList.ToArray();
            __found = __shareList.ToArray();
        }

        /// <summary>
        /// The upper body looking about (see <see cref="SetLookAround"/>), on the bones the Animator has just posed: the
        /// head comes round to the look first and the body follows, the waist taking most of it (at most
        /// <see cref="LookBodyMost"/>) and the neck and head the rest (at most <see cref="LookHeadMost"/> more), each
        /// turning about the robot's up through itself. Back to straight ahead whenever the robot is not up and about.
        /// </summary>
        private void ApplyLookAround()
        {
            float __target = _robot != null && _robot.State == RobotState.Active ? _lookTarget : 0f;
            float __deltaTime = Time.deltaTime;
            _lookHead = Mathf.SmoothDamp(_lookHead, __target, ref _lookHeadSpeed, LookHeadTime, Mathf.Infinity, __deltaTime);
            _lookBody = Mathf.SmoothDamp(_lookBody, __target, ref _lookBodySpeed, LookBodyTime, Mathf.Infinity, __deltaTime);
            if (Mathf.Abs(_lookHead) < 0.01f && Mathf.Abs(_lookBody) < 0.01f) return;

            // The head looks where the look has got to; the body has only got part of the way, and the head makes up the rest.
            float __body = Mathf.Clamp(_lookBody * LookBodyShare, -LookBodyMost, LookBodyMost);
            float __head = Mathf.Clamp(_lookHead - __body, -LookHeadMost, LookHeadMost);
            Vector3 __up = _robot != null ? _robot.transform.up : Vector3.up;

            TurnBones(_lookBodyBones, _lookBodyShares, __body, __up);
            TurnBones(_lookHeadBones, _lookHeadShares, __head, __up);
        }

        /// <summary>Turns each bone its share of <paramref name="__degrees"/> about <paramref name="__up"/>, from the lowest up.</summary>
        private static void TurnBones(Transform[] __bones, float[] __shares, float __degrees, Vector3 __up)
        {
            for (int __i = 0; __i < __bones.Length; __i++)
            {
                Transform __bone = __bones[__i];
                if (__bone != null) __bone.rotation = Quaternion.AngleAxis(__degrees * __shares[__i], __up) * __bone.rotation;
            }
        }

        /// <summary>The bones that rattle in a hit shake, and the share of the rattle each takes, out of those the model has.</summary>
        private void FindRattleBones()
        {
            var __bones = new List<Transform>(RattleBones.Length);
            var __shares = new List<float>(RattleBones.Length);
            for (int __i = 0; __i < RattleBones.Length; __i++)
            {
                Transform __bone = _animator.GetBoneTransform(RattleBones[__i]);
                if (__bone == null) continue;

                __bones.Add(__bone);
                __shares.Add(RattleShares[__i]);
            }

            _rattleBones = __bones.ToArray();
            _rattleShares = __shares.ToArray();
        }

        /// <summary>
        /// The bend away from the last punch, on the bones the Animator has posed this frame: at its fullest the moment
        /// the punch lands, held there through the hit stop (it runs on game time), then back, swinging a little past
        /// straight once, over the settings' Flinch Time, in the robot's own time (slower in water).
        /// </summary>
        private void ApplyFlinch()
        {
            if (_flinchBones.Length == 0 || _config == null) return;

            float __length = Mathf.Max(0.01f, _config.flinchTime);
            float __time = _flinchTime;
            if (__time >= __length) return;

            _flinchTime += Time.deltaTime * (_motor != null ? _motor.Pace : 1f);

            float __share = __time / __length;
            float __weight = Mathf.Cos(__share * Mathf.PI * FlinchSwings) * (1f - __share) * (1f - __share);
            if (Mathf.Abs(__weight) < 0.001f) return;

            Vector3 __up = _robot != null ? _robot.transform.up : Vector3.up;
            for (int __i = 0; __i < _flinchBones.Length; __i++)
            {
                Transform __bone = _flinchBones[__i];
                if (__bone == null) continue;

                float __bend = _flinchBend * _flinchShares[__i] * __weight;
                float __twist = _flinchTwist * _flinchShares[__i] * __weight;
                __bone.rotation = Quaternion.AngleAxis(__twist, __up) * Quaternion.AngleAxis(__bend, _flinchAxis) * __bone.rotation;
            }
        }

        /// <summary>
        /// The lean into a dash (the settings' Lean Forward, Pilot tab), on the bones the Animator has posed this frame: the
        /// back, neck and head bent forward together, by the shares they bend with in a flinch, as far as the dash's burst goes
        /// (<see cref="OctoRobotMotor.DashWeight"/>): quickly in as it sets off, and back up as it eases off. Stands in for a
        /// dash animation, which the robot does not have.
        /// </summary>
        private void ApplyDashLean()
        {
            bool __driven = _config != null && _motor != null && _robot != null && _robot.State == RobotState.Active;
            float __target = __driven ? _config.dashLean * _motor.DashWeight : 0f;
            _dashLean = Mathf.SmoothDamp(_dashLean, __target, ref _dashLeanSpeed, DashLeanTime, Mathf.Infinity, Time.deltaTime);
            if (Mathf.Abs(_dashLean) < 0.01f || _flinchBones.Length == 0 || _robot == null) return;

            Vector3 __right = _robot.transform.right;
            for (int __i = 0; __i < _flinchBones.Length; __i++)
            {
                Transform __bone = _flinchBones[__i];
                if (__bone != null) __bone.rotation = Quaternion.AngleAxis(_dashLean * _flinchShares[__i], __right) * __bone.rotation;
            }
        }

        /// <summary>
        /// The shake after a punch lands, as a heavy machine takes a blow, all dying away over the settings' Hit Shake
        /// Time at their Hit Shake Speed: the drawn robot jolted back along the blow and back and forth about where it
        /// stands, juddering a little to the side and bouncing up out of step with it, so it is not a slide on one line;
        /// the whole body rocking on its feet, back with the blow and side to side (Hit Shake Rattle, in degrees); and
        /// the arms and head rattling on their joints, faster, each out of step with the others, like loose armour.
        /// Either straight away on real time, so it plays out while the hit stop holds everything else still, or once
        /// the hit stop's freeze is over, on game time, as the robot is knocked back (slowed with the rest of the game
        /// in a finishing blow's slow motion). See <see cref="OctoRobotConfig.hitShakeAfterHitStop"/>.
        /// </summary>
        private void ApplyHitShake()
        {
            if (_config == null || _robot == null) return;

            if (_shakeWaiting)
            {
                if (OctoHitStop.IsFrozen) return;

                _shakeWaiting = false;
                _shakeStartedAt = Time.time;
            }

            float __length = Mathf.Max(0.01f, _config.hitShakeTime);
            float __time = (_shakeOnGameTime ? Time.time : Time.unscaledTime) - _shakeStartedAt;
            if (__time < 0f || __time >= __length) return;

            float __fade = (1f - __time / __length) * (1f - __time / __length);
            float __cycle = __time * Mathf.Max(0.1f, _config.hitShakeSpeed) * 2f * Mathf.PI;
            Transform __root = _robot.transform;
            Vector3 __up = __root.up;
            Vector3 __side = Vector3.Cross(__up, _shakeDirection).normalized;
            Vector3 __before = transform.position;

            // Rocked on its feet: back with the blow at once, then to and fro, and side to side out of step.
            float __rock = _config.hitShakeRattle * __fade;
            if (__rock > 0.001f)
            {
                Quaternion __turn = Quaternion.AngleAxis(__rock * Mathf.Cos(__cycle), __side) *
                                    Quaternion.AngleAxis(__rock * 0.5f * Mathf.Sin(__cycle * 1.37f + _shakeSeed), _shakeDirection) *
                                    Quaternion.AngleAxis(__rock * 0.35f * Mathf.Sin(__cycle * 0.83f + _shakeSeed * 2f), __up);
                Vector3 __feet = __root.position;
                _shakeRestLocalRotation = transform.localRotation;
                _shakeRocked = true;
                transform.SetPositionAndRotation(__feet + __turn * (transform.position - __feet), __turn * transform.rotation);
            }

            // Jolted along the blow and to and fro, juddering to the side, bouncing up and never down into the ground.
            float __amount = _config.hitShakeAmount * _robot.Size * __fade;
            Vector3 __jolt = _shakeDirection * (__amount * Mathf.Cos(__cycle)) +
                             __side * (__amount * 0.35f * Mathf.Sin(__cycle * 1.37f + _shakeSeed)) +
                             __up * (__amount * 0.25f * Mathf.Abs(Mathf.Sin(__cycle * 0.5f + _shakeSeed)));

            // Never towards a wall its body is up against: knocked back onto one, it shakes off it, not into it.
            Vector3 __against = _motor != null ? _motor.BodyAgainst : Vector3.zero;
            float __into = -Vector3.Dot(__jolt, __against);
            if (__into > 0f) __jolt += __against * __into;

            transform.position += __jolt;
            _shakeOffset = transform.position - __before;

            // The arms and head rattling, faster, each out of step with the rest. The Animator poses them again next
            // frame, so nothing here is taken back out.
            for (int __i = 0; __i < _rattleBones.Length && __rock > 0.001f; __i++)
            {
                Transform __bone = _rattleBones[__i];
                if (__bone == null) continue;

                float __phase = _shakeSeed * (__i + 1) + __i * 1.9f;
                float __angle = __rock * _rattleShares[__i] * Mathf.Sin(__cycle * (1.6f + 0.23f * __i) + __phase);
                Vector3 __axis = (__i % 3) == 0 ? __side : (__i % 3) == 1 ? _shakeDirection : __up;
                __bone.rotation = Quaternion.AngleAxis(__angle, __axis) * __bone.rotation;
            }
        }

        /// <summary>Takes last frame's shake back out of the drawn robot's place and turn.</summary>
        private void RemoveHitShake()
        {
            if (_shakeRocked)
            {
                transform.localRotation = _shakeRestLocalRotation;
                _shakeRocked = false;
            }

            if (_shakeOffset == Vector3.zero) return;

            transform.position -= _shakeOffset;
            _shakeOffset = Vector3.zero;
        }

        /// <summary>
        /// Raises or lowers this object, and the whole drawn robot with it, so that the lowest point of the soles is
        /// level with the robot's feet. The Animator poses the bones relative to this object, so what is measured
        /// this frame already has last frame's move in it, and that is taken back out. Comes in and goes out over a
        /// fifth of a second as the robot starts or stops standing on the ground (see <see cref="FeetOnGroundWanted"/>).
        /// </summary>
        private void KeepFeetOnGround()
        {
            if (_animator == null || _robot == null || _motor == null || _config == null) return;

            float __wanted = FeetOnGroundWanted() ? 1f : 0f;
            _feetWeight = Mathf.MoveTowards(_feetWeight, __wanted, FeetOnGroundBlendRate * Time.deltaTime);

            // A hop's lift nobody asked for this frame comes back down by itself, rather than dropping the robot at once.
            if (_hopLiftFrame != Time.frameCount && _hopLift > 0f)
            {
                _hopLift = Mathf.MoveTowards(_hopLift, 0f, HopLiftSettleSpeed * _robot.Size * Time.deltaTime);
            }

            if (_feetWeight <= 0f && _feetShift == 0f && _hopLift == 0f && _hopLiftApplied == 0f) return;

            Transform __root = _robot.transform;
            float __shift = 0f;
            if (_feetWeight > 0f)
            {
                // Measured with last frame's hop lift in it, which is not the feet's doing.
                float __lowest = LowestSolePoint(__root.position, __root.up) - _hopLiftApplied;
                if (!float.IsPositiveInfinity(__lowest))
                {
                    float __limit = MaxFeetShift * _robot.Size;
                    __shift = Mathf.Clamp(_feetShift - __lowest, -__limit, __limit) * _feetWeight;
                }
            }

            _feetShift = __shift;
            _hopLiftApplied = _hopLift;
            Transform __parent = transform.parent;
            Vector3 __rest = __parent != null ? __parent.TransformPoint(_restLocalPosition) : _restLocalPosition;
            transform.position = __rest + __root.up * (__shift + _hopLift);
        }

        /// <summary>
        /// Whether the feet are to be kept on the ground now: the setting is on, and either the robot stands parked,
        /// held on its idle, or it is up and about (not dead or coming back), the motor has it on the ground, and the
        /// Animator has it on its feet: standing or walking, staring, charging up and letting go, or reeling, and not on
        /// its way into anything else.
        /// <para>
        /// A parked robot is held on the first frame of its idle, which stands the soles above its feet as animated.
        /// Its climbing colliders were shaped to that pose and are moved by the same amount (see OctoRobotSeat).
        /// </para>
        /// </summary>
        private bool FeetOnGroundWanted()
        {
            if (!_config.keepFeetOnGround || _soleBones.Length == 0) return false;
            if (_parked) return _robot.State == RobotState.Parked && _animator.isActiveAndEnabled;

            RobotState __state = _robot.State;
            if (__state != RobotState.Active && __state != RobotState.Staggered) return false;
            if (!_motor.IsGrounded || Time.time < _ignoreGroundUntil) return false;
            if (!_animator.isActiveAndEnabled) return false;

            if (!IsOnFeetState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash)) return false;
            return !_animator.IsInTransition(0) || IsOnFeetState(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
        }

        private static bool IsOnFeetState(int __shortNameHash)
        {
            return __shortNameHash == LocomotionState || __shortNameHash == ActionIdleState ||
                   __shortNameHash == ChargeUpState || __shortNameHash == ChargeReleaseState || __shortNameHash == StaggerState ||
                   IsTurnState(__shortNameHash);
        }

        /// <summary>
        /// How high the lowest sole point is above <paramref name="__feet"/>, along <paramref name="__up"/>. Infinity
        /// with no sole points.
        /// </summary>
        private float LowestSolePoint(Vector3 __feet, Vector3 __up)
        {
            float __lowest = float.PositiveInfinity;
            for (int __i = 0; __i < _soleBones.Length; __i++)
            {
                Transform __bone = _soleBones[__i];
                Vector3[] __points = _soles[__i].points;
                if (__bone == null || __points == null) continue;

                for (int __j = 0; __j < __points.Length; __j++)
                {
                    float __height = Vector3.Dot(__bone.TransformPoint(__points[__j]) - __feet, __up);
                    if (__height < __lowest) __lowest = __height;
                }
            }

            return __lowest;
        }

        /// <summary>
        /// Tells of each foot put down in a step (<see cref="FootDown"/>), from how high the lowest point of that foot's
        /// soles is over the robot's feet, with the robot posed for the frame. A foot is up in a step once it is higher than
        /// <see cref="FootLiftedHeight"/>, and put down once it is back below <see cref="FootDownHeight"/>; or, landing
        /// higher than that, as the red robot's front foot does with Feet On The Ground on (the back foot's toes still dip
        /// below the ground and set where it stands), once it starts back up after coming at least half of the lift down
        /// from the highest it went. Heights are taken as drawn, so the foot's own step is what counts however the robot
        /// is raised or sunk.
        /// <para>
        /// Only while the robot is up and about, on the ground and animated, and the game's clock runs (a paused foot is not
        /// coming down). Otherwise both feet count as standing, so that only a step begun on the ground puts a foot down:
        /// a landing or getting up is not a step.
        /// </para>
        /// </summary>
        private void TrackFootfalls()
        {
            if (FootDown == null || _soleBones.Length == 0 || _soleOnRight.Length != _soleBones.Length) return;

            bool __onItsFeet = _robot != null && _motor != null && !_parked && _animator != null &&
                               _animator.isActiveAndEnabled && !_robot.IsGone &&
                               (_robot.State == RobotState.Active || _robot.State == RobotState.Staggered) &&
                               _motor.IsGrounded && Time.time >= _ignoreGroundUntil;
            if (!__onItsFeet)
            {
                for (int __f = 0; __f < 2; __f++) _footUp[__f] = _footWatched[__f] = false;
                return;
            }

            if (Time.deltaTime <= 0f) return;

            Transform __root = _robot.transform;
            Vector3 __feet = __root.position;
            Vector3 __up = __root.up;
            float __lifted = FootLiftedHeight * _robot.Size;
            float __down = FootDownHeight * _robot.Size;

            for (int __f = 0; __f < 2; __f++)
            {
                bool __right = __f == 1;
                float __lowest = float.PositiveInfinity;
                Vector3 __sum = Vector3.zero;
                int __count = 0;
                for (int __i = 0; __i < _soleBones.Length; __i++)
                {
                    Transform __bone = _soleBones[__i];
                    Vector3[] __points = _soles[__i].points;
                    if (_soleOnRight[__i] != __right || __bone == null || __points == null) continue;

                    for (int __j = 0; __j < __points.Length; __j++)
                    {
                        Vector3 __point = __bone.TransformPoint(__points[__j]);
                        float __height = Vector3.Dot(__point - __feet, __up);
                        if (__height < __lowest) __lowest = __height;
                        __sum += __point;
                        __count++;
                    }
                }

                if (__count == 0) continue;

                float __before = _footLastHeight[__f];
                bool __hadBefore = _footWatched[__f];
                _footLastHeight[__f] = __lowest;
                _footWatched[__f] = true;

                if (!_footUp[__f])
                {
                    if (__lowest > __lifted)
                    {
                        _footUp[__f] = true;
                        _footPeak[__f] = __lowest;
                    }

                    continue;
                }

                if (__lowest > _footPeak[__f]) _footPeak[__f] = __lowest;

                bool __backDown = __lowest <= __down;
                bool __landedHigh = __hadBefore && __lowest > __before && __lowest < __lifted &&
                                    _footPeak[__f] - __lowest >= 0.5f * __lifted;
                if (!__backDown && !__landedHigh) continue;

                _footUp[__f] = false;
                Vector3 __middle = __sum / __count;
                FootDown?.Invoke(__right, __middle - __up * Vector3.Dot(__middle - __feet, __up));
            }
        }

        /// <summary>
        /// For an NPC robot, how much quicker its walk plays on top of <see cref="TargetWalkSpeed"/>, from its settings:
        /// the Patrol Animation Speed up to its Patrol Speed, going over to the Chase Animation Speed by its Chase Speed
        /// (both against the Speed parameter, the share of its top speed it goes at). 1 for the robot the player drives.
        /// </summary>
        private float LocomotionAnimationSpeed()
        {
            if (_config.settingsFor != RobotTeam.Npc) return 1f;

            float __chase = _config.chaseSpeed > _config.patrolSpeed ? Mathf.InverseLerp(_config.patrolSpeed, _config.chaseSpeed, _speed) : 0f;
            return Mathf.Lerp(_config.walkAnimationSpeed, _config.chaseAnimationSpeed, __chase);
        }

        /// <summary>
        /// How fast the walk should play this frame, against the clips as made and in real time. Walking along: at the
        /// pace that keeps the feet in step with the ground going by under them (the robot's speed over the speed the
        /// clips being played need, in the mix they are being played in, at this robot's size), times the settings'
        /// Walk Animation Speed, which goes over to their Walk Animation Speed In Water as the robot goes into water
        /// (<see cref="OctoRobotMotor.WaterShare"/>). So the steps speed up and slow down with the robot, whatever sets
        /// its speed: the stick, a top speed, the water. With no strides measured, the walk as made times that setting.
        /// Standing, or with nothing driving it along, the robot's own pace, as everything else plays; dashing too, which holds
        /// the walk still and picks it up from there once the dash is over (see Update). Left as it is while the robot is off
        /// its walk (in the air, staring, reeling), since only the Locomotion state plays at it.
        /// </summary>
        /// <param name="__pace">The robot's own pace this frame, which the Animator plays at.</param>
        private float TargetWalkSpeed(float __pace)
        {
            if (_robot.State != RobotState.Active || _motor.IsDashing || !(_motor.HasMoveInput || IsCoasting)) return __pace;
            if (_animator.GetCurrentAnimatorStateInfo(0).shortNameHash != LocomotionState) return _walkSpeed;

            float __setting = Mathf.Lerp(_config.walkAnimationSpeedOnGround, _config.walkAnimationSpeedInWater, Mathf.Clamp01(_motor.WaterShare));
            OctoRobotStride[] __strides = _config.strides;
            if (__strides == null || __strides.Length == 0) return Mathf.Clamp(__setting, MinWalkSpeed, MaxWalkSpeed);

            _animator.GetCurrentAnimatorClipInfo(0, _clipInfos);
            float __groundSpeed = 0f;
            for (int __i = 0; __i < _clipInfos.Count; __i++)
            {
                AnimatorClipInfo __info = _clipInfos[__i];
                __groundSpeed += __info.weight * StrideSpeed(__strides, __info.clip);
            }

            _clipInfos.Clear();
            __groundSpeed *= _robot.Size;

            // All but standing still: the idle has no stride, and nothing to keep pace with.
            if (__groundSpeed < 0.01f) return __pace;

            return Mathf.Clamp(__setting * _motor.PlanarSpeed / __groundSpeed, MinWalkSpeed, MaxWalkSpeed);
        }

        /// <summary>
        /// With the settings' Ease Starts And Stops, whether the robot is rolling to a stop under its own weight: on the
        /// ground with the stick let go, still going, and not because it is knocked back, carried through a stomp's hop,
        /// skidding out of a landing or stepping round on the spot. It is still walking then: its legs go on stepping, in
        /// pace with the ground, until it stands. Without that setting a robot stops too quickly for it to show, and this is
        /// never true.
        /// </summary>
        private bool IsCoasting
        {
            get
            {
                if (_config.groundEaseTime <= 0f || !_motor.IsGrounded) return false;
                if (_motor.IsShoved || _motor.IsCarried || _motor.IsLandingStopped || _robot.IsTurningInPlace) return false;

                return _motor.PlanarSpeed > CoastingLeastShare * _motor.TopGroundSpeed;
            }
        }

        /// <summary>
        /// How much of the base layer the Locomotion state (standing and walking) has this frame, 0 to 1: all of it settled
        /// there, none of it settled anywhere else, and in between as a blend into it or out of it goes along.
        /// </summary>
        private float LocomotionShare()
        {
            bool __from = _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionState;
            if (!_animator.IsInTransition(0)) return __from ? 1f : 0f;

            bool __to = _animator.GetNextAnimatorStateInfo(0).shortNameHash == LocomotionState;
            float __done = Mathf.Clamp01(_animator.GetAnimatorTransitionInfo(0).normalizedTime);
            return (__from ? 1f - __done : 0f) + (__to ? __done : 0f);
        }

        /// <summary>The ground speed measured for that clip on the robot as built; 0 for one not measured, such as the idle.</summary>
        private static float StrideSpeed(OctoRobotStride[] __strides, AnimationClip __clip)
        {
            if (__clip == null) return 0f;

            for (int __i = 0; __i < __strides.Length; __i++)
            {
                if (ReferenceEquals(__strides[__i].clip, __clip)) return __strides[__i].groundSpeed;
            }

            return 0f;
        }

        /// <summary>Which of the newer parameters the controller has: looked at once, when the Animator is ready.</summary>
        private void CheckParameters()
        {
            if (_legPaceChecked || _animator == null || !_animator.isInitialized) return;

            _legPaceChecked = true;
            _hasLegPaceParam = HasParameter(_animator, LegPaceParam);
            _hasStompParams = HasParameter(_animator, StompLeftParam) && HasParameter(_animator, StompRightParam);
            _hasPunchPaceParam = HasParameter(_animator, PunchPaceParam);
            _hasChargeReleaseParam = HasParameter(_animator, ChargeReleaseParam);
            _hasTurnParams = HasParameter(_animator, TurnLeftParam) && HasParameter(_animator, TurnRightParam) &&
                             HasParameter(_animator, TurnAroundParam) && HasParameter(_animator, TurnPaceParam);
            _hasLeapParams = HasParameter(_animator, LeapingParam) && HasParameter(_animator, LeapTimeParam);
            _hasHammerParam = HasParameter(_animator, HammerParam);
            _hasHammerBlendParam = HasParameter(_animator, HammerBlendParam);
        }

        private static bool IsStompState(int __shortNameHash)
        {
            return __shortNameHash == StompLeftState || __shortNameHash == StompRightState;
        }

        private static bool IsTurnState(int __shortNameHash)
        {
            return __shortNameHash == TurnLeftState || __shortNameHash == TurnRightState || __shortNameHash == TurnAroundState;
        }

        private string TurnStateName(int __shortNameHash)
        {
            if (__shortNameHash == TurnLeftState) return "Turn Left";
            if (__shortNameHash == TurnRightState) return "Turn Right";
            if (__shortNameHash == TurnAroundState) return _turnLongWay ? "Turn Around, the long way round" : "Turn Around";
            return "?";
        }

        /// <summary>
        /// A turn on the spot asked for has started, or has waited too long and is dropped; one that has played, or been
        /// broken into by a stagger or a death, is done with: the Animator is in none of the turn states, nor on its way
        /// into or out of one.
        /// </summary>
        private void TickTurnInPlace()
        {
            if (_turnState == 0) return;

            bool __inTurn = IsTurnState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash) ||
                            (_animator.IsInTransition(0) && IsTurnState(_animator.GetNextAnimatorStateInfo(0).shortNameHash));
            if (_turnRequestedAt >= 0f)
            {
                if (__inTurn) _turnRequestedAt = -1f;
                else if (Time.time - _turnRequestedAt > TurnRequestLifetime) DropTurn();
                return;
            }

            if (!__inTurn) _turnState = 0;
        }

        /// <summary>A turn on the spot asked for and not started yet is dropped, and one under way is no longer followed.</summary>
        private void DropTurn()
        {
            _turnRequestedAt = -1f;
            _turnState = 0;
            ResetTurnTriggers();
        }

        private void ResetTurnTriggers()
        {
            if (_animator == null || !_hasTurnParams) return;

            _animator.ResetTrigger(TurnLeftParam);
            _animator.ResetTrigger(TurnRightParam);
            _animator.ResetTrigger(TurnAroundParam);
        }

        /// <summary>The behaviour on the right foot's stomp state, or the left's. Null for a state without one.</summary>
        private OctoRobotStompStateBehaviour FindStompBehaviour(bool __right)
        {
            if (_stompBehaviours == null || _stompBehaviours.Length == 0)
            {
                _stompBehaviours = _animator.GetBehaviours<OctoRobotStompStateBehaviour>();
            }

            for (int __i = 0; __i < _stompBehaviours.Length; __i++)
            {
                if (_stompBehaviours[__i] != null && _stompBehaviours[__i].IsRight == __right) return _stompBehaviours[__i];
            }

            return null;
        }

        private void DropStompRequest()
        {
            _stompRequestedAt = -1f;
            if (_animator == null || !_hasStompParams) return;

            _animator.ResetTrigger(StompLeftParam);
            _animator.ResetTrigger(StompRightParam);
        }

        /// <summary>A release asked for and not started yet is dropped: the charge-up it was for is over, or a new one starts.</summary>
        private void ResetChargeRelease()
        {
            if (_animator != null && _hasChargeReleaseParam) _animator.ResetTrigger(ChargeReleaseParam);
        }

        /// <summary>
        /// Takes the legs into the jump the robot has just made, played through the Leap state (Tools > Octopus Robot > Add
        /// Leap), whose place in the jump's clip is set from here every frame (<see cref="TickJumpLegs"/>), as the red
        /// robots' leap sets it: from its crouch up into the hang as it rises, hanging there for as long as it is in the air,
        /// reaching down for the ground just before it lands, and touching down as it lands. So a jump of any height or
        /// length lands when the robot does, where the Jump state plays the clip at its own speed and lands it in the air on
        /// a jump that lasts longer. False without the leap in the controller, or while a leap holds the legs.
        /// </summary>
        private bool BeginJumpLegs()
        {
            if (_leaping || !CanLeap || !_animator.isActiveAndEnabled || !_animator.HasState(0, LeapState)) return false;

            OctoRobotLeapStateBehaviour __moments = LeapMoments;
            _jumpLegs = true;
            _jumpLanded = false;
            _jumpTime = 0f;
            _jumpClip = __moments.Crouched;
            _jumpFromHeight = _motor.transform.position.y;

            _animator.ResetTrigger(JumpParam);
            SetJumpClip(__moments);
            _animator.SetBool(LeapingParam, true);
            _animator.CrossFadeInFixedTime(LeapState, JumpLegsInSeconds, 0);
            return true;
        }

        /// <summary>
        /// The robot's own jump this frame (see <see cref="BeginJumpLegs"/>), in its own time, as its jump runs (slower in
        /// water). In the air, how long it has still to go is worked out from how fast it goes up or down, the settings'
        /// Gravity and how far below its feet the ground is, and its legs are placed in the clip for that: up into the hang
        /// over the first of its time in the air, hanging over the middle, and reaching down over the last moment. Landed,
        /// the clip touches down with it and it sinks onto its legs as the clip has it, while the Animator blends them back
        /// to standing or walking. A jump that turns into a long way down (further below where it jumped from than its jump
        /// goes up, or over nothing at all) is a fall, and the Fall state plays it, as it always has.
        /// </summary>
        private void TickJumpLegs(bool __grounded)
        {
            OctoRobotLeapStateBehaviour __moments = LeapMoments;
            if (__moments == null || !_hasLeapParams)
            {
                EndJumpLegs();
                return;
            }

            float __step = Time.deltaTime * _motor.Pace;
            _jumpTime += __step;

            if (_jumpLanded)
            {
                _jumpClip = Mathf.Min(_jumpClip + __step, __moments.Sunk);
                SetJumpClip(__moments);
                if (_jumpTime >= JumpLandSeconds) _jumpLegs = false;
                return;
            }

            if (__grounded)
            {
                _jumpLanded = true;
                _jumpTime = 0f;
                _jumpClip = __moments.TouchDown;
                SetJumpClip(__moments);
                _animator.SetBool(LeapingParam, false);
                return;
            }

            float __gravity = _config.gravity;
            float __up = _motor.Velocity.y / _motor.Pace;
            bool __overGround = TryFindGroundBelow(out float __drop, out float __groundHeight);
            float __jumpHeight = __gravity > 0f ? _config.jumpSpeed * _config.jumpSpeed / (2f * __gravity) : 0f;

            if (__up < 0f && (!__overGround || __groundHeight < _jumpFromHeight - __jumpHeight))
            {
                _jumpLegs = false;
                _animator.SetBool(LeapingParam, false);
                if (_animator.HasState(0, FallState)) _animator.CrossFadeInFixedTime(FallState, JumpToFallSeconds, 0);
                return;
            }

            float __left = __overGround && __gravity > 0f
                ? (__up + Mathf.Sqrt(Mathf.Max(0f, __up * __up + 2f * __gravity * __drop))) / __gravity
                : float.PositiveInfinity;
            float __total = _jumpTime + __left;
            float __rise = Mathf.Min(__moments.AirFrom - __moments.Crouched, __total * JumpRiseMostShare);
            float __reach = Mathf.Min(JumpReachDownSeconds, __total * JumpReachMostShare);

            float __target;
            if (__up < 0f && __left <= __reach)
            {
                __target = Mathf.Lerp(__moments.TouchDown, __moments.AirTo, __left / Mathf.Max(0.01f, __reach));
            }
            else if (_jumpTime < __rise)
            {
                __target = Mathf.Lerp(__moments.Crouched, __moments.AirFrom, _jumpTime / Mathf.Max(0.01f, __rise));
            }
            else
            {
                float __hang = Mathf.Max(0.01f, __total - __rise - __reach);
                __target = Mathf.Lerp(__moments.AirFrom, __moments.AirTo, Mathf.Clamp01((_jumpTime - __rise) / __hang));
            }

            _jumpClip = Mathf.MoveTowards(_jumpClip, __target, __step * JumpClipMostRate);
            SetJumpClip(__moments);
        }

        /// <summary>
        /// How far the robot's feet can come down before they meet the ground under them, and how high the place they would
        /// meet it is: a ball a little narrower than the robot's capsule (<see cref="JumpGroundBallShare"/>), its bottom at
        /// the feet, cast straight down onto what the robot stands on (its motor's Collidable Layers, not triggers, not the
        /// robot itself), within <see cref="JumpGroundLook"/>. False over nothing.
        /// </summary>
        private bool TryFindGroundBelow(out float __drop, out float __groundHeight)
        {
            Vector3 __feet = _motor.transform.position;
            __drop = 0f;
            __groundHeight = __feet.y;

            var __character = _motor.Motor;
            float __radius = Mathf.Max(0.01f, (__character != null ? __character.CapsuleRadius : 1f) * JumpGroundBallShare);
            int __mask = __character != null ? __character.CollidableLayers.value : Physics.DefaultRaycastLayers;
            int __count = Physics.SphereCastNonAlloc(__feet + Vector3.up * __radius, __radius, Vector3.down, _jumpGroundHits, JumpGroundLook,
                                                     __mask, QueryTriggerInteraction.Ignore);

            float __nearest = float.PositiveInfinity;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = _jumpGroundHits[__i];

                // Already touching at the start (the robot's own parts, or what it is pressed against) says nothing of below.
                if (__hit.collider == null || __hit.distance <= 0f || __hit.distance >= __nearest) continue;
                if (__hit.collider.transform.IsChildOf(_robot.transform)) continue;

                __nearest = __hit.distance;
                __groundHeight = __hit.point.y;
            }

            if (float.IsPositiveInfinity(__nearest)) return false;

            __drop = __nearest;
            return true;
        }

        /// <summary>Puts the Leap state at the robot's own jump's place in the clip (see <see cref="BeginJumpLegs"/>).</summary>
        private void SetJumpClip(OctoRobotLeapStateBehaviour __moments)
        {
            _animator.SetFloat(LeapTimeParam, Mathf.Clamp01(_jumpClip / Mathf.Max(0.01f, __moments.ClipLength)));
        }

        /// <summary>Lets the legs go from the robot's own jump, landed or not: for a jump cut short (see <see cref="EndLeap"/>).</summary>
        private void EndJumpLegs()
        {
            if (!_jumpLegs) return;

            _jumpLegs = false;
            if (_animator != null && _hasLeapParams && _animator.gameObject.activeInHierarchy) _animator.SetBool(LeapingParam, false);
        }

        /// <summary>
        /// Takes the legs into the jump's hang as the robot is flown on its jetpack (see OctoRobotJetpack), through the Leap
        /// state, and holds them there for as long as it flies (<see cref="TickGlideLegs"/>): from standing or walking, from
        /// a jump under way, where its legs are, or from a fall. There is no glide of its own to play yet. Nothing without
        /// the leap in the controller: the Fall state has it then, as for any fall.
        /// </summary>
        private void BeginGlideLegs()
        {
            OctoRobotLeapStateBehaviour __moments = LeapMoments;
            if (_leaping || !CanLeap || __moments == null || !_animator.isActiveAndEnabled || !_animator.HasState(0, LeapState)) return;

            bool __fromJump = _jumpLegs && !_jumpLanded;
            _jumpLegs = false;
            _glideLegs = true;
            if (!__fromJump) _jumpClip = __moments.AirFrom;

            // Leaving the ground it stands on, which the motor still has it on for the step it leaves on.
            _ignoreGroundUntil = Time.time + JumpGroundedBlackout;
            _animator.SetBool(GroundedParam, false);
            _animator.ResetTrigger(JumpParam);
            SetJumpClip(__moments);
            _animator.SetBool(LeapingParam, true);
            if (!__fromJump) _animator.CrossFadeInFixedTime(LeapState, GlideLegsInSeconds, 0);
        }

        /// <summary>The glide this frame (see <see cref="BeginGlideLegs"/>): the legs eased to the middle of the jump's hang, and held there.</summary>
        private void TickGlideLegs()
        {
            OctoRobotLeapStateBehaviour __moments = LeapMoments;
            if (__moments == null || !_hasLeapParams)
            {
                _glideLegs = false;
                return;
            }

            float __hang = Mathf.Lerp(__moments.AirFrom, __moments.AirTo, GlideHangShare);
            _jumpClip = Mathf.MoveTowards(_jumpClip, __hang, Time.deltaTime * _motor.Pace * JumpClipMostRate);
            SetJumpClip(__moments);
        }

        /// <summary>
        /// The glide is over (see <see cref="BeginGlideLegs"/>): from here the legs are the robot's own jump's, hanging, so
        /// it lands as from a jump, or goes over to the Fall state on a long way down (see <see cref="TickJumpLegs"/>). A
        /// stagger, a death or being parked has already let go of them (see <see cref="EndLeap"/>).
        /// </summary>
        private void EndGlideLegs()
        {
            if (!_glideLegs) return;

            _glideLegs = false;
            OctoRobotLeapStateBehaviour __moments = LeapMoments;
            if (__moments == null)
            {
                if (_hasLeapParams && _animator.gameObject.activeInHierarchy) _animator.SetBool(LeapingParam, false);
                return;
            }

            _jumpLegs = true;
            _jumpLanded = false;
            _jumpTime = __moments.AirFrom - __moments.Crouched;
            _jumpFromHeight = _motor.transform.position.y;
        }

        private static bool HasParameter(Animator __animator, int __nameHash)
        {
            AnimatorControllerParameter[] __parameters = __animator.parameters;
            for (int __i = 0; __i < __parameters.Length; __i++)
            {
                if (__parameters[__i].nameHash == __nameHash) return true;
            }

            return false;
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleJumped()
        {
            if (_animator == null) return;

            _ignoreGroundUntil = Time.time + JumpGroundedBlackout;
            _animator.SetBool(GroundedParam, false);

            // The jump's clip for as long as the robot is really in the air, through the Leap state; the Jump state, which
            // plays it at its own speed, on a controller without the leap.
            if (!BeginJumpLegs()) _animator.SetTrigger(JumpParam);
        }

        /// <summary>
        /// A punch has landed on the robot: it bends away from it, twisting the side it landed on back, and shakes
        /// along it. Both as big as the settings say (Combat tab, Hit Effects page).
        /// </summary>
        private void HandlePunched(OctoRobot __robot, RobotPunchInfo __info)
        {
            if (_config == null || _robot == null) return;

            Transform __root = _robot.transform;
            Vector3 __up = __root.up;
            Vector3 __push = Vector3.ProjectOnPlane(__info.Direction, __up);
            if (__push.sqrMagnitude < 0.0001f) __push = -__root.forward;
            __push.Normalize();

            // Bent over towards the way it is pushed: about the line across the push.
            _flinchAxis = Vector3.Cross(__up, __push).normalized;
            _flinchBend = _config.flinchAngle;

            // Twisted by the push the way a blow off the middle would turn it, more the further out it landed.
            Vector3 __middle = GetChestPosition(__root);
            Vector3 __offset = Vector3.ProjectOnPlane(__info.Point - __middle, __up);
            float __halfWidth = Mathf.Max(0.01f, _config.capsuleRadius * _robot.Size);
            float __turn = Vector3.Dot(Vector3.Cross(__offset, __push), __up) / __halfWidth;
            _flinchTwist = _config.flinchAngle * FlinchTwistShare * Mathf.Clamp(__turn, -1f, 1f);
            _flinchTime = 0f;

            _shakeDirection = __push;
            _shakeSeed = UnityEngine.Random.value * Mathf.PI * 2f;
            _shakeOnGameTime = _config.hitShakeAfterHitStop;
            _shakeWaiting = _shakeOnGameTime;
            _shakeStartedAt = _shakeOnGameTime ? Time.time : Time.unscaledTime;
        }

        #endregion

        #region [ ===== IRobotPunchFrameReceiver ===== ]

        /// <summary>Called by the punch states. See <see cref="OctoRobotPunchStateBehaviour"/>.</summary>
        public void OnPunchHitFrame()
        {
            PunchHitFrame?.Invoke();
        }

        /// <summary>Called by the punch states as the arms start on a punch.</summary>
        public void OnPunchStarted()
        {
            LastPunchStartFrame = Time.frameCount;
            PunchStarted?.Invoke();
        }

        /// <summary>Called by the punch states on every frame a fist is on its way in.</summary>
        public void OnPunchStriking(int __strike)
        {
            _strikeId = __strike;
        }

        #endregion

        #region [ ===== IRobotStompFrameReceiver ===== ]

        /// <summary>Called by the stomp states. See <see cref="OctoRobotStompStateBehaviour"/>.</summary>
        public void OnStompHitFrame(bool __right)
        {
            StompHitFrame?.Invoke(__right);
        }

        #endregion
    }

    /// <summary>
    /// The underside of one drawn part fixed to a foot or toe bone, for keeping the feet on the ground: the part's
    /// corners, in that bone's own space. Measured by Tools > Octopus Robot > Measure Feet.
    /// </summary>
    [Serializable]
    public struct OctoRobotSole
    {
        #region [ ===== Fields ===== ]

        public HumanBodyBones bone;
        public Vector3[] points;

        #endregion
    }
}
