using System.Collections.Generic;
using UnityEngine;

namespace Octo.Robot.Pogo
{
    /// <summary>
    /// How a pogo's body moves (see <see cref="OctoRobotPogo"/>, which decides where it goes): along a jump's arc, a
    /// crouch first, its end bent onto someone it is coming down on if it is told to; down to the ground below when it
    /// drops; and round to face where it is told. It also knows the body: how far it reaches out, its solid colliders,
    /// where the ground under a spot is for it, and switching its colliders off.
    /// <para>
    /// A plain class the pogo makes for itself, holding nothing that is saved: every setting stays on the pogo.
    /// </para>
    /// </summary>
    public sealed class PogoMotor
    {
        #region [ ===== Constants ===== ]

        /// <summary>How far below a spot its ground is looked for, at most, in metres.</summary>
        public const float GroundLookBelow = 600f;

        /// <summary>Ground this flat or flatter can be landed on (the up of its surface, against straight up).</summary>
        private const float FlatEnough = 0.7f;

        /// <summary>How sharply it turns to face where it is told, as the robots' Turn Sharpness.</summary>
        private const float TurnSharpness = 6f;

        #endregion

        #region [ ===== Private State ===== ]

        private readonly Transform _body;
        private readonly Collider[] _colliders;
        private readonly List<Collider> _solidColliders = new List<Collider>();
        private readonly RaycastHit[] _groundHits = new RaycastHit[16];

        /// <summary>The jump in hand: from, to, how high above the line between, how long in the air, how long it crouches first.</summary>
        private Vector3 _from;
        private Vector3 _to;
        private float _arc;
        private float _length;
        private float _spring;

        /// <summary>
        /// The end of the jump in hand moved this far from where it was set to go (see <see cref="SteerEnd"/>), and how far
        /// into the flight the move began: below 0, it has not been moved.
        /// </summary>
        private Vector3 _endShift;
        private float _steerFrom = -1f;

        private Quaternion _facing;

        /// <summary>Dropping to the ground below: how fast, and where that ground is.</summary>
        private bool _falling;
        private float _fallSpeed;
        private float _fallTo;

        #endregion

        #region [ ===== Construction ===== ]

        /// <summary>For the pogo whose root is <paramref name="__body"/>: its colliders and how far they reach, as they are now.</summary>
        public PogoMotor(Transform __body)
        {
            _body = __body;
            _colliders = __body.GetComponentsInChildren<Collider>(true);
            for (int __i = 0; __i < _colliders.Length; __i++)
            {
                if (_colliders[__i] != null && !_colliders[__i].isTrigger) _solidColliders.Add(_colliders[__i]);
            }

            _facing = __body.rotation;
            BodyRadius = MeasureBodyRadius();
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How far its body reaches out from its middle, in metres: the furthest its solid colliders reach, as grown.</summary>
        public float BodyRadius { get; }

        /// <summary>Its colliders that are not triggers: the body things stop against.</summary>
        public IReadOnlyList<Collider> SolidColliders => _solidColliders;

        /// <summary>Where the jump in hand comes down: where it was set to go, moved by any steer (see <see cref="SteerEnd"/>).</summary>
        public Vector3 JumpEnd => _to + _endShift;

        /// <summary>Whether the end of the jump in hand has been moved from where it was set to go (see <see cref="SteerEnd"/>).</summary>
        public bool IsSteered => _steerFrom >= 0f;

        /// <summary>Whether it is dropping to the ground below (see <see cref="StartFall"/>).</summary>
        public bool IsFalling => _falling;

        #endregion

        #region [ ===== Moving ===== ]

        /// <summary>
        /// A jump from where it is to <paramref name="__to"/>: <paramref name="__spring"/> seconds crouched, then
        /// <paramref name="__length"/> seconds in the air along a straight line lifted by a parabola
        /// <paramref name="__arc"/> metres high at its middle.
        /// </summary>
        public void StartJump(Vector3 __to, float __arc, float __length, float __spring)
        {
            _from = _body.position;
            _to = __to;
            _arc = __arc;
            _length = Mathf.Max(0.05f, __length);
            _spring = __spring;
            _endShift = Vector3.zero;
            _steerFrom = -1f;
        }

        /// <summary>How far into the flight of the jump in hand it is, <paramref name="__time"/> seconds after it started: 0 until it leaves the ground, 1 down.</summary>
        public float JumpShare(float __time)
        {
            return Mathf.Clamp01((__time - _spring) / _length);
        }

        /// <summary>
        /// The jump in hand, <paramref name="__time"/> seconds after it started: where it is along it.
        /// </summary>
        /// <returns>True once it is down at the end, put there.</returns>
        public bool TickJump(float __time)
        {
            float __flown = __time - _spring;
            if (__flown < 0f) return false;

            float __share = Mathf.Clamp01(__flown / _length);
            Vector3 __at = Vector3.Lerp(_from, _to, __share);
            __at.y += 4f * _arc * __share * (1f - __share);

            // An end moved part way through is taken up over the rest of the flight: none of it where the move began, all
            // of it at the end, so the path bends onto it without a jump.
            if (_steerFrom >= 0f) __at += _endShift * Mathf.Clamp01((__share - _steerFrom) / Mathf.Max(0.0001f, 1f - _steerFrom));

            _body.position = __at;

            if (__share < 1f) return false;

            _body.position = JumpEnd;
            return true;
        }

        /// <summary>
        /// Moves where the jump in hand comes down to <paramref name="__end"/>, <paramref name="__time"/> seconds after it
        /// started: from now on its path bends onto it, the move taken up over what is left of the flight, so the body does
        /// not jump. The first move is made at once; a later one goes at most <paramref name="__maxMove"/> metres a call, so
        /// called every frame with where someone stands, it follows them, and with where it was set to go, it bends back.
        /// </summary>
        public void SteerEnd(Vector3 __end, float __time, float __maxMove)
        {
            Vector3 __shift = __end - _to;
            if (_steerFrom < 0f)
            {
                _steerFrom = Mathf.Min(0.99f, JumpShare(__time));
                _endShift = __shift;
                return;
            }

            _endShift = Vector3.MoveTowards(_endShift, __shift, Mathf.Max(0f, __maxMove));
        }

        /// <summary>
        /// Dropping to the ground straight below, if it is in the air (see <see cref="TryFindGroundBelow"/>), from
        /// standing still. False with nothing below to drop to.
        /// </summary>
        public bool StartFall(LayerMask __landsOn)
        {
            _falling = TryFindGroundBelow(__landsOn, out Vector3 __ground);
            _fallTo = __ground.y;
            _fallSpeed = 0f;
            return _falling;
        }

        /// <summary>The drop, <paramref name="__deltaTime"/> further on, pulled down at <paramref name="__pull"/> metres a second each second. Nothing once down.</summary>
        public void TickFall(float __deltaTime, float __pull)
        {
            if (!_falling) return;

            _fallSpeed += __pull * __deltaTime;
            Vector3 __at = _body.position;
            __at.y = Mathf.Max(_fallTo, __at.y - _fallSpeed * __deltaTime);
            _body.position = __at;
            _falling = __at.y > _fallTo;
        }

        /// <summary>Its colliders switched off: no longer hit or stood on.</summary>
        public void SwitchOffBody()
        {
            for (int __i = 0; __i < _colliders.Length; __i++)
            {
                if (_colliders[__i] != null) _colliders[__i].enabled = false;
            }
        }

        #endregion

        #region [ ===== Turning ===== ]

        /// <summary>To face <paramref name="__point"/>, level; nothing for a point right where it stands.</summary>
        public void Face(Vector3 __point)
        {
            Vector3 __way = __point - _body.position;
            __way.y = 0f;
            if (__way.sqrMagnitude > 0.01f) _facing = Quaternion.LookRotation(__way.normalized, Vector3.up);
        }

        /// <summary>To face along <paramref name="__way"/>, level and length 1.</summary>
        public void FaceAlong(Vector3 __way)
        {
            _facing = Quaternion.LookRotation(__way, Vector3.up);
        }

        /// <summary>To end up turned <paramref name="__turn"/>.</summary>
        public void TurnTo(Quaternion __turn)
        {
            _facing = __turn;
        }

        /// <summary>Turning towards where it was told to face, <paramref name="__deltaTime"/> further on.</summary>
        public void TickTurn(float __deltaTime)
        {
            _body.rotation = Quaternion.Slerp(_body.rotation, _facing, 1f - Mathf.Exp(-TurnSharpness * __deltaTime));
        }

        #endregion

        #region [ ===== Ground ===== ]

        /// <summary>
        /// The ground straight below <paramref name="__spot"/>, looked for from <paramref name="__top"/> down to
        /// <paramref name="__bottom"/> on <paramref name="__landsOn"/>: the highest of what it may land on there, robots,
        /// pogos and anyone it may go for left out. False with nothing there, or only ground too steep to stand on.
        /// </summary>
        public bool TryFindGround(Vector3 __spot, float __top, float __bottom, LayerMask __landsOn, out Vector3 __ground)
        {
            __ground = __spot;
            if (__top <= __bottom) return false;

            int __count = Physics.RaycastNonAlloc(new Vector3(__spot.x, __top, __spot.z), Vector3.down, _groundHits, __top - __bottom,
                                                  __landsOn, QueryTriggerInteraction.Ignore);

            float __nearest = float.PositiveInfinity;
            Vector3 __normal = Vector3.up;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = _groundHits[__i];
                if (__hit.collider == null || __hit.distance >= __nearest || !IsGround(__hit.collider)) continue;

                __nearest = __hit.distance;
                __ground = __hit.point;
                __normal = __hit.normal;
            }

            return !float.IsPositiveInfinity(__nearest) && __normal.y >= FlatEnough;
        }

        /// <summary>The ground straight below it, when it is in the air: more than half a metre down.</summary>
        public bool TryFindGroundBelow(LayerMask __landsOn, out Vector3 __ground)
        {
            Vector3 __at = _body.position;
            return TryFindGround(__at, __at.y + 1f, __at.y - GroundLookBelow, __landsOn, out __ground) && __ground.y < __at.y - 0.5f;
        }

        /// <summary>Whether <paramref name="__collider"/> is ground to land on: not this pogo or another, not a robot, not anyone it may go for.</summary>
        private bool IsGround(Collider __collider)
        {
            if (__collider.transform.IsChildOf(_body)) return false;
            if (__collider.GetComponentInParent<OctoRobotPogo>() != null) return false;
            if (__collider.GetComponentInParent<OctoRobot>() != null) return false;
            return __collider.GetComponentInParent<IPogoTarget>() == null;
        }

        /// <summary>How far its body reaches out from its middle, across: the furthest its solid colliders reach, as grown.</summary>
        private float MeasureBodyRadius()
        {
            float __radius = 0f;
            Vector3 __middle = _body.position;
            for (int __i = 0; __i < _colliders.Length; __i++)
            {
                Collider __collider = _colliders[__i];
                if (__collider == null || __collider.isTrigger) continue;

                Bounds __bounds = __collider.bounds;
                __radius = Mathf.Max(__radius, Mathf.Abs(__bounds.min.x - __middle.x), Mathf.Abs(__bounds.max.x - __middle.x),
                                     Mathf.Abs(__bounds.min.z - __middle.z), Mathf.Abs(__bounds.max.z - __middle.z));
            }

            return Mathf.Max(1f, __radius);
        }

        #endregion
    }
}
