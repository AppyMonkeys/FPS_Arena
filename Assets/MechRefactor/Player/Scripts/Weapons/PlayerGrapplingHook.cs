using UnityEngine;
using UnityEngine.Events;

namespace Arena.Refactor
{
    /// <summary>
    /// Grappling hook. Fires a hook from the view; when it reaches a surface on <see cref="_hookableLayers"/> it puts
    /// the <see cref="PlayerCharacterController"/> into its Grappling state and pulls it towards the anchor with an
    /// acceleration that keeps increasing. The pull is added on top of the current velocity, so momentum carries:
    /// let go before reaching the anchor and you get catapulted onwards. Riding it all the way in brakes you to a
    /// stop at the anchor (see _brakeOnArrival). Jumping while attached detaches with a jump boost
    /// (see PlayerCharacterController.GrappleJumpHeight).
    ///
    /// The rope is drawn with a LineRenderer (from <see cref="_ropeOrigin"/> to the hook) and/or by moving
    /// <see cref="_hookTip"/>, which can carry a TrailRenderer or a hook model.
    /// </summary>
    public class PlayerGrapplingHook : MonoBehaviour
    {
        private enum HookState { Idle, Firing, Attached, Retracting }

        [Header("References")]
        [SerializeField] private PlayerCharacterController _character;
        [Tooltip("Aim origin and direction, normally the main camera.")]
        [SerializeField] private Transform _aimOrigin;
        [Tooltip("Where the rope leaves the player (e.g. a point near the left hand). Falls back to the aim origin.")]
        [SerializeField] private Transform _ropeOrigin;
        [Tooltip("Optional. Drawn from the rope origin to the hook while it's out.")]
        [SerializeField] private LineRenderer _line;
        [Tooltip("Optional. Moved to the hook position while it's out (e.g. with a TrailRenderer or hook model); hidden otherwise.")]
        [SerializeField] private Transform _hookTip;

        [Header("Input")]
        [Tooltip("Hold: the hook stays attached while the button is held. Toggle: press to fire, press again to let go.")]
        [SerializeField] private InputHoldMode _inputMode = InputHoldMode.Hold;

        [Header("Firing")]
        [SerializeField] private LayerMask _hookableLayers = ~0;
        [SerializeField] private float _maxRange = 80f;
        [Tooltip("How fast the hook travels out, in m/s.")]
        [SerializeField] private float _hookSpeed = 220f;
        [Tooltip("Spherecast radius used to aim, so near misses on edges still catch.")]
        [SerializeField] private float _aimRadius = 0.25f;
        [Tooltip("How fast a missed or released hook reels back in, in m/s.")]
        [SerializeField] private float _retractSpeed = 260f;
        [Tooltip("Seconds after letting go before the hook can be fired again.")]
        [SerializeField] private float _cooldown = 0.4f;

        [Header("Pull")]
        [Tooltip("Speed added towards the anchor the moment the hook catches.")]
        [SerializeField] private float _initialPullBoost = 6f;
        [Tooltip("Acceleration towards the anchor when the pull starts, in m/s².")]
        [SerializeField] private float _pullAcceleration = 30f;
        [Tooltip("How much the pull acceleration grows per second while attached, in m/s³.")]
        [SerializeField] private float _pullAccelerationRamp = 60f;
        [Tooltip("The pull stops adding speed once you're moving towards the anchor this fast. Faster existing momentum is kept.")]
        [SerializeField] private float _maxPullSpeed = 70f;
        [Tooltip("Gravity while attached, as a fraction of the character's gravity.")]
        [Range(0f, 1f)] [SerializeField] private float _gravityMultiplier = 0.25f;
        [Tooltip("How quickly velocity across the rope bleeds off, per second. 0 keeps it fully (swingy); higher pulls in straighter lines.")]
        [SerializeField] private float _sidewaysDamping = 0.75f;
        [Tooltip("Movement input steering while attached, in m/s².")]
        [SerializeField] private float _steerAcceleration = 15f;
        [Tooltip("The hook lets go automatically this close to the anchor (measured from the character's centre).")]
        [SerializeField] private float _detachDistance = 2.5f;

        [Header("Arrival")]
        [Tooltip("Brake on the way in so you come to a stop at the detach distance instead of slamming into the surface. " +
                 "The slingshot then only happens if you let go before arriving.")]
        [SerializeField] private bool _brakeOnArrival = true;
        [Tooltip("Braking deceleration near the anchor, in m/s². Lower starts braking earlier (70 m/s stops in ~16 m at 150).")]
        [SerializeField] private float _arrivalDeceleration = 150f;
        [Tooltip("How quickly velocity across the rope bleeds off while braking, per second, so you don't drift past the anchor.")]
        [SerializeField] private float _arrivalSidewaysDamping = 8f;
        [Tooltip("Maximum time attached, in seconds. 0 = unlimited.")]
        [SerializeField] private float _maxAttachDuration = 4f;
        [Tooltip("Let go if something on the hookable layers blocks the rope.")]
        [SerializeField] private bool _releaseWhenRopeBlocked = true;

        [Header("Events")]
        [SerializeField] private UnityEvent _onFired;
        [SerializeField] private UnityEvent<Vector3> _onAttached;
        [SerializeField] private UnityEvent _onReleased;

        private HookState _state = HookState.Idle;
        private bool _inputHeld;
        private float _cooldownEndTime;

        private Vector3 _fireOrigin;
        private Vector3 _fireDirection;
        private float _tipDistance;
        private bool _hasTarget;
        private float _targetDistance;
        private Collider _anchorCollider;
        private Vector3 _anchorLocalPoint;
        private Vector3 _tipPosition;

        private float _attachedTime;
        private bool _pendingBoost;
        private TrailRenderer[] _tipTrails;

        public bool IsAttached => _state == HookState.Attached;
        public bool IsOut => _state != HookState.Idle;
        public Vector3 AnchorPoint => _anchorCollider != null ? _anchorCollider.transform.TransformPoint(_anchorLocalPoint) : _tipPosition;

        private Vector3 RopeStart => (_ropeOrigin != null ? _ropeOrigin : _aimOrigin).position;

        private void Awake()
        {
            if (_hookTip != null)
            {
                _tipTrails = _hookTip.GetComponentsInChildren<TrailRenderer>(true);
            }
            SetVisualsVisible(false);
        }

        private void OnDisable()
        {
            ReleaseImmediately();
        }

        #region Input

        /// <summary>Hook button state (wired from PlayerController).</summary>
        public void SetInput(bool held)
        {
            bool pressed = held && !_inputHeld;
            bool released = !held && _inputHeld;
            _inputHeld = held;

            if (_inputMode == InputHoldMode.Hold)
            {
                if (pressed)
                {
                    TryFire();
                }
                else if (released)
                {
                    Release();
                }
            }
            else if (pressed)
            {
                if (IsOut)
                {
                    Release();
                }
                else
                {
                    TryFire();
                }
            }
        }

        #endregion

        #region Hook lifecycle

        public bool TryFire()
        {
            if (_state != HookState.Idle || Time.time < _cooldownEndTime || _aimOrigin == null ||
                _character == null || !_character.CanStartGrapple)
            {
                return false;
            }

            _fireOrigin = _aimOrigin.position;
            _fireDirection = _aimOrigin.forward;
            _tipDistance = 0f;
            _tipPosition = RopeStart;
            _anchorCollider = null;
            _hasTarget = FindTarget(out RaycastHit hit);
            if (_hasTarget)
            {
                _targetDistance = hit.distance;
                _anchorCollider = hit.collider;
                _anchorLocalPoint = hit.collider.transform.InverseTransformPoint(hit.point);
            }

            _state = HookState.Firing;
            if (_tipTrails != null)
            {
                foreach (TrailRenderer trail in _tipTrails)
                {
                    trail.Clear();
                }
            }
            SetVisualsVisible(true);
            _onFired.Invoke();
            return true;
        }

        /// <summary>Lets go (attached) or reels in (still flying). Momentum is kept.</summary>
        public void Release()
        {
            switch (_state)
            {
                case HookState.Attached:
                    _character.EndGrapple(); // calls back OnGrappleStateExited
                    break;
                case HookState.Firing:
                    StartRetract();
                    break;
            }
        }

        private void ReleaseImmediately()
        {
            if (_state == HookState.Attached && _character != null)
            {
                _character.EndGrapple();
            }
            _state = HookState.Idle;
            SetVisualsVisible(false);
        }

        private void Attach()
        {
            if (_anchorCollider == null || !_character.CanStartGrapple)
            {
                StartRetract();
                return;
            }

            _state = HookState.Attached;
            _attachedTime = 0f;
            _pendingBoost = true;
            _tipPosition = AnchorPoint;
            _character.BeginGrapple(this);
            _onAttached.Invoke(_tipPosition);
        }

        private void StartRetract()
        {
            _state = HookState.Retracting;
        }

        /// <summary>Called by the character controller whenever it leaves the Grappling state, for any reason.</summary>
        public void OnGrappleStateExited()
        {
            if (_state != HookState.Attached)
            {
                return;
            }

            _tipPosition = AnchorPoint;
            _anchorCollider = null;
            _cooldownEndTime = Time.time + _cooldown;
            StartRetract();
            _onReleased.Invoke();
        }

        private bool FindTarget(out RaycastHit result)
        {
            result = default;
            RaycastHit[] hits = Physics.SphereCastAll(_fireOrigin, _aimRadius, _fireDirection, _maxRange, _hookableLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Transform self = _character.transform;
            foreach (RaycastHit hit in hits)
            {
                // Skip our own colliders and anything overlapping the cast start (distance 0 has no valid point).
                if (hit.distance <= 0f || hit.collider.transform.IsChildOf(self) || hit.distance >= best)
                {
                    continue;
                }
                best = hit.distance;
                result = hit;
            }
            return best < float.MaxValue;
        }

        #endregion

        #region Update

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (_state)
            {
                case HookState.Firing:
                    _tipDistance += _hookSpeed * dt;
                    if (_hasTarget && _tipDistance >= _targetDistance)
                    {
                        Attach();
                    }
                    else if (!_hasTarget && _tipDistance >= _maxRange)
                    {
                        _tipPosition = _fireOrigin + _fireDirection * _maxRange;
                        StartRetract();
                    }
                    else
                    {
                        _tipPosition = _fireOrigin + _fireDirection * _tipDistance;
                    }
                    break;

                case HookState.Attached:
                    _attachedTime += dt;
                    if (_anchorCollider == null || !_anchorCollider.enabled || !_anchorCollider.gameObject.activeInHierarchy ||
                        (_maxAttachDuration > 0f && _attachedTime >= _maxAttachDuration) ||
                        (_releaseWhenRopeBlocked && IsRopeBlocked()))
                    {
                        Release();
                    }
                    else
                    {
                        _tipPosition = AnchorPoint;
                    }
                    break;

                case HookState.Retracting:
                    _tipPosition = Vector3.MoveTowards(_tipPosition, RopeStart, _retractSpeed * dt);
                    if ((_tipPosition - RopeStart).sqrMagnitude < 0.01f)
                    {
                        _state = HookState.Idle;
                        SetVisualsVisible(false);
                    }
                    break;
            }
        }

        private void LateUpdate()
        {
            // After the camera/arms have moved this frame, so the rope stays glued to the hand.
            if (_state == HookState.Idle)
            {
                return;
            }

            Vector3 start = RopeStart;
            if (_line != null)
            {
                _line.positionCount = 2;
                _line.SetPosition(0, start);
                _line.SetPosition(1, _tipPosition);
            }
            if (_hookTip != null)
            {
                _hookTip.position = _tipPosition;
                Vector3 direction = _tipPosition - start;
                if (direction.sqrMagnitude > 0.0001f)
                {
                    _hookTip.rotation = Quaternion.LookRotation(direction);
                }
            }
        }

        private bool IsRopeBlocked()
        {
            Vector3 from = CharacterCenter();
            Vector3 to = AnchorPoint;
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 1f)
            {
                return false;
            }

            // Stop short of the anchor so the surface we're hooked into doesn't count.
            if (Physics.Raycast(from, delta / distance, out RaycastHit hit, distance - 0.5f, _hookableLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.collider != _anchorCollider && !hit.collider.transform.IsChildOf(_character.transform);
            }
            return false;
        }

        private Vector3 CharacterCenter()
        {
            var motor = _character.Motor;
            return motor.TransientPosition + motor.TransientRotation * motor.Capsule.center;
        }

        private void SetVisualsVisible(bool visible)
        {
            if (_line != null)
            {
                _line.enabled = visible;
            }
            if (_hookTip != null)
            {
                _hookTip.gameObject.SetActive(visible);
            }
        }

        #endregion

        #region Pull (called from the character's physics update)

        /// <summary>
        /// Adds the pull to <paramref name="velocity"/>. Returns false when the hook should let go (anchor reached
        /// or lost); the character then returns to normal movement keeping its velocity.
        /// </summary>
        public bool UpdateGrappleVelocity(ref Vector3 velocity, float deltaTime)
        {
            if (_state != HookState.Attached || _anchorCollider == null)
            {
                return false;
            }

            Vector3 toAnchor = AnchorPoint - CharacterCenter();
            float distance = toAnchor.magnitude;
            if (distance <= _detachDistance + 0.05f)
            {
                // Arrived: with braking, end at a dead stop (gravity takes over from rest). Without it, keep momentum.
                if (_brakeOnArrival)
                {
                    velocity = Vector3.zero;
                }
                return false;
            }
            Vector3 direction = toAnchor / distance;

            if (_pendingBoost)
            {
                velocity += direction * _initialPullBoost;
                _pendingBoost = false;
            }

            // Accelerating pull, added on top of the existing velocity, up to a cap on speed towards the anchor.
            float acceleration = _pullAcceleration + _pullAccelerationRamp * _attachedTime;
            float speedTowards = Vector3.Dot(velocity, direction);
            if (speedTowards < _maxPullSpeed)
            {
                velocity += direction * Mathf.Min(acceleration * deltaTime, _maxPullSpeed - speedTowards);
            }

            // Bleed sideways velocity so the pull goes in a line rather than orbiting the anchor.
            Vector3 sideways = velocity - direction * Vector3.Dot(velocity, direction);
            velocity -= sideways * (1f - Mathf.Exp(-_sidewaysDamping * deltaTime));

            velocity += _character.MoveInputVector * (_steerAcceleration * deltaTime);
            velocity += _character.Gravity * (_gravityMultiplier * deltaTime);

            // Arrival braking: never approach faster than the speed from which _arrivalDeceleration can still stop
            // us exactly at the detach distance (v = sqrt(2·a·d)). Far away this cap is above any real speed, so it
            // only bites near the anchor, and the closer you get the lower it goes, reaching 0 on arrival.
            if (_brakeOnArrival)
            {
                float stoppingSpeed = Mathf.Sqrt(2f * _arrivalDeceleration * (distance - _detachDistance));
                float approachSpeed = Vector3.Dot(velocity, direction);
                if (approachSpeed > stoppingSpeed)
                {
                    velocity += direction * (stoppingSpeed - approachSpeed);
                    Vector3 drift = velocity - direction * Vector3.Dot(velocity, direction);
                    velocity -= drift * (1f - Mathf.Exp(-_arrivalSidewaysDamping * deltaTime));
                }
            }
            return true;
        }

        #endregion
    }
}
