using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

/// <summary>
/// Mech rocket salvo, hold-to-load. Pressing fire (<see cref="SetFireInput"/>) loads one rocket at once, and holding
/// it loads one more every <see cref="_loadInterval"/> seconds up to <see cref="_maxLoadedRockets"/>. Releasing
/// fires everything loaded (a tap fires a single rocket), one every <see cref="_launchInterval"/> seconds. Each
/// rocket is reset to <see cref="_launchPoint"/>, drifts out to a random point in a sphere around
/// <see cref="_hoverAnchor"/> (a transform kept slightly above the mech), then flies at whatever is under the centre
/// of the screen.
/// </summary>
public class MechRocketLauncher : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MechRocketProjectile _projectilePrefab;
    [Tooltip("The mech's root. Its colliders are ignored by the aim ray and by the rockets.")]
    [SerializeField] private Transform _mechRoot;
    [Tooltip("Where rockets appear (e.g. the launcher pod). They are reset to its position and rotation before launch.")]
    [SerializeField] private Transform _launchPoint;
    [Tooltip("Centre of the hover sphere, kept slightly above the mech. Rockets follow it while hovering.")]
    [SerializeField] private Transform _hoverAnchor;
    [Tooltip("Camera to aim from. Falls back to Camera.main.")]
    [SerializeField] private Camera _aimCamera;

    [Header("Aiming")]
    [SerializeField] private LayerMask _aimLayers = ~0;
    [Tooltip("Rockets fly towards a point this far along the view if nothing is hit.")]
    [SerializeField] private float _maxAimRange = 300f;

    [Header("Loading")]
    [Tooltip("Most rockets that can be loaded into one salvo.")]
    [FormerlySerializedAs("_rocketsPerSalvo")]
    [SerializeField] private int _maxLoadedRockets = 6;
    [Tooltip("While fire is held, one more rocket is loaded every this many seconds (the first loads on press).")]
    [SerializeField] private float _loadInterval = 0.2f;
    [Tooltip("Fire automatically once fully loaded instead of waiting for the button to be released.")]
    [SerializeField] private bool _autoFireWhenFull;
    [SerializeField] private Color _uiBarColorOnCooldownStarted;

    [Header("Salvo")]
    [Tooltip("Time between rockets within a salvo, in seconds.")]
    [SerializeField] private float _launchInterval = 0.06f;
    [Tooltip("Time from firing (release) until loading can start again, in seconds.")]
    [SerializeField] private float _cooldown = 2f;

    [Header("Events")]
    [Tooltip("A rocket was loaded; passes the number now loaded (for UI/audio feedback).")]
    [SerializeField] private UnityEvent<int> _onRocketLoaded;
    [Tooltip("A salvo was fired; passes the number of rockets in it.")]
    [SerializeField] private UnityEvent<int> _onSalvoFired;
    [Tooltip("The launcher is ready to load again after a salvo: the cooldown has passed and every rocket has launched.")]
    [SerializeField] private UnityEvent _onCooldownEnded;
    [SerializeField] private UnityEvent<Vector4> _rocketUIColourChangeOnCooldownStarted;

    [Header("Hover spread")]
    [Tooltip("Hover points are picked at a random distance between these from the hover anchor (local space).")]
    [SerializeField] private float _hoverSpreadMinRadius = 1.5f;
    [SerializeField] private float _hoverSpreadMaxRadius = 3.5f;

    [Header("Projectile")]
    [SerializeField] private MechRocketLaunchSettings _launchSettings = MechRocketLaunchSettings.Default;

    [Header("Pool")]
    [Tooltip("Rockets created up front. The pool grows if more are in flight at once.")]
    [SerializeField] private int _prewarmCount = 12;

    private readonly List<MechRocketProjectile> _pool = new List<MechRocketProjectile>();
    private Transform _poolContainer;
    private Collider[] _mechColliders;
    private int _rocketsLeftInSalvo;
    private float _nextRocketTime;
    private float _nextSalvoTime;
    private bool _cooldownPending; // a salvo started and _onCooldownEnded hasn't fired for it yet
    private bool _fireHeld;

    private bool _isLoading;
    private int _loadedRockets;
    private float _nextLoadTime;

    /// <summary>True while fire is held and rockets are being loaded.</summary>
    public bool IsLoading => _isLoading;
    /// <summary>Rockets loaded so far in the current hold (0 when not loading).</summary>
    public int LoadedRockets => _loadedRockets;
    /// <summary>Ready to start loading: not firing a salvo and not cooling down.</summary>
    public bool IsReady => _rocketsLeftInSalvo == 0 && Time.time >= _nextSalvoTime && _projectilePrefab != null;

    private void Awake()
    {
        if (_mechRoot == null)
        {
            _mechRoot = transform.root;
        }
        if (_launchPoint == null)
        {
            _launchPoint = transform;
        }
        if (_hoverAnchor == null)
        {
            _hoverAnchor = _launchPoint;
        }
        _mechColliders = _mechRoot.GetComponentsInChildren<Collider>(true);

        // Idle rockets live under a world-space container so they don't ride along with the mech.
        _poolContainer = new GameObject($"{name}_RocketPool").transform;
        for (int i = 0; i < _prewarmCount; i++)
        {
            CreateRocket();
        }
    }

    private void OnDestroy()
    {
        if (_poolContainer != null)
        {
            Destroy(_poolContainer.gameObject);
        }
    }

    #region Input

    /// <summary>
    /// Fire button state. Press starts loading (one rocket immediately), release fires what's loaded. Pressed while
    /// on cooldown, loading starts as soon as the launcher is ready if the button is still held.
    /// </summary>
    public void SetFireInput(bool __held)
    {
        bool __released = _fireHeld && !__held;
        _fireHeld = __held;

        if (__released && _isLoading)
        {
            FireLoaded();
        }
    }

    /// <summary>Fires a salvo of <paramref name="__count"/> rockets straight away, skipping loading (e.g. for AI).</summary>
    public bool FireSalvo(int __count)
    {
        if (!IsReady || _isLoading)
        {
            return false;
        }
        StartSalvo(Mathf.Clamp(__count, 1, _maxLoadedRockets));
        return true;
    }

    /// <summary>Drops whatever is loaded without firing (e.g. on dismount).</summary>
    public void CancelLoading()
    {
        _isLoading = false;
        _loadedRockets = 0;
    }

    private void BeginLoading()
    {
        _isLoading = true;
        _loadedRockets = 0;
        LoadOne();
    }

    private void LoadOne()
    {
        _loadedRockets++;
        _nextLoadTime = Time.time + _loadInterval;
        _onRocketLoaded.Invoke(_loadedRockets);
    }

    private void FireLoaded()
    {
        int __count = _loadedRockets;
        CancelLoading();
        StartSalvo(__count);
    }

    private void StartSalvo(int __count)
    {
        _rocketsLeftInSalvo = __count;
        _nextRocketTime = Time.time;
        _nextSalvoTime = Time.time + _cooldown;
        _cooldownPending = true;
        Vector4 __rocketUIColorVector4 = new(_uiBarColorOnCooldownStarted.r, _uiBarColorOnCooldownStarted.g,
            _uiBarColorOnCooldownStarted.b, _uiBarColorOnCooldownStarted.a);
        _rocketUIColourChangeOnCooldownStarted.Invoke(__rocketUIColorVector4);
        _onSalvoFired.Invoke(__count);
    }

    #endregion

    private void Update()
    {
        // Once per salvo, the first frame the launcher is ready again. Checked before loading starts, so listeners
        // see "cooldown ended" before the next "rocket loaded" when fire is held through the cooldown.
        if (_cooldownPending && IsReady)
        {
            _cooldownPending = false;
            _onCooldownEnded.Invoke();
        }

        // Start loading on press, or as soon as the cooldown ends if the button is still held.
        if (_fireHeld && !_isLoading && IsReady)
        {
            BeginLoading();
        }

        if (_isLoading && _loadedRockets < _maxLoadedRockets && Time.time >= _nextLoadTime)
        {
            LoadOne();
        }

        if (_isLoading && _autoFireWhenFull && _loadedRockets >= _maxLoadedRockets)
        {
            FireLoaded();
        }

        // Launch the salvo's rockets one by one; each aims at what's under the crosshair at its own launch moment.
        while (_rocketsLeftInSalvo > 0 && Time.time >= _nextRocketTime)
        {
            LaunchOne();
            _rocketsLeftInSalvo--;
            _nextRocketTime += _launchInterval;
        }
    }

    private void LaunchOne()
    {
        MechRocketProjectile __rocket = GetRocket();
        __rocket.ResetForLaunch(_launchPoint);
        // Re-applied every launch: Unity drops IgnoreCollision pairs whenever a collider is deactivated.
        __rocket.IgnoreColliders(_mechColliders);

        Vector3 __hoverLocal = Random.onUnitSphere * Random.Range(_hoverSpreadMinRadius, _hoverSpreadMaxRadius);
        __rocket.LaunchProjectile(_hoverAnchor, __hoverLocal, FindTarget(), _launchSettings);
    }

    #region Aiming

    /// <summary>
    /// The first surface under the centre of the screen that is beyond the mech (anything between the camera and
    /// the mech, and the mech itself, is ignored). Falls back to a point at max range along the view.
    /// </summary>
    public Vector3 FindTarget()
    {
        Camera __camera = _aimCamera != null ? _aimCamera : Camera.main;
        if (__camera == null)
        {
            return _launchPoint.position + _mechRoot.forward * _maxAimRange;
        }

        Ray __ray = __camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        // Distance along the view ray at which the mech sits: hits closer than this are between camera and mech.
        float __mechDistance = Mathf.Max(0f, Vector3.Dot(_mechRoot.position - __ray.origin, __ray.direction));

        RaycastHit[] __hits = Physics.RaycastAll(__ray, _maxAimRange, _aimLayers, QueryTriggerInteraction.Ignore);
        float __best = float.MaxValue;
        Vector3 __target = __ray.GetPoint(_maxAimRange);
        foreach (RaycastHit __hit in __hits)
        {
            if (__hit.distance < __mechDistance || __hit.distance >= __best || __hit.collider.transform.IsChildOf(_mechRoot))
            {
                continue;
            }
            __best = __hit.distance;
            __target = __hit.point;
        }
        return __target;
    }

    #endregion

    #region Pool

    private MechRocketProjectile GetRocket()
    {
        // Rockets deactivate themselves once their explosion has finished; inactive means free.
        foreach (MechRocketProjectile __rocket in _pool)
        {
            if (__rocket != null && __rocket.IsAvailable)
            {
                return __rocket;
            }
        }
        return CreateRocket();
    }

    private MechRocketProjectile CreateRocket()
    {
        MechRocketProjectile __rocket = Instantiate(_projectilePrefab, _poolContainer);
        __rocket.name = $"{_projectilePrefab.name}_{_pool.Count:00}";
        __rocket.gameObject.SetActive(false);
        _pool.Add(__rocket);
        return __rocket;
    }

    #endregion

    private void OnDrawGizmosSelected()
    {
        Transform __anchor = _hoverAnchor != null ? _hoverAnchor : transform;
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireSphere(__anchor.position, _hoverSpreadMaxRadius);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.25f);
        Gizmos.DrawWireSphere(__anchor.position, _hoverSpreadMinRadius);
    }
}
