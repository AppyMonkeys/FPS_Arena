using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Dust kicked up from the floor as each foot of one of these robots is put down in a step: a puff round that foot,
    /// spreading out low over the ground and rising a little as it thins away, the left foot and the right in turn, as in
    /// a heavy walk. It goes on its own particle system, a child of the robot, which plays in the world so that each puff
    /// stays where its foot came down as the robot walks on. On by the settings' Footstep Dust (Movement tab), in place of
    /// the Coop Robot's run dust off the middle of the robot (<see cref="OctoRobotRunDust"/>).
    /// <para>
    /// The steps come from the robot's Animator (<see cref="OctoRobotAnimationHandler.FootDown"/>): a foot is put down
    /// when it comes back down to the ground after lifting for a step, read off its soles each frame, so whatever walk,
    /// turn or stagger steps puts out dust, at its own pace. A puff is the system's first burst (as many bits of dust as
    /// that burst holds), emitted with this object moved under the foot and turned the way the robot faces. The burst is
    /// what the Scene view shows with this object selected; in the game the system emits nothing of its own.
    /// </para>
    /// <para>
    /// The system is made for the robot as built (Size 1) and grows with the robot's <see cref="OctoRobot.Size"/> and the
    /// settings' Footstep Dust Size: this object is scaled, and the system's gravity and speed-squared drag with it, which
    /// do not grow with the scale as its speeds do, so a puff spreads and rises as made, only bigger. Under water there is
    /// none.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ParticleSystem))]
    [TypeInfoBox("A puff of dust from the floor at each foot as it is put down in a step. Switched on, and sized, by " +
                 "Footstep Dust on the robot's settings asset (Movement tab, Walking dust). How a puff looks, and how many " +
                 "bits of dust it has (the first burst), is on the particle system here, made for the robot as built.")]
    public class OctoRobotFootstepDust : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>Bits of dust in a puff when the system has no burst to say.</summary>
        private const float DefaultPuffCount = 14f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotAnimationHandler _animation;
        private OctoRobotWater _water;
        private ParticleSystem _dust;

        // As the system was made, for the robot as built: how many bits of dust a puff has (its first burst), and its
        // gravity and drag. The scale it is played at now, below 0 before the first puff.
        private ParticleSystem.MinMaxCurve _puffCount;
        private float _gravityAsMade;
        private float _dragAsMade;
        private float _scale = -1f;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Listening For Steps")]
        private bool _listening;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Puffs Played")]
        private int _puffs;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponentInParent<OctoRobot>();
            _water = GetComponentInParent<OctoRobotWater>();
            _dust = GetComponent<ParticleSystem>();

            ParticleSystem.EmissionModule __emission = _dust.emission;
            _puffCount = __emission.burstCount > 0 ? __emission.GetBurst(0).count : new ParticleSystem.MinMaxCurve(DefaultPuffCount);

            // The steps emit the puffs; the system runs on with nothing of its own to emit, so that they move and fade.
            __emission.enabled = false;
            ParticleSystem.MainModule __main = _dust.main;
            __main.loop = true;
            _gravityAsMade = __main.gravityModifierMultiplier;
            _dragAsMade = _dust.limitVelocityOverLifetime.dragMultiplier;

            _dust.Clear(true);
            _dust.Play(true);
        }

        /// <summary>Listens for the robot's steps while its settings ask for footstep dust, and not otherwise.</summary>
        private void Update()
        {
            OctoRobotConfig __config = _robot != null ? _robot.Config : null;
            bool __wanted = __config != null && __config.footstepDust && __config.footstepDustSize > 0f;
            if (__wanted != _listening) Listen(__wanted);
        }

        private void OnDisable()
        {
            Listen(false);
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>A foot put down in a step: a puff of dust there, turned the way the robot faces.</summary>
        private void HandleFootDown(bool __right, Vector3 __point)
        {
            if (_robot == null || _robot.Config == null || (_water != null && _water.InWater)) return;

            FitTo(_robot.Config.footstepDustSize * _robot.Size);
            if (_scale <= 0f) return;

            Vector3 __facing = Vector3.ProjectOnPlane(_robot.transform.forward, Vector3.up);
            Quaternion __turn = __facing.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(__facing, Vector3.up) : transform.rotation;
            transform.SetPositionAndRotation(__point, __turn);

            _dust.Emit(Mathf.Max(1, Mathf.RoundToInt(_puffCount.Evaluate(0f, Random.value))));
            _puffs++;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void Listen(bool __on)
        {
            if (_animation != null) _animation.FootDown -= HandleFootDown;
            _animation = __on && _robot != null ? _robot.Animation : null;
            if (_animation != null) _animation.FootDown += HandleFootDown;
            _listening = _animation != null;
        }

        /// <summary>
        /// Scales this object, and the system's gravity and speed-squared drag with it, for puffs <paramref name="__scale"/>
        /// times as big as made: its speeds grow with the scale and those do not, so they are scaled to match.
        /// </summary>
        private void FitTo(float __scale)
        {
            if (Mathf.Approximately(__scale, _scale)) return;

            _scale = __scale;
            if (__scale <= 0f) return;

            Vector3 __parent = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(
                __parent.x != 0f ? __scale / __parent.x : __scale,
                __parent.y != 0f ? __scale / __parent.y : __scale,
                __parent.z != 0f ? __scale / __parent.z : __scale);

            ParticleSystem.MainModule __main = _dust.main;
            __main.gravityModifierMultiplier = _gravityAsMade * __scale;

            ParticleSystem.LimitVelocityOverLifetimeModule __limit = _dust.limitVelocityOverLifetime;
            if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = _dragAsMade / __scale;
        }

        #endregion
    }
}
