using FMODUnity;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Plays the robot's local activation and deactivation sounds, from emitters on the robot so they are heard where
    /// it stands: activation when a pilot boards it (and, if set, when it respawns), deactivation when the pilot gets
    /// out and leaves it standing. The same moments <see cref="OctoRobotEffects"/> plays its activation steam on.
    /// </summary>
    [AddComponentMenu("Octo Robot/Octo Robot Activation Audio")]
    public sealed class OctoRobotActivationAudio : MonoBehaviour
    {
        [Tooltip("Played when the robot activates.")]
        [SerializeField] private StudioEventEmitter _activationEmitter;

        [Tooltip("Played when the robot deactivates: the pilot got out and left it parked.")]
        [SerializeField] private StudioEventEmitter _deactivationEmitter;

        [Tooltip("Whether a respawn plays the activation sound too, as it plays the activation effect.")]
        [SerializeField] private bool _activateOnRespawn = true;

        private OctoRobot _robot;

        private void Awake() => _robot = GetComponentInParent<OctoRobot>();

        private void OnEnable()
        {
            if (_robot == null) return;
            _robot.Activated += HandleActivated;
            _robot.Respawned += HandleRespawned;
            _robot.InputReleased += HandleInputReleased;
        }

        private void OnDisable()
        {
            if (_robot == null) return;
            _robot.Activated -= HandleActivated;
            _robot.Respawned -= HandleRespawned;
            _robot.InputReleased -= HandleInputReleased;
        }

        private void HandleActivated(OctoRobot __robot) => Play(_activationEmitter, _deactivationEmitter);

        private void HandleRespawned(OctoRobot __robot)
        {
            if (_activateOnRespawn) Play(_activationEmitter, _deactivationEmitter);
        }

        private void HandleInputReleased(OctoRobot __robot)
        {
            // Let go of in any other way (dying, vanishing), it does not power down.
            if (__robot.State == RobotState.Parked) Play(_deactivationEmitter, _activationEmitter);
        }

        /// <summary>Plays <paramref name="__emitter"/>, cutting <paramref name="__other"/> short if it still plays.</summary>
        private static void Play(StudioEventEmitter __emitter, StudioEventEmitter __other)
        {
            if (__other != null && __other.IsPlaying()) __other.Stop();
            if (__emitter != null && !__emitter.EventReference.IsNull) __emitter.Play();
        }
    }
}
