using System.Globalization;
using Octo.DebugTools;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>
    /// Everything about a robot that is worth tuning, in one asset. There are two: one for the player's robot and
    /// one for the NPC robots, which differ in how many punches they take and in what happens when they die.
    /// <para>
    /// The speeds, sizes and forces are the Coop Robot's, scaled to this robot's height: it stands about 14.7 m
    /// against the Coop Robot's 13.3 m. Rates (the "per second" values) are not distances and were not scaled.
    /// </para>
    /// <para>Read-only at runtime. Nothing writes to it while the game is playing.</para>
    /// <para>
    /// In the Inspector the values are laid out on four tabs with Odin Inspector: Movement, Combat, Death, and
    /// Pilot or NPC, whichever robot <see cref="settingsFor"/> says these are for; the other one's values are not
    /// shown. The Combat tab has three pages of its own: Punching, Getting Hit and Hit Effects; the NPC tab has its own,
    /// in the order an NPC robot goes through them: Patrol, Noticing, Charge Up, Cannon, Chase, Leap and Attack. All that
    /// is layout only. The fields are plain serialized fields, in the order they were added, and the read-outs
    /// (jump height, time until the next punch can land, how far a punch knocks it back, the whole death and
    /// respawn) are worked out from them for display and are not stored.
    /// </para>
    /// <para>
    /// A <see cref="CheatPanelSettings"/>: the settings ticked in the Inspector's Cheat column, at the right, are listed in
    /// the in-game Cheat Panel, each asset on its own Tab (Red Robots, Player Robot).
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "SO/Robot/OctoRobotConfig", fileName = "OctoRobotConfig")]
    [TypeInfoBox("Tuning for one kind of robot: OctoRobotConfig_Player is the robot the player drives, " +
                 "OctoRobotConfig_Npc the red robots. Hover over a name to see what it does. Changes made in " +
                 "Play mode are kept.")]
    public class OctoRobotConfig : CheatPanelSettings
    {
        #region [ ===== Settings ===== ]

        // ---- Movement tab ----

        [TabGroup("Tabs", "Movement", SdfIconType.ArrowsMove, TextColor = "#8FD694")]
        [TitleGroup("Tabs/Movement/Body")]
        [SuffixLabel("m", true)]
        [Tooltip("Radius of the robot's character capsule, in metres. This is how close it can get to a wall or " +
                 "to another robot.")]
        [MinValue(0.1)] public float capsuleRadius = 3.5f;

        [TitleGroup("Tabs/Movement/Body")]
        [SuffixLabel("m", true)]
        [Tooltip("Height of the capsule, in metres: the robot's own height.")]
        [MinValue(0.1)] public float capsuleHeight = 14.7f;

        [TitleGroup("Tabs/Movement/Body")]
        [Tooltip("What the robot can stand on, and is always stopped by. The Octopus lab's ground is default " +
                 "geometry (0), stairs (6), complicated geometry (9) and ground (12), in its own layer numbering; " +
                 "not the layers characters are on, so a robot never comes to rest on top of another robot, the " +
                 "octopus or a crab. In a level that keeps its floors on other layers, those layers.")]
        public LayerMask standOnLayers = (1 << 0) | (1 << 6) | (1 << 9) | (1 << 12);

        [TitleGroup("Tabs/Movement/Body")]
        [Tooltip("The layers robots' bodies are on: the player layer (7) and the NPC layer (11) in the Octopus lab. " +
                 "Added to what the robot is stopped by, as the lab's collision matrix has each of these ignore " +
                 "itself and two NPC robots used to walk straight into each other. On these layers only robot " +
                 "bodies stop it: a character or a crab on them never holds a robot up.")]
        public LayerMask robotBodyLayers = (1 << 7) | (1 << 11);

        [TitleGroup("Tabs/Movement/Body in walls", "Its drawn body kept out of walls and pipes, not only its capsule")]
        [LabelText("Keep Body Out Of Walls")]
        [Tooltip("On: the drawn robot but for its arms, not only its capsule, is kept out of walls, pipes and the rest of the " +
                 "level's solid geometry (what is on the Stand On Layers), whatever it is doing. On the ground that is the Body " +
                 "Shape below, measured over its idle and its walk: its shoulders, legs and feet stop at a wall, where with the " +
                 "capsule alone they went into it; it slides along a wall; knocked back into one it stops where its back meets " +
                 "it (and slams into it: Combat tab, Getting Hit page); and a pipe lying on the ground stops it where its feet " +
                 "meet the pipe, where it used to ride up over it with its legs going through. In the air from a jump or a " +
                 "fall it is the body as it is posed, so a jump, which draws the legs up, carries it onto a ledge or over a pipe " +
                 "its stride would catch on. Slopes it can stand on are never in its way. The arms bend instead (Arms Bend At Walls), and the back " +
                 "where the upper body leans further than that shape (Back Bends At Walls). The level has to leave it room: " +
                 "doors and gaps at least as wide as the body (Measured, below, times its Size). Off: only the capsule is kept " +
                 "out while it stands and walks.")]
        public bool keepBodyOutOfWalls;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Arms Bend At Walls")]
        [Tooltip("On: the robot's arms never go into walls, pipes or the rest of the level's solid geometry (what is on the " +
                 "Stand On Layers). Walking, standing or turning beside a wall or in a doorway, an arm is tucked in at the " +
                 "shoulder, the whole arm as one, so its forearm and fist hang as animated (Arm Lets Go Over). A punch thrown " +
                 "at a wall stops on the wall and lands there (Combat tab, Punching page, Hitting a wall); an arm flung back as " +
                 "the robot reels lies against the wall behind it, bent at the elbow. Where the robot goes is not changed by " +
                 "this. Other robots do not bend an arm: punches land on their drawn bodies. Off: the arms are as animated, " +
                 "through walls and all.")]
        public bool armsBendAtWalls;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Arms Bend Above")]
        [SuffixLabel("m × Size", true)]
        [ShowIf(nameof(armsBendAtWalls))]
        [Tooltip("How high above its feet something has to reach to bend its arms, in metres for the robot as built: it grows " +
                 "with the robot's Size. Anything lower is for its legs: the floor it walks on, a kerb, a pipe lying on the " +
                 "ground, a block up to its knees. Its hands swing past those as animated; of something taller, only the part " +
                 "above this height bends an arm. 2.5 is about its knees. 0: everything bends its arms, the floor included, " +
                 "which lifted a hand off the ground on every stride.")]
        [MinValue(0)] public float armsBendAbove = 2.5f;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Arm Lets Go Over")]
        [SuffixLabel("s", true)]
        [ShowIf(nameof(armsBendAtWalls))]
        [Tooltip("While the robot walks, stands or turns, an arm beside a wall or in a doorway is tucked in at the shoulder, " +
                 "the whole arm as one, its elbow, forearm and fist as animated, as far as it takes to be clear over all of " +
                 "its swing, so it neither swings into the wall nor folds in and out with every stride. This is how long it " +
                 "takes to come back out once it has room again, in seconds (it goes in within a few frames). 0: no arm is " +
                 "tucked; an arm in a wall is bent out of it afresh every frame and springs back at once.")]
        [MinValue(0)] public float armLetGoTime = 0.4f;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Arms Keep Their Room")]
        [ShowIf(nameof(armsBendAtWalls))]
        [Tooltip("On: while the robot walks, stands or turns, it keeps room beside it for its arms as they hang and swing, " +
                 "the Body Gap to spare: it is not let closer to a wall at either side than its arm there needs, and it eases " +
                 "off one it is already too close to, so its arms are not tucked in beside walls. Sideways only: it still walks " +
                 "up to a wall ahead as far as its body goes (Keep Body Out Of Walls), and into a doorway or a gap narrower than " +
                 "its arms, where it is held in the middle and its arms tuck in, both alike, while it passes. Off: it goes as " +
                 "near a wall as its body does, and the arm at that side is tucked in.")]
        public bool armsKeepRoom;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Back Bends At Walls")]
        [Tooltip("On: where the robot's upper body would lean into a wall, a pipe or anything else solid (reeling back from a " +
                 "punch, the bend away from a blow and the shake after it, charging up, turning on the spot), its back bends " +
                 "away from it instead, up the spine, so it leans on the wall rather than into it. Its legs and hips stay where " +
                 "they are, and its arms ride along and bend at the wall themselves. Other robots do not bend it. Off: the upper " +
                 "body as animated.")]
        public bool backBendsAtWalls;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Body Out When Knocked Back")]
        [Tooltip("On: as the robot goes down, destroyed, its drawn body (all but the arms) is kept out of walls and pipes as " +
                 "it is posed at each moment: falling back against a wall, it is pushed off it rather than lying through it. " +
                 "With Keep Body Out Of Walls off, also while it reels from a punch or is knocked back: knocked into a wall, it " +
                 "stops where its back, shoulder or leg meets the wall, not where its capsule does, and a stagger or a flinch " +
                 "that leans it into the wall pushes it off. Off: the capsule, or the Body Shape with Keep Body Out Of Walls, " +
                 "and the rest goes into the wall.")]
        public bool bodyOutOfWallsWhenKnockedBack;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [LabelText("Body Gap")]
        [SuffixLabel("m", true)]
        [ShowIf("@armsBendAtWalls || backBendsAtWalls || bodyOutOfWallsWhenKnockedBack || keepBodyOutOfWalls")]
        [Tooltip("Room kept between the drawn body, arms and all, and a wall, in metres, for the robot as built: it grows with " +
                 "its Size.")]
        [MinValue(0)] public float bodyGap = 0.2f;

        [TitleGroup("Tabs/Movement/Body in walls")]
        [ShowIf(nameof(keepBodyOutOfWalls))]
        [HideLabel, InlineProperty]
        [Tooltip("The drawn robot but for its arms, as the boxes that are kept out of walls while it is on the ground, one " +
                 "slice of its height each, for the robot as built. Measured from the robot's model in every moment of its " +
                 "idle and its walk by Tools > Octopus Robot > Measure Body: run it again after the model or those clips " +
                 "change. Not for tuning by hand.")]
        public CharacterBodyHull bodyShape = new CharacterBodyHull();

        /// <summary>For the Inspector: what Measure Body found, in a line.</summary>
        [TitleGroup("Tabs/Movement/Body in walls")]
        [ShowInInspector, DisplayAsString(false), LabelText("Measured")]
        [ShowIf(nameof(keepBodyOutOfWalls))]
        private string BodyShapeReadout => bodyShape != null ? bodyShape.Describe(capsuleRadius) : "nothing measured";

        /// <summary>
        /// Which robot these settings are for: the one the player drives, or the NPC robots. Only changes what the
        /// Inspector shows: the last tab is Pilot for the player's robot and NPC for the NPC robots, with only the
        /// values that robot uses. Not shown, so that it cannot be switched by mistake; on a new settings asset it
        /// is set from the asset's own menu (the three dots in the Inspector's header). Which settings a robot uses
        /// is set on the robot itself.
        /// </summary>
        [HideInInspector]
        public RobotTeam settingsFor = RobotTeam.Player;

        // Drawn above the tabs, not on one of them: it is the one value that is about the whole robot.
        [PropertyOrder(-100)]
        [PropertySpace(SpaceBefore = 2, SpaceAfter = 6)]
        [LabelText("Size", SdfIconType.ArrowsFullscreen)]
        [SuffixLabel("the model's scale", true)]
        [Tooltip("How big the robot is: the scale its model is given, the number that shows as Scale on its Model " +
                 "object while the game runs. It is the actual scale, not a multiple of the scale in the prefab. " +
                 "Everything that goes with the robot's size follows in proportion, from the scale it was built " +
                 "at (Model Scale As Built, on the robot): the capsule, the climbing colliders, how far its punch " +
                 "reaches, what its feet squash, how near a character has to stand to board it, the start-up " +
                 "effect, the camera while piloting, and how close an NPC robot comes to punch. So the capsule " +
                 "and the other body numbers on this asset are for the robot as built. Its speeds, jump and " +
                 "gravity do not change with it. Can be changed while the game is playing, from here or from the " +
                 "value tuner; the scene shows the model at the scale its prefab has until the game runs.")]
        [MinValue(0.1)] public float size = 1f;

        [TitleGroup("Tabs/Movement/On the ground")]
        [SuffixLabel("m/s", true)]
        [Tooltip("Top speed on the ground with the stick all the way over, in metres per second. In water it has a top " +
                 "speed of its own, Max Speed In Water (Water, below).")]
        [MinValue(0)] public float maxGroundSpeed = 44f;

        [TitleGroup("Tabs/Movement/On the ground")]
        [LabelText("Walk Animation Speed")]
        [SuffixLabel("1 = feet keep pace", true)]
        [Tooltip("How fast the walk plays on the ground, against the pace at which its feet keep pace with the ground " +
                 "going by under them. At 1 they keep pace at whatever speed the robot goes and whatever its Size: the " +
                 "walk plays faster the faster it goes, so a change of Max Ground Speed, or the stick only part way " +
                 "over, takes the steps with it. Below 1 the steps are slower than the ground and the feet slide " +
                 "forward; above 1 quicker, and they slide back. In water the walk has its own, Walk Animation Speed " +
                 "In Water (Water, below), and it goes over between the two as the robot goes in and comes out. Needs " +
                 "the strides (Animation, below); without them, 1 plays the walk as made.")]
        [MinValue(0.05)] public float walkAnimationSpeedOnGround = 1f;

        [TitleGroup("Tabs/Movement/On the ground")]
        [SuffixLabel("per s", true)]
        [Tooltip("How quickly it reaches the speed the stick asks for. A rate per second: bigger is snappier.")]
        [MinValue(0)] public float groundAcceleration = 10f;

        [TitleGroup("Tabs/Movement/On the ground")]
        [SuffixLabel("per s", true)]
        [Tooltip("How quickly it stops once the stick is let go. A rate per second: bigger stops sooner. Also " +
                 "what brings it to a halt after being knocked back.")]
        [MinValue(0)] public float groundBraking = 30f;

        [TitleGroup("Tabs/Movement/On the ground")]
        [LabelText("Ease Starts And Stops")]
        [SuffixLabel("s", true)]
        [Tooltip("Above 0: it gathers speed and sheds it the way something this heavy does, gently at first and then " +
                 "with its whole weight, rather than all at once: about this long to get up to the speed the stick asks " +
                 "for, or to come to a stop, in seconds. Acceleration and Braking above are not used then. Its walk " +
                 "keeps in step with the ground all the way down to standing, so it steps to a stop rather than slides " +
                 "to one. On for the NPC robots. 0: at the rates above, as the player's robot, which answers the stick " +
                 "at once.")]
        [MinValue(0)] public float groundEaseTime;

        [TitleGroup("Tabs/Movement/In the air")]
        [SuffixLabel("m/s", true)]
        [Tooltip("Top speed the stick can give it in the air, in metres per second.")]
        [MinValue(0)] public float maxAirSpeed = 16.5f;

        [TitleGroup("Tabs/Movement/In the air")]
        [SuffixLabel("m/s²", true)]
        [Tooltip("How hard the stick pushes it in the air, in metres per second, per second.")]
        [MinValue(0)] public float airAcceleration = 44f;

        [TitleGroup("Tabs/Movement/In the air")]
        [SuffixLabel("m/s²", true)]
        [Tooltip("How fast it loses sideways speed in the air with the stick let go, in metres per second, per second.")]
        [MinValue(0)] public float airDeceleration = 16.5f;

        [TitleGroup("Tabs/Movement/In the air")]
        [Tooltip("Air resistance. 0 for none.")]
        [MinValue(0)] public float airDrag = 0.1f;

        [TitleGroup("Tabs/Movement/On the ground")]
        [SuffixLabel("per s", true)]
        [Tooltip("How quickly it turns to face the way it is moving. A rate per second: bigger turns faster.")]
        [MinValue(0)] public float turnSharpness = 12f;

        [TitleGroup("Tabs/Movement/Turning on the spot", "With the red robot's turn animations (Tools > Octopus Robot > Add Turns)")]
        [LabelText("Turn On The Spot")]
        [Tooltip("On: asked to go or to face a way at least Turn On The Spot From round from where it faces, the robot " +
                 "stops and turns on the spot with the red robot's turn animations, its feet stepping round, then goes " +
                 "on: Turn Left or Turn Right (made for about 90 degrees) for a part turn, the Turn Around (made for 180) " +
                 "from Turn Around From on. Each is turned a little more or less than it was made for, so that it ends " +
                 "facing just the right way, even when what it turns to moves meanwhile. It does not walk or punch while " +
                 "it turns, and moves only as far as the animation's own steps take it. Nearer round than that, it turns " +
                 "as it goes, at Turn Sharpness. Off: it always turns as it goes, and standing, its feet slide round. On " +
                 "for the NPC robots; off for the player's, whose pilot wants it to turn the moment the stick does.")]
        public bool turnInPlace = true;

        [TitleGroup("Tabs/Movement/Turning on the spot")]
        [ShowIf("turnInPlace")]
        [LabelText("Turn On The Spot From")]
        [SuffixLabel("degrees", true)]
        [Tooltip("The least it turns on the spot for, in degrees round from where it faces. Nearer round than this it " +
                 "turns as it goes. At 45, Turn Left and Turn Right are turned half as far as they were made for; much " +
                 "less than that and the feet look as if they slide.")]
        [Range(10f, 170f)] public float turnInPlaceFrom = 45f;

        [TitleGroup("Tabs/Movement/Turning on the spot")]
        [ShowIf("turnInPlace")]
        [LabelText("Turn Around From")]
        [SuffixLabel("degrees", true)]
        [Tooltip("From how far round it turns with the Turn Around (made for 180 degrees) rather than Turn Left or Turn " +
                 "Right (made for about 90). The Turn Around always pivots to the right, as it was made, so to a way " +
                 "behind it on its left it goes the long way round, in the same time.")]
        [Range(90f, 180f)] public float turnAroundFrom = 135f;

        [TitleGroup("Tabs/Movement/Turning on the spot")]
        [ShowIf("turnInPlace")]
        [LabelText("Turn Speed")]
        [SuffixLabel("x as animated", true)]
        [Tooltip("How fast the turn animations play: 1 as they were made (Turn Left and Turn Right take 0.83 s, the Turn " +
                 "Around 1.73 s), 0.5 half as fast. In water they slow further, with Turn Speed In Water.")]
        [Range(0.25f, 3f)] public float turnInPlaceSpeed = 1f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [SuffixLabel("m/s²", true)]
        [Tooltip("Pull of gravity, in metres per second, per second.")]
        [MinValue(0)] public float gravity = 440f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [SuffixLabel("m/s", true)]
        [Tooltip("Upward speed a jump starts with, in metres per second. With this gravity the jump clears a " +
                 "little more than the robot's own height. The jump's animation lasts as long as the robot is in the air, " +
                 "whatever this and Gravity are: it lands as the robot does.")]
        [MinValue(0)] public float jumpSpeed = 121f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [ShowInInspector, DisplayAsString, LabelText("Jump Height"), PropertyOrder(1)]
        [PropertyTooltip("Worked out from the two values above: how high a jump lifts the robot's feet. Not stored.")]
        private string JumpHeightReadout => gravity > 0f
            ? "about " + (jumpSpeed * jumpSpeed / (2f * gravity)).ToString("0.#", CultureInfo.InvariantCulture) + " m"
            : "no gravity, so it never comes down";

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [SuffixLabel("s", true)]
        [PropertyOrder(2)]
        [Tooltip("A jump pressed this many seconds before landing still happens on landing.")]
        [MinValue(0)] public float jumpBufferTime = 0.125f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [SuffixLabel("s", true)]
        [PropertyOrder(2)]
        [Tooltip("A jump pressed this many seconds after walking off an edge still happens.")]
        [MinValue(0)] public float coyoteTime = 0.5f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [LabelText("Stop On Landing")]
        [SuffixLabel("s", true)]
        [PropertyOrder(2)]
        [Tooltip("After a jump or a fall it stands where it came down for this long, braking to a stop and facing the way " +
                 "it landed, before it walks on, as the Coop Robot does: a heavy landing. It can still jump meanwhile. " +
                 "Longer in water, with the robot's pace. 0 walks straight on.")]
        [MinValue(0)] public float landingStopTime = 0.2f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [LabelText("Leap When Held Up")]
        [SuffixLabel("x top speed", true)]
        [PropertyOrder(2)]
        [Tooltip("A jump made while its body is held off something the stick is pushing it into (a hiding pipe, the side " +
                 "of a platform), or stood right at it, leaves at this much of its top speed on the ground, the way the " +
                 "stick points, as if it had not been stopped: so it leaps over a pipe or onto a platform rather than " +
                 "hopping on the spot, as a running jump does. The stick may come a moment after the jump. It keeps that " +
                 "speed in the air for as long as the stick holds that way. Only over or up onto what it can reach: held " +
                 "off anything standing higher than its jump and Climb Up Reach (below), a wall, it hops on the spot, and " +
                 "a leap that meets something that tall in the air ends there. 0: it always hops on the spot.")]
        [Range(0f, 1.5f)] public float heldJumpSpeed = 1f;

        [TitleGroup("Tabs/Movement/Gravity and jump")]
        [LabelText("Climb Up Reach")]
        [SuffixLabel("m × Size", true)]
        [PropertyOrder(3)]
        [Tooltip("How much higher than its jump takes its feet the top of a ledge may be for it to pull itself up onto it, " +
                 "in metres for the robot as built (times its Size). Jumping at the side of a platform with the stick " +
                 "pushing into it, it climbs up its side and over the edge, rather than slide back down for having got " +
                 "there a little low; on the way down, a ledge this far above its feet is caught too. Only after a jump of " +
                 "its own, and only where it has room on top. Leap When Held Up leaps at anything it can climb. 0: it " +
                 "never climbs, and only gets onto what its feet clear.")]
        [MinValue(0)] public float climbReach = 1f;

        [TitleGroup("Tabs/Movement/Jump effects", "The Coop Robot's, as it jumps and lands (Octo Robot Jump Effects on the robot)")]
        [LabelText("Effects Size")]
        [Tooltip("Size of the dust, the voxel cubes and the beam as it takes off and lands, and of the marker under it in " +
                 "the air: 1 as big as on the Coop Robot for a robot its size, and they grow with the robot's Size. 0 for " +
                 "none.")]
        [MinValue(0)] public float jumpEffectsSize = 1f;

        [TitleGroup("Tabs/Movement/Jump effects")]
        [LabelText("Landing Marker")]
        [Tooltip("While it is in the air after a jump, a marker on the ground straight below it shows where it will come " +
                 "down, with a beam up to it: white over ground, red with no ground below it within reach, as the Coop " +
                 "Robot's jump assist marker.")]
        public bool showLandingMarker = true;

        [TitleGroup("Tabs/Movement/Animation")]
        [SuffixLabel("per s", true)]
        [LabelText("Speed Change Rate")]
        [Tooltip("How fast the run animation follows the robot's speed: the most the blend can change in one " +
                 "second, where 0 is standing and 1 is the full run.")]
        [MinValue(0.1)] public float animationSpeedChangeRate = 4f;

        [TitleGroup("Tabs/Movement/Animation")]
        [ListDrawerSettings(IsReadOnly = true, ShowPaging = false)]
        [Tooltip("How fast the ground goes by under the feet of each walk, jog and run, for the robot as built, " +
                 "in metres per second: what Walk Animation Speed (On the ground) and Walk Animation Speed In Water " +
                 "(Water) keep the steps in pace with. Measured from the clips by Tools > Octopus Robot > Set Up Leg " +
                 "Pacing: run it again after a clip in the walk and run blend is changed or swapped.")]
        public OctoRobotStride[] strides = new OctoRobotStride[0];

        [TitleGroup("Tabs/Movement/Animation")]
        [LabelText("Feet On The Ground")]
        [Tooltip("On: while it stands, walks, stares, charges up or reels on the ground, and while it stands " +
                 "parked, the drawn robot is raised or lowered every frame so that its lower foot rests on the " +
                 "ground. The walk lifts the planted foot clear of the ground for much of each step, the parked " +
                 "pose stands the soles above the ground, and the red robot, on the yellow one's animations, " +
                 "stands sunk into it. A parked robot's climbing colliders move with it. In the air, stomping, " +
                 "dying or respawning it is drawn as animated. Off: always as animated. Needs the sole points " +
                 "measured by Tools > Octopus Robot > Measure Feet.")]
        public bool keepFeetOnGround = true;

        [TitleGroup("Tabs/Movement/Water", "Going into and coming out of the lab's water (OctoRobotWater)")]
        [Tooltip("Size of the splash it throws up where it breaks the water's surface, going in and coming out: 1 as " +
                 "made (Water_Splash_Big, the crocodiles' splash), 2 twice as big, 0 none. It already grows with the " +
                 "robot's Size.")]
        [MinValue(0)] public float waterSplashSize = 1f;

        [TitleGroup("Tabs/Movement/Water")]
        [LabelText("Max Speed In Water")]
        [SuffixLabel("m/s", true)]
        [Tooltip("Its top speed while it wades through water, with the stick all the way over, in metres per second: " +
                 "its own, not tied to Max Ground Speed. It slows to it as it goes in, and picks up again as it comes out.")]
        [MinValue(0)] public float maxWaterSpeed = 17.6f;

        [TitleGroup("Tabs/Movement/Water")]
        [LabelText("Walk Animation Speed In Water")]
        [SuffixLabel("1 = feet keep pace", true)]
        [Tooltip("How fast the walk plays in water, against the pace at which its feet keep pace with the ground going " +
                 "by under them, as Walk Animation Speed does on the ground: 1 keeps them in pace at any speed, and " +
                 "the walk goes faster or slower with Max Speed In Water and the stick. Below 1 the steps are slower " +
                 "than the ground, as if the water held the legs back. Pace In Water, below, does not slow the walk: " +
                 "this is its pace in water. It eases over from the one on the ground going in.")]
        [MinValue(0.05)] public float walkAnimationSpeedInWater = 0.5f;

        [TitleGroup("Tabs/Movement/Water")]
        [LabelText("Pace In Water")]
        [SuffixLabel("of its pace on land", true)]
        [Tooltip("How fast everything else the robot does plays in water, as in slow motion: 0.5 is half as fast. All " +
                 "its animations but the walk, with the same clips (idle, stomps, reeling, jumping, dying), its jumps " +
                 "and falls (as high, taking longer) and its knockback (as far, taking longer). The walk has Walk " +
                 "Animation Speed In Water, its turning and its punches their own, below, and how fast it goes along " +
                 "the ground is Max Speed In Water, above. It eases to these going in, and back to full pace coming out.")]
        [FormerlySerializedAs("waterWalkAnimationSpeed")]
        [Range(0.05f, 1f)] public float waterTimeScale = 0.5f;

        [TitleGroup("Tabs/Movement/Water")]
        [LabelText("Turn Speed In Water")]
        [SuffixLabel("of its turning on land", true)]
        [Tooltip("How fast it turns in water, as a share of how fast it turns on land: 0.35 is about a third. The aim " +
                 "assist's turn onto a target too.")]
        [Range(0.05f, 1f)] public float waterTurnSpeed = 0.35f;

        [TitleGroup("Tabs/Movement/Water")]
        [LabelText("Punch Speed In Water")]
        [SuffixLabel("of its punch on land", true)]
        [Tooltip("How fast its punches play in water, the single punch and the held one, as a share of on land: 0.35 " +
                 "is about a third. They still land when the fist does, and the step into a punch goes with them. Needs " +
                 "the punch pace in the controller: Tools > Octopus Robot > Add Punch Pace.")]
        [Range(0.05f, 1f)] public float waterPunchSpeed = 0.35f;

        [TitleGroup("Tabs/Movement/Bubbles Under Water", "The octopus's swim bubbles, made for the robot (OctoRobotSwimBubbles): only below the surface")]
        [LabelText("Size")]
        [SuffixLabel("× Size", true)]
        [Tooltip("How big the bubbles and swirls are: 1 as made (OctoRobot_SwimBubbles), 2 twice as big, 0 none at all. " +
                 "They already grow with the robot's Size, and so do how far they drift and how fast they rise.")]
        [MinValue(0)] public float swimBubblesSize = 1f;

        [TitleGroup("Tabs/Movement/Bubbles Under Water")]
        [LabelText("Fists And Feet")]
        [SuffixLabel("per m × Size", true)]
        [Tooltip("Bubbles off each fist, shin and foot for every metre it moves through the water faster than Fists And " +
                 "Feet From, below (in metres for the robot as built: a robot twice the Size puts out as many over twice " +
                 "the distance). A fast move, a punch say, churns the water harder: more for each metre, up to 4 times " +
                 "as many, and swirls along its path. 0 none.")]
        [MinValue(0)] public float limbBubbles = 1f;

        [TitleGroup("Tabs/Movement/Bubbles Under Water")]
        [LabelText("Fists And Feet From")]
        [SuffixLabel("m/s × Size", true)]
        [Tooltip("How fast a fist, shin or foot has to move through the water before any bubbles come off it. Measured " +
                 "in the pool at Pace In Water 0.5: standing still they move up to about 1.6, walking 15 to 20, punching " +
                 "the fists up to 150.")]
        [MinValue(0)] public float limbBubblesFromSpeed = 3f;

        [TitleGroup("Tabs/Movement/Bubbles Under Water")]
        [LabelText("Punch Burst")]
        [SuffixLabel("bubbles", true)]
        [Tooltip("Bubbles blown out of the fist as each punch strikes, fanning forward, out and up round it, with swirls " +
                 "among them: the water the punch shoves aside, seen round the robot even from behind it. 0 none.")]
        [MinValue(0)] public int punchBubbles = 30;

        [TitleGroup("Tabs/Movement/Bubbles Under Water")]
        [LabelText("Body Wake")]
        [SuffixLabel("per m × Size", true)]
        [Tooltip("Bubbles peeling off the back of the body, the side it is moving away from, for every metre the robot " +
                 "goes through the water faster than Body Wake From, below. 0 none.")]
        [MinValue(0)] public float bodyWakeBubbles = 3f;

        [TitleGroup("Tabs/Movement/Bubbles Under Water")]
        [LabelText("Body Wake From")]
        [SuffixLabel("m/s × Size", true)]
        [Tooltip("How fast the robot has to go through the water before its body leaves a wake. Walking on the pool floor " +
                 "at Max Speed In Water it goes about 12.")]
        [MinValue(0)] public float bodyWakeFromSpeed = 2f;

        [TitleGroup("Tabs/Movement/Bubbles Under Water")]
        [LabelText("Vents")]
        [SuffixLabel("per s", true)]
        [Tooltip("The thin stream of bubbles always rising from the tops of its shoulders and its upper back, where the " +
                 "start-up steam comes out: bubbles a second from each. 0 none.")]
        [MinValue(0)] public float ventBubbles = 10f;

        [TitleGroup("Tabs/Movement/Walking dust", "Dust off its feet as it walks on the ground, never in water")]
        [LabelText("Footstep Dust")]
        [Tooltip("On: a puff of dust comes up from the floor round each foot as it is put down in a step, the left foot " +
                 "and the right in turn (Octo Robot Footstep Dust, the FootstepDust object on the robot), and the Coop " +
                 "Robot's run dust off the middle of the robot (RunDust) stays off. Off: the run dust, while it moves on " +
                 "the ground. Only a robot with a FootstepDust object has the puffs (the red NPC robot and the player's): on one without, " +
                 "it keeps its run dust either way.")]
        public bool footstepDust;

        [TitleGroup("Tabs/Movement/Walking dust")]
        [LabelText("Footstep Dust Size")]
        [SuffixLabel("× Size", true)]
        [ShowIf(nameof(footstepDust))]
        [Tooltip("How big each puff is: 1 as made, 2 twice as wide, as high and as fast, 0 none. It already grows with " +
                 "the robot's Size. How it looks (how many bits of dust, their colour, how far they spread and rise) is on " +
                 "the FootstepDust particle system itself.")]
        [MinValue(0)] public float footstepDustSize = 1f;

        // ---- Combat tab ----
        // On three pages of its own: Punching (the robot's own punches), Getting Hit (what a punch that lands on it does
        // to it) and Hit Effects (how that looks), each in short sections. A value marked "× Size" is for the robot as
        // built and grows with its Size.

        [TabGroup("Tabs", "Combat", SdfIconType.LightningChargeFill, TextColor = "#FFB454")]
        [TabGroup("Tabs/Combat/Pages", "Punching", SdfIconType.Bullseye)]
        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a character on foot", "The octopus, say: a box in front of the robot, in m × Size", order: 1)]
        [LabelText("Box Size")]
        [Tooltip("On another robot a punch lands where the drawn fist meets its drawn body (see Forgiveness, above). " +
                 "This box is for anything else: a character on its own feet. The space in front of the robot such a " +
                 "punch reaches at its hit time, in metres for a robot as built (times its Size): width, height and " +
                 "depth, the depth measured forward from the middle of the robot. It always reaches as far as the " +
                 "drawn fist does then, and a little past it.")]
        public Vector3 punchBoxSize = new Vector3(8f, 10f, 9f);

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a character on foot")]
        [LabelText("Box Height")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("Height of the middle of that space above the robot's feet, in metres. Low enough that the " +
                 "punch also reaches something small standing on the ground: on a robot bigger than it was " +
                 "built, the underside of the space stays that near the ground and only its top goes up.")]
        public float punchBoxCentreHeight = 6f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a robot", "Lands where the drawn fist meets its drawn body")]
        [LabelText("Forgiveness")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("A punch on another robot lands on the frame its drawn fist meets the other robot's drawn body, " +
                 "and is shown landing right there. This is how near the fist has to come to count, in metres for a " +
                 "robot as built (times its Size): 0 for touching, more to let a punch that only just misses land.")]
        [MinValue(0)] public float punchContactMargin = 0.3f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Knockback", "How far its punches shove the robots and pogos they land on")]
        [LabelText("Knockback")]
        [SuffixLabel("× theirs", true)]
        [Tooltip("How far this robot's punches knock back what they land on, times how far that is knocked back by a punch " +
                 "on its own settings: another robot's Knockback (its settings, Combat tab, Getting Hit page: it reels and " +
                 "slides back, lifted by its Lift whatever this is) and a pogo's Knocked Back (on the pogo: it hops back, " +
                 "unhurt). 1 as far as that, 2 twice as far, 0 for no slide. The punch that destroys a robot goes its " +
                 "Destroying Punch times further still. With the hammer in its hands, Knockback on the Hammer section (Pilot " +
                 "tab) counts instead.")]
        [MinValue(0)] public float punchKnockbackScale = 1f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Aim assist", "Turns it onto a robot in reach as the punch starts", order: 2)]
        [LabelText("Angle")]
        [SuffixLabel("°", true)]
        [Tooltip("When a punch starts with a robot of the other side within reach (or a lunge away), and no more than " +
                 "this many degrees either side of straight ahead, the robot turns onto it as the punch comes in, so " +
                 "the punch lands where it was meant. 0 turns it off.")]
        [Range(0f, 90f)] public float aimAssistAngle = 40f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Aim assist")]
        [LabelText("Turn Speed")]
        [ShowIf("@aimAssistAngle > 0")]
        [Tooltip("How sharply it turns onto its target meanwhile, as Turn Sharpness on the Movement tab: more is " +
                 "quicker.")]
        [MinValue(0)] public float aimAssistTurnSharpness = 20f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Aim assist")]
        [LabelText("Time")]
        [ShowIf("@aimAssistAngle > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("For how long after the punch starts it keeps turning onto its target, in seconds.")]
        [MinValue(0)] public float aimAssistTime = 0.3f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Lunge", "Steps in with a punch that would fall just short", order: 3)]
        [LabelText("Distance")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("A target the fist would fall this much short of, at most, is lunged at: the robot steps in with the " +
                 "punch so it lands. In metres for a robot as built (times its Size). 0 for no lunge.")]
        [MinValue(0)] public float lungeDistance = 3f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Lunge")]
        [LabelText("Time")]
        [ShowIf("@lungeDistance > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the step in takes, in seconds, from the moment the punch starts.")]
        [MinValue(0.01)] public float lungeTime = 0.12f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Button", "How a press of the punch button is read", order: 4)]
        [LabelText("Min Hold")]
        [SuffixLabel("s", true)]
        [Tooltip("The shortest time the punch stays on once pressed, in seconds, so the quickest tap still " +
                 "throws one punch.")]
        [MinValue(0)] public float minPunchHold = 0.1f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Button")]
        [LabelText("Buffer Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long a press of the punch button waits for the arms to be free, in seconds. A tap made " +
                 "while they are still coming back from the last punch is thrown as soon as they are, and is " +
                 "not lost. Past this it is given up on.")]
        [MinValue(0)] public float punchBufferTime = 0.6f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a character on foot")]
        [LabelText("Damage")]
        [Tooltip("What one punch takes from a character on foot, as a fraction of its full health. NPC robots " +
                 "stomp on the octopus rather than punch it when they have the stomps (NPC tab, Attack page, " +
                 "Stomping the octopus), and punch the wall it clings to higher up a wall, with a punch of its own (NPC " +
                 "tab, Attack page, Wall punch), so this " +
                 "counts only for a punch that lands on it anyway.")]
        [Range(0f, 1f)] public float damageToCharacterOnFoot = 0.5f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting fish", "Piranhas and sharks in the water die to one punch (OctoRobotFishPuncher, on the player's robot)", order: 5)]
        [LabelText("Fling Speed")]
        [SuffixLabel("m/s × Size", true)]
        [Tooltip("How fast a fish the punch kills is sent off, away from the robot, before the water slows it and it " +
                 "rolls belly up and sinks: in metres a second for a robot as built (times its Size). 0 drops it where " +
                 "it was.")]
        [MinValue(0)] public float fishFlingSpeed = 8f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting fish")]
        [LabelText("Blood Size")]
        [Tooltip("How big the cloud of blood bubbles a dead fish leaves is: 1 as made for the robot's punch, 2 twice as " +
                 "big, 0 none. It already grows with the fish, so a shark's is far bigger than a piranha's.")]
        [MinValue(0)] public float fishBloodSize = 1f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Whole body", "The single punch moves the hips and legs too while the robot stands", order: 6)]
        [LabelText("Up To")]
        [SuffixLabel("of its top speed", true)]
        [Tooltip("While the robot stands, the single punch moves its whole body as animated: the hips turn, sway and dip, " +
                 "the knees bend and the feet stay planted. As it gets going the punch gives way to the upper body alone, " +
                 "the legs walking on underneath and the waist turning as the hips would. This is how fast it is going, as " +
                 "a share of its top speed (the run blend: the walk is all there at 0.7), by when only the upper body " +
                 "punches. In the air, or doing anything but standing, walking or running, it is always the upper body. " +
                 "0: always the upper body alone.")]
        [Range(0f, 1f)] public float wholeBodyPunchUpTo = 0.15f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Whole body")]
        [LabelText("Fade")]
        [ShowIf("@wholeBodyPunchUpTo > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the punch takes to go over from the whole body to the upper body alone, or back, in seconds: " +
                 "when the robot starts or stops walking in the middle of a punch, say.")]
        [MinValue(0.01)] public float wholeBodyPunchFade = 0.2f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a wall", "A fist stopped on a wall, with Arms Bend At Walls (Movement tab)", order: 7)]
        [LabelText("Impact Size")]
        [Tooltip("With Arms Bend At Walls on (Movement tab), a punch thrown at a wall stops on its face, and lands there once " +
                 "per swing: the impact flash where the fist meets the wall and a burst of dust and sparks thrown back off it, " +
                 "at this share of a landed punch's, with the hit sound, a bounce back (Recoil, below) and, for the player's " +
                 "robot, a small camera shake. 0 for no flash and no burst.")]
        [Range(0f, 1f)] public float wallHitImpactSize = 0.6f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a wall")]
        [LabelText("Hit Stop Length")]
        [Tooltip("And a hit stop as slow as a landed punch's, for this share of its length, so the fist is felt to hit " +
                 "something hard. 0 for none.")]
        [Range(0f, 1f)] public float wallHitStopLength = 0.35f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a wall")]
        [LabelText("Recoil")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("And the robot bounces back off the wall, as far as its fist was held back short of where it was thrown, " +
                 "but no further than this, in metres for a robot as built (times its Size): a punch thrown from right up " +
                 "against a wall, which its arm has no room for, pushes it off the wall, and the next one has room. 0 for " +
                 "no bounce.")]
        [MinValue(0)] public float wallHitRecoil = 3f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Hitting a wall")]
        [LabelText("Recoil Time")]
        [ShowIf("@wallHitRecoil > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the bounce back takes, in seconds, slowing to a stop as a knockback does. The stick has the " +
                 "robot back after it.")]
        [MinValue(0.01)] public float wallHitRecoilTime = 0.25f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Impact", "The flash and rings where this robot's punch lands (PunchImpact), on whatever it hits", order: 8)]
        [LabelText("Flash Size")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How big the flash is where a punch lands, against its size as made: 1 is as made, 2 twice as big. The " +
                 "robots are big, so it is drawn bigger than made. A fist's hit on a wall and a blocked punch flash at " +
                 "their share of this (Hitting a wall, above; Blocked punches, on the Getting Hit page).")]
        [MinValue(0)] public float punchFlashSize = 2.5f;

        [TitleGroup("Tabs/Combat/Pages/Punching/Impact")]
        [LabelText("Ring Size")]
        [SuffixLabel("× as made", true)]
        [Tooltip("How big the rings that spread from where a punch lands grow, against their size as made. As made, they " +
                 "stop about as wide as a robot in this level is tall (70 m), inside the body they hit. At 2.5 they " +
                 "spread well out past it, to about 175 m. The stomps' shockwave ring is sized to its stomp's reach and " +
                 "is not changed by this.")]
        [MinValue(0)] public float punchRingSize = 2.5f;

        [TabGroup("Tabs/Combat/Pages", "Getting Hit", SdfIconType.BandaidFill)]
        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Health", "How many punches destroy it")]
        [LabelText("Hits To Kill")]
        [Tooltip("How many punches destroy it.")]
        [MinValue(1)] public int hitsToKill = 3;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Health")]
        [LabelText("Count Resets After")]
        [SuffixLabel("$HitResetSuffix", true)]
        [Tooltip("Seconds without being punched after which the count starts again from nothing. 0 means the " +
                 "count never clears, so the punches add up however far apart they land.")]
        [MinValue(0)] public float hitResetTime = 4f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Reeling", "How long it reels, and how soon the next punch can land", order: 1)]
        [LabelText("Invulnerable For")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds after a punch lands during which another one is shrugged off. Without it the looping " +
                 "punch would land several times a second.")]
        [MinValue(0)] public float postHitInvulnerability = 0.5f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Blocked punches", "A punch that arrives while it is still invulnerable", order: 2)]
        [LabelText("Flash Size")]
        [Tooltip("A punch that reaches this robot while it is still shrugging off the last one (Invulnerable For, " +
                 "above) does no damage and does not shove it, but is shown as blocked: the impact flash alone, at " +
                 "this share of a landed punch's flash, with no ring and no screen effects. 0 for no flash.")]
        [Range(0f, 1f)] public float blockedImpactSize = 0.5f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Blocked punches")]
        [LabelText("Hit Stop Length")]
        [Tooltip("And a hit stop as slow as a landed punch's, for this share of its length. 0 for none.")]
        [Range(0f, 1f)] public float blockedHitStopLength = 0.5f;

        [TabGroup("Tabs/Combat/Pages", "Hit Effects", SdfIconType.Magic)]
        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Body flash", "Its whole body glows for a moment")]
        [LabelText("Strength")]
        [Tooltip("When a punch lands on this robot, its whole body glows white for a moment. How bright: the glow is " +
                 "added on top of the robot's own colours, so 1 takes them about to white and more makes them glare. " +
                 "0 for no flash. A blocked punch does not flash it.")]
        [MinValue(0)] public float bodyFlashStrength = 1.5f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Body flash")]
        [LabelText("Length")]
        [ShowIf("@bodyFlashStrength > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long that flash lasts, in seconds of real time, so the hit stop does not draw it out. It is at " +
                 "full strength for the first third and then fades.")]
        [MinValue(0)] public float bodyFlashDuration = 0.2f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Body flash")]
        [LabelText("Colour")]
        [ShowIf("@bodyFlashStrength > 0")]
        [ColorUsage(false)]
        [Tooltip("The colour the body glows. Not in the value tuner, which only holds numbers.")]
        public Color bodyFlashColor = Color.white;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Reeling")]
        [LabelText("Stagger Time")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it cannot move, jump or punch after being punched, while it reels.")]
        [MinValue(0)] public float staggerLockTime = 1f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Reeling")]
        [LabelText("Recovery Time")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds after it can move again during which it still cannot be punched: its time to get " +
                 "clear or to punch back. NPC robots hold their fire that long. Without it a robot can be " +
                 "punched again the moment its reeling ends and never gets to move between punches. 0 turns " +
                 "it off: it can then be punched while still reeling, as soon as Invulnerable For allows.")]
        [MinValue(0)] public float staggerRecoveryTime = 0f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Reeling")]
        [ShowInInspector, DisplayAsString, LabelText("Next Punch Can Land"), PropertyOrder(1)]
        [PropertyTooltip("Worked out from the three times above: how long after one punch lands the next one " +
                         "can. Not stored.")]
        private string NextPunchReadout
        {
            get
            {
                float __wait = staggerRecoveryTime > 0f
                    ? Mathf.Max(postHitInvulnerability, staggerLockTime + staggerRecoveryTime)
                    : postHitInvulnerability;
                return Seconds(__wait) + " after the last one";
            }
        }

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Knockback", "How far a landed punch shoves it", order: 3)]
        [LabelText("Speed")]
        [SuffixLabel("m/s", true)]
        [Tooltip("Speed it is knocked back at when punched, in metres per second, along the way the punch went. It " +
                 "slides at that speed at first and slows to a stop over the Time below, whatever its braking.")]
        [MinValue(0)] public float knockbackSpeed = 110f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Knockback")]
        [LabelText("Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the knockback slide lasts, in seconds of game time (the hit stop holds it, then it goes). Fast at " +
                 "first, easing out to a stop.")]
        [MinValue(0.01)] public float knockbackTime = 0.45f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Knockback")]
        [ShowInInspector, DisplayAsString, LabelText("Distance"), PropertyOrder(1)]
        [PropertyTooltip("Worked out from the values above: how far a punch slides it, a third of speed times time. The " +
                         "punch that destroys it, times Destroying Punch. Not stored.")]
        private string KnockbackReadout =>
            (knockbackSpeed * knockbackTime / 3f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " m, " +
            (knockbackSpeed * knockbackTime / 3f * finishingKnockbackScale).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
            " m by the destroying punch";

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Knockback")]
        [LabelText("Lift")]
        [SuffixLabel("m/s", true)]
        [Tooltip("Upward part of that shove, in metres per second: a little lifts its feet off the ground for a moment. " +
                 "0 keeps it sliding on its feet, kicking up dust.")]
        [MinValue(0)] public float knockbackLift = 11f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Knockback")]
        [LabelText("Destroying Punch")]
        [SuffixLabel("× as far", true)]
        [Tooltip("The punch that destroys it knocks it back this many times as far: it goes down sliding.")]
        [MinValue(0)] public float finishingKnockbackScale = 1.5f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall", "Knocked back into a wall, with Keep Body Out Of Walls (Movement tab)", order: 4)]
        [LabelText("Slams Into Walls")]
        [Tooltip("On: knocked back by a punch into a wall, a pipe or anything else solid, fast enough (Slam From Speed, " +
                 "below), the robot slams into it: it stops where its back meets the wall, a burst of dust and grit flies off " +
                 "the wall there, the game holds still for a moment (Hit Stop Length), the camera bounces as for a body hitting " +
                 "the ground (the camera's Ground Slam settings, times its Wall Slam Share), its back rocks forward off the wall " +
                 "(Bounce) and it bounces off a little way (Rebound). Needs Keep Body Out Of Walls on (Movement tab), which is " +
                 "what stops it at the wall. Off: it stops at the wall and nothing more.")]
        public bool wallSlam;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Slam From Speed")]
        [ShowIf(nameof(wallSlam))]
        [SuffixLabel("m/s", true)]
        [Tooltip("How fast it has to be going into the wall as it meets it to slam into it, in metres per second. Slower, at " +
                 "the end of a knockback, it only stops there.")]
        [MinValue(0)] public float wallSlamFromSpeed = 60f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Impact Size")]
        [ShowIf(nameof(wallSlam))]
        [Tooltip("Size of the flash and of the burst of dust and grit off the wall where its back meets it, against a landed " +
                 "punch's: 1 as big. 0 for none.")]
        [Range(0f, 2f)] public float wallSlamImpactSize = 1f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Hit Stop Length")]
        [ShowIf(nameof(wallSlam))]
        [Tooltip("A hit stop as slow as a landed punch's, for this share of its length, as it meets the wall. 0 for none.")]
        [Range(0f, 1f)] public float wallSlamStopLength = 0.5f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Bounce")]
        [ShowIf(nameof(wallSlam))]
        [SuffixLabel("°", true)]
        [Tooltip("How far its back rocks forward off the wall as it meets it, in degrees, on top of the stagger, and back " +
                 "again over Bounce Time. 0 for none.")]
        [Range(0f, 30f)] public float wallSlamBounceAngle = 10f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Bounce Time")]
        [ShowIf("@wallSlam && wallSlamBounceAngle > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long that rock forward and back takes, in seconds of game time.")]
        [MinValue(0.01)] public float wallSlamBounceTime = 0.4f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Rebound")]
        [ShowIf(nameof(wallSlam))]
        [SuffixLabel("m × Size", true)]
        [Tooltip("And it bounces off the wall this far, in metres for a robot as built (times its Size), slowing to a stop " +
                 "as a knockback does. Not as it goes down. 0 for none.")]
        [MinValue(0)] public float wallSlamRebound = 2f;

        [TitleGroup("Tabs/Combat/Pages/Getting Hit/Slammed into a wall")]
        [LabelText("Rebound Time")]
        [ShowIf("@wallSlam && wallSlamRebound > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long that bounce off the wall takes, in seconds.")]
        [MinValue(0.01)] public float wallSlamReboundTime = 0.3f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit blast", "Gold shards burst out of its back", order: 1)]
        [LabelText("Blast Size")]
        [SuffixLabel("× Size", true)]
        [Tooltip("When a punch lands on it, gold shards burst out of its back where the line of the punch comes through, " +
                 "driven on with the punch and carried along as it is knocked back: how big that blast is, for a " +
                 "robot as built (times its Size). 0 for none.")]
        [MinValue(0)] public float hitBlastSize = 5f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit blast")]
        [LabelText("Blast Points")]
        [ShowIf("@hitBlastSize > 0")]
        [Tooltip("How many places on its back they burst out of: 1 is where the line of the punch comes through; more " +
                 "are the places nearest to it. One more for the punch that destroys it.")]
        [Range(1, 6)] public int hitBlastPoints = 1;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Flinch", "Its body bends back from the blow", order: 2)]
        [LabelText("Angle")]
        [SuffixLabel("°", true)]
        [Tooltip("When a punch lands on it, its body bends back from the blow by this many degrees, and twists with " +
                 "it when the blow lands off the middle, on top of the animation playing. It is held there through " +
                 "the hit stop and comes back over the time below. 0 for none.")]
        [Range(0f, 45f)] public float flinchAngle = 12f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Flinch")]
        [LabelText("Time")]
        [ShowIf("@flinchAngle > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the body takes to come back from that bend, in seconds.")]
        [MinValue(0.01)] public float flinchTime = 0.5f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit shake", "It is jolted along the blow, rocks on its feet and rattles", order: 3)]
        [LabelText("Jolt")]
        [SuffixLabel("m × Size", true)]
        [PropertyOrder(0)]
        [Tooltip("And it is jolted along the blow and shakes, juddering to the side and bouncing, when the punch lands " +
                 "or once the hit stop is over (After Hit Stop, below): this far each way at first, in metres for a " +
                 "robot as built (times its Size). 0 for no jolt; the rocking and rattling (Rattle, below) are set apart.")]
        [MinValue(0)] public float hitShakeAmount = 0.35f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit shake")]
        [LabelText("After Hit Stop")]
        [ShowIf("@hitShakeAmount > 0 || hitShakeRattle > 0")]
        [PropertyOrder(4)]
        [Tooltip("On: the shake waits for the hit stop's freeze to end and plays as the robot is knocked back, on " +
                 "game time (slowed with everything else in a destroying punch's slow motion). Off: it plays the " +
                 "moment the punch lands, on real time, while the freeze holds everything else still.")]
        public bool hitShakeAfterHitStop = true;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit shake")]
        [LabelText("Time")]
        [ShowIf("@hitShakeAmount > 0 || hitShakeRattle > 0")]
        [SuffixLabel("s", true)]
        [PropertyOrder(3)]
        [Tooltip("How long the shake lasts, dying away, in seconds.")]
        [MinValue(0.01)] public float hitShakeTime = 0.35f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit shake")]
        [LabelText("Speed")]
        [ShowIf("@hitShakeAmount > 0 || hitShakeRattle > 0")]
        [SuffixLabel("per s", true)]
        [PropertyOrder(2)]
        [Tooltip("How many times a second it shakes to and fro. Lower is heavier: a big machine shakes slowly. The " +
                 "arms and head rattle faster than this, and the judder to the side out of step with it.")]
        [Range(2f, 40f)] public float hitShakeSpeed = 16f;

        [TitleGroup("Tabs/Combat/Pages/Hit Effects/Hit shake")]
        [LabelText("Rattle")]
        [SuffixLabel("°", true)]
        [PropertyOrder(1)]
        [Tooltip("How far its whole body rocks on its feet in the shake, back with the blow and side to side, in " +
                 "degrees; its arms rattle on their joints about half as much again, its head a little. 0 for none, " +
                 "leaving the jolt along the blow (Jolt, above) alone.")]
        [Range(0f, 15f)] public float hitShakeRattle = 3f;

        // ---- Death tab ----

        [TabGroup("Tabs", "Death", SdfIconType.XOctagonFill, TextColor = "#FF7B72")]
        [TitleGroup("Tabs/Death/When it is destroyed")]
        [Tooltip("On: it comes back where it started, with whoever was driving it still inside. Off: it is " +
                 "removed for good.")]
        public bool respawnsAfterDeath = true;

        [TitleGroup("Tabs/Death/When it is destroyed")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds its death takes to play, from the punch that destroys it to the burst it goes out " +
                 "in. The death animation is about 0.83 s long. After it the robot is removed, or waits out " +
                 "the delay below and respawns.")]
        [MinValue(0)] public float deathDuration = 0.85f;

        [TitleGroup("Tabs/Death/When it is destroyed")]
        [EnableIf(nameof(respawnsAfterDeath))]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it stays gone after that burst before it comes back at its start: the wait between " +
                 "being destroyed and respawning. It is out of sight and out of play for that long, and so is " +
                 "whoever was driving it, and the camera stays where it was destroyed. 0 brings it straight " +
                 "back. Only for a robot that respawns.")]
        [MinValue(0)] public float respawnDelay = 3f;

        [TitleGroup("Tabs/Death/When it is destroyed")]
        [EnableIf(nameof(respawnsAfterDeath))]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it cannot be controlled or hurt after respawning, while the respawn animation plays.")]
        [MinValue(0)] public float respawnDuration = 1.1f;

        [TitleGroup("Tabs/Death/When it is destroyed")]
        [ShowInInspector, DisplayAsString, LabelText("Whole Sequence")]
        [PropertyTooltip("Worked out from the times above: from the punch that destroys it to the player " +
                         "having control again. Not stored.")]
        private string DeathSequenceReadout => respawnsAfterDeath
            ? Seconds(deathDuration + respawnDelay + respawnDuration) + " from the last punch to control"
            : "removed " + Seconds(deathDuration) + " after the last punch";

        [TitleGroup("Tabs/Death/Hitting the ground")]
        [Tooltip("Size of the dust, rubble and shockwave thrown up where its body slams into the ground as it falls " +
                 "dead: 1 as made, 2 twice as big, 0 none. It already grows with the robot's Size. Only a death " +
                 "animation that ends lying on the ground sets it off.")]
        [MinValue(0)] public float deathSlamSize = 1f;

        [TitleGroup("Tabs/Death/Falling out of the level")]
        [SuffixLabel("m", true)]
        [Tooltip("Falling this many metres below where it started, or below the lowest ground it has stood on since, " +
                 "counts as destroyed: walking down a long slope or road does not. Kill planes do not see " +
                 "a robot, so this is what catches one that leaves the level. One coming down over water is let " +
                 "reach it first, and goes in with its splash.")]
        [MinValue(1)] public float fallKillDepth = 100f;

        [TitleGroup("Tabs/Death/Falling out of the level")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds its death takes when it has fallen out of the level: falling past the depth above it stops " +
                 "dead in the air, as the Coop Robot does, plays its death there for this long, and goes in the Coop " +
                 "Robot's falling death (smoke, a skull, then ash and fire: OctoRobot_FallDeath, on the robot's effects). " +
                 "In place of Death Duration, which is timed for a body coming down dead on the ground. 0.8 as on the Coop " +
                 "Robot. Then it respawns, or is removed, as after any death.")]
        [MinValue(0)] public float fallDeathDuration = 0.8f;

        [TitleGroup("Tabs/Death/Falling out of the level")]
        [Tooltip("Size of that falling death: 1 as big on this robot as it is on the Coop Robot, 2 twice as big, 0 " +
                 "none. It already grows with the robot's Size.")]
        [MinValue(0)] public float fallDeathSize = 1f;

        // ---- The last tab: Pilot for the player's robot, NPC for the NPC robots ----
        // Odin draws a button for every tab, whatever is in it, so the two share one tab, named by RoleTabTitle, and
        // each section in it shows only for its own robot. Its sections' paths go through "$RoleTabTitle".

        // ---- Pilot ----

        [TabGroup("Tabs", "$RoleTabTitle", SdfIconType.Robot, TextColor = "@RoleTabColour")]
        [TitleGroup("Tabs/$RoleTabTitle/Boarding", "This tab is used by the robot the player drives", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("How far, sideways, a character may be from the seat to be offered it, in metres.")]
        [MinValue(0)] public float boardRadius = 4.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Boarding", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("How far above or below the seat that character may be, in metres. Keeps the offer to the " +
                 "top of the robot rather than its sides.")]
        [MinValue(0)] public float boardHeightTolerance = 2f;

        [TitleGroup("Tabs/$RoleTabTitle/Getting out", "Only where the level has an exit for it (OctoRobotExitZone)", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("How far out from the robot's body the pilot is set down when it gets out, in metres: on the " +
                 "ground beside the robot, on the side the exit leads out of.")]
        [MinValue(0)] public float exitClearance = 4f;

        [TitleGroup("Tabs/$RoleTabTitle/Camera while piloting", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("How far back the camera sits while the robot is being piloted, in metres.")]
        [MinValue(0)] public float cameraDistance = 44f;

        [TitleGroup("Tabs/$RoleTabTitle/Camera while piloting", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("How high above the robot's feet the camera aims while it is being piloted, in metres.")]
        public float cameraHeightOffset = 9f;

        [TitleGroup("Tabs/$RoleTabTitle/Camera while piloting", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("The furthest the player may zoom out while piloting, in metres. Must be at least the distance above.")]
        [MinValue(0)] public float cameraMaxDistance = 55f;

        [TitleGroup("Tabs/$RoleTabTitle/Camera while piloting", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds the camera takes to pull back on boarding.")]
        [MinValue(0)] public float cameraBlendTime = 0.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Camera under water", "Goes under with the robot, as the octopus's camera goes under with it", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("Once the point the camera aims at (Camera Height Offset above the feet) is under the water, the " +
                 "camera is kept at least this far inside the water, in metres: below its surface, by tilting it down " +
                 "to look along rather than down at the robot, and in from the sides of the water volume, by bringing " +
                 "it closer. In the water the view is the underwater one, the water's tint, light patterns and fog, " +
                 "and the underwater ambience plays. Not scaled by Size.")]
        [MinValue(0)] public float underwaterCameraDepth = 3f;

        [TitleGroup("Tabs/$RoleTabTitle/Camera under water", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("°/s", true)]
        [Tooltip("How fast the camera tilts down to go under the surface with the robot, in degrees a second. 0 goes " +
                 "under at once.")]
        [MinValue(0)] public float underwaterCameraTiltSpeed = 40f;

        [TitleGroup("Tabs/$RoleTabTitle/Squashing crabs", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("How close to the robot's feet a crab has to be to get squashed, in metres.")]
        [MinValue(0)] public float stompRadius = 3.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Squashing crabs", VisibleIf = nameof(ForPlayerRobot))]
        [LabelText("Landing Squash Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("Coming down from a jump or a fall, the robot squashes every crab this near to where it lands, in " +
                 "metres for the robot as built: it grows with the robot's Size. Only the crabs on the ground it lands " +
                 "on, not those well above or below it. Its feet reach about 7 m from its middle as built, so 10 takes " +
                 "in the crabs right beside them too. 0 for none: then a landing squashes only what Stomp Radius, above, " +
                 "reaches.")]
        [MinValue(0)] public float landingSquashRadius = 10f;

        [TitleGroup("Tabs/$RoleTabTitle/Crabs running away", "Only in a level that has the Crab Scare object (OctoRobotCrabScare) in it", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("While the robot is being driven, a red crab this near to it, in metres, runs away from it.")]
        [MinValue(0)] public float crabScareRange = 90f;

        [TitleGroup("Tabs/$RoleTabTitle/Crabs running away", VisibleIf = nameof(ForPlayerRobot))]
        [SuffixLabel("m", true)]
        [Tooltip("A crab that is running keeps running until it is this far from the robot, in metres, and then " +
                 "goes back on patrol. Kept at least 10 m past the scare range.")]
        [MinValue(0)] public float crabCalmRange = 150f;

        [TitleGroup("Tabs/$RoleTabTitle/Hammer", "Once it has picked one up (OctoRobotHammerPickup), the punch button swings it", VisibleIf = nameof(ForPlayerRobot))]
        [LabelText("Knockback")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("With the hammer in its hands, the punch button swings the hammer: the two-handed swing, once on a tap and " +
                 "again and again while held. A blow counts as one punch towards the Hits To Kill of what it lands on, " +
                 "as a punch does, but shoves it this many times as far (that robot's own Knockback, Getting Hit page). 1 as " +
                 "far as a punch.")]
        [MinValue(0)] public float hammerKnockbackScale = 2f;

        [TitleGroup("Tabs/$RoleTabTitle/Hammer", VisibleIf = nameof(ForPlayerRobot))]
        [LabelText("Raise Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the robot takes to go over to carrying the hammer, in seconds, once picked up and after coming " +
                 "back to its feet: standing and walking as the hammer's idle and walk do, and holding it in both hands as " +
                 "that idle does while it leaps, falls or reels.")]
        [MinValue(0.01)] public float hammerHoldBlend = 0.25f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", "Square (Shift): a burst the way the stick points, or the way it faces, as Lokko's dash goes", VisibleIf = nameof(ForPlayerRobot))]
        [LabelText("Dash")]
        [Tooltip("On: a press of Square (Shift on the keyboard) while the robot is driven dashes it: the way the stick points, " +
                 "or the way it faces with the stick let go, as Lokko's dash goes. It faces the way it dashes and can be turned " +
                 "a little as it goes (Steer). A red robot or a pogo it runs into is knocked back (Knock Back). A wall, a pipe " +
                 "or another robot met head on stops it there; a jump ends it, and so does a knockback. Not while it aims, " +
                 "throws or slams with the hammer, glides on the jetpack or reels, and not where an exit is offering the way out " +
                 "(OctoRobotExitZone): Square gets the pilot out there. Off: Square only gets the pilot out, at an exit.")]
        public bool dashOn = true;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Speed")]
        [SuffixLabel("× top speed", true)]
        [Tooltip("How fast it dashes, as a multiple of its top speed where it is (Max Ground Speed, Movement tab; in water Max " +
                 "Speed In Water), in the air too. Up to it at once, held for the first part of the dash, then eased down to " +
                 "Speed After over the rest. Lokko's dash is 1.75 on the ground and 3 in the air.")]
        [Range(1f, 6f)] public float dashSpeed = 3f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long a dash lasts, in seconds; longer in water, with the robot's pace there (Pace In Water, Movement " +
                 "tab). Lokko's is 0.35.")]
        [Range(0.1f, 1f)] public float dashTime = 0.35f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Speed After")]
        [SuffixLabel("× top speed", true)]
        [Tooltip("The speed a dash eases down to by its end, as a multiple of its top speed, which it goes on at: on the ground " +
                 "the stick has it from there, as ever; in the air it carries on as from a running jump. A jump out of a dash " +
                 "goes on at this too. 1: on at its top speed. 0.1: all but stopped, as Lokko's dash ends.")]
        [Range(0f, 1.5f)] public float dashSpeedAfter = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Steer")]
        [SuffixLabel("degrees/s", true)]
        [Tooltip("How fast a dash can be turned after the stick as it goes, in degrees a second; it faces the way it is going. " +
                 "0: straight on the way it set off. The octopus's dash turns at 180.")]
        [Range(0f, 720f)] public float dashSteer = 180f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Cooldown")]
        [SuffixLabel("s", true)]
        [Tooltip("How long after a dash is over before it can dash again, in seconds (longer in water, with its pace there). " +
                 "The octopus's and the 2D player's are 1, from the end of the dash.")]
        [Range(0f, 3f)] public float dashCooldown = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("In The Air")]
        [SuffixLabel("dashes till it lands", true)]
        [Tooltip("How many times it can dash in the air before it next lands, after a jump or a fall. A dash that set off on " +
                 "the ground and runs off an edge does not count. 0: only on the ground. Lokko has 1.")]
        [Range(0, 3)] public int dashesInAir = 1;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Level In The Air")]
        [Tooltip("On: in the air a dash goes straight across, its fall stopped for as long as it lasts, and it falls from there " +
                 "as from the top of a jump; one that runs off an edge goes on level until it is over. As Lokko's, which turns " +
                 "gravity off while it dashes. Off: it falls as it dashes.")]
        public bool dashLevelInAir = true;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Knock Back")]
        [SuffixLabel("× a punch's", true)]
        [Tooltip("A red robot or a pogo a dash runs into, its body against the robot's, is knocked back away from it, unhurt, " +
                 "once a dash (OctoRobotCombat): a robot reels and slides back, a pogo hops back. This many times as far as a " +
                 "punch of its own settings knocks them back (a robot's Knockback, Getting Hit page; a pogo's Knocked Back): 1 " +
                 "as far as a punch, 2 as far as the hammer. The dash is still stopped by their bodies. 0: it does not knock " +
                 "them back.")]
        [Range(0f, 4f)] public float dashKnockback = 1.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [ShowInInspector, DisplayAsString, LabelText("Goes"), PropertyOrder(1)]
        [PropertyTooltip("Worked out from Speed, Time and Speed After at Max Ground Speed: how far a dash takes it on the " +
                         "ground, start to end, and how fast it goes at its fastest. Not stored.")]
        private string DashDistanceReadout => "about " + DashDistanceAt(maxGroundSpeed).ToString("0", CultureInfo.InvariantCulture) +
                                              " m, at up to " + (dashSpeed * maxGroundSpeed).ToString("0", CultureInfo.InvariantCulture) + " m/s";

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", "No dash animation yet: it holds one idle pose, leaning into it", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Lean Forward")]
        [SuffixLabel("degrees", true)]
        [Tooltip("How far its body bends forward at the waist while it dashes, in degrees: in quickly as it sets off, and back " +
                 "up as the dash eases off. Stands in for a dash animation, which the robot does not have. 0 for none.")]
        [Range(0f, 30f)] public float dashLean = 12f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Into The Pose")]
        [SuffixLabel("s", true)]
        [Tooltip("A dash is not a run: its legs go from whatever they were doing to its idle pose and hold it, one pose still " +
                 "for as long as the dash lasts (the run comes back once it is over). How long they take to get there, in " +
                 "seconds. 0: at once.")]
        [Range(0f, 0.3f)] public float dashPoseBlend = 0.08f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Camera Widen")]
        [SuffixLabel("degrees", true)]
        [Tooltip("How far the camera's field of view widens while it dashes, in degrees, for the speed (OctoCameraEffectHandler): " +
                 "out quickly as it sets off, and back as the dash eases off. 0 for none.")]
        [Range(0f, 20f)] public float dashCameraWiden = 6f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Camera Shake")]
        [Tooltip("The trauma the camera takes as it sets off (OctoCameraEffectHandler): 0.1 a tremor, 0.5 a jolt. 0 for none.")]
        [Range(0f, 1f)] public float dashCameraShake = 0.15f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Wall Shake")]
        [Tooltip("The trauma the camera takes as a wall, a pipe or another robot stops a dash head on. 0 for none.")]
        [Range(0f, 1f)] public float dashWallShake = 0.3f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Dust")]
        [SuffixLabel("× a jump's", true)]
        [Tooltip("The dust off the ground at its feet as it sets off on the ground: the jump's take-off dust (Octo Robot Jump " +
                 "Effects, which also raise the dash sound), this many times as big. None in the air or in water. 0 for none.")]
        [Range(0f, 2f)] public float dashDustSize = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Leg Boosters")]
        [SuffixLabel("× as made", true)]
        [Tooltip("A booster jet out of the back of each heel for as long as the dash lasts (Octo Robot Dash Effects, " +
                 "OctoRobot_DashBooster): a hot flame with a glow at the nozzle, flaring as it sets off, and a streak of " +
                 "burning cubes and embers left behind each leg. Strongest while the dash is at full speed, dying down as it " +
                 "eases off. On the ground and in the air; none in water. This many times as big as made, for a robot of " +
                 "Size 1 (times its Size). 0 for none.")]
        [Range(0f, 2f)] public float dashBoosterSize = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash look", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Ground Sparks")]
        [SuffixLabel("× as made", true)]
        [Tooltip("While a dash slides it along the ground: sparks off the soles of its feet, thrown back and up, and a low " +
                 "streak of dust behind each foot (the booster's At Sole part). None in the air or in water. This many " +
                 "times as big as made, for a robot of Size 1 (times its Size). 0 for none.")]
        [Range(0f, 2f)] public float dashGroundSparksSize = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash hit", "When a dash runs into a red robot or a pogo and knocks it back", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Hit Stop")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the game all but stops for as the dash knocks one back, in seconds of real time, as slow as a " +
                 "punch's hit stop (the scene's Octo Hit Stop, Freeze Speed). A landed punch's is 0.1. Once a frame however " +
                 "many it knocks back. 0 for none.")]
        [Range(0f, 0.3f)] public float dashHitStop = 0.08f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash hit", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Impact")]
        [SuffixLabel("× as made", true)]
        [Tooltip("The burst where it meets the one it knocks back (Octo Robot Dash Effects, OctoRobot_DashImpact): a white-" +
                 "hot flash and a star of orange blades flat across the contact (on real time, so they show through the hit " +
                 "stop), then sparks and dark grit thrown the way it is knocked and a dark puff of air (on game time, so " +
                 "they burst out as the hit stop ends). This many times as big as made, for a robot of Size 1 (times its " +
                 "Size). 0 for none.")]
        [Range(0f, 2f)] public float dashHitImpactSize = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Dash hit", VisibleIf = nameof(ForPlayerRobot))]
        [ShowIf(nameof(dashOn))]
        [LabelText("Flash The Robot Hit")]
        [Tooltip("On: a red robot it knocks back flashes all over as when a punch lands on it, with the strength, length and " +
                 "colour of its own settings (Combat tab, Hit Effects). A pogo has no flash. Off: none.")]
        public bool dashHitFlash = true;

        // ---- NPC ----
        // On five pages of its own, in the order an NPC robot goes through them: Patrol, Noticing, Charge Up, Chase and
        // Attack, each in short sections, below a line on what it does. The fields stay in the order they were added
        // (the assets are not touched); PropertyOrder lays them out page by page. Odin numbers the pages 0, 1, 2... in the
        // order it first meets them and, for page 0 alone, takes its first setting's order in place of 0: Patrol's settings
        // are ordered below 1 so that Patrol stays first. A value marked "× Size" is for the robot as built and grows with
        // its Size.

        [VerticalGroup("Tabs/$RoleTabTitle/Npc Intro", 0.5f, VisibleIf = nameof(ForNpcRobots))]
        [OnInspectorGUI, PropertyOrder(1)]
        private void DrawNpcIntro()
        {
#if UNITY_EDITOR
            // Odin's own info box, as the one at the top of the asset.
            Sirenix.Utilities.Editor.SirenixEditorGUI.InfoMessageBox(NpcFlow);
#endif
        }

        /// <summary>For the Inspector: what an NPC robot does, in order, above the pages that go with each step.</summary>
        private const string NpcFlow =
            "This tab is used by the NPC robots. What one does, a page each:  Patrol  →  notices the player, stares  →  " +
            "charges up and blasts  →  fires its cannon from where it stands, if it has Can Fire on  →  or chases, or " +
            "looks about if it loses sight of them  →  punches, stomps or punches the wall.";

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Patrol", SdfIconType.SignpostSplitFill, order: 1, VisibleIf = nameof(ForNpcRobots))]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Walking its route", "From patrol point to patrol point, until it notices someone", order: 1)]
        [PropertyOrder(0.1f)]
        [Tooltip("Patrol speed, as a fraction of top ground speed. 0.2 is the walk.")]
        [Range(0f, 1f)] public float patrolSpeed = 0.2f;

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Chase", SdfIconType.Speedometer2)]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Chasing", "Going after whoever it noticed, once it has blasted", order: 1)]
        [PropertyOrder(60)]
        [Tooltip("Chase speed, as a fraction of top ground speed. 0.8 is the jog; below 1 so the player can outrun it.")]
        [Range(0f, 1f)] public float chaseSpeed = 0.8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Walking its route")]
        [PropertyOrder(0.2f)]
        [LabelText("Patrol Animation Speed")]
        [SuffixLabel("× on top", true)]
        [Tooltip("How much quicker its walk plays while it patrols, on top of the Walk Animation Speed (Movement tab, on " +
                 "the ground and in water), which already keeps its steps in pace with its speed: 1 leaves it at that, " +
                 "1.2 steps a fifth quicker. Between Patrol Speed and Chase Speed it goes over to the Chase Animation " +
                 "Speed. Keep the Locomotion blend tree's own time scales at 1: these multiply them.")]
        [MinValue(0.05)] public float walkAnimationSpeed = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Chasing")]
        [PropertyOrder(61)]
        [LabelText("Chase Animation Speed")]
        [SuffixLabel("× on top", true)]
        [Tooltip("How much quicker its walk plays while it chases at Chase Speed, on top of the Walk Animation Speed " +
                 "(Movement tab): 1 leaves it at that, 2 steps twice as quick.")]
        [MinValue(0.05)] public float chaseAnimationSpeed = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Walking its route")]
        [PropertyOrder(0.3f)]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it stands at each patrol point before walking on.")]
        [MinValue(0)] public float waypointPause = 1.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Walking its route")]
        [PropertyOrder(0.4f)]
        [SuffixLabel("m", true)]
        [Tooltip("How close it has to get to a patrol point to count as there, in metres.")]
        [MinValue(0.1)] public float waypointReachDistance = 4f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Walking its route")]
        [PropertyOrder(0.45f)]
        [LabelText("Ease Into Points")]
        [SuffixLabel("s", true)]
        [Tooltip("Over how much of its walk it slows into each patrol point, in seconds at the Patrol Speed: 1 starts to " +
                 "slow a second's walk out, so it comes to a stop at the point the way something this heavy would, " +
                 "rather than braking hard on it. It never slows below a quarter of its patrol speed. 0: at full " +
                 "patrol speed right up to the point.")]
        [MinValue(0)] public float arriveEaseTime;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Staying on its ground", "Only where the level's A* graph is baked under it", order: 2)]
        [PropertyOrder(0.5f)]
        [LabelText("Keep To Nav Mesh")]
        [Tooltip("On: an NPC robot standing on the scene's baked A* nav mesh never walks off it. Whatever it is going " +
                 "for, patrolling or chasing, the part of its way that would take its body over the mesh's edge is " +
                 "taken out, so it slides along the edge, or stands at it watching someone who is beyond it. A punch " +
                 "can still throw it off. It also only notices, and only keeps after, someone on that same platform: " +
                 "its detection reaches as far as the platform does, and someone who steps off it is let go after " +
                 "the Lose Time. Where nothing is baked under it, it walks as it does with this off: bake a " +
                 "platform (tag it so the graph takes it in, then scan) to keep the robots on it. Off: it walks " +
                 "wherever it is going, the octopus level's way.")]
        public bool keepToNavMesh;

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Noticing", SdfIconType.EyeFill)]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Seeing the player", "Far off within the cone ahead of it, nearer all round", order: 1)]
        [PropertyOrder(20)]
        [SuffixLabel("m", true)]
        [Tooltip("How close the player has to come to be noticed, in metres, inside the Detect Cone Angle " +
                 "further down. With that at 360 it is this distance all round.")]
        [MinValue(0)] public float detectRange = 60f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Once it has noticed", "It stares, then charges up (Charge Up page)", order: 2)]
        [PropertyOrder(23)]
        [LabelText("Stare Time")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it stands and stares after noticing the player, before it charges up.")]
        [MinValue(0)] public float detectDelay = 1.5f;

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Charge Up", SdfIconType.LightningFill)]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Charging up", "The power surge round it before the blast", order: 1)]
        [PropertyOrder(30)]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it then spends charging up before it lets go in its blast. It plays the red robot's charging " +
                 "loop as the energy is pulled into its reactor, then its cannon ball attack, started 0.33 s before the " +
                 "time runs out (longer in water) so that it rears up, thrusts its head cannon down at the ground and fires " +
                 "as the blast goes off. 0 leaves it out.")]
        [MinValue(0)] public float chargeUpTime = 1.2f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Charging up")]
        [PropertyOrder(31)]
        [LabelText("Effect Size")]
        [Tooltip("Size of the power surge round the robot while it charges up: flame cubes rising round its body, energy " +
                 "pulled into its chest, crackle over its body, stones lifting off the ground; and of the blast at the end. " +
                 "1 as made, 0 none. It already grows with the robot's Size. The blast still throws the octopus back at 0.")]
        [MinValue(0)] public float chargeUpEffectSize = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Charging up")]
        [PropertyOrder(32)]
        [LabelText("Body Heat")]
        [Tooltip("How hot its body glows as it charges up: it builds from nothing to this at the end, flares at the blast " +
                 "and fades. Added on top of the robot's own colours, as the punch flash is. 0 for none.")]
        [MinValue(0)] public float chargeUpGlowStrength = 0.45f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Charging up")]
        [PropertyOrder(33)]
        [LabelText("Body Heat Colour")]
        [ShowIf("@chargeUpGlowStrength > 0")]
        [ColorUsage(false)]
        [Tooltip("The colour its body glows. Not in the value tuner, which only holds numbers.")]
        public Color chargeUpGlowColor = new Color(1f, 0.32f, 0.05f);

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Charging up")]
        [PropertyOrder(34)]
        [LabelText("Danger Circle")]
        [Tooltip("Show the danger circle on the ground round the robot while it charges up: the Red Robot Boss's ring, " +
                 "as wide as the Blast Radius, pulsing faster as the charge builds, with a second ring growing out from " +
                 "the robot to meet it and embers rising along its edge. When the two rings meet it lets go: the circle " +
                 "flashes and rolls out over the ground to the octopus (Ring Speed, Ring Reach). Off: the blast and the " +
                 "ring's push still happen, unseen.")]
        public bool showChargeDangerCircle = true;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Blast", "Throws the octopus back, hardest by the robot's feet", order: 2)]
        [PropertyOrder(39)]
        [LabelText("Chase After Blast")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it stands after the blast before it gives chase, facing its target: the octopus's moment to " +
                 "get away. 0 chases at once. A punch landing on it in that time sends it after the puncher straight away.")]
        [MinValue(0)] public float chaseDelayAfterBlast = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Blast")]
        [PropertyOrder(35)]
        [LabelText("Blast Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("How wide the danger circle is while it charges up, in metres for the robot as built: it grows with " +
                 "the robot's Size. The robot stands about 13.6 m tall as built. When it lets go, the octopus on its own " +
                 "feet inside the circle is thrown back at once; further out, the circle rolls out to it and throws it " +
                 "when it gets there. The throw is hardest at the robot's feet and falls off to the Far Push at this " +
                 "distance.")]
        [MinValue(0)] public float chargeBlastRadius = 15f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Blast")]
        [PropertyOrder(36)]
        [LabelText("Blast Push")]
        [SuffixLabel("m/s", true)]
        [Tooltip("How fast the octopus is thrown away from the robot, level with the ground, right by its feet, in metres " +
                 "per second. It falls off evenly with the distance to the Far Push at the Blast Radius, and stays at that " +
                 "further out. As for the stomp, it brakes hard in the air: 60 throws it about 23 m, 90 about 45 m.")]
        [MinValue(0)] public float chargeBlastSpeed = 140f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Blast")]
        [PropertyOrder(37)]
        [LabelText("Blast Lift")]
        [SuffixLabel("m/s", true)]
        [Tooltip("The upward part of that throw, right by its feet, falling off with the distance in the same way. It is " +
                 "added on top of a hop of the octopus's own.")]
        [MinValue(0)] public float chargeBlastLift = 30f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Blast")]
        [PropertyOrder(38)]
        [LabelText("Far Push")]
        [Range(0f, 1f)]
        [Tooltip("How hard the ring still throws the octopus at the Blast Radius and beyond, as a share of Blast Push and " +
                 "Lift: however far it has rolled, it never just brushes past. 0.4 throws it about 20 m.")]
        public float chargeFarPushShare = 0.4f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Rolling ring", "The danger circle rolls out over the ground to the octopus", order: 3)]
        [PropertyOrder(40)]
        [LabelText("Ring Speed")]
        [SuffixLabel("m/s", true)]
        [Tooltip("When it lets go, the danger circle rolls out over the ground at this speed, in metres per second, to " +
                 "the octopus however far off it is (up to the Ring Reach), and throws it back the moment it reaches it. " +
                 "The octopus runs at about 11 m/s.")]
        [MinValue(1)] public float chargeRingSpeed = 150f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Rolling ring")]
        [PropertyOrder(41)]
        [LabelText("Ring Reach")]
        [SuffixLabel("m", true)]
        [Tooltip("The furthest the ring rolls, in metres from the robot. It rolls a little past the octopus and fades; " +
                 "with nobody to reach, it fades a little past the circle. Past this, nobody is reached.")]
        [MinValue(0)] public float chargeRingReach = 400f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Rolling ring")]
        [PropertyOrder(42)]
        [LabelText("Ring Height")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("How far above or below the ground the robot stands on the ring hits, in metres for the robot as built: " +
                 "it grows with the robot's Size. The octopus further up than this, up a wall or on something tall, is " +
                 "not hit: the ring rolls on under it.")]
        [MinValue(0)] public float chargeRingHeight = 4f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Pipes", "The purple pipes the ring rolls through shake", order: 4)]
        [PropertyOrder(43)]
        [LabelText("Pipe Shake")]
        [SuffixLabel("m", true)]
        [Tooltip("How far the rolling ring shakes each purple pipe it goes through (the hiding pipes), in metres, the " +
                 "moment it reaches the pipe: it jolts away from the robot and a little up, rocks with the end nearest the " +
                 "robot lifting first, swings to and fro and settles. Full inside the circle and as it rolls out, less " +
                 "over the last of its roll as it fades. Only the pipe's look moves: the octopus hiding in it stays put. " +
                 "0 for none. A pipe whose own Shakes is off stays still, as the tunnels into the robot building do.")]
        [MinValue(0)] public float chargeRingPipeShake = 0.6f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Pipes")]
        [PropertyOrder(44)]
        [LabelText("Pipe Shake Time")]
        [SuffixLabel("s", true)]
        [ShowIf("@chargeRingPipeShake > 0")]
        [Tooltip("How long a pipe shakes once the ring has reached it, in seconds: it dies away over this.")]
        [MinValue(0.05)] public float chargeRingPipeShakeTime = 0.8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Pipes")]
        [PropertyOrder(45)]
        [LabelText("Pipe Shake Speed")]
        [SuffixLabel("per s", true)]
        [ShowIf("@chargeRingPipeShake > 0")]
        [Tooltip("How many times a second a shaking pipe swings to and fro. Lower is heavier; higher rattles.")]
        [MinValue(0.5)] public float chargeRingPipeShakeSpeed = 8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Screen", "A jolt when the ring throws the octopus back", order: 5)]
        [PropertyOrder(46)]
        [LabelText("Screen Jolt")]
        [Range(0f, 1f)]
        [Tooltip("How hard the screen jolts when the ring throws the octopus back, as for a stomp: this right by the " +
                 "robot, less further off, as the throw is. 0 for none, 1 for full.")]
        public float chargeBlastScreenStrength = 0.8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Charge Up/Screen")]
        [PropertyOrder(47)]
        [LabelText("Screen Jolt Time")]
        [SuffixLabel("s", true)]
        [ShowIf("@chargeBlastScreenStrength > 0")]
        [Tooltip("How long that jolt lasts, in seconds: it comes on at once and eases off over the rest.")]
        [MinValue(0.05)] public float chargeBlastScreenDuration = 0.6f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Losing the player", "Got far enough off for long enough, or into a zone it will not enter", order: 2)]
        [PropertyOrder(62)]
        [SuffixLabel("m", true)]
        [Tooltip("The player gets away by getting this far off, in metres. Counted as at least the Detect Range and a " +
                 "fifth more, so a step back over the edge of its noticing does not shake it off: set lower than that, it " +
                 "is that which is used. Got this far off while it stares or charges up, it turns suspicious.")]
        [MinValue(0)] public float loseRange = 90f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Losing the player")]
        [PropertyOrder(63)]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds the player has to stay that far off, or in a zone it will not enter, before it gives up.")]
        [MinValue(0)] public float loseTime = 3f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Suspicious", "It lost sight of them: it looks about where it last saw them", order: 3)]
        [PropertyOrder(65)]
        [LabelText("Time")]
        [SuffixLabel("s", true)]
        [Tooltip("For a robot with Need Line Of Sight on: seconds it stays suspicious after someone it had noticed " +
                 "gets out of its sight, into a pipe say. It stands alert, looking about where it last saw them: from " +
                 "there with Go Where Last Seen on, counted from when it gets there, or else from where it stops. " +
                 "Catching sight of them again in that time sends it straight after them; otherwise it goes back to its " +
                 "patrol.")]
        [MinValue(0)] public float suspiciousTime = 5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Suspicious")]
        [PropertyOrder(66)]
        [LabelText("Look Angle")]
        [SuffixLabel("°", true)]
        [Tooltip("While suspicious it stands with its feet planted and looks about the spot it last saw them with its " +
                 "upper body only: this far to each side, in degrees. The waist turns most of the way, like a turret, at " +
                 "most 45°, and the head the rest, at most 30° more; the head comes round first. 0 looks straight at the spot.")]
        [MinValue(0)] public float suspiciousLookAngle = 40f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Suspicious")]
        [PropertyOrder(67)]
        [LabelText("Look Time")]
        [SuffixLabel("s", true)]
        [ShowIf("@suspiciousLookAngle > 0")]
        [Tooltip("Seconds one look to the left, to the right and back takes while suspicious. It pauses a moment at each side.")]
        [MinValue(0.1)] public float suspiciousLookTime = 2.5f;

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Attack", SdfIconType.Hammer)]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Punching robots", "It stops in reach and punches in bursts", order: 1)]
        [PropertyOrder(80)]
        [SuffixLabel("m", true)]
        [Tooltip("How close it gets before it stops and punches, in metres between the two robots' middles. For " +
                 "two robots at size 1: it stretches with this robot's Size, and by as much as a bigger target " +
                 "robot is wider. This is where it stops, not how far its punch reaches: that is the depth of " +
                 "the Box Size on the Combat tab's Punching page (Punch Reach in the value tuner). It never stops further off " +
                 "than the punch lands, so raising this past the punch's reach changes nothing; lower it to " +
                 "have it come in closer before it swings.")]
        [MinValue(0)] public float attackRange = 10f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Punching robots")]
        [PropertyOrder(81)]
        [LabelText("Range Margin")]
        [SuffixLabel("m", true)]
        [Tooltip("How much further than that the player has to back off before it starts chasing again, in " +
                 "metres. It also chases again as soon as the player is out of its punch's reach.")]
        [MinValue(0)] public float attackRangeMargin = 3f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Punching robots")]
        [PropertyOrder(82)]
        [LabelText("Burst Time")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it holds the punch for each time: long enough for the single punch and a few of the looping one.")]
        [MinValue(0)] public float attackBurstTime = 1.2f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Punching robots")]
        [PropertyOrder(83)]
        [LabelText("Rest Time")]
        [SuffixLabel("s", true)]
        [Tooltip("Seconds it rests between bursts, and between two stomps. This is the player's opening.")]
        [MinValue(0)] public float attackRestTime = 0.8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus", "On the octopus on its own feet: it jumps at it and brings a foot down", order: 2)]
        [PropertyOrder(84)]
        [LabelText("Kill Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("The octopus on its own feet is stomped on, not punched: the robot faces it and jumps at it (see " +
                 "Jump Distance), bringing the foot on its side down on it. The octopus is crushed if it is " +
                 "still within this distance of the middle of the foot when the foot comes down, in metres for " +
                 "the robot as built: it grows with the robot's Size. The foot is about 2 m long as built.")]
        [MinValue(0.1)] public float stompKillRadius = 1.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(85)]
        [LabelText("Jump Distance")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("The longest jump it makes to stomp, in metres for the robot as built: it grows with the robot's " +
                 "Size. Once the octopus is close enough in front for a jump this long to bring the foot down on " +
                 "it, the robot stops, faces it and stomps, and is carried over the ground through the stomp's hop " +
                 "so the foot comes down where the octopus was as the foot left the ground. The stomp brings the " +
                 "foot down out at the robot's side, about 4.8 m from its middle as built, so the jump goes that " +
                 "far sideways too. Counted as at least that far plus the kill radius.")]
        [MinValue(0)] public float stompJumpDistance = 10f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(85.5f)]
        [LabelText("Landing Kill Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("Coming down from a jump or a fall, a leap over pipes at the octopus say (Leap Over Pipes, Patrol page), " +
                 "the robot crushes the octopus if it is within this distance of the robot's middle, on the ground the " +
                 "robot came down on, in metres for the robot as built: it grows with the robot's Size. Its feet stand " +
                 "about 3.5 m out from its middle as built, and a stomp crushes within the Kill Radius above of a foot, so " +
                 "5 takes in the ground under both feet and between them, as a stomp would. 0 for none: then only a stomp " +
                 "crushes it.")]
        [MinValue(0)] public float landingKillRadius;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(86)]
        [LabelText("Bounce Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("Further out than the kill radius but within this distance of the middle of the foot when it " +
                 "comes down, the octopus is not crushed but thrown back, away from the foot: one that was " +
                 "getting away, say. In metres for the robot as built: it grows with the robot's Size. Counted as " +
                 "at least the kill radius.")]
        [MinValue(0.1)] public float stompBounceRadius = 5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(87)]
        [LabelText("Bounce Speed")]
        [SuffixLabel("m/s", true)]
        [Tooltip("How fast the octopus is thrown away from the foot, level with the ground, in metres per second. " +
                 "In the air it brakes hard, so this is not how far it goes: 30 throws it about 6 m, 60 about 23 m. " +
                 "For comparison it runs at about 11 m/s.")]
        [MinValue(0)] public float stompBounceSpeed = 60f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(88)]
        [LabelText("Bounce Lift")]
        [SuffixLabel("m/s", true)]
        [Tooltip("The upward part of that throw, in metres per second. The octopus is thrown up with a hop of its " +
                 "own (its jump), and this is added on top of that hop: 0 is just the hop.")]
        [MinValue(0)] public float stompBounceLift = 15f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(89)]
        [LabelText("Show Wave")]
        [Tooltip("Show the shockwave: a ring that spreads over the ground from the foot as it comes down, out to " +
                 "the bounce radius, on every stomp. It shows how far a stomp throws the octopus. Dust is thrown " +
                 "up at the foot whether this is on or off.")]
        public bool showStompWave = true;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(90)]
        [LabelText("Screen Jolt")]
        [Range(0f, 1f)]
        [Tooltip("How hard the screen jolts when a stomp throws the octopus back: the picture bulges in, its " +
                 "colours split at the edges and the corners darken, then it all eases off. 0 for none, 1 for full.")]
        public float stompScreenEffectStrength = 0.7f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(91)]
        [LabelText("Screen Jolt Time")]
        [SuffixLabel("s", true)]
        [ShowIf("@stompScreenEffectStrength > 0")]
        [Tooltip("How long that jolt lasts, in seconds: it comes on at once and eases off over the rest.")]
        [MinValue(0.05)] public float stompScreenEffectDuration = 0.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Wall punch", "On the octopus clinging to a wall: it punches the wall", order: 3)]
        [PropertyOrder(92)]
        [LabelText("Punch Above")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("The octopus clinging to a wall lower than this, above the robot's feet, is stomped on, as on the " +
                 "ground. Higher up it is punched: the robot walks up to the wall in front of it and punches the wall " +
                 "(Kill Radius, below). In metres for the robot as built: it grows with the robot's Size. 5 is the " +
                 "stomp's Bounce Radius as built, so up to there a stomp still reaches it.")]
        [MinValue(0)] public float wallPunchMinHeight = 5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Wall punch")]
        [PropertyOrder(93)]
        [LabelText("Kill Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("When it punches the wall, the octopus is crushed if it is within this distance of where the fist " +
                 "meets the wall, which is at the height of the robot's hand. Anywhere else up or down that wall the " +
                 "blow shakes it off, and it drops to the ground (Shake Off Speed and Lift, below). The punch lands on " +
                 "the frame the drawn fist reaches the wall. In metres for the robot as built: it grows with the " +
                 "robot's Size. The fist is about 1 m across as built.")]
        [MinValue(0.1)] public float wallPunchKillRadius = 2f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Wall punch")]
        [PropertyOrder(94)]
        [LabelText("Shake Off Speed")]
        [SuffixLabel("m/s", true)]
        [Tooltip("How fast the octopus is thrown out from the wall when a punch shakes it off, in metres per " +
                 "second. It cannot take hold of a wall again until it is down on the ground. In the air it brakes " +
                 "hard, as after a stomp: 30 throws it about 6 m out. For comparison it runs at about 11 m/s.")]
        [MinValue(0)] public float wallShakeOffSpeed = 30f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Wall punch")]
        [PropertyOrder(95)]
        [LabelText("Shake Off Lift")]
        [SuffixLabel("m/s", true)]
        [Tooltip("The upward part of that throw, in metres per second: a little bounce before it drops. 0 lets it " +
                 "drop straight away.")]
        [MinValue(0)] public float wallShakeOffLift = 5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Seeing the player")]
        [PropertyOrder(21)]
        [SuffixLabel("°", true)]
        [Tooltip("How wide it looks, in degrees, centred on the way it is facing. Inside this angle it notices " +
                 "the player out to the Detect Range; outside it, only within the Near Detect Range below. 360 " +
                 "is all round, which is how the robots were built: the near range then does nothing.")]
        [Range(0f, 360f)] public float detectConeAngle = 360f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Seeing the player")]
        [PropertyOrder(22)]
        [SuffixLabel("m", true)]
        [ShowIf("@detectConeAngle < 360")]
        [Tooltip("How close the player has to come to be noticed from outside that angle, behind it or to its " +
                 "side, in metres. Never further than the Detect Range. Shown only with a Detect Cone Angle below 360.")]
        [MinValue(0)] public float nearDetectRange = 20f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Seeing the player")]
        [PropertyOrder(22.5f)]
        [LabelText("Safe Round Its Start")]
        [SuffixLabel("m", true)]
        [Tooltip("How far round the place the player began the level it is left alone on its own feet, in metres across " +
                 "the ground: the octopus's starting area, where it comes back after dying. In there it is not noticed, " +
                 "one it is after is given up on as in a zone it will not enter (Lose Time, Chase page), and it neither " +
                 "walks nor leaps in. Not for someone driving a robot. 0: no such area.")]
        [MinValue(0)] public float startSafeRadius;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Detection cone visual", "For tuning. The value tuner switches it too", order: 3)]
        [PropertyOrder(25)]
        [Tooltip("Draw each NPC robot's detection area on the ground, the way the red crabs' vision cone is " +
                 "drawn and with the same colours: the Detect Range inside the cone angle and the Near Detect " +
                 "Range round the rest, and once it has noticed someone the Lose Range all round, in the alert " +
                 "colour. Purely visual: what it notices is the same with this on or off.")]
        public bool showDetectionCone;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Crowd", "With other NPC robots after the same target", order: 4)]
        [PropertyOrder(68)]
        [LabelText("Crowd Spacing")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("How far apart NPC robots keep, middle to middle, in metres for robots as built (times their Size). " +
                 "One that comes nearer than this to another robot is steered away from it, the harder the nearer, " +
                 "so they do not follow one another in and end up in the same spot. About the width of a robot with " +
                 "its arms at its sides, so two side by side do not go into each other. Their bodies block each other " +
                 "whatever this is. 0 for no steering apart.")]
        [MinValue(0)] public float crowdSpacing = 22f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Crowd")]
        [PropertyOrder(69)]
        [LabelText("Surround Target")]
        [Tooltip("On: NPC robots after the same target share it out. Each goes to its own place on a ring round it at " +
                 "its attack range, Crowd Spacing apart, in the order they stand round it, so they close in from " +
                 "several sides. As many as fit on that ring go in and attack; the others wait on a ring further out " +
                 "and step in when a place comes free. Off: each runs straight at the target.")]
        public bool surroundTarget = true;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Finding the way", "Round pipes, tunnels and walls, on the level's A* graph", order: 3)]
        [PropertyOrder(0.6f)]
        [LabelText("Find A Way Round")]
        [Tooltip("On: wherever it is going (its next patrol point, after the player, or to where it last saw them) it " +
                 "walks round whatever stands in between, a line of pipes, a tunnel, a wall, by the way the level's A* graph " +
                 "for these robots finds. Where it cannot get to at all (inside a pipe, past pipes too close together for " +
                 "it, on another platform) it goes as near as it can and stands there. It faces the way it walks while it " +
                 "goes round, and the player again once nothing stands between them. Needs the Way Round Graph, below. " +
                 "Off: it goes straight at things, and leans to one side for a moment when it gets stuck on one.")]
        public bool findWayRound;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Finding the way")]
        [PropertyOrder(0.7f)]
        [LabelText("Way Round Graph")]
        [ShowIf(nameof(findWayRound))]
        [Tooltip("The level's A* graph for these robots, saved in a file: an A* Recast graph baked for a robot this " +
                 "size, as wide as its drawn body is with Keep Body Out Of Walls on (Movement tab), so that it fits " +
                 "wherever its way takes it. Made by Tools > Octopus Robot > Bake Way Round Graph, with the level open: bake " +
                 "it again after the level's walls, pipes or floors move, or the Size or the body changes (the Console " +
                 "says so if the Size no longer fits it). It is loaded into the level's own A* object, or a new one, as a " +
                 "graph of its own.")]
        public TextAsset wayRoundGraph;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Suspicious")]
        [PropertyOrder(64.9f)]
        [LabelText("Go Where Last Seen")]
        [Tooltip("On: it first goes to where it last saw them, round whatever is in the way with Find A Way Round (Patrol " +
                 "page), and only then stops, turns alert and looks about for the Time below. Seeing them again on its " +
                 "way sends it straight after them. It looks about from wherever it has got to once it has stood held up for " +
                 "3 s, or been on its way for 30 s. Off: it stops where it is.")]
        public bool goWhereLastSeen;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Finding the way")]
        [PropertyOrder(0.8f)]
        [LabelText("Leap Over Pipes")]
        [ShowIf(nameof(findWayRound))]
        [Tooltip("On: where there is no way round to where it is going, the player or where it last saw them, past a line of " +
                 "pipes too close together for it, it leaps over (the Leap page has how): at the end of its way it stops, " +
                 "turns to where it will come down, crouches and leaps, in one arc, onto the ground nearest them on the " +
                 "far side. And from its attack: held off the pipes with the player out of a stomp's reach on the far " +
                 "side, it leaps at them, and coming down on them crushes them (Landing Kill Radius, Attack page). Never " +
                 "over a wall, and only where there is ground across to come down on, clear of other robots. A leap that " +
                 "does not get it across makes it wait a little longer before the next. Needs the robot's Octo Robot " +
                 "Leap component. Back on patrol on the far side of the pipes from its route, however it got there (a leap, a " +
                 "stomp's hop, a knockback), it walks to the best place to leap back over (where it came over, if that " +
                 "is good) and leaps home; and having come back to its own side by another way than it left, it goes " +
                 "back the way it came when walking round would be much longer. It waits for a robot standing where it " +
                 "would leap. Off: it stands as near as it gets.")]
        public bool leapOverPipes = true;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Passing other robots", "Seeing other robots coming and getting past them", order: 4)]
        [PropertyOrder(0.9f)]
        [LabelText("Pass Other Robots")]
        [Tooltip("On: on patrol, and on its way to where it last saw someone, it looks ahead for other robots it would walk " +
                 "into, a few seconds' walk out, and steers to get past them: round one standing in its way, and to its " +
                 "right of one coming the other way, as the other does, slowing down if it has to, never swinging so far " +
                 "off its way that it would stop to turn on the spot. Two that still cannot get past each other (a tight " +
                 "place, one standing on the other's way) sort it out by right of way: one going to where it last saw " +
                 "someone goes before one on patrol, and one stood still at a patrol point gives way to one walking; one " +
                 "chasing or fighting is not held up by either. The one with less right of way steps aside, off the " +
                 "other's way, waits for it to go by and then goes on; one that will not move it walks round, however far " +
                 "round. After someone and fighting it keeps to the Crowd Spacing push and its place round its target " +
                 "(Chase page), as with this off. Off: only that push everywhere, which stops two coming at each other " +
                 "face to face.")]
        public bool passOtherRobots;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Passing other robots")]
        [PropertyOrder(0.91f)]
        [LabelText("Look Ahead")]
        [SuffixLabel("s", true)]
        [ShowIf(nameof(passOtherRobots))]
        [Tooltip("How far ahead it looks for robots it would walk into, in seconds at the speeds the two are going: more " +
                 "starts getting out of each other's way sooner and more gently.")]
        [MinValue(0.5)] public float passLookAhead = 3f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Passing other robots")]
        [PropertyOrder(0.92f)]
        [LabelText("Passing Gap")]
        [SuffixLabel("× Crowd Spacing", true)]
        [ShowIf(nameof(passOtherRobots))]
        [Tooltip("How near it lets another robot come as the two pass, middle to middle, as a share of the room the two " +
                 "keep apart (their Crowd Spacing, Chase page): where there is room it passes further off than this, out " +
                 "to the whole of it. Never nearer than their drawn bodies' widths.")]
        [Range(0.5f, 1f)] public float passingGap = 0.85f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Patrol/Passing other robots")]
        [PropertyOrder(0.93f)]
        [LabelText("Make Way After")]
        [SuffixLabel("s", true)]
        [ShowIf(nameof(passOtherRobots))]
        [Tooltip("How long two robots may be held up by each other, getting no nearer where they are going, before the " +
                 "one with less right of way steps aside for the other (or, against one that will not move, it walks " +
                 "round it, however far round).")]
        [MinValue(0.2)] public float makeWayAfter = 1.5f;

        // ---- The leap over pipes (OctoRobotLeap), a page of its own between Chase and Attack ----

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Leap", SdfIconType.ArrowUpRightCircleFill)]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Taking off", "Over a line of pipes (Leap Over Pipes, Patrol page): it crouches, then leaps", order: 1)]
        [PropertyOrder(70)]
        [LabelText("Wind-Up Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it crouches before it leaps, in seconds: it stops, turns to where it will come down, sinks " +
                 "onto its legs and then springs. This is the player's warning. The spring itself is the last tenth " +
                 "of a second of it, as animated. Longer in water, with the robot's pace.")]
        [MinValue(0.15)] public float leapWindUpTime = 0.6f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Taking off")]
        [PropertyOrder(71)]
        [LabelText("Longest Leap")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("The furthest it leaps, from where it takes off to where it comes down, in metres for the robot as " +
                 "built: it grows with the robot's Size. It comes down on the ground nearest the player on the far " +
                 "side of the pipes, on them if they stand in the open within this reach, and never nearer the pipes " +
                 "than its body is wide. With nowhere to come down within reach it does not leap.")]
        [MinValue(1)] public float leapMaxDistance = 28f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/In the air", "How high and how long, for its longest leap; a shorter one is lower and quicker", order: 2)]
        [PropertyOrder(72)]
        [LabelText("Height")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("How high the leap carries it at its top, for its longest leap, in metres for the robot as built: it " +
                 "grows with the robot's Size. A shorter leap goes lower, down to two thirds of this. Its legs are " +
                 "drawn up under it as well, as animated, so its feet clear a good deal more.")]
        [MinValue(0.5)] public float leapHeight = 4f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/In the air")]
        [PropertyOrder(73)]
        [LabelText("Time In The Air")]
        [SuffixLabel("s", true)]
        [Tooltip("How long its longest leap takes from the ground to the ground, in seconds: a shorter leap takes less, " +
                 "down to two thirds of this. Longer hangs in the air, which reads as bigger and heavier; shorter " +
                 "snaps across. Longer in water, with the robot's pace.")]
        [MinValue(0.3)] public float leapAirTime = 1.25f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down", "A heavy landing: it skids, sinks onto its legs and gets back up", order: 3)]
        [PropertyOrder(74)]
        [LabelText("Recover Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to get back up out of its landing before it walks, turns or stomps again, in " +
                 "seconds: sunk onto its legs first, then rising. This is the player's opening after a leap. Longer " +
                 "in water, with the robot's pace.")]
        [MinValue(0.1)] public float leapRecoverTime = 0.75f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [PropertyOrder(75)]
        [LabelText("Landing Skid")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("How far it slides on along the ground as it lands before its weight stops it, in metres for the robot " +
                 "as built: it grows with the robot's Size. 0 stops it dead where it comes down.")]
        [MinValue(0)] public float leapLandingSkid = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [PropertyOrder(76)]
        [LabelText("Bounce Radius")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("The octopus on its own feet within this distance of where the robot comes down, and not crushed " +
                 "(Landing Kill Radius, Attack page), is thrown back away from it, as by a stomp (Bounce Speed and " +
                 "Bounce Lift, Attack page), in metres for the robot as built: it grows with the robot's Size. The " +
                 "landing's shockwave ring spreads this far. Counted as at least the Landing Kill Radius.")]
        [MinValue(0)] public float leapBounceRadius = 10f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [PropertyOrder(77)]
        [LabelText("Impact Size")]
        [Tooltip("Size of the dust thrown up under its feet as it takes off and as it lands, and of the landing's " +
                 "shockwave ring: 1 as made. 0 for none.")]
        [MinValue(0)] public float leapImpactSize = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [PropertyOrder(78)]
        [LabelText("Screen Jolt")]
        [Range(0f, 1f)]
        [Tooltip("How hard the screen jolts for the player on foot as the robot lands right beside them, as a stomp's " +
                 "jolt does (Attack page): it fades with how far off the landing is, to nothing at Jolt Felt Within. " +
                 "Driving a robot, the camera bounces instead, as when a robot is destroyed, at this share. 0 for none, " +
                 "1 for full.")]
        public float leapScreenEffectStrength = 0.8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [PropertyOrder(78.5f)]
        [LabelText("Jolt Felt Within")]
        [SuffixLabel("m", true)]
        [ShowIf("@leapScreenEffectStrength > 0")]
        [Tooltip("How far from a landing the player on foot still feels it on the screen, in metres.")]
        [MinValue(1)] public float leapScreenEffectRange = 350f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [PropertyOrder(78.7f)]
        [LabelText("Landing Heard Within")]
        [SuffixLabel("m", true)]
        [Tooltip("The landing's sound (Landing Sound, on the robot's Octo Robot Leap component) plays when the player's " +
                 "camera is within this distance of where the robot comes down, in metres. The sound is not placed in the " +
                 "level, so it is as loud wherever in that distance the landing is; further off it is not played at all, " +
                 "and a robot leaping home on the far side of the level is not heard as if it were beside you. 0: never.")]
        [MinValue(0)] public float leapSoundRange = 600f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Taking off")]
        [PropertyOrder(71.5f)]
        [LabelText("Landing Marker")]
        [Tooltip("On: from the moment it crouches until it lands, a red ring on the ground shows where it will come " +
                 "down and how far its landing crushes (Landing Kill Radius, Attack page), closing in as the landing " +
                 "comes: the warning to get out from under it, or into a pipe. Off: no ring.")]
        public bool showLeapMarker = true;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Down off a ledge", "Down to the ground below on its way to the player (Find A Way Round, Patrol page)", order: 4)]
        [PropertyOrder(79.2f)]
        [LabelText("Leap Down Ledges")]
        [Tooltip("On: after someone (set on them by an encounter, chasing, fighting, or going to where it last saw them) who " +
                 "is below it, with no way down to them on foot, it walks to the edge of what it stands on (a block, a " +
                 "ledge, a road above) and leaps down, in one arc, onto the ground below nearest them, as the leap over " +
                 "pipes does (crouch, marker, heavy landing). Only onto ground of the Way Round Graph within its Longest " +
                 "Leap that is really there, clear of walls on the way and of other robots: over nothing, or a drop " +
                 "with no ground under it, it stays where it is. A fall out of the level is measured from where it comes " +
                 "down, however far below its start that is (Fall Kill Depth). On patrol it never leaps down: a robot " +
                 "placed up high stays there until it goes after someone. Off: it stands at the edge. For every robot " +
                 "on these settings whose brain's own Leap Down Ledges is left at As Settings; Never or Always there " +
                 "goes for that robot alone.")]
        public bool leapDownLedges = true;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Down off a ledge")]
        [PropertyOrder(79.4f)]
        [LabelText("Or When Walking Down Is")]
        [SuffixLabel("x longer", true)]
        [ShowIf(nameof(leapDownLedges))]
        [Tooltip("With a way down on foot too (a ramp, a road round), it leaps down anyway when walking it is this many " +
                 "times longer than the straight line to them, and there is ground to come down on within its leap. " +
                 "0: only where there is no way down on foot at all.")]
        [MinValue(0)] public float leapDownWhenWayLonger = 2f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Attack/Stomping the octopus")]
        [PropertyOrder(85.3f)]
        [LabelText("Hop Height")]
        [SuffixLabel("m × Size", true)]
        [Tooltip("How high the hop of a stomp lifts the robot off the ground at its middle, for its longest jump (Jump " +
                 "Distance), in metres for the robot as built: it grows with the robot's Size. It springs off its " +
                 "standing leg, sails over the ground with its stomping foot raised and comes down on it; a shorter " +
                 "hop is lower. 0: it is carried over the ground without leaving it.")]
        [MinValue(0)] public float stompHopHeight = 2f;

        // ---- The cannon (OctoRobotCannon), a page of its own between Charge Up and Chase ----
        // Whether a robot fires stays on the robot (its Octo Robot Cannon's Can Fire); how it fires is here, the same for
        // every robot on these settings.

        [TabGroup("Tabs/$RoleTabTitle/Npc", "Cannon", SdfIconType.Bullseye)]
        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Firing", "Only robots with Can Fire on (Octo Robot Cannon, on the robot): they stand and fire, and never chase", order: 1)]
        [PropertyOrder(50)]
        [LabelText("Rest Between Shots")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it stands after each shot before the next, while the player is still in range. Each shot after " +
                 "the first is its cannon ball attack alone (about half a second to fire): it charges up only once, on " +
                 "noticing them. In place of Chase After Blast (Charge Up page), for a robot that fires.")]
        [MinValue(0)] public float cannonRestBetweenShots = 3f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Each shot", "One ball, or a fan of them", order: 2)]
        [PropertyOrder(51)]
        [LabelText("Ball")]
        [AssetsOnly]
        [Required("No ball: no robot on these settings fires, whatever its Can Fire.")]
        [Tooltip("OctoRobot_CannonBall: the Red Robot Boss's rolling ball, made for the robots. With none, no robot on these " +
                 "settings fires.")]
        public OctoRobotCannonBall cannonBall;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Each shot")]
        [PropertyOrder(52)]
        [LabelText("Balls Per Shot")]
        [Tooltip("1: one ball, straight at the player. More: fanned out round that line (the boss fires 5).")]
        [MinValue(1)] public int cannonBallsPerShot = 1;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Each shot")]
        [PropertyOrder(53)]
        [LabelText("Spread")]
        [SuffixLabel("deg", true)]
        [ShowIf("@cannonBallsPerShot > 1")]
        [Tooltip("Degrees between balls of one shot, fanned evenly round the line to the player (the boss's: 17).")]
        [Range(0f, 60f)] public float cannonSpread = 17f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/The ball", "Its size, and its arc out of the cannon to the ground", order: 3)]
        [PropertyOrder(54)]
        [LabelText("Ball Size")]
        [SuffixLabel("x its height", true)]
        [Tooltip("How big across the ball is, as a share of the robot's height. At 0.35 it was hard to see rolling at the " +
                 "player, low on the ground behind the player's own robot.")]
        [Range(0.05f, 1f)] public float cannonBallSize = 0.55f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/The ball")]
        [PropertyOrder(55)]
        [LabelText("Comes Down At")]
        [SuffixLabel("x its height", true)]
        [Tooltip("How far in front of the robot the ball comes down from its arc, as a share of the robot's height. Nearer " +
                 "than this to the player, it comes down at the player.")]
        [MinValue(0)] public float cannonLandAhead = 0.8f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/The ball")]
        [PropertyOrder(56)]
        [LabelText("Arc Height")]
        [SuffixLabel("x its height", true)]
        [Tooltip("How much higher the arc goes in the middle than a straight line from the cannon down to where it lands, " +
                 "as a share of the robot's height.")]
        [MinValue(0)] public float cannonArcHeight = 0.2f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/The ball")]
        [PropertyOrder(57)]
        [LabelText("Flight Time")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the arc out of the cannon takes.")]
        [MinValue(0.05)] public float cannonFlightTime = 0.35f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Rolling at the player", "Along the ground until it hits something, or bursts", order: 4)]
        [PropertyOrder(58)]
        [LabelText("Roll Speed")]
        [SuffixLabel("x its top speed", true)]
        [Tooltip("How fast the ball rolls along the ground, as a share of the robot's top speed on the ground. Above the " +
                 "player robot's, it has to be dodged or hit, not outrun. At 2.5 (about 300 m/s) it was on screen for half " +
                 "a second, too fast to see.")]
        [MinValue(0.1)] public float cannonRollSpeed = 1.5f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Rolling at the player")]
        [PropertyOrder(58.2f)]
        [LabelText("Rolls Past")]
        [SuffixLabel("x its height", true)]
        [Tooltip("How far it rolls on past where the player was when it fired, as a share of the robot's height, before it " +
                 "bursts (if it has not hit anything first).")]
        [MinValue(0)] public float cannonRollPast = 2f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Rolling at the player")]
        [PropertyOrder(58.4f)]
        [LabelText("Knockback")]
        [SuffixLabel("x a punch's", true)]
        [Tooltip("How far a ball reaching the player's robot shoves it, as a share of a punch's shove. It is one hit on it.")]
        [MinValue(0)] public float cannonKnockback = 1f;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Where the ball comes out", "The reactor on its head", order: 5)]
        [PropertyOrder(59)]
        [LabelText("Bone")]
        [Tooltip("The bone the robot's reactor moves with: the glowing red eye in the ring on its head.")]
        public HumanBodyBones cannonMuzzleBone = HumanBodyBones.Head;

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Cannon/Where the ball comes out")]
        [PropertyOrder(59.2f)]
        [LabelText("Point")]
        [Tooltip("The front of the reactor in that bone's own space (as on the charge-up). The ball leaves from here.")]
        public Vector3 cannonMuzzlePoint = new Vector3(-0.012f, 0.0477f, 0.4961f);

        // ---- NPC read-outs, worked out from the values above for display ----

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Leap/Coming down")]
        [ShowInInspector, DisplayAsString(false), LabelText("In All"), PropertyOrder(79)]
        [PropertyTooltip("Worked out from the times on this page: its longest leap from the crouch to walking on. Not stored.")]
        private string LeapTimelineReadout =>
            "crouches " + Seconds(leapWindUpTime) + ", up to " + Seconds(leapAirTime) + " in the air, back on its feet " +
            Seconds(leapRecoverTime) + " after landing: " + Seconds(leapWindUpTime + leapAirTime + leapRecoverTime) + " in all";

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Noticing/Once it has noticed")]
        [ShowInInspector, DisplayAsString, LabelText("Then"), PropertyOrder(24)]
        [PropertyTooltip("Worked out from the Stare Time, and the Charge Up Time and Chase After Blast (Charge Up page): " +
                         "when it blasts and when it gives chase, counted from the moment it notices someone. Not stored.")]
        private string NoticedTimelineReadout => chargeUpTime > 0f
            ? "blasts " + Seconds(detectDelay + chargeUpTime) + " after noticing, chases at " +
              Seconds(detectDelay + chargeUpTime + chaseDelayAfterBlast)
            : "chases " + Seconds(detectDelay) + " after noticing, with no charge-up";

        [TitleGroup("Tabs/$RoleTabTitle/Npc/Chase/Losing the player")]
        [ShowInInspector, DisplayAsString, LabelText("Gives Up Past"), PropertyOrder(64)]
        [PropertyTooltip("Worked out from the Lose Range and the Detect Range (Noticing page): how far off the player has " +
                         "to get to be lost, at least the Detect Range and a fifth. Not stored.")]
        private string LoseRangeReadout => detectRange * 1.2f > loseRange
            ? (detectRange * 1.2f).ToString("0.#", CultureInfo.InvariantCulture) + " m (the Detect Range and a fifth)"
            : loseRange.ToString("0.#", CultureInfo.InvariantCulture) + " m";

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>For the Inspector: whether these are the player's robot's settings, which have the Pilot values.</summary>
        private bool ForPlayerRobot => settingsFor == RobotTeam.Player;

        /// <summary>For the Inspector: whether these are the NPC robots' settings, which have the NPC values.</summary>
        private bool ForNpcRobots => settingsFor == RobotTeam.Npc;

        /// <summary>For the Inspector: the last tab's name.</summary>
        private string RoleTabTitle => ForNpcRobots ? "NPC" : "Pilot";

        /// <summary>For the Inspector: the last tab's colour, the one each of the two had when they were tabs of their own.</summary>
        private Color RoleTabColour => ForNpcRobots ? new Color(0.824f, 0.659f, 1f) : new Color(0.475f, 0.753f, 1f);

        /// <summary>For the Inspector: the unit after Count Resets After, saying what 0 means there.</summary>
        private string HitResetSuffix => hitResetTime > 0f ? "s" : "s: never resets";

        #endregion

        #region [ ===== Menu Items ===== ]

        [ContextMenu("Settings For/The Player's Robot")]
        private void MarkForPlayerRobot()
        {
            MarkFor(RobotTeam.Player);
        }

        [ContextMenu("Settings For/The NPC Robots")]
        private void MarkForNpcRobots()
        {
            MarkFor(RobotTeam.Npc);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void MarkFor(RobotTeam __team)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(this, "Settings For");
#endif
            settingsFor = __team;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        /// <summary>A number of seconds as the read-outs show it.</summary>
        private static string Seconds(float __seconds)
        {
            return __seconds.ToString("0.##", CultureInfo.InvariantCulture) + " s";
        }

        /// <summary>
        /// How far a dash takes the robot at a top speed of <paramref name="__topSpeed"/>, in metres: at Speed for its first
        /// part (<see cref="OctoRobotMotor.DashHoldShare"/>), then eased down to Speed After over the rest, which averages half way.
        /// </summary>
        private float DashDistanceAt(float __topSpeed)
        {
            float __hold = OctoRobotMotor.DashHoldShare;
            return dashTime * __topSpeed * (__hold * dashSpeed + (1f - __hold) * 0.5f * (dashSpeed + dashSpeedAfter));
        }

        #endregion
    }

    /// <summary>One walk, jog or run clip, and how fast the ground goes by under its feet on the robot as built.</summary>
    [System.Serializable]
    public struct OctoRobotStride
    {
        #region [ ===== Fields ===== ]

        [HorizontalGroup(0.62f), HideLabel]
        public AnimationClip clip;

        [HorizontalGroup, HideLabel, SuffixLabel("m/s as built", true)]
        public float groundSpeed;

        #endregion
    }
}
