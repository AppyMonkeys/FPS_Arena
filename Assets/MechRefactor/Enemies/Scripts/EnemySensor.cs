using System.Collections.Generic;
using UnityEngine;

namespace Arena.Refactor.Enemies
{
    /// <summary>
    /// Finds players around the enemy and answers "can I see this one?". Nothing is assigned by hand: a few times a
    /// second it gathers every collider on <see cref="_playerLayers"/> within <see cref="_scanRadius"/> and keeps the
    /// objects tagged <see cref="_playerTag"/> (the collider's own object or a parent), so any number of players,
    /// spawned at any time, are found.
    /// Sight: within <see cref="_sightDistance"/>, nothing on <see cref="_occlusionLayers"/> in between, and, while the
    /// enemy is not yet aware of anyone, inside its view cone (<see cref="_viewHalfAngle"/> and a height window).
    /// </summary>
    public class EnemySensor : MonoBehaviour
    {
        [Header("Who counts as a player")]
        [SerializeField] private string _playerTag = "Player";
        [SerializeField] private LayerMask _playerLayers = 1 << 8;

        [Header("Eyes")]
        [Tooltip("Where the enemy looks from. Its forward is not used: the view cone follows the enemy's facing.")]
        [SerializeField] private Transform _eye;
        [Tooltip("This enemy's own root. Its colliders never block its view or count as targets.")]
        [SerializeField] private Transform _selfRoot;

        [Header("Sight")]
        [SerializeField] private float _sightDistance = 20f;
        [Tooltip("Half-angle of the view cone, in degrees, used while the enemy hasn't noticed anyone.")]
        [Range(0f, 180f)]
        [SerializeField] private float _viewHalfAngle = 45f;
        [Tooltip("View cone height window: how far below / above the eyes a player can be and still be noticed.")]
        [SerializeField] private float _viewDepthBelow = 3f;
        [SerializeField] private float _viewHeightAbove = 3f;
        [Tooltip("What blocks line of sight (walls, floors...).")]
        [SerializeField] private LayerMask _occlusionLayers = (1 << 0) | (1 << 3) | (1 << 7);

        [Header("Scanning")]
        [Tooltip("Players are looked for within this radius. Keep it at least as large as the alert radius.")]
        [SerializeField] private float _scanRadius = 60f;
        [Tooltip("Scans per second.")]
        [SerializeField] private float _scanRate = 10f;

        private static readonly Collider[] s_OverlapBuffer = new Collider[64];
        private static readonly RaycastHit[] s_RayBuffer = new RaycastHit[16];

        private readonly List<Transform> _players = new List<Transform>();
        private readonly Dictionary<Transform, Collider> _playerColliders = new Dictionary<Transform, Collider>();
        private float _nextScanTime;

        /// <summary>Players found by the last scan (any distance up to the scan radius, seen or not).</summary>
        public IReadOnlyList<Transform> Players => _players;
        public float SightDistance => _sightDistance;
        /// <summary>Players are known about (seen or not) within this radius.</summary>
        public float ScanRadius => _scanRadius;
        public Vector3 EyePosition => _eye != null ? _eye.position : transform.position + Vector3.up;

        private void Awake()
        {
            if (_selfRoot == null)
            {
                _selfRoot = transform;
            }
        }

        private void Update()
        {
            if (Time.time >= _nextScanTime)
            {
                _nextScanTime = Time.time + 1f / Mathf.Max(0.1f, _scanRate);
                Scan();
            }
        }

        private void Scan()
        {
            _players.Clear();
            _playerColliders.Clear();
            int __count = Physics.OverlapSphereNonAlloc(transform.position, _scanRadius, s_OverlapBuffer, _playerLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < __count; i++)
            {
                Collider __collider = s_OverlapBuffer[i];
                s_OverlapBuffer[i] = null;
                Transform __player = FindTaggedParent(__collider.transform);
                if (__player == null || __player.IsChildOf(_selfRoot) || _playerColliders.ContainsKey(__player))
                {
                    continue;
                }
                _players.Add(__player);
                _playerColliders.Add(__player, __collider);
            }
        }

        private Transform FindTaggedParent(Transform __from)
        {
            for (Transform __t = __from; __t != null; __t = __t.parent)
            {
                if (__t.CompareTag(_playerTag))
                {
                    return __t;
                }
            }
            return null;
        }

        /// <summary>True while the target still exists and is active.</summary>
        public static bool IsValid(Transform __target) => __target != null && __target.gameObject.activeInHierarchy;

        /// <summary>Where to aim at a target: the middle of its collider, or a metre above its position.</summary>
        public Vector3 GetAimPoint(Transform __target)
        {
            if (_playerColliders.TryGetValue(__target, out Collider __collider) && __collider != null && __collider.enabled)
            {
                return __collider.bounds.center;
            }
            return __target.position + Vector3.up;
        }

        /// <summary>
        /// Line of sight to the target within sight distance. With <paramref name="__useViewCone"/> the target must
        /// also be inside the view cone (used before the enemy has noticed anyone).
        /// </summary>
        public bool CanSee(Transform __target, bool __useViewCone)
        {
            if (!IsValid(__target))
            {
                return false;
            }

            Vector3 __eye = EyePosition;
            Vector3 __aimPoint = GetAimPoint(__target);
            Vector3 __toTarget = __aimPoint - __eye;
            if (__toTarget.sqrMagnitude > _sightDistance * _sightDistance)
            {
                return false;
            }

            if (__useViewCone)
            {
                Vector3 __flat = Vector3.ProjectOnPlane(__toTarget, Vector3.up);
                if (__toTarget.y < -_viewDepthBelow || __toTarget.y > _viewHeightAbove ||
                    Vector3.Angle(__flat, Vector3.ProjectOnPlane(transform.forward, Vector3.up)) > _viewHalfAngle)
                {
                    return false;
                }
            }

            return !IsBlocked(__eye, __aimPoint, __target);
        }

        /// <summary>Is anything (other than this enemy and the target itself) between the two points?</summary>
        public bool IsBlocked(Vector3 __from, Vector3 __to, Transform __target)
        {
            Vector3 __direction = __to - __from;
            float __distance = __direction.magnitude;
            if (__distance < 0.001f)
            {
                return false;
            }

            int __count = Physics.RaycastNonAlloc(__from, __direction / __distance, s_RayBuffer, __distance,
                _occlusionLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < __count; i++)
            {
                Transform __hit = s_RayBuffer[i].transform;
                if (!__hit.IsChildOf(_selfRoot) && (__target == null || !__hit.IsChildOf(__target)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The nearest player within <paramref name="__maxDistance"/>, optionally only among those it can see.
        /// Null if there is none.
        /// </summary>
        public Transform FindNearestPlayer(float __maxDistance, bool __requireSight, bool __useViewCone)
        {
            Transform __best = null;
            float __bestDistance = __maxDistance * __maxDistance;
            foreach (Transform __player in _players)
            {
                if (!IsValid(__player))
                {
                    continue;
                }
                float __distance = (__player.position - transform.position).sqrMagnitude;
                if (__distance > __bestDistance || (__requireSight && !CanSee(__player, __useViewCone)))
                {
                    continue;
                }
                __best = __player;
                __bestDistance = __distance;
            }
            return __best;
        }

        private void OnValidate()
        {
            _scanRadius = Mathf.Max(_scanRadius, _sightDistance);
            _scanRate = Mathf.Max(0.1f, _scanRate);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 __eye = EyePosition;
            Vector3 __forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.DrawRay(__eye, Quaternion.AngleAxis(-_viewHalfAngle, Vector3.up) * __forward * _sightDistance);
            Gizmos.DrawRay(__eye, Quaternion.AngleAxis(_viewHalfAngle, Vector3.up) * __forward * _sightDistance);
            Gizmos.DrawWireSphere(__eye, _sightDistance);
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, _scanRadius);

            Gizmos.color = Color.green;
            foreach (Transform __player in _players)
            {
                if (IsValid(__player))
                {
                    Gizmos.DrawLine(__eye, GetAimPoint(__player));
                }
            }
        }
    }
}
