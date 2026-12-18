using System;
using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;

namespace Arena.Refactor
{
    public enum PlayerMovementState
    {
        Default,
        Sliding,
        WallRunning,
        LedgeHanging,
        LedgeClimbing,
        Dashing,
        Grappling,
    }

    public enum InputHoldMode
    {
        Hold,
        Toggle,
    }

    /// <summary>
    /// Everything the character needs from the player for one frame. Built by PlayerController.
    /// </summary>
    public struct PlayerCharacterControllerInputs
    {
        public float MoveAxisForward;
        public float MoveAxisRight;
        public Quaternion CameraRotation;
        public bool JumpDown;
        public bool JumpHeld;
        public bool SprintDown;
        public bool SprintHeld;
        /// <summary>True while something else (aiming, reloading, firing...) forbids sprinting.</summary>
        public bool SprintBlocked;
        public bool CrouchDown;
        public bool CrouchHeld;
        public bool DashDown;
    }

    /// <summary>
    /// First-person walker driven by the Kinematic Character Controller motor.
    /// Built the same way as the KCC walkthrough controllers: inputs are cached in SetInputs, state transitions
    /// happen in BeforeCharacterUpdate, and velocity/rotation are only ever written in their motor callbacks.
    /// </summary>
    public class PlayerCharacterController : MonoBehaviour, ICharacterController, ILaunchable
    {
        #region Settings

        [Header("References")]
        public KinematicCharacterMotor Motor;
        [Tooltip("Eye point. The arms and first-person camera follow it; its height animates with crouching.")]
        public Transform CameraFollowPoint;

        [Header("Ground Movement")]
        public float WalkSpeed = 7f;
        public float CrouchSpeed = 3.5f;
        [Tooltip("How quickly ground velocity converges to the target velocity.")]
        public float GroundMovementSharpness = 15f;
        [Range(0f, 1f)] public float SidewaysSpeedMultiplier = 1f;
        [Range(0f, 1f)] public float BackwardsSpeedMultiplier = 1f;

        [Header("Sprint")]
        public float SprintSpeed = 11f;
        public InputHoldMode SprintMode = InputHoldMode.Hold;
        [Tooltip("Sprinting needs forward input, and is cancelled by moving backwards or purely sideways.")]
        public bool SprintRequiresForwardInput = true;

        [Header("Crouch")]
        public InputHoldMode CrouchMode = InputHoldMode.Hold;
        public bool AllowCrouchInAir = false;
        public float CapsuleRadius = 0.5f;
        public float StandingCapsuleHeight = 2f;
        public float CrouchedCapsuleHeight = 1.1f;
        public float StandingEyeHeight = 1.7f;
        public float CrouchedEyeHeight = 0.9f;
        [Tooltip("How quickly the eye height follows crouching.")]
        public float EyeHeightSharpness = 12f;

        [Header("Air Movement")]
        [Tooltip("How fast you turn your momentum towards the input direction in the air, in degrees per second. " +
                 "Turning never changes speed, so this is the main 'air control' knob and doesn't affect jump distance.")]
        public float AirTurnRate = 240f;
        [Tooltip("How fast input adds speed in the air. Speed can only be added up to the air speed cap.")]
        public float AirAcceleration = 25f;
        [Tooltip("Air speed cap for jumps from a standstill or walk. Faster jumps keep (but can't exceed) their take-off speed, " +
                 "so raising Air Acceleration doesn't make running jumps travel further.")]
        public float MaxAirMoveSpeed = 9f;
        [Tooltip("Input pointing more than this many degrees away from your momentum brakes instead of turning.")]
        [Range(90f, 180f)] public float AirBrakeAngle = 135f;
        [Tooltip("How fast pulling back against your momentum slows you down in the air.")]
        public float AirBrakeDeceleration = 20f;
        public float AirDrag = 0.1f;
        public Vector3 Gravity = new Vector3(0f, -30f, 0f);
        [Tooltip("Gravity multiplier while falling. Above 1 makes jumps snappier.")]
        public float FallGravityMultiplier = 1.4f;

        [Header("Jump")]
        public float JumpHeight = 1.6f;
        [Tooltip("Extra jumps available in the air. 1 = double jump.")]
        public int MaxAirJumps = 1;
        public float AirJumpHeight = 1.3f;
        [Tooltip("Grace period after walking off a ledge during which a ground jump still works.")]
        public float CoyoteTime = 0.12f;
        [Tooltip("A jump pressed this long before landing still fires on landing.")]
        public float JumpBufferTime = 0.15f;
        [Tooltip("Upward speed is multiplied by this when jump is released early. 1 disables variable jump height.")]
        [Range(0f, 1f)] public float JumpCutMultiplier = 0.5f;
        public bool AllowJumpWhileCrouched = true;

        [Header("Bunny Hop")]
        public bool EnableBunnyHop = true;
        [Tooltip("Jumping within this many seconds of landing counts as a hop: it keeps your landing speed (plus the gain), " +
                 "turned towards your input. Ground friction still applies normally, so landing without hopping doesn't slide.")]
        public float BunnyHopWindow = 0.15f;
        [Tooltip("Planar speed gained per successful hop, as a fraction (0.05 = +5%).")]
        public float BunnyHopSpeedGain = 0.05f;
        public float BunnyHopMaxSpeed = 20f;
        [Tooltip("Holding jump re-jumps automatically on landing.")]
        public bool AutoBunnyHop = false;

        [Header("Slide")]
        public bool EnableSlide = true;
        [Tooltip("Planar speed needed to start a slide when crouch is pressed.")]
        public float SlideMinStartSpeed = 6f;
        public float SlideStartBoost = 4f;
        public float SlideMaxStartSpeed = 18f;
        [Tooltip("Deceleration while sliding on flat ground, in m/s².")]
        public float SlideFriction = 7f;
        [Tooltip("How much of gravity along the slope accelerates the slide.")]
        public float SlideSlopeAcceleration = 1f;
        public float SlideMinSpeed = 3.5f;
        [Tooltip("Max slide time on flat ground. Sliding downhill fast enough keeps going.")]
        public float SlideMaxDuration = 1.2f;
        public float SlideSteerSharpness = 2f;
        public float SlideCooldown = 0.4f;
        [Tooltip("Landing while holding crouch with enough speed goes straight into a slide.")]
        public bool SlideOnLandWhileCrouching = true;

        [Header("Wall Run")]
        public bool EnableWallRun = true;
        public LayerMask WallRunLayers = ~0;
        [Tooltip("How far beyond the capsule radius to look for walls on either side.")]
        public float WallCheckDistance = 0.6f;
        [Tooltip("Must be at least this high above the ground to start a wall run.")]
        public float WallRunMinHeight = 1.0f;
        public float WallRunMinEntrySpeed = 5f;
        public float WallRunSpeed = 12f;
        public float WallRunAcceleration = 8f;
        [Tooltip("0 = unlimited.")]
        public float WallRunMaxDuration = 1.5f;
        [Tooltip("Fraction of gravity applied while wall running.")]
        [Range(0f, 1f)] public float WallRunGravityMultiplier = 0.15f;
        [Tooltip("Speed pushing the character into the wall so it stays attached.")]
        public float WallRunStickSpeed = 2f;
        [Tooltip("How far a wall can lean off vertical and still be runnable, in degrees.")]
        public float WallRunMaxWallTilt = 15f;
        public bool WallRunRequiresForwardInput = true;
        public float WallJumpUpSpeed = 8f;
        public float WallJumpSideSpeed = 7f;
        public float WallRunReattachCooldown = 0.35f;
        public bool WallJumpRefreshesAirJumps = true;

        [Header("Ledge Hang / Climb")]
        public bool EnableLedgeGrab = true;
        public LayerMask LedgeLayers = ~0;
        [Tooltip("Height above the character's feet where the wall in front is detected.")]
        public float LedgeWallCheckHeight = 1.3f;
        [Tooltip("How far beyond the capsule radius a wall can be to grab its ledge.")]
        public float LedgeForwardCheckDistance = 0.5f;
        [Tooltip("Lowest ledge (above the feet) that can be grabbed. Keeps steps from being grabbed.")]
        public float LedgeMinHeight = 1.2f;
        [Tooltip("Highest ledge (above the feet) that can be reached.")]
        public float LedgeReachHeight = 2.4f;
        public float LedgeMaxSurfaceAngle = 30f;
        [Tooltip("Ledges are only grabbed when moving up slower than this (i.e. near the apex or falling).")]
        public float LedgeGrabMaxUpwardSpeed = 3f;
        [Tooltip("Distance from the ledge top down to the character's feet while hanging.")]
        public float LedgeHangHeight = 1.75f;
        public float LedgeHangWallGap = 0.05f;
        public float LedgeSnapSharpness = 20f;
        [Tooltip("Half the distance between the hands while hanging (used for arm IK).")]
        public float LedgeHandSpacing = 0.25f;
        public float LedgeClimbDuration = 0.55f;
        [Range(0.1f, 0.9f)] public float LedgeClimbRisePortion = 0.6f;
        [Tooltip("How far past the edge the character ends up after climbing.")]
        public float LedgeClimbForwardDistance = 0.4f;
        [Tooltip("Pushing forward while hanging climbs up (otherwise only jump does).")]
        public bool LedgeClimbWithForwardInput = true;
        public float LedgeJumpBackSpeed = 5f;
        public float LedgeJumpUpSpeed = 7f;
        public float LedgeRegrabCooldown = 0.5f;

        [Header("Dash")]
        public bool EnableDash = true;
        public float DashSpeed = 25f;
        public float DashDuration = 0.18f;
        public float DashCooldown = 0.3f;
        public int MaxDashCharges = 2;
        [Tooltip("Seconds to regain one dash charge.")]
        public float DashRechargeTime = 1.5f;
        public bool AllowAirDash = true;
        [Tooltip("Planar speed kept after the dash, as a fraction of DashSpeed (never above sprint speed unless faster before).")]
        [Range(0f, 1f)] public float DashExitSpeedMultiplier = 0.5f;

        [Header("Grappling Hook")]
        [Tooltip("Jumping while hooked lets go and adds this much jump height. 0 = jump does nothing while hooked.")]
        public float GrappleJumpHeight = 4f;
        [Tooltip("Catching the hook gives back used air jumps.")]
        public bool GrappleRefreshesAirJumps = true;

        [Header("Misc")]
        public List<Collider> IgnoredColliders = new List<Collider>();

        #endregion

        #region Public state & events

        public PlayerMovementState CurrentState { get; private set; } = PlayerMovementState.Default;
        public bool IsSprinting { get; private set; }
        public bool IsCrouching => _isCrouching;
        public bool IsSliding => CurrentState == PlayerMovementState.Sliding;
        public bool IsWallRunning => CurrentState == PlayerMovementState.WallRunning;
        public bool IsDashing => CurrentState == PlayerMovementState.Dashing;
        public bool IsGrappling => CurrentState == PlayerMovementState.Grappling;
        /// <summary>The grappling hook can catch in any state except dashing and climbing up a ledge.</summary>
        public bool CanStartGrapple => CurrentState != PlayerMovementState.Dashing && CurrentState != PlayerMovementState.LedgeClimbing;
        /// <summary>World-space movement input (camera-relative, planar, magnitude 0..1).</summary>
        public Vector3 MoveInputVector => _moveInputVector;
        public bool IsOnLedge => CurrentState == PlayerMovementState.LedgeHanging || CurrentState == PlayerMovementState.LedgeClimbing;
        /// <summary>-1 wall on the left, 1 on the right, 0 when not wall running.</summary>
        public int WallRunSide => IsWallRunning ? _wallSide : 0;
        /// <summary>Direction pointing out of the grabbed ledge's wall, towards the character.</summary>
        public Vector3 LedgeWallNormal => _ledgeNormal;
        public float DashCharges => _dashCharges;
        public Vector3 Velocity => Motor.Velocity;
        public float PlanarSpeed => Vector3.ProjectOnPlane(Motor.Velocity, Motor.CharacterUp).magnitude;

        public event Action<PlayerMovementState, PlayerMovementState> StateChanged;
        /// <summary>Arg: true for an air jump, false for a ground/coyote/wall/ledge jump.</summary>
        public event Action<bool> Jumped;
        /// <summary>Arg: downward speed at impact.</summary>
        public event Action<float> Landed;

        #endregion

        #region Private state

        private readonly Collider[] _probedColliders = new Collider[8];

        private Vector3 _moveInputVector;
        private Vector3 _lookInputVector;
        private Vector2 _rawMoveInput;
        private bool _sprintBlocked;
        private bool _sprintHeld;
        private bool _sprintToggled;
        private bool _crouchHeld;
        private bool _crouchToggled;

        // Jump
        private bool _jumpRequested;
        private PlayerGrapplingHook _grapple;
        private bool _jumpHeld;
        private float _timeSinceJumpRequested = Mathf.Infinity;
        private float _timeSinceLastAbleToJump;
        private bool _jumpedSinceGrounded;
        private bool _jumpedThisFrame;
        private bool _jumpCutApplied;
        private bool _isJumping;
        private int _airJumpsUsed;
        private Vector3 _internalVelocityAdd;
        // Launch (jump pads): applied on the next velocity update
        private bool _launchPending;
        private Vector3 _launchVelocity;
        private bool _launchResetsVelocity;

        // Ground tracking (per render frame, for the arms' land/jump motions)
        private bool _groundedThisFrame;
        private bool _groundedLastFrame;
        private float _lastLeftGroundTime;
        private float _lastLandedTime = -Mathf.Infinity;
        private float _takeoffPlanarSpeed;
        private bool _refreshTakeoffSpeed;
        private float _landingPlanarSpeed;
        private Vector3 _landingDirection;
        private float _lastStableVerticalSpeed;

        // Crouch
        private bool _isCrouching;
        private float _currentEyeHeight;

        // Slide
        private bool _slideRequested;
        private float _slideTimer;
        private float _lastSlideEndTime = -Mathf.Infinity;

        // Wall run
        private Vector3 _wallNormal;
        private int _wallSide;
        private float _wallRunTimer;
        private float _lastWallRunEndTime = -Mathf.Infinity;

        // Ledge
        private Vector3 _ledgeEdgePoint;
        private Vector3 _ledgeNormal;
        private Vector3 _ledgeHangPosition;
        private Vector3 _ledgeStandPosition;
        private Vector3 _climbStartPosition;
        private float _climbTimer;
        private float _lastLedgeReleaseTime = -Mathf.Infinity;

        // Dash
        private bool _dashRequested;
        private float _dashCharges;
        private float _dashTimer;
        private float _lastDashTime = -Mathf.Infinity;
        private Vector3 _dashDirection;
        private float _preDashPlanarSpeed;

        #endregion

        #region Unity

        private void Awake()
        {
            Motor.CharacterController = this;
            _dashCharges = MaxDashCharges;
            _currentEyeHeight = StandingEyeHeight;
            SetStandingCapsule();
        }

        private void Update()
        {
            // Frame-based grounding for the arms' JumpMotion/LandMotion, which evaluate once per rendered frame.
            _groundedLastFrame = _groundedThisFrame;
            _groundedThisFrame = Motor.GroundingStatus.IsStableOnGround && !IsOnLedge;

            RechargeDashes(Time.deltaTime);
            UpdateEyeHeight(Time.deltaTime);
        }

        #endregion

        #region State machine

        public void TransitionToState(PlayerMovementState newState)
        {
            PlayerMovementState previous = CurrentState;
            if (previous == newState)
            {
                return;
            }

            OnStateExit(previous, newState);
            CurrentState = newState;
            OnStateEnter(newState, previous);
            StateChanged?.Invoke(previous, newState);
        }

        private void OnStateEnter(PlayerMovementState state, PlayerMovementState fromState)
        {
            if (state == PlayerMovementState.Default)
            {
                // Read the real exit velocity on the next velocity update; Motor.BaseVelocity is still the old state's.
                _refreshTakeoffSpeed = true;
            }

            switch (state)
            {
                case PlayerMovementState.Grappling:
                    Motor.ForceUnground(0.1f);
                    // Releasing jump later must not "cut" the upward speed the rope builds up.
                    _jumpCutApplied = true;
                    if (GrappleRefreshesAirJumps)
                    {
                        _airJumpsUsed = 0;
                    }
                    break;

                case PlayerMovementState.Sliding:
                    _slideTimer = 0f;
                    _isCrouching = true;
                    SetCrouchedCapsule();
                    break;

                case PlayerMovementState.WallRunning:
                    _wallRunTimer = 0f;
                    _airJumpsUsed = 0;
                    break;

                case PlayerMovementState.LedgeHanging:
                    _airJumpsUsed = 0;
                    // Hold still against the wall; no ground snapping or collision pushback while hanging.
                    Motor.SetGroundSolvingActivation(false);
                    Motor.SetMovementCollisionsSolvingActivation(false);
                    break;

                case PlayerMovementState.LedgeClimbing:
                    _climbTimer = 0f;
                    _climbStartPosition = Motor.TransientPosition;
                    Motor.SetGroundSolvingActivation(false);
                    Motor.SetMovementCollisionsSolvingActivation(false);
                    break;

                case PlayerMovementState.Dashing:
                    _dashTimer = 0f;
                    _lastDashTime = Time.time;
                    _dashCharges = Mathf.Max(0f, _dashCharges - 1f);
                    break;
            }
        }

        private void OnStateExit(PlayerMovementState state, PlayerMovementState toState)
        {
            switch (state)
            {
                case PlayerMovementState.Grappling:
                    PlayerGrapplingHook __hook = _grapple;
                    _grapple = null;
                    if (__hook != null)
                    {
                        __hook.OnGrappleStateExited();
                    }
                    break;

                case PlayerMovementState.Sliding:
                    _lastSlideEndTime = Time.time;
                    // Stay crouched if crouch is still wanted; otherwise AfterCharacterUpdate stands up when there's room.
                    _isCrouching = true;
                    break;

                case PlayerMovementState.WallRunning:
                    _lastWallRunEndTime = Time.time;
                    break;

                case PlayerMovementState.LedgeHanging:
                case PlayerMovementState.LedgeClimbing:
                    if (toState != PlayerMovementState.LedgeHanging && toState != PlayerMovementState.LedgeClimbing)
                    {
                        Motor.SetGroundSolvingActivation(true);
                        Motor.SetMovementCollisionsSolvingActivation(true);
                        _lastLedgeReleaseTime = Time.time;
                    }
                    break;
            }
        }

        #endregion

        #region Inputs

        public void SetInputs(ref PlayerCharacterControllerInputs inputs)
        {
            _rawMoveInput = Vector2.ClampMagnitude(new Vector2(inputs.MoveAxisRight, inputs.MoveAxisForward), 1f);
            Vector3 moveInputVector = new Vector3(_rawMoveInput.x, 0f, _rawMoveInput.y);

            Vector3 cameraPlanarDirection = Vector3.ProjectOnPlane(inputs.CameraRotation * Vector3.forward, Motor.CharacterUp).normalized;
            if (cameraPlanarDirection.sqrMagnitude == 0f)
            {
                cameraPlanarDirection = Vector3.ProjectOnPlane(inputs.CameraRotation * Vector3.up, Motor.CharacterUp).normalized;
            }

            Quaternion cameraPlanarRotation = Quaternion.LookRotation(cameraPlanarDirection, Motor.CharacterUp);
            _moveInputVector = cameraPlanarRotation * moveInputVector;
            _lookInputVector = cameraPlanarDirection;

            // Jump
            if (inputs.JumpDown)
            {
                _timeSinceJumpRequested = 0f;
                _jumpRequested = true;
            }
            _jumpHeld = inputs.JumpHeld;

            // Sprint
            _sprintBlocked = inputs.SprintBlocked;
            if (SprintMode == InputHoldMode.Hold)
            {
                _sprintHeld = inputs.SprintHeld;
            }
            else if (inputs.SprintDown)
            {
                _sprintToggled = !_sprintToggled;
            }

            // Crouch (a crouch press while moving fast requests a slide instead)
            if (inputs.CrouchDown && EnableSlide)
            {
                _slideRequested = true;
            }
            if (CrouchMode == InputHoldMode.Hold)
            {
                _crouchHeld = inputs.CrouchHeld;
            }
            else if (inputs.CrouchDown)
            {
                _crouchToggled = !_crouchToggled;
            }

            // Dash
            if (inputs.DashDown)
            {
                _dashRequested = true;
            }
        }

        private bool WantsCrouch => CrouchMode == InputHoldMode.Hold ? _crouchHeld : _crouchToggled;

        private bool WantsSprint
        {
            get
            {
                bool __pressed = SprintMode == InputHoldMode.Hold ? _sprintHeld : _sprintToggled;
                if (!__pressed || _sprintBlocked || _isCrouching)
                {
                    return false;
                }

                if (SprintRequiresForwardInput)
                {
                    // Matches the old rule: no sprinting backwards or purely sideways.
                    if (_rawMoveInput.y <= 0.1f || Mathf.Abs(_rawMoveInput.x) > 0.99f)
                    {
                        return false;
                    }
                }

                return _rawMoveInput.sqrMagnitude > 0.01f;
            }
        }

        #endregion

        #region ICharacterController

        public void BeforeCharacterUpdate(float deltaTime)
        {
            bool __grounded = Motor.GroundingStatus.IsStableOnGround;

            // Toggle sprint switches itself off when you stop moving forward.
            if (SprintMode == InputHoldMode.Toggle && _rawMoveInput.y <= 0.1f)
            {
                _sprintToggled = false;
            }

            IsSprinting = CurrentState == PlayerMovementState.Default && __grounded && WantsSprint;

            // Dash can interrupt any state except ledge work.
            if (_dashRequested)
            {
                _dashRequested = false;
                if (CanDash(__grounded))
                {
                    Vector3 __direction = _moveInputVector.sqrMagnitude > 0.01f ? _moveInputVector.normalized : _lookInputVector;
                    _dashDirection = __direction;
                    _preDashPlanarSpeed = PlanarSpeed;
                    TransitionToState(PlayerMovementState.Dashing);
                }
            }

            switch (CurrentState)
            {
                case PlayerMovementState.Default:
                    if (_slideRequested && __grounded && CanStartSlide())
                    {
                        TransitionToState(PlayerMovementState.Sliding);
                    }
                    else if (!__grounded)
                    {
                        if (TryFindLedge())
                        {
                            TransitionToState(PlayerMovementState.LedgeHanging);
                        }
                        else if (CanStartWallRun() && TryFindWall(out _wallNormal, out _wallSide))
                        {
                            TransitionToState(PlayerMovementState.WallRunning);
                        }
                    }
                    break;

                case PlayerMovementState.LedgeHanging:
                    // Ledge input is resolved here so it isn't missed between ticks.
                    if (_jumpRequested)
                    {
                        _jumpRequested = false;
                        if (_rawMoveInput.y < -0.5f)
                        {
                            LedgeJumpBack();
                        }
                        else if (HasRoomToClimb())
                        {
                            TransitionToState(PlayerMovementState.LedgeClimbing);
                        }
                    }
                    else if (LedgeClimbWithForwardInput && _rawMoveInput.y > 0.5f && HasRoomToClimb())
                    {
                        TransitionToState(PlayerMovementState.LedgeClimbing);
                    }
                    else if (_slideRequested || WantsCrouch)
                    {
                        // Let go.
                        TransitionToState(PlayerMovementState.Default);
                    }
                    break;
            }

            // A crouch press is a one-shot slide request.
            _slideRequested = false;
        }

        public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
        {
            Vector3 __forward;
            switch (CurrentState)
            {
                case PlayerMovementState.LedgeHanging:
                case PlayerMovementState.LedgeClimbing:
                    __forward = -_ledgeNormal;
                    break;
                default:
                    __forward = _lookInputVector;
                    break;
            }

            if (__forward.sqrMagnitude > 0f)
            {
                // First person: the body yaw follows the camera exactly.
                currentRotation = Quaternion.LookRotation(__forward, -Gravity.normalized);
            }
        }

        public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            _jumpedThisFrame = false;
            _timeSinceJumpRequested += deltaTime;

            if (AutoBunnyHop && _jumpHeld && Motor.GroundingStatus.IsStableOnGround)
            {
                _jumpRequested = true;
                _timeSinceJumpRequested = 0f;
            }

            switch (CurrentState)
            {
                case PlayerMovementState.Default:
                    UpdateDefaultVelocity(ref currentVelocity, deltaTime);
                    break;
                case PlayerMovementState.Sliding:
                    UpdateSlideVelocity(ref currentVelocity, deltaTime);
                    break;
                case PlayerMovementState.WallRunning:
                    UpdateWallRunVelocity(ref currentVelocity, deltaTime);
                    break;
                case PlayerMovementState.LedgeHanging:
                    currentVelocity = (_ledgeHangPosition - Motor.TransientPosition) * Mathf.Min(1f / deltaTime, LedgeSnapSharpness);
                    break;
                case PlayerMovementState.LedgeClimbing:
                    UpdateLedgeClimbVelocity(ref currentVelocity, deltaTime);
                    break;
                case PlayerMovementState.Dashing:
                    UpdateDashVelocity(ref currentVelocity, deltaTime);
                    break;
                case PlayerMovementState.Grappling:
                    UpdateGrappleVelocity(ref currentVelocity, deltaTime);
                    break;
            }

            if (_internalVelocityAdd.sqrMagnitude > 0f)
            {
                currentVelocity += _internalVelocityAdd;
                _internalVelocityAdd = Vector3.zero;
            }

            if (_launchPending)
            {
                ApplyLaunch(ref currentVelocity);
            }
        }

        private void ApplyLaunch(ref Vector3 currentVelocity)
        {
            _launchPending = false;

            // A launch ends whatever the character was doing (slide, dash, wall run, grapple...) and puts it in the air.
            if (CurrentState != PlayerMovementState.Default)
            {
                TransitionToState(PlayerMovementState.Default);
            }

            currentVelocity = _launchResetsVelocity ? _launchVelocity : currentVelocity + _launchVelocity;

            // Without this, ground snapping keeps the character stuck to the pad.
            Motor.ForceUnground(0.1f);
            // Not a jump: releasing the jump button must not cut the launch short.
            _isJumping = false;
            // Air control measures against the speed you left the ground with; that's now the launch speed.
            _refreshTakeoffSpeed = true;
        }

        public void AfterCharacterUpdate(float deltaTime)
        {
            // Jump buffer expiry
            if (_jumpRequested && _timeSinceJumpRequested > JumpBufferTime)
            {
                _jumpRequested = false;
            }

            if (Motor.GroundingStatus.IsStableOnGround)
            {
                if (!_jumpedThisFrame)
                {
                    _jumpedSinceGrounded = false;
                    _airJumpsUsed = 0;
                }
                _timeSinceLastAbleToJump = 0f;
            }
            else
            {
                _timeSinceLastAbleToJump += deltaTime;
            }

            UpdateCrouchCapsule();
        }

        public void PostGroundingUpdate(float deltaTime)
        {
            bool __grounded = Motor.GroundingStatus.IsStableOnGround;
            bool __wasGrounded = Motor.LastGroundingStatus.IsStableOnGround;

            if (__grounded && !__wasGrounded)
            {
                OnLanded();
            }
            else if (!__grounded && __wasGrounded)
            {
                _lastLeftGroundTime = Time.time;
            }

            if (!__grounded)
            {
                _lastStableVerticalSpeed = Vector3.Dot(Motor.BaseVelocity, Motor.CharacterUp);
            }
        }

        public bool IsColliderValidForCollisions(Collider coll)
        {
            return IgnoredColliders.Count == 0 || !IgnoredColliders.Contains(coll);
        }

        public void OnGroundHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
        {
        }

        public void OnMovementHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
        {
            // Dashing into a wall ends the dash instead of grinding along it.
            if (CurrentState == PlayerMovementState.Dashing && !hitStabilityReport.IsStable &&
                Vector3.Dot(hitNormal, _dashDirection) < -0.7f)
            {
                _dashTimer = DashDuration;
            }
        }

        public void ProcessHitStabilityReport(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, Vector3 atCharacterPosition, Quaternion atCharacterRotation, ref HitStabilityReport hitStabilityReport)
        {
        }

        public void OnDiscreteCollisionDetected(Collider hitCollider)
        {
        }

        #endregion

        #region Default (walk / sprint / crouch / air / jump / bunny hop)

        private void UpdateDefaultVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            Vector3 __up = Motor.CharacterUp;

            if (Motor.GroundingStatus.IsStableOnGround)
            {
                float __currentSpeed = currentVelocity.magnitude;
                Vector3 __groundNormal = Motor.GroundingStatus.GroundNormal;
                currentVelocity = Motor.GetDirectionTangentToSurface(currentVelocity, __groundNormal) * __currentSpeed;

                Vector3 __inputRight = Vector3.Cross(_moveInputVector, __up);
                Vector3 __reorientedInput = Vector3.Cross(__groundNormal, __inputRight).normalized * _moveInputVector.magnitude;
                Vector3 __targetVelocity = __reorientedInput * GetTargetGroundSpeed();

                currentVelocity = Vector3.Lerp(currentVelocity, __targetVelocity, 1f - Mathf.Exp(-GroundMovementSharpness * deltaTime));

                _takeoffPlanarSpeed = currentVelocity.magnitude;
                _refreshTakeoffSpeed = false;
            }
            else
            {
                if (_refreshTakeoffSpeed)
                {
                    _takeoffPlanarSpeed = Vector3.ProjectOnPlane(currentVelocity, __up).magnitude;
                    _refreshTakeoffSpeed = false;
                }

                ApplyAirControl(ref currentVelocity, deltaTime);
                ApplyGravity(ref currentVelocity, deltaTime, 1f);
                currentVelocity *= 1f / (1f + AirDrag * deltaTime);

                // Variable jump height: releasing jump early cuts the rise.
                float __verticalSpeed = Vector3.Dot(currentVelocity, __up);
                if (_isJumping && !_jumpHeld && !_jumpCutApplied && __verticalSpeed > 0f)
                {
                    currentVelocity += __up * (__verticalSpeed * JumpCutMultiplier - __verticalSpeed);
                    _jumpCutApplied = true;
                }
            }

            HandleJump(ref currentVelocity);
        }

        private float GetTargetGroundSpeed()
        {
            float __speed = _isCrouching ? CrouchSpeed : (IsSprinting ? SprintSpeed : WalkSpeed);

            if (_rawMoveInput.y < -0.01f)
            {
                __speed *= BackwardsSpeedMultiplier;
            }
            else if (Mathf.Abs(_rawMoveInput.x) > Mathf.Abs(_rawMoveInput.y))
            {
                __speed *= SidewaysSpeedMultiplier;
            }

            return __speed;
        }

        private void ApplyAirControl(ref Vector3 currentVelocity, float deltaTime)
        {
            float __inputAmount = Mathf.Clamp01(_moveInputVector.magnitude);
            if (__inputAmount <= 0.01f)
            {
                return;
            }

            Vector3 __up = Motor.CharacterUp;
            Vector3 __wishDirection = _moveInputVector / _moveInputVector.magnitude;
            Vector3 __planarVelocity = Vector3.ProjectOnPlane(currentVelocity, __up);
            float __speed = __planarVelocity.magnitude;
            float __speedCap = Mathf.Max(MaxAirMoveSpeed, _takeoffPlanarSpeed);

            Vector3 __direction;
            if (__speed < 0.1f)
            {
                __direction = __wishDirection;
                __speed = 0f;
            }
            else
            {
                __direction = __planarVelocity / __speed;
            }

            if (__speed > 0f && Vector3.Angle(__direction, __wishDirection) > AirBrakeAngle)
            {
                // Pulling back: slow down instead of flipping around.
                __speed = Mathf.Max(0f, __speed - AirBrakeDeceleration * __inputAmount * deltaTime);
            }
            else
            {
                // Turn the momentum towards the input without changing speed...
                __direction = Vector3.RotateTowards(__direction, __wishDirection, AirTurnRate * Mathf.Deg2Rad * __inputAmount * deltaTime, 0f);

                // ...and only add speed along the input, up to the cap (never slowing you if already faster).
                float __alignment = Mathf.Max(0f, Vector3.Dot(__direction, __wishDirection));
                if (__speed < __speedCap)
                {
                    __speed = Mathf.Min(__speedCap, __speed + AirAcceleration * __inputAmount * __alignment * deltaTime);
                }
            }

            Vector3 __addedVelocity = __direction * __speed - __planarVelocity;

            // Prevent air-climbing sloped walls
            if (Motor.GroundingStatus.FoundAnyGround && Vector3.Dot(currentVelocity + __addedVelocity, __addedVelocity) > 0f)
            {
                Vector3 __obstructionNormal = Vector3.Cross(Vector3.Cross(__up, Motor.GroundingStatus.GroundNormal), __up).normalized;
                __addedVelocity = Vector3.ProjectOnPlane(__addedVelocity, __obstructionNormal);
            }

            currentVelocity += __addedVelocity;
        }

        private void ApplyGravity(ref Vector3 currentVelocity, float deltaTime, float multiplier)
        {
            float __verticalSpeed = Vector3.Dot(currentVelocity, Motor.CharacterUp);
            float __fall = __verticalSpeed < 0f ? FallGravityMultiplier : 1f;
            currentVelocity += Gravity * (multiplier * __fall * deltaTime);
        }

        private void HandleJump(ref Vector3 currentVelocity)
        {
            if (!_jumpRequested)
            {
                return;
            }

            if (_isCrouching && !AllowJumpWhileCrouched && CurrentState != PlayerMovementState.Sliding)
            {
                return;
            }

            bool __canGroundJump = Motor.GroundingStatus.IsStableOnGround ||
                                   (!_jumpedSinceGrounded && _timeSinceLastAbleToJump <= CoyoteTime);

            if (__canGroundJump)
            {
                bool __isHop = EnableBunnyHop && Motor.GroundingStatus.IsStableOnGround &&
                               Time.time - _lastLandedTime <= BunnyHopWindow;
                if (__isHop)
                {
                    Vector3 __up = Motor.CharacterUp;
                    Vector3 __planar = Vector3.ProjectOnPlane(currentVelocity, __up);
                    float __speed = Mathf.Max(__planar.magnitude, _landingPlanarSpeed);
                    float __boosted = Mathf.Max(__speed, Mathf.Min(__speed * (1f + BunnyHopSpeedGain), BunnyHopMaxSpeed));

                    Vector3 __direction = _moveInputVector.sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(_moveInputVector, __up).normalized
                        : __planar.sqrMagnitude > 0.01f ? __planar.normalized
                        : _landingDirection;
                    if (__boosted > 0.01f && __direction.sqrMagnitude > 0.5f)
                    {
                        currentVelocity += __direction * __boosted - __planar;
                    }
                }

                ExecuteJump(ref currentVelocity, JumpHeight, false);
            }
            else if (_airJumpsUsed < MaxAirJumps && CurrentState == PlayerMovementState.Default)
            {
                _airJumpsUsed++;
                ExecuteJump(ref currentVelocity, AirJumpHeight, true);
            }
        }

        private void ExecuteJump(ref Vector3 currentVelocity, float height, bool isAirJump)
        {
            Vector3 __up = Motor.CharacterUp;
            float __jumpSpeed = Mathf.Sqrt(2f * Gravity.magnitude * Mathf.Max(0f, height));

            Motor.ForceUnground();
            currentVelocity += __up * __jumpSpeed - Vector3.Project(currentVelocity, __up);

            // An air jump also redirects planar momentum towards the input, like the old double jump reset.
            if (isAirJump && _moveInputVector.sqrMagnitude > 0.01f)
            {
                Vector3 __planar = Vector3.ProjectOnPlane(currentVelocity, __up);
                currentVelocity += _moveInputVector.normalized * __planar.magnitude - __planar;
            }

            _takeoffPlanarSpeed = Vector3.ProjectOnPlane(currentVelocity, __up).magnitude;
            MarkJumped(isAirJump);
        }

        private void MarkJumped(bool isAirJump)
        {
            _jumpRequested = false;
            _jumpedSinceGrounded = true;
            _jumpedThisFrame = true;
            _jumpCutApplied = false;
            _isJumping = true;
            _lastLeftGroundTime = Time.time;
            Jumped?.Invoke(isAirJump);
        }

        private void OnLanded()
        {
            _lastLandedTime = Time.time;
            Vector3 __landingPlanar = Vector3.ProjectOnPlane(Motor.BaseVelocity, Motor.CharacterUp);
            _landingPlanarSpeed = __landingPlanar.magnitude;
            _landingDirection = _landingPlanarSpeed > 0.01f ? __landingPlanar / _landingPlanarSpeed : Vector3.zero;
            _isJumping = false;
            _airJumpsUsed = 0;
            Landed?.Invoke(-_lastStableVerticalSpeed);

            if (CurrentState == PlayerMovementState.WallRunning)
            {
                TransitionToState(PlayerMovementState.Default);
            }

            if (CurrentState == PlayerMovementState.Default && SlideOnLandWhileCrouching && WantsCrouch && CanStartSlide())
            {
                TransitionToState(PlayerMovementState.Sliding);
            }
        }

        #endregion

        #region Crouch

        private void SetStandingCapsule()
        {
            Motor.SetCapsuleDimensions(CapsuleRadius, StandingCapsuleHeight, StandingCapsuleHeight * 0.5f);
        }

        private void SetCrouchedCapsule()
        {
            Motor.SetCapsuleDimensions(CapsuleRadius, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
        }

        private void UpdateCrouchCapsule()
        {
            if (CurrentState == PlayerMovementState.Sliding)
            {
                return;
            }

            bool __canCrouchHere = Motor.GroundingStatus.IsStableOnGround || AllowCrouchInAir;
            bool __shouldCrouch = WantsCrouch && __canCrouchHere && !IsOnLedge;

            if (__shouldCrouch && !_isCrouching)
            {
                _isCrouching = true;
                SetCrouchedCapsule();
            }
            else if (!__shouldCrouch && _isCrouching)
            {
                // Only stand up if there's room.
                SetStandingCapsule();
                if (Motor.CharacterOverlap(Motor.TransientPosition, Motor.TransientRotation, _probedColliders,
                        Motor.CollidableLayers, QueryTriggerInteraction.Ignore) > 0)
                {
                    SetCrouchedCapsule();
                }
                else
                {
                    _isCrouching = false;
                }
            }
        }

        private void UpdateEyeHeight(float deltaTime)
        {
            if (CameraFollowPoint == null)
            {
                return;
            }

            float __target = _isCrouching ? CrouchedEyeHeight : StandingEyeHeight;
            _currentEyeHeight = Mathf.Lerp(_currentEyeHeight, __target, 1f - Mathf.Exp(-EyeHeightSharpness * deltaTime));
            CameraFollowPoint.localPosition = new Vector3(0f, _currentEyeHeight, 0f);
        }

        #endregion

        #region Slide

        private bool CanStartSlide()
        {
            return EnableSlide &&
                   Time.time - _lastSlideEndTime >= SlideCooldown &&
                   SlideStartSpeed >= SlideMinStartSpeed;
        }

        /// <summary>
        /// Speed measured along the ground. On a slope, ground movement runs along the surface, so the horizontal
        /// (planar) part is smaller than the real speed (speed x cos(slope)); comparing that against
        /// SlideMinStartSpeed made slides fail to start on slopes. In the air, the planar speed is used, so the
        /// fall speed doesn't count when landing into a slide.
        /// </summary>
        private float SlideStartSpeed
        {
            get
            {
                if (Motor.GroundingStatus.IsStableOnGround)
                {
                    return Vector3.ProjectOnPlane(Motor.Velocity, Motor.GroundingStatus.GroundNormal).magnitude;
                }
                return PlanarSpeed;
            }
        }

        private void UpdateSlideVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            Vector3 __up = Motor.CharacterUp;
            _slideTimer += deltaTime;

            if (!Motor.GroundingStatus.IsStableOnGround)
            {
                // Slid off an edge: carry the momentum into the air.
                TransitionToState(PlayerMovementState.Default);
                UpdateDefaultVelocity(ref currentVelocity, deltaTime);
                return;
            }

            Vector3 __groundNormal = Motor.GroundingStatus.GroundNormal;
            float __speed = currentVelocity.magnitude;

            if (_slideTimer <= deltaTime + 0.0001f)
            {
                // First tick: boost
                __speed = Mathf.Min(__speed + SlideStartBoost, Mathf.Max(__speed, SlideMaxStartSpeed));
            }

            Vector3 __direction = Motor.GetDirectionTangentToSurface(currentVelocity, __groundNormal);
            if (__direction.sqrMagnitude < 0.0001f)
            {
                __direction = Motor.GetDirectionTangentToSurface(Motor.CharacterForward, __groundNormal);
            }

            // Limited steering
            if (_moveInputVector.sqrMagnitude > 0.01f)
            {
                Vector3 __inputOnSurface = Motor.GetDirectionTangentToSurface(_moveInputVector, __groundNormal);
                __direction = Vector3.Slerp(__direction, __inputOnSurface, 1f - Mathf.Exp(-SlideSteerSharpness * deltaTime)).normalized;
            }

            // Friction, and acceleration from the slope
            Vector3 __slopeGravity = Vector3.ProjectOnPlane(Gravity, __groundNormal) * SlideSlopeAcceleration;
            float __slopeAcceleration = Vector3.Dot(__slopeGravity, __direction);
            __speed = Mathf.Max(0f, __speed - SlideFriction * deltaTime + __slopeAcceleration * deltaTime);
            currentVelocity = __direction * __speed;

            // Jumping out of a slide keeps the momentum.
            if (_jumpRequested)
            {
                ExecuteJump(ref currentVelocity, JumpHeight, false);
                TransitionToState(PlayerMovementState.Default);
                return;
            }

            bool __goingDownhill = __slopeAcceleration > SlideFriction;
            bool __timedOut = _slideTimer >= SlideMaxDuration && !__goingDownhill;
            if (__speed < SlideMinSpeed || __timedOut)
            {
                TransitionToState(PlayerMovementState.Default);
            }
        }

        #endregion

        #region Wall run

        private bool CanStartWallRun()
        {
            if (!EnableWallRun || Time.time - _lastWallRunEndTime < WallRunReattachCooldown)
            {
                return false;
            }

            if (WallRunRequiresForwardInput && _rawMoveInput.y <= 0.1f)
            {
                return false;
            }

            if (PlanarSpeed < WallRunMinEntrySpeed)
            {
                return false;
            }

            // High enough above the ground?
            Vector3 __origin = Motor.TransientPosition + Motor.CharacterUp * 0.1f;
            return !Physics.Raycast(__origin, -Motor.CharacterUp, WallRunMinHeight + 0.1f, Motor.CollidableLayers, QueryTriggerInteraction.Ignore);
        }

        private bool TryFindWall(out Vector3 wallNormal, out int side)
        {
            wallNormal = default;
            side = 0;

            Vector3 __up = Motor.CharacterUp;
            Vector3 __origin = Motor.TransientPosition + __up * (StandingCapsuleHeight * 0.5f);
            float __distance = CapsuleRadius + WallCheckDistance;
            float __bestDistance = float.MaxValue;

            for (int __i = -1; __i <= 1; __i += 2)
            {
                Vector3 __direction = Motor.CharacterRight * __i;
                if (Physics.Raycast(__origin, __direction, out RaycastHit __hit, __distance, WallRunLayers, QueryTriggerInteraction.Ignore) &&
                    IsColliderValidForCollisions(__hit.collider) &&
                    Mathf.Abs(Vector3.Dot(__hit.normal, __up)) <= Mathf.Sin(WallRunMaxWallTilt * Mathf.Deg2Rad) &&
                    __hit.distance < __bestDistance)
                {
                    __bestDistance = __hit.distance;
                    wallNormal = Vector3.ProjectOnPlane(__hit.normal, __up).normalized;
                    side = __i;
                }
            }

            return side != 0;
        }

        private void UpdateWallRunVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            Vector3 __up = Motor.CharacterUp;
            _wallRunTimer += deltaTime;

            bool __hasWall = TryFindWall(out Vector3 __normal, out int __side);
            bool __outOfTime = WallRunMaxDuration > 0f && _wallRunTimer >= WallRunMaxDuration;
            bool __noInput = WallRunRequiresForwardInput && _rawMoveInput.y <= 0.1f;
            bool __pushingAway = __hasWall && Vector3.Dot(_moveInputVector, __normal) > 0.5f;

            if (!__hasWall || __outOfTime || __noInput || __pushingAway || Motor.GroundingStatus.IsStableOnGround)
            {
                TransitionToState(PlayerMovementState.Default);
                UpdateDefaultVelocity(ref currentVelocity, deltaTime);
                return;
            }

            _wallNormal = __normal;
            _wallSide = __side;

            Vector3 __wallForward = Vector3.Cross(_wallNormal, __up);
            if (Vector3.Dot(__wallForward, Motor.CharacterForward) < 0f)
            {
                __wallForward = -__wallForward;
            }

            // Along the wall: accelerate towards wall-run speed (keep anything faster).
            float __alongSpeed = Vector3.Dot(currentVelocity, __wallForward);
            float __targetAlong = Mathf.Max(__alongSpeed, WallRunSpeed);
            __alongSpeed = Mathf.MoveTowards(Mathf.Max(__alongSpeed, 0f), __targetAlong, WallRunAcceleration * deltaTime);

            // Vertical: the first tick kills any fall, then reduced gravity.
            float __verticalSpeed = Vector3.Dot(currentVelocity, __up);
            if (_wallRunTimer <= deltaTime + 0.0001f)
            {
                __verticalSpeed = Mathf.Max(0f, __verticalSpeed);
            }
            __verticalSpeed += Vector3.Dot(Gravity, __up) * WallRunGravityMultiplier * deltaTime;

            currentVelocity = __wallForward * __alongSpeed + __up * __verticalSpeed - _wallNormal * WallRunStickSpeed;

            if (_jumpRequested)
            {
                // Wall jump: off the wall and up, keeping the run speed.
                Motor.ForceUnground();
                currentVelocity = __wallForward * __alongSpeed + _wallNormal * WallJumpSideSpeed + __up * WallJumpUpSpeed;
                if (!WallJumpRefreshesAirJumps)
                {
                    _airJumpsUsed = MaxAirJumps;
                }
                MarkJumped(false);
                TransitionToState(PlayerMovementState.Default);
            }
        }

        #endregion

        #region Ledge hang / climb

        private bool TryFindLedge()
        {
            if (!EnableLedgeGrab || Time.time - _lastLedgeReleaseTime < LedgeRegrabCooldown)
            {
                return false;
            }

            Vector3 __up = Motor.CharacterUp;
            if (Vector3.Dot(Motor.Velocity, __up) > LedgeGrabMaxUpwardSpeed || _rawMoveInput.y < -0.1f)
            {
                return false;
            }

            Vector3 __position = Motor.TransientPosition;
            Vector3 __forward = Motor.CharacterForward;

            // 1. A wall in front, at chest height
            Vector3 __wallOrigin = __position + __up * LedgeWallCheckHeight;
            if (!Physics.Raycast(__wallOrigin, __forward, out RaycastHit __wallHit, CapsuleRadius + LedgeForwardCheckDistance, LedgeLayers, QueryTriggerInteraction.Ignore) ||
                !IsColliderValidForCollisions(__wallHit.collider))
            {
                return false;
            }

            Vector3 __wallNormal = Vector3.ProjectOnPlane(__wallHit.normal, __up);
            if (__wallNormal.sqrMagnitude < 0.25f)
            {
                return false; // Not a wall (floor/ceiling-ish surface)
            }
            __wallNormal.Normalize();

            // 2. A walkable top surface just behind the wall face, within reach
            const float __inset = 0.15f;
            Vector3 __topOrigin = __wallHit.point - __wallNormal * __inset + __up * (LedgeReachHeight - Vector3.Dot(__wallHit.point - __position, __up) + 0.05f);
            float __topDistance = LedgeReachHeight - LedgeMinHeight + 0.05f;
            if (Physics.CheckSphere(__topOrigin, 0.05f, LedgeLayers, QueryTriggerInteraction.Ignore))
            {
                return false; // Probe starts inside geometry: no open ledge here
            }
            if (!Physics.Raycast(__topOrigin, -__up, out RaycastHit __topHit, __topDistance, LedgeLayers, QueryTriggerInteraction.Ignore) ||
                Vector3.Angle(__topHit.normal, __up) > LedgeMaxSurfaceAngle)
            {
                return false;
            }

            float __ledgeHeight = Vector3.Dot(__topHit.point - __position, __up);
            if (__ledgeHeight < LedgeMinHeight || __ledgeHeight > LedgeReachHeight)
            {
                return false;
            }

            _ledgeNormal = __wallNormal;
            _ledgeEdgePoint = __topHit.point + __wallNormal * __inset;
            _ledgeHangPosition = _ledgeEdgePoint + __wallNormal * (CapsuleRadius + LedgeHangWallGap) - __up * LedgeHangHeight;
            _ledgeStandPosition = __topHit.point - __wallNormal * (CapsuleRadius + LedgeClimbForwardDistance) + __up * 0.02f;
            return true;
        }

        private bool HasRoomToClimb()
        {
            return Motor.CharacterOverlap(_ledgeStandPosition, Motor.TransientRotation, _probedColliders,
                       Motor.CollidableLayers, QueryTriggerInteraction.Ignore) == 0;
        }

        /// <summary>World-space hand positions on the ledge, for arm IK while hanging.</summary>
        public void GetLedgeHandPoints(out Vector3 left, out Vector3 right)
        {
            Vector3 __tangent = Vector3.Cross(Motor.CharacterUp, _ledgeNormal).normalized; // character's right when facing the wall
            left = _ledgeEdgePoint - __tangent * LedgeHandSpacing;
            right = _ledgeEdgePoint + __tangent * LedgeHandSpacing;
        }

        private void LedgeJumpBack()
        {
            TransitionToState(PlayerMovementState.Default);
            Motor.ForceUnground();
            Motor.BaseVelocity = _ledgeNormal * LedgeJumpBackSpeed + Motor.CharacterUp * LedgeJumpUpSpeed;
            MarkJumped(false);
        }

        private void UpdateLedgeClimbVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            _climbTimer += deltaTime;
            float __t = Mathf.Clamp01(_climbTimer / Mathf.Max(0.01f, LedgeClimbDuration));

            Vector3 __up = Motor.CharacterUp;
            float __riseHeight = Vector3.Dot(_ledgeStandPosition - _climbStartPosition, __up);
            Vector3 __risePoint = _climbStartPosition + __up * __riseHeight;

            Vector3 __desired;
            if (__t < LedgeClimbRisePortion)
            {
                float __k = Mathf.SmoothStep(0f, 1f, __t / LedgeClimbRisePortion);
                __desired = Vector3.Lerp(_climbStartPosition, __risePoint, __k);
            }
            else
            {
                float __k = Mathf.SmoothStep(0f, 1f, (__t - LedgeClimbRisePortion) / (1f - LedgeClimbRisePortion));
                __desired = Vector3.Lerp(__risePoint, _ledgeStandPosition, __k);
            }

            currentVelocity = (__desired - Motor.TransientPosition) / deltaTime;

            if (__t >= 1f)
            {
                currentVelocity = Vector3.zero;
                TransitionToState(PlayerMovementState.Default);
            }
        }

        #endregion

        #region Dash

        private bool CanDash(bool grounded)
        {
            return EnableDash &&
                   !IsOnLedge &&
                   CurrentState != PlayerMovementState.Dashing &&
                   _dashCharges >= 1f &&
                   Time.time - _lastDashTime >= DashCooldown &&
                   (grounded || AllowAirDash);
        }

        private void RechargeDashes(float deltaTime)
        {
            if (_dashCharges < MaxDashCharges && DashRechargeTime > 0f)
            {
                _dashCharges = Mathf.Min(MaxDashCharges, _dashCharges + deltaTime / DashRechargeTime);
            }
        }

        private void UpdateDashVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            _dashTimer += deltaTime;
            Vector3 __direction = _dashDirection;
            if (Motor.GroundingStatus.IsStableOnGround)
            {
                __direction = Motor.GetDirectionTangentToSurface(_dashDirection, Motor.GroundingStatus.GroundNormal);
            }
            currentVelocity = __direction * DashSpeed;

            if (_dashTimer >= DashDuration)
            {
                float __exitSpeed = Mathf.Max(DashSpeed * DashExitSpeedMultiplier, Mathf.Min(_preDashPlanarSpeed, DashSpeed));
                __exitSpeed = Mathf.Min(__exitSpeed, Mathf.Max(SprintSpeed, _preDashPlanarSpeed));
                currentVelocity = _dashDirection * __exitSpeed;
                TransitionToState(PlayerMovementState.Default);
            }
        }

        #endregion

        #region Grappling

        private void UpdateGrappleVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            Vector3 __up = Motor.CharacterUp;

            if (_jumpRequested && GrappleJumpHeight > 0f)
            {
                // Jump off the rope: keep momentum, add an upward kick.
                float __jumpSpeed = Mathf.Sqrt(2f * Gravity.magnitude * GrappleJumpHeight);
                currentVelocity += __up * Mathf.Max(0f, __jumpSpeed - Mathf.Max(0f, Vector3.Dot(currentVelocity, __up)) * 0.5f);
                MarkJumped(true);
                _jumpCutApplied = true;
                TransitionToState(PlayerMovementState.Default);
                return;
            }

            if (_grapple == null || !_grapple.UpdateGrappleVelocity(ref currentVelocity, deltaTime))
            {
                TransitionToState(PlayerMovementState.Default);
                return;
            }

            // Don't let ground snapping hold us down while being pulled anywhere but into the ground.
            if (Motor.GroundingStatus.IsStableOnGround && Vector3.Dot(currentVelocity, __up) > -0.01f)
            {
                Motor.ForceUnground(0.05f);
            }
        }

        #endregion

        #region Public API

        /// <summary>Called by the hook when it catches. The hook then drives velocity until EndGrapple.</summary>
        public void BeginGrapple(PlayerGrapplingHook hook)
        {
            if (hook == null || !CanStartGrapple)
            {
                return;
            }

            _grapple = hook;
            TransitionToState(PlayerMovementState.Grappling);
        }

        /// <summary>Lets go of the hook, keeping the current velocity.</summary>
        public void EndGrapple()
        {
            if (CurrentState == PlayerMovementState.Grappling)
            {
                TransitionToState(PlayerMovementState.Default);
            }
        }

        public void AddVelocity(Vector3 velocity)
        {
            _internalVelocityAdd += velocity;
        }

        /// <summary>
        /// Throws the character into the air (e.g. a jump pad). On the next physics step it leaves the ground and any
        /// special state, and <paramref name="velocity"/> is added to its velocity, or replaces it when
        /// <paramref name="resetVelocity"/> is true (so the path doesn't depend on how it arrived).
        /// </summary>
        public void Launch(Vector3 velocity, bool resetVelocity)
        {
            Debug.Log("Launch called");
            _launchPending = true;
            _launchVelocity = velocity;
            _launchResetsVelocity = resetVelocity;
        }

        /// <summary>Moves the character instantly (e.g. after dismounting). Clears velocity and state.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            TransitionToState(PlayerMovementState.Default);
            Motor.SetPositionAndRotation(position, rotation);
            Motor.BaseVelocity = Vector3.zero;
            _internalVelocityAdd = Vector3.zero;
            _launchPending = false;
            _jumpRequested = false;
            _dashRequested = false;
            _slideRequested = false;
        }

        /// <summary>Clears all held/toggled inputs (call when control is taken away from the player).</summary>
        public void ClearInputs()
        {
            PlayerCharacterControllerInputs __empty = new PlayerCharacterControllerInputs { CameraRotation = Motor.TransientRotation };
            SetInputs(ref __empty);
            _sprintToggled = false;
            _crouchToggled = false;
            _jumpRequested = false;
            _dashRequested = false;
            _slideRequested = false;
        }

        #endregion

        #region Compatibility API (same names as Arena.PlayerMovement, used by the copied arm motions)

        public bool IsPlayerGrounded() => _groundedThisFrame;
        public bool WasGrounded() => _groundedLastFrame;
        /// <summary>Time.time when the character last left the ground (by jumping or falling).</summary>
        public float GetLastJumpTime() => _lastLeftGroundTime;
        public bool IsJumping() => _isJumping;
        public Vector3 GetVelocity() => Motor.Velocity;
        public float GetMultiplierForward() => 1f;
        public float GetMultiplierSideways() => SidewaysSpeedMultiplier;
        public float GetMultiplierBackwards() => BackwardsSpeedMultiplier;

        #endregion
    }
}
