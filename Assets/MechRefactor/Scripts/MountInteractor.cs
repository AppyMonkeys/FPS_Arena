using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The seat of a vehicle (lives on the vehicle's mount trigger area). Owns the occupancy state and the camera hand-off:
/// on mount it raises the vehicle camera's priority so the CinemachineBrain blends to it, on dismount it restores it
/// and hands the rider a pose to step out at.
/// </summary>
public class MountInteractor : MonoBehaviour
{
    [SerializeField] private GameObject _rootGameObject;
    [SerializeField] private Transform _cameraPosition;
    [SerializeField] private CinemachineCamera _mountCamera;

    [Tooltip("Vehicle camera priority while occupied. Must beat the walker camera's priority.")]
    [SerializeField] private int _mountedCameraPriority = 20;
    [Tooltip("Where the rider steps out. Can also be passed in by the caller (PlayerMechDismount does).")]
    [SerializeField] private Transform _dismountPoint;
    [Tooltip("Seconds after mounting before dismounting is allowed (stops the same key press doing both).")]
    [SerializeField] private float _minimumMountedTime = 1f;

    [Tooltip("Invoked with the rider's root GameObject.")]
    [SerializeField] private UnityEvent<GameObject> _onPlayerMounted;
    [SerializeField] private UnityEvent _onPlayerDismounted;

    private PlayerMount _rider;
    private int _unmountedCameraPriority;
    private float _mountedTime;

    public GameObject RootGameObject => _rootGameObject;
    public Transform CameraPosition => _cameraPosition;
    public CinemachineCamera MountCamera => _mountCamera;
    public bool IsOccupied => _rider != null;
    public PlayerMount Rider => _rider;
    public bool CanDismount => IsOccupied && Time.time - _mountedTime >= _minimumMountedTime;

    private void Awake()
    {
        if (_mountCamera != null)
        {
            _unmountedCameraPriority = _mountCamera.Priority.Value;
        }
    }

    public bool TryMount(PlayerMount rider)
    {
        if (rider == null || IsOccupied)
        {
            return false;
        }

        _rider = rider;
        _mountedTime = Time.time;

        if (_mountCamera != null)
        {
            _mountCamera.Priority = _mountedCameraPriority;
        }

        rider.HandleMounted(this);
        _onPlayerMounted?.Invoke(rider.GetPlayerRootGameObject());
        return true;
    }

    /// <summary>Lets the rider out at <paramref name="dismountPoint"/> (or this interactor's own dismount point).</summary>
    public bool TryDismount(Transform dismountPoint = null)
    {
        if (!CanDismount)
        {
            return false;
        }

        Transform __point = dismountPoint != null ? dismountPoint : _dismountPoint;
        Transform __vehicle = _rootGameObject != null ? _rootGameObject.transform : transform;
        Vector3 __position = __point != null ? __point.position : __vehicle.position + __vehicle.right * 2f;
        // Step out facing the way the vehicle faces (yaw only).
        Vector3 __forward = Vector3.ProjectOnPlane(__vehicle.forward, Vector3.up);
        Quaternion __rotation = __forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(__forward, Vector3.up) : Quaternion.identity;

        PlayerMount __rider = _rider;
        _rider = null;

        if (_mountCamera != null)
        {
            _mountCamera.Priority = _unmountedCameraPriority;
        }

        __rider.HandleDismounted(__position, __rotation);
        _onPlayerDismounted?.Invoke();
        return true;
    }

    /// <summary>Old entry point, kept for existing references.</summary>
    public void SetPlayerMount(PlayerMount __playerMount)
    {
        TryMount(__playerMount);
    }
}
