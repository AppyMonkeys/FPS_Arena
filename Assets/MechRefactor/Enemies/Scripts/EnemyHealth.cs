using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Arena.Refactor.Enemies
{
    /// <summary>
    /// The enemy's shield and health. Damage (from anything that uses <see cref="IDamageable"/>, like the player's
    /// weapons) empties the shield first, then health. The health bars above the enemy follow the values and turn to
    /// face the camera. At zero health it dies: colliders turn off, the bars hide, and after
    /// <see cref="_destroyDelay"/> the whole enemy is removed and may leave one random pickup behind.
    /// </summary>
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private float _maxHealth = 10f;
        [SerializeField] private float _maxShield = 5f;

        [Header("Health bars")]
        [SerializeField] private Slider _healthSlider;
        [SerializeField] private Slider _shieldSlider;
        [Tooltip("How fast the bars catch up with the values.")]
        [SerializeField] private float _healthBarSpeed = 6f;
        [SerializeField] private float _shieldBarSpeed = 4f;
        [Tooltip("Animator state played on a bar's own Animator when it takes a hit. Leave empty for none.")]
        [SerializeField] private string _healthHitState = "UIDamageEnemy";
        [SerializeField] private string _shieldHitState = "UIDamageShieldEnemy";
        [Tooltip("Turned around the vertical axis to face the camera every frame (the bars).")]
        [SerializeField] private Transform[] _faceCamera = Array.Empty<Transform>();

        [Header("Death")]
        [Tooltip("Removed this long after death (lets the death animation play).")]
        [SerializeField] private float _destroyDelay = 1.04f;
        [Tooltip("What gets removed: the enemy's top object.")]
        [SerializeField] private GameObject _destroyRoot;
        [Tooltip("Turned off at death, so the body no longer takes hits or blocks shots.")]
        [SerializeField] private Collider[] _collidersToDisableOnDeath = Array.Empty<Collider>();

        [Header("Drops")]
        [Tooltip("One of these, picked at random, is dropped where the enemy dies. Leave empty for no drop.")]
        [SerializeField] private GameObject[] _dropPrefabs = Array.Empty<GameObject>();
        [SerializeField] private Vector3 _dropOffset = new Vector3(0f, 1f, 0f);
        [Tooltip("Upward speed and spin given to the drop's rigidbody, if it has one.")]
        [SerializeField] private float _dropPopSpeed = 5f;
        [SerializeField] private float _dropSpin = 5f;

        [Header("Events")]
        [SerializeField] private UnityEvent _onDamaged;
        [SerializeField] private UnityEvent _onDeath;

        private float _health;
        private float _shield;
        private bool _isDead;
        private Animator _healthBarAnimator;
        private Animator _shieldBarAnimator;

        /// <summary>Raised after every hit that lands (not after death).</summary>
        public event Action Damaged;
        /// <summary>Raised once, when health reaches zero.</summary>
        public event Action Died;

        public float Health => _health;
        public float Shield => _shield;
        public bool IsDead => _isDead;

        private void Awake()
        {
            _health = _maxHealth;
            _shield = _maxShield;
            if (_destroyRoot == null)
            {
                _destroyRoot = gameObject;
            }

            SetUpBar(_healthSlider, _maxHealth, out _healthBarAnimator);
            SetUpBar(_shieldSlider, _maxShield, out _shieldBarAnimator);
        }

        private static void SetUpBar(Slider __slider, float __max, out Animator __animator)
        {
            __animator = null;
            if (__slider == null)
            {
                return;
            }
            __slider.maxValue = __max;
            __slider.value = __max;
            __animator = __slider.GetComponent<Animator>();
        }

        private void Update()
        {
            if (_healthSlider != null)
            {
                _healthSlider.value = Mathf.Lerp(_healthSlider.value, _health, Time.deltaTime * _healthBarSpeed);
            }
            if (_shieldSlider != null)
            {
                _shieldSlider.value = Mathf.Lerp(_shieldSlider.value, _shield, Time.deltaTime * _shieldBarSpeed);
            }
        }

        private void LateUpdate()
        {
            Camera __camera = Camera.main;
            if (__camera == null)
            {
                return;
            }
            Vector3 __cameraPosition = __camera.transform.position;
            foreach (Transform __t in _faceCamera)
            {
                if (__t != null)
                {
                    __t.LookAt(new Vector3(__cameraPosition.x, __t.position.y, __cameraPosition.z));
                }
            }
        }

        /// <summary>Takes damage: shield first, then health. Ignored once dead, and for zero or negative damage.</summary>
        public void Damage(float __damage)
        {
            if (_isDead || __damage <= 0f)
            {
                return;
            }

            float __toShield = Mathf.Min(_shield, __damage);
            _shield -= __toShield;
            float __toHealth = __damage - __toShield;
            PlayHit(_shieldBarAnimator, _shieldHitState);
            if (__toHealth > 0f)
            {
                _health = Mathf.Max(0f, _health - __toHealth);
                PlayHit(_healthBarAnimator, _healthHitState);
            }

            _onDamaged.Invoke();
            Damaged?.Invoke();

            if (_health <= 0f)
            {
                Die();
            }
        }

        private static void PlayHit(Animator __animator, string __state)
        {
            if (__animator != null && !string.IsNullOrEmpty(__state) && __animator.isActiveAndEnabled)
            {
                __animator.Play(__state, -1, 0f);
            }
        }

        /// <summary>Kills the enemy right away (also what happens at zero health).</summary>
        public void Die()
        {
            if (_isDead)
            {
                return;
            }
            _isDead = true;

            foreach (Collider __collider in _collidersToDisableOnDeath)
            {
                if (__collider != null)
                {
                    __collider.enabled = false;
                }
            }
            if (_healthSlider != null)
            {
                _healthSlider.gameObject.SetActive(false);
            }
            if (_shieldSlider != null)
            {
                _shieldSlider.gameObject.SetActive(false);
            }

            _onDeath.Invoke();
            Died?.Invoke();
            Invoke(nameof(Remove), _destroyDelay);
        }

        private void Remove()
        {
            Drop();
            Destroy(_destroyRoot);
        }

        private void Drop()
        {
            if (_dropPrefabs.Length == 0)
            {
                return;
            }
            GameObject __prefab = _dropPrefabs[Random.Range(0, _dropPrefabs.Length)];
            if (__prefab == null)
            {
                return;
            }

            GameObject __drop = Instantiate(__prefab, transform.position + _dropOffset, Quaternion.identity);
            Rigidbody __body = __drop.GetComponentInChildren<Rigidbody>();
            if (__body != null)
            {
                __body.AddForce(Vector3.up * _dropPopSpeed, ForceMode.VelocityChange);
                __body.AddRelativeTorque(Vector3.up * _dropSpin, ForceMode.Impulse);
            }
        }

        private void OnValidate()
        {
            _maxHealth = Mathf.Max(0.01f, _maxHealth);
            _maxShield = Mathf.Max(0f, _maxShield);
            _destroyDelay = Mathf.Max(0f, _destroyDelay);
        }
    }
}
