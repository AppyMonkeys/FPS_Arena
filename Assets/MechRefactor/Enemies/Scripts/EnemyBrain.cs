using System;
using Pathfinding;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Arena.Refactor.Enemies
{
    public enum EnemyState { Idle, Patrol, Chase, Attack, Dead }

    /// <summary>
    /// Decides what the enemy does and moves it with A* (<see cref="AIPath"/>):
    /// <list type="bullet">
    /// <item><b>Idle</b>: stands still until it notices a player.</item>
    /// <item><b>Patrol</b>: wanders to random points near where it started until it notices a player.</item>
    /// <item><b>Chase</b>: runs at its target until it is within attack distance or can see it.</item>
    /// <item><b>Attack</b>: keeps closing in (stopping at attack distance), faces the target and shoots while it can
    /// see it. Losing both sight and range sends it back to Chase.</item>
    /// <item><b>Dead</b>: stops everything.</item>
    /// </list>
    /// Starting in Chase makes it a hunter: it goes after the nearest player the sensor knows about (within the
    /// sensor's scan radius) without needing to see them first, and waits where it is while there is none.
    /// "Notice" means: seen inside the view cone, or within attack distance. Being shot while unaware also makes it
    /// chase the nearest player within the alert radius. Players are found by the <see cref="EnemySensor"/>, so nothing
    /// needs assigning in the scene and any number of players works; the target is the nearest one it noticed.
    /// Jump pads launch it like the player (<see cref="ILaunchable"/>): it flies ballistically, then resumes pathing.
    /// </summary>
    [RequireComponent(typeof(AIPath))]
    public class EnemyBrain : MonoBehaviour, ILaunchable
    {
        [Header("References")]
        [SerializeField] private EnemySensor _sensor;
        [SerializeField] private EnemyShooter _shooter;
        [SerializeField] private EnemyHealth _health;
        [SerializeField] private EnemyAimIK _aimIK;
        [SerializeField] private Animator _animator;

        [Header("Behaviour")]
        [Tooltip("State it starts in, and returns to when no player is left to fight. Idle or Patrol: waits until it " +
                 "notices a player. Chase: hunts the nearest player within the sensor's scan radius, seen or not.")]
        [SerializeField] private EnemyState _initialState = EnemyState.Patrol;

        [Header("Speeds (m/s)")]
        [SerializeField] private float _patrolSpeed = 10f;
        [SerializeField] private float _chaseSpeed = 20f;
        [Tooltip("Speed while attacking (closing in and shooting).")]
        [SerializeField] private float _attackMoveSpeed = 16f;

        [Header("Patrol")]
        [Tooltip("Each patrol point is at most this far from where the enemy is now.")]
        [SerializeField] private float _patrolStepRadius = 10f;
        [Tooltip("...and at most this far (horizontally) from where it started.")]
        [SerializeField] private float _patrolHomeRadius = 25f;
        [SerializeField] private float _patrolPointReachedDistance = 1f;

        [Header("Combat")]
        [Tooltip("Within this distance a player is noticed whatever the enemy faces; also where it stops closing in.")]
        [SerializeField] private float _attackDistance = 6f;
        [Tooltip("Shot while unaware: chase the nearest player within this radius, seen or not.")]
        [SerializeField] private float _alertRadius = 60f;
        [Tooltip("Turn speed towards the target while attacking, in degrees per second.")]
        [SerializeField] private float _attackTurnSpeed = 720f;
        [Tooltip("Delay before the first shot after the attack starts, then the time between shots, in seconds.")]
        [SerializeField] private float _firstShotDelay = 0.5f;
        [SerializeField] private float _shotInterval = 1f;

        [Header("Animation")]
        [Tooltip("Float set to speed / chase speed (0 standing, 1 running).")]
        [SerializeField] private string _speedParameter = "Speed";
        [SerializeField] private string _deathStateName = "DieAnim";

        [Header("Jump pads")]
        [Tooltip("Gravity while launched. Leave at zero to use the project's gravity.")]
        [SerializeField] private Vector3 _launchGravity = Vector3.zero;
        [Tooltip("Gives up on a launch after this long in the air and resumes walking.")]
        [SerializeField] private float _maxLaunchTime = 10f;

        private AIPath _ai;
        private CharacterController _characterController;
        private EnemyState _state;
        private bool _hasStarted;
        private Transform _target;
        private Vector3 _home;
        private float _defaultEndReachedDistance;
        private float _nextShotTime;
        private int _speedHash;

        private bool _isLaunched;
        private Vector3 _launchVelocity;
        private float _launchEndTime;

        public EnemyState State => _state;
        public Transform Target => _target;
        public bool IsLaunched => _isLaunched;
        /// <summary>Raised on every state change, with the new state.</summary>
        public event Action<EnemyState> StateChanged;

        private void Awake()
        {
            _ai = GetComponent<AIPath>();
            _characterController = GetComponent<CharacterController>();
            if (_sensor == null) _sensor = GetComponent<EnemySensor>();
            if (_shooter == null) _shooter = GetComponent<EnemyShooter>();
            if (_health == null) _health = GetComponent<EnemyHealth>();
            if (_aimIK == null) _aimIK = GetComponent<EnemyAimIK>();
            if (_animator == null) _animator = GetComponentInParent<Animator>();
            _speedHash = Animator.StringToHash(_speedParameter);
            _defaultEndReachedDistance = _attackDistance;
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Died += Die;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= Die;
            }
        }

        private void Start()
        {
            _home = transform.position;
            _hasStarted = true;
            EnterState(_initialState);
        }

        private void Update()
        {
            if (_state == EnemyState.Dead)
            {
                return;
            }

            if (_isLaunched)
            {
                UpdateLaunch();
                SetAnimatorSpeed(0f);
                return;
            }

            switch (_state)
            {
                case EnemyState.Idle: UpdateIdle(); break;
                case EnemyState.Patrol: UpdatePatrol(); break;
                case EnemyState.Chase: UpdateChase(); break;
                case EnemyState.Attack: UpdateAttack(); break;
            }

            if (_aimIK != null)
            {
                _aimIK.SetTarget(HasTarget && _state == EnemyState.Attack ? _sensor.GetAimPoint(_target) : (Vector3?)null);
            }
            SetAnimatorSpeed(_ai.velocity.magnitude / Mathf.Max(0.01f, _chaseSpeed));
        }

        #region States

        private void UpdateIdle()
        {
            TryNoticePlayer();
        }

        private void UpdatePatrol()
        {
            if (TryNoticePlayer())
            {
                return;
            }
            if (!_ai.pathPending && (_ai.reachedEndOfPath || !_ai.hasPath))
            {
                _ai.destination = PickPatrolPoint();
                _ai.SearchPath();
            }
        }

        private void UpdateChase()
        {
            if (!KeepOrFindTarget())
            {
                return;
            }
            _ai.destination = _target.position;
            if (IsInAttackDistance(_target) || _sensor.CanSee(_target, false))
            {
                ChangeState(EnemyState.Attack);
            }
        }

        private void UpdateAttack()
        {
            if (!KeepOrFindTarget())
            {
                return;
            }
            _ai.destination = _target.position;
            FaceTarget();

            bool __canSee = _sensor.CanSee(_target, false);
            if (Time.time >= _nextShotTime)
            {
                _nextShotTime = Time.time + _shotInterval;
                if (__canSee && _shooter != null)
                {
                    _shooter.Shoot(_sensor.GetAimPoint(_target));
                }
            }

            if (!__canSee && !IsInAttackDistance(_target))
            {
                ChangeState(EnemyState.Chase);
            }
        }

        private void ChangeState(EnemyState __state)
        {
            if (__state == _state || _state == EnemyState.Dead)
            {
                return;
            }
            ExitState(_state);
            EnterState(__state);
        }

        private void EnterState(EnemyState __state)
        {
            _state = __state;
            switch (__state)
            {
                case EnemyState.Idle:
                    _ai.isStopped = true;
                    break;
                case EnemyState.Patrol:
                    _ai.isStopped = false;
                    _ai.maxSpeed = _patrolSpeed;
                    _ai.endReachedDistance = _patrolPointReachedDistance;
                    _ai.destination = PickPatrolPoint();
                    _ai.SearchPath();
                    break;
                case EnemyState.Chase:
                    _ai.isStopped = false;
                    _ai.maxSpeed = _chaseSpeed;
                    _ai.endReachedDistance = _defaultEndReachedDistance;
                    break;
                case EnemyState.Attack:
                    _ai.isStopped = false;
                    _ai.maxSpeed = _attackMoveSpeed;
                    _ai.endReachedDistance = _defaultEndReachedDistance;
                    _ai.enableRotation = false; // faces the target itself
                    _nextShotTime = Time.time + _firstShotDelay;
                    break;
                case EnemyState.Dead:
                    _ai.isStopped = true;
                    _ai.canSearch = false;
                    _ai.canMove = false;
                    if (_aimIK != null)
                    {
                        _aimIK.SetTarget(null);
                    }
                    if (_animator != null && !string.IsNullOrEmpty(_deathStateName))
                    {
                        _animator.Play(_deathStateName, -1, 0f);
                    }
                    break;
            }
            StateChanged?.Invoke(__state);
        }

        private void ExitState(EnemyState __state)
        {
            if (__state == EnemyState.Attack)
            {
                _ai.enableRotation = true;
            }
        }

        #endregion

        #region Targets

        private bool HasTarget => EnemySensor.IsValid(_target);

        /// <summary>Notices the nearest player seen in the view cone or within attack distance, and chases it.</summary>
        private bool TryNoticePlayer()
        {
            Transform __player = _sensor.FindNearestPlayer(_sensor.SightDistance, true, true);
            if (__player == null)
            {
                __player = _sensor.FindNearestPlayer(_attackDistance, false, false);
            }
            if (__player == null)
            {
                return false;
            }
            _target = __player;
            ChangeState(EnemyState.Chase);
            return true;
        }

        /// <summary>
        /// Keeps the current target while it exists and is seen or close. Otherwise switches to the nearest player it
        /// can see; with nobody else around it keeps going after the old one. No player left: a hunter (initial state
        /// Chase) takes the nearest known player or waits in place; others go back to their initial state.
        /// </summary>
        private bool KeepOrFindTarget()
        {
            bool __isHunter = _initialState == EnemyState.Chase;
            if (HasTarget && (IsInAttackDistance(_target) || _sensor.CanSee(_target, false)))
            {
                return true;
            }

            Transform __seen = _sensor.FindNearestPlayer(_sensor.SightDistance, true, false);
            if (__seen != null)
            {
                _target = __seen;
                return true;
            }
            if (HasTarget)
            {
                return true;
            }

            _target = null;
            if (__isHunter)
            {
                _target = _sensor.FindNearestPlayer(_sensor.ScanRadius, false, false);
                _ai.isStopped = _target == null; // nobody to hunt yet: wait in place
                if (_target == null && _state != EnemyState.Chase)
                {
                    ChangeState(EnemyState.Chase);
                }
                return _target != null;
            }

            ChangeState(_initialState == EnemyState.Idle ? EnemyState.Idle : EnemyState.Patrol);
            return false;
        }

        private bool IsInAttackDistance(Transform __target)
        {
            return (__target.position - transform.position).sqrMagnitude <= _attackDistance * _attackDistance;
        }

        private void OnDamaged()
        {
            if (_state != EnemyState.Idle && _state != EnemyState.Patrol)
            {
                return;
            }
            Transform __player = _sensor.FindNearestPlayer(_alertRadius, false, false);
            if (__player != null)
            {
                _target = __player;
                ChangeState(EnemyState.Chase);
            }
        }

        private void FaceTarget()
        {
            Vector3 __direction = Vector3.ProjectOnPlane(_target.position - transform.position, Vector3.up);
            if (__direction.sqrMagnitude < 0.0001f)
            {
                return;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(__direction),
                _attackTurnSpeed * Time.deltaTime);
        }

        #endregion

        #region Patrol

        /// <summary>A random point within the step radius of here that stays within the home radius of the start.</summary>
        private Vector3 PickPatrolPoint()
        {
            Vector3 __here = transform.position;
            for (int i = 0; i < 20; i++)
            {
                Vector2 __offset = Random.insideUnitCircle * _patrolStepRadius;
                Vector3 __point = __here + new Vector3(__offset.x, 0f, __offset.y);
                Vector3 __fromHome = __point - _home;
                __fromHome.y = 0f;
                if (__fromHome.sqrMagnitude < _patrolHomeRadius * _patrolHomeRadius)
                {
                    return __point;
                }
            }
            // Strayed far from home (e.g. after a chase): head back towards it.
            return Vector3.MoveTowards(__here, _home, _patrolStepRadius);
        }

        #endregion

        #region Jump pads

        /// <summary>Thrown by a jump pad: flies ballistically, then resumes pathing where it lands.</summary>
        public void Launch(Vector3 __velocity, bool __resetVelocity)
        {
            if (_state == EnemyState.Dead)
            {
                return;
            }
            Vector3 __current = _isLaunched ? _launchVelocity : _ai.velocity;
            _launchVelocity = __resetVelocity ? __velocity : __current + __velocity;
            _launchEndTime = Time.time + _maxLaunchTime;
            _isLaunched = true;
            _ai.canMove = false; // A* stops moving it; this script does until it lands
        }

        private void UpdateLaunch()
        {
            Vector3 __gravity = _launchGravity == Vector3.zero ? Physics.gravity : _launchGravity;
            _launchVelocity += __gravity * Time.deltaTime;
            Vector3 __step = _launchVelocity * Time.deltaTime;

            bool __landed;
            if (_characterController != null && _characterController.enabled)
            {
                CollisionFlags __flags = _characterController.Move(__step);
                __landed = (__flags & CollisionFlags.Below) != 0 && _launchVelocity.y <= 0f;
                if ((__flags & CollisionFlags.Above) != 0 && _launchVelocity.y > 0f)
                {
                    _launchVelocity.y = 0f; // hit a ceiling
                }
            }
            else
            {
                transform.position += __step;
                __landed = _launchVelocity.y <= 0f && Physics.Raycast(transform.position + Vector3.up * 0.1f,
                    Vector3.down, 0.2f, ~0, QueryTriggerInteraction.Ignore);
            }

            if (__landed || Time.time >= _launchEndTime)
            {
                Land();
            }
        }

        private void Land()
        {
            _isLaunched = false;
            _launchVelocity = Vector3.zero;
            _ai.Teleport(transform.position, true);
            _ai.canMove = true;
            _ai.SearchPath();
        }

        #endregion

        private void Die()
        {
            if (_isLaunched)
            {
                _isLaunched = false;
            }
            ChangeState(EnemyState.Dead);
        }

        private void SetAnimatorSpeed(float __value)
        {
            if (_animator != null && _animator.isActiveAndEnabled)
            {
                _animator.SetFloat(_speedHash, __value);
            }
        }

        private void OnValidate()
        {
            _attackDistance = Mathf.Max(0f, _attackDistance);
            if (_initialState == EnemyState.Attack || _initialState == EnemyState.Dead)
            {
                _initialState = EnemyState.Chase;
            }
            _shotInterval = Mathf.Max(0.05f, _shotInterval);
            _patrolHomeRadius = Mathf.Max(0.5f, _patrolHomeRadius);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 __home = _hasStarted ? _home : transform.position;
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.6f);
            Gizmos.DrawWireSphere(__home, _patrolHomeRadius);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, _attackDistance);
            if (HasTarget)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, _target.position);
            }
        }
    }
}
