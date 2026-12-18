using System;
using UnityEngine;

/// <summary>Launch parameters, owned by <see cref="MechRocketLauncher"/> and copied into each rocket on launch.</summary>
[Serializable]
public struct MechRocketLaunchSettings
{
    [Tooltip("Time to drift from the launch point out to the hover position, in seconds.")]
    public float HoverDuration;
    [Tooltip("Time spent holding at the hover position before flying at the target, in seconds.")]
    public float DelayAfterHover;
    [Tooltip("Speed when the rocket leaves the hover position, in m/s.")]
    public float LaunchSpeed;
    [Tooltip("Top speed, in m/s.")]
    public float MaxSpeed;
    [Tooltip("How quickly the rocket goes from launch speed to top speed, in m/s².")]
    public float Acceleration;
    [Tooltip("The rocket explodes by itself this long after leaving the hover position, in seconds.")]
    public float MaxFlightTime;
    [Tooltip("Flight path asset (Create → Mech Refactor → Rocket Trajectories). Empty = straight line.")]
    public RocketTrajectory Trajectory;

    public static MechRocketLaunchSettings Default => new MechRocketLaunchSettings
    {
        HoverDuration = 0.35f,
        DelayAfterHover = 0.25f,
        LaunchSpeed = 20f,
        MaxSpeed = 120f,
        Acceleration = 250f,
        MaxFlightTime = 5f,
    };
}

/// <summary>
/// One pooled mech rocket. <see cref="MechRocketLauncher"/> calls <see cref="ResetForLaunch"/> then
/// <see cref="LaunchProjectile"/>: the rocket drifts out to a hover point that follows the mech, waits, then flies at
/// the target under physics and explodes on the first collision (which layers collide is set in the Physics settings)
/// or when its flight time runs out. After exploding it hides, waits for its particles and deactivates itself, which
/// returns it to the launcher's pool.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class MechRocketProjectile : MonoBehaviour
{
    private enum RocketState { Idle, Hovering, Flying, Exploded }

    [Header("References")]
    [SerializeField] private Transform _visualTransform;
    [SerializeField] private ParticleSystem _explosionParticles;
    [Tooltip("Optional: a trail/exhaust particle system, played only while flying.")]
    [SerializeField] private ParticleSystem _thrustParticles;
    [SerializeField] private Collider _collider;

    [Header("Explosion")]
    [SerializeField] private LayerMask _splashDamageLayerMask;
    [SerializeField] private float _splashDamageRadius = 10f;
    [SerializeField] private float _maxSplashDamage = 40f;
    [Tooltip("Damage at the edge of the splash radius, as a fraction of the maximum.")]
    [Range(0f, 1f)] [SerializeField] private float _minSplashDamageFraction = 0.25f;
    [SerializeField] private float _gameObjectDeactivateDelay = 5f;

    [Header("Hover")]
    [Tooltip("How quickly the rocket turns to face the target while hovering, per second.")]
    [SerializeField] private float _hoverTurnSharpness = 10f;

    [Header("Last launch (read-only, for inspection)")]
    [SerializeField] private MechRocketLaunchSettings _launchSettings;
    [SerializeField] private Vector3 _hoverLocalPosition;
    [SerializeField] private Vector3 _targetPosition;

    private static readonly Collider[] s_SplashBuffer = new Collider[64];
    private static readonly System.Collections.Generic.HashSet<Transform> s_SplashRootsHit = new System.Collections.Generic.HashSet<Transform>();

    private static RocketTrajectory s_StraightFallback;

    private Rigidbody _rigidbody;
    private RocketState _state = RocketState.Idle;
    private readonly RocketFlightState _flight = new RocketFlightState();
    private RocketTrajectory _trajectory;
    private float _currentSpeed;
    private float _flightEndTime;

    public bool IsAvailable => !gameObject.activeSelf;

    private Transform _poolParent;
    // The rocket's scale as authored on the prefab root, i.e. its world scale when placed at the scene root.
    private Vector3 _worldScale;
    // Every collider on the rocket, children included: all of them belong to the rocket's rigidbody, so all of
    // them can trigger OnCollisionEnter and must be ignored/disabled together.
    private Collider[] _allColliders;

    private void Awake()
    {
        _poolParent = transform.parent;
        _worldScale = transform.localScale;
        _rigidbody = GetComponent<Rigidbody>();
        _rigidbody.useGravity = false;
        if (_collider == null)
        {
            _collider = GetComponent<Collider>();
        }

        _allColliders = GetComponentsInChildren<Collider>(true);
        foreach (Collider __c in _allColliders)
        {
            if (__c.gameObject.layer != gameObject.layer)
            {
                Debug.LogWarning($"{name}: collider on '{__c.name}' is on layer '{LayerMask.LayerToName(__c.gameObject.layer)}', " +
                                 $"not '{LayerMask.LayerToName(gameObject.layer)}' like the rocket. It will collide by that layer's rules " +
                                 "(other rockets, the mech, the mech's character controller).", __c);
            }
        }
    }

    private void OnDisable()
    {
        // Pending hover/delay tweens must not fire on a pooled (inactive) rocket.
        PrimeTween.Tween.StopAll(onTarget: transform);
        PrimeTween.Tween.StopAll(onTarget: this);
        _state = RocketState.Idle;
    }

    #region Pool lifecycle

    /// <summary>
    /// Puts the rocket back in its pre-launch state, parented to <paramref name="launchPoint"/> at its origin and
    /// rotation, with physics off and visuals on. Activates the GameObject.
    /// </summary>
    public void ResetForLaunch(Transform launchPoint)
    {
        PrimeTween.Tween.StopAll(onTarget: transform);
        PrimeTween.Tween.StopAll(onTarget: this);

        transform.SetParent(launchPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        // The launch point can sit under scaled parents (e.g. the model's bones); undo their scale so the rocket
        // keeps its authored world size. Later re-parenting keeps the world scale, so this carries through the flight.
        Vector3 __parentScale = launchPoint.lossyScale;
        transform.localScale = new Vector3(SafeDivide(_worldScale.x, __parentScale.x),
            SafeDivide(_worldScale.y, __parentScale.y), SafeDivide(_worldScale.z, __parentScale.z));
        gameObject.SetActive(true);
        SetKinematic(true);

        if (_visualTransform != null)
        {
            _visualTransform.gameObject.SetActive(true);
        }
        SetCollidersEnabled(true);
        StopParticles(_explosionParticles);
        StopParticles(_thrustParticles);
        _state = RocketState.Idle;
    }

    private static float SafeDivide(float __value, float __by)
    {
        return Mathf.Abs(__by) > 0.000001f ? __value / __by : __value;
    }

    /// <summary>Makes the rocket never collide with these (normally the launching mech's own colliders).</summary>
    public void IgnoreColliders(Collider[] ownerColliders)
    {
        foreach (Collider __own in _allColliders)
        {
            foreach (Collider __other in ownerColliders)
            {
                if (__other != null && __other != __own)
                {
                    Physics.IgnoreCollision(__own, __other, true);
                }
            }
        }
    }

    private void SetCollidersEnabled(bool __enabled)
    {
        foreach (Collider __c in _allColliders)
        {
            if (__c != null)
            {
                __c.enabled = __enabled;
            }
        }
    }

    #endregion

    #region Launch logic

    /// <summary>
    /// Starts the launch: parents the rocket to <paramref name="__hoverAnchor"/> and eases it out to
    /// <paramref name="__hoverLocalPosition"/> (local to the anchor, so it follows the mech), then after
    /// HoverDuration + DelayAfterHover flies it at <paramref name="__targetPosition"/>.
    /// </summary>
    public void LaunchProjectile(Transform __hoverAnchor, Vector3 __hoverLocalPosition, Vector3 __targetPosition,
        MechRocketLaunchSettings __settings)
    {
        _launchSettings = __settings;
        _hoverLocalPosition = __hoverLocalPosition;
        _targetPosition = __targetPosition;
        _trajectory = ResolveTrajectory(__settings.Trajectory);
        // Rolled once here, so the path (and the direction the rocket faces while hovering) stays stable.
        _flight.RollRandom();

        transform.SetParent(__hoverAnchor, true);
        _state = RocketState.Hovering;
        PrimeTween.Tween.LocalPosition(transform, _hoverLocalPosition, __settings.HoverDuration, PrimeTween.Ease.OutSine);
        PrimeTween.Tween.Delay(this, __settings.HoverDuration + __settings.DelayAfterHover, MoveToTarget);
    }

    private void Update()
    {
        if (_state != RocketState.Hovering)
        {
            return;
        }

        // Turn towards the direction the path will start in (straight at the target, or up along an arc), so the
        // launch doesn't snap the rocket around. The path is recomputed from the current hover position each frame.
        _trajectory.Begin(_flight, transform.position, _targetPosition, transform.forward);
        if (_flight.Direction.sqrMagnitude > 0.0001f)
        {
            Quaternion __look = Quaternion.LookRotation(_flight.Direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, __look, 1f - Mathf.Exp(-_hoverTurnSharpness * Time.deltaTime));
        }
    }

    private void MoveToTarget()
    {
        if (_state != RocketState.Hovering)
        {
            return;
        }

        PrimeTween.Tween.StopAll(onTarget: transform);
        transform.SetParent(null, true);

        // Final path from where the rocket actually is now; same random roll as while hovering.
        _trajectory.Begin(_flight, transform.position, _targetPosition, transform.forward);
        transform.rotation = Quaternion.LookRotation(_flight.Direction);
        _currentSpeed = _launchSettings.LaunchSpeed;
        _flightEndTime = Time.time + _launchSettings.MaxFlightTime;
        _state = RocketState.Flying;

        SetKinematic(false);
        _rigidbody.linearVelocity = _flight.Direction * _currentSpeed;
        if (_thrustParticles != null)
        {
            _thrustParticles.Play(true);
        }
    }

    private void FixedUpdate()
    {
        if (_state != RocketState.Flying)
        {
            return;
        }

        if (Time.time >= _flightEndTime)
        {
            StartExplosion();
            return;
        }

        // Speed builds up the same way whatever the path; the trajectory decides the direction (and returns the
        // velocity that reaches its next point). Setting velocity, not position, keeps collisions working.
        float __dt = Time.fixedDeltaTime;
        _currentSpeed = Mathf.MoveTowards(_currentSpeed, _launchSettings.MaxSpeed, _launchSettings.Acceleration * __dt);
        Vector3 __velocity = _trajectory.Step(_flight, _rigidbody.position, _currentSpeed, __dt);
        _rigidbody.linearVelocity = __velocity;
        if (__velocity.sqrMagnitude > 0.0001f)
        {
            _rigidbody.MoveRotation(Quaternion.LookRotation(__velocity));
        }
    }

    /// <summary>The given path, or a shared straight-line one when none is assigned.</summary>
    private static RocketTrajectory ResolveTrajectory(RocketTrajectory __trajectory)
    {
        if (__trajectory != null)
        {
            return __trajectory;
        }
        if (s_StraightFallback == null)
        {
            s_StraightFallback = ScriptableObject.CreateInstance<StraightRocketTrajectory>();
            s_StraightFallback.hideFlags = HideFlags.HideAndDontSave;
        }
        return s_StraightFallback;
    }

    #endregion

    #region Explosion

    private void OnCollisionEnter(Collision collision)
    {
        if (_state == RocketState.Flying)
        {
            StartExplosion();
        }
    }

    private void StartExplosion()
    {
        if (_state == RocketState.Exploded)
        {
            return;
        }
        _state = RocketState.Exploded;

        // Freeze in place so the explosion (a child) doesn't keep drifting with the rocket.
        _rigidbody.linearVelocity = Vector3.zero;
        SetKinematic(true);

        StopParticles(_thrustParticles, clear: false);
        if (_explosionParticles != null)
        {
            _explosionParticles.Play(true);
        }
        if (_visualTransform != null)
        {
            _visualTransform.gameObject.SetActive(false);
        }
        SetCollidersEnabled(false);
        SplashDamage();
        PrimeTween.Tween.Delay(this, _gameObjectDeactivateDelay, DeactivateGameObject);
    }

    private void DeactivateGameObject()
    {
        // Back under the pool container it was created in (can't reparent from OnDisable, so do it here).
        transform.SetParent(_poolParent, true);
        gameObject.SetActive(false);
    }

    private void SplashDamage()
    {
        Vector3 __center = transform.position;
        int __count = Physics.OverlapSphereNonAlloc(__center, _splashDamageRadius, s_SplashBuffer, _splashDamageLayerMask, QueryTriggerInteraction.Ignore);

        s_SplashRootsHit.Clear();
        for (int i = 0; i < __count; i++)
        {
            Collider __hit = s_SplashBuffer[i];
            s_SplashBuffer[i] = null;

            // A character with several colliders is only hit once: one hit per root (rigidbody or top-level object).
            Transform __root = __hit.attachedRigidbody != null ? __hit.attachedRigidbody.transform : __hit.transform.root;
            if (!s_SplashRootsHit.Add(__root))
            {
                continue;
            }

            // Linear falloff from the closest point of the collider, so large targets aren't under-damaged.
            float __distance = Vector3.Distance(__center, __hit.ClosestPoint(__center));
            float __falloff = Mathf.Clamp01(__distance / _splashDamageRadius);
            float __damage = _maxSplashDamage * Mathf.Lerp(1f, _minSplashDamageFraction, __falloff);
            Debug.Log($"Splash damage {__damage:0.#} inflicted on {__root.name} by {name}");
        }
    }

    #endregion

    private void SetKinematic(bool kinematic)
    {
        if (kinematic)
        {
            // Continuous modes aren't supported on kinematic bodies; switch mode before toggling.
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _rigidbody.interpolation = RigidbodyInterpolation.None;
            _rigidbody.isKinematic = true;
        }
        else
        {
            _rigidbody.isKinematic = false;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    private static void StopParticles(ParticleSystem particles, bool clear = true)
    {
        if (particles != null)
        {
            particles.Stop(true, clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
