using Unity.Cinemachine;
using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// First-person camera rotation (same yaw/pitch model as MechCameraController).
    /// Rotates the arms rig, which carries the CameraHolder that the Cinemachine walker camera hard-locks to, so
    /// head-bob from the arm animations still reaches the camera. Rendering is done by the scene's CinemachineBrain,
    /// which is what lets the walker and mech cameras blend into each other.
    /// </summary>
    [DefaultExecutionOrder(-50)] // After KinematicCharacterSystem's interpolation (-100), before the CinemachineBrain.
    public class PlayerCameraController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Point the arms rig follows (the character's eye point).")]
        [SerializeField] private Transform _followPoint;
        [Tooltip("Root of the first-person arms rig. Positioned on the follow point and rotated by yaw/pitch.")]
        [SerializeField] private Transform _armsRoot;
        [Tooltip("Transform the Cinemachine camera locks to (inside the arms rig). Tilt and ledge free-look rotate it locally.")]
        [SerializeField] private Transform _cameraHolder;
        [SerializeField] private CinemachineCamera _virtualCamera;

        [Header("Rotation")]
        public float LookSensitivity = 0.1f;
        [Tooltip("0 = raw input (no smoothing).")]
        public float RotationSharpness = 0f;
        public float MinVerticalAngle = -89f;
        public float MaxVerticalAngle = 89f;
        public bool InvertX;
        public bool InvertY;

        [Header("Field of View")]
        public float BaseFieldOfView = 80f;
        [Tooltip("How quickly the field of view follows its target.")]
        public float FieldOfViewSharpness = 12f;

        [Header("Tilt")]
        [Tooltip("How quickly the camera roll (wall-run tilt) follows its target.")]
        public float TiltSharpness = 8f;

        [Header("Ledge Free-Look")]
        public float LedgeFreeLookYaw = 25f;
        public float LedgeFreeLookPitch = 20f;
        [Tooltip("How quickly the view turns to face the wall when grabbing a ledge.")]
        public float LedgeAlignSharpness = 10f;

        [Header("Cursor")]
        public bool LockCursorOnEnable = true;

        private float _yaw;
        private float _pitch;
        private float _smoothedYaw;
        private float _smoothedPitch;
        private float _freeLookYaw;
        private float _freeLookPitch;
        private float _tilt;
        private float _targetTilt;
        private float _fieldOfViewMultiplier = 1f;
        private float _currentFieldOfView;
        private bool _ledgeMode;
        private Vector3 _ledgeForward;
        private Vector2 _pendingLookDelta;
        private Quaternion _cameraHolderBaseRotation = Quaternion.identity;

        /// <summary>The look rotation (yaw/pitch, no roll). The character uses its planar part as movement basis.</summary>
        public Quaternion LookRotation => Quaternion.Euler(_smoothedPitch, _smoothedYaw, 0f);
        public CinemachineCamera VirtualCamera => _virtualCamera;
        public Transform CameraHolder => _cameraHolder;

        private void Awake()
        {
            Vector3 __euler = (_armsRoot != null ? _armsRoot.rotation : transform.rotation).eulerAngles;
            _yaw = _smoothedYaw = Mathf.DeltaAngle(0f, __euler.y);
            _pitch = _smoothedPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, __euler.x), MinVerticalAngle, MaxVerticalAngle);
            _currentFieldOfView = BaseFieldOfView;
            if (_cameraHolder != null)
            {
                _cameraHolderBaseRotation = _cameraHolder.localRotation;
            }
        }

        private void OnEnable()
        {
            if (LockCursorOnEnable)
            {
                SetCursorLocked(true);
            }
        }

        /// <summary>Queues a look delta (pointer delta or scaled stick). Consumed once per frame.</summary>
        public void AddLookInput(Vector2 delta)
        {
            _pendingLookDelta += delta;
        }

        public void SetFieldOfViewMultiplier(float multiplier) => _fieldOfViewMultiplier = multiplier;

        public void SetTilt(float degrees) => _targetTilt = degrees;

        /// <summary>Ledge mode locks the view towards the wall and turns look input into a clamped free-look.</summary>
        public void SetLedgeMode(bool enabled, Vector3 wallForward = default)
        {
            if (_ledgeMode == enabled)
            {
                return;
            }

            _ledgeMode = enabled;
            _ledgeForward = wallForward;
            if (!enabled)
            {
                // Fold the free-look into the normal view so letting go doesn't snap the camera.
                _yaw += _freeLookYaw;
                _pitch = Mathf.Clamp(_pitch + _freeLookPitch, MinVerticalAngle, MaxVerticalAngle);
                _smoothedYaw = _yaw;
                _smoothedPitch = _pitch;
                _freeLookYaw = 0f;
                _freeLookPitch = 0f;
            }
        }

        /// <summary>Snaps the view to a rotation (e.g. after dismounting).</summary>
        public void SetLookRotation(Quaternion rotation)
        {
            Vector3 __euler = rotation.eulerAngles;
            _yaw = _smoothedYaw = Mathf.DeltaAngle(0f, __euler.y);
            _pitch = _smoothedPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, __euler.x), MinVerticalAngle, MaxVerticalAngle);
            _freeLookYaw = _freeLookPitch = 0f;
            ApplyTransforms();
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void LateUpdate()
        {
            float __deltaTime = Time.deltaTime;
            Vector2 __look = _pendingLookDelta * LookSensitivity;
            _pendingLookDelta = Vector2.zero;
            if (InvertX) __look.x = -__look.x;
            if (InvertY) __look.y = -__look.y;

            if (_ledgeMode)
            {
                _freeLookYaw = Mathf.Clamp(_freeLookYaw + __look.x, -LedgeFreeLookYaw, LedgeFreeLookYaw);
                _freeLookPitch = Mathf.Clamp(_freeLookPitch - __look.y, -LedgeFreeLookPitch, LedgeFreeLookPitch);

                // Turn the base view to face the wall, level.
                float __k = 1f - Mathf.Exp(-LedgeAlignSharpness * __deltaTime);
                if (_ledgeForward.sqrMagnitude > 0f)
                {
                    float __wallYaw = Quaternion.LookRotation(_ledgeForward, Vector3.up).eulerAngles.y;
                    _yaw = Mathf.LerpAngle(_yaw, __wallYaw, __k);
                }
                _pitch = Mathf.Lerp(_pitch, 0f, __k);
                _smoothedYaw = _yaw;
                _smoothedPitch = _pitch;
            }
            else
            {
                _yaw += __look.x;
                _pitch = Mathf.Clamp(_pitch - __look.y, MinVerticalAngle, MaxVerticalAngle);

                if (RotationSharpness > 0f)
                {
                    float __k = 1f - Mathf.Exp(-RotationSharpness * __deltaTime);
                    _smoothedYaw = Mathf.LerpAngle(_smoothedYaw, _yaw, __k);
                    _smoothedPitch = Mathf.Lerp(_smoothedPitch, _pitch, __k);
                }
                else
                {
                    _smoothedYaw = _yaw;
                    _smoothedPitch = _pitch;
                }
            }

            _tilt = Mathf.Lerp(_tilt, _targetTilt, 1f - Mathf.Exp(-TiltSharpness * __deltaTime));

            float __targetFieldOfView = BaseFieldOfView * _fieldOfViewMultiplier;
            _currentFieldOfView = Mathf.Lerp(_currentFieldOfView, __targetFieldOfView, 1f - Mathf.Exp(-FieldOfViewSharpness * __deltaTime));
            if (_virtualCamera != null)
            {
                LensSettings __lens = _virtualCamera.Lens;
                __lens.FieldOfView = _currentFieldOfView;
                _virtualCamera.Lens = __lens;
            }

            ApplyTransforms();
        }

        private void ApplyTransforms()
        {
            if (_armsRoot != null)
            {
                if (_followPoint != null)
                {
                    _armsRoot.position = _followPoint.position;
                }
                _armsRoot.rotation = Quaternion.Euler(_smoothedPitch, _smoothedYaw, 0f);
            }

            if (_cameraHolder != null)
            {
                _cameraHolder.localRotation = _cameraHolderBaseRotation * Quaternion.Euler(_freeLookPitch, _freeLookYaw, _tilt);
            }
        }
    }
}
