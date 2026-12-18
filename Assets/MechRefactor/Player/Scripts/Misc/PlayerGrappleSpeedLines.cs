using Arena.Refactor.UI;
using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// Shows the screen speed lines while the player is being pulled by the grappling hook: fades
    /// <see cref="SpeedLinesGraphic.Intensity"/> in when the Grappling state starts and out when it ends.
    /// Optionally the lines get stronger the faster the player moves.
    /// </summary>
    public class PlayerGrappleSpeedLines : MonoBehaviour
    {
        [SerializeField] private PlayerCharacterController _character;
        [SerializeField] private SpeedLinesGraphic _speedLines;

        [Tooltip("Intensity per second while fading in / out.")]
        [SerializeField] private float _fadeInSpeed = 6f;
        [SerializeField] private float _fadeOutSpeed = 3f;

        [Header("Speed")]
        [Tooltip("Scale the lines with speed while grappling. Off: full intensity whenever grappling.")]
        [SerializeField] private bool _scaleWithSpeed = true;
        [Tooltip("Speed (m/s) at which the lines reach full intensity.")]
        [SerializeField] private float _fullIntensitySpeed = 35f;
        [Tooltip("Intensity while grappling but barely moving.")]
        [Range(0f, 1f)]
        [SerializeField] private float _minimumIntensity = 0.35f;

        private float _intensity;

        private void Awake()
        {
            if (_character == null)
            {
                _character = GetComponentInParent<PlayerCharacterController>();
            }
            if (_speedLines != null)
            {
                _speedLines.enabled = true;
                _speedLines.Intensity = 0f;
            }
        }

        private void Update()
        {
            if (_character == null || _speedLines == null)
            {
                return;
            }

            float __target = 0f;
            if (_character.CurrentState == PlayerMovementState.Grappling)
            {
                __target = 1f;
                if (_scaleWithSpeed)
                {
                    float __speed01 = Mathf.Clamp01(_character.Velocity.magnitude / Mathf.Max(0.01f, _fullIntensitySpeed));
                    __target = Mathf.Lerp(_minimumIntensity, 1f, __speed01);
                }
            }

            float __rate = __target > _intensity ? _fadeInSpeed : _fadeOutSpeed;
            _intensity = Mathf.MoveTowards(_intensity, __target, __rate * Time.deltaTime);
            _speedLines.Intensity = _intensity;
        }
    }
}
