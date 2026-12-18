using KinematicCharacterController.Examples;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Octo.Robot.Standalone
{
    /// <summary>
    /// Drives a robot straight from the pad or the keyboard and mouse, in place of Lokko's octopus pilot
    /// (OctopusRobotPilot), which needs the whole octopus. It sits in the robot as soon as the scene starts, keeps
    /// itself at the robot's feet (the point the camera orbits), and runs the robot's camera the octopus pilot's way:
    /// pulled back to the robot's settings, slowed while the hammer is aimed, pulled back, raised and turned after the
    /// robot in a jetpack glide, held still while the robot is destroyed and put behind it when it comes back.
    /// <para>
    /// Buttons, as in Lokko: move = left stick / WASD, look = right stick / mouse, jump = Cross / Space, punch = R2 / F,
    /// power (hammer slam with punch) = L1 / E, aim the hammer = L2 / right mouse (punch throws it), glide on the
    /// jetpack = Circle / C, dash = Square / Shift. Esc frees the mouse cursor; a click takes it again.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RobotPadPilot : MonoBehaviour, IRobotPilot, IRobotInputSource, IRobotPowerSource, IRobotAimSource,
        IRobotGlideSource, IRobotDashSource
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Robot")]
        [Required("The robot to drive: the seat on the robot in the scene.")]
        [SceneObjectsOnly]
        [Tooltip("The seat of the robot this sits in when the scene starts.")]
        private OctoRobotSeat _seat;

        [SerializeField]
        [TitleGroup("Camera", "How far back and how high it sits is on the robot's settings asset, Pilot tab")]
        [Required("Without the camera nothing follows the robot.")]
        [SceneObjectsOnly]
        [Tooltip("The orbit camera that follows the robot (the camera rig's OctoKinematicCharacterCamera).")]
        private OctoKinematicCharacterCamera _camera;

        [SerializeField]
        [TitleGroup("Camera")]
        [Tooltip("Mouse movement to look input, as Lokko's octopus input scales it.")]
        [MinValue(0)] private float _mouseLookScale = 0.05f;

        [SerializeField]
        [TitleGroup("Camera")]
        [Tooltip("Keeps the mouse cursor locked to the game view while playing. Esc frees it, a click takes it again.")]
        private bool _lockCursor = true;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>Stick movement smaller than this is ignored, as the octopus's own movement does.</summary>
        private const float StickDeadZone = 0.1f;

        #endregion

        #region [ ===== Private State ===== ]

        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _punch;
        private InputAction _power;
        private InputAction _aim;
        private InputAction _glide;
        private InputAction _dash;

        private bool _jumpPressed;
        private bool _dashPressed;
        private bool _seatAsked;

        private OctoRobot _robot;
        private OctoRobotHammerThrow _throw;
        private OctoRobotJetpack _jetpack;
        private Transform _inputSpace;

        private bool _cameraTaken;
        private bool _cameraLookLocked;
        private bool _cameraLookSlowed;
        private bool _cameraDistanceScaled;
        private bool _cameraHeightLifted;
        private bool _cameraAutoTurning;
        private float _cameraBlend = 1f;
        private float _blendFromHeight;
        private float _blendFromDistance;

        // While the camera turns by itself after the gliding robot, the stick steers the way it did when it was pushed.
        private bool _steerHolding;
        private float _steerHeldFrom;
        private Vector2 _steerHeldStick;

        // While it glides, the way it is steered turns round at one steady speed.
        private bool _glideSteering;
        private float _glideHeading;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddBinding("<Gamepad>/leftStick");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");

            _look = new InputAction("Look", InputActionType.Value);
            _look.AddBinding("<Gamepad>/rightStick");
            _look.AddBinding("<Mouse>/delta").WithProcessor($"scaleVector2(x={_mouseLookScale},y={_mouseLookScale})");

            _jump = Button("Jump", "<Gamepad>/buttonSouth", "<Keyboard>/space");
            _punch = Button("Punch", "<Gamepad>/rightTrigger", "<Keyboard>/f");
            _power = Button("Power", "<Gamepad>/leftShoulder", "<Keyboard>/e");
            _aim = Button("Aim", "<Gamepad>/leftTrigger", "<Mouse>/rightButton");
            _glide = Button("Glide", "<Gamepad>/buttonEast", "<Keyboard>/c");
            _dash = Button("Dash", "<Gamepad>/buttonWest", "<Keyboard>/shift");
        }

        private void OnEnable()
        {
            RobotPilotRegistry.Register(this);
            SetActions(true);
        }

        private void OnDisable()
        {
            RobotPilotRegistry.Unregister(this);
            SetActions(false);
            LetGoOfRobot();
        }

        private void OnDestroy()
        {
            _move?.Dispose();
            _look?.Dispose();
            _jump?.Dispose();
            _punch?.Dispose();
            _power?.Dispose();
            _aim?.Dispose();
            _glide?.Dispose();
            _dash?.Dispose();
        }

        private void Start()
        {
            if (_camera != null) _camera.SetFollowTransform(transform);
            if (_lockCursor) LockCursor(true);
        }

        private void Update()
        {
            // Asked once the robot has had its first frame and stands parked; the seat sits us down from its own Update.
            if (!_seatAsked && _robot == null && _seat != null)
            {
                _seat.SeatPilot();
                _seatAsked = true;
            }

            if (OctoHitStop.IsGamePaused) return;
            if (_robot == null) return;

            if (_jump.WasPressedThisFrame()) _jumpPressed = true;
            if (_dash.WasPressedThisFrame()) _dashPressed = true;

            if (_lockCursor)
            {
                Keyboard __keyboard = Keyboard.current;
                Mouse __mouse = Mouse.current;
                if (__keyboard != null && __keyboard.escapeKey.wasPressedThisFrame) LockCursor(false);
                else if (__mouse != null && __mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);
            }
        }

        private void LateUpdate()
        {
            if (_robot != null)
            {
                PinToRobot();
                TickCameraLock();
                TickAimLook();
                TickGlideZoom();
                TickSteeringHold();
                TickCameraBlend();
            }

            if (_camera != null)
            {
                Vector2 __look = Cursor.lockState == CursorLockMode.Locked || Mouse.current == null || !_lockCursor
                    ? _look.ReadValue<Vector2>()
                    : Vector2.zero;
                _camera.UpdateWithInputWithWorldUp(Time.deltaTime, 0f, __look);
            }
        }

        #endregion

        #region [ ===== IRobotInputSource ===== ]

        /// <summary>
        /// The stick, against the camera, as the robot steers by it. Turned back by however far the camera has turned by
        /// itself since the stick was pushed, so that it keeps the way it had then; in a glide, the way it steers comes
        /// round to that at a steady speed.
        /// </summary>
        public Vector2 Move
        {
            get
            {
                Vector2 __stick = HeldStick;
                if (__stick == Vector2.zero) return __stick;

                float __heading = _glideHeading;
                if (!_glideSteering)
                {
                    if (GlideTurnSpeed <= 0f) return __stick;
                    __heading = RobotHeading;
                }

                float __against = Mathf.DeltaAngle(SpaceHeading, __heading) * Mathf.Deg2Rad;
                return new Vector2(Mathf.Sin(__against), Mathf.Cos(__against)) * Mathf.Min(1f, __stick.magnitude);
            }
        }

        public bool PunchHeld => _punch.IsPressed() && !OctoHitStop.IsGamePaused;

        public bool PowerHeld => _power.IsPressed() && !OctoHitStop.IsGamePaused;

        public bool AimHeld => _aim.IsPressed() && !OctoHitStop.IsGamePaused;

        public bool GlideHeld => _glide.IsPressed() && !OctoHitStop.IsGamePaused;

        public Transform InputSpace => _inputSpace;

        public bool ConsumeJumpPressed()
        {
            bool __pressed = _jumpPressed;
            _jumpPressed = false;
            return __pressed;
        }

        public bool ConsumeDashPressed()
        {
            bool __pressed = _dashPressed;
            _dashPressed = false;
            return __pressed;
        }

        #endregion

        #region [ ===== IRobotPilot ===== ]

        public Transform PilotTransform => transform;

        public IRobotInputSource Input => this;

        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Piloting")]
        public OctoRobot Robot => _robot;

        public bool CanBoard => _robot == null;

        public bool IsTargetable => true;

        /// <summary>Boarding is only ever asked for once, at the start (see Update): no button for it.</summary>
        public bool ConsumeBoardRequest() => false;

        public bool TrySeat(OctoRobot __robot, Transform __seatAnchor)
        {
            if (__robot == null) return false;

            _robot = __robot;
            _throw = __robot.GetComponent<OctoRobotHammerThrow>();
            _jetpack = __robot.GetComponent<OctoRobotJetpack>();
            _jumpPressed = false;
            _dashPressed = false;

            Camera __main = Camera.main;
            _inputSpace = __main != null ? __main.transform : null;

            __robot.SizeChanged += HandleRobotSizeChanged;

            PinToRobot();
            TakeCamera();
            if (_camera != null) _camera.ResetCameraToDefault();
            return true;
        }

        public void Unseat(Vector3 __exitPosition, Quaternion __exitRotation)
        {
            OctoRobot __robot = _robot;
            LetGoOfRobot();
            transform.SetPositionAndRotation(__exitPosition, __exitRotation);
            _seatAsked = false;
            if (__robot != null) __robot.ReleaseInput();
        }

        public void OnRobotRespawned(OctoRobot __robot)
        {
            if (__robot == null || __robot != _robot) return;

            PinToRobot();
            PutCameraBehindRobot();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private static InputAction Button(string __name, string __pad, string __keys)
        {
            var __action = new InputAction(__name, InputActionType.Button);
            __action.AddBinding(__pad);
            __action.AddBinding(__keys);
            return __action;
        }

        private void SetActions(bool __on)
        {
            foreach (InputAction __action in new[] { _move, _look, _jump, _punch, _power, _aim, _glide, _dash })
            {
                if (__action == null) continue;
                if (__on) __action.Enable();
                else __action.Disable();
            }
        }

        private static void LockCursor(bool __locked)
        {
            Cursor.lockState = __locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !__locked;
        }

        /// <summary>At the robot's feet, upright and facing its way: the point the camera orbits.</summary>
        private void PinToRobot()
        {
            Transform __robot = _robot.transform;
            transform.SetPositionAndRotation(__robot.position, Quaternion.Euler(0f, __robot.eulerAngles.y, 0f));
        }

        private void LetGoOfRobot()
        {
            ReleaseCamera();

            if (_robot != null) _robot.SizeChanged -= HandleRobotSizeChanged;
            _robot = null;
            _throw = null;
            _jetpack = null;
            _inputSpace = null;
            _jumpPressed = false;
            _dashPressed = false;
        }

        private void HandleRobotSizeChanged(OctoRobot __robot) => StartCameraBlend();

        /// <summary>The stick as it is pushed, nothing under the dead zone.</summary>
        private Vector2 RawStick
        {
            get
            {
                Vector2 __stick = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
                return __stick.sqrMagnitude < StickDeadZone * StickDeadZone ? Vector2.zero : __stick;
            }
        }

        /// <summary>The stick, turned back by however far the camera has turned by itself since it was pushed.</summary>
        private Vector2 HeldStick
        {
            get
            {
                Vector2 __stick = RawStick;
                float __held = SteeringHeldTurn;
                if (__held == 0f || __stick == Vector2.zero) return __stick;

                float __radians = __held * Mathf.Deg2Rad;
                float __cos = Mathf.Cos(__radians);
                float __sin = Mathf.Sin(__radians);
                return new Vector2(__stick.x * __cos - __stick.y * __sin, __stick.x * __sin + __stick.y * __cos);
            }
        }

        private float SteeringHeldTurn => _steerHolding && _cameraTaken && _camera != null ? _camera.AutoTurned - _steerHeldFrom : 0f;

        /// <summary>The camera's forward, flattened, as a heading in degrees round from world forward.</summary>
        private float SpaceHeading
        {
            get
            {
                if (_inputSpace == null) return 0f;

                Vector3 __forward = Vector3.ProjectOnPlane(_inputSpace.forward, Vector3.up);
                if (__forward.sqrMagnitude < 0.0001f) __forward = Vector3.ProjectOnPlane(_inputSpace.up, Vector3.up);
                return Mathf.Atan2(__forward.x, __forward.z) * Mathf.Rad2Deg;
            }
        }

        private float RobotHeading
        {
            get
            {
                if (_robot == null) return SpaceHeading;

                Vector3 __facing = Vector3.ProjectOnPlane(_robot.transform.forward, Vector3.up);
                return __facing.sqrMagnitude > 0.0001f ? Mathf.Atan2(__facing.x, __facing.z) * Mathf.Rad2Deg : SpaceHeading;
            }
        }

        #endregion

        #region [ ===== Camera ===== ]

        private void TakeCamera()
        {
            if (_camera == null || _robot == null || _robot.Config == null) return;

            _cameraTaken = true;
            StartCameraBlend();
        }

        /// <summary>Eases the camera to where the robot's settings put it, at the size the robot is.</summary>
        private void StartCameraBlend()
        {
            if (!_cameraTaken || _camera == null || _robot == null || _robot.Config == null) return;

            OctoRobotConfig __config = _robot.Config;
            float __size = _robot.Size;

            _blendFromHeight = _camera.TargetHeightOffset;
            _blendFromDistance = _camera.TargetDistance;
            _camera.MaxDistance = Mathf.Max(_camera.MaxDistance, __config.cameraMaxDistance * __size, __config.cameraDistance * __size);
            _cameraBlend = 0f;
        }

        private void TickCameraBlend()
        {
            if (!_cameraTaken || _camera == null || _cameraBlend >= 1f) return;

            OctoRobotConfig __config = _robot.Config;
            if (__config == null) return;

            _cameraBlend = __config.cameraBlendTime > 0f
                ? Mathf.MoveTowards(_cameraBlend, 1f, Time.unscaledDeltaTime / __config.cameraBlendTime)
                : 1f;

            float __eased = Mathf.SmoothStep(0f, 1f, _cameraBlend);
            float __size = _robot.Size;
            _camera.TargetHeightOffset = Mathf.Lerp(_blendFromHeight, __config.cameraHeightOffset * __size, __eased);
            _camera.SetTargetDistance(Mathf.Lerp(_blendFromDistance, __config.cameraDistance * __size, __eased));
        }

        /// <summary>No look input while the robot is destroyed and coming back.</summary>
        private void TickCameraLock()
        {
            RobotState __state = _robot.State;
            bool __locked = _cameraTaken && (__state == RobotState.Dead || __state == RobotState.Respawning);
            if (__locked == _cameraLookLocked) return;

            _cameraLookLocked = __locked;
            if (_camera != null) _camera.LookInputLocked = __locked;
        }

        /// <summary>Slower look while the hammer is aimed, by the hammer settings' Look Sensitivity Decrease.</summary>
        private void TickAimLook()
        {
            float __scale = 1f;
            if (_cameraTaken && _throw != null && _throw.Settings != null)
            {
                float __slowest = 1f - Mathf.Clamp01(_throw.Settings.aimLookDecrease / 100f);
                __scale = Mathf.Lerp(1f, __slowest, _throw.AimWeight);
            }

            SetCameraLookScale(__scale);
        }

        private void SetCameraLookScale(float __scale)
        {
            bool __slowed = __scale < 1f;
            if (!__slowed && !_cameraLookSlowed) return;

            _cameraLookSlowed = __slowed;
            if (_camera != null) _camera.LookSpeedScale = __scale;
        }

        /// <summary>In a jetpack glide: further back, higher, and turned after the robot, as the jetpack settings say.</summary>
        private void TickGlideZoom()
        {
            float __scale = 1f;
            float __lift = 0f;
            float __turn = 0f;
            if (_cameraTaken && _jetpack != null && _jetpack.Settings != null && _camera != null)
            {
                float __aim = _throw != null ? _throw.AimWeight : 0f;
                float __weight = _jetpack.CameraWeight * (1f - __aim);
                __scale = 1f + Mathf.Max(0f, _jetpack.Settings.cameraZoomOut) / 100f * __weight;
                __lift = _camera.TargetHeightOffset * Mathf.Max(0f, _jetpack.Settings.cameraRaise) / 100f * __weight;
                if (_jetpack.Settings.autoRotateCamera)
                    __turn = Mathf.Max(0f, _jetpack.Settings.cameraTurnSpeed) * __weight;
            }

            SetCameraDistanceScale(__scale);
            SetCameraHeightLift(__lift);
            SetCameraAutoTurn(__turn);
        }

        private void SetCameraDistanceScale(float __scale)
        {
            bool __scaled = __scale > 1f;
            if (!__scaled && !_cameraDistanceScaled) return;

            _cameraDistanceScaled = __scaled;
            if (_camera != null) _camera.DistanceScale = __scale;
        }

        private void SetCameraHeightLift(float __lift)
        {
            bool __lifted = __lift > 0f;
            if (!__lifted && !_cameraHeightLifted) return;

            _cameraHeightLifted = __lifted;
            if (_camera != null) _camera.HeightLift = __lift;
        }

        private void SetCameraAutoTurn(float __speed)
        {
            bool __turning = __speed > 0f;
            if (!__turning && !_cameraAutoTurning) return;

            _cameraAutoTurning = __turning;
            if (_camera == null) return;

            _camera.AutoTurnSpeed = __speed;
            _camera.AutoTurnFacing = __turning && _robot != null ? _robot.transform.forward : Vector3.zero;
        }

        /// <summary>The stick keeps the way it had while the camera turns by itself after the gliding robot.</summary>
        private void TickSteeringHold()
        {
            Vector2 __stick = RawStick;
            if (!_cameraTaken || _camera == null || __stick == Vector2.zero)
            {
                _steerHolding = false;
                _glideSteering = false;
                return;
            }

            float __reaim = _jetpack != null && _jetpack.Settings != null ? _jetpack.Settings.stickReaimAngle : 180f;
            if (!_steerHolding || Vector2.Angle(__stick, _steerHeldStick) > __reaim)
            {
                _steerHolding = true;
                _steerHeldFrom = _camera.AutoTurned;
                _steerHeldStick = __stick;
            }

            float __turnSpeed = GlideTurnSpeed;
            if (__turnSpeed <= 0f)
            {
                if (_glideSteering) HoldGlideHeading(__stick);
                return;
            }

            if (!_glideSteering)
            {
                _glideSteering = true;
                _glideHeading = RobotHeading;
            }

            Vector2 __held = HeldStick;
            float __wanted = SpaceHeading + Mathf.Atan2(__held.x, __held.y) * Mathf.Rad2Deg;
            float __step = __turnSpeed * Time.deltaTime;
            _glideHeading = Mathf.MoveTowardsAngle(_glideHeading, __wanted, __step * Mathf.Min(1f, __stick.magnitude));

            _camera.TurnAlong(Mathf.Clamp(__stick.x, -1f, 1f) * __step);
        }

        private void HoldGlideHeading(Vector2 __stick)
        {
            _glideSteering = false;

            float __pointed = SpaceHeading + Mathf.Atan2(__stick.x, __stick.y) * Mathf.Rad2Deg;
            _steerHeldFrom = _camera.AutoTurned - Mathf.DeltaAngle(_glideHeading, __pointed);
        }

        private float GlideTurnSpeed
        {
            get
            {
                if (!_cameraTaken || _camera == null || _robot == null || _jetpack == null || _jetpack.Settings == null) return 0f;
                if (!_jetpack.Settings.autoRotateCamera || !_jetpack.IsFlying) return 0f;
                if (_throw != null && _throw.HoldsRobot) return 0f;

                return Mathf.Max(0f, _jetpack.Settings.glideTurnSpeed);
            }
        }

        /// <summary>Straight behind the robot, at its settings' distance, all at once: after a respawn.</summary>
        private void PutCameraBehindRobot()
        {
            if (_camera == null) return;

            _steerHolding = false;
            _glideSteering = false;
            _camera.ResetCameraToDefault();

            OctoRobotConfig __config = _robot.Config;
            if (_cameraTaken && __config != null) _camera.SetTargetDistance(__config.cameraDistance * _robot.Size);
        }

        private void ReleaseCamera()
        {
            if (_cameraLookLocked && _camera != null) _camera.LookInputLocked = false;
            _cameraLookLocked = false;
            SetCameraLookScale(1f);
            SetCameraDistanceScale(1f);
            SetCameraHeightLift(0f);
            SetCameraAutoTurn(0f);
            _steerHolding = false;
            _glideSteering = false;
            _cameraTaken = false;
        }

        #endregion
    }
}
