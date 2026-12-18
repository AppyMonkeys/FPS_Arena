using System.Collections.Generic;
using NaughtyAttributes;
using UnityEngine;
using UnityEngine.Events;
using Unity.Cinemachine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// The mech's gun. It starts holstered; <see cref="ToggleEquipped"/> draws and holsters it. While equipped, holding fire
/// shoots automatically at <see cref="_fireRate"/> and a single press fires one shot. Shots are pooled
/// <see cref="MechRocketProjectile"/>s that leave <see cref="ShotOrigin"/> and fly straight at whatever is under the
/// centre of the screen. Ammo comes from a magazine that reloads on demand (<see cref="Reload"/>) or by itself when empty.
/// Animation, UI and movement react through the events and <see cref="MoveSpeedMultiplier"/>.
/// </summary>
public class MechProjectileGun : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MechRocketProjectile _projectilePrefab;
    [Tooltip("The mech's root. Its colliders are ignored by the aim ray and by the projectiles.")]
    [SerializeField] private Transform _mechRoot;
    [Tooltip("The barrel tip on the animated gun (moves with the hand). Used only as a fallback when there is no " +
             "Fire Origin, and as the place to snap the Fire Origin to.")]
    [SerializeField] private Transform _muzzle;
    [Tooltip("Where shots actually start: a fixed point on the mech (not on the animated hand), placed where the " +
             "barrel tip sits in the shooting pose. Keeps the shot origin steady whatever the arms are doing. " +
             "Use 'Place Fire Origin From Shooting Pose' below to create and place it.")]
    [SerializeField] private Transform _fireOrigin;
    [Tooltip("Camera to aim from. Falls back to Camera.main.")]
    [SerializeField] private Camera _aimCamera;
    [Tooltip("Shown only while the gun is equipped: the gun mesh, the crosshair, the ammo bar...")]
    [SerializeField] private GameObject[] _showWhileEquipped;

    [Header("Aiming")]
    [SerializeField] private LayerMask _aimLayers = ~0;
    [Tooltip("Shots fly towards a point this far along the view if nothing is hit.")]
    [SerializeField] private float _maxAimRange = 300f;
    [SerializeField] private CinemachineCamera _mechCamera;

    [Header("Firing")]
    [Tooltip("Shots per second while fire is held. Also the fastest single presses can fire.")]
    [SerializeField] private float _fireRate = 8f;
    [Tooltip("How long the gun stays in its firing state after the last shot, in seconds. Keeps the shooting " +
             "animation and the slowdown from flickering between single presses.")]
    [SerializeField] private float _firingStateLinger = 0.35f;

    [Header("Ammo")]
    [Tooltip("Shots in a full magazine. Sent to the ammo bar as its segment count.")]
    [SerializeField] private int _magazineSize = 12;
    [Tooltip("How long a reload takes, in seconds.")]
    [SerializeField] private float _reloadDuration = 1.5f;
    [Tooltip("Start reloading by itself when the last shot is fired.")]
    [SerializeField] private bool _autoReloadWhenEmpty = true;

    [Header("Movement")]
    [Tooltip("Move speed multiplier while the gun is equipped (1 = no slowdown).")]
    [Range(0.1f, 1f)]
    [SerializeField] private float _equippedMoveSpeedMultiplier = 0.85f;
    [Tooltip("Move speed multiplier while firing. Replaces the equipped multiplier, it doesn't stack with it.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float _firingMoveSpeedMultiplier = 0.7f;

    [Header("Projectile")]
    [Tooltip("Keep Hover Duration and Delay After Hover at 0 so shots fly straight from the muzzle.")]
    [SerializeField] private MechRocketLaunchSettings _launchSettings = DefaultLaunchSettings;

    [Header("Fire origin placement (editor)")]
    [Tooltip("Pose used to place the Fire Origin: the barrel tip's position in this clip, at this frame.")]
    [SerializeField] private AnimationClip _shootingPoseClip;
    [SerializeField] private float _shootingPoseFrame = 7f;

    [Header("Pool")]
    [Tooltip("Projectiles created up front. The pool grows if more are in flight at once.")]
    [SerializeField] private int _prewarmCount = 24;

    [Header("Events")]
    [Tooltip("Equipped (true) or holstered (false). Wire to MechAnimationHandler.SetAiming.")]
    [SerializeField] private UnityEvent<bool> _onEquippedChanged;
    [Tooltip("Started (true) or stopped (false) firing. Wire to MechAnimationHandler.SetShooting.")]
    [SerializeField] private UnityEvent<bool> _onFiringChanged;
    [Tooltip("A shot was fired (for audio, muzzle flash, recoil...).")]
    [SerializeField] private UnityEvent _onShotFired;
    [Tooltip("A shot was fired; passes the time to the next shot at the fire rate, in seconds. Wire to " +
             "MechAnimationHandler.PlayShot to keep the shooting animation in step with the fire rate.")]
    [SerializeField] private UnityEvent<float> _onShotFiredWithInterval;
    [Tooltip("Rounds left in the magazine. Wire to SegmentedFillBar.SetFilledSegments.")]
    [SerializeField] private UnityEvent<int> _onAmmoChanged;
    [Tooltip("Magazine size, sent at start and whenever it changes. Wire to SegmentedFillBar.SetSegmentCount.")]
    [SerializeField] private UnityEvent<int> _onMagazineSizeChanged;
    [SerializeField] private UnityEvent _onReloadStarted;
    [Tooltip("Reload progress from 0 to 1, every frame while reloading. Can drive SegmentedFillBar.SetFillAmount.")]
    [SerializeField] private UnityEvent<float> _onReloadProgress;
    [SerializeField] private UnityEvent _onReloadFinished;

    private static MechRocketLaunchSettings DefaultLaunchSettings => new MechRocketLaunchSettings
    {
        HoverDuration = 0f,
        DelayAfterHover = 0f,
        LaunchSpeed = 120f,
        MaxSpeed = 120f,
        Acceleration = 0f,
        MaxFlightTime = 3f,
        Trajectory = null, // straight line
    };

    private readonly List<MechRocketProjectile> _pool = new List<MechRocketProjectile>();
    private Transform _poolContainer;
    private Collider[] _mechColliders;

    private bool _isEquipped;
    private bool _fireHeld;
    private bool _pressQueued; // a press that hasn't fired its shot yet (e.g. pressed between two auto shots)
    private bool _isFiring;
    private float _nextShotTime;
    private float _lastShotTime = float.NegativeInfinity;

    private int _ammo;
    private bool _isReloading;
    private float _reloadEndTime;

    private CinemachineThirdPersonFollow _thirdPersonFollowComponent;

    public bool IsEquipped => _isEquipped;
    /// <summary>Firing now, or fired within the last <see cref="_firingStateLinger"/> seconds.</summary>
    public bool IsFiring => _isFiring;
    public bool IsReloading => _isReloading;
    public int Ammo => _ammo;
    public int MagazineSize => _magazineSize;
    /// <summary>Where shots start: the fixed Fire Origin if set, otherwise the animated muzzle.</summary>
    public Transform ShotOrigin => _fireOrigin != null ? _fireOrigin : _muzzle;

    /// <summary>What the character controller should scale its move speed by right now.</summary>
    public float MoveSpeedMultiplier =>
        !_isEquipped ? 1f : _isFiring ? _firingMoveSpeedMultiplier : _equippedMoveSpeedMultiplier;

    private void Awake()
    {
        if (_mechRoot == null)
        {
            _mechRoot = transform.root;
        }
        if (_muzzle == null)
        {
            _muzzle = transform;
        }
        _mechColliders = _mechRoot.GetComponentsInChildren<Collider>(true);
        _magazineSize = Mathf.Max(1, _magazineSize);
        _ammo = _magazineSize;

        // Idle projectiles live under a world-space container so they don't ride along with the mech.
        _poolContainer = new GameObject($"{name}_ProjectilePool").transform;
        for (int i = 0; i < _prewarmCount; i++)
        {
            CreateProjectile();
        }
    }

    private void Start()
    {
        // Push the starting state to everything listening, so the UI and animator match the gun from frame one.
        _onMagazineSizeChanged.Invoke(_magazineSize);
        _onAmmoChanged.Invoke(_ammo);
        if (_mechCamera)
        {
            _thirdPersonFollowComponent = _mechCamera.GetCinemachineComponent(CinemachineCore.Stage.Body) as CinemachineThirdPersonFollow;
        }
        ApplyEquipped(false, true);
    }

    private void OnDestroy()
    {
        if (_poolContainer != null)
        {
            Destroy(_poolContainer.gameObject);
        }
    }

    #region Public API

    /// <summary>Equip input: draws the gun if holstered, holsters it if drawn.</summary>
    public void ToggleEquipped()
    {
        ApplyEquipped(!_isEquipped, false);
    }

    public void Equip() => ApplyEquipped(true, false);

    public void Holster() => ApplyEquipped(false, false);

    /// <summary>Fire button state. A press fires one shot; holding keeps firing at the fire rate.</summary>
    public void SetFireInput(bool __held)
    {
        if (__held && !_fireHeld)
        {
            _pressQueued = true;
        }
        _fireHeld = __held;
    }

    /// <summary>Reload input. Ignored while holstered, while already reloading, or with a full magazine.</summary>
    public void Reload()
    {
        if (_isEquipped)
        {
            StartReload();
        }
    }

    /// <summary>Changes the magazine size at runtime and refills it. Raises the magazine size event for the UI.</summary>
    public void SetMagazineSize(int __size)
    {
        _magazineSize = Mathf.Max(1, __size);
        if (_isReloading)
        {
            _isReloading = false;
            _onReloadFinished.Invoke();
        }
        _onMagazineSizeChanged.Invoke(_magazineSize);
        SetAmmo(_magazineSize);
    }

    #endregion

    private void ApplyEquipped(bool __equipped, bool __force)
    {
        if (_isEquipped == __equipped && !__force)
        {
            return;
        }

        _isEquipped = __equipped;
        if (!__equipped)
        {
            // A press made while holstered (or just before) must not fire when the gun is drawn again.
            _pressQueued = false;
            SetFiring(false);
        }

        foreach (GameObject __shown in _showWhileEquipped)
        {
            if (__shown != null)
            {
                __shown.SetActive(__equipped);
            }
        }

        if (__equipped)
        {
            _thirdPersonFollowComponent.ShoulderOffset = new(12, -4, 0);
        }
        else
        {
            _thirdPersonFollowComponent.ShoulderOffset = new(2, -2, 0);
        }
        
        _onEquippedChanged.Invoke(__equipped);
    }

    private void Update()
    {
        UpdateReload();
        UpdateShooting();
    }

    private void UpdateShooting()
    {
        if (_isEquipped && !_isReloading && (_fireHeld || _pressQueued) && Time.time >= _nextShotTime)
        {
            if (_ammo > 0)
            {
                FireShot();
            }
            else if (_autoReloadWhenEmpty)
            {
                // Empty but auto reload is on: covers a magazine emptied by SetAmmo or a reload that was skipped.
                StartReload();
            }
            _pressQueued = false;
        }

        // Firing lasts while fire is held and the gun can shoot, plus a short linger after the last shot so
        // single presses read as one state instead of flickering.
        bool __canShoot = !_isReloading && _ammo > 0;
        bool __firing = _isEquipped && ((_fireHeld && __canShoot) || Time.time - _lastShotTime < _firingStateLinger);
        SetFiring(__firing);
    }

    private void FireShot()
    {
        // Keep a steady rhythm when held, but never let a long pause bank shots for a burst.
        _nextShotTime = Mathf.Max(_nextShotTime, Time.time - Time.deltaTime) + 1f / Mathf.Max(0.01f, _fireRate);
        _lastShotTime = Time.time;
        SetFiring(true);

        Transform __origin = ShotOrigin;
        MechRocketProjectile __projectile = GetProjectile();
        __projectile.ResetForLaunch(__origin);
        // Re-applied every launch: Unity drops IgnoreCollision pairs whenever a collider is deactivated.
        __projectile.IgnoreColliders(_mechColliders);
        __projectile.LaunchProjectile(__origin, Vector3.zero, FindTarget(), _launchSettings);

        SetAmmo(_ammo - 1);
        _onShotFired.Invoke();
        _onShotFiredWithInterval.Invoke(1f / Mathf.Max(0.01f, _fireRate));

        if (_ammo == 0 && _autoReloadWhenEmpty)
        {
            StartReload();
        }
    }

    private void SetFiring(bool __firing)
    {
        if (_isFiring == __firing)
        {
            return;
        }
        _isFiring = __firing;
        _onFiringChanged.Invoke(__firing);
    }

    private void SetAmmo(int __ammo)
    {
        _ammo = Mathf.Clamp(__ammo, 0, _magazineSize);
        _onAmmoChanged.Invoke(_ammo);
    }

    #region Reload

    private void StartReload()
    {
        if (_isReloading || _ammo >= _magazineSize)
        {
            return;
        }
        _isReloading = true;
        _reloadEndTime = Time.time + _reloadDuration;
        _onReloadStarted.Invoke();
        _onReloadProgress.Invoke(0f);
    }

    private void UpdateReload()
    {
        if (!_isReloading)
        {
            return;
        }

        if (Time.time < _reloadEndTime)
        {
            _onReloadProgress.Invoke(1f - (_reloadEndTime - Time.time) / Mathf.Max(0.0001f, _reloadDuration));
            return;
        }

        _isReloading = false;
        _onReloadProgress.Invoke(1f);
        SetAmmo(_magazineSize);
        _onReloadFinished.Invoke();
    }

    #endregion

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
            return ShotOrigin.position + _mechRoot.forward * _maxAimRange;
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

    private MechRocketProjectile GetProjectile()
    {
        // Projectiles deactivate themselves once their impact has finished; inactive means free.
        foreach (MechRocketProjectile __projectile in _pool)
        {
            if (__projectile != null && __projectile.IsAvailable)
            {
                return __projectile;
            }
        }
        return CreateProjectile();
    }

    private MechRocketProjectile CreateProjectile()
    {
        MechRocketProjectile __projectile = Instantiate(_projectilePrefab, _poolContainer);
        __projectile.name = $"{_projectilePrefab.name}_{_pool.Count:00}";
        __projectile.gameObject.SetActive(false);
        _pool.Add(__projectile);
        return __projectile;
    }

    #endregion

    #region Fire origin placement (editor)

#if UNITY_EDITOR
    /// <summary>
    /// Creates the Fire Origin (if missing) as a child of this object and puts it where the muzzle is when the model
    /// holds the shooting pose (<see cref="_shootingPoseClip"/> at <see cref="_shootingPoseFrame"/>). The pose is
    /// sampled in Animation Mode, so the model's bones are restored afterwards. Undoable.
    /// </summary>
    [Button("Place Fire Origin From Shooting Pose")]
    private void PlaceFireOriginFromShootingPose()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning($"{name}: place the Fire Origin outside Play mode, so the change is kept.", this);
            return;
        }
        if (_muzzle == null || _shootingPoseClip == null)
        {
            Debug.LogWarning($"{name}: set Muzzle and Shooting Pose Clip first.", this);
            return;
        }
        Animator __animator = _muzzle.GetComponentInParent<Animator>();
        if (__animator == null)
        {
            Debug.LogWarning($"{name}: the muzzle is not under an Animator; nothing to sample.", this);
            return;
        }

        // Sample the pose, read the muzzle, then let Animation Mode put every bone back.
        bool __wasInAnimationMode = AnimationMode.InAnimationMode();
        if (!__wasInAnimationMode)
        {
            AnimationMode.StartAnimationMode();
        }
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(__animator.gameObject, _shootingPoseClip,
            Mathf.Clamp(_shootingPoseFrame / _shootingPoseClip.frameRate, 0f, _shootingPoseClip.length));
        AnimationMode.EndSampling();
        Vector3 __position = _muzzle.position;
        Quaternion __rotation = _muzzle.rotation;
        if (!__wasInAnimationMode)
        {
            AnimationMode.StopAnimationMode();
        }

        if (_fireOrigin == null)
        {
            GameObject __created = new GameObject("FireOrigin");
            Undo.RegisterCreatedObjectUndo(__created, "Create Fire Origin");
            Undo.SetTransformParent(__created.transform, transform, "Create Fire Origin");
            __created.transform.localScale = Vector3.one;
            Undo.RecordObject(this, "Create Fire Origin");
            _fireOrigin = __created.transform;
        }

        Undo.RecordObject(_fireOrigin, "Place Fire Origin");
        _fireOrigin.SetPositionAndRotation(__position, __rotation);
        EditorUtility.SetDirty(this);
        Debug.Log($"{name}: Fire Origin placed at the muzzle's position in '{_shootingPoseClip.name}' frame " +
                  $"{_shootingPoseFrame} (local {_fireOrigin.localPosition}).", _fireOrigin);
    }
#endif

    private void OnDrawGizmosSelected()
    {
        if (_fireOrigin != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(_fireOrigin.position, 0.5f);
            Gizmos.DrawRay(_fireOrigin.position, _fireOrigin.forward * 5f);
        }
        if (_muzzle != null && _fireOrigin != null)
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
            Gizmos.DrawLine(_fireOrigin.position, _muzzle.position);
        }
    }

    #endregion

    private void OnValidate()
    {
        _magazineSize = Mathf.Max(1, _magazineSize);
        _fireRate = Mathf.Max(0.01f, _fireRate);
        _reloadDuration = Mathf.Max(0f, _reloadDuration);
        _shootingPoseFrame = Mathf.Max(0f, _shootingPoseFrame);
    }
}
