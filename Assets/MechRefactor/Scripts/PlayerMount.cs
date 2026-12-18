using Arena.Refactor;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The rider side of mounting. Finds a MountInteractor in range with an overlap query (works for the Kinematic
/// Character Controller player, which has no Rigidbody to receive trigger messages) and asks it for the seat.
///
/// New player: Interact input reaches TryMount() through PlayerController, and mount/dismount are handed to
/// PlayerController, which hides the body and toggles input.
/// Legacy player (no PlayerController assigned): keeps the old behaviour of listening to its own mount InputAction,
/// deactivating the player root and re-parenting the main camera so the CinemachineBrain survives.
/// </summary>
public class PlayerMount : MonoBehaviour
{
    [Header("Detection")]
    [Tooltip("Centre of the mount search. Defaults to this transform.")]
    [SerializeField] private Transform _detectionOrigin;
    [SerializeField] private float _detectionRadius = 2.5f;
    [SerializeField] private LayerMask _interactorLayers = ~0;

    [Header("Player")]
    [Tooltip("New player. When set, mounting is driven through PlayerController.")]
    [SerializeField] private PlayerController _playerController;
    [SerializeField] private GameObject _playerRootGameObject;

    [Header("Legacy player only")]
    [SerializeField] private InputAction _mountButton;
    [SerializeField] private Transform _mainCamera;
    [SerializeField] private CinemachineCamera _walkerCamera;

    private readonly Collider[] _overlapResults = new Collider[16];
    private Transform _legacyCameraHolder;
    private MountInteractor _currentMount;

    public MountInteractor CurrentMount => _currentMount;
    private bool IsLegacy => _playerController == null;

    private void Awake()
    {
        if (_detectionOrigin == null)
        {
            _detectionOrigin = transform;
        }

        if (IsLegacy)
        {
            if (_mainCamera != null)
            {
                _legacyCameraHolder = _mainCamera.parent;
            }
            _mountButton.started += OnLegacyMountButtonPressed;
            _mountButton.Enable();
        }
    }

    private void OnDestroy()
    {
        if (IsLegacy)
        {
            _mountButton.started -= OnLegacyMountButtonPressed;
            _mountButton.Disable();
        }
    }

    /// <summary>The nearest free MountInteractor within range, or null.</summary>
    public MountInteractor FindInteractorInRange()
    {
        int __count = Physics.OverlapSphereNonAlloc(_detectionOrigin.position, _detectionRadius, _overlapResults,
            _interactorLayers, QueryTriggerInteraction.Collide);

        MountInteractor __best = null;
        float __bestDistance = float.MaxValue;
        for (int __i = 0; __i < __count; __i++)
        {
            Collider __collider = _overlapResults[__i];
            if (!__collider.TryGetComponent(out MountInteractor __interactor) || __interactor.IsOccupied)
            {
                continue;
            }

            float __distance = (__collider.ClosestPoint(_detectionOrigin.position) - _detectionOrigin.position).sqrMagnitude;
            if (__distance < __bestDistance)
            {
                __bestDistance = __distance;
                __best = __interactor;
            }
        }

        return __best;
    }

    public bool TryMount()
    {
        if (_currentMount != null)
        {
            return false;
        }

        MountInteractor __interactor = FindInteractorInRange();
        return __interactor != null && __interactor.TryMount(this);
    }

    /// <summary>Called by MountInteractor once the seat is ours.</summary>
    public void HandleMounted(MountInteractor interactor)
    {
        _currentMount = interactor;

        if (!IsLegacy)
        {
            _playerController.OnMounted();
            return;
        }

        if (_walkerCamera != null)
        {
            _walkerCamera.Priority = -2;
        }
        if (_mainCamera != null)
        {
            _mainCamera.SetParent(null);
        }
        if (_playerRootGameObject != null)
        {
            _playerRootGameObject.SetActive(false);
        }
    }

    /// <summary>Called by MountInteractor when the rider is let out.</summary>
    public void HandleDismounted(Vector3 position, Quaternion rotation)
    {
        _currentMount = null;

        if (!IsLegacy)
        {
            _playerController.OnDismounted(position, rotation);
            return;
        }

        if (_playerRootGameObject != null)
        {
            _playerRootGameObject.transform.SetPositionAndRotation(position, rotation);
            _playerRootGameObject.SetActive(true);
        }
        if (_mainCamera != null && _legacyCameraHolder != null)
        {
            _mainCamera.SetParent(_legacyCameraHolder);
            _mainCamera.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        if (_walkerCamera != null)
        {
            _walkerCamera.Priority = 0;
        }
    }

    public GameObject GetPlayerRootGameObject()
    {
        return _playerRootGameObject != null ? _playerRootGameObject : gameObject;
    }

    private void OnLegacyMountButtonPressed(InputAction.CallbackContext _)
    {
        TryMount();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere((_detectionOrigin != null ? _detectionOrigin : transform).position, _detectionRadius);
    }
}
