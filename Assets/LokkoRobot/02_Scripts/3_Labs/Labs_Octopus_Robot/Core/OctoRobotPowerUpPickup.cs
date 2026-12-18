using System.Collections.Generic;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Events;

namespace Octo.Robot
{
    /// <summary>
    /// A power-up lying in the level for the player's robot to pick up (see <see cref="OctoRobotPowerUp"/>): the robot
    /// walks into it and has it, as the game's ability pickups are taken (AbilityPickupTrigger and
    /// CustomAbilityPickupModule: touched, offered to the one that touched it, which takes it or leaves it, then gone with
    /// the same pickup sound and burst). Only the player's robot, while it is being driven, takes it, and only one that
    /// does not have that power-up yet; the octopus on its own feet and the red robots pass it by.
    /// <para>
    /// The burst is played here, grown to the robot's size: the levels the ability pickups are in play it from a
    /// ParticleSystemPooler, which this level does not have. Once taken it stays gone: the robot keeps its power-up.
    /// </para>
    /// </summary>
    [TypeInfoBox("A power-up for the player's robot to pick up: it walks into it. Gone once taken; the robot keeps it, " +
                 "along with any other power-up it has.")]
    [DisallowMultipleComponent]
    public class OctoRobotPowerUpPickup : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [TitleGroup("Pickup", "The power-up lying here, and what the robot walks into")]
        [LabelText("Power-Up")]
        [HideIf(nameof(KindIsFixed))]
        [Tooltip("Which power-up the robot gets from this: the robot needs that power-up's component on it (each is put " +
                 "there by its own Tools > Octopus Robot tool).")]
        [SerializeField] private RobotPowerUp _powerUp;

        [TitleGroup("Pickup")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The power-up lying here: hidden once the robot has picked it up.")]
        [SerializeField] private GameObject _model;

        [TitleGroup("Pickup")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The trigger the robot walks into to pick it up. On a layer that meets the robot's body (Default does). " +
                 "Switched off once it is taken.")]
        [SerializeField] private Collider _trigger;

        [TitleGroup("Pickup")]
        [LabelText("Match The Robot")]
        [Tooltip("As the level starts, the model lying here is sized to the player's robot, as big as it will be on it: " +
                 "the robot is drawn at its settings' Size while the game runs, not at the size it shows in the scene. " +
                 "Off: as placed. The model is scaled about its own pivot (the hammer's is the end of its handle, which " +
                 "lies on the ground, so it stays lying on it).")]
        [SerializeField] private bool _matchRobotSize = true;

        [TitleGroup("Pickup")]
        [LabelText("Rest On Ground")]
        [Tooltip("As the level starts, once sized, the model is moved up or down so that the bottom of what is drawn of it " +
                 "sits at this object's own height, which is placed on the ground. For a model whose pivot is not where " +
                 "it touches the ground (the jetpack's is its middle). Off: it stays where its pivot is.")]
        [SerializeField] private bool _restOnGround;

        [TitleGroup("Picked up", "As every ability pickup in the game")]
        [AssetsOnly]
        [Tooltip("Raised as the robot takes it: the sound every ability pickup plays (CustomAbilityPickedUpSoundEvent), " +
                 "played by the sound manager the game loads with it. Optional.")]
        [SerializeField] private GameEvent _pickedUpSound;

        [TitleGroup("Picked up")]
        [AssetsOnly]
        [Tooltip("The burst played where it lay: the one every ability pickup shows (CustomAbilityCollectedPink). Optional.")]
        [SerializeField] private GameObject _burst;

        [TitleGroup("Picked up")]
        [LabelText("Burst Size")]
        [SuffixLabel("× the robot's Size", true)]
        [ShowIf(nameof(_burst))]
        [Tooltip("How big the burst is: made for a character on foot, it is grown by this many times the robot's Size.")]
        [MinValue(0)]
        [SerializeField] private float _burstSize = 4f;

        [TitleGroup("Picked up")]
        [Tooltip("Invoked as the robot takes it, after it is gone from here.")]
        [SerializeField] private UnityEvent _onPickedUp = new UnityEvent();

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How long the burst is kept before it is thrown away, in seconds: longer than any of its particles live.</summary>
        private const float BurstLifetime = 3f;

        #endregion

        #region [ ===== Private State ===== ]

        /// <summary>The renderers under the model, looked through for what is drawn of it.</summary>
        private static readonly List<Renderer> Drawn = new List<Renderer>(8);

        /// <summary>The player's robot the model lying here is sized to (see Match The Robot).</summary>
        private OctoRobot _sizedTo;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Which power-up the robot gets from this.</summary>
        public virtual RobotPowerUp Kind => _powerUp;

        /// <summary>Whether a robot has picked this up.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Taken")]
        public bool IsTaken { get; private set; }

        /// <summary>Whether this kind of pickup always gives the same power-up, so its Power-Up setting is hidden.</summary>
        protected virtual bool KindIsFixed => false;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        // The player's robot draws itself at its settings' Size in its own Start, which may come before this one or after:
        // sized now, and again whenever it says its size has changed.
        private void Start()
        {
            if (_matchRobotSize)
            {
                IReadOnlyList<OctoRobot> __robots = OctoRobot.All;
                for (int __i = 0; __i < __robots.Count; __i++)
                {
                    OctoRobot __robot = __robots[__i];
                    if (__robot == null || __robot.Team != RobotTeam.Player) continue;

                    _sizedTo = __robot;
                    _sizedTo.SizeChanged += HandleSizeChanged;
                    MatchRobotSize(__robot);
                    break;
                }
            }

            if (_restOnGround) RestOnGround();
        }

        private void OnDestroy()
        {
            if (_sizedTo != null) _sizedTo.SizeChanged -= HandleSizeChanged;
        }

        private void OnTriggerEnter(Collider __other)
        {
            Offer(__other);
        }

        // Also while something stays in it: the robot can walk in while the octopus is not driving it, and take it the
        // moment the octopus is.
        private void OnTriggerStay(Collider __other)
        {
            Offer(__other);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void HandleSizeChanged(OctoRobot __robot)
        {
            if (IsTaken) return;

            MatchRobotSize(__robot);
            if (_restOnGround) RestOnGround();
        }

        /// <summary>
        /// Sizes the model lying here to the player's robot: a power-up's model is made in the robot's own model's units, so
        /// it is drawn at the scale the robot's model is drawn at.
        /// </summary>
        private void MatchRobotSize(OctoRobot __robot)
        {
            if (_model == null || __robot == null || __robot.Animation == null) return;

            Transform __lying = _model.transform;
            float __drawnAt = Mathf.Abs(__robot.Animation.transform.lossyScale.y);
            float __parent = __lying.parent != null ? Mathf.Abs(__lying.parent.lossyScale.y) : 1f;
            if (__drawnAt <= 0f || __parent <= 0f) return;

            __lying.localScale = Vector3.one * (__drawnAt / __parent);
        }

        /// <summary>Moves the model up or down so that the bottom of what is drawn of it sits at this object's own height.</summary>
        private void RestOnGround()
        {
            if (_model == null || !TryGetDrawnBounds(out Bounds __drawn)) return;

            _model.transform.position += Vector3.up * (transform.position.y - __drawn.min.y);
        }

        /// <summary>
        /// The box round what is drawn of the model, its meshes only: an effect under it (the jetpack's idle flame) is
        /// left out. False when it draws no mesh.
        /// </summary>
        private bool TryGetDrawnBounds(out Bounds __bounds)
        {
            __bounds = default;
            if (_model == null) return false;

            _model.GetComponentsInChildren(Drawn);
            bool __any = false;
            for (int __i = 0; __i < Drawn.Count; __i++)
            {
                Renderer __renderer = Drawn[__i];
                if (!(__renderer is MeshRenderer) && !(__renderer is SkinnedMeshRenderer)) continue;

                if (__any) __bounds.Encapsulate(__renderer.bounds);
                else __bounds = __renderer.bounds;
                __any = true;
            }

            Drawn.Clear();
            return __any;
        }

        /// <summary>Offers the power-up to the robot <paramref name="__other"/> is part of, if it is the player's.</summary>
        private void Offer(Collider __other)
        {
            if (IsTaken || __other == null) return;

            OctoRobot __robot = __other.GetComponentInParent<OctoRobot>();
            if (__robot == null || __robot.Team != RobotTeam.Player) return;

            OctoRobotPowerUp __powerUp = OctoRobotPowerUp.Find(__robot, Kind);
            if (__powerUp == null || !__powerUp.TryPickUp()) return;

            Taken(__robot);
        }

        private void Taken(OctoRobot __robot)
        {
            IsTaken = true;
            if (_trigger != null) _trigger.enabled = false;

            // Where the model is drawn: its middle, not its pivot (the hammer's is the end of its handle).
            Vector3 __at = TryGetDrawnBounds(out Bounds __drawn) ? __drawn.center : transform.position;
            if (_model != null) _model.SetActive(false);

            if (_pickedUpSound != null) _pickedUpSound.Raise();

            if (_burst != null && _burstSize > 0f)
            {
                GameObject __burst = Instantiate(_burst, __at, Quaternion.identity);
                __burst.transform.localScale = Vector3.one * (_burstSize * Mathf.Max(0.01f, __robot.Size));
                Destroy(__burst, BurstLifetime);
            }

            _onPickedUp?.Invoke();
        }

        #endregion
    }
}
