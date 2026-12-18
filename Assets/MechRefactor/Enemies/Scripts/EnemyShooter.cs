using UnityEngine;
using UnityEngine.Events;

namespace Arena.Refactor.Enemies
{
    /// <summary>
    /// The enemy's gun: one <see cref="Shoot"/> fires <see cref="_pelletsPerShot"/> hitscan pellets from
    /// <see cref="_firePoint"/> towards an aim point, each nudged by <see cref="_inaccuracy"/>. A pellet that reaches a
    /// player damages the <see cref="PlayerHealth"/> on it; walls stop pellets. Effects are local: a muzzle flash
    /// prefab, a sound on this enemy's own AudioSource and the shooting animation, so nothing in the scene is needed.
    /// </summary>
    public class EnemyShooter : MonoBehaviour
    {
        [Header("Gun")]
        [Tooltip("Where pellets (and the muzzle flash) come from.")]
        [SerializeField] private Transform _firePoint;
        [Tooltip("This enemy's own root; its colliders never stop its pellets.")]
        [SerializeField] private Transform _selfRoot;
        [Tooltip("What pellets can hit: players and whatever blocks them.")]
        [SerializeField] private LayerMask _hitLayers = (1 << 8) | (1 << 0) | (1 << 3) | (1 << 7);
        [SerializeField] private float _range = 1000f;

        [Header("Damage")]
        [SerializeField] private int _pelletsPerShot = 3;
        [Tooltip("Damage each pellet deals to a player.")]
        [SerializeField] private float _damagePerPellet = 6f;
        [Tooltip("Random offset added to each pellet's direction (0 = perfect aim).")]
        [SerializeField] private float _inaccuracy = 0.05f;

        [Header("Effects")]
        [SerializeField] private GameObject _muzzleEffect;
        [SerializeField] private float _muzzleEffectLifetime = 1f;
        [SerializeField] private AudioClip _fireSound;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private Animator _animator;
        [Tooltip("Animator state played on every shot. Leave empty for none.")]
        [SerializeField] private string _shootStateName = "ShootAnim";

        [Header("Events")]
        [SerializeField] private UnityEvent _onShot;

        private static readonly RaycastHit[] s_HitBuffer = new RaycastHit[16];
        private int _shootStateHash;

        public Transform FirePoint => _firePoint != null ? _firePoint : transform;

        private void Awake()
        {
            if (_selfRoot == null)
            {
                _selfRoot = transform;
            }
            _shootStateHash = string.IsNullOrEmpty(_shootStateName) ? 0 : Animator.StringToHash(_shootStateName);
        }

        /// <summary>Fires one shot (all its pellets) at <paramref name="__aimPoint"/>.</summary>
        public void Shoot(Vector3 __aimPoint)
        {
            Vector3 __origin = FirePoint.position;
            Vector3 __aim = (__aimPoint - __origin).normalized;
            for (int i = 0; i < _pelletsPerShot; i++)
            {
                FirePellet(__origin, (__aim + Random.insideUnitSphere * _inaccuracy).normalized);
            }
            PlayEffects();
            _onShot.Invoke();
        }

        private void FirePellet(Vector3 __origin, Vector3 __direction)
        {
            if (!TryGetFirstHit(__origin, __direction, out RaycastHit __hit))
            {
                return;
            }
            PlayerHealth __health = __hit.collider.GetComponentInParent<PlayerHealth>();
            if (__health != null)
            {
                __health.DamagePlayer(_damagePerPellet);
            }
        }

        /// <summary>The nearest hit that isn't part of this enemy.</summary>
        private bool TryGetFirstHit(Vector3 __origin, Vector3 __direction, out RaycastHit __first)
        {
            __first = default;
            float __nearest = float.MaxValue;
            int __count = Physics.RaycastNonAlloc(__origin, __direction, s_HitBuffer, _range, _hitLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < __count; i++)
            {
                RaycastHit __hit = s_HitBuffer[i];
                if (__hit.distance < __nearest && !__hit.transform.IsChildOf(_selfRoot))
                {
                    __nearest = __hit.distance;
                    __first = __hit;
                }
            }
            return __nearest < float.MaxValue;
        }

        private void PlayEffects()
        {
            if (_muzzleEffect != null)
            {
                Transform __point = FirePoint;
                Destroy(Instantiate(_muzzleEffect, __point.position, __point.rotation), _muzzleEffectLifetime);
            }
            if (_audioSource != null && _fireSound != null)
            {
                _audioSource.PlayOneShot(_fireSound);
            }
            if (_animator != null && _shootStateHash != 0)
            {
                _animator.Play(_shootStateHash, -1, 0f);
            }
        }
    }
}
