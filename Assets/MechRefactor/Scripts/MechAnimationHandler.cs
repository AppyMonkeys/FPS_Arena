using NaughtyAttributes;
using UnityEngine;

/// <summary>
/// Drives every part Animator of the modular mech (each uses an override of MechAnimatorController)
/// from continuous state, instead of firing triggers every frame.
/// </summary>
public class MechAnimationHandler : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveDirectionHash = Animator.StringToHash("MoveDirection");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");
    private static readonly int FlyingHash = Animator.StringToHash("Flying");
    private static readonly int DeadHash = Animator.StringToHash("Dead");
    private static readonly int AimingHash = Animator.StringToHash("Aiming");
    private static readonly int ShootingStateHash = Animator.StringToHash("Shooting");
    private static readonly int ShootingSpeedHash = Animator.StringToHash("ShootingSpeed");

    private const int CombatLayerIndex = 1;

    [Header("Animators")]
    [SerializeField] private Animator[] _animators;

    [Tooltip("Subset of the animators above that play the Combat layer (the upper-body shooting animation). " +
             "The rest keep playing locomotion only.")]
    [SerializeField] private Animator[] _combatLayerAnimators;

    [Header("Data")]
    [SerializeField] private MechPositionAndVelocity _mechPositionAndVelocity;

    [Tooltip("Transform whose forward is the mech's facing; used to detect walking backwards. Defaults to this transform.")]
    [SerializeField] private Transform _facingReference;

    [Header("Locomotion")]
    [Tooltip("Smoothing for the Speed parameter, in seconds.")]
    [SerializeField] private float _speedDampTime = 0.1f;

    [Tooltip("Below this horizontal speed (m/s) the mech counts as standing still.")]
    [SerializeField] private float _stopSpeedThreshold = 0.05f;

    [Tooltip("When the dot of move direction and facing is below this, locomotion plays in reverse.")]
    [SerializeField] private float _backpedalDotThreshold = -0.3f;

    [Header("Aiming")]
    [Tooltip("How fast the Aiming parameter moves between 0 (holstered) and 1 (equipped), per second.")]
    [SerializeField] private float _aimingBlendSpeed = 5f;

    [Header("Combat layer")]
    [Tooltip("How fast the combat (shooting) layer weight blends in and out, per second.")]
    [SerializeField] private float _combatLayerBlendSpeed = 6f;

    [Header("Shooting timing")]
    [Tooltip("The clip the Shooting state plays (Robot_Shooting); used for its length and frame rate.")]
    [SerializeField] private AnimationClip _shootingClip;
    [Tooltip("Frame where the recoil starts. Every shot restarts the shooting animation here, so the recoil " +
             "kicks on the shot (the frames before it are never shown).")]
    [SerializeField] private float _recoilStartFrame = 7f;
    [Tooltip("Frame where the recoil ends. One shot interval spans the recoil start frame to this one.")]
    [SerializeField] private float _recoilEndFrame = 35f;

    private bool _isFlying;
    private bool _isDead;
    private bool _isAiming;
    private bool _isShooting;
    private float _aimingValue;
    private float _combatLayerWeight;

    private void Awake()
    {
        if (_facingReference == null)
        {
            _facingReference = transform;
        }

        foreach (Animator __animator in _animators)
        {
            // The kinematic character controller owns movement.
            __animator.applyRootMotion = false;
            __animator.SetLayerWeight(CombatLayerIndex, 0f);
        }
    }

    private void Update()
    {
        UpdateLocomotion();
        UpdateAiming();
        UpdateCombatLayer();
    }

    #region Public API

    /// <summary>Gun equipped (true) or holstered (false). Blends the Aiming parameter towards 1 or 0.</summary>
    public void SetAiming(bool __isAiming)
    {
        _isAiming = __isAiming;
    }

    /// <summary>
    /// Firing (true) or not (false). While true the Combat layer, masked to the upper body, plays the shooting
    /// animation over the locomotion underneath.
    /// </summary>
    public void SetShooting(bool __isShooting)
    {
        if (__isShooting && !_isShooting && !_isDead && _shootingClip == null)
        {
            // No clip to time shots with: just start the shooting loop from its beginning when firing starts.
            PlayShootingFrom(0f, 1f);
        }
        _isShooting = __isShooting;
    }

    /// <summary>
    /// A shot was fired, and the next one (if fire is held) comes <paramref name="__interval"/> seconds later.
    /// Every shot, the first included, restarts the shooting animation at the recoil start frame, so the recoil
    /// kicks on the shot. The state's speed is set so the playhead reaches the recoil end frame just as the next
    /// shot is due. The animation only follows the gun: it never decides when a shot happens.
    /// </summary>
    public void PlayShot(float __interval)
    {
        if (_isDead || _shootingClip == null || __interval <= 0f)
        {
            return;
        }

        float __frameRate = _shootingClip.frameRate;
        float __totalFrames = Mathf.Max(1f, _shootingClip.length * __frameRate);
        float __recoilFrames = Mathf.Max(1f, _recoilEndFrame - _recoilStartFrame);
        float __speed = __recoilFrames / __frameRate / __interval;

        PlayShootingFrom(_recoilStartFrame / __totalFrames, __speed);
    }

    public void Die()
    {
        _isDead = true;
        SetBoolOnAll(DeadHash, true);
    }

    public void Revive()
    {
        _isDead = false;
        _combatLayerWeight = 0f;
        _aimingValue = 0f; // Rebind resets the parameter; blends back up if the gun is still equipped

        foreach (Animator __animator in _animators)
        {
            // Dying has no outgoing transition; Rebind resets the state machine and parameters.
            __animator.Rebind();
            __animator.Update(0f);
            __animator.SetLayerWeight(CombatLayerIndex, 0f);
        }
    }

    #endregion

    private void UpdateLocomotion()
    {
        Vector3 __up = _facingReference.up;
        Vector3 __horizontalVelocity = Vector3.ProjectOnPlane(_mechPositionAndVelocity.currentPlayerMechVelocity, __up);
        float __speed = __horizontalVelocity.magnitude;

        float __moveDirection = 1f;
        if (__speed > _stopSpeedThreshold)
        {
            float __dot = Vector3.Dot(__horizontalVelocity / __speed, _facingReference.forward);
            __moveDirection = __dot < _backpedalDotThreshold ? -1f : 1f;
        }
        else
        {
            __speed = 0f;
        }

        bool __isGrounded = _mechPositionAndVelocity.isGrounded;
        _isFlying = _mechPositionAndVelocity.isFlying;
        float __deltaTime = Time.deltaTime;

        foreach (Animator __animator in _animators)
        {
            __animator.SetFloat(SpeedHash, __speed, _speedDampTime, __deltaTime);
            __animator.SetFloat(MoveDirectionHash, __moveDirection);
            __animator.SetBool(GroundedHash, __isGrounded);
            __animator.SetBool(FlyingHash, _isFlying);
        }
    }

    private void UpdateAiming()
    {
        float __target = _isAiming && !_isDead ? 1f : 0f;
        _aimingValue = Mathf.MoveTowards(_aimingValue, __target, _aimingBlendSpeed * Time.deltaTime);
        foreach (Animator __animator in _animators)
        {
            __animator.SetFloat(AimingHash, _aimingValue);
        }
    }

    private void UpdateCombatLayer()
    {
        float __target = _isShooting && !_isDead ? 1f : 0f;
        if (Mathf.Approximately(_combatLayerWeight, __target))
        {
            return;
        }

        _combatLayerWeight = Mathf.MoveTowards(_combatLayerWeight, __target, _combatLayerBlendSpeed * Time.deltaTime);
        foreach (Animator __animator in _combatLayerAnimators)
        {
            __animator.SetLayerWeight(CombatLayerIndex, _combatLayerWeight);
        }
    }

    private void PlayShootingFrom(float __normalizedTime, float __speed)
    {
        foreach (Animator __animator in _combatLayerAnimators)
        {
            __animator.SetFloat(ShootingSpeedHash, __speed);
            __animator.Play(ShootingStateHash, CombatLayerIndex, __normalizedTime);
        }
    }

    private void SetBoolOnAll(int __hash, bool __value)
    {
        foreach (Animator __animator in _animators)
        {
            __animator.SetBool(__hash, __value);
        }
    }

    #region Editor testing

    [Button] private void TestToggleAiming() => SetAiming(!_isAiming);
    [Button] private void TestToggleShooting()
    {
        if (!_isShooting)
        {
            PlayShootingFrom(0f, 1f);
        }
        SetShooting(!_isShooting);
    }
    [Button] private void TestDie() => Die();
    [Button] private void TestRevive() => Revive();

    #endregion
}
