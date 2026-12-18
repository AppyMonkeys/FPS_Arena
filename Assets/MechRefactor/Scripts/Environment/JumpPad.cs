using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Arena.Refactor
{
    /// <summary>
    /// Launches any <see cref="ILaunchable"/> (the player's <see cref="PlayerCharacterController"/>, enemies, ...)
    /// that touches the pad's trigger. The launch goes along the Up
    /// or Forward axis of <see cref="_directionReference"/> at <see cref="_launchSpeed"/>. With
    /// <see cref="_resetVelocityOnLaunch"/> the character's own velocity is discarded first, so every launch follows the
    /// same path and lands on the same spot (the one the gizmo shows).
    /// Needs a trigger collider on this GameObject, sitting on top of the pad (one is added when the component is added).
    /// </summary>
    public class JumpPad : MonoBehaviour
    {
        public enum LaunchAxis { Up, Forward }

        [Header("Launch")]
        [Tooltip("Launch speed in m/s.")]
        [SerializeField] private float _launchSpeed = 30f;
        [Tooltip("Rotate this transform to aim the pad. Defaults to the pad itself.")]
        [SerializeField] private Transform _directionReference;
        [Tooltip("Which axis of the direction reference the launch follows.")]
        [SerializeField] private LaunchAxis _launchAxis = LaunchAxis.Up;
        [Tooltip("Discard the character's velocity before launching, so every launch takes the same path and lands " +
                 "on the predicted point. Off: the launch is added to how the character was already moving.")]
        [SerializeField] private bool _resetVelocityOnLaunch = true;

        [Header("Triggering")]
        [Tooltip("Only launch characters above the pad (along the pad's own up), i.e. landing on or standing on top.")]
        [SerializeField] private bool _onlyFromAbove = true;
        [Tooltip("Seconds before the same character can be launched again, so one touch is one launch.")]
        [SerializeField] private float _relaunchCooldown = 0.3f;

        [Header("Effects")]
        [Tooltip("Played (from the start) every time a character is launched. Leave empty for none.")]
        [SerializeField] private ParticleSystem _launchEffect;

        [Header("Events")]
        [SerializeField] private UnityEvent _onLaunch;

        [Header("Trajectory preview (gizmo, when selected)")]
        [Tooltip("Read gravity, fall gravity multiplier and air drag from this character (the Player prefab works). " +
                 "Leave empty to use the values below.")]
        [SerializeField] private PlayerCharacterController _previewCharacter;
        [SerializeField] private Vector3 _previewGravity = new Vector3(0f, -49.05f, 0f);
        [SerializeField] private float _previewFallGravityMultiplier = 1.2f;
        [SerializeField] private float _previewAirDrag = 0.1f;
        [Tooltip("Longest flight to draw, in seconds.")]
        [SerializeField] private float _previewMaxTime = 6f;
        [Tooltip("What the predicted path can land on.")]
        [SerializeField] private LayerMask _previewCollisionLayers = ~0;

        private readonly Dictionary<ILaunchable, float> _lastLaunchTimes = new Dictionary<ILaunchable, float>();

        /// <summary>The launch velocity (direction times speed).</summary>
        public Vector3 LaunchVelocity
        {
            get
            {
                Transform __reference = _directionReference != null ? _directionReference : transform;
                Vector3 __direction = _launchAxis == LaunchAxis.Up ? __reference.up : __reference.forward;
                return __direction.normalized * _launchSpeed;
            }
        }

        private void OnTriggerEnter(Collider __other) => TryLaunch(__other);

        // Stay as well as Enter: a character already standing on the pad when its cooldown ends is launched too.
        private void OnTriggerStay(Collider __other) => TryLaunch(__other);

        private void TryLaunch(Collider __other)
        {
            ILaunchable __character = __other.GetComponentInParent<ILaunchable>();
            if (__character == null)
            {
                return;
            }

            Transform __characterTransform = ((Component)__character).transform;
            if (_onlyFromAbove && Vector3.Dot(__characterTransform.position - transform.position, transform.up) < 0f)
            {
                return;
            }

            if (_lastLaunchTimes.TryGetValue(__character, out float __lastTime) && Time.time - __lastTime < _relaunchCooldown)
            {
                return;
            }

            _lastLaunchTimes[__character] = Time.time;
            __character.Launch(LaunchVelocity, _resetVelocityOnLaunch);
            PlayLaunchEffect();
            _onLaunch.Invoke();
        }

        private void PlayLaunchEffect()
        {
            if (_launchEffect == null)
            {
                return;
            }
            // Restart rather than Play alone: Play does nothing while a previous burst is still running.
            _launchEffect.Clear(true);
            _launchEffect.Play(true);
        }

        #region Editor setup and gizmo

        private void Reset()
        {
            // Add a trigger sitting on top of the pad, about 0.3 m tall, unless there already is one.
            foreach (Collider __collider in GetComponents<Collider>())
            {
                if (__collider.isTrigger)
                {
                    return;
                }
            }

            BoxCollider __trigger = gameObject.AddComponent<BoxCollider>();
            __trigger.isTrigger = true;
            float __scaleY = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            float __height = 0.3f / __scaleY; // local units for 0.3 m
            __trigger.size = new Vector3(1f, __height, 1f);
            __trigger.center = new Vector3(0f, 0.5f + __height * 0.5f, 0f); // a unit cube's top face and up
        }

        /// <summary>Where the gizmo starts the path: the top centre of the pad's trigger, or the pad's position.</summary>
        private Vector3 PreviewStartPoint()
        {
            foreach (Collider __collider in GetComponents<Collider>())
            {
                if (__collider.isTrigger)
                {
                    Bounds __bounds = __collider.bounds;
                    return __bounds.center - transform.up * Vector3.Dot(__bounds.extents, AbsVector(transform.up));
                }
            }
            return transform.position;
        }

        private static Vector3 AbsVector(Vector3 __v) => new Vector3(Mathf.Abs(__v.x), Mathf.Abs(__v.y), Mathf.Abs(__v.z));

        private void OnDrawGizmosSelected()
        {
            Vector3 __gravity = _previewGravity;
            float __fallMultiplier = _previewFallGravityMultiplier;
            float __airDrag = _previewAirDrag;
            if (_previewCharacter != null)
            {
                __gravity = _previewCharacter.Gravity;
                __fallMultiplier = _previewCharacter.FallGravityMultiplier;
                __airDrag = _previewCharacter.AirDrag;
            }

            Vector3 __start = PreviewStartPoint();
            Vector3 __velocity = LaunchVelocity;
            Vector3 __up = -__gravity.normalized;

            // Launch direction
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(__start, __start + __velocity.normalized * 2f);
            Gizmos.DrawWireSphere(__start, 0.15f);

            // Same steps as the character's air movement with no input: gravity (stronger while falling), then
            // drag, then move, once per physics step. The character starts from rest, so this is exact when
            // Reset Velocity On Launch is on.
            float __dt = Mathf.Max(0.005f, Time.fixedDeltaTime);
            Vector3 __position = __start;
            Vector3 __apex = __start;
            bool __landed = false;
            for (float __t = 0f; __t < _previewMaxTime; __t += __dt)
            {
                if (__t > 0f)
                {
                    float __fall = Vector3.Dot(__velocity, __up) < 0f ? __fallMultiplier : 1f;
                    __velocity += __gravity * (__fall * __dt);
                    __velocity *= 1f / (1f + __airDrag * __dt);
                }

                Vector3 __next = __position + __velocity * __dt;
                if (Vector3.Dot(__next - __start, __up) > Vector3.Dot(__apex - __start, __up))
                {
                    __apex = __next;
                }

                // Only once falling, so the pad itself doesn't count as the landing.
                if (Vector3.Dot(__velocity, __up) < 0f && SegmentHit(__position, __next, out RaycastHit __hit))
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawLine(__position, __hit.point);
                    Gizmos.DrawWireSphere(__hit.point, 0.5f);
                    Gizmos.DrawLine(__hit.point, __hit.point + __hit.normal * 1.5f);
                    __landed = true;
                    break;
                }

                Gizmos.color = Color.Lerp(Color.cyan, Color.green, __t / _previewMaxTime);
                Gizmos.DrawLine(__position, __next);
                __position = __next;
            }

            // Highest point of the jump
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(__apex, 0.3f);

            if (!__landed)
            {
                // Nothing hit within the time limit: mark where the drawn path ends.
                Gizmos.color = Color.red;
                Gizmos.DrawWireCube(__position, Vector3.one * 0.5f);
            }
        }

        private bool SegmentHit(Vector3 __from, Vector3 __to, out RaycastHit __closest)
        {
            __closest = default;
            Vector3 __delta = __to - __from;
            float __length = __delta.magnitude;
            if (__length < 0.0001f)
            {
                return false;
            }

            bool __found = false;
            float __best = float.MaxValue;
            foreach (RaycastHit __hit in Physics.RaycastAll(__from, __delta / __length, __length, _previewCollisionLayers,
                         QueryTriggerInteraction.Ignore))
            {
                if (__hit.distance < __best && !__hit.collider.transform.IsChildOf(transform))
                {
                    __best = __hit.distance;
                    __closest = __hit;
                    __found = true;
                }
            }
            return __found;
        }

        #endregion

        private void OnValidate()
        {
            _launchSpeed = Mathf.Max(0f, _launchSpeed);
            _relaunchCooldown = Mathf.Max(0f, _relaunchCooldown);
            _previewMaxTime = Mathf.Clamp(_previewMaxTime, 0.1f, 30f);
        }
    }
}
