using System;
using System.Collections.Generic;
using KinematicCharacterController;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Something that flies a robot in place of its walking and falling: the jetpack's glide (see OctoRobotJetpack). Set on
    /// the robot's motor (<see cref="OctoRobotMotor.Flight"/>). While it says it is flying, the motor asks it for the robot's
    /// velocity on every step, and nothing of the motor's own steers or pulls on the robot but a knockback, which comes
    /// first and ends the flight.
    /// </summary>
    public interface IRobotFlight
    {
        /// <summary>Whether it is flying the robot now. Looked at on every step of the motor; changed only from an Update.</summary>
        bool IsFlying { get; }

        /// <summary>How sharply the robot turns to face the way it is steered while flying, as a share of the settings' Turn Sharpness.</summary>
        float TurnShare { get; }

        /// <summary>
        /// This step's velocity while flying, from the velocity it has (<paramref name="__velocity"/>) and the stick
        /// (<paramref name="__stick"/>: a world direction, flat, of length 0 to 1). A step of <paramref name="__deltaTime"/>
        /// seconds, in the robot's own time at the pace <paramref name="__pace"/> (see <see cref="OctoRobotMotor.TimeScale"/>).
        /// Called from inside the motor's step: it must not move the robot itself.
        /// </summary>
        Vector3 FlyVelocity(Vector3 __velocity, Vector3 __stick, float __deltaTime, float __pace);

        /// <summary>Something else has taken the robot over, a knockback or a teleport: the flight is over. Called from an Update.</summary>
        void Interrupt();
    }

    /// <summary>
    /// Moves a robot. The Kinematic Character Controller's motor calls back into this every simulation step for
    /// the robot's velocity and rotation, and this works them out from the latest input it was handed.
    /// <para>
    /// The movement is the Coop Robot's (CoopRobotKinematicCharacterController): steer on the ground, steer a
    /// little in the air, turn towards the way it is moving, one jump with a buffer and coyote time, and the moment it
    /// stands where it came down after a jump or a fall (Stop On Landing). Its ledge grab, wall jump, edge protection and
    /// online hooks are left out, and so is its dash, which was never finished there: this robot's dash is its own
    /// (<see cref="TryDash"/>), as Lokko's dash goes.
    /// </para>
    /// <para>
    /// Dashing (<see cref="TryDash"/>, Square for the player's robot), it bursts the way it was sent at a multiple of its top
    /// speed, faces that way, can be turned after the stick a little, goes level through the air, and eases down to the
    /// speed it goes on at; what it meets head on stops it there (<see cref="DashStopped"/>), and a jump, a knockback or a
    /// flight end it.
    /// </para>
    /// <para>
    /// The capsule is narrower than the drawn robot: its arms and feet stand well out of it. The arms bend where they meet
    /// a wall, and the back where the upper body would lean into one (the animation handler's business). The rest of the
    /// drawn body is kept out of walls and pipes as well (<see cref="CharacterBodyHull"/>). With Keep Body Out Of Walls, at
    /// all times: on the ground the body as measured over the idle and the walk, reeling included; in the air the body as
    /// it is posed (a jump draws the legs up under it); going down, as posed (Body Out When Knocked Back). Without it, only
    /// while the robot is knocked about, as posed, with Body Out When Knocked Back. In the air from a jump, what it can get
    /// up onto, a pipe or a platform, does not hold the body off: the capsule lands on it, or meets its side and climbs it
    /// (see <see cref="ClimbHeight"/>); and a jump held off one, or stood at one, leaps at it (<see cref="TryLeap"/>).
    /// Walls, taller than that, still hold it off.
    /// </para>
    /// <para>
    /// Climbing (<see cref="TryStartClimb"/>): in the air from a jump, its capsule against the side of a ledge the stick
    /// pushes it into, whose top is no higher than its feet will get plus the settings' Climb Up Reach, with room on top, it
    /// pulls itself up the side and over the edge onto it, as a character in a game climbs a ledge it jumps at. Then it
    /// lands.
    /// </para>
    /// <para>
    /// A knockback that a wall stops, fast enough, is a slam into the wall (<see cref="ShoveStopped"/>): the combat plays
    /// it (the settings' Slams Into Walls).
    /// </para>
    /// <para>
    /// An NPC robot's leap over a line of pipes is not a jump but a launch (<see cref="Launch"/>): one arc from where it
    /// stands to a chosen spot, as high and as long in the air as it is asked for, with a pull of its own, nothing
    /// steering it on the way, and a landing it skids out of and stands up from. And with the settings' Ease Starts And
    /// Stops its speed on the ground changes the way a heavy thing's does, gently at first, starting and stopping.
    /// </para>
    /// <para>
    /// Flown (<see cref="Flight"/>, the jetpack's glide), its walking, falling, jumping and climbing are off, and what flies it
    /// says how fast it goes; a knockback still comes first. The time in the air that makes a landing a heavy one starts as
    /// the flight ends.
    /// </para>
    /// <para>
    /// Input arrives from an Update and is used in the motor's step, which runs at the physics rate. A button
    /// press is therefore latched here until a step has used it; sampled in the step itself it would be missed
    /// on some frames and repeated on others.
    /// </para>
    /// </summary>
    [TypeInfoBox("Moves the robot. Nothing to set here: its speeds, jump and gravity are on the robot's settings " +
                 "asset (OctoRobotConfig, Movement tab).")]
    [RequireComponent(typeof(KinematicCharacterMotor))]
    public class OctoRobotMotor : MonoBehaviour, ICharacterController
    {
        #region [ ===== Constants ===== ]

        /// <summary>How long a carry (see <see cref="SetCarry"/>) lasts after the last call for it, in seconds.</summary>
        private const float CarryHoldTime = 0.1f;

        /// <summary>The slowest <see cref="TimeScale"/> is ever taken as: never stopped altogether.</summary>
        private const float MinTimeScale = 0.05f;

        /// <summary>
        /// A landing counts as one from a jump or a fall, with the settings' Stop On Landing and the jump effects
        /// (OctoRobotJumpEffects), after at least this long in the air, in the robot's own time: riding over a pipe or the
        /// lip of a step lifts it off the ground for less.
        /// </summary>
        public const float HardLandingAirTime = 0.2f;

        /// <summary>
        /// How long <see cref="BodyAgainst"/> keeps what the body was last up against, in seconds: a robot knocked back
        /// against a wall stands still there between steps that meet it.
        /// </summary>
        private const float BodyAgainstHoldTime = 0.25f;

        /// <summary>
        /// With the settings' Arms Keep Their Room: how long the robot takes to ease off a wall it is too close to for its
        /// arms, in seconds (it goes most of the way in this time and then slows as it gets there).
        /// </summary>
        private const float ArmRoomTime = 0.25f;

        /// <summary>The fastest it eases off a wall for its arms, as a share of its top speed on the ground or in the water.</summary>
        private const float MostArmRoomShare = 0.5f;

        /// <summary>
        /// How long one of its arms is still taken to be up against something after it last asked for room, in seconds, for
        /// telling whether the robot is between two sides (see <see cref="KeepArmRoom"/>): walking into a doorway, its two
        /// arms meet the two sides a stride's swing apart, not together.
        /// </summary>
        private const float ArmRoomHoldTime = 0.3f;

        /// <summary>
        /// How nearly the stick has to point into what the body is held off for a jump to leap (see
        /// <see cref="OctoRobotConfig.heldJumpSpeed"/>), and the way a leap went for it to be kept up: the cosine of the
        /// angle between them.
        /// </summary>
        private const float LeapStickInto = 0.5f;

        /// <summary>How far past the farthest reach of its body a leap looks for what is too tall to clear, in metres for the robot as built.</summary>
        private const float LeapLookAhead = 3f;

        /// <summary>
        /// How far past the farthest reach of its body something may stand, in metres for the robot as built, for a jump
        /// with the stick pointing at it to leap at it although the body was not held off it: stood at it, still.
        /// </summary>
        private const float LeapStoodAt = 1f;

        /// <summary>
        /// A leap whose speed its body being held off something in the air takes more than this share of is over: what it
        /// met is not to be leapt.
        /// </summary>
        private const float LeapStopCut = 0.05f;

        /// <summary>
        /// How long after it leaves the ground in a jump, in its own time, the stick pushed at what it stands at still
        /// makes it leap: a jump pressed a moment before the stick leaps as one pressed with it.
        /// </summary>
        private const float LeapLateTime = 0.25f;

        /// <summary>How long a wall its capsule ran into in the air can still start a climb (see <see cref="TryStartClimb"/>), in seconds.</summary>
        private const float ClimbWallHoldTime = 0.1f;

        /// <summary>How far over a ledge's top its feet go to cross the edge, in metres for the robot as built.</summary>
        private const float ClimbLift = 0.1f;

        /// <summary>How far past a ledge's edge a climb carries the middle of its capsule, in capsule radii: all its round bottom on the top.</summary>
        private const float ClimbOnto = 1.25f;

        /// <summary>How far in from the face met the top of a ledge is looked for, in metres for the robot as built.</summary>
        private const float ClimbTopLookIn = 0.2f;

        /// <summary>
        /// The longest a climb may take, in its own time: one held up by something it did not see coming is given up, and
        /// it falls as it would have.
        /// </summary>
        private const float ClimbMaxTime = 0.6f;

        /// <summary>
        /// With the settings' Ease Starts And Stops, the share of that time its speed is eased over (the smoothing time of
        /// a critically damped spring, which is all but there after about 2.4 of them).
        /// </summary>
        private const float EaseSmoothShare = 0.42f;

        /// <summary>
        /// A leap it was launched on (see <see cref="Launch"/>) that has not brought it down after this many times its
        /// time in the air, and half a second, is given up: it falls as it would from there. It went off an edge, say.
        /// </summary>
        private const float LaunchGiveUpShare = 1.5f;

        /// <summary>The least a launch's top stands over the higher of where it leaves the ground and where it comes down, in metres for the robot as built.</summary>
        private const float LaunchLeastRise = 0.1f;

        /// <summary>
        /// The share of a dash it goes at its full speed (the settings' Dash Speed), before it eases down to their Speed After
        /// over the rest of it (see <see cref="TryDash"/>).
        /// </summary>
        public const float DashHoldShare = 0.6f;

        /// <summary>How sharply it turns to face the way it dashes, as the settings' Turn Sharpness: all but at once.</summary>
        private const float DashTurnSharpness = 30f;

        /// <summary>
        /// A dash that what its body runs into takes more than this share of its speed out of is stopped there (see
        /// <see cref="DashStopped"/>): met head on, not glanced along.
        /// </summary>
        private const float DashStopCut = 0.6f;

        /// <summary>
        /// How squarely its capsule has to meet something in a dash for that to stop it: the cosine of the angle between the
        /// way it dashes and straight into what it met.
        /// </summary>
        private const float DashHeadOn = 0.7f;

        #endregion

        #region [ ===== Private State ===== ]

        private KinematicCharacterMotor _motor;
        private OctoRobotConfig _config;
        private Transform _transform;

        /// <summary>The robot's size, as a multiple of the size the config's body numbers are for (see <see cref="ApplyConfig"/>).</summary>
        private float _size = 1f;

        /// <summary>The stick, already turned into a world direction: flat, length 0 to 1.</summary>
        private Vector3 _moveInput;

        /// <summary>The way to face, flat and of length 1, or zero to stay facing as it is.</summary>
        private Vector3 _facingInput;

        private bool _jumpRequested;
        private float _timeSinceJumpRequested = Mathf.Infinity;
        private bool _jumpConsumed;
        private bool _jumpedThisStep;
        private float _timeSinceLastAbleToJump;

        /// <summary>
        /// How long it has been in the air so far, in its own time, and was before it last landed; whether its last jump
        /// left from the ground (not from coyote time); and until when a heavy landing holds it where it came down.
        /// </summary>
        private float _airTime;
        private float _lastAirTime;
        private bool _lastJumpFromGround;
        private float _landingStopUntil = float.NegativeInfinity;

        /// <summary>A shove waiting to be added to velocity on the next step.</summary>
        private Vector3 _pendingVelocity;

        /// <summary>
        /// The velocity it is being carried at over the ground, and until when; and whether the carry rides over what is low
        /// enough (see <see cref="SetCarry"/>).
        /// </summary>
        private Vector3 _carryVelocity;
        private float _carryUntil = float.NegativeInfinity;
        private bool _carryRidesOver;

        /// <summary>
        /// What such a carry is taking its body over, or took it over and the body is not clear of yet, a pipe it came down
        /// astride: the body steps off it as it goes, rather than being pushed off it (see <see cref="CharacterBodyHull"/>).
        /// And of that, what is narrower than its capsule, which its capsule goes through (see
        /// <see cref="IsColliderValidForCollisions"/>): its legs straddle a pipe, but it stands on a low platform.
        /// </summary>
        private readonly List<Collider> _gettingOff = new List<Collider>(4);
        private readonly List<Collider> _straddling = new List<Collider>(4);

        /// <summary>
        /// A shove from a punch (see <see cref="Shove"/>): the velocity it starts at, how long it lasts and how far
        /// into that it is, both in the robot's own time (<see cref="TimeScale"/>).
        /// </summary>
        private Vector3 _shoveVelocity;
        private float _shoveTime;
        private float _shoveElapsed;

        /// <summary>
        /// How fast a robot being shoved may be rising through the air, as a velocity is (in its own time): what it was rising
        /// at of its own when the shove began, and what its knockback's lift has added since, less gravity. Never what the
        /// ground it is slid along gives it (see <see cref="UpdateVelocity"/>).
        /// </summary>
        private float _shoveRise;

        /// <summary>Whether the shove under way has been stopped by a wall yet (see <see cref="ShoveStopped"/>): once per shove.</summary>
        private bool _shoveStopped;

        /// <summary>Until when <see cref="BodyAgainst"/> holds the last thing the body was up against, in game time.</summary>
        private float _bodyAgainstUntil = float.NegativeInfinity;

        /// <summary>
        /// A leap out of a stop under way (see <see cref="OctoRobotConfig.heldJumpSpeed"/>): the velocity along the ground it
        /// left at. Zero for none.
        /// </summary>
        private Vector3 _leapVelocity;

        /// <summary>
        /// Whether it is in the air from a jump of its own, rather than from a fall or a knockback, until it lands; and where
        /// its feet left the ground, which a leap the stick asks for a moment later looks from (see <see cref="TryLeap"/>).
        /// </summary>
        private bool _inJump;
        private Vector3 _jumpedFrom;

        /// <summary>
        /// The last wall its capsule ran into in the air (see <see cref="OnMovementHit"/>): the way out of it, level and of
        /// length 1, where, which collider, and when, in game time.
        /// </summary>
        private Vector3 _airWallOut;
        private Vector3 _airWallPoint;
        private Collider _airWallCollider;
        private float _airWallTime = float.NegativeInfinity;

        /// <summary>
        /// A climb up onto a ledge under way (see <see cref="TryStartClimb"/>): the height its feet go up to, the spot on the
        /// ledge its feet are carried across to, and how long it has been at it, in its own time.
        /// </summary>
        private bool _climbing;
        private float _climbOverY;
        private Vector3 _climbOnto;
        private float _climbTime;

        private readonly Collider[] _climbOverlaps = new Collider[8];
        private readonly RaycastHit[] _climbHits = new RaycastHit[8];

        /// <summary>The <see cref="TimeScale"/> the velocity was last worked out at, so a change of pace carries it along.</summary>
        private float _velocityTimeScale = 1f;

        /// <summary>A way to face in place of the steering's, how sharply it turns to it, and until when (see <see cref="SetFacingOverride"/>).</summary>
        private Vector3 _facingOverride;
        private float _facingOverrideSharpness;
        private float _facingOverrideUntil = float.NegativeInfinity;

        /// <summary>Until when the facing override turns it in the air as well (see <see cref="SetFacingOverrideInAir"/>).</summary>
        private float _airFacingUntil = float.NegativeInfinity;

        /// <summary>
        /// How far a turn on the spot has turned the robot, in degrees, and how far its steps have carried it, flat, since
        /// the last step (see <see cref="TurnBy"/>), both to be made on the next; and until when its steering is held off
        /// for it.
        /// </summary>
        private float _pendingTurn;
        private Vector3 _pendingTravel;
        private float _turnByUntil = float.NegativeInfinity;

        /// <summary>
        /// A leap it is launched on (see <see cref="Launch"/>): asked for and waiting for the next step; under way, in the air;
        /// where it is to come down, how high over where it leaves the ground its top is and how long it is in the air (its own
        /// time); and, worked out as it leaves the ground, the speed along the ground it goes at, the pull that brings it down
        /// on the spot in that time, and how long it has been in the air, all at a pace of 1.
        /// </summary>
        private bool _launchPending;
        private bool _launched;
        private Vector3 _launchLanding;
        private float _launchApex;
        private float _launchAirTime;
        private Vector3 _launchPlanar;
        private float _launchGravity;
        private float _launchElapsed;

        /// <summary>
        /// After a launch's landing: the rate its skid along the ground dies away at while the landing holds it (the settings'
        /// Landing Skid); 0 for none, when it brakes as ever.
        /// </summary>
        private float _landingBraking;

        /// <summary>With the settings' Ease Starts And Stops: how fast its speed along the ground is changing, kept from step to step.</summary>
        private Vector3 _groundEase;

        /// <summary>
        /// A dash under way (see <see cref="TryDash"/>): the way it goes, flat and of length 1 (turned after the stick as it
        /// goes), and how far into it it is, in its own time. How long until it can dash again, in its own time, and how many
        /// dashes it has had in the air since it last stood on the ground.
        /// </summary>
        private bool _dashing;
        private Vector3 _dashWay;
        private float _dashElapsed;
        private float _dashCooldownLeft;
        private int _airDashes;

        /// <summary>How many dashes it has set off on: see <see cref="DashCount"/>.</summary>
        private int _dashCount;

        /// <summary>What its capsule last met head on in a dash (see <see cref="OnMovementHit"/>): the way out of it, level and of length 1. Zero for nothing.</summary>
        private Vector3 _dashHitOut;

        // Set inside the motor's step, raised from Update: nothing that listens then runs in the middle of a step.
        private bool _launchedFlag;
        private bool _jumpedFlag;
        private bool _landedFlag;
        private bool _shoveStoppedFlag;
        private Vector3 _shoveStoppedOut;
        private float _shoveStoppedSpeed;
        private bool _dashedFlag;
        private bool _dashStoppedFlag;
        private Vector3 _dashStoppedOut;
        private float _dashStoppedSpeed;

        /// <summary>
        /// A robot run on the other player's machine (see <see cref="OctoRobot.IsNetworkFollower"/>): its character motor
        /// is off, and how fast it goes and whether it stands on the ground are what that machine says.
        /// </summary>
        private bool _networkDriven;
        private Vector3 _networkVelocity;
        private bool _networkGrounded = true;

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised when the robot leaves the ground by jumping.</summary>
        public event Action Jumped;

        /// <summary>Raised when the robot leaves the ground on a leap it was launched on (see <see cref="Launch"/>). Not a jump: <see cref="Jumped"/> is not raised for it.</summary>
        public event Action Launched;

        /// <summary>Raised when the robot comes down onto ground it can stand on.</summary>
        public event Action Landed;

        /// <summary>
        /// Raised when a wall, a pipe or anything else solid stops a shove (see <see cref="Shove"/>) at speed: with the way
        /// out of what stopped it, level and of length 1, and how fast it was going into it, in metres per second. At least
        /// the settings' Slam From Speed; once per shove. Only with the drawn body kept out of walls, which is what stops it.
        /// </summary>
        public event Action<Vector3, float> ShoveStopped;

        /// <summary>Raised as the robot sets off on a dash (see <see cref="TryDash"/>).</summary>
        public event Action Dashed;

        /// <summary>
        /// Raised when a wall, a pipe, another robot or a fence stops a dash head on (see <see cref="TryDash"/>): with the way out
        /// of what stopped it, level and of length 1, and how fast it was dashing, in metres per second.
        /// </summary>
        public event Action<Vector3, float> DashStopped;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether the robot is standing on ground it can stand on.</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("On The Ground")]
        public bool IsGrounded => _networkDriven ? _networkGrounded : _motor != null && _motor.GroundingStatus.IsStableOnGround;

        public KinematicCharacterMotor Motor => _motor;

        /// <summary>How fast the robot is really moving, in world space.</summary>
        public Vector3 Velocity => _networkDriven ? _networkVelocity : _motor != null ? _motor.Velocity : Vector3.zero;

        /// <summary>Whether the latest input asks it to move.</summary>
        public bool HasMoveInput => _moveInput.sqrMagnitude > 0.0001f;

        /// <summary>
        /// How long the robot was in the air before it last landed, in its own time (<see cref="TimeScale"/>): at least
        /// <see cref="HardLandingAirTime"/> for a landing from a jump or a fall. Read it as <see cref="Landed"/> is raised.
        /// </summary>
        public float LastAirTime => _lastAirTime;

        /// <summary>Whether its last jump left from the ground, rather than in the coyote time after walking off an edge.</summary>
        public bool LastJumpFromGround => _lastJumpFromGround;

        /// <summary>
        /// Whether it is in the air on a leap it was launched on (see <see cref="Launch"/>), from the step it leaves the ground
        /// until it lands, or is knocked out of it.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Launched (Leaping)")]
        public bool IsLaunched => _launched;

        /// <summary>How long the leap it is launched on has still to go before it comes down, in its own time (<see cref="TimeScale"/>); 0 when it is not on one.</summary>
        public float LaunchTimeLeft => _launched ? Mathf.Max(0f, _launchAirTime - _launchElapsed) : 0f;

        /// <summary>Whether its last landing was from a leap it was launched on (see <see cref="Launch"/>). Read it as <see cref="Landed"/> is raised.</summary>
        public bool LandedFromLaunch { get; private set; }

        /// <summary>Whether a heavy landing is holding it where it came down right now (the settings' Stop On Landing).</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Stopped On Landing")]
        public bool IsLandingStopped => Time.time < _landingStopUntil;

        /// <summary>Whether it is being carried over the ground right now, in place of what its stick asks (see <see cref="SetCarry"/>).</summary>
        public bool IsCarried => Time.time <= _carryUntil;

        /// <summary>Whether it is being shoved back by a punch right now (see <see cref="Shove"/>).</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Knocked Back")]
        public bool IsShoved => _shoveTime > 0f && _shoveElapsed < _shoveTime;

        /// <summary>What flies the robot while it does (see <see cref="IRobotFlight"/>): the jetpack, set by it. Null for nothing.</summary>
        public IRobotFlight Flight { get; set; }

        /// <summary>Whether something is flying the robot now (see <see cref="Flight"/>): its walking, falling and jumping are off meanwhile.</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Flying")]
        public bool IsFlying => Flight != null && Flight.IsFlying && _motor != null && !_networkDriven;

        /// <summary>Whether it is dashing right now (see <see cref="TryDash"/>).</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Dashing")]
        public bool IsDashing => _dashing;

        /// <summary>
        /// How much of a dash's burst it is in: 1 at the dash's full speed, easing to 0 with its speed by its end, and 0 when it
        /// is not dashing. What the lean into a dash and the camera's widening go by.
        /// </summary>
        public float DashWeight => _dashing && _config != null ? 1f - DashEase(_dashElapsed) : 0f;

        /// <summary>
        /// The way the dash under way goes, or the last one went: flat and of length 1, turned after the stick as it goes.
        /// What a dash knocks back is pushed partly this way (OctoRobotCombat).
        /// </summary>
        public Vector3 DashWay => _dashWay;

        /// <summary>
        /// How many dashes it has set off on so far: a new number for each one, so that what goes by the dash under way can
        /// tell one dash from the next, however soon it follows (what a dash knocks back, once a dash: OctoRobotCombat).
        /// </summary>
        public int DashCount => _dashCount;

        /// <summary>
        /// How fast the robot's own time runs: 1, and lower in water (set by <see cref="OctoRobotWater"/> from the
        /// settings' Pace In Water), where everything the robot does is played slower, as in slow motion. The Animator
        /// plays at it (so the stomps, the stagger, the jump and the death all slow together), and so do the robot's
        /// getting up to speed and stopping, its jumps and falls (as high, taking longer) and its knockback (as far,
        /// taking longer). Its turning and its punches have paces of their own (<see cref="TurnTimeScale"/>,
        /// <see cref="PunchTimeScale"/>), the walk has the settings' Walk Animation Speed In Water (played by the
        /// animation handler, with <see cref="WaterShare"/>), and how fast it goes along the ground is their Max Speed
        /// In Water (<see cref="TopGroundSpeed"/>).
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Own Time Pace")]
        public float TimeScale { get; set; } = 1f;

        /// <summary><see cref="TimeScale"/> as the robot runs on it: never quite stopped.</summary>
        public float Pace => Mathf.Max(MinTimeScale, TimeScale);

        /// <summary>
        /// How fast the robot turns, against its turning on land, in place of <see cref="TimeScale"/>: 1, and lower in
        /// water (the settings' Turn Speed In Water). The aim assist's turn onto a target too.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Turn Pace")]
        public float TurnTimeScale { get; set; } = 1f;

        /// <summary><see cref="TurnTimeScale"/> as the robot turns at: never quite stopped.</summary>
        public float TurnPace => Mathf.Max(MinTimeScale, TurnTimeScale);

        /// <summary>
        /// How fast the robot's punches play, against on land, in place of <see cref="TimeScale"/>: 1, and lower in water
        /// (the settings' Punch Speed In Water). Played by the animation handler on the punch states (the controller's
        /// PunchPace), and the combat's lunge and aim assist go with it.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Punch Pace")]
        public float PunchTimeScale { get; set; } = 1f;

        /// <summary><see cref="PunchTimeScale"/> as the punches play at: never quite stopped.</summary>
        public float PunchPace => Mathf.Max(MinTimeScale, PunchTimeScale);

        /// <summary>
        /// The drawn body but for its arms, as it is posed this frame: kept out of walls in the air, with the settings' Keep
        /// Body Out Of Walls, and as the robot goes down, or while it is knocked about without Keep Body Out Of Walls, with
        /// Body Out When Knocked Back. Set afresh every frame by its animation handler, which poses it. Null for none.
        /// </summary>
        public CharacterBodyHull PoseHull { get; set; }

        /// <summary>
        /// The room its arms at ease need beside it, as they were posed this frame (see
        /// <see cref="CharacterArmGuard.Room"/>): kept from the next step on with the settings' Arms Keep Their Room (see
        /// <see cref="KeepArmRoom"/>). Set afresh every frame by its animation handler. Empty for none.
        /// </summary>
        public CharacterArmGuard.ArmRoom ArmRoom { get; set; }

        // When each arm last asked for room (see KeepArmRoom), in game time.
        private float _leftArmRoomAt = float.NegativeInfinity;
        private float _rightArmRoomAt = float.NegativeInfinity;

        /// <summary>
        /// Whether the robot is being knocked about, apart from a shove (<see cref="IsShoved"/>), which counts anyway: it
        /// reels or goes down. Set every frame by its animation handler.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Knocked About")]
        public bool IsKnockedAbout { get; set; }

        /// <summary>Whether the robot is going down, destroyed: its body is kept out of walls as posed then. Set every frame by its animation handler.</summary>
        public bool IsGoingDown { get; set; }

        /// <summary>
        /// The way out of what the drawn body was last held out of or stopped by, level and of length 1, kept for a moment
        /// after; zero for nothing. The animation handler keeps the shake of a punch from jolting the drawn robot into it.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Body Against")]
        public Vector3 BodyAgainst { get; private set; }

        /// <summary>
        /// Whether the settings' Keep Body Out Of Walls holds its drawn body out of walls and pipes as it walks and jumps. On
        /// unless something walking it along a way known to be clear for it switches it off for as long as it does: the red
        /// robots coming out of the pipes in the Hammer Area (OctoRobotPipeAmbush), whose feet clear a pipe's round sides by
        /// under a metre, and which stood held there by the curve, going nowhere. Knocked about, it is still kept out of walls
        /// as posed (Body Out When Knocked Back).
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Body Kept Out Of Walls")]
        public bool BodyKeptOutOfWalls { get; set; } = true;

        /// <summary>
        /// Whether it wades through water: set by <see cref="OctoRobotWater"/> while its feet are in. Its top speed
        /// along the ground is then the settings' Max Speed In Water (<see cref="TopGroundSpeed"/>).
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool Wading { get; set; }

        /// <summary>
        /// The top speed the stick can give it along the ground where it is, in metres per second: the settings' Max
        /// Ground Speed, and their Max Speed In Water while it wades, read every time so they can be tuned while it
        /// plays. Getting there is as gentle as any change of speed on the ground.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Top Speed Now"), SuffixLabel("m/s", true)]
        public float TopGroundSpeed => _config == null ? 0f : Wading ? _config.maxWaterSpeed : _config.maxGroundSpeed;

        /// <summary>
        /// How far it has gone over from land to water, 0 on land to 1 in water, easing over a moment going in and coming
        /// out with its paces (set by <see cref="OctoRobotWater"/>). The animation handler takes the walk's animation speed
        /// over from the settings' Walk Animation Speed to Walk Animation Speed In Water with it.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Gone Into Water")]
        public float WaterShare { get; set; }

        /// <summary>Its top speed where it is over its top speed on the ground: 1, and in water Max Speed In Water over Max Ground Speed.</summary>
        private float TopSpeedShare => !Wading || _config == null || _config.maxGroundSpeed <= 0f ? 1f : _config.maxWaterSpeed / _config.maxGroundSpeed;

        /// <summary>Its speed along the ground, ignoring any rise or fall.</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Speed Along The Ground"), SuffixLabel("m/s", true)]
        public float PlanarSpeed
        {
            get
            {
                Vector3 __velocity = Velocity;
                __velocity.y = 0f;
                return __velocity.magnitude;
            }
        }

        /// <summary>
        /// The way the robot faces, flat and of length 1, as of its latest step, with the turn waiting for its next one
        /// (see <see cref="TurnBy"/>) already made.
        /// </summary>
        public Vector3 FacingAfterPendingTurn
        {
            get
            {
                Quaternion __rotation = _motor != null ? _motor.TransientRotation : transform.rotation;
                Vector3 __forward = Vector3.ProjectOnPlane(__rotation * Vector3.forward, Vector3.up);
                if (__forward.sqrMagnitude < 0.0001f) __forward = Vector3.forward;
                return Quaternion.AngleAxis(_pendingTurn, Vector3.up) * __forward.normalized;
            }
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Hooks this up to the character motor. Called by <see cref="OctoRobot"/> from its Awake; safe whichever
        /// of the two wakes first.
        /// </summary>
        public void Init(OctoRobotConfig __config)
        {
            _config = __config;
            _transform = transform;
            _motor = GetComponent<KinematicCharacterMotor>();

            if (_motor == null)
            {
                Debug.LogError($"{name}: OctoRobotMotor needs a KinematicCharacterMotor.", this);
                return;
            }

            _motor.CharacterController = this;
        }

        /// <summary>
        /// Sizes the capsule from the config and sets what counts as ground, and that other robots are in the way.
        /// Called from Start, by which time the motor has woken, found its capsule and read the collision matrix,
        /// and again whenever the robot changes size.
        /// <para>
        /// What it sweeps against is built from the collision matrix, plus the config's Stand On Layers and Robot
        /// Body Layers: in a level whose matrix does not have the robot's layer meet its floors, it still stands on
        /// them, and the matrix having each robot layer ignore itself does not let two robots walk into each other.
        /// </para>
        /// </summary>
        /// <param name="__size">The robot's size, as a multiple of the size the config's capsule is for.</param>
        public void ApplyConfig(float __size = 1f)
        {
            if (_motor == null || _config == null) return;

            _size = __size;
            float __radius = _config.capsuleRadius * __size;
            float __height = _config.capsuleHeight * __size;
            _motor.SetCapsuleDimensions(__radius, __height, __height * 0.5f);
            _motor.StableGroundLayers = _config.standOnLayers;
            _motor.CollidableLayers |= _config.standOnLayers | _config.robotBodyLayers;
        }

        /// <summary>
        /// This frame's steering. Call every Update, with zero to stand still: the last value given is used until
        /// it is replaced.
        /// </summary>
        /// <param name="__worldMove">The way to go, in world space. Length 0 to 1, where 1 is top speed.</param>
        /// <param name="__facing">The way to face, in world space. Zero turns the robot the way it is moving.</param>
        public void SetMoveInput(Vector3 __worldMove, Vector3 __facing)
        {
            __worldMove.y = 0f;
            _moveInput = Vector3.ClampMagnitude(__worldMove, 1f);

            __facing.y = 0f;
            if (__facing.sqrMagnitude > 0.0001f)
            {
                _facingInput = __facing.normalized;
            }
            else
            {
                _facingInput = _moveInput.sqrMagnitude > 0.0001f ? _moveInput.normalized : Vector3.zero;
            }
        }

        /// <summary>Asks for a jump. It happens on the next step if the robot is on the ground, or just was, or lands in time.</summary>
        public void RequestJump()
        {
            _jumpRequested = true;
            _timeSinceJumpRequested = 0f;
        }

        /// <summary>
        /// Launches the robot on a leap from where it stands to come down at <paramref name="__landing"/>: off the ground on
        /// its next step, through the air on one arc whose top stands <paramref name="__apexHeight"/> metres over where it
        /// leaves the ground (and at least a little over where it comes down, if that is higher), and down on the spot
        /// <paramref name="__airTime"/> seconds later, in its own time (<see cref="TimeScale"/>). The pull that brings it down
        /// is worked out for that, in place of the settings' Gravity: a long leap hangs in the air where a jump snaps up and
        /// down. Nothing steers it on the way: no stick, no air drag; it faces the way it was launched. Whatever its body
        /// meets that is too tall to clear still stops it (<see cref="CharacterBodyHull"/>), and a knockback takes over from
        /// it. <see cref="Launched"/> is raised as it leaves the ground, and <see cref="Landed"/> as it comes down, when it
        /// stands for the settings' Recover Time, skidding on by their Landing Skid first. How an NPC robot leaps a line of
        /// pipes (see OctoRobotLeap). False when it cannot: not standing on the ground, knocked back, or climbing.
        /// </summary>
        public bool Launch(Vector3 __landing, float __apexHeight, float __airTime)
        {
            if (_motor == null || _config == null || !_motor.enabled || _networkDriven) return false;
            if (!_motor.GroundingStatus.IsStableOnGround || IsShoved || _climbing || __airTime < 0.05f) return false;

            _launchPending = true;
            _launchLanding = __landing;
            _launchApex = Mathf.Max(LaunchLeastRise * _size, __apexHeight);
            _launchAirTime = __airTime;
            return true;
        }

        /// <summary>
        /// Dashes the robot (the settings' Dash, Pilot tab), as Lokko's dash goes: along <paramref name="__way"/> (flat; zero for
        /// the way it faces), facing the way it goes and turned after the stick as it goes (their Steer), at their Speed times
        /// its top speed where it is (<see cref="TopGroundSpeed"/>) for the first part of their Time
        /// (<see cref="DashHoldShare"/>), then eased down to their Speed After, which it goes on at. Along the ground, up and
        /// down its slopes; through the air level, with Level In The Air. In its own time (<see cref="TimeScale"/>), so slower
        /// and longer in water. What it meets head on stops it there (<see cref="DashStopped"/>); a jump ends it, going on at
        /// Speed After, and a knockback, a flight, a launch or a teleport end it too. <see cref="Dashed"/> is raised from the
        /// next Update. False when it cannot: the setting off, a dash under way or its Cooldown not over, knocked about,
        /// climbing, launched or flown, or in the air with its In The Air dashes used up.
        /// </summary>
        public bool TryDash(Vector3 __way)
        {
            if (_motor == null || _config == null || !_motor.enabled || _networkDriven || !_config.dashOn) return false;
            if (_dashing || _dashCooldownLeft > 0f) return false;
            if (IsShoved || IsKnockedAbout || IsGoingDown || _climbing || _launched || _launchPending || IsFlying) return false;

            bool __inAir = !_motor.GroundingStatus.IsStableOnGround;
            if (__inAir && _airDashes >= _config.dashesInAir) return false;

            __way.y = 0f;
            if (__way.sqrMagnitude < 0.0001f) __way = FacingAfterPendingTurn;

            _dashing = true;
            _dashCount++;
            _dashWay = __way.normalized;
            _dashElapsed = 0f;
            _dashHitOut = Vector3.zero;
            if (__inAir) _airDashes++;

            // It sets off from whatever it was doing on its own: a heavy landing's hold, a leap's push, a jump waiting, its easing.
            _landingStopUntil = float.NegativeInfinity;
            _landingBraking = 0f;
            _leapVelocity = Vector3.zero;
            _jumpRequested = false;
            _groundEase = Vector3.zero;
            _dashedFlag = true;
            return true;
        }

        /// <summary>
        /// Ends a dash under way at once, its Cooldown starting from now, with the speed it has: how the hammer's slam, aim and
        /// throw take the robot over. Nothing without one.
        /// </summary>
        public void StopDash()
        {
            if (_dashing) EndDash();
        }

        /// <summary>
        /// Into a flight (see <see cref="Flight"/>), off the ground or from wherever it is in the air: called by what flies it
        /// as the flight starts. A jump waiting and its coyote time, a leap, a climb, a launch, a carry, a dash and a heavy
        /// landing's hold are all dropped, and it is lifted off the ground it stands on, which the motor would otherwise snap it
        /// back onto.
        /// </summary>
        public void TakeOff()
        {
            if (_motor == null) return;

            StopDash();
            _jumpRequested = false;
            _jumpConsumed = true;
            _timeSinceLastAbleToJump = Mathf.Infinity;
            _leapVelocity = Vector3.zero;
            _inJump = false;
            _climbing = false;
            _launchPending = false;
            _launched = false;
            _carryUntil = float.NegativeInfinity;
            _landingStopUntil = float.NegativeInfinity;
            _landingBraking = 0f;
            _groundEase = Vector3.zero;
            _airTime = 0f;

            if (_motor.GroundingStatus.IsStableOnGround) _motor.ForceUnground(0.1f);
        }

        /// <summary>
        /// Shoves the robot: the velocity is added on the next step, and the robot is lifted off the ground for
        /// it, since a robot held to the ground would have the upward part taken straight back out. In the robot's
        /// own time, as a jump is: slowed by <see cref="TimeScale"/>.
        /// </summary>
        public void AddVelocity(Vector3 __velocity)
        {
            if (_motor == null) return;

            _pendingVelocity += __velocity;
            _motor.ForceUnground(0.1f);
        }

        /// <summary>
        /// Moves the robot over the ground at exactly this velocity, in place of what its stick asks for: how an
        /// NPC is carried through the hop of a stomp. Call it every frame for as long as it is wanted; a moment
        /// after the last call the stick has the robot back. Zero holds it where it stands. No effect in the air.
        /// <para>
        /// With <paramref name="__ridesOver"/>, as through a stomp's hop, it goes over whatever is low enough for its capsule
        /// to ride up over (<see cref="RideOverHeight"/>), a pipe lying on the ground, as a jump would: its drawn body is not
        /// held off it, and it comes down astride it, its feet on the ground either side, where its capsule would have
        /// ridden up and left it standing on top. Walking up to a pipe its body still stops it short; a hop to stomp on
        /// someone just the other side of one, or between two, gets there. Without, held off it as when walking.
        /// </para>
        /// </summary>
        public void SetCarry(Vector3 __velocity, bool __ridesOver = false)
        {
            __velocity.y = 0f;
            _carryVelocity = __velocity;
            _carryUntil = Time.time + CarryHoldTime;
            _carryRidesOver = __ridesOver;
        }

        /// <summary>
        /// Knocks the robot back: it is driven along the ground (or through the air) at <paramref name="__velocity"/>,
        /// level with the ground, slowing to a stop over <paramref name="__time"/> seconds, faster at first and easing out,
        /// whatever its steering and its braking say; it covers a third of speed times time. A punch's knockback: a robot
        /// that only had the speed added would have its braking take it straight back out, and stop within a few metres.
        /// A new shove replaces one under way. Both are in the robot's own time: at a slower <see cref="TimeScale"/> it
        /// goes as far, slower and for longer. Slid up a slope, it goes up it, but rises through the air only on what lifts
        /// it of its own, a knockback's lift: the slope throws it no higher. One a wall stops at speed is reported (<see cref="ShoveStopped"/>), unless
        /// <paramref name="__canSlam"/> is false: a bounce back off a wall never slams into another. A flight under way
        /// (<see cref="Flight"/>) is over, and so is a dash.
        /// </summary>
        public void Shove(Vector3 __velocity, float __time, bool __canSlam = true)
        {
            __velocity.y = 0f;
            if (__velocity.sqrMagnitude < 0.0001f || __time <= 0f) return;

            // Rising of its own only in the air, a jump's say: on the ground, whatever it rises at is the slope's. A shove
            // under way (this one a bounce off a wall it slammed into) has worked out what it rises at of its own; read off
            // its speed, a rebound off a wall on the spiral's road took the rise the road had given it, and flew it 46 m up.
            if (!IsShoved)
            {
                _shoveRise = _motor != null && !_motor.GroundingStatus.IsStableOnGround ? Vector3.Dot(_motor.BaseVelocity, _motor.CharacterUp) : 0f;
            }

            Flight?.Interrupt();
            StopDash();
            _shoveVelocity = __velocity;
            _shoveElapsed = 0f;
            _shoveTime = __time;
            _shoveStopped = !__canSlam;
            _carryUntil = float.NegativeInfinity;
            _leapVelocity = Vector3.zero;
            _climbing = false;

            // Knocked out of a leap it was launched on, or about to be: the knockback has it from here.
            _launchPending = false;
            _launched = false;
        }

        /// <summary>
        /// Turns the robot to face this way, in place of the way its steering asks, at <paramref name="__sharpness"/>
        /// (as the settings' Turn Sharpness): how a punch turns onto what it is thrown at. Call it every frame for as
        /// long as it is wanted; a moment after the last call the steering has the robot back.
        /// </summary>
        public void SetFacingOverride(Vector3 __facing, float __sharpness)
        {
            __facing.y = 0f;
            if (__facing.sqrMagnitude < 0.0001f || __sharpness <= 0f) return;

            _facingOverride = __facing.normalized;
            _facingOverrideSharpness = __sharpness;
            _facingOverrideUntil = Time.time + CarryHoldTime;
        }

        /// <summary>
        /// As <see cref="SetFacingOverride"/>, and it turns it in the air too, on a leap it was launched on, where otherwise it
        /// keeps facing the way it was launched: a leap facing what it leaps at (see <see cref="OctoRobotLeap"/>). Call it
        /// every frame for as long as it is wanted.
        /// </summary>
        public void SetFacingOverrideInAir(Vector3 __facing, float __sharpness)
        {
            __facing.y = 0f;
            if (__facing.sqrMagnitude < 0.0001f || __sharpness <= 0f) return;

            SetFacingOverride(__facing, __sharpness);
            _airFacingUntil = _facingOverrideUntil;
        }

        /// <summary>
        /// Turns the robot about the vertical by <paramref name="__degrees"/> on its next step, to its right for more than
        /// 0, and moves it by <paramref name="__travel"/> along the ground, in place of whatever its steering and its stick
        /// would do: how a turn on the spot turns the robot as far as its animation turns, and moves it exactly as far as
        /// its steps carry it (see OctoRobotAnimationHandler). Call it every frame for as long as the turn lasts, with
        /// nothing on a frame it does not turn; a moment after the last call the steering has the robot back. On the
        /// ground only: in the air the travel is dropped.
        /// </summary>
        public void TurnBy(float __degrees, Vector3 __travel)
        {
            __travel.y = 0f;
            _pendingTurn += __degrees;
            _pendingTravel += __travel;
            _turnByUntil = Time.time + CarryHoldTime;
        }

        /// <summary>
        /// Puts the robot somewhere else, stopped, and out of any flight (<see cref="Flight"/>) or dash, ready to dash again at
        /// once. Call from an Update, never
        /// from inside the motor's own step: the motor keeps its position in a copy of its own for the length of a step and
        /// would write it back.
        /// </summary>
        public void Teleport(Vector3 __position, Quaternion __rotation)
        {
            if (_motor == null) return;

            Flight?.Interrupt();
            _motor.SetPositionAndRotation(__position, __rotation);
            _motor.BaseVelocity = Vector3.zero;

            _pendingVelocity = Vector3.zero;
            _carryUntil = float.NegativeInfinity;
            _gettingOff.Clear();
            _straddling.Clear();
            _facingOverrideUntil = float.NegativeInfinity;
            _airFacingUntil = float.NegativeInfinity;
            _pendingTurn = 0f;
            _pendingTravel = Vector3.zero;
            _turnByUntil = float.NegativeInfinity;
            _shoveTime = 0f;
            _moveInput = Vector3.zero;
            _facingInput = Vector3.zero;
            _jumpRequested = false;
            _jumpConsumed = false;
            _timeSinceLastAbleToJump = 0f;
            _jumpedFlag = false;
            _landedFlag = false;
            _shoveStoppedFlag = false;
            _airTime = 0f;
            _landingStopUntil = float.NegativeInfinity;
            BodyAgainst = Vector3.zero;
            _bodyAgainstUntil = float.NegativeInfinity;
            _leapVelocity = Vector3.zero;
            _inJump = false;
            _climbing = false;
            _airWallTime = float.NegativeInfinity;
            _launchPending = false;
            _launched = false;
            _launchedFlag = false;
            _landingBraking = 0f;
            _groundEase = Vector3.zero;
            _dashing = false;
            _dashCooldownLeft = 0f;
            _airDashes = 0;
            _dashHitOut = Vector3.zero;
            _dashedFlag = false;
            _dashStoppedFlag = false;
        }

        /// <summary>
        /// Online co-op only: starts or stops taking this robot's speed and footing from the network (see
        /// <see cref="SetNetworkState"/>) in place of its character motor's. Set by <see cref="OctoRobot.SetNetworkFollower"/>.
        /// </summary>
        public void SetNetworkDriven(bool __driven)
        {
            _networkDriven = __driven;
            if (!__driven) return;

            _networkVelocity = Vector3.zero;
            _networkGrounded = true;
        }

        /// <summary>How fast the robot goes and whether it stands on the ground, on the machine that runs it.</summary>
        public void SetNetworkState(Vector3 __velocity, bool __grounded)
        {
            _networkVelocity = __velocity;
            _networkGrounded = __grounded;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Update()
        {
            if (_launchedFlag)
            {
                _launchedFlag = false;
                Launched?.Invoke();
            }

            if (_jumpedFlag)
            {
                _jumpedFlag = false;
                Jumped?.Invoke();
            }

            if (_landedFlag)
            {
                _landedFlag = false;
                Landed?.Invoke();
            }

            if (_shoveStoppedFlag)
            {
                _shoveStoppedFlag = false;
                ShoveStopped?.Invoke(_shoveStoppedOut, _shoveStoppedSpeed);
            }

            if (_dashedFlag)
            {
                _dashedFlag = false;
                Dashed?.Invoke();
            }

            if (_dashStoppedFlag)
            {
                _dashStoppedFlag = false;
                DashStopped?.Invoke(_dashStoppedOut, _dashStoppedSpeed);
            }
        }

        #endregion

        #region [ ===== ICharacterController ===== ]

        // ---- Kinematic Character Controller callbacks, in the order the motor calls them each step ----

        public void BeforeCharacterUpdate(float __deltaTime)
        {
        }

        /// <summary>
        /// The motor asking for this step's rotation: eased round towards the facing direction, about the
        /// vertical only, at its turning pace (<see cref="TurnTimeScale"/>, slower in water). A robot never leans.
        /// While it turns on the spot, it is turned by what its animation has turned since the last step
        /// (<see cref="TurnBy"/>), and by nothing else. Dashing, it turns to face the way it dashes, all but at once.
        /// </summary>
        public void UpdateRotation(ref Quaternion __currentRotation, float __deltaTime)
        {
            Vector3 __forward = Vector3.ProjectOnPlane(__currentRotation * Vector3.forward, Vector3.up);
            if (__forward.sqrMagnitude < 0.0001f) __forward = Vector3.forward;
            __forward.Normalize();

            if (_pendingTurn != 0f)
            {
                __forward = Quaternion.AngleAxis(_pendingTurn, Vector3.up) * __forward;
                _pendingTurn = 0f;
            }

            if (Time.time <= _turnByUntil)
            {
                __currentRotation = Quaternion.LookRotation(__forward, Vector3.up);
                return;
            }

            // On a leap it was launched on, it faces the way it was launched all the way down, unless it is being turned in
            // the air on purpose (see SetFacingOverrideInAir): a leap facing the player as it comes down.
            if (_launched)
            {
                if (Time.time <= _airFacingUntil && Time.time <= _facingOverrideUntil)
                {
                    float __toFacing = Vector3.SignedAngle(__forward, _facingOverride, Vector3.up);
                    __forward = Quaternion.AngleAxis(__toFacing * (1f - Mathf.Exp(-_facingOverrideSharpness * TurnPace * __deltaTime)), Vector3.up) * __forward;
                }

                __currentRotation = Quaternion.LookRotation(__forward, Vector3.up);
                return;
            }

            // Dashing, it faces the way it dashes, turned there all but at once, whatever else would turn it.
            if (_dashing)
            {
                float __toWay = Vector3.SignedAngle(__forward, _dashWay, Vector3.up);
                __forward = Quaternion.AngleAxis(__toWay * (1f - Mathf.Exp(-DashTurnSharpness * TurnPace * __deltaTime)), Vector3.up) * __forward;
                __currentRotation = Quaternion.LookRotation(__forward, Vector3.up);
                return;
            }

            // A punch turning onto its target comes first, at its own sharpness. Held by a heavy landing, it stays facing
            // the way it came down.
            bool __overridden = Time.time <= _facingOverrideUntil;
            if (!__overridden && IsLandingStopped)
            {
                __currentRotation = Quaternion.LookRotation(__forward, Vector3.up);
                return;
            }

            // Flown, it turns as heavily as what flies it says.
            Vector3 __facing = __overridden ? _facingOverride : _facingInput;
            float __sharpness = __overridden ? _facingOverrideSharpness : _config.turnSharpness * (IsFlying ? Flight.TurnShare : 1f);

            if (__facing.sqrMagnitude > 0.0001f && __sharpness > 0f)
            {
                // Turned by a share of the angle still to go. Worked out as an angle about the vertical rather
                // than by easing one direction into the other, which for a half turn can swing up and over.
                float __angle = Vector3.SignedAngle(__forward, __facing, Vector3.up);
                float __step = __angle * (1f - Mathf.Exp(-__sharpness * TurnPace * __deltaTime));
                __forward = Quaternion.AngleAxis(__step, Vector3.up) * __forward;
            }

            __currentRotation = Quaternion.LookRotation(__forward, Vector3.up);
        }

        /// <summary>
        /// The motor asking for this step's velocity. On the ground the robot eases towards the speed the stick
        /// asks for, along whatever slope it is on, or goes at the speed it is being carried at, or, turning on the
        /// spot, exactly as far as its steps have carried it (<see cref="TurnBy"/>); in the air the
        /// stick only nudges it and gravity does the rest. Dashing, it goes at the dash's speed (see <see cref="TryDash"/>),
        /// the stick only turning it. Then the jump, and any shove waiting to be added; then whatever
        /// would take its drawn body into a wall or a pipe is taken out (<see cref="CharacterBodyHull"/>, and see
        /// <see cref="DrawnBodyThisStep"/> for which body), but for what a jump is taking it up onto; then whether a jump
        /// leaps (<see cref="TryLeap"/>); and last of all the level's robot fences (<see cref="OctoRobotFence"/>), which
        /// nothing gets the robot past.
        /// <para>
        /// All in the robot's own time (<see cref="TimeScale"/>), as in slow motion: at half the pace, every speed it
        /// gets by itself (a jump, a knockback) is half as fast, every pull on it (gravity, the stick in the air) a
        /// quarter as strong and every easing half as quick, so it goes as high and as far and takes twice as long.
        /// When the pace changes, the speed it has changes with it: one that drops into water slows as it goes in.
        /// The speed the stick gives it is set apart, by <see cref="TopGroundSpeed"/>.
        /// </para>
        /// </summary>
        public void UpdateVelocity(ref Vector3 __currentVelocity, float __deltaTime)
        {
            float __pace = Pace;
            if (!Mathf.Approximately(__pace, _velocityTimeScale))
            {
                __currentVelocity *= __pace / _velocityTimeScale;
                _shoveRise *= __pace / _velocityTimeScale;
                _velocityTimeScale = __pace;
            }

            // This step in the robot's own time, and for a pull (gravity and the like), which goes as the pace squared.
            float __ownDeltaTime = __deltaTime * __pace;
            float __pullDeltaTime = __ownDeltaTime * __pace;

            // Knocked about, it lets go of a ledge it was climbing up onto, and of a leap it was launched on.
            if (_climbing && (IsShoved || IsKnockedAbout || IsGoingDown)) _climbing = false;
            if ((_launched || _launchPending) && (IsKnockedAbout || IsGoingDown))
            {
                _launched = false;
                _launchPending = false;
            }

            // Knocked about, flown, launched or climbing, it is out of a dash.
            if (_dashing && (IsShoved || IsKnockedAbout || IsGoingDown || IsFlying || _launched || _launchPending || _climbing)) EndDash();

            // A leap asked for (see Launch): off the ground this step, if it still stands on it.
            bool __launchedNow = false;
            if (_launchPending)
            {
                _launchPending = false;
                if (_motor.GroundingStatus.IsStableOnGround && !IsShoved) __launchedNow = BeginLaunch(ref __currentVelocity, __pace);
            }

            // One that has had far more than its time in the air (it went off an edge, say) falls as it would from here.
            if (_launched && !__launchedNow && _launchElapsed > _launchAirTime * LaunchGiveUpShare + 0.5f) _launched = false;

            bool __eased = false;
            bool __dashedThisStep = false;

            // Shoved: how fast it rises of its own this step (see _shoveRise). On the ground, none: it rises only as the
            // ground it is slid along does.
            float __shoveOwnRise = 0f;
            if (IsShoved)
            {
                // Knocked back: at the shove's speed, easing out to nothing, along the ground or level through the air,
                // where gravity still pulls it down.
                float __left = 1f - _shoveElapsed / _shoveTime;
                Vector3 __shove = _shoveVelocity * (__pace * __left * __left);
                _shoveElapsed += __ownDeltaTime;

                if (_motor.GroundingStatus.IsStableOnGround)
                {
                    __currentVelocity = _motor.GetDirectionTangentToSurface(__shove, _motor.GroundingStatus.GroundNormal) * __shove.magnitude;
                }
                else
                {
                    // Rising no faster than its own lift has it. A slope the slide meets, in the air or as it leaves the
                    // ground, the motor lays the slide along: that takes it up the slope, but is nothing to fly on. Kept, a
                    // hammer's knock up the spiral's 15 degree road (1400 m/s) gave a robot 334 m/s upwards and its body,
                    // held off the road ahead, went nowhere but straight up, 128 m; off the road's edge it would have flown.
                    __shoveOwnRise = Mathf.Min(Vector3.Dot(__currentVelocity, _motor.CharacterUp), _shoveRise) - _config.gravity * __pullDeltaTime;
                    __currentVelocity = __shove + _motor.CharacterUp * __shoveOwnRise;
                }
            }
            else if (IsFlying)
            {
                // Flown (see Flight): what flies it says how fast it goes, and nothing else steers or pulls on it. Sent up
                // off ground it stands on, it is lifted off it, which the motor would otherwise snap it back onto.
                __currentVelocity = Flight.FlyVelocity(__currentVelocity, _moveInput, __deltaTime, __pace);
                if (_motor.GroundingStatus.IsStableOnGround && Vector3.Dot(__currentVelocity, _motor.CharacterUp) > 0f) _motor.ForceUnground(0.1f);
            }
            else if (__launchedNow)
            {
                // Leaving the ground on a leap: at the speed BeginLaunch has just given it.
            }
            else if (_launched && !_motor.GroundingStatus.IsStableOnGround)
            {
                // On the leap it was launched on: on along the ground as it left it, nothing steering or slowing it, and up
                // and over under the launch's own pull, which brings it down on the spot in its time.
                _launchElapsed += __ownDeltaTime;
                float __up = Vector3.Dot(__currentVelocity, _motor.CharacterUp) - _launchGravity * __pullDeltaTime;
                __currentVelocity = _launchPlanar * __pace + _motor.CharacterUp * __up;
            }
            else if (_climbing)
            {
                // Pulling itself up onto a ledge: up its side, then over the edge (see ClimbVelocity).
                __currentVelocity = ClimbVelocity(__deltaTime, __ownDeltaTime, __pace);
            }
            else if (_dashing)
            {
                // Dashing (see TryDash): at the dash's own speed the way it goes, whatever the stick says but for turning it.
                __currentVelocity = DashVelocity(__currentVelocity, __deltaTime, __ownDeltaTime, __pullDeltaTime, __pace);
                __dashedThisStep = true;
            }
            else if (_motor.GroundingStatus.IsStableOnGround && Time.time <= _turnByUntil)
            {
                // Turning on the spot: exactly as far as its steps have carried it since the last step, and no further.
                __currentVelocity = __deltaTime > 0f
                    ? _motor.GetDirectionTangentToSurface(_pendingTravel, _motor.GroundingStatus.GroundNormal) * (_pendingTravel.magnitude / __deltaTime)
                    : Vector3.zero;
            }
            else if (_motor.GroundingStatus.IsStableOnGround && Time.time <= _carryUntil)
            {
                // Carried: at exactly that speed, laid along the ground, whatever the stick says.
                __currentVelocity = _motor.GetDirectionTangentToSurface(_carryVelocity, _motor.GroundingStatus.GroundNormal) * _carryVelocity.magnitude;
            }
            else if (_motor.GroundingStatus.IsStableOnGround)
            {
                float __speed = __currentVelocity.magnitude;
                Vector3 __groundNormal = _motor.GroundingStatus.GroundNormal;

                // Laid along the slope at the speed it had, so going up or down one costs nothing.
                __currentVelocity = _motor.GetDirectionTangentToSurface(__currentVelocity, __groundNormal) * __speed;

                // Held by a heavy landing, it brakes to a stop where it came down, whatever the stick says.
                Vector3 __inputRight = Vector3.Cross(_moveInput, _motor.CharacterUp);
                Vector3 __inputOnSlope = Vector3.Cross(__groundNormal, __inputRight).normalized * _moveInput.magnitude;
                Vector3 __targetVelocity = IsLandingStopped ? Vector3.zero : __inputOnSlope * TopGroundSpeed;

                if (IsLandingStopped && _landingBraking > 0f)
                {
                    // Down from a leap it was launched on: it skids on, its speed dying away over the settings' Landing Skid.
                    __currentVelocity = Vector3.Lerp(__currentVelocity, Vector3.zero, 1f - Mathf.Exp(-_landingBraking * __ownDeltaTime));
                }
                else if (_config.groundEaseTime > 0f)
                {
                    // Eased (the settings' Ease Starts And Stops): its speed changes gently at first and then with its whole
                    // weight, getting up to speed and coming to a stop alike, as something this heavy does.
                    __currentVelocity = Vector3.SmoothDamp(__currentVelocity, __targetVelocity, ref _groundEase,
                        EaseSmoothShare * _config.groundEaseTime, Mathf.Infinity, __ownDeltaTime);
                    __eased = true;
                }
                else
                {
                    // Getting up to speed is gentler than stopping, which is what gives the robot its weight.
                    float __sharpness = __targetVelocity.sqrMagnitude > 0.01f ? _config.groundAcceleration : _config.groundBraking;
                    __currentVelocity = Vector3.Lerp(__currentVelocity, __targetVelocity, 1f - Mathf.Exp(-__sharpness * __ownDeltaTime));
                }
            }
            else
            {
                // The stick pushed at what it was stood at only a moment after the jump: a leap all the same.
                if (_inJump && _lastJumpFromGround && _leapVelocity == Vector3.zero && _airTime <= LeapLateTime &&
                    __currentVelocity.y > 0f)
                {
                    TryLeap();
                }

                // A leap out of a stop: at least its speed, the way it left, for as long as the stick holds that way. That
                // gives back whatever holding the body off the pipe takes at the start, before the jump lifts it clear.
                if (_leapVelocity != Vector3.zero)
                {
                    Vector3 __leapWay = _leapVelocity.normalized;
                    if (_moveInput.sqrMagnitude > 0.0001f && Vector3.Dot(_moveInput.normalized, __leapWay) >= LeapStickInto)
                    {
                        float __short = _leapVelocity.magnitude - Vector3.Dot(__currentVelocity, __leapWay);
                        if (__short > 0f) __currentVelocity += __leapWay * __short;
                    }
                    else
                    {
                        // Let go, or turned away: an ordinary jump from here on.
                        _leapVelocity = Vector3.zero;
                    }
                }

                if (_moveInput.sqrMagnitude > 0f)
                {
                    // The air speed limit comes down in water as the top speed on the ground does.
                    float __airSpeed = _config.maxAirSpeed * TopSpeedShare;
                    Vector3 __added = _moveInput * (_config.airAcceleration * __pullDeltaTime);
                    Vector3 __planarVelocity = Vector3.ProjectOnPlane(__currentVelocity, _motor.CharacterUp);

                    if (__planarVelocity.magnitude < __airSpeed)
                    {
                        // The stick cannot take it past the air speed limit.
                        Vector3 __limited = Vector3.ClampMagnitude(__planarVelocity + __added, __airSpeed);
                        __added = __limited - __planarVelocity;
                    }
                    else if (Vector3.Dot(__planarVelocity, __added) > 0f)
                    {
                        // Already over the limit, from a knockback say: the stick can steer but not add speed.
                        __added = Vector3.ProjectOnPlane(__added, __planarVelocity.normalized);
                    }

                    // Sliding on something too steep to stand on: the stick cannot push the robot up it.
                    if (_motor.GroundingStatus.FoundAnyGround && Vector3.Dot(__currentVelocity + __added, __added) > 0f)
                    {
                        Vector3 __obstruction = Vector3.Cross(
                            Vector3.Cross(_motor.CharacterUp, _motor.GroundingStatus.GroundNormal),
                            _motor.CharacterUp).normalized;
                        __added = Vector3.ProjectOnPlane(__added, __obstruction);
                    }

                    __currentVelocity += __added;
                }
                else
                {
                    Vector3 __planarVelocity = Vector3.ProjectOnPlane(__currentVelocity, _motor.CharacterUp);
                    Vector3 __slowed = Vector3.MoveTowards(__planarVelocity, Vector3.zero, _config.airDeceleration * __pullDeltaTime);
                    __currentVelocity = __slowed + Vector3.Project(__currentVelocity, _motor.CharacterUp);
                }

                __currentVelocity += Vector3.down * (_config.gravity * __pullDeltaTime);
                __currentVelocity *= 1f / (1f + _config.airDrag * __ownDeltaTime);

                // Up against the side of a ledge it can climb, the stick pushing it in: up onto it.
                if (TryStartClimb(__currentVelocity.y, __pace)) __currentVelocity = ClimbVelocity(__deltaTime, __ownDeltaTime, __pace);
            }

            // Whatever a turn on the spot carried it by has been made, or is dropped: it was not on the ground for it.
            _pendingTravel = Vector3.zero;

            // Not walking under its own stick this step: its easing starts afresh when it next does.
            if (!__eased) _groundEase = Vector3.zero;

            _jumpedThisStep = false;
            _timeSinceJumpRequested += __deltaTime;

            if (_jumpRequested)
            {
                bool __onGround = _motor.GroundingStatus.IsStableOnGround;
                bool __canJump = !_jumpConsumed && (__onGround || _timeSinceLastAbleToJump <= _config.coyoteTime);

                if (__canJump)
                {
                    Vector3 __jumpDirection = _motor.CharacterUp;
                    if (_motor.GroundingStatus.FoundAnyGround && !__onGround)
                    {
                        __jumpDirection = _motor.GroundingStatus.GroundNormal;
                    }

                    // Without this the motor snaps the robot straight back onto the ground it is leaving.
                    _motor.ForceUnground(0.1f);

                    // Out of a dash: the dash is over, and the jump goes on at the speed a dash ends at, not the dash's own.
                    if (_dashing)
                    {
                        EndDash();
                        Vector3 __planar = Vector3.ProjectOnPlane(__currentVelocity, _motor.CharacterUp);
                        __currentVelocity -= __planar - Vector3.ClampMagnitude(__planar, _config.dashSpeedAfter * TopGroundSpeed * __pace);
                    }

                    __currentVelocity += __jumpDirection * (_config.jumpSpeed * __pace) - Vector3.Project(__currentVelocity, _motor.CharacterUp);
                    __shoveOwnRise = Vector3.Dot(__currentVelocity, _motor.CharacterUp);
                    _jumpRequested = false;
                    _jumpConsumed = true;
                    _jumpedThisStep = true;
                    _jumpedFlag = true;
                    _lastJumpFromGround = __onGround;
                    _inJump = true;
                    _jumpedFrom = _motor.TransientPosition;

                    // Whether it leaps is settled once its body has been kept out this step (see TryLeap).
                    _leapVelocity = Vector3.zero;
                }
            }

            if (_pendingVelocity.sqrMagnitude > 0f)
            {
                __currentVelocity += _pendingVelocity * __pace;
                __shoveOwnRise += Vector3.Dot(_pendingVelocity, _motor.CharacterUp) * __pace;
                _pendingVelocity = Vector3.zero;
            }

            // A knockback's lift, or a jump, is its own to rise on through the air.
            if (IsShoved) _shoveRise = __shoveOwnRise;

            // Room beside it for its arms at ease (the settings' Arms Keep Their Room), walking or standing on the ground. Then
            // the body is kept out of walls as ever, so nothing here can put it into one.
            if (_config.armsKeepRoom && ArmRoom.Any && _motor.GroundingStatus.IsStableOnGround && !__launchedNow && !_jumpedThisStep &&
                !IsShoved && !IsKnockedAbout && !IsGoingDown)
            {
                __currentVelocity = KeepArmRoom(__currentVelocity, __pace);
            }

            // What a dash has before anything keeps it out of walls, robots and fences: how much of that they take decides
            // whether what it ran into stops it (see the end).
            Vector3 __beforeKeeps = __currentVelocity;

            // The drawn body kept out of walls and pipes, where the capsule alone lets the shoulders, legs and feet in. The
            // ground it stands on lets it walk up a ramp onto what the ramp leads to, a jump under way up onto what it
            // will get its feet onto, and a stomp's hop over what its capsule rides over.
            CharacterBodyHull __body = DrawnBodyThisStep();
            if (__body != null)
            {
                Vector3 __before = __currentVelocity;

                // Leaving the ground on a leap this step, it is already as good as in the air: what the leap clears does not
                // hold its body back on its way up.
                bool __onGround = _motor.GroundingStatus.IsStableOnGround && !__launchedNow;
                Vector3 __groundNormal = __onGround ? _motor.GroundingStatus.GroundNormal : Vector3.up;
                bool __knocked = IsShoved || IsKnockedAbout || IsGoingDown;
                bool __ridingOver = _carryRidesOver && Time.time <= _carryUntil && !__knocked;
                float __climbTo = _climbing ? _climbOverY
                    : __ridingOver ? _motor.TransientPosition.y + RideOverHeight
                    : __onGround || !_inJump || __knocked ? float.NegativeInfinity
                    : ClimbHeight(__currentVelocity.y, __pace);
                __currentVelocity = __body.KeepOut(_transform, _motor.TransientPosition, _motor.TransientRotation, __currentVelocity,
                    __deltaTime, _size, _config.bodyGap * _size, _config.standOnLayers, _motor.MaxStableSlopeAngle, __groundNormal,
                    __climbTo, __ridingOver || _gettingOff.Count > 0 ? _gettingOff : null, out Vector3 __against);
                KeepStraddling();

                // A leap its body is held off something by in the air: that is not to be leapt, and it falls as an
                // ordinary jump from here on.
                if (_leapVelocity != Vector3.zero && !_motor.GroundingStatus.IsStableOnGround)
                {
                    Vector3 __leapWay = _leapVelocity.normalized;
                    float __was = Vector3.Dot(__before, __leapWay);
                    if (__was - Vector3.Dot(__currentVelocity, __leapWay) > LeapStopCut * __was) _leapVelocity = Vector3.zero;
                }

                if (__against != Vector3.zero)
                {
                    BodyAgainst = __against;
                    _bodyAgainstUntil = Time.time + BodyAgainstHoldTime;

                    // A knockback the wall takes the speed out of, fast enough, is a slam into it: once per shove.
                    float __taken = Vector3.Dot(Vector3.ProjectOnPlane(__currentVelocity - __before, Vector3.up), __against);
                    if (IsShoved && !_shoveStopped && __taken >= Mathf.Max(0.01f, _config.wallSlamFromSpeed * __pace))
                    {
                        _shoveStopped = true;
                        _shoveStoppedFlag = true;
                        _shoveStoppedOut = __against;
                        _shoveStoppedSpeed = __taken / __pace;
                    }
                }
            }

            else
            {
                // No body kept out of anything: nothing to get off either.
                _gettingOff.Clear();
                _straddling.Clear();
            }

            if (Time.time > _bodyAgainstUntil) BodyAgainst = Vector3.zero;

            // A jump off the ground with the body held off something: a leap? Looked at only now, so that what the body met
            // this step counts too, and a jump pressed together with the stick leaps as one pressed after it.
            if (_jumpedThisStep && _lastJumpFromGround) TryLeap();

            // Nor into the drawn body of someone as big as a robot who is not one of these, which reaches well past its capsule.
            IReadOnlyList<IRobotPilot> __pilots = RobotPilotRegistry.Pilots;
            for (int __p = 0; __p < __pilots.Count; __p++)
            {
                if (__pilots[__p] is IRobotSizedTarget __sized)
                {
                    __currentVelocity = __sized.KeepRobotOff(_motor.TransientPosition, _motor.TransientRotation, __currentVelocity, __deltaTime);
                }
            }

            // Last, so that no stick, carry, jump or shove takes the robot past one.
            __currentVelocity = OctoRobotFence.KeepOut(_motor.TransientPosition, _motor.Capsule.radius,
                _motor.Capsule.height, __currentVelocity, __deltaTime);

            // A dash that what it ran into has taken most of its speed out of, or whose capsule met something head on last
            // step, is stopped there: met head on, not glanced along.
            if (__dashedThisStep && _dashing)
            {
                float __was = Vector3.Dot(__beforeKeeps, _dashWay);
                float __taken = __was - Vector3.Dot(__currentVelocity, _dashWay);
                if ((__was > 0.01f && __taken > DashStopCut * __was) || _dashHitOut != Vector3.zero)
                {
                    _dashStoppedOut = _dashHitOut != Vector3.zero ? _dashHitOut : BodyAgainst != Vector3.zero ? BodyAgainst : -_dashWay;
                    _dashStoppedSpeed = Mathf.Max(0f, __was) / __pace;
                    _dashStoppedFlag = true;
                    EndDash();
                }
            }
        }

        /// <summary>
        /// How far a dash <paramref name="__elapsed"/> into it, in its own time, has eased from its full speed to its Speed After:
        /// 0 for its first part (<see cref="DashHoldShare"/>), then smoothly to 1 at its end.
        /// </summary>
        private float DashEase(float __elapsed)
        {
            float __share = Mathf.Clamp01(__elapsed / Mathf.Max(0.01f, _config.dashTime));
            return __share <= DashHoldShare ? 0f : Mathf.SmoothStep(0f, 1f, (__share - DashHoldShare) / (1f - DashHoldShare));
        }

        /// <summary>
        /// A step of a dash (see <see cref="TryDash"/>): turned after the stick by up to the settings' Steer, on at its speed
        /// this far into it, laid along the ground it stands on, or through the air level with Level In The Air (falling as ever
        /// without). Over once its Time is up, on the speed it ends at.
        /// </summary>
        private Vector3 DashVelocity(Vector3 __velocity, float __deltaTime, float __ownDeltaTime, float __pullDeltaTime, float __pace)
        {
            if (_moveInput.sqrMagnitude > 0.0001f && _config.dashSteer > 0f)
            {
                Vector3 __turned = Vector3.RotateTowards(_dashWay, _moveInput.normalized, _config.dashSteer * Mathf.Deg2Rad * TurnPace * __deltaTime, 0f);
                __turned.y = 0f;
                if (__turned.sqrMagnitude > 0.0001f) _dashWay = __turned.normalized;
            }

            _dashElapsed += __ownDeltaTime;
            float __top = TopGroundSpeed;
            float __speed = Mathf.Lerp(_config.dashSpeed * __top, _config.dashSpeedAfter * __top, DashEase(_dashElapsed)) * __pace;
            if (_dashElapsed >= _config.dashTime) EndDash();

            if (_motor.GroundingStatus.IsStableOnGround)
            {
                return _motor.GetDirectionTangentToSurface(_dashWay, _motor.GroundingStatus.GroundNormal) * __speed;
            }

            float __up = _config.dashLevelInAir ? 0f : Vector3.Dot(__velocity, _motor.CharacterUp) - _config.gravity * __pullDeltaTime;
            return _dashWay * __speed + _motor.CharacterUp * __up;
        }

        /// <summary>The dash is over: its Cooldown starts, in the robot's own time.</summary>
        private void EndDash()
        {
            _dashing = false;
            _dashHitOut = Vector3.zero;
            _dashCooldownLeft = _config != null ? _config.dashCooldown : 0f;
        }

        /// <summary>
        /// Off the ground on the leap asked for (see <see cref="Launch"/>): works out its arc from where it stands on this
        /// step, and gives it the speed it leaves the ground at. Up at v, pulled down at g, it is at its top, v² / 2g up,
        /// after v / g, and down at the height it lands at a while later; g is what makes the two add up to its time in the
        /// air for the top asked for. Its speed along the ground is the way across over that time, the same all the way.
        /// </summary>
        private bool BeginLaunch(ref Vector3 __currentVelocity, float __pace)
        {
            Vector3 __feet = _motor.TransientPosition;
            Vector3 __across = _launchLanding - __feet;
            float __rise = Vector3.Dot(__across, _motor.CharacterUp);
            __across = Vector3.ProjectOnPlane(__across, _motor.CharacterUp);

            // Its top over the higher of the two ends, by a little at least.
            float __apex = Mathf.Max(_launchApex, __rise + LaunchLeastRise * _size);
            float __roots = Mathf.Sqrt(2f * __apex) + Mathf.Sqrt(2f * Mathf.Max(0.01f, __apex - __rise));
            _launchGravity = __roots * __roots / (_launchAirTime * _launchAirTime);
            float __up = Mathf.Sqrt(2f * _launchGravity * __apex);
            _launchPlanar = __across / _launchAirTime;
            _launchElapsed = 0f;
            _launched = true;
            _launchedFlag = true;

            // In the air of its own doing, for what its body may clear on the way (see ClimbHeight), and nothing else has
            // it meanwhile: no jump waiting, no carry, no landing still holding it.
            _inJump = true;
            _lastJumpFromGround = true;
            _jumpedFrom = __feet;
            _jumpRequested = false;
            _jumpConsumed = true;
            _leapVelocity = Vector3.zero;
            _carryUntil = float.NegativeInfinity;
            _landingStopUntil = float.NegativeInfinity;
            _landingBraking = 0f;

            // Without this the motor snaps the robot straight back onto the ground it is leaving.
            _motor.ForceUnground(0.1f);
            __currentVelocity = _launchPlanar * __pace + _motor.CharacterUp * (__up * __pace);
            return true;
        }

        /// <summary>The pull on it in the air, in metres per second per second at a pace of 1: the settings' Gravity, or on a leap it was launched on, that leap's own.</summary>
        private float GravityNow => _launched ? _launchGravity : _config.gravity;

        /// <summary>
        /// Held off something the stick pushes it into as it jumps off the ground, a pipe or the side of a platform, or stood
        /// right at it (see <see cref="OctoRobotConfig.heldJumpSpeed"/>): it leaps at the speed the stick asks for, as it
        /// would be going had it not been stopped, rather than hopping on the spot, if its jump can take it over that or up
        /// onto it. From the next step, in the air. Looked at from where its feet left the ground (<see cref="_jumpedFrom"/>),
        /// for the stick may come a moment after the jump.
        /// </summary>
        private void TryLeap()
        {
            if (_config.heldJumpSpeed <= 0f || _moveInput.sqrMagnitude < 0.0001f) return;

            Vector3 __way = _moveInput.normalized;
            bool __held = BodyAgainst != Vector3.zero && Vector3.Dot(__way, -BodyAgainst) >= LeapStickInto;
            if (!__held && !StandsAt(_jumpedFrom, __way)) return;
            if (!CanLeapOver(_jumpedFrom, __way)) return;

            _leapVelocity = _moveInput * (TopGroundSpeed * _config.heldJumpSpeed);
        }

        /// <summary>
        /// Whether something stands right in front of its body, stood at <paramref name="__feet"/>, the way
        /// <paramref name="__way"/> points, taller than a step: in the way of its capsule no further off than its drawn body
        /// reaches, and <see cref="LeapStoodAt"/> more.
        /// </summary>
        private bool StandsAt(Vector3 __feet, Vector3 __way)
        {
            CharacterBodyHull __body = _config.bodyShape;
            if (__body == null || !__body.HasShape) return false;

            float __reach = __body.FarthestReach(_size, _config.bodyGap * _size) - _motor.Capsule.radius + LeapStoodAt * _size;
            if (__reach <= 0f) return false;

            Vector3 __from = __feet + Vector3.up * (CharacterBodyHull.StepAllowance * _size);
            int __count = _motor.CharacterCollisionsSweep(__from, _motor.TransientRotation, __way, __reach, out _, _climbHits);
            for (int __i = 0; __i < __count; __i++)
            {
                if (!IsGround(_climbHits[__i].normal)) return true;
            }

            return false;
        }

        /// <summary>Whether a surface facing <paramref name="__normal"/> is ground it can stand on.</summary>
        private bool IsGround(Vector3 __normal)
        {
            return Vector3.Angle(__normal, _motor.CharacterUp) <= _motor.MaxStableSlopeAngle;
        }

        /// <summary>
        /// Whether a jump from <paramref name="__feet"/> going <paramref name="__way"/> can leap over what it is held off, or up
        /// onto it: nothing stands in the way of its body, as measured, higher than it can climb (<see cref="ReachHeight"/>),
        /// out to <see cref="LeapLookAhead"/> past its reach. A wall does.
        /// </summary>
        private bool CanLeapOver(Vector3 __feet, Vector3 __way)
        {
            CharacterBodyHull __body = _config.bodyShape;
            if (__body == null || !__body.HasShape || _config.gravity <= 0f) return false;

            return !__body.AnySolidAbove(_transform, __feet, __way, _size, _config.bodyGap * _size,
                ReachHeight, LeapLookAhead * _size, _config.standOnLayers);
        }

        /// <summary>How high a jump lifts its feet, in metres: the same at any pace (<see cref="TimeScale"/>).</summary>
        private float JumpHeight => _config.gravity > 0f ? _config.jumpSpeed * _config.jumpSpeed / (2f * _config.gravity) : 0f;

        /// <summary>
        /// Whether its body is still getting off something a stomp's hop took it over, a pipe it came down astride (see
        /// <see cref="SetCarry"/>): true until it is clear of it.
        /// </summary>
        public bool IsGettingOff => _gettingOff.Count > 0;

        /// <summary>
        /// How high above its feet an edge may stand for its capsule's round bottom to ride up onto it by itself, in metres:
        /// where the bottom meets it at the steepest slope it can stand on. A pipe on the ground is lower.
        /// </summary>
        private float RideOverHeight => _motor.Capsule.radius * (1f - Mathf.Cos(_motor.MaxStableSlopeAngle * Mathf.Deg2Rad));

        /// <summary>
        /// Of what it is getting off (<see cref="_gettingOff"/>), what its capsule goes through: what is narrower than the
        /// capsule (<see cref="NarrowestWidth"/>), which the capsule could only have perched on top of, its feet in the air
        /// either side, where the robot's legs straddle it. What is wider, a low platform, it stands on.
        /// </summary>
        private void KeepStraddling()
        {
            for (int __i = _straddling.Count - 1; __i >= 0; __i--)
            {
                if (!_gettingOff.Contains(_straddling[__i])) _straddling.RemoveAt(__i);
            }

            float __across = 2f * _motor.Capsule.radius;
            for (int __i = 0; __i < _gettingOff.Count; __i++)
            {
                Collider __thing = _gettingOff[__i];
                if (__thing != null && !_straddling.Contains(__thing) && NarrowestWidth(__thing) < __across) _straddling.Add(__thing);
            }
        }

        /// <summary>
        /// How narrow <paramref name="__collider"/> is seen from above, in metres, across its narrowest way: of the box its
        /// mesh or box fills, turned and scaled with it, or of its bounds for anything else. A pipe lying on the ground is as
        /// narrow as it is round, whichever way it lies.
        /// </summary>
        private static float NarrowestWidth(Collider __collider)
        {
            Bounds __local;
            if (__collider is MeshCollider __mesh && __mesh.sharedMesh != null) __local = __mesh.sharedMesh.bounds;
            else if (__collider is BoxCollider __box) __local = new Bounds(__box.center, __box.size);
            else return Mathf.Min(__collider.bounds.size.x, __collider.bounds.size.z);

            // Seen from above, the box is its three edges laid end to end, and it is narrowest straight across one of them.
            Transform __turn = __collider.transform;
            Vector3 __size = __local.size;
            Vector3 __a = __turn.TransformVector(new Vector3(__size.x, 0f, 0f));
            Vector3 __b = __turn.TransformVector(new Vector3(0f, __size.y, 0f));
            Vector3 __c = __turn.TransformVector(new Vector3(0f, 0f, __size.z));

            float __narrowest = float.MaxValue;
            __narrowest = Mathf.Min(__narrowest, WidthAcross(__a, __a, __b, __c));
            __narrowest = Mathf.Min(__narrowest, WidthAcross(__b, __a, __b, __c));
            __narrowest = Mathf.Min(__narrowest, WidthAcross(__c, __a, __b, __c));
            return __narrowest;
        }

        /// <summary>How wide, seen from above, the box with edges <paramref name="__a"/>, <paramref name="__b"/> and <paramref name="__c"/> is straight across <paramref name="__edge"/>.</summary>
        private static float WidthAcross(Vector3 __edge, Vector3 __a, Vector3 __b, Vector3 __c)
        {
            var __across = new Vector2(-__edge.z, __edge.x);
            if (__across.sqrMagnitude < 0.0001f) return float.MaxValue;

            __across.Normalize();
            return Mathf.Abs(__across.x * __a.x + __across.y * __a.z) +
                   Mathf.Abs(__across.x * __b.x + __across.y * __b.z) +
                   Mathf.Abs(__across.x * __c.x + __across.y * __c.z);
        }

        /// <summary>
        /// How high above the ground it jumps from the top of a ledge may be for it to get up onto it, in metres: its jump,
        /// and the settings' Climb Up Reach (see <see cref="TryStartClimb"/>).
        /// </summary>
        private float ReachHeight => JumpHeight + _config.climbReach * _size;

        /// <summary>
        /// Rising at <paramref name="__upSpeed"/> metres a second, at <paramref name="__pace"/> (gravity pulls as the pace
        /// squared), how high in the world its feet will get before it comes down: where they are, if it is not rising.
        /// </summary>
        private float FeetPeak(float __upSpeed, float __pace)
        {
            float __feet = _motor.TransientPosition.y;
            float __pull = GravityNow * __pace * __pace;
            if (__upSpeed <= 0f || __pull <= 0f) return __feet;

            return __feet + __upSpeed * __upSpeed / (2f * __pull);
        }

        /// <summary>
        /// In the air from a jump, how high in the world the top of a ledge may be for it to get up onto it this jump: as high
        /// as its feet will get (<see cref="FeetPeak"/>), and the settings' Climb Up Reach more. Its drawn body is not held
        /// off what stands no higher (see <see cref="CharacterBodyHull"/>): that is the capsule's, which lands on it, or meets
        /// its side and climbs it (<see cref="TryStartClimb"/>).
        /// </summary>
        private float ClimbHeight(float __upSpeed, float __pace)
        {
            return FeetPeak(__upSpeed, __pace) + _config.climbReach * _size;
        }

        /// <summary>
        /// In the air from a jump of its own, its capsule up against the side of something the stick pushes it into (see
        /// <see cref="OnMovementHit"/>), whose top this jump takes its feet up to, or to within the settings' Climb Up Reach
        /// (<see cref="ClimbHeight"/>), with room for it on top: it pulls itself up onto it (<see cref="ClimbVelocity"/>),
        /// as a character in a game climbs a ledge it jumps at, rather than slide back down its side for having got there a
        /// little low, or at the very top of its jump with no time left to get across the edge. Then this is a climb.
        /// </summary>
        private bool TryStartClimb(float __upSpeed, float __pace)
        {
            if (_climbing || !_inJump || _config.climbReach <= 0f || _airWallCollider == null) return false;
            if (Time.time > _airWallTime + ClimbWallHoldTime) return false;
            if (IsShoved || IsKnockedAbout || IsGoingDown) return false;
            if (_moveInput.sqrMagnitude < 0.01f || Vector3.Dot(_moveInput.normalized, -_airWallOut) < LeapStickInto) return false;

            Vector3 __feet = _motor.TransientPosition;
            Vector3 __in = -_airWallOut;
            if (!LedgeTop(_airWallCollider, _airWallPoint, __in, __feet.y, ClimbHeight(__upSpeed, __pace), out float __top)) return false;

            // Its feet over it already: a landing, the capsule's.
            if (__top <= __feet.y) return false;

            float __overY = __top + ClimbLift * _size;
            var __over = new Vector3(__feet.x, __overY, __feet.z);
            Vector3 __onto = new Vector3(_airWallPoint.x, __overY, _airWallPoint.z) + __in * (_motor.Capsule.radius * ClimbOnto);
            Vector3 __across = __onto - __over;
            __across.y = 0f;

            // Room for it: up its side, across the edge, and on the top.
            Quaternion __turn = _motor.TransientRotation;
            if (_motor.CharacterCollisionsSweep(__feet, __turn, Vector3.up, __overY - __feet.y, out _, _climbHits) > 0) return false;
            if (__across.sqrMagnitude > 0.0001f &&
                _motor.CharacterCollisionsSweep(__over, __turn, __across.normalized, __across.magnitude, out _, _climbHits) > 0) return false;
            if (_motor.CharacterCollisionsOverlap(__onto, __turn, _climbOverlaps) > 0) return false;

            _climbing = true;
            _climbOverY = __overY;
            _climbOnto = __onto;
            _climbTime = 0f;
            _leapVelocity = Vector3.zero;
            return true;
        }

        /// <summary>
        /// The top of <paramref name="__ledge"/> just in from <paramref name="__point"/>, a point on its side, going
        /// <paramref name="__in"/>: a height in the world no higher than <paramref name="__highest"/>, and something it can
        /// stand on. False where it stands higher there, or its top is too steep.
        /// </summary>
        private bool LedgeTop(Collider __ledge, Vector3 __point, Vector3 __in, float __feetY, float __highest, out float __top)
        {
            __top = 0f;
            Vector3 __spot = __point + __in * (ClimbTopLookIn * _size);
            float __from = __highest + _motor.Capsule.radius;

            var __down = new Ray(new Vector3(__spot.x, __from, __spot.z), Vector3.down);
            if (!__ledge.Raycast(__down, out RaycastHit __hit, __from - __feetY + _motor.Capsule.radius)) return false;
            if (__hit.point.y > __highest || !IsGround(__hit.normal)) return false;

            __top = __hit.point.y;
            return true;
        }

        /// <summary>
        /// This step of a climb up onto a ledge (see <see cref="TryStartClimb"/>): straight up its side at the speed it jumps
        /// at until its feet are just over the top, then across the edge onto the top at its top speed on the ground, kept
        /// level. Then it lets go, and lands. Given up after <see cref="ClimbMaxTime"/>, falling as it would.
        /// </summary>
        private Vector3 ClimbVelocity(float __deltaTime, float __ownDeltaTime, float __pace)
        {
            _climbTime += __ownDeltaTime;
            Vector3 __feet = _motor.TransientPosition;
            if (_climbTime > ClimbMaxTime || __deltaTime <= 0f)
            {
                _climbing = false;
                return Vector3.zero;
            }

            if (__feet.y < _climbOverY - 0.01f * _size)
            {
                return Vector3.up * Mathf.Min(_config.jumpSpeed * __pace, (_climbOverY - __feet.y) / __deltaTime);
            }

            Vector3 __across = _climbOnto - __feet;
            __across.y = 0f;
            float __left = __across.magnitude;
            if (__left < 0.05f * _size)
            {
                _climbing = false;
                return Vector3.zero;
            }

            float __speed = Mathf.Min(TopGroundSpeed * __pace, __left / __deltaTime);
            Vector3 __velocity = __across / __left * __speed;
            __velocity.y = (_climbOverY - __feet.y) / __deltaTime;
            return __velocity;
        }

        /// <summary>
        /// Keeps room beside the robot for its arms at ease (<see cref="ArmRoom"/>, the settings' Arms Keep Their Room). Up
        /// against something at one arm only, it is not let any closer to it, out from it (walking into a wall at a slant, it
        /// slides along it instead), and it eases off one it is already too close to, over <see cref="ArmRoomTime"/>, no
        /// faster than <see cref="MostArmRoomShare"/> of its top speed. Up against something at both arms (within
        /// <see cref="ArmRoomHoldTime"/> of each other), a doorway, a gap narrower than its arms or a round room narrowing to
        /// its door, it is held halfway between across its own side-to-side axis only, and walks on as it was going, its arms
        /// tucked in alike where they must be: kept off the slanting walls of the Robot Building's narrowing end each way, it
        /// was slowed to a third of its walk and weaved. A wall only ahead of an arm asks for no room (see
        /// CharacterArmGuard.Room): a wall ahead is its body's business, and the arm's tuck.
        /// </summary>
        private Vector3 KeepArmRoom(Vector3 __velocity, float __pace)
        {
            CharacterArmGuard.ArmRoom __room = ArmRoom;
            Vector3 __left = __room.forLeftArm, __right = __room.forRightArm;
            // On the robot's own time, as everything it does: slowed in water as its walk is.
            float __rate = __pace / ArmRoomTime;
            float __most = MostArmRoomShare * TopGroundSpeed * __pace;

            float __now = Time.time;
            if (__left != Vector3.zero) _leftArmRoomAt = __now;
            if (__right != Vector3.zero) _rightArmRoomAt = __now;
            if (__now - _leftArmRoomAt <= ArmRoomHoldTime && __now - _rightArmRoomAt <= ArmRoomHoldTime)
            {
                // Between two sides: halfway, as far off the one as the other. Each arm asks for room in across the body
                // from its own side (CharacterArmGuard.RoomSideShare), so the two always pull opposite ways across it.
                Vector3 __side = Vector3.ProjectOnPlane(_motor.TransientRotation * Vector3.right, _motor.CharacterUp).normalized;
                float __move = (Vector3.Dot(__left, __side) + Vector3.Dot(__right, __side)) * 0.5f;
                float __along = Vector3.Dot(__velocity, __side);
                return __velocity + __side * (Mathf.Clamp(__move * __rate, -__most, __most) - __along);
            }

            return KeepOffForArm(__velocity, __left != Vector3.zero ? __left : __right, __rate, __most);
        }

        /// <summary>
        /// For <see cref="KeepArmRoom"/>: going out from a wall one arm is too close to (<paramref name="__step"/>, the step
        /// that arm needs) at least as fast as easing off it takes, the rest of the way it is going as it was.
        /// </summary>
        private static Vector3 KeepOffForArm(Vector3 __velocity, Vector3 __step, float __rate, float __most)
        {
            float __length = __step.magnitude;
            Vector3 __out = __step / __length;
            float __along = Vector3.Dot(__velocity, __out);
            float __wanted = Mathf.Min(__length * __rate, __most);
            return __along < __wanted ? __velocity + __out * (__wanted - __along) : __velocity;
        }

        /// <summary>
        /// Which of the robot's drawn bodies is kept out of walls this step. With the settings' Keep Body Out Of Walls: the
        /// body as measured over its idle and its walk (the settings' Body Shape), whatever it is doing, reeling and knocked
        /// back included, even when a knockback lifts it off its feet (its back bends off a wall it leans into: the
        /// animation handler's business); in the air from a jump or a fall, the body as it is posed (<see cref="PoseHull"/>),
        /// as a jump draws the legs up under it, so it jumps onto a ledge or over a pipe where its walking stride would
        /// catch; and going down, as posed, with Body Out When Knocked Back. Without Keep Body Out Of Walls, the body as
        /// posed while it is knocked about or shoved, with Body Out When Knocked Back, and nothing otherwise. Null for none.
        /// With <see cref="BodyKeptOutOfWalls"/> switched off, as without Keep Body Out Of Walls.
        /// </summary>
        private CharacterBodyHull DrawnBodyThisStep()
        {
            bool __posed = PoseHull != null && PoseHull.HasShape;

            if (_config.keepBodyOutOfWalls && BodyKeptOutOfWalls)
            {
                if (__posed && _config.bodyOutOfWallsWhenKnockedBack && IsGoingDown) return PoseHull;
                if (__posed && !_motor.GroundingStatus.IsStableOnGround && !IsShoved && !IsKnockedAbout) return PoseHull;
                return _config.bodyShape;
            }

            return __posed && _config.bodyOutOfWallsWhenKnockedBack && (IsKnockedAbout || IsShoved) ? PoseHull : null;
        }

        /// <summary>
        /// Coming down onto ground it can stand on: raised as <see cref="Landed"/> from the next Update. After a jump or a
        /// fall (<see cref="HardLandingAirTime"/> in the air or more) it stands where it came down for the settings' Stop On
        /// Landing, as the Coop Robot does: a heavy landing. It can still jump meanwhile.
        /// </summary>
        public void PostGroundingUpdate(float __deltaTime)
        {
            if (!_motor.GroundingStatus.IsStableOnGround || _motor.LastGroundingStatus.IsStableOnGround) return;

            bool __fromLaunch = _launched;
            _landedFlag = true;
            _lastAirTime = _airTime;
            _airTime = 0f;
            _leapVelocity = Vector3.zero;
            _inJump = false;
            _climbing = false;
            _launched = false;
            _launchPending = false;
            _landingBraking = 0f;
            LandedFromLaunch = __fromLaunch;

            if (_lastAirTime < HardLandingAirTime || _config == null) return;

            // Down from a leap it was launched on, it stands for the settings' Recover Time, skidding on first by their
            // Landing Skid: its speed along the ground dies away at the rate that takes it that far.
            float __stop = __fromLaunch ? Mathf.Max(_config.landingStopTime, _config.leapRecoverTime) : _config.landingStopTime;
            if (__stop > 0f) _landingStopUntil = Time.time + __stop / Pace;

            if (__fromLaunch && _config.leapLandingSkid > 0f)
            {
                float __speed = Vector3.ProjectOnPlane(_motor.BaseVelocity, _motor.CharacterUp).magnitude / Pace;
                _landingBraking = __speed / (_config.leapLandingSkid * _size);
            }
        }

        public void AfterCharacterUpdate(float __deltaTime)
        {
            // A jump asked for too long ago is dropped, so it does not go off on some later landing.
            if (_jumpRequested && _timeSinceJumpRequested > _config.jumpBufferTime)
            {
                _jumpRequested = false;
            }

            // The dash's Cooldown runs in its own time; on the ground again, it has its dashes in the air back.
            if (_dashCooldownLeft > 0f) _dashCooldownLeft = Mathf.Max(0f, _dashCooldownLeft - __deltaTime * Pace);

            if (_motor.GroundingStatus.IsStableOnGround)
            {
                if (!_jumpedThisStep) _jumpConsumed = false;
                _timeSinceLastAbleToJump = 0f;
                _airTime = 0f;
                _airDashes = 0;
            }
            else
            {
                // Flown, it is not falling: the time in the air that makes a landing a heavy one starts as the flight ends.
                _timeSinceLastAbleToJump += __deltaTime;
                _airTime = IsFlying ? 0f : _airTime + __deltaTime * Pace;
            }
        }

        /// <summary>
        /// What the robot's capsule is stopped by: level geometry and other robots' bodies. Not its own parts
        /// (the climbing colliders of a parked robot stand inside its capsule), and not anything else on the
        /// config's Robot Body Layers, so crabs and the octopus on foot never hold a robot up.
        /// </summary>
        public bool IsColliderValidForCollisions(Collider __coll)
        {
            if (__coll.transform.IsChildOf(_transform)) return false;

            // What a stomp's hop is taking it over, or it is getting down off, if narrower than the capsule: the capsule goes
            // through it as its legs straddle it, rather than riding up onto it and standing on top with its feet in the air.
            if (_straddling.Count > 0 && _straddling.Contains(__coll)) return false;

            int __layerBit = 1 << __coll.gameObject.layer;
            if (_config != null && (_config.robotBodyLayers.value & __layerBit) != 0 && !OctoRobot.IsRobotBody(__coll)) return false;

            return true;
        }

        public void OnGroundHit(Collider __hitCollider, Vector3 __hitNormal, Vector3 __hitPoint, ref HitStabilityReport __hitStabilityReport)
        {
        }

        public void OnMovementHit(Collider __hitCollider, Vector3 __hitNormal, Vector3 __hitPoint, ref HitStabilityReport __hitStabilityReport)
        {
            // Something its capsule meets head on in a dash, on the ground or in the air: the dash is stopped there on the next
            // step (see UpdateVelocity). Not what it can stand on, nor a step it rides up.
            if (_dashing && __hitCollider != null && !__hitStabilityReport.IsStable && !__hitStabilityReport.ValidStepDetected)
            {
                Vector3 __flat = Vector3.ProjectOnPlane(__hitNormal, _motor.CharacterUp);
                if (__flat.sqrMagnitude > 0.01f && Vector3.Dot(__flat.normalized, _dashWay) < -DashHeadOn) _dashHitOut = __flat.normalized;
            }

            // A wall its capsule runs into in the air: what a climb up onto a ledge starts from (see TryStartClimb).
            if (_motor.GroundingStatus.IsStableOnGround || __hitStabilityReport.IsStable || __hitCollider == null) return;

            Vector3 __out = Vector3.ProjectOnPlane(__hitNormal, _motor.CharacterUp);
            if (__out.sqrMagnitude < 0.01f) return;

            _airWallOut = __out.normalized;
            _airWallPoint = __hitPoint;
            _airWallCollider = __hitCollider;
            _airWallTime = Time.time;
        }

        public void ProcessHitStabilityReport(Collider __hitCollider, Vector3 __hitNormal, Vector3 __hitPoint, Vector3 __atCharacterPosition, Quaternion __atCharacterRotation, ref HitStabilityReport __hitStabilityReport)
        {
        }

        public void OnDiscreteCollisionDetected(Collider __hitCollider)
        {
        }

        #endregion
    }
}
