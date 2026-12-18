using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// Movement half of the old Arena.AnimationParameters.UpdateAnimator plus Arena.LeaningInput: feeds locomotion,
    /// turning, crouch/run and leaning parameters to the arms Animator from the character's real state.
    /// </summary>
    public class PlayerArmsAnimator : MonoBehaviour
    {
        [SerializeField] private Animator characterAnimator;
        [SerializeField] private PlayerCharacterController character;
        [SerializeField] private PlayerWeaponController weapons;

        [Tooltip("Determines how smooth the turning animation is.")]
        [SerializeField] private float dampTimeTurning = 0.4f;
        [Tooltip("Determines how smooth the locomotion blendspace is.")]
        [SerializeField] private float dampTimeLocomotion = 0.15f;
        [Tooltip("Lean amount applied automatically while wall running (towards the open side).")]
        [Range(0f, 1f)] [SerializeField] private float wallRunLean = 1f;

        private float leanInput;

        /// <summary>Manual lean (-1 left .. 1 right), from the Lean input.</summary>
        public void SetLeanInput(float value) => leanInput = Mathf.Clamp(value, -1f, 1f);

        private void Update()
        {
            if (characterAnimator == null || character == null || weapons == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            Vector2 axisMovement = weapons.GetInputMovement();
            Vector2 axisLook = weapons.GetInputLook();

            // Leaning forward when moving forward.
            characterAnimator.SetFloat(AHashes.LeaningForward, Mathf.Clamp01(axisMovement.y), 0.5f, deltaTime);

            // Absolute movement (aiming movement uses this rather than per-axis values).
            float movementValue = Mathf.Clamp01(Mathf.Abs(axisMovement.x) + Mathf.Abs(axisMovement.y));
            characterAnimator.SetFloat(AHashes.Movement, movementValue, dampTimeLocomotion, deltaTime);
            characterAnimator.SetFloat(AHashes.Turning, Mathf.Abs(axisLook.x), dampTimeTurning, deltaTime);
            characterAnimator.SetFloat(AHashes.Horizontal, axisMovement.x, dampTimeLocomotion, deltaTime);
            characterAnimator.SetFloat(AHashes.Vertical, axisMovement.y, dampTimeLocomotion, deltaTime);

            // Locomotion only plays while grounded (and not while sliding or hanging).
            bool playLocomotion = character.IsPlayerGrounded() && !character.IsSliding;
            characterAnimator.SetFloat("Play Rate Locomotion", playLocomotion ? 1.0f : 0.0f, 0.2f, deltaTime);
            characterAnimator.SetFloat(AHashes.PlayRateLocomotionForward, character.GetMultiplierForward(), 0.2f, deltaTime);
            characterAnimator.SetFloat(AHashes.PlayRateLocomotionSideways, character.GetMultiplierSideways(), 0.2f, deltaTime);
            characterAnimator.SetFloat(AHashes.PlayRateLocomotionBackwards, character.GetMultiplierBackwards(), 0.2f, deltaTime);

            characterAnimator.SetBool(AHashes.Running, weapons.IsRunning());
            characterAnimator.SetBool(AHashes.Crouching, character.IsCrouching);

            // Leaning: wall running leans away from the wall, like the old PlayerWallRun did through LeaningInput.
            float lean = character.IsWallRunning ? -character.WallRunSide * wallRunLean : leanInput;
            characterAnimator.SetFloat(AHashes.LeaningInput, lean);
            characterAnimator.SetBool(AHashes.Leaning, lean != 0f);
        }
    }
}
