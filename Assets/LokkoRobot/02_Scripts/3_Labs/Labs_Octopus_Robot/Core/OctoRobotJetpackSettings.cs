using Unity.Cinemachine;
using Octo.DebugTools;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The jetpack's settings, in one asset (OctoRobotJetpackSettings, beside the robots' own settings): the glide, hold
    /// Circle with the jetpack on (read by <see cref="OctoRobotJetpack"/>), its meter and cooldown, and how it looks and
    /// sounds (read by <see cref="OctoRobotJetpackEffects"/>, <see cref="OctoRobotJetpackRig"/> for its wings and fan,
    /// <see cref="OctoRobotJetpackMeter"/> and the camera: <see cref="OctoCameraEffectHandler"/> for the field of view and
    /// the shakes, OctopusRobotPilot for the zoom out, the raise and the auto-rotate).
    /// <para>
    /// Heights and speeds go by the robot that wears it: "its height" is its capsule's height, about 74 m for the player's
    /// robot, and "its top walking speed" its settings' Max Ground Speed. So the glide keeps its shape whatever size the
    /// robot is. Read-only at runtime: nothing writes to it while the game is playing, and changes made in Play mode are
    /// kept.
    /// </para>
    /// <para>
    /// In the Inspector the values are on four tabs, Glide (Height, Speed, Lean), Fuel (Meter, Out Of Fuel), Camera and
    /// Effects (Thruster, Wings And Fan, Water, Meter, Sound). Layout only: the fields are plain serialized fields. On the Camera tab, Zoom Out,
    /// Raise Camera and Widen By each have a bar under them (<see cref="StretchBarAttribute"/>) showing the camera as it is now in the
    /// open level and where the glide takes it; drag along it to set them.
    /// </para>
    /// <para>
    /// A <see cref="CheatPanelSettings"/>: the settings ticked in the Inspector's Cheat column, at the right, are listed in
    /// the in-game Cheat Panel, on its Player Robot tab.
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "SO/Robot/OctoRobotJetpackSettings", fileName = "OctoRobotJetpackSettings")]
    [TypeInfoBox("The jetpack's settings: hold Circle to glide at a height over the ground, until the meter runs dry. " +
                 "Heights go by the robot's own height and speeds by its top walking speed. Hover over a name to see " +
                 "what it does. Changes made in Play mode are kept.")]
    public class OctoRobotJetpackSettings : CheatPanelSettings
    {
        #region [ ===== Glide: Height ===== ]

        [TabGroup("Tabs", "Glide", SdfIconType.Wind, TextColor = "#9FD8FF")]
        [TabGroup("Tabs/Glide/Pages", "Height", SdfIconType.ArrowUpCircle, TextColor = "#9FD8FF", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Glide/Pages/Height/Height", "Held over the ground below it, and over what is just ahead")]
        [LabelText("Glide Height")]
        [SuffixLabel("× its height", true)]
        [Tooltip("How high its feet glide over the ground below them, against its own height. Water counts as ground.")]
        [MinValue(0)] public float glideHeight = 1.5f;

        [TitleGroup("Tabs/Glide/Pages/Height/Height")]
        [LabelText("Rise Speed")]
        [SuffixLabel("its heights a second", true)]
        [Tooltip("The fastest it goes up, taking off and rising over what is ahead.")]
        [MinValue(0.01)] public float riseSpeed = 2.5f;

        [TitleGroup("Tabs/Glide/Pages/Height/Height")]
        [LabelText("Height Ease")]
        [SuffixLabel("s", true)]
        [Tooltip("How gently it comes to the glide height: about how long it takes to close most of the gap, slowing as it " +
                 "gets there. Shorter is snappier; longer floats.")]
        [MinValue(0.01)] public float heightEase = 0.35f;

        [TitleGroup("Tabs/Glide/Pages/Height/Height")]
        [LabelText("Sink Speed")]
        [SuffixLabel("its heights a second", true)]
        [Tooltip("The fastest it comes down where the ground drops away below it: slow, so it glides across a gap, sinking " +
                 "a little, rather than dropping into it.")]
        [MinValue(0.01)] public float sinkSpeed = 0.4f;

        [TitleGroup("Tabs/Glide/Pages/Height/Height")]
        [LabelText("Look Ahead")]
        [SuffixLabel("s", true)]
        [Tooltip("How far ahead it looks for higher ground, as how far it goes in this long: it starts rising before it " +
                 "reaches a step or a ledge. 0: only the ground below it.")]
        [MinValue(0)] public float lookAhead = 0.35f;

        [TitleGroup("Tabs/Glide/Pages/Height/Height")]
        [LabelText("Water Layers")]
        [Tooltip("The layers of the water volumes, whose top counts as ground for the glide height: the Water layer.")]
        public LayerMask waterLayers = 1 << 4;

        [TitleGroup("Tabs/Glide/Pages/Height/Hover", "A slow rise and fall while it glides")]
        [LabelText("Bob Height")]
        [SuffixLabel("% of its height", true)]
        [Tooltip("How far it rises and falls about the glide height. 0: no bob.")]
        [MinValue(0)] public float bobHeight = 3f;

        [TitleGroup("Tabs/Glide/Pages/Height/Hover")]
        [LabelText("Bob Every")]
        [SuffixLabel("s", true)]
        [Tooltip("How long one rise and fall takes.")]
        [MinValue(0.1)] public float bobEvery = 1.8f;

        #endregion

        #region [ ===== Glide: Speed ===== ]

        [TabGroup("Tabs/Glide/Pages", "Speed", SdfIconType.Speedometer2, TextColor = "#FFD27F")]
        [TitleGroup("Tabs/Glide/Pages/Speed/Speed", "Steered with the stick, as on foot, with more weight")]
        [LabelText("Glide Speed")]
        [SuffixLabel("× its top walking speed", true)]
        [Tooltip("How fast it glides with the stick pushed all the way, against its top walking speed (its settings' Max " +
                 "Ground Speed).")]
        [MinValue(0)] public float glideSpeed = 1.3f;

        [TitleGroup("Tabs/Glide/Pages/Speed/Speed")]
        [LabelText("Speed Up")]
        [SuffixLabel("s", true)]
        [Tooltip("About how long it takes to get up to glide speed, and to swing round onto a new way.")]
        [MinValue(0.01)] public float speedUpTime = 0.6f;

        [TitleGroup("Tabs/Glide/Pages/Speed/Speed")]
        [LabelText("Slow Down")]
        [SuffixLabel("s", true)]
        [Tooltip("About how long it takes to come to a hover with the stick let go: longer than speeding up, so it carries " +
                 "on for a while, as something this heavy does.")]
        [MinValue(0.01)] public float slowDownTime = 1f;

        [TitleGroup("Tabs/Glide/Pages/Speed/Speed")]
        [EnableIf(nameof(autoRotateCamera))]
        [LabelText("Robot Turn Speed")]
        [SuffixLabel("° a second", true)]
        [Tooltip("While it glides, the robot turns at this one speed, in degrees a second, from the start of a turn to its " +
                 "end, whichever way you push the stick (slower with the stick pushed only part way). Held to one side, it " +
                 "keeps turning that way, round and round, with the camera turning along, staying behind it. 0: it turns " +
                 "as on foot (Turn, below), quickly at first and then easing in, and held to one side it turns that way " +
                 "once and flies on. Aiming the hammer, it steers as on foot. Only with Auto-Rotate Camera on (Camera tab): " +
                 "greyed out while it is off.")]
        [MinValue(0), MaxValue(180)] public float glideTurnSpeed = 60f;

        [TitleGroup("Tabs/Glide/Pages/Speed/Speed")]
        [DisableIf(nameof(RobotTurnSpeedInUse))]
        [LabelText("Turn")]
        [SuffixLabel("× its walking turn", true)]
        [Tooltip("How quickly it turns to face the way it is steered, against how it turns on foot (its settings' Turn " +
                 "Sharpness): below 1 turns heavier. Used with Robot Turn Speed at 0 or Auto-Rotate Camera off. Greyed out " +
                 "while Robot Turn Speed (above) is in use: the way it is steered then comes round at that one speed, and " +
                 "this only says how closely the robot's body keeps up with it (at 1, about 5° behind it turning at 60° a " +
                 "second, 10° at 120).")]
        [MinValue(0.01)] public float turnShare = 0.6f;

        /// <summary>
        /// Whether Robot Turn Speed is what turns the robot in a glide: above 0 with Auto-Rotate Camera on (as
        /// OctopusRobotPilot takes it). Turn is greyed out meanwhile.
        /// </summary>
        private bool RobotTurnSpeedInUse => autoRotateCamera && glideTurnSpeed > 0f;

        [TitleGroup("Tabs/Glide/Pages/Speed/Aiming The Hammer", "Hold L2 in a glide to aim, R2 to throw")]
        [LabelText("Speed While Aiming")]
        [SuffixLabel("× glide speed", true)]
        [Tooltip("How fast it glides while the hammer is aimed and thrown, against Glide Speed. Steered with the stick as " +
                 "ever, but facing where the camera looks, and turning to it as quickly as on foot. 0: it slows to a hover " +
                 "while it aims.")]
        [MinValue(0), MaxValue(1)] public float speedWhileAiming = 0.5f;

        #endregion

        #region [ ===== Glide: Lean ===== ]

        [TabGroup("Tabs/Glide/Pages", "Lean", SdfIconType.Send, TextColor = "#C9A0FF")]
        [TitleGroup("Tabs/Glide/Pages/Lean/Lean", "The body swings about the jetpack, the legs trailing")]
        [LabelText("Lean Forward")]
        [SuffixLabel("°", true)]
        [Tooltip("How far it leans into the way it glides at glide speed; less the slower it goes.")]
        [Range(0f, 45f)] public float leanForward = 14f;

        [TitleGroup("Tabs/Glide/Pages/Lean/Lean")]
        [LabelText("Bank Into Turns")]
        [SuffixLabel("°", true)]
        [Tooltip("How far it banks into a sharp turn at glide speed, the inside down.")]
        [Range(0f, 45f)] public float bankIntoTurns = 18f;

        [TitleGroup("Tabs/Glide/Pages/Lean/Lean")]
        [LabelText("Lean Ease")]
        [SuffixLabel("s", true)]
        [Tooltip("About how long a lean or a bank takes to come in and to go out again.")]
        [MinValue(0.01)] public float leanEase = 0.25f;

        #endregion

        #region [ ===== Fuel: Meter ===== ]

        [TabGroup("Tabs", "Fuel", SdfIconType.BatteryHalf, TextColor = "#8FD694")]
        [TabGroup("Tabs/Fuel/Pages", "Meter", SdfIconType.BatteryHalf, TextColor = "#8FD694", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Fuel/Pages/Meter/Meter", "Let go early, it keeps what is left and refills on the ground")]
        [LabelText("Glide Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long a full meter glides for.")]
        [MinValue(0.1)] public float glideTime = 5f;

        [TitleGroup("Tabs/Fuel/Pages/Meter/Meter")]
        [LabelText("Least To Start")]
        [SuffixLabel("of a full meter", true)]
        [Tooltip("The least the meter must hold for the jetpack to fire up: less, and Circle only makes the meter shake.")]
        [Range(0f, 1f)] public float leastToStart = 0.15f;

        [TitleGroup("Tabs/Fuel/Pages/Meter/Meter")]
        [LabelText("Low At")]
        [SuffixLabel("of a full meter", true)]
        [Tooltip("Below this the meter's ring turns red and pulses, and the flame sputters.")]
        [Range(0f, 1f)] public float lowAt = 0.25f;

        [TitleGroup("Tabs/Fuel/Pages/Meter/Refill", "On the ground, after any glide that was let go early")]
        [LabelText("Refill Delay")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it waits on the ground before the meter starts to refill.")]
        [MinValue(0)] public float refillDelay = 0.6f;

        [TitleGroup("Tabs/Fuel/Pages/Meter/Refill")]
        [LabelText("Refill Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the meter takes to refill from empty to full.")]
        [MinValue(0.1)] public float refillTime = 3f;

        [TitleGroup("Tabs/Fuel/Pages/Meter/Refill")]
        [LabelText("Refills In The Air")]
        [Tooltip("On: the meter refills off the ground as well, between glides. Off: only on the ground.")]
        public bool refillsInAir;

        #endregion

        #region [ ===== Fuel: Out Of Fuel ===== ]

        [TabGroup("Tabs/Fuel/Pages", "Out Of Fuel", SdfIconType.HourglassSplit, TextColor = "#FF8F7A")]
        [TitleGroup("Tabs/Fuel/Pages/Out Of Fuel/Run Dry", "Run dry, it drops as when let go early; the cooldown runs once it lands")]
        [LabelText("Cooldown")]
        [SuffixLabel("s", true)]
        [Tooltip("How long after it lands before the jetpack can fire up again, the meter filling meanwhile.")]
        [MinValue(0)] public float cooldown = 4f;

        #endregion

        #region [ ===== Camera ===== ]

        [TabGroup("Tabs", "Camera", SdfIconType.CameraVideoFill, TextColor = "#C9A0FF")]
        [TitleGroup("Tabs/Camera/Zoom Out", "Further back from the robot while it glides: the player's robot only")]
        [LabelText("Zoom Out")]
        [SuffixLabel("% further back", true)]
        [Tooltip("How much further back from the robot the camera goes while it glides, as a share of how far back it is: " +
                 "at 15 it goes 15% further. On top of wherever the player has zoomed it to; the camera's own wall check " +
                 "still pulls it in where a wall is in the way. 0: it stays where it is. The bar under it shows the " +
                 "distance the camera keeps from the player's robot (that robot's settings' Camera Distance, Pilot tab, " +
                 "times its Size) and where this takes it.")]
        [StretchBar(nameof(CameraDistanceNow), StretchBy.Percent, 100f, Unit = " m", Step = 1f, StretchedLabel = "Gliding",
            Colour = "#9FD8FF", NowFrom = "the player's robot's Camera Distance, Pilot tab, times its Size")]
        [MinValue(0), MaxValue(100)] public float cameraZoomOut = 15f;

        [TitleGroup("Tabs/Camera/Raise", "Higher above the robot while it glides: the player's robot only")]
        [LabelText("Raise Camera")]
        [SuffixLabel("% higher", true)]
        [Tooltip("How much higher the camera goes while it glides, as a share of the height it looks at over the robot's " +
                 "feet: at 50 that height goes up by half, and the camera with it, so the robot sits lower on the screen " +
                 "with more of the ground ahead in view. 0: it stays at its height. The bar under it shows that height " +
                 "for the player's robot (its settings' Camera Height Offset, Pilot tab, times its Size: the top of its " +
                 "head) and where this takes it. Aiming the hammer in a glide, it comes back down with the aim's view.")]
        [StretchBar(nameof(CameraHeightNow), StretchBy.Percent, 200f, Unit = " m", Step = 5f, StretchedLabel = "Gliding",
            Colour = "#B8F0A0", NowFrom = "the player's robot's Camera Height Offset, Pilot tab, times its Size")]
        [MinValue(0), MaxValue(200)] public float cameraRaise = 50f;

        [TitleGroup("Tabs/Camera/Turn", "Turns round behind the robot as the robot turns: the player's robot only")]
        [LabelText("Auto-Rotate Camera")]
        [Tooltip("On: while it glides, the camera turns by itself after the robot as the robot turns, coming round behind " +
                 "it so that the way it is going stays in view, at Turn Speed. Meanwhile the stick keeps the robot going the " +
                 "way you pushed it, rather than turning on with the camera (see Re-aim Stick After), and held to one side " +
                 "it keeps turning that way (Robot Turn Speed, Glide tab). Flying along or hovering on the spot alike. Turning " +
                 "the camera by hand still works, and it doesn't turn by itself meanwhile; let go, and it comes back round " +
                 "behind the robot. Off: the camera only turns when you turn it.")]
        public bool autoRotateCamera = true;

        [TitleGroup("Tabs/Camera/Turn")]
        [ShowIf(nameof(autoRotateCamera))]
        [LabelText("Turn Speed")]
        [SuffixLabel("° a second", true)]
        [Tooltip("How fast the camera turns after the robot, in degrees a second: at this speed while the robot is side-on " +
                 "to the camera or facing back towards it, easing off over the last quarter turn as it comes round behind the " +
                 "robot. Aiming the hammer in a glide, it leaves the turning to the aim.")]
        [MinValue(0)] public float cameraTurnSpeed = 60f;

        [TitleGroup("Tabs/Camera/Turn")]
        [ShowIf(nameof(autoRotateCamera))]
        [LabelText("Re-aim Stick After")]
        [SuffixLabel("° turn of the stick", true)]
        [Tooltip("While the camera comes round behind the robot, the stick keeps the robot going the way you pushed it then, " +
                 "so that pushed right, the robot turns right with the camera coming in behind, rather than the camera " +
                 "chasing it round; held there, it keeps turning at Robot Turn Speed (Glide tab). Let go of the stick, or turn " +
                 "it by more than this, and it steers by the camera as it is now: at 45, moving the stick from right to up " +
                 "makes up ahead on the screen again. 180: only letting go does it. Lasts past a landing until then too, so " +
                 "the robot doesn't swerve as it lands.")]
        [MinValue(10), MaxValue(180)] public float stickReaimAngle = 45f;

        [TitleGroup("Tabs/Camera/Field Of View", "Wider while it glides, for the speed")]
        [LabelText("Widen Field Of View")]
        [Tooltip("On: the camera's field of view widens while it glides, by Widen By. Off: it keeps the field of view it has.")]
        public bool widenFieldOfView = true;

        [TitleGroup("Tabs/Camera/Field Of View")]
        [ShowIf(nameof(widenFieldOfView))]
        [LabelText("Widen By")]
        [SuffixLabel("°", true)]
        [Tooltip("How many degrees the field of view widens by while it glides, added to the camera's own. The bar under it " +
                 "shows the level camera's field of view (KccCineCamera's lens) and where this takes it.")]
        [StretchBar(nameof(FieldOfViewNow), StretchBy.Adding, 30f, Unit = "°", Step = 0.5f, StretchedLabel = "Gliding",
            Colour = "#C9A0FF", NowFrom = "the level camera's lens, KccCineCamera")]
        [MinValue(0), MaxValue(30)] public float cameraWiden = 8f;

        [TitleGroup("Tabs/Camera/Ease", "How the camera goes out to the glide's view and comes back")]
        [LabelText("Ease In")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the camera takes to go back and widen as it takes off, easing into the move and out of it. 0: at once.")]
        [MinValue(0)] public float cameraEaseIn = 0.5f;

        [TitleGroup("Tabs/Camera/Ease")]
        [LabelText("Ease Out")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to come back in once the thrust stops: let go, run dry or interrupted. 0: at once.")]
        [MinValue(0)] public float cameraEaseOut = 0.8f;

        [TitleGroup("Tabs/Camera/Shake", "The camera's own trauma shake, 0 to 1")]
        [LabelText("Take-off Shake")]
        [Tooltip("The trauma the camera takes as the jetpack fires up (the camera's own trauma shake, 0 to 1).")]
        [Range(0f, 1f)] public float takeOffShake = 0.2f;

        [TitleGroup("Tabs/Camera/Shake")]
        [LabelText("Flame-out Shake")]
        [Tooltip("The trauma the camera takes as the meter runs dry in the air.")]
        [Range(0f, 1f)] public float flameOutShake = 0.1f;

        #endregion

        #region [ ===== Effects: Thruster ===== ]

        [TabGroup("Tabs", "Effects", SdfIconType.Stars, TextColor = "#FFB36B")]
        [TabGroup("Tabs/Effects/Pages", "Thruster", SdfIconType.BrightnessHighFill, TextColor = "#FFB36B", TabLayouting = TabLayouting.Shrink)]
        [TitleGroup("Tabs/Effects/Pages/Thruster/Flame", "The thruster's particles are on its prefab (OctoRobot_JetpackThruster)")]
        [LabelText("Flame Size")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How big the flame and its glow are while it glides, against the prefab's own particles.")]
        [MinValue(0)] public float flameSize = 1f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Flame")]
        [LabelText("Flame Amount")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How many flame cubes, embers and puffs of smoke it gives off while it glides, against the prefab's own.")]
        [MinValue(0)] public float flameAmount = 1f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Flame")]
        [LabelText("Reaches Down To")]
        [SuffixLabel("× glide height", true)]
        [Tooltip("The flame goes all the way down to the ground under it, and ends there, while the ground is no further " +
                 "below its feet than this. Further (over a drop), it ends in the air this far below its feet.")]
        [MinValue(0.1)] public float flameReach = 1.5f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Flame")]
        [LabelText("Flame Speed")]
        [SuffixLabel("× its height a second", true)]
        [Tooltip("How fast the flame pours down out of the nozzle: the faster, the sooner it gets down to the ground.")]
        [MinValue(0.5)] public float flameSpeed = 5f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/White Smoke", "Where the flame hits the ground, white smoke bursts out across it")]
        [LabelText("Spreads Out")]
        [SuffixLabel("× its height", true)]
        [Tooltip("The furthest the white smoke rolls out across the ground from where the flame hits it.")]
        [MinValue(0)] public float flameSmokeSpread = 1.2f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/White Smoke")]
        [LabelText("Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the white smoke takes to roll out across the ground and fade away.")]
        [MinValue(0.05)] public float flameSmokeTime = 1.2f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/White Smoke")]
        [LabelText("Size")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How big the white smoke's cubes are, all through their life, against the prefab's own (its Flame Smoke): " +
                 "at 0.5 they are half as big. 0 is none.")]
        [MinValue(0)] public float flameSmokeSize = 0.5f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Dark Smoke", "Exhaust smoke falling to the ground below at any glide height, and spreading out across it")]
        [LabelText("Amount")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How much dark exhaust smoke it gives off while it glides, against the prefab's own (and the Flame Amount). " +
                 "0 is none.")]
        [MinValue(0)] public float smokeAmount = 0.1f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Dark Smoke")]
        [LabelText("Size")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How big the dark smoke's cubes are, all through their life, falling and as they spread out over the " +
                 "ground, against the prefab's own (its Smoke and Smoke Spread): at 0.5 they are half as big. 0 is none.")]
        [MinValue(0)] public float smokeSize = 0.5f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Dark Smoke")]
        [LabelText("Fall Speed")]
        [SuffixLabel("× its height a second", true)]
        [Tooltip("How fast the exhaust smoke falls from the nozzle. However high it glides, the smoke lasts long enough to " +
                 "get down to the ground below it, and spreads out across the ground where it lands.")]
        [MinValue(0.1)] public float smokeFallSpeed = 1.5f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Dark Smoke")]
        [LabelText("Spreads Out")]
        [SuffixLabel("× its height", true)]
        [Tooltip("The furthest the smoke rolls out across the ground from where it lands.")]
        [MinValue(0)] public float smokeSpread = 0.6f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Dark Smoke")]
        [LabelText("Spread Lasts")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the smoke takes to roll out across the ground and fade away.")]
        [MinValue(0.05)] public float smokeSpreadTime = 1.2f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Below And Behind")]
        [LabelText("Ground Wash Under")]
        [SuffixLabel("× glide height", true)]
        [Tooltip("The dust blown up off the ground under it shows while the ground is no further below its feet than this, " +
                 "thinning out towards it. Over water, the same for the water pushed out from under it and its spray (the " +
                 "Water page), at full down to glide height.")]
        [MinValue(0)] public float groundWashUnder = 2f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Below And Behind")]
        [LabelText("Trails Above")]
        [SuffixLabel("× glide speed", true)]
        [Tooltip("The streaks off its wing tips show above this speed, growing in as it gets up to glide speed.")]
        [Range(0f, 1f)] public float trailsAbove = 0.5f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Leg Boosters", "The dash's jets out of the middle of its soles while it glides (placed by the robot's Octo Robot Dash Effects)")]
        [LabelText("Size")]
        [SuffixLabel("× the robot's Size", true)]
        [Tooltip("How big the jets out of its feet are while it glides, as the dash's Leg Boosters (the robot's settings, " +
                 "Pilot tab, Dash look): 1 is as big as a dash's. 0 is none.")]
        [Range(0f, 2f)] public float legBoosterSize = 1f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Take-Off Blast", "Heavy smoke, dust and bits of the ground blasted out from under it as it fires up near it (OctoRobot_JetpackTakeOff)")]
        [LabelText("Size")]
        [SuffixLabel("× the robot's Size", true)]
        [Tooltip("How big the blast off the ground is as it fires up: 1 is as made for the robot's Size, so its smoke rolls " +
                 "out about two-thirds of its height across the ground and climbs a sixth to a third of it. 0 is none.")]
        [Range(0f, 2f)] public float takeOffBlastSize = 1f;

        [TitleGroup("Tabs/Effects/Pages/Thruster/Take-Off Blast")]
        [LabelText("From Up To")]
        [SuffixLabel("× its height", true)]
        [Tooltip("Firing up no higher than this over the ground, it blasts it: at full from the ground itself, smaller the " +
                 "higher it is, none from this height up (as when it fires up high after a jump). None in or over water, " +
                 "where its spray bursts out instead.")]
        [MinValue(0)] public float takeOffBlastUpTo = 1f;

        #endregion

        #region [ ===== Effects: Wings And Fan ===== ]

        [TabGroup("Tabs/Effects/Pages", "Wings And Fan", SdfIconType.Fan, TextColor = "#D7E37F")]
        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Wings", "Open as it takes off, folded once it is back on the ground (the artist's clips)")]
        [LabelText("Wing Speed")]
        [SuffixLabel("× as animated", true)]
        [Tooltip("How fast the wings open and fold, against the artist's clips on the jetpack's model (Robot_Jet_Pack_Anims_Mesh: " +
                 "1.2 s each way at 1). At 2 they open in 0.6 s. They also go at the robot's own pace, slower in water.")]
        [Range(0.25f, 3f)] public float wingSpeed = 1f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Wings")]
        [LabelText("Fold After Landing")]
        [SuffixLabel("s", true)]
        [Tooltip("How long after it lands the wings start to fold. They open as it fires up and stay open all the way down " +
                 "after a glide, let go or run dry. Firing up again while they fold opens them again from where they are. " +
                 "A plain jump leaves them as they are.")]
        [MinValue(0)] public float wingsFoldAfter = 0.2f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Wings")]
        [LabelText("Blend Time (No Clips)")]
        [SuffixLabel("s", true)]
        [Tooltip("Only when the jetpack's model has no opening and closing clips (Add Jetpack then blends its folded and open " +
                 "poses instead): how long the wings take to go from folded to open, or back, eased in and out. Turned round " +
                 "part-way, they go back from where they are. Wing Speed does not change it; the robot's pace does.")]
        [MinValue(0)] public float wingsBlendTime = 0.4f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Fan", "The fan on its back: spins with the thrust, faster the faster it goes, and runs down to a stop once it lands")]
        [LabelText("Hover Spin")]
        [SuffixLabel("turns a second", true)]
        [Tooltip("How fast the fan turns while it glides on the spot, and on the way down after a glide (let go or run dry) " +
                 "until it lands.")]
        [MinValue(0)] public float fanHoverSpin = 1.2f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Fan")]
        [LabelText("Full Spin")]
        [SuffixLabel("turns a second", true)]
        [Tooltip("How fast the fan turns at full glide speed, or rising as fast as it rises (Glide tab, Rise Speed), " +
                 "whichever it is nearer to; in between, in between. Over about 4 turns a second its three blades can look " +
                 "to turn backwards at 30 frames a second.")]
        [MinValue(0)] public float fanFullSpin = 3f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Fan")]
        [LabelText("Spin Up")]
        [SuffixLabel("s", true)]
        [Tooltip("About how long the fan takes to get up to speed as it fires up, and to a faster speed as it speeds up.")]
        [MinValue(0.01)] public float fanSpinUp = 0.4f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Fan")]
        [LabelText("Run Down")]
        [SuffixLabel("s", true)]
        [Tooltip("About how long the fan takes to slow to a slower speed, and to come to a stop once it has landed.")]
        [MinValue(0.01)] public float fanRunDown = 1.2f;

        [TitleGroup("Tabs/Effects/Pages/Wings And Fan/Fan")]
        [LabelText("Spin Clockwise")]
        [Tooltip("On: the fan turns clockwise as seen from behind the robot. Off: anticlockwise.")]
        public bool fanClockwise = true;

        #endregion

        #region [ ===== Effects: Water ===== ]

        [TabGroup("Tabs/Effects/Pages", "Water", SdfIconType.Water, TextColor = "#7FD3FF")]
        [TitleGroup("Tabs/Effects/Pages/Water/Surface", "Gliding over water, its surface is pushed out from under it (within the Thruster page's Ground Wash Under)")]
        [LabelText("Pushed Out Across")]
        [SuffixLabel("× its height, from under it", true)]
        [Tooltip("How far out from right under it the water's surface is pushed: it streams out, choppy, with ripples and " +
                 "churned foam, and calms down towards this. Drawn by the water's own shader (BuiltInWater/Water Surface).")]
        [MinValue(0)] public float waterPushOut = 2.5f;

        [TitleGroup("Tabs/Effects/Pages/Water/Surface")]
        [LabelText("Push Out Speed")]
        [SuffixLabel("× its height a second", true)]
        [Tooltip("How fast the water's surface streams out from under it, and the ripples with it.")]
        [MinValue(0)] public float waterPushSpeed = 1.2f;

        [TitleGroup("Tabs/Effects/Pages/Water/Surface")]
        [LabelText("Foam")]
        [Tooltip("How much churned white foam there is under it, breaking up as it streams out: 0 for none.")]
        [Range(0f, 1f)] public float waterFoam = 1f;

        [TitleGroup("Tabs/Effects/Pages/Water/Spray", "Thrown up and out across the water, with mist hanging over it (the particles are on the thruster prefab)")]
        [LabelText("Spray Height")]
        [SuffixLabel("× its height", true)]
        [Tooltip("How high the spray is thrown off the water at most.")]
        [MinValue(0)] public float sprayHeight = 0.6f;

        [TitleGroup("Tabs/Effects/Pages/Water/Spray")]
        [LabelText("Spray Reach")]
        [SuffixLabel("× its height, from under it", true)]
        [Tooltip("How far out from right under it the spray comes down at most.")]
        [MinValue(0)] public float sprayReach = 2.6f;

        [TitleGroup("Tabs/Effects/Pages/Water/Under Water", "Gliding in the water, with the nozzle under it: bubbles only (the surface above is left as it is)")]
        [LabelText("Bubbles Rise In")]
        [SuffixLabel("s, up glide height", true)]
        [Tooltip("Bubbles stream out of the nozzle while it is under water and rise to the surface, where they end: how long " +
                 "they take to rise as far as glide height. They speed up as they rise.")]
        [MinValue(0.1)] public float bubbleRiseTime = 1f;

        #endregion

        #region [ ===== Effects: Meter ===== ]

        [TabGroup("Tabs/Effects/Pages", "Meter", SdfIconType.PaletteFill, TextColor = "#8FD694")]
        [TitleGroup("Tabs/Effects/Pages/Meter/Meter", "Laid out as the 2D levels' ability icon, just above the jetpack")]
        [LabelText("Meter Prefab")]
        [Required, AssetsOnly]
        [Tooltip("The meter: OctoRobot_JetpackMeter. Made above the jetpack as the level starts, shown while the octopus " +
                 "drives a robot that has the jetpack.")]
        public OctoRobotJetpackMeter meterPrefab;

        [TitleGroup("Tabs/Effects/Pages/Meter/Meter")]
        [LabelText("Icon")]
        [PreviewField(48, ObjectFieldAlignment.Left)]
        [Tooltip("The picture of the jetpack in the middle of the meter: OctoRobot_JetpackIcon.")]
        public Sprite icon;

        [TitleGroup("Tabs/Effects/Pages/Meter/Place", "Just above the jetpack, always turned to face the camera, not with the robot")]
        [LabelText("Size")]
        [SuffixLabel("× the disc", true)]
        [Tooltip("How big the meter is: at 1 its ring is as wide as the round disc on the jetpack's back that the meter " +
                 "prefab was made for.")]
        [MinValue(0.1)] public float meterSize = 1.4f;

        [TitleGroup("Tabs/Effects/Pages/Meter/Place")]
        [LabelText("Gap Above The Jetpack")]
        [SuffixLabel("× its width", true)]
        [Tooltip("How far above the top of the jetpack the meter's bottom (the glide button's picture under it) is drawn, " +
                 "as the camera sees it, so the meter never covers the jetpack or the fan on its back.")]
        [Range(0f, 1f)] public float meterGap = 0.1f;

        [TitleGroup("Tabs/Effects/Pages/Meter/Place")]
        [LabelText("Clear Of The Robot")]
        [SuffixLabel("× its width", true)]
        [Tooltip("However the camera turns, the meter is kept this far in front of the robot as the camera sees it (its " +
                 "body, the jetpack and the hammer in its hand), so the robot never cuts into it. It is moved along the " +
                 "line to the camera and made smaller to match, so on screen it stays in the same place, at the same size.")]
        [MinValue(0)] public float meterClearance = 0.1f;

        [TitleGroup("Tabs/Effects/Pages/Meter/Colours", "How it moves is on the meter prefab")]
        [LabelText("Fuel")]
        [Tooltip("The ring round the icon showing what is left in the meter.")]
        public Color fuelColour = new Color(0.36f, 0.85f, 1f, 1f);

        [TitleGroup("Tabs/Effects/Pages/Meter/Colours")]
        [LabelText("Low")]
        [Tooltip("The ring below Low At (Fuel tab) while it glides, pulsing, and while there is too little to fire up.")]
        public Color lowColour = new Color(1f, 0.3f, 0.22f, 1f);

        [TitleGroup("Tabs/Effects/Pages/Meter/Colours")]
        [LabelText("Cooling Down")]
        [Tooltip("The ring while the cooldown runs, filling with it.")]
        public Color coolingColour = new Color(0.55f, 0.55f, 0.6f, 1f);

        #endregion

        #region [ ===== Effects: Sound ===== ]

        [TabGroup("Tabs/Effects/Pages", "Sound", SdfIconType.Wind, TextColor = "#FFD27F")]
        [TitleGroup("Tabs/Effects/Pages/Sound/Sound", "Played by the game's sound manager (only there when the game starts from Boot)")]
        [LabelText("Thrust Loop")]
        [AssetsOnly]
        [Tooltip("Raised with true as the thrust starts and false as it stops: IsOnHoverMode, Lokko's jetpack loop " +
                 "(SFX_PA_JetPack). Optional.")]
        public BoolGameEvent thrustSound;

        #endregion

        #region [ ===== Inspector: The Camera Now ===== ]

        /// <summary>
        /// For the Camera tab's Zoom Out bar: how far back the camera sits from the player's robot as it drives it (that
        /// robot's settings' Camera Distance, Pilot tab, times its Size), from the open scenes; NaN when there is none.
        /// </summary>
        private static float CameraDistanceNow
        {
            get
            {
#if UNITY_EDITOR
                FindTheCamera();
                OctoRobot __robot = _inspectorRobot;
                return __robot != null && __robot.Config != null ? __robot.Config.cameraDistance * __robot.Size : float.NaN;
#else
                return float.NaN;
#endif
            }
        }

        /// <summary>
        /// For the Camera tab's Raise Camera bar: the height over the player's robot's feet that the camera looks at as it
        /// drives it (that robot's settings' Camera Height Offset, Pilot tab, times its Size), from the open scenes; NaN
        /// when there is none.
        /// </summary>
        private static float CameraHeightNow
        {
            get
            {
#if UNITY_EDITOR
                FindTheCamera();
                OctoRobot __robot = _inspectorRobot;
                return __robot != null && __robot.Config != null ? __robot.Config.cameraHeightOffset * __robot.Size : float.NaN;
#else
                return float.NaN;
#endif
            }
        }

        /// <summary>
        /// For the Camera tab's Widen By bar: the level camera's field of view, as set on its lens (KccCineCamera's), from
        /// the open scenes; NaN when there is none.
        /// </summary>
        private static float FieldOfViewNow
        {
            get
            {
#if UNITY_EDITOR
                FindTheCamera();
                return _inspectorCamera != null ? _inspectorCamera.m_Lens.FieldOfView : float.NaN;
#else
                return float.NaN;
#endif
            }
        }

#if UNITY_EDITOR
        // What those bars read, looked for at most once a second: a level this big takes a while to search, and the
        // Inspector redraws often.
        private static OctoRobot _inspectorRobot;
        private static CinemachineVirtualCamera _inspectorCamera;
        private static double _inspectorLookedAt = double.NegativeInfinity;

        private static void FindTheCamera()
        {
            if (_inspectorRobot != null && _inspectorCamera != null) return;

            double __time = UnityEditor.EditorApplication.timeSinceStartup;
            if (__time - _inspectorLookedAt < 1.0) return;
            _inspectorLookedAt = __time;

            if (_inspectorRobot == null)
            {
                foreach (OctoRobot __robot in FindObjectsByType<OctoRobot>(FindObjectsSortMode.None))
                {
                    if (__robot.Team != RobotTeam.Player) continue;

                    _inspectorRobot = __robot;
                    break;
                }
            }

            if (_inspectorCamera == null)
            {
                OctoCameraEffectHandler __handler = FindAnyObjectByType<OctoCameraEffectHandler>();
                _inspectorCamera = __handler != null ? __handler.GetComponent<CinemachineVirtualCamera>() : null;
            }
        }
#endif

        #endregion
    }
}
