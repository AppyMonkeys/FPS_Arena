using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Goes on the Leap state of the robot's Animator Controller and says where the moments of its clip are, in seconds
    /// from the clip's start. The clip is the robot's jump, whole: standing, the crouch, the spring off the ground, the
    /// hang in the air with its legs drawn up, the landing, sunk onto its legs, and standing again.
    /// <para>
    /// The Leap state plays nothing by itself: its place in the clip is set by a float (LeapTime), every frame, by the
    /// leap that is under way (<see cref="OctoRobotLeap"/>). That is what lets one clip, a jump of about a third of a
    /// second, serve a leap of any length: the crouch is stretched over the wind-up, the hang over however long the
    /// robot is in the air, and the getting up over the recover time; the spring, and the legs reaching down for the
    /// ground, play as they were made. These moments are what it stretches between.
    /// </para>
    /// <para>
    /// Measured from the clip by Tools > Octopus Robot > Add Leap, from how high its hips are and how far its feet rise:
    /// run it again after the clip is changed, or set them here by eye.
    /// </para>
    /// </summary>
    public class OctoRobotLeapStateBehaviour : StateMachineBehaviour
    {
        #region [ ===== Constants ===== ]

        // As measured on the yellow robot's jump (OctoRobot_Jump, 39 frames at 30 a second), and what a state starts with.
        public const float DefaultClipLength = 1.3f;
        public const float DefaultCrouched = 0.4f;
        public const float DefaultTakeOff = 0.5f;
        public const float DefaultAirFrom = 0.667f;
        public const float DefaultAirTo = 0.8f;
        public const float DefaultTouchDown = 0.867f;
        public const float DefaultSunk = 1.033f;

        #endregion

        #region [ ===== Settings ===== ]

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("How long the clip is, in seconds.")]
        [MinValue(0.1)] private float _clipLength = DefaultClipLength;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("Where in the clip the robot is crouched as low as it goes, ready to spring: the wind-up is stretched from " +
                 "the clip's start to here.")]
        [MinValue(0)] private float _crouched = DefaultCrouched;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("Where its feet leave the ground: the last moment its soles are still down. The robot is launched here.")]
        [MinValue(0)] private float _takeOff = DefaultTakeOff;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("From where it hangs in the air, its legs drawn up...")]
        [MinValue(0)] private float _airFrom = DefaultAirFrom;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("...to where: the last moment before its legs reach down for the ground. The time in the air is stretched " +
                 "between these two.")]
        [MinValue(0)] private float _airTo = DefaultAirTo;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("Where its soles are back on the ground. The clip is here as the robot lands.")]
        [MinValue(0)] private float _touchDown = DefaultTouchDown;

        [SerializeField]
        [SuffixLabel("s", true)]
        [Tooltip("Until where it stays sunk onto its legs after landing, before it rises: the getting up is stretched from " +
                 "here to the clip's end.")]
        [MinValue(0)] private float _sunk = DefaultSunk;

        #endregion

        #region [ ===== Properties ===== ]

        public float ClipLength => _clipLength;
        public float Crouched => _crouched;
        public float TakeOff => _takeOff;
        public float AirFrom => _airFrom;
        public float AirTo => _airTo;
        public float TouchDown => _touchDown;
        public float Sunk => _sunk;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Sets every moment at once, each no earlier than the one before: for the tool that measures them.</summary>
        public void Set(float __clipLength, float __crouched, float __takeOff, float __airFrom, float __airTo, float __touchDown, float __sunk)
        {
            _clipLength = Mathf.Max(0.1f, __clipLength);
            _crouched = Mathf.Clamp(__crouched, 0f, _clipLength);
            _takeOff = Mathf.Clamp(__takeOff, _crouched, _clipLength);
            _airFrom = Mathf.Clamp(__airFrom, _takeOff, _clipLength);
            _airTo = Mathf.Clamp(__airTo, _airFrom, _clipLength);
            _touchDown = Mathf.Clamp(__touchDown, _airTo, _clipLength);
            _sunk = Mathf.Clamp(__sunk, _touchDown, _clipLength);
        }

        #endregion
    }
}
