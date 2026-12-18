using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The moving parts of the jetpack on the robot's back (the artist's Robot_Jet_Pack_Anims_Mesh), driven by the
    /// jetpack beside it (<see cref="OctoRobotJetpack"/>).
    /// <list type="bullet">
    /// <item>
    /// Its wings: open as it fires up, and folded again once it is back on the ground (after the settings' Fold After
    /// Landing). They stay open all the way down after a glide, let go or run dry. The artist's clips play them, on the
    /// model's own Animator (OctoRobot_Jetpack.controller: Closed, Opening, Open, Closing). Turned round half-way, the
    /// other clip is started from its point nearest the pose they are in (the clips' poses measured by Add Jetpack), so
    /// they go back from where they are rather than jumping. Not from the same share of it: both clips move them early on
    /// and then hold, so the same point of each is not the same pose. When the model has no opening and closing clips,
    /// Add Jetpack makes the controller a blend of its folded and open poses (an "Open" parameter, 0 to 1), and the wings
    /// are eased between them here over the settings' Blend Time instead.
    /// </item>
    /// <item>
    /// The fan on its back: turned from here, faster the faster the robot glides or climbs (the settings' Hover Spin up to
    /// Full Spin), kept turning on the way down after a glide, and run down to a stop once it lands. The fan is turned
    /// after the Animator has posed the model, whose clips hold it still.
    /// </item>
    /// </list>
    /// Both go at the robot's own pace (slower in water), and hold as they are while the game is paused. Its numbers are on
    /// the jetpack's settings (Effects, Wings And Fan). Wired up by Tools > Octopus Robot > Add Jetpack.
    /// </summary>
    [TypeInfoBox("The jetpack's wings and fan, driven by the jetpack beside it. Wired up by Tools > Octopus Robot > Add " +
                 "Jetpack; how fast is on the jetpack's settings (Effects, Wings And Fan).")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(OctoRobotJetpack))]
    public class OctoRobotJetpackRig : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [TitleGroup("Parts", "On the jetpack's model, under the Jetpack Mount")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The jetpack model's own Animator, playing the artist's clips: OctoRobot_Jetpack.controller, with the " +
                 "states Closed, Opening, Open and Closing.")]
        [SerializeField] private Animator _wings;

        [TitleGroup("Parts")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The fan on the jetpack's back (Robot_Jetpack_Turbo_Fan_Mesh), turned about its axle.")]
        [SerializeField] private Transform _fan;

        [TitleGroup("Parts")]
        [Tooltip("The fan's axle, in the fan's own axes, pointing out of the jetpack's back (behind the robot).")]
        [SerializeField] private Vector3 _fanAxle = Vector3.up;

        [FoldoutGroup("Wings Turning Round (measured by Add Jetpack)")]
        [ReadOnly, ChildGameObjectsOnly]
        [Tooltip("The bone the Opening and Closing clips turn (a wing's first bone): its turn now is matched against theirs.")]
        [SerializeField] private Transform _wingBone;

        [FoldoutGroup("Wings Turning Round (measured by Add Jetpack)")]
        [ReadOnly]
        [Tooltip("That bone's turn through the Opening clip, at even steps from its start to its end.")]
        [SerializeField] private Quaternion[] _openingTurns = Array.Empty<Quaternion>();

        [FoldoutGroup("Wings Turning Round (measured by Add Jetpack)")]
        [ReadOnly]
        [Tooltip("That bone's turn through the Closing clip, at even steps from its start to its end.")]
        [SerializeField] private Quaternion[] _closingTurns = Array.Empty<Quaternion>();

        #endregion

        #region [ ===== Constants ===== ]

        // The controller's states (Opening goes on to Open, and Closing to Closed, by themselves).
        private static readonly int ClosedState = Animator.StringToHash("Closed");
        private static readonly int OpeningState = Animator.StringToHash("Opening");
        private static readonly int ClosingState = Animator.StringToHash("Closing");

        /// <summary>The controller's parameter blending the folded (0) and open (1) poses, when the model has no opening and closing clips.</summary>
        private const string OpenParameterName = "Open";

        private static readonly int OpenParameter = Animator.StringToHash(OpenParameterName);

        /// <summary>
        /// With the settings' Spin Up and Run Down: the share of that time the fan's speed is eased over (the smoothing
        /// time of a critically damped spring, which is all but there after about 2.4 of them), as the jetpack's eases.
        /// </summary>
        private const float EaseSmoothShare = 0.42f;

        /// <summary>Slower than this, in turns a second, with nothing turning it, the fan has stopped.</summary>
        private const float Stopped = 0.01f;

        /// <summary>Turning the wings round: how many points between each two measured ones of a clip are tried against the wing's pose.</summary>
        private const int StepsBetween = 8;

        /// <summary>
        /// Turning the wings round: a later point of the clip has to be this much nearer the wing's pose, in degrees, to be
        /// taken over an earlier one, so a clip that holds a pose (its start, often) is started from where it first has it.
        /// </summary>
        private const float NearEnough = 0.25f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobotJetpack _jetpack;
        private Quaternion _fanRest = Quaternion.identity;
        private bool _hasFanRest;
        private float _onGroundFor;
        private float _spinEase;
        private float _angle;

        /// <summary>With a controller that blends the poses: how far open the wings are, 0 to 1, before easing.</summary>
        private float _openness;

        /// <summary>Whether the controller blends the poses (has the Open parameter), once it has been looked at.</summary>
        private bool? _blendsPoses;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether the wings are open or opening (rather than folded or folding).</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool WingsOpen { get; private set; }

        /// <summary>How fast the fan is turning, in turns a second.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [SuffixLabel("turns a second", true)]
        public float FanSpin { get; private set; }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _jetpack = GetComponent<OctoRobotJetpack>();
            KeepFanRest();
        }

        private void OnEnable()
        {
            if (_jetpack == null) _jetpack = GetComponent<OctoRobotJetpack>();
            OctoRobot __robot = _jetpack != null ? _jetpack.Robot : null;
            if (__robot != null) __robot.Respawned += HandleRespawned;
            if (_jetpack != null) _jetpack.PickedUp += HandlePickedUp;
        }

        private void OnDisable()
        {
            OctoRobot __robot = _jetpack != null ? _jetpack.Robot : null;
            if (__robot != null) __robot.Respawned -= HandleRespawned;
            if (_jetpack != null) _jetpack.PickedUp -= HandlePickedUp;
        }

        // After the jetpack's Update has moved it on, and after the Animator has posed the model: its clips hold the fan
        // still, so it is turned here, every frame, over what they set.
        private void LateUpdate()
        {
            if (_jetpack == null || !_jetpack.IsHeld || _jetpack.Settings == null) return;

            OctoRobot __robot = _jetpack.Robot;
            OctoRobotMotor __motor = __robot != null ? __robot.Motor : null;
            if (__motor == null) return;

            OctoRobotJetpackSettings __settings = _jetpack.Settings;
            float __pace = __motor.Pace;
            float __deltaTime = OctoHitStop.IsGamePaused ? 0f : Time.deltaTime * __pace;
            bool __gliding = _jetpack.Phase == JetpackPhase.Gliding;
            bool __grounded = __motor.IsGrounded;

            // The wings: open while it flies; once it is down, folded after a moment. In the air otherwise (a plain jump, or
            // falling after a glide) they stay as they are.
            if (__gliding || _jetpack.IsFlying)
            {
                _onGroundFor = 0f;
                SetWings(true);
            }
            else if (__grounded)
            {
                _onGroundFor += __deltaTime;
                if (_onGroundFor >= __settings.wingsFoldAfter) SetWings(false);
            }
            else
            {
                _onGroundFor = 0f;
            }

            if (_wings != null) _wings.speed = __settings.wingSpeed * __pace;
            BlendWings(__settings, __deltaTime);

            TurnFan(__settings, __motor, __gliding, __grounded, __deltaTime);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// The fan: its speed eased towards Hover Spin up to Full Spin while it glides (by how fast it goes along the ground
        /// or climbs, against glide speed and Rise Speed), Hover Spin on the way down after a glide, and nothing on the
        /// ground; then turned that far about its axle.
        /// </summary>
        private void TurnFan(OctoRobotJetpackSettings __settings, OctoRobotMotor __motor, bool __gliding, bool __grounded, float __deltaTime)
        {
            if (_fan == null) return;

            float __wanted = 0f;
            if (__gliding) __wanted = Mathf.Lerp(__settings.fanHoverSpin, __settings.fanFullSpin, Effort(__settings, __motor));
            else if (!__grounded && WingsOpen) __wanted = __settings.fanHoverSpin;

            if (__deltaTime > 0f)
            {
                float __ease = __wanted > FanSpin ? __settings.fanSpinUp : __settings.fanRunDown;
                FanSpin = Mathf.SmoothDamp(FanSpin, __wanted, ref _spinEase, EaseSmoothShare * __ease, Mathf.Infinity, __deltaTime);
                if (__wanted <= 0f && FanSpin < Stopped)
                {
                    FanSpin = 0f;
                    _spinEase = 0f;
                }

                _angle = Mathf.Repeat(_angle + FanSpin * 360f * __deltaTime, 360f);
            }

            // Clockwise seen from behind: a turn the right way round an axle pointing back at whoever is looking.
            KeepFanRest();
            _fan.localRotation = _fanRest * Quaternion.AngleAxis(__settings.fanClockwise ? _angle : -_angle, _fanAxle);
        }

        /// <summary>
        /// How hard the jetpack is working, 0 to 1: how fast it goes along the ground against glide speed, or how fast it
        /// climbs against the settings' Rise Speed, whichever is more.
        /// </summary>
        private float Effort(OctoRobotJetpackSettings __settings, OctoRobotMotor __motor)
        {
            float __climbing = 0f;
            float __rise = __settings.riseSpeed * _jetpack.BodyHeight * __motor.Pace;
            if (__rise > 0.01f) __climbing = Mathf.Max(0f, Vector3.Dot(__motor.Velocity, Vector3.up)) / __rise;

            return Mathf.Clamp01(Mathf.Max(_jetpack.TravelShare, __climbing));
        }

        /// <summary>
        /// Opens or folds the wings: the Opening or Closing clip, from the point of it nearest the pose they are in now (its
        /// start when they are all the way folded or open; part-way in when they are turned round half-way through the other
        /// clip).
        /// </summary>
        private void SetWings(bool __open)
        {
            if (WingsOpen == __open) return;

            WingsOpen = __open;
            if (_wings == null || !_wings.isActiveAndEnabled || _wings.runtimeAnimatorController == null) return;
            if (BlendsPoses()) return;

            float __from = _wingBone != null ? NearestIn(__open ? _openingTurns : _closingTurns, _wingBone.localRotation) : 0f;
            _wings.Play(__open ? OpeningState : ClosingState, 0, __from);
        }

        /// <summary>
        /// The share of a clip, 0 to 1, whose wing pose is nearest <paramref name="__now"/>: between the points measured
        /// through it, and the first such point where it holds a pose. Its start when it was not measured.
        /// </summary>
        private static float NearestIn(Quaternion[] __turns, Quaternion __now)
        {
            int __last = __turns != null ? __turns.Length - 1 : -1;
            if (__last < 1) return 0f;

            float __nearest = float.MaxValue;
            float __at = 0f;
            for (int __i = 0; __i <= __last; __i++)
            {
                int __steps = __i < __last ? StepsBetween : 1;
                for (int __step = 0; __step < __steps; __step++)
                {
                    float __between = (float)__step / StepsBetween;
                    Quaternion __there = __i < __last ? Quaternion.Slerp(__turns[__i], __turns[__i + 1], __between) : __turns[__i];
                    float __off = Quaternion.Angle(__there, __now);
                    if (__off >= __nearest - NearEnough) continue;

                    __nearest = __off;
                    __at = (__i + __between) / __last;
                }
            }

            return __at;
        }

        /// <summary>The wings folded and the fan stopped, at once: picked up, and come back after being destroyed.</summary>
        private void Fold()
        {
            WingsOpen = false;
            _onGroundFor = 0f;
            FanSpin = 0f;
            _spinEase = 0f;
            _openness = 0f;
            // Not yet set up (just shown), it starts folded anyway: its controller's first state, or the blend at 0.
            if (_wings == null || !_wings.isActiveAndEnabled || !_wings.isInitialized || _wings.runtimeAnimatorController == null) return;

            if (BlendsPoses()) _wings.SetFloat(OpenParameter, 0f);
            else _wings.Play(ClosedState, 0, 0f);
            _wings.Update(0f);
        }

        /// <summary>
        /// With a controller that blends the folded and open poses: the wings eased towards open or folded over the
        /// settings' Blend Time, from wherever they are (so turned round part-way they go straight back). Set after the
        /// Animator has run, so it poses them so on the next frame.
        /// </summary>
        private void BlendWings(OctoRobotJetpackSettings __settings, float __deltaTime)
        {
            if (_wings == null || !_wings.isActiveAndEnabled || _wings.runtimeAnimatorController == null || !BlendsPoses()) return;

            float __wanted = WingsOpen ? 1f : 0f;
            _openness = __settings.wingsBlendTime > 0f ? Mathf.MoveTowards(_openness, __wanted, __deltaTime / __settings.wingsBlendTime) : __wanted;
            _wings.SetFloat(OpenParameter, Mathf.SmoothStep(0f, 1f, _openness));
        }

        /// <summary>Whether the wings' controller blends the folded and open poses (it has the Open parameter), looked at once.</summary>
        private bool BlendsPoses()
        {
            if (_blendsPoses.HasValue) return _blendsPoses.Value;
            if (_wings == null || !_wings.isInitialized) return false;

            bool __blends = false;
            foreach (AnimatorControllerParameter __parameter in _wings.parameters)
            {
                if (__parameter.nameHash == OpenParameter && __parameter.type == AnimatorControllerParameterType.Float) __blends = true;
            }

            _blendsPoses = __blends;
            return __blends;
        }

        /// <summary>The fan's turn as the model holds it, kept once: what it is turned from.</summary>
        private void KeepFanRest()
        {
            if (_hasFanRest || _fan == null) return;

            _fanRest = _fan.localRotation;
            _hasFanRest = true;
        }

        private void HandlePickedUp(OctoRobotJetpack __jetpack)
        {
            Fold();
        }

        private void HandleRespawned(OctoRobot __robot)
        {
            Fold();
        }

        #endregion
    }
}
