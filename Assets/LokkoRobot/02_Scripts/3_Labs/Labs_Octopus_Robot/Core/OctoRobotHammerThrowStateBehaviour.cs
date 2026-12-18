using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>The two moments of the hammer's throw that its states report (see <see cref="OctoRobotHammerThrowStateBehaviour"/>).</summary>
    public enum HammerThrowMoment
    {
        /// <summary>The hammer leaves the hand: in the HammerThrow state, where the arm snaps forward.</summary>
        Release,

        /// <summary>The hammer comes back into the hand: in the HammerRecall state, where the arm is about to recoil with it.</summary>
        Catch
    }

    /// <summary>
    /// Goes on the HammerThrow and HammerRecall states of the robot's Animator Controller (Upper Body layer) and reports the
    /// moment the hammer leaves the hand, or comes back into it, once each time the state is entered, to the robot's
    /// <see cref="OctoRobotHammerThrow"/>. Like the power slam's (see <see cref="OctoRobotHammerSlamStateBehaviour"/>), a point
    /// in the state's normalised time rather than an animation event, because the clips are copied out of the model file by a
    /// tool: Tools > Octopus Robot > Add Hammer puts it on the states and sets its moment, its time and the clip's length,
    /// which the throw reads to time the hammer's way back so that it reaches the hand on the catch frame.
    /// </summary>
    public class OctoRobotHammerThrowStateBehaviour : StateMachineBehaviour
    {
        #region [ ===== Settings ===== ]

        [SerializeField]
        [Tooltip("Which moment this state reports: Release in HammerThrow, Catch in HammerRecall.")]
        private HammerThrowMoment _moment = HammerThrowMoment.Release;

        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("Where in the clip the moment is, as a fraction of it: 0 is the first frame, 1 the last.")]
        private float _time;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("How long the state's clip is, at a pace of 1: set by the tool with the time, for the throw to know how long " +
                 "after the state starts the moment comes.")]
        [MinValue(0)]
        private float _clipSeconds;

        #endregion

        #region [ ===== Properties ===== ]

        public HammerThrowMoment Moment => _moment;

        /// <summary>Where in the clip the moment is, as a fraction of it.</summary>
        public float Time => _time;

        /// <summary>How long after the state starts the moment comes, in seconds at a pace of 1.</summary>
        public float Seconds => _time * _clipSeconds;

        #endregion

        #region [ ===== Private State ===== ]

        private bool _reported;

        private OctoRobotHammerThrow _receiver;
        private bool _receiverLookedFor;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        public override void OnStateEnter(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            _reported = false;
        }

        public override void OnStateUpdate(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            if (_reported || __stateInfo.normalizedTime < _time) return;

            // Cut short on its way out (a stagger, a death): the moment never came.
            if (__animator.IsInTransition(__layerIndex) &&
                __animator.GetNextAnimatorStateInfo(__layerIndex).fullPathHash != __stateInfo.fullPathHash &&
                __stateInfo.normalizedTime < 0.9f)
            {
                return;
            }

            _reported = true;
            OctoRobotHammerThrow __receiver = GetReceiver(__animator);
            if (__receiver != null) __receiver.Reached(_moment);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Looked up once per Animator: each Animator gets its own copy of this behaviour. The throw is on the robot's object, above the model's Animator.</summary>
        private OctoRobotHammerThrow GetReceiver(Animator __animator)
        {
            if (!_receiverLookedFor)
            {
                _receiverLookedFor = true;
                _receiver = __animator.GetComponentInParent<OctoRobotHammerThrow>();
            }

            return _receiver;
        }

        #endregion
    }
}
