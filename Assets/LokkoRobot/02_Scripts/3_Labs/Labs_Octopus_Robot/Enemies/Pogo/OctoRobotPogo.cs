using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot.Pogo
{
    /// <summary>
    /// A pogo for the robots' levels: Lokko's black pogo enemy, grown to the robots' size, hopping at the player. It
    /// waits on its spot until someone it may go for (an <see cref="IPogoTarget"/>: today the robot the octopus drives)
    /// comes within its Detection Range, then goes for them: it picks a spot on the ground just in front of them, clear of
    /// their body as it is drawn (<see cref="IPogoTarget.ReachToward"/>), no further than its Longest Jump, shows where it
    /// will land for its Warning Time, jumps there in an arc and, a beat after it lands (its Stomp Delay, in which a blow
    /// still gets in first), stomps, staggering everyone it may go for within its Stomp Radius back, away from where it
    /// came down. It rests a moment and goes again for as long as they stay within reach, and hops back home once they are
    /// gone.
    /// <para>
    /// Its body is solid to the robots, as theirs are to each other (<see cref="OctoRobot.AddOtherRobotBody"/>), and to
    /// their bodies as drawn, as a wall is (<see cref="CharacterBodyHull.AddSolid"/>): they walk up to it and no further,
    /// with nothing of them in it. It never comes down through anyone's body as drawn (Kills Who It Lands On): on a
    /// stomp, someone who has stepped in under where it is landing is landed on (the end of its jump bends onto the top of
    /// them), and coming down onto any part of someone's body (<see cref="IPogoTarget.TryGetTopUnder"/>), on top of them
    /// or as they step in under it on the last of its fall, it destroys them, their usual death
    /// (<see cref="IPogoTarget.TakeLandedOn"/>), and bounces off them, back to where it jumped from.
    /// </para>
    /// <para>
    /// This decides what it does; its body moves by its <see cref="PogoMotor"/> (jumps, drops, turns, the ground under it).
    /// What hurts it is <see cref="OctoRobotPogoHealth"/> (a hammer blow kills it), and how it looks and sounds is
    /// <see cref="OctoRobotPogoView"/>. Every setting here can be changed on each placed pogo; distances are in metres in
    /// the level. Its size is its transform's scale.
    /// </para>
    /// <para>
    /// With a route on it (an <see cref="IPogoRoute"/> switched on: <see cref="OctoRobotPogoPathChase"/>, along a road), the
    /// route says what sets it off, how long it keeps after them and where each hop comes down, instead of its Detection
    /// Range, its Forget Beyond and the straight line to them; hops on the way spring straight off, without a warning, and
    /// rest the route's short rest. Everything else stays as here. Without one, it does as above.
    /// </para>
    /// </summary>
    [TypeInfoBox("A pogo: waits on its spot, hops at the player's robot once it comes within Detection Range, lands clear " +
                 "of its body and its stomp staggers the robot back; coming down onto any part of the robot, it destroys it " +
                 "and bounces off. Its body is solid to the robots. Every setting can be changed on each placed pogo; " +
                 "distances are in metres, and its size is its scale. With a Pogo Path Chase on it, it chases along a path.")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(OctoRobotPogoView))]
    public class OctoRobotPogo : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Detection", "Whom it goes for, and from how far")]
        [LabelText("Detection Range")]
        [SuffixLabel("m", true)]
        [Tooltip("How near someone it may go for (today the robot the octopus drives) has to come before it goes for " +
                 "them, from its feet to theirs.")]
        [MinValue(0)] private float _detectionRange = 450f;

        [SerializeField]
        [TitleGroup("Detection")]
        [LabelText("Forget Beyond")]
        [SuffixLabel("x Detection Range", true)]
        [Tooltip("How far they may get, once it has gone for them, before it lets them go: a share of Detection Range a " +
                 "little over 1, so that someone at the edge of its range is not taken up and dropped by turns.")]
        [MinValue(1)] private float _forgetBeyond = 1.25f;

        [SerializeField]
        [TitleGroup("Detection")]
        [LabelText("Go Home When Lost")]
        [Tooltip("Once it has let them go, it hops back to where it started. Off: it waits where it is.")]
        private bool _goHomeWhenLost = true;

        [SerializeField]
        [TitleGroup("Jump", "How it hops at them")]
        [LabelText("Longest Jump")]
        [SuffixLabel("m", true)]
        [Tooltip("The furthest it jumps at once, across the ground: someone further off is gone for a jump at a time.")]
        [MinValue(1)] private float _longestJump = 300f;

        [SerializeField]
        [TitleGroup("Jump")]
        [LabelText("Jump Height")]
        [SuffixLabel("m", true)]
        [Tooltip("How high a jump goes, above a straight line from where it jumps to where it lands.")]
        [MinValue(0)] private float _jumpHeight = 120f;

        [SerializeField]
        [TitleGroup("Jump")]
        [LabelText("Jump Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it is in the air on a jump, after the moment it crouches to spring.")]
        [MinValue(0.1)] private float _jumpTime = 1.1f;

        [SerializeField]
        [TitleGroup("Jump")]
        [LabelText("Warning Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it shows where it will land before it jumps: the warning on the ground there, as big as its " +
                 "Stomp Radius. Time to get out of the way.")]
        [MinValue(0)] private float _warningTime = 0.6f;

        [SerializeField]
        [TitleGroup("Jump")]
        [LabelText("Rest Between Jumps")]
        [SuffixLabel("s", true)]
        [MinMaxSlider(0f, 5f, true)]
        [Tooltip("How long it stays where it landed before it goes again: picked between these each time.")]
        private Vector2 _restTime = new Vector2(0.8f, 1.6f);

        [SerializeField]
        [TitleGroup("Jump")]
        [LabelText("Landing Gap")]
        [SuffixLabel("m", true)]
        [Tooltip("How far short of someone it lands, between its body and theirs as it is drawn (a robot's shoulders, legs " +
                 "and back, the way it faces): it comes down in front of them, clear of them, not on them.")]
        [MinValue(0)] private float _landingGap = 10f;

        [SerializeField]
        [TitleGroup("Jump")]
        [LabelText("Lands On")]
        [Tooltip("What it may come down on. Robots, pogos and anyone it may go for are never landed on, whatever this " +
                 "says, nor anything steeper than a slope it could stand on.")]
        private LayerMask _landsOn = ~0;

        [SerializeField]
        [TitleGroup("Stomp", "What its landing does to whoever is near")]
        [LabelText("Stomp Radius")]
        [SuffixLabel("m", true)]
        [Tooltip("How far from where it lands its stomp reaches: anyone it may go for whose body comes this near is " +
                 "staggered back, away from it. The warning on the ground is drawn this big.")]
        [MinValue(0)] private float _stompRadius = 140f;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Stagger Push")]
        [SuffixLabel("x a punch", true)]
        [Tooltip("How hard its stomp knocks them back: 1 as hard as a punch.")]
        [MinValue(0)] private float _staggerPush = 1.5f;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Stomp Costs A Hit")]
        [Tooltip("On: its stomp also counts as a hit taken, as a punch does (a robot is destroyed after its Hits To Kill). " +
                 "Off: it only staggers them back.")]
        private bool _stompCostsHit;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Stomp Delay")]
        [SuffixLabel("s", true)]
        [Tooltip("How long after it lands its stomp goes off: it comes down, squashes, and then the shockwave staggers " +
                 "whoever is near, the warning showing till then. A blow in between (the robot's hammer, or a fist) knocks " +
                 "it away or kills it, and there is no stomp. 0: it stomps the moment it lands.")]
        [MinValue(0)] private float _stompDelay = 0.3f;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Kills Who It Lands On")]
        [Tooltip("On: coming down on a stomp onto someone it may go for, onto any part of their body as it is drawn (a " +
                 "robot's shoulder, back or foot as much as its head), it destroys them (their usual death) and bounces " +
                 "off them, back to where it jumped from: it never comes down through them. Someone under where it is " +
                 "going to land (who has stepped in there) is landed on: the end of its jump bends onto the top of them. " +
                 "Off: it comes down where it was going, and they are only pushed out of its way.")]
        [FormerlySerializedAs("_squeezes")]
        private bool _killsWhoItLandsOn = true;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Land On Reach")]
        [SuffixLabel("m", true)]
        [ShowIf(nameof(_killsWhoItLandsOn))]
        [Tooltip("How far past the edge of its own body someone's body, as drawn, may be and still be come down on: 0 only " +
                 "where its body comes down into theirs. More kills those it only comes down close beside.")]
        [FormerlySerializedAs("_squeezeReach")]
        [MinValue(0)] private float _landOnReach;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How often it looks about for someone to go for, in seconds: not every frame, for a short list.</summary>
        private const float LookEvery = 0.2f;

        /// <summary>
        /// How long it crouches to spring before it leaves the ground, in seconds: where the black pogo's Jump animation
        /// springs (0.33 s of its 0.52 s).
        /// </summary>
        private const float SpringTime = 0.33f;

        /// <summary>How many places it tries for a landing, from in front of them back towards itself, before it gives up for now.</summary>
        private const int LandingTries = 6;

        /// <summary>How far above the top of its jump the ground of a landing is looked for from, in metres.</summary>
        private const float GroundLookAbove = 50f;

        /// <summary>A hop knocked back by a blow: this share of its Jump Height, over this long.</summary>
        private const float KnockBackArcShare = 0.3f;
        private const float KnockBackHopTime = 0.6f;

        /// <summary>How long it reels where it stands from a blow with nowhere to be knocked back to, in seconds.</summary>
        private const float ReelTime = 0.8f;

        /// <summary>How long its death plays before it is gone, in seconds: the black pogo's (its Death animation is 2.32 s).</summary>
        private const float DeathTime = 2.4f;

        /// <summary>How near home counts as home, in metres.</summary>
        private const float HomeNear = 2f;

        /// <summary>
        /// From how far into a jump's flight its end may start to bend onto someone under it, and up to how far: from half
        /// way, on the way down, until there is too little of the flight left to bend it without a jump.
        /// </summary>
        private const float SteerFromShare = 0.5f;
        private const float SteerLatestShare = 0.9f;

        /// <summary>How fast the end of a jump follows someone it is coming down on, or bends back off them, in metres a second.</summary>
        private const float SteerSpeed = 600f;

        /// <summary>How near the top of someone its feet have to come, in metres, to be down on them.</summary>
        private const float ContactSlack = 1f;

        /// <summary>Bouncing off someone it came down on, back to where it jumped from: an arc this share of its Jump Height.</summary>
        private const float BounceArcShare = 0.5f;

        #endregion

        #region [ ===== Private State ===== ]

        private enum PogoState
        {
            Waiting,
            Aiming,
            Jumping,

            /// <summary>Down from a stomp jump, its stomp about to go off (Stomp Delay).</summary>
            Landing,

            /// <summary>Its jump ended over the ground (bent onto someone who got out from under it): dropping the rest of the way.</summary>
            Dropping,

            Resting,
            Reeling,
            Dead,
        }

        /// <summary>Every pogo switched on: each keeps clear of where the others stand or are about to land.</summary>
        private static readonly List<OctoRobotPogo> Active = new List<OctoRobotPogo>();

        private OctoRobotPogoView _view;

        /// <summary>Moves its body: jumps, drops and turns, and knows the ground under it (see PogoMotor). Made in Awake.</summary>
        private PogoMotor _motor;

        private PogoState _state;
        private float _stateTime;
        private float _stateLength;
        private float _nextLook;

        private IPogoTarget _target;
        private Vector3 _home;
        private Quaternion _homeTurn;

        /// <summary>
        /// The jump in hand, as far as it decides it: where it comes down (while it aims, where it means to land), whether
        /// it stomps there, and whether it plays the jump's animations (a hop knocked back by a blow plays its hurt
        /// instead). How it gets there is the motor's.
        /// </summary>
        private Vector3 _jumpTo;
        private bool _jumpStomps;
        private bool _jumpAnimated;

        /// <summary>Where the jump in hand started: where it bounces back to off someone it came down on.</summary>
        private Vector3 _jumpFrom;

        /// <summary>Down on the ground this frame, its landing and stomp waiting for the end of it (see LateUpdate).</summary>
        private bool _touchedDown;

        /// <summary>Killed with a push (see <see cref="Die(Vector3, float)"/>): its death plays along a throw, not a drop.</summary>
        private bool _diedThrown;

        /// <summary>
        /// The way it gets about, if a component on it has one (see <see cref="IPogoRoute"/>), and that component, for
        /// Unity's check that it is still there. Found in Awake; used only while it is switched on (see Route).
        /// </summary>
        private IPogoRoute _route;
        private Component _routeComponent;

        /// <summary>The jump in hand is a hop on its way along its route, not the one that gets there: its route's rest after it.</summary>
        private bool _hopOnTheWay;

        /// <summary>The places its route gives it to try for a hop, kept from one hop to the next.</summary>
        private readonly List<PogoHopSpot> _hopSpots = new List<PogoHopSpot>();

        #endregion

        #region [ ===== Properties ===== ]

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Doing")]
        private string StateReadout => _state + (_hopOnTheWay ? ", on its way" : "") + (_target is Component __who ? " (" + __who.name + ")" : "");

        public bool IsDead => _state == PogoState.Dead;

        /// <summary>Every pogo switched on, dead or alive (see <see cref="IsDead"/>): for the hammer throw's aim assist.</summary>
        public static IReadOnlyList<OctoRobotPogo> All => Active;

        /// <summary>How far its body reaches out from its middle, in metres: from its colliders, as grown.</summary>
        public float BodyRadius => _motor != null ? _motor.BodyRadius : 0f;

        /// <summary>
        /// The middle of its body in the world: of its solid colliders' bounds taken together; where it stands if none is
        /// switched on. For the hammer throw's aim assist, which locks the crosshair onto it.
        /// </summary>
        public Vector3 BodyCentre
        {
            get
            {
                IReadOnlyList<Collider> __colliders = _motor != null ? _motor.SolidColliders : null;
                if (__colliders == null) return transform.position;

                bool __any = false;
                Bounds __bounds = default;
                for (int __i = 0; __i < __colliders.Count; __i++)
                {
                    Collider __collider = __colliders[__i];
                    if (__collider == null || !__collider.enabled) continue;

                    if (__any) __bounds.Encapsulate(__collider.bounds);
                    else __bounds = __collider.bounds;
                    __any = true;
                }

                return __any ? __bounds.center : transform.position;
            }
        }

        /// <summary>How hard it is pulled down when it drops, in metres a second each second: as on its jumps, which reach their Jump Height half way through their Jump Time.</summary>
        private float FallPull => 8f * Mathf.Max(1f, _jumpHeight) / Mathf.Max(0.01f, _jumpTime * _jumpTime);

        /// <summary>Its route while it goes by one (there and switched on, with somewhere to go); null, straight at them.</summary>
        private IPogoRoute Route => _routeComponent != null && _route.IsActive ? _route : null;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _view = GetComponent<OctoRobotPogoView>();
            _motor = new PogoMotor(transform);
            _route = GetComponent<IPogoRoute>();
            _routeComponent = _route as Component;
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            if (_state != PogoState.Dead) MakeBodySolid(true);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            MakeBodySolid(false);
        }

        private void Start()
        {
            _home = transform.position;
            _homeTurn = transform.rotation;
            _motor.TurnTo(_homeTurn);

            // Not all on the same frame: pogos placed together look about out of step.
            _nextLook = Time.time + Random.Range(0f, LookEvery);
            Wait();
        }

        private void Update()
        {
            _stateTime += Time.deltaTime;

            switch (_state)
            {
                case PogoState.Waiting:
                    TickWaiting();
                    break;
                case PogoState.Aiming:
                    TickAiming();
                    break;
                case PogoState.Jumping:
                    TickJumping();
                    break;
                case PogoState.Landing:
                    if (_stateTime >= _stateLength) StompHere();
                    break;
                case PogoState.Dropping:
                    TickDropping();
                    break;
                case PogoState.Resting:
                    TickResting();
                    break;
                case PogoState.Reeling:
                    if (_stateTime >= _stateLength) Rest(0f);
                    break;
                case PogoState.Dead:
                    TickDead();
                    return;
            }

            _motor.TickTurn(Time.deltaTime);
        }

        // Down on the ground this frame: its landing, and the stomp with it, wait for the end of the frame, after the
        // robots' blows of the frame (their hit frames come with their Animators, between Update and LateUpdate). A blow
        // that lands as it touches down has killed it first, and there is no stomp.
        private void LateUpdate()
        {
            if (!_touchedDown) return;

            _touchedDown = false;
            if (_state == PogoState.Jumping || _state == PogoState.Dropping) Land();
        }

        // The project plays without reloading its scripts between Play sessions, so a list kept on a static outlives one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearOnPlay()
        {
            Active.Clear();
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Knocked back by a blow along <paramref name="__direction"/>: it hops <paramref name="__distance"/> metres that
        /// way, low, if there is ground there to come down on, or reels where it stands; then goes on. False once dead.
        /// </summary>
        public bool KnockBack(Vector3 __direction, float __distance)
        {
            if (_state == PogoState.Dead) return false;

            _view.HideWarning();
            _view.PlayHurt();

            Vector3 __way = __direction;
            __way.y = 0f;
            if (__way.sqrMagnitude < 0.0001f) __way = -transform.forward;
            __way.Normalize();

            Vector3 __from = transform.position;
            if (__distance > 0f &&
                _motor.TryFindGround(__from + __way * __distance, __from.y + _jumpHeight + GroundLookAbove, __from.y - PogoMotor.GroundLookBelow,
                                     _landsOn, out Vector3 __ground))
            {
                StartJump(__ground, false, _jumpHeight * KnockBackArcShare, KnockBackHopTime, 0f, false);
                _motor.FaceAlong(-__way);
            }
            else if (_state == PogoState.Jumping && _motor.TryFindGroundBelow(_landsOn, out __ground))
            {
                // Hit in the air with nothing to come down on along the blow: it drops where it is.
                StartJump(__ground, false, 0f, KnockBackHopTime, 0f, false);
            }
            else
            {
                SetState(PogoState.Reeling);
                _stateLength = ReelTime;
            }

            return true;
        }

        /// <summary>
        /// Killed: its death plays where it is, and it is gone after it. Killed in the air, it drops to the ground below as
        /// its death plays. Its body is no longer hit or stood on.
        /// </summary>
        public void Die()
        {
            Die(Vector3.zero, 0f);
        }

        /// <summary>
        /// Killed and pushed back along <paramref name="__direction"/>: it is thrown <paramref name="__distance"/> metres
        /// that way, low, as a blow knocks it back, if there is ground there to come down on, its death playing as it goes;
        /// otherwise, or at no distance, it dies as <see cref="Die()"/> does. For Layer 1 of the ring of a robot's power slam
        /// (see <see cref="OctoRobotPogoHealth"/>). Its body is no longer hit or stood on.
        /// </summary>
        public void Die(Vector3 __direction, float __distance)
        {
            if (_state == PogoState.Dead) return;

            Vector3 __way = __direction;
            __way.y = 0f;
            if (__way.sqrMagnitude < 0.0001f) __way = -transform.forward;
            __way.Normalize();

            Vector3 __from = transform.position;
            Vector3 __ground = __from;
            bool __thrown = __distance > 0f &&
                            _motor.TryFindGround(__from + __way * __distance, __from.y + _jumpHeight + GroundLookAbove,
                                                 __from.y - PogoMotor.GroundLookBelow, _landsOn, out __ground);

            _diedThrown = __thrown;
            if (__thrown) _motor.StartJump(__ground, _jumpHeight * KnockBackArcShare, KnockBackHopTime, 0f);
            else _motor.StartFall(_landsOn);
            _touchedDown = false;

            SetState(PogoState.Dead);
            _target = null;
            MakeBodySolid(false);
            _motor.SwitchOffBody();
            _view.PlayDeath();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void SetState(PogoState __state)
        {
            _state = __state;
            _stateTime = 0f;
        }

        /// <summary>Waiting for someone to come within reach, looking about.</summary>
        private void Wait()
        {
            _target = null;
            _hopOnTheWay = false;
            _view.SetSearching(true);
            _view.HideWarning();
            _motor.TurnTo(_homeTurn);
            SetState(PogoState.Waiting);
        }

        private void TickWaiting()
        {
            if (Time.time < _nextLook) return;

            _nextLook = Time.time + LookEvery;
            IPogoTarget __target = LookForTarget();
            if (__target != null) Aim(__target);
        }

        /// <summary>
        /// Goes for <paramref name="__target"/>: picks where it will land and shows it for its Warning Time. With nowhere
        /// to land for now (them beyond a gap, say), it rests a moment and looks again. Going by a route, a hop that does
        /// not get to them yet (one on its way) springs straight off, without the warning, still a stomp as it lands.
        /// </summary>
        private void Aim(IPogoTarget __target)
        {
            _target = __target;
            _view.SetSearching(false);
            _motor.Face(__target.Feet);

            IPogoRoute __route = Route;
            bool __onTheWay = false;
            Vector3 __landing;
            bool __found = __route != null
                ? TryPickRouteHop(__route, __target.Feet, __target.ReachToward(transform.position) + BodyRadius + _landingGap,
                                  out __landing, out __onTheWay)
                : TryPickLanding(__target, out __landing);

            if (!__found)
            {
                Rest(LookEvery * 2f);
                return;
            }

            if (__onTheWay)
            {
                StartJump(__landing, true, _jumpHeight, _jumpTime, SpringTime, true);
                _hopOnTheWay = true;
                return;
            }

            _jumpTo = __landing;
            _view.ShowWarning(__landing, _stompRadius);
            SetState(PogoState.Aiming);
        }

        private void TickAiming()
        {
            _motor.Face(_jumpTo);
            if (_stateTime >= _warningTime) StartJump(_jumpTo, true, _jumpHeight, _jumpTime, SpringTime, true);
        }

        /// <summary>
        /// A jump to <paramref name="__to"/>: crouched for <paramref name="__spring"/> seconds, then in the air for
        /// <paramref name="__length"/>, its arc <paramref name="__arc"/> metres high (see PogoMotor.StartJump);
        /// <paramref name="__stomps"/> as it lands, and with <paramref name="__animated"/> its jump's animations.
        /// </summary>
        private void StartJump(Vector3 __to, bool __stomps, float __arc, float __length, float __spring, bool __animated)
        {
            _jumpFrom = transform.position;
            _jumpTo = __to;
            _jumpStomps = __stomps;
            _jumpAnimated = __animated;
            _hopOnTheWay = false;
            _touchedDown = false;

            _motor.StartJump(__to, __arc, __length, __spring);
            _motor.Face(__to);
            if (__animated) _view.PlayJump();
            SetState(PogoState.Jumping);
        }

        /// <summary>
        /// In the air, along the jump; once down, it lands at the end of the frame (see LateUpdate). On a stomp, coming down
        /// on someone under it, its jump bends onto them, and down on top of them, it kills them and bounces off (Kills Who
        /// It Lands On).
        /// </summary>
        private void TickJumping()
        {
            if (_touchedDown) return;

            float __feetBefore = transform.position.y;
            bool __kills = _jumpStomps && _killsWhoItLandsOn;
            if (__kills) SteerOntoWhoeverIsUnder();

            bool __down = _motor.TickJump(_stateTime);
            if (__kills && TryComeDownOn(__feetBefore)) return;
            if (__down) _touchedDown = true;
        }

        /// <summary>
        /// The end of its jump bent onto the top of whoever is under it as it comes down (see FindUnder), following them;
        /// with no one under it any more, bent back to the ground it was going for. Not before it is on its way down.
        /// </summary>
        private void SteerOntoWhoeverIsUnder()
        {
            float __share = _motor.JumpShare(_stateTime);
            if (__share < SteerFromShare) return;

            IPogoTarget __under = FindUnder();
            if (!_motor.IsSteered && (__under == null || __share > SteerLatestShare)) return;

            Vector3 __end = __under != null ? __under.Feet + Vector3.up * __under.Height : _jumpTo;
            _motor.SteerEnd(__end, _stateTime, SteerSpeed * Time.deltaTime);
        }

        /// <summary>
        /// Who is under it as it comes down: someone it may go for whose body, as drawn, it would come down on landing where
        /// it is going (their body within its own body's width and its Land On Reach of that spot), and whose top its feet
        /// are still above. The nearest that spot, or null.
        /// </summary>
        private IPogoTarget FindUnder()
        {
            IPogoTarget __nearest = null;
            float __nearestDistance = float.PositiveInfinity;
            float __feet = transform.position.y;
            float __width = BodyRadius + _landOnReach;
            IReadOnlyList<IPogoTarget> __all = PogoTargets.All;

            for (int __i = 0; __i < __all.Count; __i++)
            {
                IPogoTarget __target = __all[__i];
                if (__target == null || !__target.CanBeTargeted) continue;
                if (!__target.TryGetTopUnder(_jumpTo, __width, out float __top) || __feet < __top - ContactSlack) continue;

                Vector3 __off = __target.Feet - _jumpTo;
                __off.y = 0f;
                float __distance = __off.magnitude;
                if (__distance >= __nearestDistance) continue;

                __nearestDistance = __distance;
                __nearest = __target;
            }

            return __nearest;
        }

        /// <summary>
        /// Come down on someone it may go for this frame: going down, its body (its width and its Land On Reach) over theirs
        /// as drawn, its feet down to the top of what of them is under it or below. That is from above as it lands on them,
        /// and as much when they step in under it on its way down, on the last of its fall, rather than its coming down
        /// through them. They are destroyed, their usual death (<see cref="IPogoTarget.TakeLandedOn"/>), and it bounces off
        /// them (see BounceOff). True if so.
        /// </summary>
        private bool TryComeDownOn(float __feetBefore)
        {
            Vector3 __at = transform.position;
            if (__at.y >= __feetBefore) return false;

            float __width = BodyRadius + _landOnReach;
            IReadOnlyList<IPogoTarget> __all = PogoTargets.All;
            for (int __i = __all.Count - 1; __i >= 0; __i--)
            {
                IPogoTarget __target = __all[__i];
                if (__target == null || !__target.CanBeTargeted) continue;
                if (!__target.TryGetTopUnder(__at, __width, out float __top) || __at.y > __top + ContactSlack) continue;

                // Down below their feet, it is beside what they stand up on, not on them.
                Vector3 __feet = __target.Feet;
                if (__at.y < __feet.y - ContactSlack) continue;

                if (!__target.TakeLandedOn(new PogoLanding(__at, this))) continue;

                BounceOff();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Come down on someone at their top (they are destroyed): it springs off them, as off the ground, its jump's crouch
        /// on top of them, and hops back to where it jumped from, low, without a stomp, then rests. That taken by another
        /// pogo, or with no ground there any more, home; with neither, it drops where it is. So it never comes down through
        /// them as their body comes down dead.
        /// </summary>
        private void BounceOff()
        {
            _view.HideWarning();

            if (TryFindBounceLanding(_jumpFrom, out Vector3 __to) || TryFindBounceLanding(_home, out __to))
            {
                StartJump(__to, false, _jumpHeight * BounceArcShare, _jumpTime, SpringTime, true);
                return;
            }

            _jumpStomps = false;
            if (_motor.StartFall(_landsOn))
            {
                SetState(PogoState.Dropping);
                return;
            }

            RestAWhile();
        }

        /// <summary>Ground at <paramref name="__spot"/> it may bounce back down on: there, and clear of the other pogos.</summary>
        private bool TryFindBounceLanding(Vector3 __spot, out Vector3 __ground)
        {
            Vector3 __from = transform.position;
            return _motor.TryFindGround(__spot, Mathf.Max(__from.y, __spot.y) + _jumpHeight + GroundLookAbove,
                                        Mathf.Min(__from.y, __spot.y) - PogoMotor.GroundLookBelow, _landsOn, out __ground) &&
                   IsClearOfOtherPogos(__ground);
        }

        /// <summary>
        /// Dropping the rest of the way to the ground; once there, it lands at the end of the frame (see LateUpdate). Coming
        /// down on someone on the way, from a stomp, it kills them and bounces off, as from its jump.
        /// </summary>
        private void TickDropping()
        {
            if (_touchedDown) return;

            float __feetBefore = transform.position.y;
            _motor.TickFall(Time.deltaTime, FallPull);
            if (_jumpStomps && _killsWhoItLandsOn && TryComeDownOn(__feetBefore)) return;
            if (!_motor.IsFalling) _touchedDown = true;
        }

        /// <summary>Its death playing out: killed in the air, it drops to the ground below first. Gone once it has played.</summary>
        private void TickDead()
        {
            // Pushed back as it died: along its throw, then held where it came down. Otherwise dropping to the ground below.
            if (_diedThrown) _motor.TickJump(_stateTime);
            else _motor.TickFall(Time.deltaTime, FallPull);

            if (_stateTime >= DeathTime) gameObject.SetActive(false);
        }

        /// <summary>
        /// Down where it was going (the motor has put it there). From a stomp jump, it touches down without a sound and its
        /// stomp goes off a beat later (Stomp Delay), with the slam's sound, the warning showing till then, unless a blow
        /// gets in first (see KnockBack and Die); at no Stomp Delay, at once. Otherwise it lands, and rests. Its jump ended
        /// over the ground (its end bent onto someone who then got out from under it), it drops the rest of the way first.
        /// </summary>
        private void Land()
        {
            if (_state == PogoState.Jumping && _motor.StartFall(_landsOn))
            {
                SetState(PogoState.Dropping);
                return;
            }

            if (!_jumpStomps)
            {
                _view.HideWarning();
                _view.PlayLand(_jumpAnimated);
                RestAWhile();
                return;
            }

            _view.PlayTouchDown(_jumpAnimated);
            if (_stompDelay > 0f)
            {
                SetState(PogoState.Landing);
                _stateLength = _stompDelay;
                return;
            }

            StompHere();
        }

        /// <summary>Its stomp going off where it landed, then a rest.</summary>
        private void StompHere()
        {
            Vector3 __at = transform.position;
            _view.HideWarning();
            _view.PlayStomp(__at, _stompRadius);
            Stomp(__at);
            RestAWhile();
        }

        /// <summary>Its rest after a landing: its Rest Between Jumps; after a hop on its way along its route, the route's.</summary>
        private void RestAWhile()
        {
            IPogoRoute __route = _hopOnTheWay ? Route : null;
            if (__route != null)
            {
                Rest(__route.RestOnTheWay);
                return;
            }

            Rest(Random.Range(Mathf.Min(_restTime.x, _restTime.y), Mathf.Max(_restTime.x, _restTime.y)));
        }

        /// <summary>Everyone it may go for whose body comes within its Stomp Radius of <paramref name="__at"/> is staggered back, away from it.</summary>
        private void Stomp(Vector3 __at)
        {
            IReadOnlyList<IPogoTarget> __all = PogoTargets.All;
            for (int __i = __all.Count - 1; __i >= 0; __i--)
            {
                IPogoTarget __target = __all[__i];
                if (__target == null || !__target.CanBeTargeted) continue;

                Vector3 __off = __target.Feet - __at;
                if (Mathf.Abs(__off.y) > _stompRadius) continue;

                __off.y = 0f;
                if (__off.magnitude - __target.Radius > _stompRadius) continue;

                Vector3 __push = __off.sqrMagnitude > 0.01f ? __off.normalized : transform.forward;
                __target.TakeStomp(new PogoStomp(__at, __push, _staggerPush, _stompCostsHit, this));
            }
        }

        private void Rest(float __length)
        {
            _stateLength = __length;
            SetState(PogoState.Resting);
        }

        /// <summary>Rested: goes again for whoever is still within reach, else lets them go and hops home, or waits.</summary>
        private void TickResting()
        {
            if (_target != null && _target.CanBeTargeted) _motor.Face(_target.Feet);
            if (_stateTime < _stateLength) return;

            if (_target != null && !KeepsGoingFor(_target)) _target = null;
            if (_target == null) _target = LookForTarget();

            if (_target != null)
            {
                Aim(_target);
                return;
            }

            Vector3 __offHome = _home - transform.position;
            __offHome.y = 0f;
            if (_goHomeWhenLost && __offHome.magnitude > HomeNear && TryHopHome()) return;

            Wait();
        }

        /// <summary>
        /// A hop back home, if it can: straight there, with home clear of the other pogos. Going by a route, along it, a hop
        /// at a time, the last one straight onto home. False, and it stays, if there is nowhere to hop.
        /// </summary>
        private bool TryHopHome()
        {
            IPogoRoute __route = Route;
            Vector3 __to = _home;
            bool __onTheWay = false;
            if (__route != null && !TryPickRouteHop(__route, _home, 0f, out __to, out __onTheWay)) return false;

            if (!__onTheWay)
            {
                if (!IsClearOfOtherPogos(_home)) return false;
                __to = _home;
            }

            _view.SetSearching(true);
            StartJump(__to, false, _jumpHeight, _jumpTime, SpringTime, true);
            _hopOnTheWay = __onTheWay;
            return true;
        }

        /// <summary>Whom it goes for now, looking about: its route's say, or the nearest within its Detection Range.</summary>
        private IPogoTarget LookForTarget()
        {
            IPogoRoute __route = Route;
            return __route != null ? __route.FindTarget(transform.position, _detectionRange) : FindTarget(_detectionRange);
        }

        /// <summary>Whether it keeps going for <paramref name="__target"/>: its route's say, or within its Forget Beyond.</summary>
        private bool KeepsGoingFor(IPogoTarget __target)
        {
            IPogoRoute __route = Route;
            float __forgetRange = _detectionRange * _forgetBeyond;
            return __route != null ? __route.KeepsGoingFor(__target, transform.position, __forgetRange) : IsWithin(__target, __forgetRange);
        }

        /// <summary>
        /// Where its next hop comes down on its way along <paramref name="__route"/> to <paramref name="__goal"/>,
        /// <paramref name="__shortBy"/> metres short of it: the first of the route's places with ground to land on, clear of
        /// the other pogos. <paramref name="__onTheWay"/>: the hop does not get there yet. False with none of them.
        /// </summary>
        private bool TryPickRouteHop(IPogoRoute __route, Vector3 __goal, float __shortBy, out Vector3 __landing, out bool __onTheWay)
        {
            __onTheWay = !__route.GetHopSpots(transform.position, __goal, __shortBy, _longestJump, BodyRadius, _hopSpots);
            for (int __i = 0; __i < _hopSpots.Count; __i++)
            {
                PogoHopSpot __spot = _hopSpots[__i];
                if (_motor.TryFindGround(__spot.Point, __spot.Top, __spot.Bottom, _landsOn, out Vector3 __ground) && IsClearOfOtherPogos(__ground))
                {
                    __landing = __ground;
                    return true;
                }
            }

            __landing = transform.position;
            return false;
        }

        /// <summary>The nearest one it may go for within <paramref name="__range"/> of its feet, or null.</summary>
        private IPogoTarget FindTarget(float __range)
        {
            IPogoTarget __nearest = null;
            float __nearestSqr = __range * __range;
            IReadOnlyList<IPogoTarget> __all = PogoTargets.All;

            for (int __i = 0; __i < __all.Count; __i++)
            {
                IPogoTarget __target = __all[__i];
                if (__target == null || !__target.CanBeTargeted) continue;

                float __sqr = (__target.Feet - transform.position).sqrMagnitude;
                if (__sqr > __nearestSqr) continue;

                __nearestSqr = __sqr;
                __nearest = __target;
            }

            return __nearest;
        }

        private bool IsWithin(IPogoTarget __target, float __range)
        {
            return __target.CanBeTargeted && (__target.Feet - transform.position).sqrMagnitude <= __range * __range;
        }

        /// <summary>
        /// Where it lands going for <paramref name="__target"/>: on the ground in front of them, on its side of them, their
        /// body's reach that way as it is drawn, its own and the Landing Gap short of them, clear of all of them, and no
        /// further than its Longest Jump. Ground that is not there (a gap), too steep, or taken by another pogo, it tries
        /// again nearer itself, step by step; already that near them, it hops where it stands.
        /// </summary>
        private bool TryPickLanding(IPogoTarget __target, out Vector3 __landing)
        {
            Vector3 __from = transform.position;
            Vector3 __feet = __target.Feet;
            Vector3 __flat = __feet - __from;
            __flat.y = 0f;

            float __distance = __flat.magnitude;
            Vector3 __way = __distance > 0.01f ? __flat / __distance : transform.forward;
            float __along = Mathf.Clamp(__distance - (__target.ReachToward(__from) + BodyRadius + _landingGap), 0f, _longestJump);
            float __top = Mathf.Max(__from.y, __feet.y) + _jumpHeight + GroundLookAbove;
            float __bottom = Mathf.Min(__from.y, __feet.y) - PogoMotor.GroundLookBelow;

            for (int __try = 0; __try <= LandingTries; __try++)
            {
                Vector3 __spot = __from + __way * (__along * (1f - __try / (float)LandingTries));
                if (_motor.TryFindGround(__spot, __top, __bottom, _landsOn, out Vector3 __ground) && IsClearOfOtherPogos(__ground))
                {
                    __landing = __ground;
                    return true;
                }
            }

            __landing = __from;
            return false;
        }

        /// <summary>
        /// Its body solid to the robots, or not: their capsules stop against its solid colliders as against another robot's
        /// body (<see cref="OctoRobot.AddOtherRobotBody"/>), and so do their bodies as drawn, which reach twice as far out
        /// as their capsules (their Body Shape, held off it as off a wall: <see cref="CharacterBodyHull.AddSolid"/>). So they
        /// walk up to it and no further, with nothing of them in it, and one it comes down beside is pushed out of it. Its
        /// colliders are on a layer of their config's Robot Body Layers, which their capsules and bodies otherwise pass
        /// through, as through the crabs and the octopus on foot.
        /// </summary>
        private void MakeBodySolid(bool __solid)
        {
            if (_motor == null) return;

            IReadOnlyList<Collider> __colliders = _motor.SolidColliders;
            for (int __i = 0; __i < __colliders.Count; __i++)
            {
                if (__solid)
                {
                    OctoRobot.AddOtherRobotBody(__colliders[__i]);
                    CharacterBodyHull.AddSolid(__colliders[__i]);
                }
                else
                {
                    OctoRobot.RemoveOtherRobotBody(__colliders[__i]);
                    CharacterBodyHull.RemoveSolid(__colliders[__i]);
                }
            }
        }

        /// <summary>Whether <paramref name="__spot"/> is clear of where every other pogo stands, or is about to land.</summary>
        private bool IsClearOfOtherPogos(Vector3 __spot)
        {
            for (int __i = 0; __i < Active.Count; __i++)
            {
                OctoRobotPogo __other = Active[__i];
                if (__other == null || __other == this || __other.IsDead) continue;

                Vector3 __theirs = __other._state == PogoState.Aiming || __other._state == PogoState.Jumping
                    ? __other._jumpTo
                    : __other.transform.position;

                Vector3 __off = __theirs - __spot;
                __off.y = 0f;
                if (__off.magnitude < BodyRadius + __other.BodyRadius) return false;
            }

            return true;
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        /// <summary>Its Detection Range (yellow), the reach of its stomp where it stands (red) and its Longest Jump (cyan).</summary>
        private void OnDrawGizmosSelected()
        {
            Vector3 __feet = transform.position;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(__feet, _detectionRange);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(__feet, _stompRadius);
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireSphere(__feet, _longestJump);
        }

        #endregion
    }
}
