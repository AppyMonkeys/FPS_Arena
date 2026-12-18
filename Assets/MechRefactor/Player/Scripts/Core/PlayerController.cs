using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// The player's brain, the walker equivalent of MechMovementController: receives input from PlayerInputHandler's
    /// UnityEvents, turns it into per-frame commands for the character (movement), camera (look/FOV/tilt) and weapons,
    /// and coordinates the cross-cutting bits (sprint blocked by weapons, ledge hang holstering the gun, mounting).
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private PlayerCharacterController _character;
        [SerializeField] private PlayerCameraController _cameraController;
        [SerializeField] private PlayerWeaponController _weapons;
        [SerializeField] private PlayerArmsAnimator _armsAnimator;
        [SerializeField] private PlayerLowerWeapon _lowerWeapon;
        [SerializeField] private PlayerInputHandler _inputHandler;
        [SerializeField] private PlayerMount _mount;
        [SerializeField] private PlayerPickupInteractor _pickupInteractor;
        [SerializeField] private PlayerGrapplingHook _grapplingHook;

        [Header("Mounting")]
        [Tooltip("Objects hidden while the player is inside a vehicle (the character body and the arms rig).")]
        [SerializeField] private GameObject[] _hideWhileMounted;

        [Header("Wall Run")]
        [Tooltip("Camera roll while wall running, in degrees (rolls away from the wall).")]
        [SerializeField] private float _wallRunCameraTilt = 12f;

        [Header("Ledge Grab")]
        [Tooltip("Existing arm IK helper on the arms rig. Its hand targets are placed on the ledge while hanging.")]
        [SerializeField] private LedgeGrabArms _ledgeGrabArms;
        [SerializeField] private Vector3 _leftHandLedgeOffset;
        [SerializeField] private Vector3 _rightHandLedgeOffset;
        [SerializeField] private bool _holsterWeaponOnLedge = true;

        [Header("Audio")]
        [SerializeField] private AudioClip _jumpClip;
        [SerializeField] private AudioClip _landClip;
        [SerializeField] private float _minLandSpeedForSound = 2f;

        // Raw input state, set by the input handler's events
        private Vector2 _moveInput;
        private Vector2 _lookInput;
        private bool _jumpHeld;
        private bool _jumpPressed;
        private bool _sprintHeld;
        private bool _sprintPressed;
        private bool _crouchHeld;
        private bool _crouchPressed;
        private bool _dashPressed;

        private bool _isMounted;
        private bool _wasOnLedge;

        public bool IsMounted => _isMounted;
        public PlayerCharacterController Character => _character;
        public PlayerCameraController CameraController => _cameraController;

        #region Unity

        private void OnEnable()
        {
            _character.Jumped += OnJumped;
            _character.Landed += OnLanded;
        }

        private void OnDisable()
        {
            _character.Jumped -= OnJumped;
            _character.Landed -= OnLanded;
        }

        private void Update()
        {
            if (_isMounted)
            {
                return;
            }

            HandleCharacterInputs();
            HandleCameraAndWeapons();
            HandleLedgeState();
        }

        #endregion

        #region Per-frame

        private void HandleCharacterInputs()
        {
            PlayerCharacterControllerInputs __inputs = new PlayerCharacterControllerInputs
            {
                MoveAxisForward = _moveInput.y,
                MoveAxisRight = _moveInput.x,
                CameraRotation = _cameraController.LookRotation,
                JumpDown = _jumpPressed,
                JumpHeld = _jumpHeld,
                SprintDown = _sprintPressed,
                SprintHeld = _sprintHeld,
                SprintBlocked = !_weapons.AllowsSprint(),
                CrouchDown = _crouchPressed,
                CrouchHeld = _crouchHeld,
                DashDown = _dashPressed,
            };
            _character.SetInputs(ref __inputs);

            // Presses are one-shot: consume them once handed to the character.
            _jumpPressed = false;
            _sprintPressed = false;
            _crouchPressed = false;
            _dashPressed = false;
        }

        private void HandleCameraAndWeapons()
        {
            _cameraController.AddLookInput(_lookInput);

            _weapons.SetMoveInput(_moveInput);
            _weapons.SetLookInput(_lookInput);
            _weapons.SetRunning(_character.IsSprinting);

            _cameraController.SetFieldOfViewMultiplier(_weapons.GetWorldFieldOfViewMultiplier());
            _cameraController.SetTilt(-_character.WallRunSide * _wallRunCameraTilt);
        }

        private void HandleLedgeState()
        {
            bool __onLedge = _character.IsOnLedge;
            if (__onLedge != _wasOnLedge)
            {
                _wasOnLedge = __onLedge;
                _weapons.SetTraversalBlocked(__onLedge, _holsterWeaponOnLedge);
                _cameraController.SetLedgeMode(__onLedge, -_character.LedgeWallNormal);
                if (_ledgeGrabArms != null)
                {
                    _ledgeGrabArms.Ledge = __onLedge;
                }
            }

            if (__onLedge && _ledgeGrabArms != null)
            {
                // LedgeGrabArms moves its IK targets (in their parent's space) towards these each frame.
                _character.GetLedgeHandPoints(out Vector3 __left, out Vector3 __right);
                SetLedgeHand(ref _ledgeGrabArms.leftArmLedge, _ledgeGrabArms.IK_Arm_Left_Target, __left - _leftHandLedgeOffset);
                SetLedgeHand(ref _ledgeGrabArms.rightArmLedge, _ledgeGrabArms.IK_Arm_Right_Target, __right - _rightHandLedgeOffset);
            }
        }

        private static void SetLedgeHand(ref LedgeTransform ledgeTransform, Transform ikTarget, Vector3 worldPoint)
        {
            if (ikTarget == null)
            {
                return;
            }

            Transform __space = ikTarget.parent;
            ledgeTransform.position = __space != null ? __space.InverseTransformPoint(worldPoint) : worldPoint;
        }

        #endregion

        #region Character events

        private void OnJumped(bool isAirJump)
        {
            PlayClip(_jumpClip, 0.5f);
        }

        private void OnLanded(float impactSpeed)
        {
            if (impactSpeed >= _minLandSpeedForSound)
            {
                PlayClip(_landClip, 0.5f);
            }
        }

        private static void PlayClip(AudioClip clip, float volume)
        {
            if (clip != null && AudioManagerServices.instance != null)
            {
                AudioManagerServices.instance.PlayOneShot(clip, new AudioSettings(volume, 0.0f, true));
            }
        }

        #endregion

        #region Input event targets (wired from PlayerInputHandler)

        public void SetMoveInput(Vector2 value) => _moveInput = value;

        public void SetLookInput(Vector2 value) => _lookInput = value;

        public void SetJumpInput(bool held)
        {
            _jumpPressed |= held && !_jumpHeld;
            _jumpHeld = held;
        }

        public void SetSprintInput(bool held)
        {
            _sprintPressed |= held && !_sprintHeld;
            _sprintHeld = held;
        }

        public void SetCrouchInput(bool held)
        {
            _crouchPressed |= held && !_crouchHeld;
            _crouchHeld = held;
        }

        public void Dash() => _dashPressed = true;

        public void SetLeanInput(float value) => _armsAnimator.SetLeanInput(value);

        public void SetFireInput(bool held) => _weapons.SetFireHeld(held);

        public void SetAimInput(bool held) => _weapons.SetAimHeld(held);

        public void SetGrappleInput(bool held)
        {
            if (_grapplingHook != null)
            {
                _grapplingHook.SetInput(held);
            }
        }

        public void Reload() => _weapons.TryReload();

        public void Inspect() => _weapons.TryInspect();
        
        public void ToggleHolster() => _weapons.TryToggleHolster();
        
         public void ToggleLowerWeapon()
         {
             if (_lowerWeapon != null)
             {
                 _lowerWeapon.ToggleLowered();
             }
         }
        
         public void ThrowGrenade() => _weapons.TryThrowGrenade();
        
         public void Melee() => _weapons.TryMelee();
        
        public void CycleWeapon(float direction) => _weapons.TryCycleWeapon(direction);

        /// <summary>Interact: mount a vehicle in range, otherwise try to pick something up.</summary>
        public void Interact()
        {
            if (_mount != null && _mount.TryMount())
            {
                return;
            }

            if (_pickupInteractor != null)
            {
                _pickupInteractor.TryPickup();
            }
        }

        #endregion

        #region Mounting (called by PlayerMount)

        public void OnMounted()
        {
            _isMounted = true;
            _inputHandler.DisablePlayerControls();
            _character.ClearInputs();
            _weapons.SetFireHeld(false);
            _weapons.SetAimHeld(false);
            if (_grapplingHook != null)
            {
                _grapplingHook.SetInput(false);
                _grapplingHook.Release();
            }
            _cameraController.SetLedgeMode(false);
            SetBodyVisible(false);
        }

        public void OnDismounted(Vector3 position, Quaternion rotation)
        {
            SetBodyVisible(true);
            _character.Teleport(position, rotation);
            _cameraController.SetLookRotation(rotation);
            _isMounted = false;
            _inputHandler.EnablePlayerControls();
        }

        private void SetBodyVisible(bool visible)
        {
            foreach (GameObject __go in _hideWhileMounted)
            {
                if (__go != null)
                {
                    __go.SetActive(visible);
                }
            }
        }

        #endregion
    }
}
