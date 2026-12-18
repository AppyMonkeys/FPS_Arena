using System.Collections.Generic;
using UnityEngine;

namespace KinematicCharacterController.Examples
{
    /// <summary>
    /// A standard third-person orbit camera: yaw and pitch are measured against WORLD up (not the character's own
    /// up), and the camera is held at a fixed distance behind the target except where geometry is in the way.
    ///
    /// Obstacle avoidance is a simple spring arm: every frame, sweep a sphere from the pivot toward the desired
    /// camera position and stop at the first thing that blocks it. Both directions - pulling in when something
    /// gets in the way, springing back out the moment it clears - are immediate. There is no easing, no tolerance
    /// window, and no swinging around obstacles to find a clearer angle; if the shot is blocked, the camera just
    /// gets closer, the way most third-person games handle it.
    /// </summary>
    public class OctoKinematicCharacterCamera : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("The transform the camera orbits and looks at.")]
        [SerializeField] private Transform _followTransform;
        [Tooltip("Height above the follow target's pivot the camera aims at (e.g. chest instead of feet).")]
        public float TargetHeightOffset = 1.5f;

        [Header("Distance")]
        public float DefaultDistance = 6f;
        public float MinDistance = 1f;
        public float MaxDistance = 10f;
        [Tooltip("How fast scroll/zoom input changes the desired distance, in metres/sec.")]
        public float ZoomSpeed = 5f;

        [Header("Rotation")]
        public bool InvertX = false;
        public bool InvertY = false;
        [Tooltip("Degrees/sec of yaw and pitch per unit of input.")]
        public Vector2 RotationSpeed = new Vector2(180f, 180f);
        [Range(-89f, 89f)] public float MinPitch = -30f;
        [Range(-89f, 89f)] public float MaxPitch = 80f;
        public float DefaultPitch = 15f;

        [Header("Follow Smoothing")]
        [Tooltip("How tightly the camera's pivot tracks the target's position. Higher = snappier. This is ordinary follow smoothing, not obstacle avoidance, so it stays eased rather than instant.")]
        public float FollowSharpness = 20f;

        [Header("Obstacle Avoidance")]
        [Tooltip("Layers the camera collides with.")]
        public LayerMask ObstructionLayers = ~0;
        [Tooltip("Radius of the sphere swept between the pivot and the camera.")]
        public float CollisionRadius = 0.2f;
        [Tooltip("Clearance kept from any surface the camera stops against.")]
        public float CollisionPadding = 0.1f;
        [Tooltip("Colliders that never block the camera - the character's own capsule, water volumes, and so on.")]
        public List<Collider> IgnoredColliders = new List<Collider>();

        /// <summary>
        /// A body whose colliders never block the camera, set from outside every frame — the moving platform
        /// the character is riding. The platform underfoot shouldn't pull the camera in, and being a moving
        /// collider it is the thing most likely to make the arm shake. Null for none.
        /// </summary>
        public Rigidbody IgnoredRigidbody { get; set; }

        [Header("Debug")]
        public bool DrawGizmos;

        /// <summary>The camera's own transform, cached for convenience.</summary>
        public Transform Transform { get; private set; }
        public Transform FollowTransform => _followTransform;

        /// <summary>Camera-relative forward, flattened to the horizontal plane. What "forward" means for movement input.</summary>
        public Vector3 PlanarDirection { get; private set; } = Vector3.forward;

        /// <summary>What the player's zoom has asked for, before obstacle avoidance has a say.</summary>
        public float TargetDistance { get; private set; }

        /// <summary>Where the camera actually sits right now, after obstacle avoidance.</summary>
        public float CurrentDistance { get; private set; }

        /// <summary>
        /// True while an external switcher (see OctoCameraSwitcher) is blending this camera against another camera
        /// system, such as a Cinemachine free-look rig. While true, <see cref="UpdateWithInputWithWorldUp"/> does
        /// nothing, so player input can't fight the blend or drag this camera's transform out from under it.
        /// </summary>
        public bool SwitchingCamera { get; set; }

        /// <summary>
        /// True while the player's look and zoom input is to be ignored: the camera keeps the angle and distance it has
        /// and goes on following its target. Set from outside for a time the player has no control at all, as the robot
        /// level does while the robot being driven is destroyed and coming back, the way the game's own character has
        /// its camera input off from its death until its respawn has played. Nothing sets it in the Octopus lab. Unlike
        /// <see cref="SwitchingCamera"/>, the camera still moves with its target, and code can still turn it.
        /// </summary>
        public bool LookInputLocked { get; set; }

        /// <summary>
        /// How fast the player's look input turns the camera, against <see cref="RotationSpeed"/>: 1 as set, 0.6 at 60% of
        /// it. Set from outside for a time the look is to be slower, as the robot level does while its hammer is aimed
        /// (OctopusRobotPilot, from the hammer settings' Look Sensitivity Decrease), and put back to 1 after. Nothing sets
        /// it in the Octopus lab.
        /// </summary>
        public float LookSpeedScale { get; set; } = 1f;

        /// <summary>
        /// How far back the camera sits, against <see cref="TargetDistance"/>: 1 where the zoom has it, 1.15 at 15% further
        /// back. On top of the zoom and its limits, and ahead of obstacle avoidance, so a wall still pulls the camera in.
        /// Set from outside for a time the view is to pull back, as the robot level does while its robot glides on its
        /// jetpack (OctopusRobotPilot, from the jetpack settings' Zoom Out), and put back to 1 after. Nothing sets it in the
        /// Octopus lab.
        /// </summary>
        public float DistanceScale { get; set; } = 1f;

        /// <summary>
        /// How much higher the point the camera looks at is, and so the camera with it, in metres, on top of
        /// <see cref="TargetHeightOffset"/>. Set from outside for a time the view is to rise, as the robot level does while
        /// its robot glides on its jetpack (OctopusRobotPilot, from the jetpack settings' Raise Camera), and put back to 0
        /// after. Nothing sets it in the Octopus lab.
        /// </summary>
        public float HeightLift { get; set; }

        /// <summary>The height over the followed point the camera looks at: <see cref="TargetHeightOffset"/> plus <see cref="HeightLift"/>.</summary>
        public float PivotHeight => TargetHeightOffset + HeightLift;

        /// <summary>
        /// How fast the camera turns round after the way its target faces, by itself, in degrees a second: at that speed
        /// while the target faces anywhere from side-on round to back towards the camera, easing off as it comes round
        /// behind the target. Not while the player turns it by hand. Set from outside with <see cref="AutoTurnFacing"/>, as
        /// the robot level does while its robot glides on its jetpack (OctopusRobotPilot, from the jetpack settings'
        /// Auto-Rotate Camera), and put back to 0 after. 0: never. Nothing sets it in the Octopus lab. Whatever steers by
        /// the camera has to hold its way while it turns (see <see cref="AutoTurned"/>), or the target turns on with it
        /// and the camera never gets behind.
        /// </summary>
        public float AutoTurnSpeed { get; set; }

        /// <summary>The way the target faces, for <see cref="AutoTurnSpeed"/>. Only its level part counts.</summary>
        public Vector3 AutoTurnFacing { get; set; }

        /// <summary>
        /// How far the camera has turned by itself after its target (see <see cref="AutoTurnSpeed"/>), in degrees round to
        /// the right, added up since it woke: the turns the player made by hand are not in it. Something that steers by
        /// the camera takes the difference over a stretch, to keep steering the way it was while the camera came round.
        /// </summary>
        public float AutoTurned { get; private set; }

        private const float MinCollisionDistance = 0.1f; // never collapse the camera all the way onto the pivot
        private const float AutoTurnLookDeadZone = 0.001f; // look input under this is no turning by hand

        private float _yaw;
        private float _pitch;
        private Vector3 _currentPivotPosition;
        private bool _hasFollowTransform;
        private bool _snapNextUpdate;

        private const int MaxObstructions = 16;
        private readonly RaycastHit[] _obstructions = new RaycastHit[MaxObstructions];

        void Awake()
        {
            Transform = transform;
            TargetDistance = DefaultDistance;
            CurrentDistance = DefaultDistance;
            _pitch = DefaultPitch;

            if (_followTransform != null)
                SetFollowTransform(_followTransform);
        }

        /// <summary>Sets (or replaces) the transform the camera orbits. Snaps behind it immediately.</summary>
        public void SetFollowTransform(Transform t)
        {
            _followTransform = t;
            if (_followTransform == null)
            {
                _hasFollowTransform = false;
                return;
            }

            _currentPivotPosition = _followTransform.position;
            _yaw = _followTransform.eulerAngles.y;
            _hasFollowTransform = true;
            _snapNextUpdate = true;
        }

        /// <summary>Restores distance and pitch to their defaults and re-centres yaw behind the target, all instantly.</summary>
        public void ResetCameraToDefault()
        {
            _pitch = DefaultPitch;
            TargetDistance = DefaultDistance;
            if (_followTransform != null)
                _yaw = _followTransform.eulerAngles.y;
            _snapNextUpdate = true;
        }

        /// <summary>Skips follow-position smoothing for one frame - useful right after a teleport or respawn.</summary>
        public void ImmediateReset()
        {
            _snapNextUpdate = true;
        }

        /// <summary>
        /// Turns the camera round to the right by this many degrees, at its next update, along with something that turns
        /// its target, as the robot level does while the player holds the gliding robot's stick to one side
        /// (OctopusRobotPilot). Not counted in <see cref="AutoTurned"/>, so whatever steers by the camera turns along with it.
        /// </summary>
        public void TurnAlong(float degrees)
        {
            _yaw += degrees;
        }

        /// <summary>
        /// Sets the orbit distance from code, within the camera's own limits - for something that needs the camera
        /// further back than the player's zoom left it, such as the octopus taking a seat in a robot. Raise
        /// <see cref="MaxDistance"/> first if the new distance is beyond it.
        /// </summary>
        public void SetTargetDistance(float distance)
        {
            TargetDistance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        }

        /// <summary>
        /// Takes over from another camera (e.g. a Cinemachine free-look rig) that was showing
        /// <paramref name="currentCameraT"/> a moment ago. Snaps straight to its pose, so there's no pop, and
        /// re-derives yaw, pitch and distance from it so free-look input resumes from wherever the other camera
        /// left off instead of jumping back to the default angle. Pair this with setting
        /// <see cref="SwitchingCamera"/> back to false once the caller is done blending.
        /// </summary>
        public void SwitchFromFreelookCamera(Transform currentCameraT)
        {
            Transform.SetPositionAndRotation(currentCameraT.position, currentCameraT.rotation);

            if (_followTransform != null)
            {
                _currentPivotPosition = _followTransform.position;
                _hasFollowTransform = true;

                Vector3 pivot = _currentPivotPosition + Vector3.up * TargetHeightOffset;
                float distance = Vector3.Distance(pivot, currentCameraT.position);
                if (distance > 0.0001f)
                    TargetDistance = Mathf.Clamp(distance, MinDistance, MaxDistance);
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(currentCameraT.forward, Vector3.up);
            if (flatForward.sqrMagnitude > 0.0001f)
            {
                _yaw = Mathf.Atan2(flatForward.x, flatForward.z) * Mathf.Rad2Deg;
                PlanarDirection = flatForward.normalized;
            }

            float pitch = currentCameraT.eulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
            _pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);

            _snapNextUpdate = true;
        }

        /// <param name="rotationInput">x = yaw input, y = pitch input, raw (roughly -1..1) before sensitivity.</param>
        public void UpdateWithInputWithWorldUp(float deltaTime, float zoomInput, Vector3 rotationInput)
        {
            if (SwitchingCamera || !_hasFollowTransform)
                return;

            // The player has no say while the look is locked (see LookInputLocked).
            if (LookInputLocked)
            {
                zoomInput = 0f;
                rotationInput = Vector3.zero;
            }

            // ---- look input, measured against WORLD up, always ------------------------------------------
            float lookScale = Mathf.Max(0f, LookSpeedScale);
            float yawDelta = rotationInput.x * RotationSpeed.x * lookScale * deltaTime * (InvertX ? -1f : 1f);
            float pitchDelta = rotationInput.y * RotationSpeed.y * lookScale * deltaTime * (InvertY ? -1f : 1f);

            _yaw += yawDelta;
            _pitch = Mathf.Clamp(_pitch - pitchDelta, MinPitch, MaxPitch);

            // ---- turning round after the way the target faces, by itself (see AutoTurnSpeed), never against the hand --
            if (Mathf.Abs(rotationInput.x) < AutoTurnLookDeadZone)
            {
                float autoTurn = AutoTurnStep(deltaTime);
                _yaw += autoTurn;
                AutoTurned += autoTurn;
            }

            // ---- zoom -------------------------------------------------------------------------------------
            TargetDistance = Mathf.Clamp(TargetDistance + zoomInput * ZoomSpeed * deltaTime, MinDistance, MaxDistance);

            // ---- follow position, smoothed (ordinary camera-lag smoothing, unrelated to obstacle avoidance) -
            _currentPivotPosition = _snapNextUpdate
                ? _followTransform.position
                : Vector3.Lerp(_currentPivotPosition, _followTransform.position, 1f - Mathf.Exp(-Mathf.Max(0.01f, FollowSharpness) * deltaTime));

            Vector3 pivot = _currentPivotPosition + Vector3.up * PivotHeight;
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 direction = rotation * Vector3.back;

            Vector3 flatForward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            if (flatForward.sqrMagnitude > 0.0001f)
                PlanarDirection = flatForward.normalized;

            // ---- obstacle avoidance: sweep the arm, stop at the first thing in the way, instantly --------
            CurrentDistance = ResolveClearDistance(pivot, direction, TargetDistance * Mathf.Max(0f, DistanceScale));

            Vector3 position = pivot + direction * CurrentDistance;
            Transform.SetPositionAndRotation(position, rotation);

            _snapNextUpdate = false;
        }

        /// <summary>
        /// How far the camera turns this frame after the way its target faces (see <see cref="AutoTurnSpeed"/>): that speed
        /// in full while the target faces side-on or further round towards the camera, and within the last quarter turn that
        /// speed times the sine of the angle between the two, so it eases in behind the target, never past the way it faces.
        /// With the target facing straight at the camera, it goes round whichever way that angle says.
        /// </summary>
        private float AutoTurnStep(float deltaTime)
        {
            if (AutoTurnSpeed <= 0f)
                return 0f;

            Vector3 facing = Vector3.ProjectOnPlane(AutoTurnFacing, Vector3.up);
            if (facing.sqrMagnitude < 0.0001f)
                return 0f;

            float offset = Mathf.DeltaAngle(_yaw, Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg);
            float share = Mathf.Abs(offset) >= 90f ? 1f : Mathf.Sin(Mathf.Abs(offset) * Mathf.Deg2Rad);
            float step = Mathf.Sign(offset) * AutoTurnSpeed * share * deltaTime;
            return Mathf.Abs(step) > Mathf.Abs(offset) ? offset : step;
        }

        /// <summary>
        /// How far along <paramref name="direction"/> the camera may travel from <paramref name="pivot"/> before
        /// something blocks it, clamped to <paramref name="desiredDistance"/>. A plain sphere sweep - no easing,
        /// no budget, no swinging to another angle - because the point of a spring arm is that it answers a
        /// blocked shot the same frame the shot gets blocked.
        /// </summary>
        private float ResolveClearDistance(Vector3 pivot, Vector3 direction, float desiredDistance)
        {
            float clear = desiredDistance;

            int count = Physics.SphereCastNonAlloc(
                pivot, CollisionRadius, direction, _obstructions, desiredDistance,
                ObstructionLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                float distance = _obstructions[i].distance;
                if (distance >= clear)
                    continue;
                if (IsIgnored(_obstructions[i].collider))
                    continue;

                clear = distance;
            }

            if (clear < desiredDistance)
                clear = Mathf.Max(MinCollisionDistance, clear - CollisionPadding);

            return clear;
        }

        private bool IsIgnored(Collider candidate)
        {
            if (IgnoredRigidbody != null && candidate.attachedRigidbody == IgnoredRigidbody)
                return true;

            for (int i = 0; i < IgnoredColliders.Count; i++)
                if (IgnoredColliders[i] == candidate)
                    return true;
            return false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!DrawGizmos || !Application.isPlaying || !_hasFollowTransform)
                return;

            Vector3 pivot = _currentPivotPosition + Vector3.up * PivotHeight;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(pivot, 0.1f);

            Gizmos.color = CurrentDistance < TargetDistance * Mathf.Max(0f, DistanceScale) - 0.01f ? Color.red : Color.green;
            Gizmos.DrawLine(pivot, Transform.position);
            Gizmos.DrawWireSphere(Transform.position, CollisionRadius);
        }
#endif
    }
}