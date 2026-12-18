using UnityEngine;

namespace Arena.Refactor.Enemies
{
    /// <summary>
    /// Turns one bone (e.g. the spine) after animation so the gun's <see cref="_aimTransform"/> points at the target
    /// given by <see cref="SetTarget"/>. Blends in while there is a target and back out without one, and eases off
    /// when the target is far outside the gun's natural direction or very close.
    /// </summary>
    public class EnemyAimIK : MonoBehaviour
    {
        [Tooltip("Points along its forward (the gun's fire point).")]
        [SerializeField] private Transform _aimTransform;
        [Tooltip("The bone that is turned to aim (e.g. the spine).")]
        [SerializeField] private Transform _bone;
        [Tooltip("More iterations converge more precisely on the target.")]
        [SerializeField] private int _iterations = 10;
        [Tooltip("Beyond this angle from the animated aim, the aim eases back towards the animation.")]
        [SerializeField] private float _angleLimit = 90f;
        [Tooltip("Closer than this to the target, the aim eases back towards the animation.")]
        [SerializeField] private float _distanceLimit = 1.5f;
        [Tooltip("How fast aiming blends in and out (weight per second).")]
        [SerializeField] private float _blendSpeed = 5f;

        private Vector3? _targetPoint;
        private float _weight;

        /// <summary>The point to aim at, or null to stop aiming.</summary>
        public void SetTarget(Vector3? __point)
        {
            _targetPoint = __point;
        }

        private void LateUpdate()
        {
            _weight = Mathf.MoveTowards(_weight, _targetPoint.HasValue ? 1f : 0f, _blendSpeed * Time.deltaTime);
            if (_weight <= 0f || _aimTransform == null || _bone == null || !_targetPoint.HasValue)
            {
                return;
            }

            Vector3 __goal = LimitedGoal(_targetPoint.Value);
            for (int i = 0; i < _iterations; i++)
            {
                Quaternion __turn = Quaternion.FromToRotation(_aimTransform.forward, __goal - _aimTransform.position);
                _bone.rotation = Quaternion.Slerp(Quaternion.identity, __turn, _weight) * _bone.rotation;
            }
        }

        /// <summary>The target, pulled back towards the animated aim when it is too far off-axis or too close.</summary>
        private Vector3 LimitedGoal(Vector3 __target)
        {
            Vector3 __toTarget = __target - _aimTransform.position;
            Vector3 __aim = _aimTransform.forward;
            float __blendOut = 0f;

            float __angle = Vector3.Angle(__toTarget, __aim);
            if (__angle > _angleLimit)
            {
                __blendOut += (__angle - _angleLimit) / 50f;
            }
            float __distance = __toTarget.magnitude;
            if (__distance < _distanceLimit)
            {
                __blendOut += _distanceLimit - __distance;
            }

            return _aimTransform.position + Vector3.Slerp(__toTarget, __aim, Mathf.Clamp01(__blendOut));
        }
    }
}
