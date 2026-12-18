using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>
    /// The pilot's seat on a robot the player can board. While the robot stands parked it watches for a character
    /// standing on top of it, shows the prompt, and on the board button sits that character down and hands the
    /// robot over to it. Then it asks for the Punch prompt, which comes up after its own Show After time and stays
    /// up for its Show For time (1 s and 10 s in the level), unless the pilot gets out or the robot dies first.
    /// <para>
    /// "On top" is a distance test against the seat anchor, a short cylinder around it, and not a trigger
    /// collider: a trigger on one of the geometry layers would block the crabs' sight lines.
    /// </para>
    /// <para>
    /// A parked robot wears a set of climbing colliders shaped to its standing pose, which is what lets the
    /// octopus stick to it and climb up. They come off the moment it is boarded, since the octopus is then inside
    /// the robot and the robot's own capsule takes over, and go back on if the pilot ever leaves. The parked pose
    /// stands the soles above the ground as animated, and the drawn robot is lowered to put them on it (see
    /// OctoRobotConfig.keepFeetOnGround): the climbing colliders are moved with it.
    /// </para>
    /// <para>
    /// For trying things out, its Inspector has two buttons in Play mode: Seat Pilot (Cheat) sits the octopus in the robot
    /// without the climb (<see cref="SeatPilot"/>), and Eject Pilot puts it back on top (<see cref="Eject"/>).
    /// </para>
    /// </summary>
    [RequireComponent(typeof(OctoRobot))]
    public class OctoRobotSeat : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [FormerlySerializedAs("seatAnchor")]
        [SerializeField]
        [TitleGroup("Seat", "How close a character has to stand to be offered it is on the settings asset, Pilot tab")]
        [Required("Without a seat anchor nobody can board this robot.")]
        [ChildGameObjectsOnly]
        [Tooltip("Where the pilot sits: the top middle of the robot. It rides on the body's bone, so the pilot " +
                 "moves with the robot's animation.")]
        private Transform _seatAnchor;

        [FormerlySerializedAs("climbColliders")]
        [SerializeField]
        [TitleGroup("Seat")]
        [ChildGameObjectsOnly]
        [Tooltip("The colliders the octopus climbs while the robot is parked. Switched off while it is piloted.")]
        private GameObject _climbColliders;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>
        /// How long the Inspector's Seat Pilot waits for a character able to sit down, in seconds: one in the air, in
        /// water or coming back from a death has to be standing on something first, as it does to board the usual way.
        /// </summary>
        private const float SeatPilotWait = 2f;

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly Dictionary<Collider, OctoRobotSeat> ClimbShapeOwners = new Dictionary<Collider, OctoRobotSeat>();

        /// <summary>A static outlives Play mode when domain reload is off, so it is emptied on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ClimbShapeOwners.Clear();
        }

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private IRobotPilot _pilot;
        private bool _promptShown;
        private Collider[] _climbShapes = new Collider[0];
        private Vector3 _climbBaseScale = Vector3.one;
        private Vector3 _climbBaseLocalPosition;

        /// <summary>How far the climbing colliders are moved up with the drawn robot right now; not a number until first placed.</summary>
        private float _climbShift = float.NaN;

        /// <summary>When the Inspector's Seat Pilot was pressed (unscaled time), or below 0 for not. See <see cref="SeatPilot"/>.</summary>
        private float _seatPilotRequestedAt = -1f;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// The seat whose climbing colliders <paramref name="__collider"/> is one of. False for anything else in
        /// the level. This is how a character tells that what it is standing on is a robot.
        /// </summary>
        public static bool TryGetSeatOfClimbShape(Collider __collider, out OctoRobotSeat __seat)
        {
            __seat = null;
            return __collider != null && ClimbShapeOwners.TryGetValue(__collider, out __seat);
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whoever is sitting in the robot, or null.</summary>
        public IRobotPilot Pilot => _pilot;

        /// <summary>The climbing colliders, whether they are switched on at the moment or not.</summary>
        public IReadOnlyList<Collider> ClimbShapes => _climbShapes;

        #endregion

        #region [ ===== Inspector Read-Outs ===== ]

        /// <summary>For the Inspector: who is sitting in the robot right now.</summary>
        [ShowInInspector, DisplayAsString, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Pilot")]
        private string PilotReadout =>
            _pilot == null ? "nobody" : _pilot.PilotTransform != null ? _pilot.PilotTransform.name : _pilot.GetType().Name;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            if (_climbColliders != null)
            {
                _climbShapes = _climbColliders.GetComponentsInChildren<Collider>(true);
                _climbBaseScale = _climbColliders.transform.localScale;
                _climbBaseLocalPosition = _climbColliders.transform.localPosition;
            }
        }

        private void OnEnable()
        {
            for (int __i = 0; __i < _climbShapes.Length; __i++)
            {
                if (_climbShapes[__i] != null) ClimbShapeOwners[_climbShapes[__i]] = this;
            }

            if (_robot == null) return;

            _robot.Respawned += HandleRespawned;
            _robot.Died += HandleDied;
            _robot.InputReleased += HandleInputReleased;
            _robot.SizeChanged += HandleSizeChanged;
        }

        private void OnDisable()
        {
            ShowPrompt(false);
            if (_pilot != null) OctoRobotBoardPrompt.SetVisible(RobotPrompt.Punch, false);

            for (int __i = 0; __i < _climbShapes.Length; __i++)
            {
                // By reference, not with Unity's own null check: that one reads a collider already destroyed
                // as null, and its entry would be left behind.
                if (!ReferenceEquals(_climbShapes[__i], null)) ClimbShapeOwners.Remove(_climbShapes[__i]);
            }

            if (_robot == null) return;

            _robot.Respawned -= HandleRespawned;
            _robot.Died -= HandleDied;
            _robot.InputReleased -= HandleInputReleased;
            _robot.SizeChanged -= HandleSizeChanged;
        }

        private void Update()
        {
            if (_robot == null || _seatAnchor == null || _robot.Config == null) return;

            if (_robot.State != RobotState.Parked || _pilot != null)
            {
                ShowPrompt(false);
                _seatPilotRequestedAt = -1f;
                return;
            }

            IRobotPilot __candidate = FindCandidate();
            ShowPrompt(__candidate != null);

            // Nobody sits down behind the pause menu. Update still runs while the game is paused, and a press
            // made just before the pause would otherwise still be good for a moment.
            if (OctoHitStop.IsGamePaused) return;

            // The Inspector's Seat Pilot, from here for the same reason as the board button below.
            if (_seatPilotRequestedAt >= 0f && TickSeatPilot()) return;

            // Runs from Update, not from the input callback that set the request: sitting down switches the
            // character's motor and colliders off, which must not happen in the middle of an input event.
            if (__candidate != null && __candidate.ConsumeBoardRequest()) Board(__candidate);
        }

        private void LateUpdate()
        {
            FollowDrawnRobot();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The first character standing on the seat that is able to sit down.</summary>
        private IRobotPilot FindCandidate()
        {
            OctoRobotConfig __config = _robot.Config;
            Vector3 __seat = _seatAnchor.position;
            float __size = _robot.Size;
            float __radius = __config.boardRadius * __size;
            float __radiusSqr = __radius * __radius;

            var __pilots = RobotPilotRegistry.Pilots;
            for (int __i = 0; __i < __pilots.Count; __i++)
            {
                IRobotPilot __pilot = __pilots[__i];
                if (__pilot == null || !__pilot.CanBoard) continue;

                Transform __at = __pilot.PilotTransform;
                if (__at == null) continue;

                Vector3 __offset = __at.position - __seat;
                if (Mathf.Abs(__offset.y) > __config.boardHeightTolerance * __size) continue;

                __offset.y = 0f;
                if (__offset.sqrMagnitude <= __radiusSqr) return __pilot;
            }

            return null;
        }

        /// <summary>Sits <paramref name="__pilot"/> down and hands the robot over to it. False if it would not sit down.</summary>
        private bool Board(IRobotPilot __pilot)
        {
            if (!__pilot.TrySeat(_robot, _seatAnchor)) return false;

            _pilot = __pilot;
            if (_climbColliders != null) _climbColliders.SetActive(false);

            _robot.Activate(__pilot.Input);
            ShowPrompt(false);

            // What to do now that it is in. The prompt takes itself down when its time is up.
            OctoRobotBoardPrompt.SetVisible(RobotPrompt.Punch, true);
            return true;
        }

        /// <summary>
        /// The Inspector's Seat Pilot, while it waits: the first character able to sit down is sat in the robot, wherever
        /// it is (it is moved into the seat as it sits). After <see cref="SeatPilotWait"/> with nobody able to, it gives
        /// up and says so. True once someone is seated.
        /// </summary>
        private bool TickSeatPilot()
        {
            var __pilots = RobotPilotRegistry.Pilots;
            for (int __i = 0; __i < __pilots.Count; __i++)
            {
                IRobotPilot __pilot = __pilots[__i];
                if (__pilot == null || !__pilot.CanBoard || !Board(__pilot)) continue;

                _seatPilotRequestedAt = -1f;
                return true;
            }

            if (Time.unscaledTime - _seatPilotRequestedAt > SeatPilotWait)
            {
                _seatPilotRequestedAt = -1f;
                Debug.Log(name + ": Seat Pilot gave up: nobody could sit down. A pilot has to be standing on something, " +
                          "not in the air, in water or coming back from a death.", this);
            }

            return false;
        }

        /// <summary>
        /// Moves the climbing colliders up or down with the drawn robot, which is raised or lowered to stand its feet
        /// on the ground (<see cref="OctoRobotAnimationHandler.FeetShift"/>). Only while they are switched on, and
        /// only when the move has changed: a parked robot's stays the same.
        /// </summary>
        private void FollowDrawnRobot()
        {
            if (_climbColliders == null || !_climbColliders.activeSelf || _robot == null) return;

            OctoRobotAnimationHandler __animation = _robot.Animation;
            float __shift = __animation != null ? __animation.FeetShift : 0f;
            if (Mathf.Abs(__shift - _climbShift) < 0.001f) return;

            _climbShift = __shift;
            Transform __holder = _climbColliders.transform;
            Transform __parent = __holder.parent;
            Vector3 __rest = __parent != null ? __parent.TransformPoint(_climbBaseLocalPosition) : _climbBaseLocalPosition;
            __holder.position = __rest + _robot.transform.up * __shift;
        }

        private void ShowPrompt(bool __show)
        {
            if (_promptShown == __show) return;

            _promptShown = __show;
            OctoRobotBoardPrompt.SetVisible(__show);
        }

        #endregion

        #region [ ===== Inspector Buttons ===== ]

        /// <summary>
        /// Sits a character in the robot straight away, without climbing up to it: the first one able to pilot (the
        /// octopus, in this level), from wherever it is, as soon as it is standing on something. A cheat for trying things
        /// out from the Inspector, like <see cref="Eject"/>: in the level, a pilot climbs up and presses the board button.
        /// Done from the next Update, as boarding is.
        /// </summary>
        [BoxGroup("Live (Play mode)", order: 100)]
        [Button(SdfIconType.BoxArrowInDown, "Seat Pilot (Cheat)"), HideInEditorMode, EnableIf("CanSeatPilot")]
        [ContextMenu("Seat Pilot (Cheat)")]
        public void SeatPilot()
        {
            if (!CanSeatPilot) return;

            _seatPilotRequestedAt = Time.unscaledTime;
        }

        /// <summary>Whether <see cref="SeatPilot"/> can be used: the robot stands parked with nobody in it.</summary>
        private bool CanSeatPilot => _pilot == null && _robot != null && _robot.State == RobotState.Parked;

        /// <summary>
        /// Puts the pilot back on its feet on top of the robot, wherever the robot is. For trying things out from
        /// the Inspector: in the level, the pilot gets out only at an exit, through <see cref="OctoRobotExitZone"/>.
        /// </summary>
        [BoxGroup("Live (Play mode)", order: 100)]
        [Button(SdfIconType.EjectFill, "Eject Pilot"), HideInEditorMode, EnableIf("@_pilot != null")]
        [ContextMenu("Eject Pilot")]
        public void Eject()
        {
            if (_pilot == null || _seatAnchor == null) return;

            // The pilot's own piloting-ended handling lets go of the robot, which comes back here as an input release.
            _pilot.Unseat(_seatAnchor.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleInputReleased(OctoRobot __robot)
        {
            _pilot = null;
            if (_climbColliders != null) _climbColliders.SetActive(true);
            OctoRobotBoardPrompt.SetVisible(RobotPrompt.Punch, false);
        }

        // A destroyed robot has no punches to throw: the Punch prompt goes with it, and does not come back with
        // the respawn.
        private void HandleDied(OctoRobot __robot)
        {
            if (_pilot != null) OctoRobotBoardPrompt.SetVisible(RobotPrompt.Punch, false);
        }

        private void HandleRespawned(OctoRobot __robot)
        {
            _pilot?.OnRobotRespawned(__robot);
        }

        // The climbing colliders were shaped to the robot at the size it was built at, about its feet, and are
        // scaled with it from there. Switched off, as they are while it is piloted, they are scaled all the same.
        private void HandleSizeChanged(OctoRobot __robot)
        {
            if (_climbColliders != null) _climbColliders.transform.localScale = _climbBaseScale * __robot.Size;
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        private void OnDrawGizmosSelected()
        {
            if (_seatAnchor == null) return;

            OctoRobot __robot = GetComponent<OctoRobot>();
            OctoRobotConfig __config = __robot != null ? __robot.Config : null;
            if (__config == null) return;

            // The space a character has to be standing in to be offered the seat.
            Gizmos.color = Color.cyan;
            Vector3 __seat = _seatAnchor.position;
            const int __Segments = 24;
            for (int __i = 0; __i < __Segments; __i++)
            {
                float __a = __i * Mathf.PI * 2f / __Segments;
                float __b = (__i + 1) * Mathf.PI * 2f / __Segments;
                Vector3 __from = new Vector3(Mathf.Cos(__a), 0f, Mathf.Sin(__a)) * (__config.boardRadius * __robot.Size);
                Vector3 __to = new Vector3(Mathf.Cos(__b), 0f, Mathf.Sin(__b)) * (__config.boardRadius * __robot.Size);
                Vector3 __up = Vector3.up * (__config.boardHeightTolerance * __robot.Size);

                Gizmos.DrawLine(__seat + __from + __up, __seat + __to + __up);
                Gizmos.DrawLine(__seat + __from - __up, __seat + __to - __up);
            }
        }

        #endregion
    }
}
