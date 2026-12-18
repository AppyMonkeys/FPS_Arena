using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>What a robot's punch states report to: the component beside the Animator that turns a hit frame into a hit.</summary>
    public interface IRobotPunchFrameReceiver
    {
        #region [ ===== Members ===== ]

        /// <summary>A fist has reached the point in its swing where it lands.</summary>
        void OnPunchHitFrame();

        /// <summary>
        /// The arms have started on a punch: the single punch or the looping one has been entered, or the looping
        /// one has come round to its start again.
        /// </summary>
        void OnPunchStarted();

        /// <summary>
        /// A fist is on its way in this frame: the stretch of the swing leading up to one of the hit times and a
        /// little past it. Called every frame of it, with a number that is the same all through one strike and
        /// different for the next, so each strike can land once on each thing it meets.
        /// </summary>
        void OnPunchStriking(int __strike);

        #endregion
    }

    /// <summary>
    /// Goes on both punch states of the robot's Animator Controller, the single punch and the looping one, and
    /// reports the frames a fist lands on. Each frame is a point in the state's normalised time, so it follows
    /// the clip if the state is sped up or slowed down, and there is no animation event to keep in step. It
    /// also reports each time a punch starts, which is how a press of the button is known to have been answered.
    /// <para>
    /// And it reports the strike round each hit time: from a share of the clip before it (never before the hit time
    /// that came before) to a share after it. A punch on another robot lands in that stretch, on the frame the drawn
    /// fist first meets the drawn robot (see OctoRobotCombat), not on the hit time itself.
    /// </para>
    /// <para>
    /// Done this way, rather than with events on the clips as the Coop Robot does, because the clips are copied
    /// out of the model file by a tool and would lose hand-placed events every time they were copied again.
    /// </para>
    /// </summary>
    public class OctoRobotPunchStateBehaviour : StateMachineBehaviour
    {
        #region [ ===== Settings ===== ]

        [FormerlySerializedAs("hitTimes")]
        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("Where in the clip a fist lands, as fractions of it: 0 is the first frame, 1 the last. In " +
                 "ascending order. The looping punch throws both fists each time round, so it has two.")]
        private float[] _hitTimes = { 0.3f };

        [FormerlySerializedAs("everyLoop")]
        [SerializeField]
        [Tooltip("On for the looping punch: every hit time lands again each time round. Off for the single " +
                 "punch, whose hit times land once each time the state is entered.")]
        private bool _everyLoop;

        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("How long before each hit time its strike starts, as a share of the clip: the fist coming in. Never " +
                 "before the hit time before it.")]
        private float _strikeLead = 0.3f;

        [SerializeField]
        [PropertyRange(0, 1)]
        [Tooltip("And how long after it the strike goes on, as a share of the clip: the fist at full stretch.")]
        private float _strikeTrail = 0.15f;

        #endregion

        #region [ ===== Static State ===== ]

        /// <summary>Hands out a fresh number to every state entry, across every robot.</summary>
        private static int _entries;

        #endregion

        #region [ ===== Private State ===== ]

        /// <summary>Which time round the clip is being counted, and how many of its hit times have landed.</summary>
        private int _pass = -1;
        private int _landedThisPass;

        /// <summary>This entry's number: the strikes it reports are numbered from it.</summary>
        private int _entry;

        private IRobotPunchFrameReceiver _receiver;
        private bool _receiverLookedFor;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        public override void OnStateEnter(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            _pass = -1;
            _landedThisPass = 0;

            // Wrapped long before it could ever matter: a number per entry, with room for 1000 strikes in each.
            _entries = (_entries + 1) % 1000000;
            _entry = _entries;

            IRobotPunchFrameReceiver __receiver = GetReceiver(__animator);
            if (__receiver != null) __receiver.OnPunchStarted();
        }

        public override void OnStateUpdate(Animator __animator, AnimatorStateInfo __stateInfo, int __layerIndex)
        {
            if (_hitTimes == null || _hitTimes.Length == 0) return;

            // On its way out to another state: the arms are already coming back, and the clip goes on playing
            // underneath for as long as the blend takes. A fist that reaches its hit time in there has nothing
            // behind it and does not count. (The looping punch's second fist comes up inside its blend to idle.)
            if (__animator.IsInTransition(__layerIndex) &&
                __animator.GetNextAnimatorStateInfo(__layerIndex).fullPathHash != __stateInfo.fullPathHash)
            {
                return;
            }

            float __time = __stateInfo.normalizedTime;

            // The whole part counts the times round a looping clip; a clip that does not loop only has pass 0.
            int __pass = _everyLoop ? Mathf.FloorToInt(__time) : 0;
            float __timeInPass = _everyLoop ? __time - __pass : __time;

            if (__pass != _pass)
            {
                // A new time round. Anything the last one had left to land is dropped rather than landing late.
                bool __cameRound = _pass >= 0;
                _pass = __pass;
                _landedThisPass = 0;

                // The first time round was reported when the state was entered.
                if (__cameRound)
                {
                    IRobotPunchFrameReceiver __started = GetReceiver(__animator);
                    if (__started != null) __started.OnPunchStarted();
                }
            }

            while (_landedThisPass < _hitTimes.Length && __timeInPass >= _hitTimes[_landedThisPass])
            {
                _landedThisPass++;

                IRobotPunchFrameReceiver __receiver = GetReceiver(__animator);
                if (__receiver != null) __receiver.OnPunchHitFrame();
            }

            int __strike = StrikeAt(__timeInPass);
            if (__strike >= 0)
            {
                IRobotPunchFrameReceiver __receiver = GetReceiver(__animator);
                if (__receiver != null) __receiver.OnPunchStriking(_entry * 1000 + (_pass % 100) * 10 + __strike);
            }
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Which hit time's strike <paramref name="__timeInPass"/> is in, or -1 for none. A strike runs from the lead
        /// before its hit time, but not from before the hit time ahead of it, to the trail after it, but not past the
        /// start of the next one's.
        /// </summary>
        private int StrikeAt(float __timeInPass)
        {
            for (int __i = 0; __i < _hitTimes.Length && __i < 10; __i++)
            {
                float __start = _hitTimes[__i] - _strikeLead;
                if (__i > 0) __start = Mathf.Max(__start, _hitTimes[__i - 1]);

                float __end = _hitTimes[__i] + _strikeTrail;
                if (__i + 1 < _hitTimes.Length) __end = Mathf.Min(__end, Mathf.Max(_hitTimes[__i], _hitTimes[__i + 1] - _strikeLead));

                if (__timeInPass >= __start && __timeInPass < __end) return __i;
            }

            return -1;
        }

        /// <summary>Looked up once per Animator: each Animator gets its own copy of this behaviour.</summary>
        private IRobotPunchFrameReceiver GetReceiver(Animator __animator)
        {
            if (!_receiverLookedFor)
            {
                _receiverLookedFor = true;
                _receiver = __animator.GetComponent<IRobotPunchFrameReceiver>();
            }

            return _receiver;
        }

        #endregion
    }
}
