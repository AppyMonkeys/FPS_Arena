using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Goes on the HammerSlam state of the robot's Animator Controller (Upper Body layer) and reports the frame the hammer's
    /// head comes down on the ground, once each time the state is entered, to the robot's <see cref="OctoRobotHammerSlam"/>.
    /// Like the stomp states (see <see cref="OctoRobotStompStateBehaviour"/>), a point in the state's normalised time rather
    /// than an animation event, because the clips are copied out of the model file by a tool: Tools > Octopus Robot > Add
    /// Hammer puts it on the state and sets its time (the first frame at which the head is down: frame 27 of the hammer
    /// file's slam take's 34).
    /// </summary>
    public class OctoRobotHammerSlamStateBehaviour : StateMachineBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>The land time this behaviour starts with: frame 27 of the hammer file's slam take, of its 34.</summary>
        public const float DefaultLandTime = 27f / 34f;

        #endregion

        #region [ ===== Settings ===== ]

        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("Where in the clip the hammer's head comes down on the ground, as a fraction of it: 0 is the first frame, 1 the last.")]
        private float _landTime = DefaultLandTime;

        #endregion

        #region [ ===== Properties ===== ]

        public float LandTime => _landTime;

        #endregion

        #region [ ===== Private State ===== ]

        private bool _landed;

        private OctoRobotHammerSlam _receiver;
        private bool _receiverLookedFor;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        public override void OnStateEnter(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            _landed = false;
        }

        public override void OnStateUpdate(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            if (_landed || __stateInfo.normalizedTime < _landTime) return;

            // Cut short on its way out (a stagger, a death): the head never came down.
            if (__animator.IsInTransition(__layerIndex) &&
                __animator.GetNextAnimatorStateInfo(__layerIndex).fullPathHash != __stateInfo.fullPathHash &&
                __stateInfo.normalizedTime < 0.9f)
            {
                return;
            }

            _landed = true;
            OctoRobotHammerSlam __receiver = GetReceiver(__animator);
            if (__receiver != null) __receiver.Land();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Looked up once per Animator: each Animator gets its own copy of this behaviour. The slam is on the robot's object, above the model's Animator.</summary>
        private OctoRobotHammerSlam GetReceiver(Animator __animator)
        {
            if (!_receiverLookedFor)
            {
                _receiverLookedFor = true;
                _receiver = __animator.GetComponentInParent<OctoRobotHammerSlam>();
            }

            return _receiver;
        }

        #endregion
    }
}
