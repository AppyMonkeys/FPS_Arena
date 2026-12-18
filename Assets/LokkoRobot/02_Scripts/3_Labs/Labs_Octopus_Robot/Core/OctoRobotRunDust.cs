using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The Coop Robot's walking dust, on one of these robots: the puffs of smoke off its feet while it walks or runs on
    /// the ground, as the Coop Robot's RunTrailParticle puts out while it moves on the ground. It goes on the copy of that
    /// effect itself, a child of the robot at its feet, which plays in the world so the dust stays behind as it walks on.
    /// <para>
    /// The copy is made for the robot at the coop robot level's NPC Size and is grown with the robot's
    /// <see cref="OctoRobot.Size"/>: this object's scale as made is for Size As Made, and goes up and down from there.
    /// </para>
    /// <para>
    /// It stays off on a robot whose settings ask for Footstep Dust and that has it (<see cref="OctoRobotFootstepDust"/>):
    /// a puff from the floor at each foot as it is put down, in place of this.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class OctoRobotRunDust : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Dust", "A copy of the Coop Robot's RunTrailParticle on this object")]
        [SuffixLabel("m/s × Size", true)]
        [Tooltip("It puts out dust while it goes faster than this over the ground, in metres a second for the robot as " +
                 "built (times its Size): standing, or turning on the spot, it puts out none.")]
        [MinValue(0)] private float _movingFrom = 1.5f;

        [SerializeField]
        [TitleGroup("Dust")]
        [Tooltip("The robot Size this object's scale is made for: the coop robot level's NPC robots, where the dust is as " +
                 "big as the Coop Robot's own. Bigger robots get bigger dust, smaller ones smaller.")]
        [MinValue(0.01)] private float _sizeAsMade = 1.287f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private ParticleSystem _dust;
        private Vector3 _scaleAsMade;

        /// <summary>Whether the robot has the footstep dust, which plays instead of this when its settings ask for it.</summary>
        private bool _hasFootstepDust;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether the robot's settings ask for a puff at each step instead (Footstep Dust), and it has that to play.</summary>
        private bool FootstepsInstead => _hasFootstepDust && _robot.Config != null && _robot.Config.footstepDust;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponentInParent<OctoRobot>();
            _dust = GetComponent<ParticleSystem>();
            _scaleAsMade = transform.localScale;
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Start()
        {
            if (_robot != null)
            {
                _robot.SizeChanged += HandleSizeChanged;
                _hasFootstepDust = _robot.GetComponentInChildren<OctoRobotFootstepDust>(true) != null;
            }

            FollowSize();
        }

        private void OnDestroy()
        {
            if (_robot != null) _robot.SizeChanged -= HandleSizeChanged;
        }

        /// <summary>
        /// On while it moves on the ground, off otherwise, and off while the footstep dust plays instead; the dust already
        /// out plays out where it is.
        /// </summary>
        private void Update()
        {
            OctoRobotMotor __motor = _robot != null ? _robot.Motor : null;
            bool __walking = __motor != null && !_robot.IsGone && __motor.IsGrounded &&
                             __motor.PlanarSpeed > _movingFrom * _robot.Size && !FootstepsInstead;

            if (__walking && !_dust.isEmitting) _dust.Play(true);
            else if (!__walking && _dust.isEmitting) _dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void FollowSize()
        {
            if (_robot != null) transform.localScale = _scaleAsMade * (_robot.Size / _sizeAsMade);
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleSizeChanged(OctoRobot __robot)
        {
            FollowSize();
        }

        #endregion
    }
}
