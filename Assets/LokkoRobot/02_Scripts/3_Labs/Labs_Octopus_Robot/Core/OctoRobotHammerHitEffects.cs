using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// What shows where a blow of the hammer lands (see <see cref="OctoRobotHammer"/>), on the player's robot: a burst,
    /// bolts of electricity thrown out from it, a wave of electricity spreading out from it, and the super punch's heat
    /// haze. It plays on whatever the blow lands on: a red robot, a pogo, a character on foot, or a wall someone clings to.
    /// It comes on top of the robot's own punch impact, which every blow shows, all but the punch's white ring while there
    /// is a wave: the wave is the hammer's ring (see <see cref="OctoRobotEffects.ShowsPunchRing"/>).
    /// <para>
    /// The burst is a prefab laid out for a robot as built, its sparks thrown along its forward. The electric one
    /// (OctoRobot_HammerElectricImpact) is a white-blue flash where the head meets it, a bubble of force bursting out round
    /// it, sparks every which way and a spray of them on the way the head was swinging, and glittering bits hanging after;
    /// the fire one (OctoRobot_HammerImpact) is a flare, sparks, embers, fire and smoke. It plays at the robot's
    /// <see cref="OctoRobot.Size"/> times Size, brought a little out towards the camera so the body the blow landed on does
    /// not hide half of it, turned to the head's own swing, so a sideways blow sprays its sparks on sideways and a
    /// downward one into the ground and up off it.
    /// </para>
    /// <para>
    /// The bolts (see <see cref="ElectricArcs"/>) leap from that point out every which way, more of them towards the camera
    /// and up than into what was hit, crackling through new shapes and forking, for a moment.
    /// </para>
    /// <para>
    /// The wave is a ring of bolts round that point, facing the camera, spreading out fast and slowing: broken into pieces
    /// with gaps between them, each jagged and forked, their ends in and out of the ring, so it is never a clean circle; the
    /// pieces go one by one as it fades. Its material (OctoRobotElectric_Wave) is a deeper, darker electricity than the
    /// bolts', covering more of what is behind it than adding to it, so the level's bright floor and walls and its bloom do
    /// not wash it out.
    /// </para>
    /// <para>
    /// The haze is VFX_Distortion_Superpunch (from Player_Lokko, the SUPERPUNCH lab's player; the red robots' punches play it
    /// too, through <see cref="OctoRobotSuperPunchEffects"/>): a copy made for the robot as built (Size 1), under this
    /// object, which is scaled to the robot's Size times its Size (Heat Haze tab): a hammer blow's is a little bigger than a
    /// red robot's punch's.
    /// </para>
    /// <para>
    /// Copies of the burst and the haze play in turn, so blows landing close together each get their own. All of it plays
    /// in the world, at the point the blow lands, on game time: it hangs in the air through the blow's hit stop.
    /// </para>
    /// <para>
    /// The Inspector has a tab for each of the four (Burst, Bolts, Wave, Heat Haze). That is layout only: the fields are
    /// plain serialized fields, in the order they were added.
    /// </para>
    /// </summary>
    [TypeInfoBox("What shows where a hammer blow lands: a burst, bolts of electricity, a broken electric wave in place of " +
                 "the punch's white ring, and a heat haze. All of it grows with the robot's Size. Hover over a name to see " +
                 "what it does.")]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public class OctoRobotHammerHitEffects : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>
        /// How far, at the least, the head must go against the robot from one frame to the next, in metres at Size 1, for
        /// that to count as the way it swings. A swing goes several metres a frame (the two-handed blow about 7 at 60 frames
        /// a second). Creeping through a hit stop it goes well under one; before this, such a creep (measured in the world,
        /// the robot's own shoves in it) could be taken for the way it swings and turn the burst's sparks back at the robot.
        /// </summary>
        private const float SwingStep = 0.5f;

        #endregion

        #region [ ===== Inspector Fields ===== ]

        // Laid out on tabs, one for each part of what shows (Burst, Bolts, Wave, Heat Haze), with sections inside them.
        // Layout only: the fields are in the order they were added, and their names and values are as they were.

        // ---- Burst tab ----

        [SerializeField]
        [TabGroup("Tabs", "Burst", SdfIconType.BrightnessHighFill, TextColor = "#FFD27F", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Burst/Burst", "Flash, bubble and sparks, made for a robot as built")]
        [LabelText("Prefab")]
        [AssetsOnly]
        [InfoBox("None: hammer blows play no burst.", InfoMessageType.Warning, "@_burstPrefab == null")]
        [Tooltip("The burst where a hammer blow lands, laid out for a robot as built, its sparks thrown along its forward " +
                 "(turned to the head's swing as it plays): OctoRobot_HammerElectricImpact (flash, a bubble of force, " +
                 "sparks), or the fire one, OctoRobot_HammerImpact. None: no burst.")]
        private GameObject _burstPrefab;

        [SerializeField]
        [TitleGroup("Tabs/Burst/Burst")]
        [LabelText("Size")]
        [SuffixLabel("× the robot's Size", true)]
        [Tooltip("How big the burst plays, against the robot it was laid out for: 1 just as made. It grows with the " +
                 "robot's Size either way, and its sparks fly as much further.")]
        [MinValue(0.01)] private float _burstSize = 1f;

        [SerializeField]
        [TitleGroup("Tabs/Burst/Placing", "Where it plays, and how many blows can show at once")]
        [LabelText("Out Towards The Camera")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far out towards the camera from where the blow lands the burst, the bolts and the wave play, so the " +
                 "body the blow landed on does not hide half of them. The hammer's head is about 7 m across at Size 1.")]
        [MinValue(0)] private float _towardCamera = 5f;

        [SerializeField]
        [TitleGroup("Tabs/Burst/Placing")]
        [LabelText("Copies")]
        [Tooltip("How many copies of the burst, and of the wave, to keep ready, so blows landing close together each get " +
                 "their own.")]
        [MinValue(1)] private int _burstCopies = 3;

        // ---- Bolts tab ----

        [SerializeField]
        [TabGroup("Tabs", "Bolts", SdfIconType.LightningFill, TextColor = "#8FB8FF")]
        [TitleGroup("Tabs/Bolts/Look", "How bright their white middle and glow are is on the material")]
        [LabelText("Material")]
        [AssetsOnly]
        [InfoBox("None: hammer blows throw out no bolts.", InfoMessageType.Warning, "@_boltMaterial == null")]
        [Tooltip("The bolts' material, on the Octo/Robot Electric Arc shader: OctoRobotElectric_Arc. None: no bolts.")]
        private Material _boltMaterial;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Throw", "Leaping out from where the blow lands")]
        [LabelText("How Many")]
        [Tooltip("How many long bolts leap out, forked; half as many short ones crackle round where it lands.")]
        [MinValue(0)] private int _bolts = 9;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Throw")]
        [LabelText("Reach")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far out the long bolts reach, at most, at Size 1: the short ones a third as far. The robot is about " +
                 "27 m tall at Size 1.")]
        [MinValue(0)] private float _boltReach = 20f;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Throw")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the longest-lasting bolt lasts: the others go a little sooner.")]
        [MinValue(0.02)] private float _boltLasts = 0.35f;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Look")]
        [LabelText("Width")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How wide a long bolt is, glow and all, at Size 1.")]
        [MinValue(0.01)] private float _boltWidth = 1.4f;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Look")]
        [LabelText("Brightness")]
        [Tooltip("How strongly they show, against a single bolt over the hammer's head: many cross where the blow lands, " +
                 "and all of them at full would run together into one white blot there.")]
        [Range(0f, 1f)] private float _boltBrightness = 0.45f;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Throw")]
        [LabelText("New Shape Every")]
        [SuffixLabel("s", true)]
        [Tooltip("How often a bolt jumps to a new shape, its brightness jumping with it.")]
        [MinValue(0.01)] private float _boltNewShapeEvery = 0.03f;

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Look")]
        [LabelText("Colour")]
        [Tooltip("The glow round the bolts: an electric blue. Their middle is white.")]
        private Color _boltColour = new Color(0.45f, 0.6f, 1f, 1f);

        [SerializeField]
        [TitleGroup("Tabs/Bolts/Look")]
        [LabelText("Other Colour")]
        [Tooltip("Some bolts glow this instead, or anything between the two: a violet.")]
        private Color _boltOtherColour = new Color(0.62f, 0.42f, 1f, 1f);

        // ---- Wave tab ----

        [SerializeField]
        [TabGroup("Tabs", "Wave", SdfIconType.Broadcast, TextColor = "#A29BFF")]
        [TitleGroup("Tabs/Wave/Look", "A broken ring of darker electricity, in place of the punch's white ring")]
        [LabelText("Material")]
        [AssetsOnly]
        [InfoBox("None: no wave. Hammer blows show the punch's white ring, as any punch does.", InfoMessageType.Warning,
                 "@_waveMaterial == null")]
        [Tooltip("The wave's material, on the Octo/Robot Electric Arc shader: OctoRobotElectric_Wave, a deeper, darker " +
                 "electricity than the bolts', so the bright level does not wash it out. None: no wave, and the hammer's " +
                 "blows show the punch's white ring as any punch does.")]
        private Material _waveMaterial;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Shape", "Pieces with gaps between them, never a clean circle")]
        [LabelText("Pieces")]
        [Tooltip("How many bolts the ring is broken into, each a piece of the way round with a gap after it.")]
        [MinValue(1)] private int _wavePieces = 8;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Shape")]
        [LabelText("Way Round Covered")]
        [Tooltip("How much of the way round the pieces cover, on average; the rest is gaps between them.")]
        [Range(0.2f, 1f)] private float _waveCover = 0.82f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Spread", "Out fast at first, slowing, breaking up as it fades")]
        [LabelText("Radius (m at Size 1)")]
        [MinMaxSlider(0f, 60f, true)]
        [Tooltip("How far out from where the blow lands it starts, and how far it spreads to, at Size 1: out past the " +
                 "burst's white glow, and on the screen whole at the robot's camera.")]
        private Vector2 _waveSpread = new Vector2(4f, 19f);

        [SerializeField]
        [TitleGroup("Tabs/Wave/Spread")]
        [LabelText("Spreads In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to spread out that far: fast at first, slowing as it goes.")]
        [MinValue(0.02)] private float _waveSpreadTime = 0.25f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Spread")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the longest-lasting piece lasts: the others go a little sooner, so it breaks up as it fades.")]
        [MinValue(0.02)] private float _waveLasts = 0.45f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Look")]
        [LabelText("Width")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How wide its bolts are, glow and all, at Size 1.")]
        [MinValue(0.01)] private float _waveWidth = 3.2f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Shape")]
        [LabelText("Jagged")]
        [Tooltip("How far its kinks push each piece aside, against the piece's length: 0 a smooth ring, about 0.2 lightning " +
                 "(which, on pieces this long, breaks the ring up into squiggles).")]
        [Range(0f, 0.5f)] private float _waveJagged = 0.14f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Shape")]
        [LabelText("Wobble")]
        [Tooltip("How far in or out of the ring each piece's ends sit, at most, against its radius, so it is not a circle.")]
        [Range(0f, 0.3f)] private float _waveWobble = 0.06f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Shape")]
        [LabelText("Forks")]
        [Tooltip("How many forks a piece has, at most: each has anything from none to this many.")]
        [Range(0, ElectricArcs.MaxForks)] private int _waveForks = 2;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Look")]
        [LabelText("Strength")]
        [Tooltip("How strongly it shows. How bright and how dark it is is on its material.")]
        [Range(0f, 1f)] private float _waveStrength = 1f;

        [SerializeField]
        [TitleGroup("Tabs/Wave/Look")]
        [LabelText("Colour")]
        [Tooltip("The glow round its bolts: a dark navy, round their light blue middle (its material's Core Colour), so " +
                 "it reads against the bright floor and the blue walls alike.")]
        private Color _waveColour = new Color(0.03f, 0.07f, 0.32f, 1f);

        [SerializeField]
        [TitleGroup("Tabs/Wave/Look")]
        [LabelText("Other Colour")]
        [Tooltip("Some pieces glow this instead, or anything between the two: a dark indigo.")]
        private Color _waveOtherColour = new Color(0.1f, 0.05f, 0.3f, 1f);

        // ---- Heat Haze tab ----

        [SerializeField]
        [TabGroup("Tabs", "Heat Haze", SdfIconType.ThermometerHigh, TextColor = "#FF9E7A")]
        [TitleGroup("Tabs/Heat Haze/Haze", "The super punch's, made for the robot as built and grown with its Size")]
        [LabelText("Haze")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The super punch's heat haze where a hammer blow lands: a copy of VFX_Distortion_Superpunch from " +
                 "Player_Lokko, at the red robots' size for a robot as built.")]
        private ParticleSystem _distortion;

        [SerializeField]
        [TitleGroup("Tabs/Heat Haze/Haze")]
        [LabelText("Size")]
        [SuffixLabel("× a red robot's punch's", true)]
        [Tooltip("How big the haze is, against the one a red robot's punch makes: 1 just as big. A hammer blow's is a " +
                 "little bigger, since it hits harder. It grows with the robot's Size either way.")]
        [MinValue(0.01)] private float _size = 1.25f;

        [SerializeField]
        [TitleGroup("Tabs/Heat Haze/Haze")]
        [LabelText("Copies")]
        [Tooltip("How many copies of the haze to keep ready, so blows landing close together (on two things in one " +
                 "swing, say) each get their own.")]
        [MinValue(1)] private int _copies = 3;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotHammer _hammer;
        private OctoRobotEffects _effects;
        private ParticleSystem[] _hazes = new ParticleSystem[0];
        private int _next;

        private Burst[] _bursts = new Burst[0];
        private int _nextBurst;
        private ElectricArcs _boltArcs;

        private ElectricArcs _waveArcs;
        private Wave[] _waves = new Wave[0];
        private int _nextWave;

        // The hammer's head as last drawn and the way it was last seen swinging, both against the robot (its own object
        // stays at scale 1, so in metres), so that the robot's own going (a step, a shove back off a wall) is left out.
        private Vector3 _lastHead;
        private bool _hasLastHead;
        private Vector3 _lastWay;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>
        /// Whether a blow of the hammer shows the electric wave in place of the punch's white ring: while this is on and has
        /// the wave's material. For a blow of the hammer thrown (see OctoRobotHammerThrow), which lands out of the hand.
        /// </summary>
        public bool ShowsWave => isActiveAndEnabled && _waveArcs != null;

        /// <summary>Whether the robot's blows are the hammer's: while it holds one.</summary>
        private bool HoldsHammer => _robot != null && _robot.Animation != null && _robot.Animation.HasWeapon;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponentInParent<OctoRobot>();
            _hammer = _robot != null ? _robot.GetComponent<OctoRobotHammer>() : null;
            _effects = _robot != null ? _robot.GetComponent<OctoRobotEffects>() : null;
            MakeBursts();
            if (_boltMaterial != null) _boltArcs = new ElectricArcs();
            MakeWaves();
            if (_distortion == null) return;

            // The authored haze and copies beside it, played in turn.
            _hazes = new ParticleSystem[Mathf.Max(1, _copies)];
            _hazes[0] = _distortion;
            for (int __i = 1; __i < _hazes.Length; __i++) _hazes[__i] = Instantiate(_distortion, _distortion.transform.parent);
        }

        private void Start()
        {
            if (_robot != null) _robot.SizeChanged += HandleSizeChanged;
            FollowSize();
        }

        private void OnEnable()
        {
            OctoRobotCombat.AnyPunchLanded += HandlePunchLanded;
            OctoRobotCombat.AnyWallPunch += HandleWallPunch;
        }

        private void OnDisable()
        {
            OctoRobotCombat.AnyPunchLanded -= HandlePunchLanded;
            OctoRobotCombat.AnyWallPunch -= HandleWallPunch;
            _hasLastHead = false;
            _boltArcs?.Clear();
            _waveArcs?.Clear();
            foreach (Wave __wave in _waves) __wave.Going = false;
            if (_effects != null) _effects.ShowsPunchRing = true;
        }

        private void OnDestroy()
        {
            if (_robot != null) _robot.SizeChanged -= HandleSizeChanged;
            _boltArcs?.Dispose();
            _boltArcs = null;
            _waveArcs?.Dispose();
            _waveArcs = null;
        }

        private void OnValidate()
        {
            if (Application.isPlaying && _robot != null) FollowSize();
        }

        /// <summary>
        /// After the robot's fists and head have landed their blows this frame (OctoRobotCombat, 100): the bolts and waves
        /// of this frame's blows and earlier ones, whether the robot's blows show the punch's white ring or the wave (the
        /// wave while it holds the hammer), and where the head is, so that a blow landing next frame knows the way it was
        /// swinging.
        /// </summary>
        private void LateUpdate()
        {
            float __deltaTime = Time.deltaTime;
            Step(_boltArcs, _boltMaterial, __deltaTime);
            SpreadWaves(__deltaTime);
            Step(_waveArcs, _waveMaterial, __deltaTime);
            if (_effects != null) _effects.ShowsPunchRing = !(_waveArcs != null && HoldsHammer);

            if (_robot == null || !TryGetHead(out Vector3 __head))
            {
                _hasLastHead = false;
                return;
            }

            // Only a swing's step counts as the way it swings: not the head creeping through a hit stop.
            Vector3 __local = _robot.transform.InverseTransformPoint(__head);
            Vector3 __went = __local - _lastHead;
            if (_hasLastHead && IsSwingStep(__went)) _lastWay = __went.normalized;
            _lastHead = __local;
            _hasLastHead = true;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The haze at the robot's size, times Size: this object scaled to it.</summary>
        private void FollowSize()
        {
            if (_robot != null) transform.localScale = Vector3.one * (_robot.Size * _size);
        }

        /// <summary>The next copy of the haze at <paramref name="__point"/>: the first one not still playing, or the one due next if all are.</summary>
        private void PlayAt(Vector3 __point)
        {
            if (_hazes.Length == 0) return;

            ParticleSystem __haze = _hazes[_next];
            for (int __i = 0; __i < _hazes.Length; __i++)
            {
                int __index = (_next + __i) % _hazes.Length;
                if (_hazes[__index].isPlaying) continue;

                __haze = _hazes[__index];
                _next = __index;
                break;
            }

            _next = (_next + 1) % _hazes.Length;
            __haze.transform.SetPositionAndRotation(__point, _robot != null ? _robot.transform.rotation : transform.rotation);
            __haze.Clear(true);
            __haze.Play(true);
        }

        /// <summary>
        /// The copies of the burst, stopped, under a holder of their own on the robot's object (which stays at scale 1),
        /// each with its systems' fall and drag as made, to be scaled with it as it plays.
        /// </summary>
        private void MakeBursts()
        {
            if (_burstPrefab == null || _robot == null) return;

            var __holder = new GameObject("Hammer Bursts").transform;
            __holder.SetParent(_robot.transform, false);
            _bursts = new Burst[Mathf.Max(1, _burstCopies)];

            for (int __c = 0; __c < _bursts.Length; __c++)
            {
                GameObject __copy = Instantiate(_burstPrefab, __holder);
                __copy.name = _burstPrefab.name + "_" + __c;
                _bursts[__c] = new Burst(__copy);
            }
        }

        /// <summary>
        /// Where a blow landing at <paramref name="__point"/> shows its burst and bolts: Out Towards The Camera at
        /// <paramref name="__cameraAt"/> from there (no more than half way), so the body it landed on does not hide them.
        /// </summary>
        private Vector3 TowardCamera(Vector3 __point, Vector3 __cameraAt)
        {
            if (_robot == null) return __point;

            Vector3 __toCamera = __cameraAt - __point;
            float __distance = __toCamera.magnitude;
            if (__distance <= 1e-3f) return __point;

            float __size = Mathf.Max(0.01f, _robot.Size);
            return __point + __toCamera * (Mathf.Min(_towardCamera * __size, __distance * 0.5f) / __distance);
        }

        /// <summary>
        /// The next copy of the burst at <paramref name="__point"/> (already brought out towards the camera), its sparks thrown
        /// on the way the head was swinging, at the robot's size.
        /// </summary>
        private void PlayBurst(Vector3 __point, float __scale = 1f)
        {
            if (_bursts.Length == 0 || _robot == null) return;

            float __size = Mathf.Max(0.01f, _robot.Size);
            Vector3 __way = SwingWay();
            Vector3 __up = Mathf.Abs(Vector3.Dot(__way, Vector3.up)) > 0.98f ? _robot.transform.forward : Vector3.up;

            Burst __burst = _bursts[_nextBurst];
            _nextBurst = (_nextBurst + 1) % _bursts.Length;
            __burst.Play(__point, Quaternion.LookRotation(__way, __up), __size * _burstSize * Mathf.Max(0.01f, __scale));
        }

        /// <summary>
        /// Bolts leaping out from round <paramref name="__point"/> (already brought out towards the camera at
        /// <paramref name="__cameraAt"/>): the long ones forked, out every which way, more of them towards the camera and up
        /// than into what was hit; half as many short ones crackling round the point itself. Each starts a little way out
        /// from the point, along its own way, so they leave it apart rather than all from one white knot.
        /// </summary>
        private void Discharge(Vector3 __point, Vector3 __cameraAt)
        {
            if (_boltArcs == null || _robot == null || _bolts <= 0) return;

            float __size = Mathf.Max(0.01f, _robot.Size);
            Vector3 __toCamera = __cameraAt - __point;
            __toCamera = __toCamera.sqrMagnitude > 1e-6f ? __toCamera.normalized : -_robot.transform.forward;

            for (int __i = 0; __i < _bolts + _bolts / 2; __i++)
            {
                bool __long = __i < _bolts;
                Vector3 __way = (Random.onUnitSphere + __toCamera * 0.45f + Vector3.up * 0.2f).normalized;
                float __reach = _boltReach * __size * (__long ? Random.Range(0.55f, 1f) : Random.Range(0.18f, 0.35f));
                Color __colour = Color.Lerp(_boltColour, _boltOtherColour, Random.value);
                __colour.a = _boltBrightness;

                _boltArcs.Add(new ElectricArcs.Bolt
                {
                    From = __point + __way * (__reach * Random.Range(0.08f, 0.2f)),
                    To = __point + __way * __reach,
                    Bow = Random.Range(0.05f, 0.2f),
                    Jagged = 0.24f,
                    Width = _boltWidth * 0.5f * __size * (__long ? Random.Range(0.8f, 1.2f) : 0.6f),
                    Lifetime = _boltLasts * (__long ? Random.Range(0.6f, 1f) : Random.Range(0.35f, 0.7f)),
                    NewShapeEvery = _boltNewShapeEvery,
                    Forks = __long ? 2 : 0,
                    SpotSize = 0f,
                    Colour = __colour
                });
            }
        }

        /// <summary>
        /// The ring of a blow at <paramref name="__point"/> (already brought out towards the camera at
        /// <paramref name="__cameraAt"/>): the next wave's space put there, facing the camera, at the size it starts at,
        /// and its pieces laid round it. One piece in each share of the way round, Way Round Covered of it give or take, a
        /// little off the middle of its share, from a turn of its own each time; each bowed out to follow the ring, its ends
        /// in or out of it (Wobble), jagged and forked, lasting a little less than the longest.
        /// </summary>
        private void Spread(Vector3 __point, Vector3 __cameraAt)
        {
            if (_waveArcs == null || _waves.Length == 0 || _robot == null || _wavePieces <= 0) return;

            float __size = Mathf.Max(0.01f, _robot.Size);
            Wave __wave = _waves[_nextWave];
            _nextWave = (_nextWave + 1) % _waves.Length;

            Vector3 __fromCamera = __point - __cameraAt;
            if (__fromCamera.sqrMagnitude < 1e-6f) __fromCamera = _robot.transform.forward;
            Vector3 __up = Mathf.Abs(Vector3.Dot(__fromCamera.normalized, Vector3.up)) > 0.98f ? _robot.transform.forward : Vector3.up;
            __wave.From = Mathf.Max(0.01f, _waveSpread.x * __size);
            __wave.To = Mathf.Max(__wave.From, _waveSpread.y * __size);
            __wave.Age = 0f;
            __wave.Going = true;
            __wave.Space.SetPositionAndRotation(__point, Quaternion.LookRotation(__fromCamera, __up));
            __wave.Space.localScale = Vector3.one * __wave.From;

            float __share = Mathf.PI * 2f / _wavePieces;
            float __turn = Random.value * __share;
            for (int __i = 0; __i < _wavePieces; __i++)
            {
                float __half = __share * 0.5f * Mathf.Clamp01(_waveCover * Random.Range(0.75f, 1.25f));
                float __middle = __turn + __share * (__i + Random.Range(-0.15f, 0.15f));
                Color __colour = Color.Lerp(_waveColour, _waveOtherColour, Random.value);
                __colour.a = _waveStrength;

                _waveArcs.Add(new ElectricArcs.Bolt
                {
                    From = OnRing(__middle - __half, 1f + Random.Range(-_waveWobble, _waveWobble)),
                    FromSpace = __wave.Space,
                    To = OnRing(__middle + __half, 1f + Random.Range(-_waveWobble, _waveWobble)),
                    ToSpace = __wave.Space,
                    BowWay = OnRing(__middle, 1f),

                    // An arc of a circle bows out half the tangent of a quarter of the angle it spans, against its chord.
                    Bow = Mathf.Tan(__half * 0.5f) * 0.5f,
                    Jagged = _waveJagged,
                    Width = _waveWidth * 0.5f * __size * Random.Range(0.85f, 1.15f),
                    Lifetime = _waveLasts * Random.Range(0.65f, 1f),
                    NewShapeEvery = _boltNewShapeEvery,
                    Forks = Random.Range(0, _waveForks + 1),
                    SpotSize = 0f,
                    Colour = __colour
                });
            }
        }

        /// <summary>
        /// The waves going, spread out by <paramref name="__deltaTime"/> of game time: each one's space scaled to its radius
        /// now, from where it starts to where it spreads to over Spreads In, fast at first and slowing; still through a
        /// hit stop, as its bolts are.
        /// </summary>
        private void SpreadWaves(float __deltaTime)
        {
            for (int __i = 0; __i < _waves.Length; __i++)
            {
                Wave __wave = _waves[__i];
                if (!__wave.Going) continue;

                __wave.Age += __deltaTime;
                float __left = 1f - Mathf.Clamp01(__wave.Age / Mathf.Max(0.01f, _waveSpreadTime));
                __wave.Space.localScale = Vector3.one * Mathf.Lerp(__wave.From, __wave.To, 1f - __left * __left * __left);
                if (__wave.Age >= _waveLasts) __wave.Going = false;
            }
        }

        /// <summary>
        /// The spaces the waves' pieces are laid in, under a holder of their own on the robot's object (which stays at
        /// scale 1), as many as the burst has copies; and what draws the pieces. Nothing without the wave's material.
        /// </summary>
        private void MakeWaves()
        {
            if (_waveMaterial == null || _robot == null) return;

            _waveArcs = new ElectricArcs();
            var __holder = new GameObject("Hammer Waves").transform;
            __holder.SetParent(_robot.transform, false);
            _waves = new Wave[Mathf.Max(1, _burstCopies)];

            for (int __w = 0; __w < _waves.Length; __w++)
            {
                var __space = new GameObject("Wave_" + __w).transform;
                __space.SetParent(__holder, false);
                _waves[__w] = new Wave { Space = __space };
            }
        }

        /// <summary>A point on a ring of radius <paramref name="__radius"/> round the middle of a wave's space, facing its forward, <paramref name="__angle"/> radians round.</summary>
        private static Vector3 OnRing(float __angle, float __radius)
        {
            return new Vector3(Mathf.Cos(__angle) * __radius, Mathf.Sin(__angle) * __radius, 0f);
        }

        /// <summary>
        /// Bolts (<paramref name="__arcs"/>) aged by <paramref name="__deltaTime"/> of game time (all but held still through a
        /// hit stop), built where their ends are now and drawn with <paramref name="__material"/>.
        /// </summary>
        private void Step(ElectricArcs __arcs, Material __material, float __deltaTime)
        {
            if (__arcs == null) return;

            // Built while any are left (the last time as the last one goes, which empties it); still through a hit stop.
            if (__deltaTime > 0f && __arcs.Count > 0)
            {
                __arcs.Advance(__deltaTime);
                __arcs.Rebuild();
            }

            Transform __model = _hammer != null ? _hammer.Model : null;
            __arcs.Draw(__material, __model != null ? __model.gameObject.layer : gameObject.layer);
        }

        /// <summary>
        /// The way the head is swinging at the moment a blow lands, in the world. From where it was last drawn to where it
        /// is now, against the robot, if that is a swing's step. Otherwise the way it was last seen swinging. A blow on a
        /// pogo (or anything else the punch box lands on) is landed from inside the Animator's update, before the head is
        /// moved to where it is drawn this frame, so it has not gone anywhere yet. Failing both, on ahead of the robot.
        /// </summary>
        private Vector3 SwingWay()
        {
            Transform __robot = _robot.transform;
            if (_hasLastHead && TryGetHead(out Vector3 __head))
            {
                Vector3 __went = __robot.InverseTransformPoint(__head) - _lastHead;
                if (IsSwingStep(__went)) return __robot.TransformDirection(__went.normalized);
            }

            if (_lastWay.sqrMagnitude > 0.5f) return __robot.TransformDirection(_lastWay);
            return __robot.forward;
        }

        /// <summary>
        /// Whether the head going <paramref name="__went"/> against the robot from one frame to the next is a swing's step:
        /// at least Swing Step times the robot's Size.
        /// </summary>
        private bool IsSwingStep(Vector3 __went)
        {
            float __step = SwingStep * Mathf.Max(0.01f, _robot.Size);
            return __went.sqrMagnitude >= __step * __step;
        }

        /// <summary>The middle of the hammer's head in the world. False while it is not shown.</summary>
        private bool TryGetHead(out Vector3 __head)
        {
            Transform __model = _hammer != null ? _hammer.Model : null;
            if (__model == null || !__model.gameObject.activeInHierarchy)
            {
                __head = Vector3.zero;
                return false;
            }

            __head = __model.TransformPoint(_hammer.HeadCentre);
            return true;
        }

        #endregion

        #region [ ===== Types ===== ]

        /// <summary>
        /// One wave: the space its pieces are laid in (at the point, facing the camera, scaled to its radius), the radius
        /// it starts at and spreads to, and how long it has been going.
        /// </summary>
        private sealed class Wave
        {
            public Transform Space;
            public float From;
            public float To;
            public float Age;
            public bool Going;
        }

        /// <summary>One copy of the burst: its object, its systems, and each system's fall and drag as made.</summary>
        private sealed class Burst
        {
            private readonly Transform _root;
            private readonly ParticleSystem[] _systems;
            private readonly float[] _gravity;
            private readonly float[] _drag;

            public Burst(GameObject __root)
            {
                _root = __root.transform;
                _systems = __root.GetComponentsInChildren<ParticleSystem>(true);
                _gravity = new float[_systems.Length];
                _drag = new float[_systems.Length];

                for (int __i = 0; __i < _systems.Length; __i++)
                {
                    _gravity[__i] = _systems[__i].main.gravityModifierMultiplier;
                    _drag[__i] = _systems[__i].limitVelocityOverLifetime.dragMultiplier;
                    _systems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            /// <summary>
            /// Plays it at a place, turned and scaled. Its particles fly faster with its scale and its fall and speed-squared
            /// drag do not, so they are scaled to match, keeping the shape of the throw at any size.
            /// </summary>
            public void Play(Vector3 __at, Quaternion __turn, float __scale)
            {
                if (_root == null) return;

                _root.SetPositionAndRotation(__at, __turn);
                _root.localScale = Vector3.one * __scale;

                for (int __i = 0; __i < _systems.Length; __i++)
                {
                    ParticleSystem __system = _systems[__i];
                    if (__system == null) continue;

                    ParticleSystem.MainModule __main = __system.main;
                    __main.gravityModifierMultiplier = _gravity[__i] * __scale;

                    ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                    if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = _drag[__i] / __scale;

                    __system.Clear(false);
                    __system.Play(false);
                }
            }
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleSizeChanged(OctoRobot __robot)
        {
            FollowSize();
        }

        /// <summary>A blow of this robot's has landed: the burst, the bolts and the haze there, if it was the hammer's.</summary>
        private void HandlePunchLanded(OctoRobot __attacker, IRobotPunchable __target, Vector3 __point)
        {
            if (__attacker == null || __attacker != _robot || !HoldsHammer) return;

            ShowBlow(__point);
        }

        /// <summary>A blow of this robot's has come down on a wall someone is holding on to. One that crushed them has landed as well.</summary>
        private void HandleWallPunch(OctoRobot __robot, Vector3 __point, bool __crushed)
        {
            if (__crushed || __robot == null || __robot != _robot || !HoldsHammer) return;

            ShowBlow(__point);
        }

        /// <summary>
        /// A blow of the hammer thrown, landing at <paramref name="__point"/> on whatever its head met, a wall as well (see
        /// OctoRobotHammerThrow): what a blow of the hammer in the hand shows, the burst played
        /// <paramref name="__burstScale"/> times as big.
        /// </summary>
        public void ShowBlowAt(Vector3 __point, float __burstScale = 1f)
        {
            ShowBlow(__point, __burstScale);
        }

        /// <summary>A hammer blow landing at <paramref name="__point"/>: the burst, bolts and wave out towards the camera from it, the haze on it.</summary>
        private void ShowBlow(Vector3 __point, float __burstScale = 1f)
        {
            Camera __camera = Camera.main;
            Vector3 __cameraAt = __camera != null ? __camera.transform.position : __point;
            Vector3 __shown = TowardCamera(__point, __cameraAt);

            PlayBurst(__shown, __burstScale);
            Discharge(__shown, __cameraAt);
            Spread(__shown, __cameraAt);
            PlayAt(__point);
        }

        #endregion
    }
}
