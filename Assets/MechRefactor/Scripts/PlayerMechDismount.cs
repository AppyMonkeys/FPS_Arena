using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// The vehicle-side dismount trigger: listens for the dismount input and asks the vehicle's MountInteractor to let
/// the rider out at the dismount point. Seat state, camera hand-off and the rider callbacks live in MountInteractor.
/// </summary>
public class PlayerMechDismount : MonoBehaviour
{
    [Tooltip("The vehicle's seat. Found in children if left empty.")]
    [SerializeField] private MountInteractor _mountInteractor;
    [SerializeField] private Transform _dismountPoint;
    [SerializeField] private InputAction _dismountInputAction;
    [Tooltip("Seconds after mounting before the dismount input is accepted.")]
    [SerializeField] private float _timeBeforeDismountAllowed = 2f;
    [SerializeField] private UnityEvent _playerDismounted;

    private float _mountedTime = -Mathf.Infinity;

    private void Awake()
    {
        if (_mountInteractor == null)
        {
            _mountInteractor = GetComponentInChildren<MountInteractor>(true);
        }
    }

    private void OnEnable()
    {
        _dismountInputAction.started += OnDismountInputPressed;
        _dismountInputAction.Enable();
    }

    private void OnDisable()
    {
        _dismountInputAction.started -= OnDismountInputPressed;
        _dismountInputAction.Disable();
    }

    /// <summary>
    /// Wired to MountInteractor's "player mounted" event: starts the dismount lockout.
    /// (Name kept so existing event wiring keeps working.)
    /// </summary>
    public void SetPlayerRootGameObject(GameObject __playerRootGameObject)
    {
        _mountedTime = Time.time;
    }

    /// <summary>Can also be wired to a "dismount" input event instead of using the inline InputAction.</summary>
    public void RequestDismount()
    {
        if (_mountInteractor == null || !_mountInteractor.IsOccupied)
        {
            return;
        }

        if (Time.time - _mountedTime < _timeBeforeDismountAllowed)
        {
            return;
        }

        if (_mountInteractor.TryDismount(_dismountPoint))
        {
            _playerDismounted.Invoke();
        }
    }

    private void OnDismountInputPressed(InputAction.CallbackContext _)
    {
        RequestDismount();
    }
}
