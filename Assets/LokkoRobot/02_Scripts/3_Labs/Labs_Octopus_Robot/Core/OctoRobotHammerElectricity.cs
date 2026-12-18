using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;

namespace Octo.Robot
{
    /// <summary>
    /// Electricity on the hammer's head (see <see cref="OctoRobotHammer"/>), on the player's robot: a little of it crackling
    /// over the head whenever the hammer is carried, and much more through a swing, with a streak of it left behind the
    /// head, bolts reaching back along the swing and sparks thrown off. Where a blow lands is
    /// <see cref="OctoRobotHammerHitEffects"/>'s, and where the power slam comes down <see cref="OctoRobotHammerSlam"/>'s.
    /// <para>
    /// Carried, now and then a small bolt jumps between two points of the head's box (the Hammer component's Head), bowing
    /// out over it, a spark drops off now and then, and a faint glow hangs round the head (Carried page). Through a swing (a
    /// move of the arms' own on the Upper Body layer, settled in it: any swing, and the power slam) the head charges up:
    /// more bolts, longer, brighter and forked, and a brighter glow (Swing page). The charge comes up fast as the swing
    /// starts and dies down more slowly after it.
    /// </para>
    /// <para>
    /// While the head goes fast against the robot itself (Head Speed, on the Swing page: never just walking, jumping or
    /// landing, nor the slow carry back) it leaves a streak of electricity behind it along its swing (Streak page: its
    /// material, Octo/Robot Electric Trail, draws its crooked bolts and glow), bolts reach from the head back to where it
    /// was a moment before, and sparks are thrown off it for every metre it goes (Sparks page).
    /// </para>
    /// <para>
    /// Thrown (<see cref="OctoRobotHammerThrow"/>), the head flies at full strength all the way, out and back, and leaves a
    /// streak of its own along its flight (Streak page, In Flight): as wide as a swing's, but laid level across the way it
    /// flies (and turned to face the camera where seen edge on, as all of the streak is), so that the hammer's spin never
    /// narrows it to nothing, and lasting longer, so that it reaches back along the flight. A throw flies almost straight
    /// away from the camera and back at it, so it is faded only where it runs within a few degrees of straight at the
    /// camera (a swing's streak fades well before that).
    /// </para>
    /// <para>
    /// Twirled round over the head for the power slam (<see cref="OctoRobotHammerSlam"/>), from the moment the arms start
    /// into the twirl until they swing the hammer back for the slam, the head goes at full strength all the way round too
    /// (it goes round too slowly for a swing's streak: Head Speed), and leaves the same streak round the twirl (Streak
    /// page, In The Twirl).
    /// </para>
    /// <para>
    /// The bolts are drawn with their material, Octo/Robot Electric Arc (see <see cref="ElectricArcs"/>); the sparks are their
    /// particle system's (OctoRobot_HammerElectricSparks), laid out for a robot as built. It all grows with the robot's
    /// <see cref="OctoRobot.Size"/>, and goes in the swing's own time: slower in water as the swing is, and held still
    /// through a hit stop as everything else is. Meshes drawn in the world while any of it shows, and nothing while none does.
    /// </para>
    /// <para>
    /// Its values are on the hammer's settings asset (<see cref="OctoRobotHammerSettings"/>, its Electricity tab), shown
    /// inline here. A change to them shows at once in Play mode, all but a new sparks prefab, which is taken as the robot
    /// starts.
    /// </para>
    /// </summary>
    [TypeInfoBox("Electricity on the hammer's head: a little crackle while it is carried, much more through a swing, with " +
                 "a streak behind the head and sparks thrown off. It grows with the robot's Size. Its values are on the " +
                 "hammer's settings asset, on its Electricity tab.")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(OctoRobotHammer))]
    [DefaultExecutionOrder(1000)]
    public class OctoRobotHammerElectricity : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>How many steps the streak's colour table is baked in.</summary>
        private const int ColourSteps = 64;

        /// <summary>
        /// Moved further than this in a frame, times its Size, the robot has been put somewhere new (a respawn, a jump to a
        /// checkpoint): everything starts again rather than reaching back across the level.
        /// </summary>
        private const float JumpDistance = 20f;

        /// <summary>The most bolts, and the most sparks, started in one frame.</summary>
        private const int MostBoltsAFrame = 8;
        private const int MostSparksAFrame = 32;

        /// <summary>How many frames of the head's going it remembers, for bolts reaching back along the swing.</summary>
        private const int PathFrames = 48;

        /// <summary>How far out from the head's box the bolts' ends sit, against its size, so that they show over its faces.</summary>
        private const float OnTheHead = 1.04f;

        /// <summary>
        /// The streak's material's Fade Head On for the level streaks (a thrown hammer's along its flight, the power slam's
        /// round its twirl): faded only where their path runs within about 3° of straight at the camera or away from it,
        /// where all of it would pile up in one spot. The material's own value (0.35, about 20°) is for a swing, whose arc
        /// folds into a bright knot seen end on; a throw flies almost straight away from the camera and back at it, and that
        /// would fade most of it out.
        /// </summary>
        private const float LevelHeadOnFade = 0.05f;

        private static readonly int HeadOnFadeProperty = Shader.PropertyToID("_HeadOnFade");

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Settings", "Every value of the hammer's electricity is on the asset, on its Electricity tab")]
        [Required("The hammer's electricity needs the hammer's settings asset: OctoRobotHammerSettings.")]
        [AssetsOnly]
        [InlineEditor]
        [Tooltip("The hammer's settings, OctoRobotHammerSettings: the electricity's values are on its Electricity tab (the " +
                 "power slam's on its Power Slam tab).")]
        private OctoRobotHammerSettings _settings;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotHammer _hammer;

        /// <summary>The power slam, whose twirl leaves a level streak (OctoRobotHammerSlam).</summary>
        private OctoRobotHammerSlam _slam;

        private ElectricArcs _arcs;
        private SwingTrailRibbon _streak;
        private readonly Color32[] _streakColours = new Color32[ColourSteps];
        private bool _streakShowing;

        // The level streaks, a thrown hammer's along its flight and the power slam's round its twirl: two, each throw or
        // twirl laying the one laid least lately, so that one soon after another leaves the last to die away as it was;
        // whether each is the twirl's (for how long it lasts); whether one was laid last frame; how they are drawn
        // (LevelHeadOnFade); and the way the head goes and the side the band last lay out to.
        private readonly SwingTrailRibbon[] _levelStreaks = new SwingTrailRibbon[2];
        private readonly bool[] _levelShowing = new bool[2];
        private readonly bool[] _levelTwirl = new bool[2];
        private int _levelNow;
        private bool _wasLaying;
        private MaterialPropertyBlock _levelLook;
        private Vector3 _levelWay;
        private Vector3 _levelAcross;
        private bool _hasLevelAcross;

        private Transform _sparksHolder;
        private ParticleSystem _sparks;
        private float _sparkGravity;

        /// <summary>Its own clock, in the swing's own time.</summary>
        private float _clock;

        // Where the head was against the robot last frame, where the band across it was in the world, and the robot.
        private Vector3 _lastHead;
        private bool _hasLastHead;
        private Vector3 _lastInner;
        private Vector3 _lastOuter;
        private bool _hasLastBand;
        private Vector3 _robotWas;

        // Where the band across the head was, frame by frame, newest at _pathNewest.
        private readonly PathPoint[] _path = new PathPoint[PathFrames];
        private int _pathNewest = -1;
        private int _pathCount;

        // The shares of a bolt or spark owed but not started yet, carried over to the next frame.
        private float _owedBolts;
        private float _owedBack;
        private float _owedSparks;
        private float _owedDrops;

        /// <summary>Whether everything has been let go and nothing started since: no hammer shown, nothing to clear again.</summary>
        private bool _forgotten;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How charged the head is, 0 carried to 1 through a swing: how much of the swing's electricity it shows.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1, 1f, 0.71f, 0.33f)]
        public float Charge { get; private set; }

        /// <summary>How fast the head goes against the robot, in metres a second at Size 1, in the swing's own time.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Head Speed")]
        [SuffixLabel("m/s at Size 1", true)]
        public float HeadSpeed { get; private set; }

        /// <summary>
        /// How strongly the head leaves its streak this frame, 0 to 1: 1 thrown, or twirled for the power slam, when the
        /// streak is a level one.
        /// </summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1, 0.76f, 0.65f, 1f)]
        public float Strength { get; private set; }

        /// <summary>The hammer's settings asset this reads.</summary>
        public OctoRobotHammerSettings Settings => _settings;

        private OctoRobotHammer Hammer => _hammer != null ? _hammer : _hammer = GetComponent<OctoRobotHammer>();

        /// <summary>
        /// Whether the hammer is being swung: held, the robot being driven, and its arms settled in a move of their own (a
        /// swing, or the power slam) on the Upper Body layer, or the hammer thrown and flying (OctoRobotHammerThrow). Not
        /// with the arms only carrying it through a walk, a jump or a landing.
        /// </summary>
        private bool IsSwinging => Hammer != null && Hammer.IsHolding && _robot != null && _robot.State == RobotState.Active &&
                                   (Hammer.IsThrown || (_robot.Animation != null && _robot.Animation.IsUpperBodyActing));

        /// <summary>
        /// Whether the hammer is twirled round over the head for the power slam: in the hand, the robot being driven, and
        /// its arms in the twirl or on their way into it (OctoRobotHammerSlam.IsTwirling).
        /// </summary>
        private bool IsTwirling => _slam != null && Hammer != null && Hammer.IsInHand && _robot != null &&
                                   _robot.State == RobotState.Active && _slam.IsTwirling;

        #endregion

        #region [ ===== Types ===== ]

        /// <summary>Where the band across the head was, and when, in its own clock.</summary>
        private struct PathPoint
        {
            public float Time;
            public Vector3 Inner;
            public Vector3 Outer;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _slam = GetComponent<OctoRobotHammerSlam>();
            Begin();
        }

        private void Start()
        {
            if (_robot != null) _robot.SizeChanged += HandleSizeChanged;
            FollowSize();
        }

        private void OnDisable()
        {
            Forget();
        }

        private void OnDestroy()
        {
            if (_robot != null) _robot.SizeChanged -= HandleSizeChanged;
            _arcs?.Dispose();
            _streak?.Dispose();
            _arcs = null;
            _streak = null;
            for (int __i = 0; __i < _levelStreaks.Length; __i++)
            {
                _levelStreaks[__i]?.Dispose();
                _levelStreaks[__i] = null;
            }
        }

        /// <summary>Late, after everything that poses the robot this frame (its arm guard and the rest): the head as drawn.</summary>
        private void LateUpdate()
        {
            if (_arcs == null || _robot == null || _settings == null) return;

            // In the swing's own time: slower in water as the swing is, and none at all through a hit stop.
            float __pace = _robot.Motor != null ? _robot.Motor.PunchPace : 1f;
            Tick(Time.deltaTime * __pace, Time.deltaTime, IsSwinging, IsTwirling);

            Transform __model = Hammer != null ? Hammer.Model : null;
            int __layer = __model != null ? __model.gameObject.layer : gameObject.layer;
            DrawStreaks(__layer);
            _arcs.Draw(_settings.arcMaterial, __layer);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Its bolts, streak and sparks, made ready (from Awake).</summary>
        private void Begin()
        {
            if (_arcs != null) return;

            _arcs = new ElectricArcs();
            _streak = new SwingTrailRibbon();
            for (int __i = 0; __i < _levelStreaks.Length; __i++) _levelStreaks[__i] = new SwingTrailRibbon();
            _levelLook = new MaterialPropertyBlock();
            _levelLook.SetFloat(HeadOnFadeProperty, LevelHeadOnFade);
            BakeColours();
            if (_settings == null || _settings.sparksPrefab == null) return;

            // Under the robot's own object, which stays at scale 1, in a holder of their own scaled to the robot's Size.
            _sparksHolder = new GameObject("Hammer Sparks").transform;
            _sparksHolder.SetParent(transform, false);
            _sparks = Instantiate(_settings.sparksPrefab, _sparksHolder);
            _sparks.name = _settings.sparksPrefab.name;
            _sparkGravity = _sparks.main.gravityModifierMultiplier;
        }

        /// <summary>
        /// One frame: <paramref name="__deltaTime"/> in the swing's own time, <paramref name="__realDeltaTime"/> in game
        /// time (for how fast the head flies), <paramref name="__swinging"/> whether the hammer is being swung,
        /// <paramref name="__twirling"/> whether it is twirled round over the head for the power slam.
        /// </summary>
        private void Tick(float __deltaTime, float __realDeltaTime, bool __swinging, bool __twirling)
        {
            OctoRobotHammer __hammer = Hammer;
            Transform __model = __hammer != null ? __hammer.Model : null;
            if (__model == null || !__model.gameObject.activeInHierarchy)
            {
                if (!_forgotten) Forget();
                return;
            }

            if (__deltaTime <= 0f) return;

            _clock += __deltaTime;
            float __size = Mathf.Max(0.01f, _robot.Size);

            Vector3 __robotAt = _robot.transform.position;
            if ((__robotAt - _robotWas).sqrMagnitude > JumpDistance * JumpDistance * __size * __size) Forget();
            _robotWas = __robotAt;
            _forgotten = false;

            // The head against the robot (its root stays at scale 1): its swing, not the robot's own going.
            Band(__hammer, __model, _settings.trailWidth, out Vector3 __inner, out Vector3 __outer);
            Vector3 __head = _robot.transform.InverseTransformPoint((__inner + __outer) * 0.5f);
            HeadSpeed = _hasLastHead ? Vector3.Distance(__head, _lastHead) / __deltaTime / __size : 0f;
            _lastHead = __head;
            _hasLastHead = true;
            // Thrown, it flies as fast as any swing all the way, spinning or not; twirled for the power slam, it goes round
            // at full strength too, though slower than a swing's blow.
            bool __flying = __swinging && __hammer.IsThrown;
            bool __level = __flying || __twirling;
            Strength = __level ? 1f : __swinging ? StrengthAt(HeadSpeed) : 0f;

            // Charged up fast as a swing (or the twirl) starts, dying down slowly after it.
            float __target = __swinging || __twirling ? 1f : 0f;
            float __takes = __target > Charge ? _settings.chargeUp : _settings.chargeDown;
            Charge = __takes > 0f ? Mathf.MoveTowards(Charge, __target, __deltaTime / __takes) : __target;
            float __swing = Mathf.Max(Charge, Strength);

#if UNITY_EDITOR
            // The streak's colours again every frame in the Editor, so that a change to the asset's shows at once.
            BakeColours();
#endif

            // The streak, followed every frame the hammer shows, unseen where it may not show, so that it fades in from
            // where the head was a frame before rather than reaching back across a blend. Unseen while the hammer flies or
            // is twirled, when a level streak takes over.
            _streak.Advance(__deltaTime);
            _streak.Add(__inner, __outer, __level ? 0f : Strength);
            _streakShowing = _settings.trailMaterial != null &&
                             _streak.Rebuild(_settings.trailLifetime, _settings.trailTaper, _settings.stepLength * __size, _streakColours);
            LayLevelStreaks(__deltaTime, __size, __level, __twirling, (__inner + __outer) * 0.5f, Vector3.Distance(__inner, __outer) * 0.5f);
            Remember(__inner, __outer);

            _arcs.Advance(__deltaTime);
            AddHeadBolts(__deltaTime, __swing, __size, __hammer, __model);
            AddBoltsBack(__deltaTime, __size, __hammer, __model);
            GlowRoundHead(__swing, __hammer, __model);
            _arcs.Rebuild();

            DropSparks(__deltaTime, __swing, __size, __hammer, __model);
            ThrowSparks(__realDeltaTime, __inner, __outer, __size);
            _lastInner = __inner;
            _lastOuter = __outer;
            _hasLastBand = true;
        }

        /// <summary>Bolts jumping between two points of the head, bowing out over it: a few carried, many in a swing.</summary>
        private void AddHeadBolts(float __deltaTime, float __swing, float __size, OctoRobotHammer __hammer, Transform __model)
        {
            _owedBolts += Mathf.Lerp(_settings.idleRate, _settings.swingRate, __swing) * __deltaTime;
            int __count = Mathf.Min(MostBoltsAFrame, Mathf.FloorToInt(_owedBolts));
            _owedBolts -= __count;

            Vector2 __span = Vector2.Lerp(_settings.idleSpan, _settings.swingSpan, __swing) * __hammer.HeadSize.x;
            for (int __i = 0; __i < __count; __i++)
            {
                // Two points of the head about as far apart as wanted, in the hammer's own space, so it goes with the head.
                Vector3 __from = OnHead(__hammer, OnTheHead);
                float __want = Random.Range(__span.x, __span.y);
                Vector3 __to = __from;
                float __best = float.MaxValue;
                for (int __try = 0; __try < 6; __try++)
                {
                    Vector3 __other = OnHead(__hammer, OnTheHead);
                    float __miss = Mathf.Abs(Vector3.Distance(__from, __other) - __want);
                    if (__miss >= __best) continue;

                    __best = __miss;
                    __to = __other;
                }

                _arcs.Add(new ElectricArcs.Bolt
                {
                    From = __from,
                    FromSpace = __model,
                    To = __to,
                    ToSpace = __model,
                    BowWay = (__from + __to) * 0.5f - __hammer.HeadCentre,
                    Bow = Random.Range(0.12f, 0.3f),
                    Jagged = _settings.jagged,
                    Width = _settings.width * 0.5f * __size * Mathf.Lerp(0.75f, 1f, __swing),
                    Lifetime = Random.Range(_settings.lasts.x, _settings.lasts.y),
                    NewShapeEvery = _settings.newShapeEvery,
                    Forks = Random.value < __swing ? _settings.swingForks : 0,
                    SpotSize = Mathf.Lerp(2.2f, 1.5f, __swing),
                    Colour = BoltColour(Mathf.Lerp(_settings.idleBrightness, _settings.swingBrightness, __swing))
                });
            }
        }

        /// <summary>Bolts from the head back to where it was a moment before, while it goes fast: dragged behind it along the swing.</summary>
        private void AddBoltsBack(float __deltaTime, float __size, OctoRobotHammer __hammer, Transform __model)
        {
            if (Strength <= 0.2f || _pathCount < 2)
            {
                _owedBack = 0f;
                return;
            }

            _owedBack += _settings.backRate * Strength * __deltaTime;
            int __count = Mathf.Min(MostBoltsAFrame, Mathf.FloorToInt(_owedBack));
            _owedBack -= __count;

            for (int __i = 0; __i < __count; __i++)
            {
                if (!TryGetPathAt(_clock - Random.Range(_settings.back.x, _settings.back.y), Random.Range(0.15f, 1f), out Vector3 __where)) continue;

                _arcs.Add(new ElectricArcs.Bolt
                {
                    From = OnHead(__hammer, OnTheHead),
                    FromSpace = __model,
                    To = __where,
                    Bow = Random.Range(0.05f, 0.15f),
                    Jagged = _settings.jagged * 1.1f,
                    Width = _settings.width * 0.5f * __size,
                    Lifetime = Random.Range(_settings.lasts.x, _settings.lasts.y) * 0.8f,
                    NewShapeEvery = _settings.newShapeEvery,
                    Forks = 1,
                    SpotSize = 1.6f,
                    Colour = BoltColour(_settings.swingBrightness)
                });
            }
        }

        /// <summary>A soft glow round the head, behind it: its middle hidden by the head itself, so it shows round its edges.</summary>
        private void GlowRoundHead(float __swing, OctoRobotHammer __hammer, Transform __model)
        {
            Color __glow = _settings.colour;
            __glow.a = Mathf.Lerp(_settings.idleGlow, _settings.swingGlow, __swing) * Random.Range(0.85f, 1f);
            if (__glow.a <= 0f) return;

            float __across = __model.TransformVector(new Vector3(__hammer.HeadSize.x, 0f, 0f)).magnitude;
            _arcs.Glow(__model.TransformPoint(__hammer.HeadCentre), __across * 0.9f, __glow, false);
        }

        /// <summary>Now and then a spark dropping off the carried head, anywhere on it: fewer as it charges up for a swing.</summary>
        private void DropSparks(float __deltaTime, float __swing, float __size, OctoRobotHammer __hammer, Transform __model)
        {
            if (_sparks == null) return;

            _owedDrops += _settings.idleSparks * (1f - __swing) * __deltaTime;
            var __emit = new ParticleSystem.EmitParams();
            for (int __i = 0; __i < MostSparksAFrame && _owedDrops >= 1f; __i++)
            {
                _owedDrops -= 1f;
                __emit.position = __model.TransformPoint(OnHead(__hammer, OnTheHead));
                __emit.velocity = Random.onUnitSphere * (_settings.sparkScatter * 0.35f * __size * Random.Range(0.3f, 1f));
                _sparks.Emit(__emit, 1);
            }
        }

        /// <summary>
        /// The sparks owed for the head's going fast from last frame's band to this one's, thrown from between the two,
        /// carried on a little along the swing and scattered.
        /// </summary>
        private void ThrowSparks(float __realDeltaTime, Vector3 __inner, Vector3 __outer, float __size)
        {
            if (_sparks == null || !_hasLastBand || Strength <= 0.3f || __realDeltaTime <= 0f)
            {
                _owedSparks = 0f;
                return;
            }

            Vector3 __head = (__inner + __outer) * 0.5f;
            Vector3 __lastHead = (_lastInner + _lastOuter) * 0.5f;
            _owedSparks += Vector3.Distance(__head, __lastHead) / __size * _settings.sparksPerMetre * Mathf.InverseLerp(0.3f, 1f, Strength);
            int __count = Mathf.Min(MostSparksAFrame, Mathf.FloorToInt(_owedSparks));
            if (__count <= 0) return;

            _owedSparks -= __count;
            Vector3 __headVelocity = (__head - __lastHead) / __realDeltaTime;
            var __emit = new ParticleSystem.EmitParams();
            for (int __i = 0; __i < __count; __i++)
            {
                float __across = Random.Range(0.2f, 1f);
                Vector3 __from = Vector3.Lerp(_lastInner, _lastOuter, __across);
                Vector3 __to = Vector3.Lerp(__inner, __outer, __across);
                __emit.position = Vector3.Lerp(__from, __to, Random.value);
                __emit.velocity = __headVelocity * _settings.sparkCarry + Random.onUnitSphere * (_settings.sparkScatter * __size * Random.Range(0.3f, 1f));
                _sparks.Emit(__emit, 1);
            }
        }

        /// <summary>
        /// The level streaks, one frame on (see the class's summary): along a thrown hammer's flight, out and back, and round
        /// the power slam's twirl. Each throw or twirl starts one afresh, from where the head was a frame before it started,
        /// so that it meets the swing's streak there; once over, it gets nothing more and dies away where it lies.
        /// </summary>
        private void LayLevelStreaks(float __deltaTime, float __size, bool __laying, bool __twirl, Vector3 __head, float __halfWidth)
        {
            Vector3 __lastHead = (_lastInner + _lastOuter) * 0.5f;
            if (__laying && (!_wasLaying || __twirl != _levelTwirl[_levelNow]))
            {
                _levelNow = (_levelNow + 1) % _levelStreaks.Length;
                _levelStreaks[_levelNow].Clear();
                _levelTwirl[_levelNow] = __twirl;
                _levelWay = _robot.transform.forward;
                _hasLevelAcross = false;
                if (_hasLastBand)
                {
                    LevelWay(__head - __lastHead);
                    Vector3 __across = LevelAcross(__halfWidth);
                    _levelStreaks[_levelNow].Add(__lastHead - __across, __lastHead + __across, 1f);
                }
            }
            else if (__laying && _hasLastBand)
            {
                LevelWay(__head - __lastHead);
            }

            _wasLaying = __laying;
            for (int __i = 0; __i < _levelStreaks.Length; __i++)
            {
                bool __laid = __laying && __i == _levelNow;
                if (!__laid && !_levelShowing[__i]) continue;

                SwingTrailRibbon __streak = _levelStreaks[__i];
                __streak.Advance(__deltaTime);
                if (__laid)
                {
                    Vector3 __across = LevelAcross(__halfWidth);
                    __streak.Add(__head - __across, __head + __across, 1f);
                }

                float __lasts = _levelTwirl[__i] ? _settings.twirlTrailLifetime : _settings.flightTrailLifetime;
                _levelShowing[__i] = _settings.trailMaterial != null &&
                                     __streak.Rebuild(__lasts, _settings.trailTaper, _settings.stepLength * __size, _streakColours);
            }
        }

        /// <summary>The way the head goes, from how far it went this frame; kept as it was while it hardly moves.</summary>
        private void LevelWay(Vector3 __went)
        {
            if (__went.sqrMagnitude > 1e-6f) _levelWay = __went.normalized;
        }

        /// <summary>
        /// Half a level streak's band, <paramref name="__halfWidth"/> long: level and square to the way the head goes, so
        /// that the hammer's spin never turns it end on to its path, and out to the same side as the last one, so that the
        /// streak never twists, not where a thrown hammer turns for home nor all the way round the twirl. Seen edge on it is
        /// turned to face the camera, as all of the streak is (the material's Face Camera From), for whatever camera draws it.
        /// </summary>
        private Vector3 LevelAcross(float __halfWidth)
        {
            Vector3 __across = Vector3.Cross(Vector3.up, _levelWay);
            if (__across.sqrMagnitude < 1e-6f) __across = _hasLevelAcross ? _levelAcross : _robot.transform.right;

            __across.Normalize();
            if (_hasLevelAcross && Vector3.Dot(__across, _levelAcross) < 0f) __across = -__across;
            _levelAcross = __across;
            _hasLevelAcross = true;
            return __across * __halfWidth;
        }

        /// <summary>The swing's streak, and the level ones, each while it shows.</summary>
        private void DrawStreaks(int __layer)
        {
            Material __material = _settings.trailMaterial;
            if (__material == null) return;

            if (_streakShowing) DrawStreak(_streak, __material, __layer, null);
            for (int __i = 0; __i < _levelStreaks.Length; __i++)
            {
                if (_levelShowing[__i]) DrawStreak(_levelStreaks[__i], __material, __layer, _levelLook);
            }
        }

        private static void DrawStreak(SwingTrailRibbon __streak, Material __material, int __layer, MaterialPropertyBlock __look)
        {
            var __params = new RenderParams(__material)
            {
                layer = __layer,
                worldBounds = __streak.Bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
                matProps = __look
            };

            Graphics.RenderMesh(__params, __streak.Mesh, 0, Matrix4x4.identity);
        }

        /// <summary>Everything let go: for a hammer put away, or a robot put somewhere new.</summary>
        private void Forget()
        {
            _arcs?.Clear();
            _streak?.Clear();
            _streakShowing = false;
            for (int __i = 0; __i < _levelStreaks.Length; __i++)
            {
                _levelStreaks[__i]?.Clear();
                _levelShowing[__i] = false;
            }

            _wasLaying = false;
            _pathCount = 0;
            _pathNewest = -1;
            _hasLastHead = false;
            _hasLastBand = false;
            _owedBolts = _owedBack = _owedSparks = _owedDrops = 0f;
            HeadSpeed = 0f;
            Strength = 0f;
            Charge = 0f;
            _forgotten = true;
        }

        /// <summary>How strongly the head leaves its streak at <paramref name="__headSpeed"/>, in metres a second at Size 1: 0 to 1.</summary>
        private float StrengthAt(float __headSpeed)
        {
            float __full = Mathf.Max(_settings.fullFromSpeed, _settings.showFromSpeed + 0.01f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_settings.showFromSpeed, __full, __headSpeed));
        }

        private Color BoltColour(float __brightness)
        {
            Color __colour = Color.Lerp(_settings.colour, _settings.otherColour, Random.value);
            __colour.a = __brightness;
            return __colour;
        }

        private void Remember(Vector3 __inner, Vector3 __outer)
        {
            _pathNewest = (_pathNewest + 1) % PathFrames;
            _pathCount = Mathf.Min(_pathCount + 1, PathFrames);
            _path[_pathNewest] = new PathPoint { Time = _clock, Inner = __inner, Outer = __outer };
        }

        /// <summary>
        /// Where the band across the head was at <paramref name="__time"/>, in its own clock, <paramref name="__across"/> of
        /// the way from its inner edge to its outer one: between the two frames either side of then, or the oldest one
        /// remembered. False with nothing remembered.
        /// </summary>
        private bool TryGetPathAt(float __time, float __across, out Vector3 __where)
        {
            __where = Vector3.zero;
            if (_pathCount == 0) return false;

            PathPoint __newer = _path[_pathNewest];
            for (int __back = 1; __back < _pathCount; __back++)
            {
                PathPoint __older = _path[(_pathNewest - __back + PathFrames) % PathFrames];
                if (__older.Time <= __time)
                {
                    float __t = Mathf.InverseLerp(__older.Time, __newer.Time, __time);
                    __where = Vector3.Lerp(Vector3.Lerp(__older.Inner, __newer.Inner, __t), Vector3.Lerp(__older.Outer, __newer.Outer, __t), __across);
                    return true;
                }

                __newer = __older;
            }

            __where = Vector3.Lerp(__newer.Inner, __newer.Outer, __across);
            return true;
        }

        /// <summary>
        /// A band across the head, along the handle through the head's middle, in the world, <paramref name="__width"/> head
        /// lengths that way wide.
        /// </summary>
        private static void Band(OctoRobotHammer __hammer, Transform __model, float __width, out Vector3 __inner, out Vector3 __outer)
        {
            var __half = new Vector3(0f, __hammer.HeadSize.y * 0.5f * __width, 0f);
            __inner = __model.TransformPoint(__hammer.HeadCentre - __half);
            __outer = __model.TransformPoint(__hammer.HeadCentre + __half);
        }

        /// <summary>A point anywhere on the head's box, grown <paramref name="__out"/> times, in the hammer's own space: each face as likely as its size.</summary>
        private static Vector3 OnHead(OctoRobotHammer __hammer, float __out)
        {
            Vector3 __half = __hammer.HeadSize * (0.5f * __out);
            float __facesX = __half.y * __half.z;
            float __facesY = __half.x * __half.z;
            float __facesZ = __half.x * __half.y;
            float __pick = Random.value * (__facesX + __facesY + __facesZ);
            float __sign = Random.value < 0.5f ? -1f : 1f;

            Vector3 __at;
            if (__pick < __facesX) __at = new Vector3(__sign * __half.x, Random.Range(-__half.y, __half.y), Random.Range(-__half.z, __half.z));
            else if (__pick < __facesX + __facesY) __at = new Vector3(Random.Range(-__half.x, __half.x), __sign * __half.y, Random.Range(-__half.z, __half.z));
            else __at = new Vector3(Random.Range(-__half.x, __half.x), Random.Range(-__half.y, __half.y), __sign * __half.z);

            return __hammer.HeadCentre + __at;
        }

        /// <summary>The sparks at the robot's size: their holder scaled to it, and their fall with it (it does not scale on its own).</summary>
        private void FollowSize()
        {
            if (_robot == null || _sparksHolder == null || _sparks == null) return;

            float __size = Mathf.Max(0.01f, _robot.Size);
            _sparksHolder.localScale = Vector3.one * __size;

            ParticleSystem.MainModule __main = _sparks.main;
            __main.gravityModifierMultiplier = _sparkGravity * __size;
        }

        private void BakeColours()
        {
            Gradient __colour = _settings != null && _settings.trailColour != null ? _settings.trailColour : OctoRobotHammerSettings.DefaultTrailColour();
            for (int __i = 0; __i < ColourSteps; __i++) _streakColours[__i] = __colour.Evaluate(__i / (ColourSteps - 1f));
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleSizeChanged(OctoRobot __robot)
        {
            FollowSize();
        }

        #endregion

        #region [ ===== Gizmos ===== ]

        /// <summary>Where the streak crosses the head (blue), and the head's box the bolts jump over.</summary>
        private void OnDrawGizmosSelected()
        {
            OctoRobotHammer __hammer = Hammer;
            Transform __model = __hammer != null ? __hammer.Model : null;
            if (__model == null) return;

            Band(__hammer, __model, _settings != null ? _settings.trailWidth : 1f, out Vector3 __inner, out Vector3 __outer);
            Gizmos.color = new Color(0.45f, 0.65f, 1f, 0.9f);
            Gizmos.DrawLine(__inner, __outer);

            Gizmos.matrix = __model.localToWorldMatrix;
            Gizmos.DrawWireCube(__hammer.HeadCentre, __hammer.HeadSize * OnTheHead);
            Gizmos.matrix = Matrix4x4.identity;
        }

        #endregion
    }
}
