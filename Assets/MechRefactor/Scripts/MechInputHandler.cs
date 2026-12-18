using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class MechInputHandler : MonoBehaviour
{
    private MechInputActions _mechInputActions;
    [SerializeField] private UnityEvent<Vector2> _onMoveInputPerformed;
    [SerializeField] private UnityEvent<bool> _onJumpInputHeld;
    [SerializeField] private UnityEvent<Vector2> _onLookInputPerformed;
    [SerializeField] private UnityEvent<bool> _onFireInputHeld;
    [Tooltip("Equip input pressed (toggles the weapon between equipped and holstered).")]
    [SerializeField] private UnityEvent _onEquipInputPressed;
    [Tooltip("Reload input pressed.")]
    [SerializeField] private UnityEvent _onReloadInputPressed;

    private void Awake()
    {
        _mechInputActions = new MechInputActions();
    }

    private void OnDestroy()
    {
        _mechInputActions.Dispose();
    }

    private void OnEnable()
    {
        _mechInputActions.MechInputs.Move.performed += OnMoveInputPerformed;
        _mechInputActions.MechInputs.Move.canceled += OnMoveInputCanceled;
        _mechInputActions.MechInputs.Jump.performed += OnJumpInputPerformed;
        _mechInputActions.MechInputs.Jump.canceled += OnJumpInputCanceled;
        _mechInputActions.MechInputs.Look.performed += OnLookInputPerformed;
        _mechInputActions.MechInputs.Look.canceled += OnLookInputCanceled;
        _mechInputActions.MechInputs.Fire.performed += OnFireInputPerformed;
        _mechInputActions.MechInputs.Fire.canceled += OnFireInputCanceled;
        _mechInputActions.MechInputs.Equip.performed += OnEquipInputPerformed;
        _mechInputActions.MechInputs.Reload.performed += OnReloadInputPerformed;
    }

    private void OnDisable()
    {
        _mechInputActions.MechInputs.Move.performed -= OnMoveInputPerformed;
        _mechInputActions.MechInputs.Move.canceled -= OnMoveInputCanceled;
        _mechInputActions.MechInputs.Jump.performed -= OnJumpInputPerformed;
        _mechInputActions.MechInputs.Jump.canceled -= OnJumpInputCanceled;
        _mechInputActions.MechInputs.Look.performed -= OnLookInputPerformed;
        _mechInputActions.MechInputs.Look.canceled -= OnLookInputCanceled;
        _mechInputActions.MechInputs.Fire.performed -= OnFireInputPerformed;
        _mechInputActions.MechInputs.Fire.canceled -= OnFireInputCanceled;
        _mechInputActions.MechInputs.Equip.performed -= OnEquipInputPerformed;
        _mechInputActions.MechInputs.Reload.performed -= OnReloadInputPerformed;
    }

    public void EnableMechControls()
    {
        _mechInputActions.Enable();
    }

    public void DisableMechControls()
    {
        _mechInputActions.Disable();
        // Disabling doesn't raise canceled, so release fire explicitly or the launcher keeps firing after dismount.
        _onFireInputHeld.Invoke(false);
    }

    private void OnMoveInputPerformed(InputAction.CallbackContext __context)
    {
        Vector2 __currentMoveVector = __context.ReadValue<Vector2>();
        _onMoveInputPerformed.Invoke(__currentMoveVector);
    }
    
    private void OnMoveInputCanceled(InputAction.CallbackContext __context)
    {
        _onMoveInputPerformed.Invoke(Vector2.zero);
    }

    private void OnJumpInputPerformed(InputAction.CallbackContext __context)
    {
        _onJumpInputHeld.Invoke(true);
    }
    
    private void OnJumpInputCanceled(InputAction.CallbackContext __context)
    {
        _onJumpInputHeld.Invoke(false);
    }

    private void OnLookInputPerformed(InputAction.CallbackContext __context)
    {
        Vector2 __currentLookDelta = __context.ReadValue<Vector2>();
        _onLookInputPerformed.Invoke(__currentLookDelta);
    }

    private void OnLookInputCanceled(InputAction.CallbackContext __context)
    {
        _onLookInputPerformed.Invoke(Vector2.zero);
    }

    private void OnFireInputPerformed(InputAction.CallbackContext __context)
    {
        _onFireInputHeld.Invoke(true);
    }

    private void OnFireInputCanceled(InputAction.CallbackContext __context)
    {
        _onFireInputHeld.Invoke(false);
    }

    private void OnEquipInputPerformed(InputAction.CallbackContext __context)
    {
        _onEquipInputPressed.Invoke();
    }

    private void OnReloadInputPerformed(InputAction.CallbackContext __context)
    {
        _onReloadInputPressed.Invoke();
    }
}
