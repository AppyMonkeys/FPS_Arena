using System;
using UnityEngine;
using UnityEngine.Serialization;

public class MechMovementController : MonoBehaviour
{
    public MechCharacterController mechCharacterController;
    public MechCameraController mechCameraController;
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private Vector2 _currentMoveInputVector;
    [SerializeField] private Vector2 _currentLookDeltaVector;
    [SerializeField] private bool _jumpInputHeld;
    private bool _jumpPressedThisFrame;
    [SerializeField] private MechPositionAndVelocity _currentMechPositionAndVelocity;
    [FormerlySerializedAs("_rocketLauncher")]
    [SerializeField] private MechProjectileGun _gun;
    [SerializeField] private bool _fireInputHeld;
    private void Start()
    {
        
    }

    private void Update()
    {
        HandleMovementInputs();
        MonitorPositionAndVelocity();
    }

    private void LateUpdate()
    {
        HandleCameraInputs();
    }

    private void HandleMovementInputs()
    {
        PlayerCharacterInputs __inputStruct = new PlayerCharacterInputs
        {
            CameraRotation = _cameraTransform.rotation,
            MoveAxisForward = _currentMoveInputVector.y,
            MoveAxisRight = _currentMoveInputVector.x,
            JumpDown = _jumpPressedThisFrame,
            JumpHeld = _jumpInputHeld
        };

        mechCharacterController.SetInputs(ref __inputStruct);
        // The gun decides how much to slow the mech (equipped / firing); 1 when there's no gun.
        mechCharacterController.MoveSpeedMultiplier = _gun != null ? _gun.MoveSpeedMultiplier : 1f;

        // JumpDown is a one-shot press; consume it so holding jump doesn't re-jump on landing
        _jumpPressedThisFrame = false;
    }

    private void HandleCameraInputs()
    {
        Vector3 __lookDelta = new(_currentLookDeltaVector.x, _currentLookDeltaVector.y, 0);
        mechCameraController.UpdateWithInput(Time.deltaTime, __lookDelta);
    }

    private void MonitorPositionAndVelocity()
    {
        _currentMechPositionAndVelocity.currentPlayerMechPosition = mechCharacterController.transform.position;

        _currentMechPositionAndVelocity.currentPlayerMechVelocity = mechCharacterController.Motor.Velocity;

        _currentMechPositionAndVelocity.isGrounded = mechCharacterController.Motor.GroundingStatus.IsStableOnGround;
        _currentMechPositionAndVelocity.isFlying = mechCharacterController.IsJetpacking;
    }

    public void SetCurrentMoveInputVector(Vector2 __inputVector)
    {
        _currentMoveInputVector = __inputVector;
    }

    public void SetJumpInputHeld(bool __jumpInputHeld)
    {
        if (__jumpInputHeld && !_jumpInputHeld)
        {
            _jumpPressedThisFrame = true;
        }

        _jumpInputHeld = __jumpInputHeld;
    }

    public void SetCurrentLookDeltaVector(Vector2 __lookDeltaVector)
    {
        _currentLookDeltaVector = __lookDeltaVector;
    }

    public void SetFireInputHeld(bool __fireInputHeld)
    {
        _fireInputHeld = __fireInputHeld;
        if (_gun != null)
        {
            _gun.SetFireInput(__fireInputHeld);
        }
    }

    /// <summary>Equip input: draws or holsters the gun.</summary>
    public void ToggleGunEquipped()
    {
        if (_gun != null)
        {
            _gun.ToggleEquipped();
        }
    }

    public void ReloadGun()
    {
        if (_gun != null)
        {
            _gun.Reload();
        }
    }
}
