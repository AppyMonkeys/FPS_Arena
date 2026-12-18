using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>What a robot's stomp states report to: the component beside the Animator that turns the frame a foot comes down on into a stomp.</summary>
    public interface IRobotStompFrameReceiver
    {
        #region [ ===== Members ===== ]

        /// <summary>The stomping foot has come down: the right one with <paramref name="__right"/>, else the left.</summary>
        void OnStompHitFrame(bool __right);

        #endregion
    }

    /// <summary>
    /// Goes on the two stomp states of the robot's Animator Controller and reports the frame the stomping foot
    /// comes down on, once each time the state is entered. Like the punch states (see
    /// <see cref="OctoRobotPunchStateBehaviour"/>), a point in the state's normalised time rather than an
    /// animation event, because the clips are copied out of the model file by a tool.
    /// <para>
    /// The hit time is measured from the clip by Tools > Octopus Robot > Add Stomps: the first frame after the
    /// foot's highest point at which it is back down. So is the lift time, the last frame before it at which
    /// the foot is still down: an NPC robot is carried forward between the two (see OctoRobotNpcBrain).
    /// </para>
    /// </summary>
    public class OctoRobotStompStateBehaviour : StateMachineBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>The hit and lift times for a state without this behaviour, and this behaviour's own to start with.</summary>
        public const float DefaultHitTime = 0.62f;
        public const float DefaultLiftTime = 0.22f;

        #endregion

        #region [ ===== Settings ===== ]

        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("Where in the clip the stomping foot comes down, as a fraction of it: 0 is the first frame, 1 the last.")]
        private float _hitTime = DefaultHitTime;

        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("Where in the clip the stomping foot leaves the ground, as a fraction of it. An NPC robot jumping " +
                 "to stomp is carried over the ground from here until the hit time.")]
        private float _liftTime = DefaultLiftTime;

        [SerializeField]
        [Tooltip("On for the right foot's stomp, off for the left's.")]
        private bool _right;

        #endregion

        #region [ ===== Properties ===== ]

        public float HitTime => _hitTime;
        public float LiftTime => _liftTime;
        public bool IsRight => _right;

        #endregion

        #region [ ===== Private State ===== ]

        private bool _landed;

        private IRobotStompFrameReceiver _receiver;
        private bool _receiverLookedFor;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        public override void OnStateEnter(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            _landed = false;
        }

        public override void OnStateUpdate(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            if (_landed || __stateInfo.normalizedTime < _hitTime) return;

            // Cut short on its way out (a stagger, a death): the foot never came down.
            if (__animator.IsInTransition(__layerIndex) &&
                __animator.GetNextAnimatorStateInfo(__layerIndex).fullPathHash != __stateInfo.fullPathHash &&
                __stateInfo.normalizedTime < 0.9f)
            {
                return;
            }

            _landed = true;
            IRobotStompFrameReceiver __receiver = GetReceiver(__animator);
            if (__receiver != null) __receiver.OnStompHitFrame(_right);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Looked up once per Animator: each Animator gets its own copy of this behaviour.</summary>
        private IRobotStompFrameReceiver GetReceiver(Animator __animator)
        {
            if (!_receiverLookedFor)
            {
                _receiverLookedFor = true;
                _receiver = __animator.GetComponent<IRobotStompFrameReceiver>();
            }

            return _receiver;
        }

        #endregion
    }
}
