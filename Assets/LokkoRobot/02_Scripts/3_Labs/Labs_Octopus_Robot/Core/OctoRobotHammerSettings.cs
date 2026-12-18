using Octo.DebugTools;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>The way the thrown hammer spins (<see cref="OctoRobotHammerSettings.throwSpinStyle"/>).</summary>
    public enum HammerThrowSpin
    {
        /// <summary>As it left the hand: spun about the level line across its flight, tumbling at whatever angle the throw let it go.</summary>
        AsThrown = 0,

        /// <summary>End over end, the top going forward, in the upright plane along its flight.</summary>
        Vertical = 1,

        /// <summary>Flat: laid level and spun, seen from above, anticlockwise on the way out (as a throw from the right side spins it) and clockwise on the way back.</summary>
        Horizontal = 2
    }

    /// <summary>
    /// The hammer's settings, in one asset (OctoRobotHammerSettings, beside the robots' own settings): the electricity on its
    /// head, carried and swung (read by <see cref="OctoRobotHammerElectricity"/>), the power slam, hold L1 and press R2
    /// with the hammer in hand (read by <see cref="OctoRobotHammerSlam"/>, and by what its ring reaches that hears it: the
    /// blocks that bounce to it, <see cref="OctoRobotSlamBlocks"/>, and the pogos, Pogo.OctoRobotPogoHealth), and the throw,
    /// hold L2 to aim and press R2, or with Zoom In To Aim off a press of L2 and no zoom (read by
    /// <see cref="OctoRobotHammerThrow"/>, and by the camera's aim, <see cref="OctoCameraEffectHandler"/>).
    /// <para>
    /// A length marked "at Size 1" is for a robot as built and grows with the robot's <see cref="OctoRobot.Size"/> (the
    /// player's robot is about Size 5: its settings' Size 12 over the scale its model was built at). Read-only at runtime: nothing writes to it while the game is playing, and changes made
    /// in Play mode are kept.
    /// </para>
    /// <para>
    /// In the Inspector the values are on three tabs, Electricity (Bolts, Carried, Swing, Streak, Sparks), Power Slam
    /// (Slam, Ring, Hits, Blocks) and Throw (Aim, Flight, Hits), each with pages of its own. Layout only: the fields are
    /// plain serialized fields.
    /// </para>
    /// <para>
    /// A <see cref="CheatPanelSettings"/>: the settings ticked in the Inspector's Cheat column, at the right, are listed in
    /// the in-game Cheat Panel, on its Player Robot tab.
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "SO/Robot/OctoRobotHammerSettings", fileName = "OctoRobotHammerSettings")]
    [TypeInfoBox("The hammer's settings: the electricity on its head, carried and swung, the power slam (hold L1 and " +
                 "press R2 with the hammer in hand), and the throw (hold L2 to aim, press R2 to throw; with Zoom In To Aim " +
                 "off, press L2 to throw at once). \"At Size 1\" grows " +
                 "with the robot's Size (the player's is 12). Hover over a name to see what it does. Changes made in Play " +
                 "mode are kept.")]
    public class OctoRobotHammerSettings : CheatPanelSettings
    {
        #region [ ===== Electricity: Bolts ===== ]

        [TabGroup("Tabs", "Electricity", SdfIconType.LightningFill, TextColor = "#8FB8FF")]
        [TabGroup("Tabs/Electricity/Pages", "Bolts", SdfIconType.LightningFill, TextColor = "#8FB8FF", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Electricity/Pages/Bolts/Look", "How bright their white middle and glow are is on the material")]
        [LabelText("Material")]
        [Required, AssetsOnly]
        [Tooltip("The bolts' material, on the Octo/Robot Electric Arc shader: OctoRobotElectric_Arc.")]
        public Material arcMaterial;

        [TitleGroup("Tabs/Electricity/Pages/Bolts/Look")]
        [LabelText("Colour")]
        [Tooltip("The glow round the bolts: an electric blue. Their middle is white.")]
        public Color colour = new Color(0.42f, 0.6f, 1f, 1f);

        [TitleGroup("Tabs/Electricity/Pages/Bolts/Look")]
        [LabelText("Other Colour")]
        [Tooltip("Some bolts glow this instead, or anything between the two: a violet.")]
        public Color otherColour = new Color(0.62f, 0.42f, 1f, 1f);

        [TitleGroup("Tabs/Electricity/Pages/Bolts/Look")]
        [LabelText("Width")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How wide a bolt is, glow and all, at Size 1; its white middle is a part of that. The hammer's head is " +
                 "about 7 m across at Size 1.")]
        [MinValue(0.01)] public float width = 1.6f;

        [TitleGroup("Tabs/Electricity/Pages/Bolts/Look")]
        [LabelText("Crooked")]
        [Tooltip("How far a bolt's kinks push it out of a straight line, against its length: 0 straight, 0.2 as lightning.")]
        [Range(0f, 0.6f)] public float jagged = 0.22f;

        [TitleGroup("Tabs/Electricity/Pages/Bolts/Timing", "Each bolt crackles through new shapes while it lasts")]
        [LabelText("Lasts (s)")]
        [MinMaxSlider(0.02f, 0.5f, true)]
        [Tooltip("How long a bolt lasts, from the shortest to the longest.")]
        public Vector2 lasts = new Vector2(0.08f, 0.18f);

        [TitleGroup("Tabs/Electricity/Pages/Bolts/Timing")]
        [LabelText("New Shape Every")]
        [SuffixLabel("s", true)]
        [Tooltip("How often a bolt jumps to a new shape while it lasts, its brightness jumping with it, so it crackles " +
                 "rather than hangs.")]
        [MinValue(0.01)] public float newShapeEvery = 0.035f;

        #endregion

        #region [ ===== Electricity: Carried ===== ]

        [TabGroup("Tabs/Electricity/Pages", "Carried", SdfIconType.Hammer, TextColor = "#8FD694")]
        [TitleGroup("Tabs/Electricity/Pages/Carried/Bolts", "A little crackle whenever the hammer is held and not swung")]
        [LabelText("Bolts A Second")]
        [Tooltip("How many bolts jump over the head a second: each lasts only a moment, so a few a second is a little crackle.")]
        [MinValue(0)] public float idleRate = 12f;

        [TitleGroup("Tabs/Electricity/Pages/Carried/Bolts")]
        [LabelText("Brightness")]
        [Tooltip("How strongly they show, against a swing's.")]
        [Range(0f, 1f)] public float idleBrightness = 1f;

        [TitleGroup("Tabs/Electricity/Pages/Carried/Bolts")]
        [LabelText("Bolt Length (× head)")]
        [MinMaxSlider(0.05f, 2f, true)]
        [Tooltip("How long they are, against the head's length across its two faces.")]
        public Vector2 idleSpan = new Vector2(0.3f, 0.8f);

        [TitleGroup("Tabs/Electricity/Pages/Carried/Sparks and Glow", "Both give way to the Swing page's as the head charges up")]
        [LabelText("Sparks A Second")]
        [Tooltip("How many sparks drop off the head a second.")]
        [MinValue(0)] public float idleSparks = 2f;

        [TitleGroup("Tabs/Electricity/Pages/Carried/Sparks and Glow")]
        [LabelText("Glow")]
        [Tooltip("How strongly a glow of the bolts' colour shows round the head. 0: none.")]
        [Range(0f, 1f)] public float idleGlow = 0.3f;

        #endregion

        #region [ ===== Electricity: Swing ===== ]

        [TabGroup("Tabs/Electricity/Pages", "Swing", SdfIconType.LightningChargeFill, TextColor = "#FFB454")]
        [TitleGroup("Tabs/Electricity/Pages/Swing/Bolts and Glow", "Much more through a swing or a power slam")]
        [LabelText("Bolts A Second")]
        [Tooltip("How many bolts jump over the head a second in a full swing.")]
        [MinValue(0)] public float swingRate = 30f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Bolts and Glow")]
        [LabelText("Brightness")]
        [Tooltip("How strongly they show in a full swing.")]
        [Range(0f, 1f)] public float swingBrightness = 1f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Bolts and Glow")]
        [LabelText("Bolt Length (× head)")]
        [MinMaxSlider(0.05f, 2f, true)]
        [Tooltip("How long they are in a full swing, against the head's length across its two faces.")]
        public Vector2 swingSpan = new Vector2(0.4f, 1.1f);

        [TitleGroup("Tabs/Electricity/Pages/Swing/Bolts and Glow")]
        [LabelText("Forks")]
        [Tooltip("How many forks a bolt has in a full swing (fewer as the charge dies down).")]
        [Range(0, ElectricArcs.MaxForks)] public int swingForks = 1;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Bolts and Glow")]
        [LabelText("Glow")]
        [Tooltip("How strongly a glow of the bolts' colour shows round the head in a full swing.")]
        [Range(0f, 1f)] public float swingGlow = 0.5f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Reaching Back", "Bolts from the head back along the swing, dragging behind it")]
        [LabelText("Bolts A Second")]
        [Tooltip("How many bolts a second reach from the head back to where it was a moment before, with the head going " +
                 "at full speed (Head Speed, below): they drag behind it along the swing.")]
        [MinValue(0)] public float backRate = 24f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Reaching Back")]
        [LabelText("How Far Back (s)")]
        [MinMaxSlider(0f, 0.3f, true)]
        [Tooltip("How far back along the swing they reach: to where the head was this long before.")]
        public Vector2 back = new Vector2(0.03f, 0.1f);

        [TitleGroup("Tabs/Electricity/Pages/Swing/Charge", "Up fast as a swing starts, down slowly after it")]
        [LabelText("Charges Up In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the head takes to charge up from carried to a full swing's electricity as a swing starts.")]
        [MinValue(0)] public float chargeUp = 0.06f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Charge")]
        [LabelText("Dies Down In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to die down to a carried hammer's after a swing.")]
        [MinValue(0)] public float chargeDown = 0.4f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Head Speed", "How fast the head must go for the streak, the bolts reaching back and the sparks")]
        [LabelText("Shows From")]
        [SuffixLabel("m/s at Size 1", true)]
        [Tooltip("The head's speed against the robot they start at. The two-handed swing's carry back after the blow stays " +
                 "well below it (about 60 at most); its wind-up reaches about 145 standing and about 155 walking.")]
        [MinValue(0)] public float showFromSpeed = 180f;

        [TitleGroup("Tabs/Electricity/Pages/Swing/Head Speed")]
        [LabelText("Full From")]
        [SuffixLabel("m/s at Size 1", true)]
        [Tooltip("The head's speed against the robot they are at full from. The two-handed swing's blow reaches about 430.")]
        [MinValue(0)] public float fullFromSpeed = 320f;

        #endregion

        #region [ ===== Electricity: Streak ===== ]

        [TabGroup("Tabs/Electricity/Pages", "Streak", SdfIconType.Wind, TextColor = "#C3A6FF")]
        [TitleGroup("Tabs/Electricity/Pages/Streak/Streak", "Left behind the head along its swing; its crackle is on the material")]
        [LabelText("Material")]
        [AssetsOnly]
        [InfoBox("None: no streak behind the head.", InfoMessageType.Warning, "@trailMaterial == null")]
        [Tooltip("The streak's material, on the Octo/Robot Electric Trail shader: OctoRobotElectric_Trail. None: no streak.")]
        public Material trailMaterial;

        [TitleGroup("Tabs/Electricity/Pages/Streak/Streak")]
        [LabelText("Colour Along It")]
        [Tooltip("Its colour from the head (left) to its tail end (right), and in alpha its fade: in quickly behind the " +
                 "head, out by the tail end.")]
        public Gradient trailColour = DefaultTrailColour();

        [TitleGroup("Tabs/Electricity/Pages/Streak/Streak")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long each part of it lasts, in the swing's own time: so how far round behind the head it reaches.")]
        [MinValue(0.02)] public float trailLifetime = 0.22f;

        [TitleGroup("Tabs/Electricity/Pages/Streak/Streak")]
        [LabelText("Width")]
        [SuffixLabel("× the head", true)]
        [Tooltip("How wide it is behind the head, against the head's length along the handle (its box, on the Hammer " +
                 "component): 1 is just as wide as the head.")]
        [MinValue(0.05)] public float trailWidth = 1.4f;

        [TitleGroup("Tabs/Electricity/Pages/Streak/Streak")]
        [LabelText("Narrows")]
        [Tooltip("How much narrower it gets towards its tail end: 0 as wide all along, 1 down to a point.")]
        [Range(0f, 1f)] public float trailTaper = 0.5f;

        [TitleGroup("Tabs/Electricity/Pages/Streak/Streak")]
        [LabelText("Curve Step")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("The longest step along the streak's curve between two frames: shorter steps are rounder and cost more points.")]
        [MinValue(0.1)] public float stepLength = 1.5f;

        [TitleGroup("Tabs/Electricity/Pages/Streak/In Flight", "Thrown, a streak along its flight, out and back, as wide as the one behind a swing")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long each part of the streak a thrown hammer leaves lasts, in the swing's own time: so how far back " +
                 "along its flight it reaches. At Speed Out 160 (about 810 m/s on the player's robot) 0.6 s reaches about " +
                 "485 m back: all of a throw to the floor, most of one to the full Range; on the way back it reaches back " +
                 "round the arc. A throw runs away from the camera behind the robot, so a short streak hardly shows on the " +
                 "way out (0.45 s and less).")]
        [MinValue(0.02)] public float flightTrailLifetime = 0.6f;

        [TitleGroup("Tabs/Electricity/Pages/Streak/In The Twirl", "The power slam's twirl round over the head: the thrown hammer's streak, round the twirl")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long each part of the streak the power slam's twirl leaves round over the head lasts, in the swing's " +
                 "own time: so how far round behind the head it reaches. A turn takes about 0.4 s at the robot's own pace " +
                 "(Twirl Turns, on the Power Slam tab), so 0.4 s is a whole ring and 0.6 s a ring and a half. It is laid " +
                 "from the moment the arms start into the twirl until they swing the hammer back for the slam, then dies " +
                 "away.")]
        [MinValue(0.02)] public float twirlTrailLifetime = 0.6f;

        #endregion

        #region [ ===== Electricity: Sparks ===== ]

        [TabGroup("Tabs/Electricity/Pages", "Sparks", SdfIconType.Stars, TextColor = "#FFD27F")]
        [TitleGroup("Tabs/Electricity/Pages/Sparks/Sparks", "Thrown off the head; how they look, last and fall is the prefab's")]
        [LabelText("Prefab")]
        [AssetsOnly]
        [InfoBox("None: no sparks off the head.", InfoMessageType.Warning, "@sparksPrefab == null")]
        [Tooltip("The sparks' particle system, OctoRobot_HammerElectricSparks: their size, colour, how long they last, how " +
                 "they fall and slow down, for a robot as built. Its own emission stays at nothing: the hammer throws " +
                 "them. None: no sparks.")]
        public ParticleSystem sparksPrefab;

        [TitleGroup("Tabs/Electricity/Pages/Sparks/Sparks")]
        [LabelText("Thrown A Metre")]
        [SuffixLabel("at Size 1", true)]
        [Tooltip("How many are thrown for every metre the head goes at Size 1, with it at full speed. The two-handed " +
                 "swing's blow sweeps about 30 m at Size 1.")]
        [MinValue(0)] public float sparksPerMetre = 1.6f;

        [TitleGroup("Tabs/Electricity/Pages/Sparks/Sparks")]
        [LabelText("Scatter")]
        [SuffixLabel("m/s at Size 1", true)]
        [Tooltip("How fast, at most, they fly off every which way from where they came off the head (a third of that for " +
                 "the ones dropping off a carried hammer).")]
        [MinValue(0)] public float sparkScatter = 40f;

        [TitleGroup("Tabs/Electricity/Pages/Sparks/Sparks")]
        [LabelText("Carried On")]
        [Tooltip("How much of the head's own speed they fly on with, along the swing.")]
        [Range(0f, 1f)] public float sparkCarry = 0.15f;

        #endregion

        #region [ ===== Power Slam: Slam ===== ]

        [TabGroup("Tabs", "Power Slam", SdfIconType.Magic, TextColor = "#FF9F5A")]
        [TabGroup("Tabs/Power Slam/Pages", "Slam", SdfIconType.BrightnessHighFill, TextColor = "#FFB454", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Power Slam/Pages/Slam/Burst", "Where the head comes down, grown with the robot's Size")]
        [LabelText("Burst Prefab")]
        [AssetsOnly]
        [InfoBox("None: no burst where the head comes down.", InfoMessageType.Warning, "@slamBurstPrefab == null")]
        [Tooltip("Played where the head comes down: OctoRobot_HammerElectricImpact, a hammer blow's burst, much bigger. " +
                 "None: no burst.")]
        public GameObject slamBurstPrefab;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Burst")]
        [LabelText("Burst Size")]
        [SuffixLabel("× Size", true)]
        [Tooltip("How big it is played, times the robot's Size. A hammer blow's is played at 1.")]
        [MinValue(0.01)] public float slamBurstSize = 2.5f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Burst")]
        [LabelText("Dust")]
        [Tooltip("On: dust thrown up where the head comes down, as under a stomping foot (the robot's own Squash).")]
        public bool slamDust = true;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Bolts", "Leaping up and out from where it comes down")]
        [LabelText("Bolts")]
        [Tooltip("How many long bolts leap out, forked; half as many short ones crackle round the spot itself.")]
        [MinValue(0)] public int slamBolts = 14;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Bolts")]
        [LabelText("Reach")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far the long ones reach, at most. The robot is about 15 m tall at Size 1.")]
        [MinValue(0)] public float slamBoltReach = 26f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Bolts")]
        [LabelText("Width")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How wide they are, glow and all.")]
        [MinValue(0.01)] public float slamBoltWidth = 2f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Bolts")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the longest of them lasts.")]
        [MinValue(0.02)] public float slamBoltLasts = 0.45f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Bolts")]
        [LabelText("Flash")]
        [Tooltip("How strongly a glow of the bolts' colour flashes over the spot as it comes down, dying away over the " +
                 "bolts' life. 0: none.")]
        [Range(0f, 1f)] public float slamFlash = 0.8f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Bolts")]
        [LabelText("Flash Size")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far across the flash is.")]
        [MinValue(0.01)] public float slamFlashSize = 14f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Feel", "How hard it lands")]
        [LabelText("Hit Stop")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("How long the game freezes as the head comes down, against a punch that lands (OctoHitStop, in the " +
                 "scene: Hit stop, Freeze Length). 0: none.")]
        [MinValue(0)] public float slamHitStop = 1.5f;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Feel")]
        [LabelText("Sound")]
        [AssetsOnly]
        [Tooltip("Raised as the head comes down: SuperStompSoundEvent, the heavy stomp. None: no sound of its own.")]
        public GameEvent slamSound;

        [TitleGroup("Tabs/Power Slam/Pages/Slam/Twirl", "Round over the head before it comes down")]
        [LabelText("Twirl Turns")]
        [Tooltip("How many times the robot twirls the hammer round over its head before it swings it back and brings it " +
                 "down: each turn about 0.4 s at the robot's own pace, the first partly blended in from the way it is " +
                 "carried. 2 is the artists' take. The head comes down 1.2 s after the last turn.")]
        [Range(1, 8)] public int slamTwirls = 2;

        #endregion

        #region [ ===== Power Slam: Ring ===== ]

        [TabGroup("Tabs/Power Slam/Pages", "Ring", SdfIconType.Broadcast, TextColor = "#7FD8FF")]
        [TitleGroup("Tabs/Power Slam/Pages/Ring/Spread", "Out across the ground from where the head comes down")]
        [LabelText("Reach")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far out it spreads, hitting robots and bouncing blocks as far as it gets. The robot is about 15 m " +
                 "tall at Size 1 (75 m at the player's Size of about 5); a block of the HammerPowerUpArea is 700 m across, " +
                 "about 140 m at Size 1, so that at 140 it reaches about a block's width. The layers on the Hits page end " +
                 "here: Layer 3 runs out to it.")]
        [MinValue(0.1)] public float ringReach = 140f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Spread")]
        [LabelText("Spreads In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to spread that far: fast at first and slowing.")]
        [MinValue(0.05)] public float ringSpreadTime = 1.2f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Spread")]
        [LabelText("Ground Up Or Down")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far above or below where the head came down it looks for ground: it runs over steps and blocks " +
                 "within this, and breaks where there is none (a drop, the sea).")]
        [MinValue(0)] public float ringGroundSearch = 6f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Spread")]
        [LabelText("Above The Ground")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far above the ground it runs, so that the ground does not hide it.")]
        [MinValue(0)] public float ringLift = 0.4f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look", "Jagged pieces laid afresh round it as it goes; darker than the hammer's own")]
        [LabelText("Material")]
        [Required, AssetsOnly]
        [Tooltip("Its material, on the Octo/Robot Electric Arc shader: OctoRobotElectric_Wave, a hammer blow's wave, which " +
                 "is darker than the bolts' so it shows on the bright blocks.")]
        public Material ringMaterial;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look")]
        [LabelText("Colour")]
        [Tooltip("Its glow: a dark electric blue. Its middle is the material's Core Colour.")]
        public Color ringColour = new Color(0.03f, 0.07f, 0.32f, 1f);

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look")]
        [LabelText("Other Colour")]
        [Tooltip("Some pieces glow this instead, or anything between the two: a dark violet.")]
        public Color ringOtherColour = new Color(0.1f, 0.05f, 0.3f, 1f);

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look")]
        [LabelText("Brightness")]
        [Tooltip("How strongly it shows at first; it fades out over the second half of its spread.")]
        [Range(0f, 1f)] public float ringBrightness = 1f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look")]
        [LabelText("Width")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How wide a piece is, glow and all.")]
        [MinValue(0.01)] public float ringWidth = 2.6f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look")]
        [LabelText("Crooked")]
        [Tooltip("How far a piece's kinks push it out of the ring, against its length.")]
        [Range(0f, 0.5f)] public float ringJagged = 0.16f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Look")]
        [LabelText("Forks")]
        [Tooltip("How many forks a piece has, at most.")]
        [Range(0, ElectricArcs.MaxForks)] public int ringForks = 2;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Pieces", "How it is laid")]
        [LabelText("Piece Length")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How long a piece is, round the ring: the bigger it grows, the more pieces, up to Most Pieces.")]
        [MinValue(0.5)] public float ringPieceLength = 9f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Pieces")]
        [LabelText("Most Pieces")]
        [Tooltip("The most pieces round it at once.")]
        [Range(6, 48)] public int ringMostPieces = 36;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Pieces")]
        [LabelText("Laid Every")]
        [SuffixLabel("s", true)]
        [Tooltip("How often a new round of pieces is laid where it has got to.")]
        [MinValue(0.01)] public float ringEvery = 0.04f;

        [TitleGroup("Tabs/Power Slam/Pages/Ring/Pieces")]
        [LabelText("A Piece Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long each round of pieces lasts: the longer, the wider the band of crackle behind where it has got to.")]
        [MinValue(0.02)] public float ringPieceLasts = 0.14f;

        #endregion

        #region [ ===== Power Slam: Hits ===== ]

        [TabGroup("Tabs/Power Slam/Pages", "Hits", SdfIconType.Bullseye, TextColor = "#FF7B72")]
        [TitleGroup("Tabs/Power Slam/Pages/Hits/Robots", "Red robots and pogos the ring reaches, each once a slam")]
        [LabelText("Hits Robots And Pogos")]
        [Tooltip("On: the ring reaches every robot of the other side and every pogo, each once a slam, and what it does to " +
                 "them is down to the layer of it they are in (Layer 1, 2 and 3 below), measured from where the head came " +
                 "down to the nearest edge of their body. Off: it passes them by.")]
        public bool ringHitsRobots = true;

        [TitleGroup("Tabs/Power Slam/Pages/Hits/Robots")]
        [LabelText("Feet Up Or Down")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far above or below where the head came down a robot's or a pogo's feet may be and still be reached: " +
                 "one well up in a jump is missed.")]
        [MinValue(0)] public float ringHitsUpDown = 8f;

        // Where Layers 1 and 2 end, as one slider with two handles (x and y), so that moving one end moves the layer on
        // either side of it, and Layer 3 always runs on to the ring's Reach. The bar under it is DrawLayersBar.
        [TitleGroup("Tabs/Power Slam/Pages/Hits/Layers", "Drag where Layers 1 and 2 end (m at Size 1)")]
        [HideLabel]
        [MinMaxSlider(0f, nameof(ringReach), true)]
        [InfoBox("$LayersNote", InfoMessageType.Warning, nameof(LayersPastReach))]
        [OnInspectorGUI("DrawLayersBar", true)] // A string: the method is in the Editor only.
        [Tooltip("Where the layers end, out from where the head comes down, in m at Size 1: the left handle (and number) is " +
                 "where Layer 1 ends and Layer 2 starts, the right where Layer 2 ends and Layer 3 starts. Layer 3 runs on to " +
                 "the ring's Reach (Ring page), always. A red robot or a pogo with any of its body in Layer 1 when the ring " +
                 "gets there is destroyed at once, however many hits it has taken; in Layer 2 or 3 it is pushed back and " +
                 "reels, unhurt. The player's robot is about 15 m tall at Size 1.")]
        public Vector2 layerEnds = new Vector2(40f, 85f);

        [TitleGroup("Tabs/Power Slam/Pages/Hits/Push Back", "Against a punch's push (a hammer swing is 2)")]
        [LabelText("Layer 1 (destroyed)", SdfIconType.CircleFill, IconColor = "#FF4D40")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("How far a red robot or a pogo in Layer 1 is pushed back as it goes down, away from where the head came " +
                 "down, against a punch's push: a red robot's Knockback on its own settings, a pogo's Knocked Back on the pogo.")]
        [MinValue(0)] public float innerLayerPush = 4.5f;

        [TitleGroup("Tabs/Power Slam/Pages/Hits/Push Back")]
        [LabelText("Layer 2 (unhurt)", SdfIconType.CircleFill, IconColor = "#FF9933")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("How far a red robot or a pogo in Layer 2 is pushed back, away from where the head came down, against a " +
                 "punch's push. It reels, but takes no hit.")]
        [MinValue(0)] public float middleLayerPush = 3f;

        [TitleGroup("Tabs/Power Slam/Pages/Hits/Push Back")]
        [LabelText("Layer 3 (unhurt)", SdfIconType.CircleFill, IconColor = "#FFE64D")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("How far a red robot or a pogo in Layer 3 is pushed back, away from where the head came down, against a " +
                 "punch's push: a little. It reels, but takes no hit.")]
        [MinValue(0)] public float outerLayerPush = 1f;

        #endregion

        #region [ ===== Power Slam: Blocks ===== ]

        [TabGroup("Tabs/Power Slam/Pages", "Blocks", SdfIconType.Grid3x3GapFill, TextColor = "#FFD27F")]
        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Bounce", "Blocks of a Slam Blocks platform (HammerPowerUpArea), as the ring reaches them")]
        [LabelText("Bounce")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far a block beside where the head came down bounces. Only how it is drawn bounces: what is stood " +
                 "on stays where it is.")]
        [MinValue(0)] public float blockBounce = 1.2f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Bounce")]
        [LabelText("At The Edge")]
        [Tooltip("How much a block the ring reaches at the end of its spread bounces, against one beside where the head came down.")]
        [Range(0f, 1f)] public float blockBounceAtEdge = 0.3f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Bounce")]
        [LabelText("Settles In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long a block takes to settle back where it was.")]
        [MinValue(0.05)] public float blockBounceTime = 0.8f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Bounce")]
        [LabelText("Wobbles")]
        [Tooltip("How many times it goes up and down before it settles.")]
        [Range(0.5f, 6f)] public float blockWobbles = 2.5f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Bounce")]
        [LabelText("Raised Ones Dip First")]
        [Tooltip("On: the raised blocks dip first and the lowered ones jump up first, so the checker turns over for a " +
                 "moment. Off: they all jump up first. The one the head comes down on always dips first.")]
        public bool blockRaisedDipFirst = true;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Current", "Along a block's edges and down its sides as the ring crosses it, in the ring's look")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long a block's edges crackle once the ring has reached it.")]
        [MinValue(0)] public float blockCurrentLasts = 0.5f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Current")]
        [LabelText("Pieces An Edge")]
        [Tooltip("How many pieces run along each of its top edges at a time.")]
        [Range(1, 6)] public int blockCurrentPieces = 3;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Current")]
        [LabelText("Down The Sides")]
        [Tooltip("How many of those run down its side from the edge instead: the current in the block's wall.")]
        [Range(0f, 1f)] public float blockCurrentDown = 0.35f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Current")]
        [LabelText("Width")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How wide a piece is, glow and all.")]
        [MinValue(0.01)] public float blockCurrentWidth = 2f;

        [TitleGroup("Tabs/Power Slam/Pages/Blocks/Current")]
        [LabelText("Laid Every")]
        [SuffixLabel("s", true)]
        [Tooltip("How often its pieces are laid afresh while it crackles.")]
        [MinValue(0.01)] public float blockCurrentEvery = 0.06f;

        #endregion

        #region [ ===== Throw: Aim ===== ]

        [TabGroup("Tabs", "Throw", SdfIconType.SendFill, TextColor = "#FF7FA8")]
        [TabGroup("Tabs/Throw/Pages", "Aim", SdfIconType.Bullseye, TextColor = "#FF9FC0", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Throw/Pages/Aim/How It Is Thrown", "Aimed with the camera zoomed in, or thrown at once with the crosshair always up")]
        [LabelText("Zoom In To Aim")]
        [Tooltip("On: hold L2 with the hammer in hand and the camera zooms in over the robot's shoulder, the crosshair " +
                 "shows and the robot draws the hammer back; press R2 to throw it.\n" +
                 "Off: no zoom. The crosshair is on the screen all the time the robot is driven with its hammer, at " +
                 "Crosshair Height, and a press of L2 (the right mouse button) throws the hammer at once at what is under " +
                 "it. Held, it throws once.")]
        public bool zoomInToAim = true;

        [TitleGroup("Tabs/Throw/Pages/Aim/How It Is Thrown")]
        [LabelText("Crosshair Height")]
        [ShowIf("@!zoomInToAim")]
        [Tooltip("Where the crosshair sits on the screen with Zoom In To Aim off, from the bottom: 0.5 in the middle, 1 at " +
                 "the top. The driving camera looks at the top of the robot's head, so in the middle the crosshair sits on " +
                 "it; at 0.58 it sits just clear above it, however the camera is tilted. Higher, it points further off. A " +
                 "throw goes to what is under it.")]
        [Range(0.5f, 0.95f)] public float quickThrowCrosshairHeight = 0.58f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Camera", "While L2 is held with the hammer in hand, eased in and out")]
        [LabelText("Zoom (× field of view)")]
        [ShowIf(nameof(zoomInToAim))]
        [Tooltip("How far the view narrows while aiming, against the camera's own field of view: 1 not at all, 0.8 a " +
                 "little closer.")]
        [Range(0.3f, 1f)] public float aimZoom = 0.8f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Camera")]
        [LabelText("Look Sensitivity Decrease (%)")]
        [ShowIf(nameof(zoomInToAim))]
        [Tooltip("How much slower the camera turns while aiming, with the mouse or the right stick, eased in and out " +
                 "with the zoom, so a target is easier to hold in the crosshair: 0 as fast as ever, 40 at 60% of its " +
                 "speed, 90 at a tenth of it.")]
        [Range(0f, 90f)] public float aimLookDecrease = 40f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Camera")]
        [LabelText("Over The Shoulder")]
        [ShowIf(nameof(zoomInToAim))]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far the camera moves right (x) and up (y) while aiming, so that the crosshair in the middle of the " +
                 "view sits clear of the robot. In the aim pose the robot reaches about 7 m to the right of its middle at " +
                 "Size 1, so with x under that the crosshair sits on its arm; 14 puts the robot in the left third of the " +
                 "screen, about an eighth of the screen's width from the crosshair. Cut short where a wall is in the way.")]
        public Vector2 aimShoulder = new Vector2(14f, 2f);

        [TitleGroup("Tabs/Throw/Pages/Aim/Camera")]
        [LabelText("Move In")]
        [ShowIf(nameof(zoomInToAim))]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far the camera moves in towards the robot while aiming, on top of the zoom. 0: it stays as far back " +
                 "as the pilot's camera has it.")]
        public float aimMoveIn = 0f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Ease", "How quickly the camera goes in and out, and the crosshair shows and fades")]
        [LabelText("Blend In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the camera takes to go in, and the crosshair to show, once aiming starts. With Zoom In To Aim " +
                 "off, how long the crosshair takes to show once the robot is driven with its hammer.")]
        [MinValue(0.01)] public float aimBlendIn = 0.2f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Ease")]
        [LabelText("Blend Out")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the camera takes to go back out, and the crosshair to fade, once aiming stops. With Zoom In To " +
                 "Aim off, how long the crosshair takes to fade once the robot is left, or destroyed.")]
        [MinValue(0.01)] public float aimBlendOut = 0.25f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Crosshair", "A ring with a dot on the screen, where the hammer is thrown; red on an enemy")]
        [LabelText("Prefab")]
        [AssetsOnly]
        [InfoBox("None: no crosshair while aiming.", InfoMessageType.Warning, "@crosshairPrefab == null")]
        [Tooltip("OctoRobot_HammerCrosshair: a Screen Space Overlay canvas whose first child is the crosshair's shape, a " +
                 "ring with a dot in the middle (OctoRobotCrosshairGraphic). None: no crosshair.")]
        public GameObject crosshairPrefab;

        [TitleGroup("Tabs/Throw/Pages/Aim/Crosshair")]
        [LabelText("Size")]
        [SuffixLabel("px at 1080p", true)]
        [Tooltip("How big the crosshair's ring is across, on a screen 1080 pixels high; it grows and shrinks with the " +
                 "screen.")]
        [MinValue(1)] public float crosshairSize = 36f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Crosshair")]
        [LabelText("Ring Width")]
        [SuffixLabel("px at 1080p", true)]
        [Tooltip("How thick the ring is drawn, on a screen 1080 pixels high. 0: no ring, the dot alone.")]
        [MinValue(0)] public float crosshairRingWidth = 2.5f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Crosshair")]
        [LabelText("Dot Size")]
        [SuffixLabel("px at 1080p", true)]
        [Tooltip("How big the dot in the middle of the ring is across, on a screen 1080 pixels high. 0: no dot.")]
        [MinValue(0)] public float crosshairDotSize = 5f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Crosshair")]
        [LabelText("Colour")]
        [Tooltip("The crosshair's colour, ring and dot, while it is not on an enemy. Its alpha fades in and out as Ease " +
                 "says.")]
        public Color crosshairColour = Color.white;

        [TitleGroup("Tabs/Throw/Pages/Aim/Crosshair")]
        [LabelText("On An Enemy")]
        [Tooltip("The crosshair's colour, ring and dot, while it is on an enemy: the first thing under the crosshair past " +
                 "the hand, however far, is a red robot in the fight or a pogo still alive. Not glass, a spiked ball, " +
                 "or an enemy behind a wall. An enemy further than Range turns it red too, though a throw turns back short " +
                 "of it.")]
        public Color crosshairEnemyColour = new Color(1f, 0.15f, 0.1f, 1f);

        [TitleGroup("Tabs/Throw/Pages/Aim/Aim Assist", "The crosshair locks onto an enemy near it, and a throw goes there")]
        [LabelText("Aim Assist")]
        [Tooltip("On: while the crosshair shows, an enemy (a red robot in the fight, or a pogo still alive) whose middle " +
                 "comes within Lock-On Area of the crosshair on the screen, within Lock-On Range of the robot and in clear " +
                 "sight, locks the crosshair onto it: the crosshair slides onto its middle, turns On An Enemy's colour, and " +
                 "stays on it as it moves, until it leaves the area (a quarter wider to let go than to lock on, so it doesn't " +
                 "flicker on its edge) or something comes in the way. A throw goes to it. With two in the area, the nearer " +
                 "the crosshair is taken.\n" +
                 "Off: the crosshair stays where it sits and a throw goes to what is under it.")]
        public bool aimAssist = true;

        [TitleGroup("Tabs/Throw/Pages/Aim/Aim Assist")]
        [ShowIf(nameof(aimAssist))]
        [LabelText("Lock-On Area")]
        [SuffixLabel("px round it at 1080p", true)]
        [Tooltip("How far from the crosshair's middle, on the screen, an enemy's middle may be to lock on: the radius of a " +
                 "circle round where the crosshair sits, on a screen 1080 pixels high (the crosshair's ring at Size 36 is " +
                 "18 round). It goes by the screen, so a far enemy, small on it, is locked onto from as far off on the " +
                 "screen as a near one. The picture at the end of this section shows it to scale; Show Area draws it in " +
                 "the game. 0: never.")]
        [MinValue(0)] public float aimAssistArea = 110f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Aim Assist")]
        [ShowIf(nameof(aimAssist))]
        [LabelText("Lock-On Range")]
        [SuffixLabel("× Range", true)]
        [Tooltip("How far from the robot an enemy's middle may be to lock on, against the throw's Range (Flight page) at the " +
                 "robot's Size: 1, as far as a throw surely reaches (at the player's Size of about 5, about 405 m). Further " +
                 "enemies don't lock on, though the crosshair still turns red on one it is put on by hand.")]
        [MinValue(0)] public float aimAssistRange = 1f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Aim Assist")]
        [ShowIf(nameof(aimAssist))]
        [LabelText("Slide Time")]
        [SuffixLabel("s", true)]
        [Tooltip("About how long the crosshair takes to slide onto an enemy it locks onto, and back to where it sits when " +
                 "it lets go. 0: at once.")]
        [MinValue(0)] public float aimAssistSlideTime = 0.08f;

        [TitleGroup("Tabs/Throw/Pages/Aim/Aim Assist")]
        [ShowIf(nameof(aimAssist))]
        [LabelText("Show Area")]
        [Tooltip("Draws Lock-On Area in the game as a faint ring round where the crosshair sits, while the crosshair shows, " +
                 "for tuning it in Play mode. Off for the game.")]
        public bool showAimAssistArea;

#if UNITY_EDITOR
        /// <summary>
        /// For the Aim page's Aim Assist: a 16:9 screen drawn small, with the crosshair where it sits (Crosshair Height, or
        /// the middle zoomed in) and Lock-On Area round it, both to scale, and the area's size against the screen.
        /// </summary>
        [TitleGroup("Tabs/Throw/Pages/Aim/Aim Assist")]
        [ShowIf(nameof(aimAssist))]
        [OnInspectorGUI]
        private void DrawAimAssistArea()
        {
            const float __screenHeight = 1080f;
            const float __mostHeight = 130f;

            Rect __row = UnityEditor.EditorGUILayout.GetControlRect(false, __mostHeight);
            float __height = Mathf.Min(__mostHeight, __row.width * 9f / 16f);
            Rect __screen = new Rect(__row.x, __row.y, __height * 16f / 9f, __height);
            string __note = Mathf.RoundToInt(aimAssistArea) + " px round the crosshair: " +
                            (aimAssistArea / __screenHeight * 100f).ToString("0.#") + "% of the screen's height";
            UnityEditor.EditorGUILayout.LabelField(__note + ". White: the crosshair; red: the area.", UnityEditor.EditorStyles.wordWrappedMiniLabel);

            if (Event.current.type != EventType.Repaint) return;

            UnityEditor.EditorGUI.DrawRect(__screen, new Color(0.13f, 0.14f, 0.17f, 1f));
            float __scale = __height / __screenHeight;
            float __sits = zoomInToAim ? 0.5f : Mathf.Clamp(quickThrowCrosshairHeight, 0.05f, 0.95f);

            GUI.BeginClip(__screen);
            Vector2 __centre = new Vector2(__screen.width * 0.5f, __screen.height * (1f - __sits));
            DrawCircle(__centre, aimAssistArea * __scale, new Color(1f, 0.32f, 0.26f, 0.95f), 2f);
            DrawCircle(__centre, Mathf.Max(1.5f, crosshairSize * 0.5f * __scale), Color.white, 1.5f);
            GUI.EndClip();
        }

        /// <summary>A circle drawn as lines in the Inspector, round <paramref name="__centre"/>.</summary>
        private static void DrawCircle(Vector2 __centre, float __radius, Color __colour, float __width)
        {
            const int __pieces = 64;
            var __points = new Vector3[__pieces + 1];
            for (int __i = 0; __i <= __pieces; __i++)
            {
                float __angle = __i * (2f * Mathf.PI / __pieces);
                __points[__i] = new Vector3(__centre.x + Mathf.Cos(__angle) * __radius, __centre.y + Mathf.Sin(__angle) * __radius, 0f);
            }

            UnityEditor.Handles.color = __colour;
            UnityEditor.Handles.DrawAAPolyLine(__width, __points);
        }
#endif

        #endregion

        #region [ ===== Throw: Flight ===== ]

        [TabGroup("Tabs/Throw/Pages", "Flight", SdfIconType.ArrowRepeat, TextColor = "#8FD6FF")]
        [TitleGroup("Tabs/Throw/Pages/Flight/Out", "From the hand to where the crosshair is, spinning as Spin Style says")]
        [LabelText("Range")]
        [SuffixLabel("m at Size 1", true)]
        [Tooltip("How far it flies before it turns back, unless it hits something first. The robot is about 15 m tall " +
                 "at Size 1: at the player's Size of about 5, 80 is about 405 m.")]
        [MinValue(1)] public float throwRange = 80f;

        [TitleGroup("Tabs/Throw/Pages/Flight/Out")]
        [LabelText("Speed Out")]
        [SuffixLabel("m/s at Size 1", true)]
        [Tooltip("How fast it flies out.")]
        [MinValue(1)] public float throwSpeedOut = 160f;

        [TitleGroup("Tabs/Throw/Pages/Flight/Out")]
        [LabelText("Spin")]
        [SuffixLabel("turns/s", true)]
        [Tooltip("How fast it spins, out and back; the way it spins is Spin Style. 0: it flies as it left the hand.")]
        [MinValue(0)] public float throwSpin = 3f;

        [TitleGroup("Tabs/Throw/Pages/Flight/Out")]
        [LabelText("Spin Style")]
        [EnumToggleButtons]
        [Tooltip("The way it spins, out and back.\n" +
                 "Vertical: end over end, the top going forward, in the upright plane along its flight.\n" +
                 "Horizontal: flat, laid level and spun, seen from above, anticlockwise on the way out (as a throw from the right " +
                 "side spins it) and clockwise on the way back.\n" +
                 "As Thrown: as it left the hand, spun about the level line across its flight, so it tumbles at whatever " +
                 "angle the throw let it go (the spin before this setting).\n" +
                 "Vertical and Horizontal turn the hammer into its spin within a tenth of a second of leaving the hand.")]
        public HammerThrowSpin throwSpinStyle = HammerThrowSpin.Vertical;

        [TitleGroup("Tabs/Throw/Pages/Flight/Back", "Home to the hand, caught on the recall's catch")]
        [LabelText("Speed Back")]
        [SuffixLabel("m/s at Size 1", true)]
        [Tooltip("How fast it comes back, until the recall starts; from then on it is timed to reach the hand on the " +
                 "recall's catch.")]
        [MinValue(1)] public float throwSpeedBack = 160f;

        [TitleGroup("Tabs/Throw/Pages/Flight/Back")]
        [LabelText("Arc Sideways (× the way home)")]
        [Tooltip("How far it arcs out to the side on the way back, most halfway home, as a share of the way home, so the " +
                 "arc keeps its shape however far it flew: 0.3 is 30 m out for every 100 m it comes back. Positive to the " +
                 "right as the robot looks out at it, the side the camera looks over while aiming; negative to the left; " +
                 "0 straight back.")]
        [Range(-0.5f, 0.5f)] public float throwArc = 0.3f;

        [TitleGroup("Tabs/Throw/Pages/Flight/Back")]
        [LabelText("Arc Upwards")]
        [Tooltip("How high it goes on the way back, before it comes down into the hand. It climbs from where it turned to " +
                 "its top 90% of the way home, then drops into the hand. At 1 the top is a tenth of the way home above where " +
                 "it left the hand or where it turned, whichever is higher; at 0.32, 3.2 m above for every 100 m it comes " +
                 "back. So the arc keeps its shape however far it flew. Measured from the hand because the hand is high up " +
                 "and the hammer mostly turns lower, so a rise over the straight way home would climb all the way into the " +
                 "hand. With the sideways arc, the two make one arc, up and out to the side.")]
        [Range(0.1f, 1f)] public float throwArcUpwards = 0.32f;

        #endregion

        #region [ ===== Throw: Hits ===== ]

        [TabGroup("Tabs/Throw/Pages", "Hits", SdfIconType.Lightning, TextColor = "#FFB454")]
        [TitleGroup("Tabs/Throw/Pages/Hits/Blow", "Red robots, pogos, glass and spiked balls it hits, as a hammer swing does")]
        [LabelText("Knockback")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("How far what it hits is pushed back, along the throw, against a punch's push (a hammer swing is 2).")]
        [MinValue(0)] public float throwKnockback = 2f;

        [TitleGroup("Tabs/Throw/Pages/Hits/Blow")]
        [LabelText("Hit Stop")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("How long the game freezes when it hits a robot, against a punch that lands (OctoHitStop, in the scene: " +
                 "Hit stop, Freeze Length). A blow that destroys the robot gets the finishing blow's freeze instead. 0: none.")]
        [MinValue(0)] public float throwHitStop = 1f;

        [TitleGroup("Tabs/Throw/Pages/Hits/Blow")]
        [LabelText("Burst Size")]
        [SuffixLabel("× a hammer blow's", true)]
        [Tooltip("How big the hammer's electric hit burst is where it hits, a target or a wall, against a swing's.")]
        [MinValue(0.01)] public float throwBurstSize = 1f;

        [TitleGroup("Tabs/Throw/Pages/Hits/Blow")]
        [LabelText("Hits On The Way Back")]
        [Tooltip("On: what it passes on the way back is hit too, each once a throw; walls do not stop it. Off: only the " +
                 "first thing it meets on the way out is hit.")]
        public bool throwHitsOnWayBack = true;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Where Layer 1 ends, in metres at Size 1: the left of <see cref="layerEnds"/>, no further than the ring's Reach.</summary>
        public float InnerLayerEnd => Mathf.Clamp(layerEnds.x, 0f, Mathf.Max(0f, ringReach));

        /// <summary>
        /// Where Layer 2 ends, in metres at Size 1: the right of <see cref="layerEnds"/>, not before Layer 1 ends and no
        /// further than the ring's Reach. Layer 3 runs on from here to the Reach.
        /// </summary>
        public float MiddleLayerEnd => Mathf.Clamp(layerEnds.y, InnerLayerEnd, Mathf.Max(InnerLayerEnd, ringReach));

        /// <summary>Whether a layer is set to end past the ring's Reach (after the Reach was made shorter): shown as a warning over the slider.</summary>
        private bool LayersPastReach => Mathf.Max(layerEnds.x, layerEnds.y) > ringReach + 0.01f;

        /// <summary>The warning over the slider when a layer is set to end past the ring's Reach.</summary>
        private string LayersNote
        {
            get
            {
                string __reach = Metres(ringReach);
                if (layerEnds.x > ringReach + 0.01f)
                {
                    return "Layer 1 is set to end at " + Metres(layerEnds.x) + " m at Size 1, past the ring's Reach (" + __reach +
                           ", Ring page): the ring stops at " + __reach + ", so Layer 1 ends there and Layers 2 and 3 have no room.";
                }

                return "Layer 2 is set to end at " + Metres(layerEnds.y) + " m at Size 1, past the ring's Reach (" + __reach +
                       ", Ring page): the ring stops at " + __reach + ", so Layer 2 ends there and Layer 3 has no room.";
            }
        }

        #endregion

        #region [ ===== Public Methods ===== ]

        /// <summary>
        /// Which layer of the ring something <paramref name="__distance"/> metres out from where the head came down is in
        /// (to the nearest edge of its body), for a robot of <paramref name="__size"/>: Layer 1 nearest, then Layer 2, out to
        /// where each is set to end (<see cref="layerEnds"/>, at Size 1, times <paramref name="__size"/>), then Layer 3, out
        /// to the ring's Reach. None beyond the Reach, where the ring never gets. A layer of no length has nothing in it.
        /// </summary>
        public RobotSlamLayer LayerAt(float __distance, float __size)
        {
            if (__distance > ringReach * __size) return RobotSlamLayer.None;

            float __inner = InnerLayerEnd * __size;
            if (__inner > 0f && __distance <= __inner) return RobotSlamLayer.Inner;

            float __middle = MiddleLayerEnd * __size;
            if (__middle > __inner && __distance <= __middle) return RobotSlamLayer.Middle;

            return RobotSlamLayer.Outer;
        }

        /// <summary>How far <paramref name="__layer"/> pushes back, against a punch's push (its Push Back); 0 for none.</summary>
        public float LayerPush(RobotSlamLayer __layer)
        {
            switch (__layer)
            {
                case RobotSlamLayer.Inner: return Mathf.Max(0f, innerLayerPush);
                case RobotSlamLayer.Middle: return Mathf.Max(0f, middleLayerPush);
                case RobotSlamLayer.Outer: return Mathf.Max(0f, outerLayerPush);
                default: return 0f;
            }
        }

        /// <summary>
        /// How far out the ring has spread <paramref name="__time"/> seconds after the head came down, for a robot of
        /// <paramref name="__size"/>: fast at first and slowing, all of its Reach by Spreads In.
        /// </summary>
        public float RingRadius(float __time, float __size)
        {
            float __left = 1f - Mathf.Clamp01(__time / Mathf.Max(0.01f, ringSpreadTime));
            return ringReach * __size * (1f - __left * __left * __left);
        }

        /// <summary>
        /// How long after the head came down the ring gets <paramref name="__distance"/> out, for a robot of
        /// <paramref name="__size"/>: <see cref="RingRadius"/> the other way round. Infinity beyond its Reach.
        /// </summary>
        public float RingTime(float __distance, float __size)
        {
            float __reach = ringReach * __size;
            if (__distance >= __reach) return float.PositiveInfinity;
            if (__distance <= 0f) return 0f;

            float __left = Mathf.Pow(1f - __distance / __reach, 1f / 3f);
            return (1f - __left) * Mathf.Max(0.01f, ringSpreadTime);
        }

        /// <summary>The streak's colours: white-blue at the head, an electric blue, a violet at its tail end; in quickly behind the head and out by the tail end.</summary>
        public static Gradient DefaultTrailColour()
        {
            var __gradient = new Gradient();
            __gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.85f, 0.92f, 1f), 0f),
                    new GradientColorKey(new Color(0.5f, 0.68f, 1f), 0.2f),
                    new GradientColorKey(new Color(0.42f, 0.5f, 1f), 0.55f),
                    new GradientColorKey(new Color(0.55f, 0.35f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.04f),
                    new GradientAlphaKey(0.75f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
            return __gradient;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void OnValidate()
        {
            if (fullFromSpeed < showFromSpeed) fullFromSpeed = showFromSpeed;

            // Layer 1 typed past the end of Layer 2 takes Layer 2's end along with it (dragging can't cross them).
            if (layerEnds.x < 0f) layerEnds.x = 0f;
            if (layerEnds.y < layerEnds.x) layerEnds.y = layerEnds.x;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>A length in metres, as the Inspector shows it: "40", "12.5".</summary>
        private static string Metres(float __metres) => __metres.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        #endregion

#if UNITY_EDITOR
        #region [ ===== Inspector ===== ]

        // The layers' colours on the bar under the slider: the same as their circles in the Scene view (OctoRobotHammerSlam).
        private static readonly Color[] _layerColours =
        {
            new Color(1f, 0.3f, 0.25f),
            new Color(1f, 0.6f, 0.2f),
            new Color(1f, 0.9f, 0.3f)
        };

        private static GUIStyle _layerNameStyle;
        private static GUIStyle _layerEndStyle;

        /// <summary>
        /// Under the Layers slider, and lined up with it: the ring from where the head comes down (left) out to its Reach
        /// (right), each layer in its colour, with where each ends written under it. Drawn only: the slider sets them.
        /// </summary>
        private void DrawLayersBar()
        {
            Rect __barRow = UnityEditor.EditorGUILayout.GetControlRect(false, 18f);
            Rect __endsRow = UnityEditor.EditorGUILayout.GetControlRect(false, 14f);
            if (Event.current.type != EventType.Repaint) return;

            if (_layerNameStyle == null)
            {
                _layerNameStyle = new GUIStyle(UnityEditor.EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
                _layerNameStyle.normal.textColor = new Color(0.12f, 0.08f, 0.05f);
                _layerEndStyle = new GUIStyle(UnityEditor.EditorStyles.miniLabel) { alignment = TextAnchor.UpperLeft, padding = new RectOffset() };
            }

            // Odin's slider keeps 15% of the width for each number either side and 4 more of space, and its bar is 11 wider
            // than the values it spans: the same here, so that the orange of Layer 2 sits right under the slider's bar.
            float __numbers = Mathf.Round(__barRow.width * 0.15f);
            float __left = __barRow.x + __numbers + 4f;
            float __width = Mathf.Max(24f, __barRow.width - __numbers * 2f - 8f);
            float __reach = Mathf.Max(0.01f, ringReach);
            float __end1 = InnerLayerEnd >= __reach ? __left + __width : __left + (__width - 11f) * (InnerLayerEnd / __reach);
            float __end2 = MiddleLayerEnd <= InnerLayerEnd ? __end1
                : MiddleLayerEnd >= __reach ? __left + __width : __left + (__width - 11f) * (MiddleLayerEnd / __reach) + 11f;

            var __bar = new Rect(__left, __barRow.y + 1f, __width, __barRow.height - 2f);
            UnityEditor.EditorGUI.DrawRect(__bar, new Color(0f, 0f, 0f, 0.5f));
            var __inside = new Rect(__bar.x + 1f, __bar.y + 1f, __bar.width - 2f, __bar.height - 2f);
            DrawLayer(__inside, __left, __end1, 0);
            DrawLayer(__inside, __end1, __end2, 1);
            DrawLayer(__inside, __end2, __left + __width, 2);

            // Where each ends, under it: 0 and the Reach first, then Layer 1's end and Layer 2's if there is room for them.
            float __y = __endsRow.y;
            Rect __zero = EndLabel("0", __left, __y, 0f);
            Rect __reachLabel = EndLabel(Metres(ringReach) + " Reach", __left + __width, __y, 1f);
            Rect __end1Label = default;
            if (InnerLayerEnd > 0.01f && InnerLayerEnd < __reach - 0.01f)
                __end1Label = EndLabel(Metres(InnerLayerEnd), __end1, __y, 0.5f, __zero, __reachLabel);
            if (MiddleLayerEnd > InnerLayerEnd + 0.01f && MiddleLayerEnd < __reach - 0.01f)
                EndLabel(Metres(MiddleLayerEnd), __end2, __y, 0.5f, __zero, __reachLabel, __end1Label);
        }

        /// <summary>One layer on the bar, from <paramref name="__from"/> to <paramref name="__to"/>, with its name if it fits.</summary>
        private static void DrawLayer(Rect __inside, float __from, float __to, int __layer)
        {
            float __x0 = Mathf.Max(__inside.x, __from);
            float __x1 = Mathf.Min(__inside.xMax, __to);
            if (__x1 - __x0 < 1f) return;

            var __rect = new Rect(__x0, __inside.y, __x1 - __x0, __inside.height);
            UnityEditor.EditorGUI.DrawRect(__rect, _layerColours[__layer]);
            if (__x0 > __inside.x + 0.5f) UnityEditor.EditorGUI.DrawRect(new Rect(__x0, __inside.y, 1f, __inside.height), new Color(0f, 0f, 0f, 0.6f));

            string __name = "Layer " + (__layer + 1);
            if (_layerNameStyle.CalcSize(new GUIContent(__name)).x > __rect.width - 2f) __name = (__layer + 1).ToString();
            if (_layerNameStyle.CalcSize(new GUIContent(__name)).x > __rect.width) return;
            GUI.Label(__rect, __name, _layerNameStyle);
        }

        /// <summary>
        /// A number under the bar at <paramref name="__x"/> (<paramref name="__anchor"/> 0 starts there, 0.5 centres on it, 1
        /// ends there), kept inside the bar's ends; not drawn if it would run into one of <paramref name="__others"/>.
        /// </summary>
        private static Rect EndLabel(string __text, float __x, float __y, float __anchor, params Rect[] __others)
        {
            var __content = new GUIContent(__text);
            Vector2 __size = _layerEndStyle.CalcSize(__content);
            var __rect = new Rect(__x - __size.x * __anchor, __y, __size.x, __size.y);
            foreach (Rect __other in __others)
            {
                if (__other.width > 0f && __rect.xMin < __other.xMax + 3f && __rect.xMax > __other.xMin - 3f) return default;
            }

            GUI.Label(__rect, __content, _layerEndStyle);
            return __rect;
        }

        #endregion
#endif
    }
}
