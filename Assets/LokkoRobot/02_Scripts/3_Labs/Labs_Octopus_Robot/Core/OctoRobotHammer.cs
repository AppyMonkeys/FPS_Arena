using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The hammer the player's robot can carry: on the robot, its model in the right hand, switched off until the robot
    /// picks one up in the level (see <see cref="OctoRobotHammerPickup"/>, on the bridge into the Hammer Area).
    /// <para>
    /// Held, the punch button swings it in place of the punches (the Upper Body layer's Hammer states, Tools > Octopus
    /// Robot > Add Hammer): the two-handed swing, once on a tap and again and again for as long as the button is held (with
    /// the power button held, it brings the hammer down in the power slam instead: see <see cref="OctoRobotHammerSlam"/>).
    /// It is carried in both hands: the robot stands and walks as the
    /// hammer's own idle and walk do, and holds it as that idle does while it does anything else. Its head lands
    /// blows as a fist does, where it meets another robot's drawn body (<see cref="OctoRobotAnimationHandler.SetWeapon"/>),
    /// each a punch's worth of a hit that shoves the target further (the settings' Hammer Knockback, Pilot tab).
    /// </para>
    /// <para>
    /// The robot keeps it from then on, through being destroyed and coming back. It is one of the robot's power-ups
    /// (<see cref="OctoRobotPowerUp"/>): the robot can have the others along with it.
    /// </para>
    /// <para>
    /// It can be thrown and called back (see <see cref="OctoRobotHammerThrow"/>): <see cref="LetGo"/> takes it out of the
    /// hand, its model left under the robot's own object to be flown, and <see cref="CatchBack"/> puts it back where it sat
    /// in the fist. While it is away the robot still has it (<see cref="IsHolding"/>), but it is not in the hand
    /// (<see cref="IsInHand"/>): the robot's blows are its fists', and it stands and walks as with nothing in its hands.
    /// </para>
    /// </summary>
    [TypeInfoBox("The hammer in the robot's right hand. Picked up in the level (OctoRobotHammerPickup), it swings with the " +
                 "punch button. Its numbers are on the robot's settings, Pilot tab, Hammer.")]
    [DisallowMultipleComponent]
    public class OctoRobotHammer : OctoRobotPowerUp
    {
        #region [ ===== Inspector Fields ===== ]

        [TitleGroup("In the hand", "Shown once the robot picks the hammer up")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("Where the hammer sits in the right hand: a child of the right hand bone, at the middle of the fist, turned " +
                 "so that the handle runs through the fist towards the index finger, the head's two faces along the " +
                 "fingers. Its scale cancels the rig's own, so the hammer keeps the size it was made at against the robot.")]
        [SerializeField] private Transform _grip;

        [TitleGroup("In the hand")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The hammer's model, under the grip, slid along its handle to where the fist holds it. Switched off until " +
                 "the robot picks a hammer up.")]
        [SerializeField] private GameObject _model;

        [TitleGroup("Head", "What lands a blow, in the hammer model's own units (drawn when selected)")]
        [LabelText("Middle")]
        [Tooltip("The middle of the hammer's head, in the hammer model's own space.")]
        [SerializeField] private Vector3 _headCentre = new Vector3(0f, 6.915f, 0f);

        [TitleGroup("Head")]
        [LabelText("Size")]
        [Tooltip("The box round the head, in the hammer model's own units: across its two faces, along the handle, and " +
                 "through. A blow lands where any point of it meets another robot's drawn body.")]
        [SerializeField] private Vector3 _headSize = new Vector3(3.08f, 1.91f, 1.92f);

        #endregion

        #region [ ===== Private State ===== ]

        // Where the model sits in the hand, as set up: what it is under, and its place there. Put back as it is caught.
        private Transform _modelParent;
        private Vector3 _modelPosition;
        private Quaternion _modelRotation = Quaternion.identity;
        private Vector3 _modelScale = Vector3.one;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Which power-up this is: the hammer.</summary>
        public override RobotPowerUp Kind => RobotPowerUp.Hammer;

        /// <summary>Whether the robot holds the hammer: from the moment it picks it up, on, thrown or not.</summary>
        public bool IsHolding => IsHeld;

        /// <summary>Whether the hammer is out of the hand, thrown and not caught yet (see <see cref="OctoRobotHammerThrow"/>).</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Thrown")]
        public bool IsThrown { get; private set; }

        /// <summary>Whether the hammer is in the hand now: held, and not thrown.</summary>
        public bool IsInHand => IsHolding && !IsThrown;

        /// <summary>Where the middle of the head is in the world when the hammer sits in the hand, the hand as it is posed now.</summary>
        public Vector3 HeadInHand
        {
            get
            {
                Transform __parent = _modelParent != null ? _modelParent : _grip;
                Vector3 __inParent = _modelPosition + _modelRotation * Vector3.Scale(_modelScale, _headCentre);
                return __parent != null ? __parent.TransformPoint(__inParent) : transform.position;
            }
        }

        /// <summary>How the model is turned in the world when it sits in the hand, the hand as it is posed now.</summary>
        public Quaternion TurnInHand
        {
            get
            {
                Transform __parent = _modelParent != null ? _modelParent : _grip;
                return __parent != null ? __parent.rotation * _modelRotation : transform.rotation;
            }
        }

        /// <summary>The hammer's model, in the hand: the head's box (<see cref="HeadCentre"/>, <see cref="HeadSize"/>) is in its space. Shown once the robot holds it.</summary>
        public Transform Model => _model != null ? _model.transform : null;

        /// <summary>The middle of the hammer's head, in the model's own space.</summary>
        public Vector3 HeadCentre => _headCentre;

        /// <summary>The box round the head, in the model's own units: across its two faces, along the handle, and through.</summary>
        public Vector3 HeadSize => _headSize;

        /// <summary>Whether the grip and the model are set up, so that a hammer can be taken.</summary>
        protected override bool IsSetUp => _grip != null && _model != null;

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised as the robot picks the hammer up.</summary>
        public event Action<OctoRobotHammer> PickedUp;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            if (_model == null) return;

            Transform __model = _model.transform;
            _modelParent = __model.parent;
            _modelPosition = __model.localPosition;
            _modelRotation = __model.localRotation;
            _modelScale = __model.localScale;
            if (!IsHolding) _model.SetActive(false);
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Takes the hammer out of the hand, thrown (see <see cref="OctoRobotHammerThrow"/>): its model is left where it is,
        /// under the robot's own object, to be flown from there, and until <see cref="CatchBack"/> the robot's blows are its
        /// fists' and it stands and walks as with nothing in its hands. False when it is not in the hand.
        /// </summary>
        public bool LetGo()
        {
            if (!IsInHand || _model == null) return false;

            IsThrown = true;
            _model.transform.SetParent(transform, true);

            OctoRobotAnimationHandler __animation = Robot != null ? Robot.Animation : null;
            if (__animation != null)
            {
                __animation.SetWeapon(null, null, Vector3.zero);
                __animation.SetHammer(false);
            }

            return true;
        }

        /// <summary>
        /// Puts a thrown hammer back in the hand, caught: its model where it sat in the fist, and the robot carrying it and
        /// striking with it again. Nothing when it is not out of the hand.
        /// </summary>
        public void CatchBack()
        {
            if (!IsThrown) return;

            IsThrown = false;
            if (_model == null) return;

            Transform __model = _model.transform;
            __model.SetParent(_modelParent != null ? _modelParent : _grip, false);
            __model.localPosition = _modelPosition;
            __model.localRotation = _modelRotation;
            __model.localScale = _modelScale;

            if (IsHolding) Arm();
        }

        #endregion

        #region [ ===== Protected Methods ===== ]

        protected override void Take()
        {
            IsHeld = true;
            _model.SetActive(true);
            Arm();
            PickedUp?.Invoke(this);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The robot carrying the hammer, and the head one more striking shape: on pick-up, and as it is caught.</summary>
        private void Arm()
        {
            OctoRobotAnimationHandler __animation = Robot != null ? Robot.Animation : null;
            if (__animation == null) return;

            __animation.SetHammer(true);

            // The head as one more striking shape, in the space of the hand that holds it (the grip's bone), which it
            // stays fixed in.
            Vector3[] __points = HeadPoints(_grip.parent, out Vector3 __centre);
            __animation.SetWeapon(_grip.parent, __points, __centre);
        }

        /// <summary>
        /// The head's box as points in <paramref name="__space"/>: its corners, the middles of its edges and faces, and its
        /// middle, which is <paramref name="__centre"/>. A head is bigger than a fist and is followed in steps no longer
        /// than half of it, so its sides are dotted along as well as its corners.
        /// </summary>
        private Vector3[] HeadPoints(Transform __space, out Vector3 __centre)
        {
            Transform __model = _model.transform;
            Vector3 __half = _headSize * 0.5f;
            var __points = new List<Vector3>(27);
            for (int __x = -1; __x <= 1; __x++)
            {
                for (int __y = -1; __y <= 1; __y++)
                {
                    for (int __z = -1; __z <= 1; __z++)
                    {
                        Vector3 __onBox = _headCentre + Vector3.Scale(__half, new Vector3(__x, __y, __z));
                        __points.Add(__space.InverseTransformPoint(__model.TransformPoint(__onBox)));
                    }
                }
            }

            __centre = __space.InverseTransformPoint(__model.TransformPoint(_headCentre));
            return __points.ToArray();
        }

        #endregion

        #region [ ===== Inspector Buttons ===== ]

        [Button("Give Hammer (Cheat)", ButtonSizes.Medium, Icon = SdfIconType.Hammer), DisableInEditorMode]
        [PropertyTooltip("Play mode: puts the hammer in the robot's hand without going to the bridge for it.")]
        private void GiveHammerCheat()
        {
            if (!IsHolding && _grip != null && _model != null) Take();
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        /// <summary>The head's box, which lands a blow.</summary>
        private void OnDrawGizmosSelected()
        {
            if (_model == null) return;

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            Gizmos.matrix = _model.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(_headCentre, _headSize);
            Gizmos.matrix = Matrix4x4.identity;
        }

        #endregion
    }
}
