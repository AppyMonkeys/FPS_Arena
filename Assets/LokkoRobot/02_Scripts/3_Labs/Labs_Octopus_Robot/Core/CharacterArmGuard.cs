using System.Collections.Generic;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Keeps a character's arms out of walls, pipes and the rest of the level's solid geometry, as a real arm would keep
    /// out of them: after everything that poses the character has run for the frame, each arm is looked at against the
    /// level. An arm at ease (walking, standing, turning) beside a wall or in a doorway is tucked in at the shoulder, the
    /// whole arm as one; a punch thrown at a wall stops on its face; an arm flung back into one as the character reels lies
    /// against it. Where the character goes is not changed: only how its arms are drawn.
    /// <para>
    /// Tucked in: the whole arm is turned at the shoulder, its elbow, forearm and hand as the animation has them, as far as
    /// it takes for the arm to be clear of the wall where it is now, at both ends of the swing it has been making and
    /// where the body is taking it, so it never swings or walks into the wall in the first place. It goes in quickly and
    /// comes back out over the time to let go once it has room, never at a jump, and the tuck is kept in the body's own
    /// space, so it turns with the body. Its hand stays on its forearm as animated. Before this, an arm at ease was bent
    /// like a punch: its wrist was brought in from the wall and held there, and the elbow bent to reach it. Held in as far
    /// as the swing had ever needed, and held ahead of the body, the hand was carried 25 m and more in and across in front
    /// of the body or behind it, the forearm turned 20 to 70 degrees and the fist with it; at a door the hold went from
    /// one face of the jamb to the next and the arm jumped. A tucked arm is never bent at the elbow: one pressed so close
    /// to a wall that it would need more than <see cref="MostTuck"/>, or would have to go into the body, brushes the wall.
    /// </para>
    /// <para>
    /// Bent out of the wall (a punch, a reeling arm, or an arm with no time to let go over): the arm is followed out from inside
    /// the body, from a point on the character's own vertical axis level with the
    /// shoulder, through the shoulder and the elbow to the middle of the hand. The first solid face that line crosses is
    /// what the arm has to stay on the near side of, so a fist that has gone straight through a thin wall or the side of a
    /// pipe in one frame is still brought back to the face it went in through. Whatever the hand still overlaps there (a
    /// corner, the curve of a pipe) moves it out the shortest way. Then the upper arm and the forearm turn to put the hand
    /// there (two-bone IK), the hand keeping its turn as animated and the elbow bending the way it was animated, unless
    /// that leaves the elbow in the wall, when it is swung out of it. Asked to (see <see cref="Solve"/>), the elbow bends
    /// only about its own axis, as a real one does, and the rest of the turn is the shoulder's.
    /// </para>
    /// <para>
    /// The arms are boxes in their bones' spaces, one each round what is drawn on the upper arm, the forearm and the hand,
    /// fingers and all: for the robots, their punch shapes (Tools > Octopus Robot > Measure Punch Shapes). Nothing that
    /// is part of a robot bends an arm: punches between robots land by their drawn bodies (see OctoRobotCombat). Not tied
    /// to the robots otherwise: any humanoid with such boxes can carry one, or with none measured, boxes as thick as it
    /// says along its bones.
    /// </para>
    /// <para>
    /// What is on <see cref="OctoRobot.DrawnBodyLayer"/> bends an arm only if it is the box round the drawn body of a robot
    /// that is not one of these (see CoopAdapter.CoopRobotFighter), which is otherwise not there for the level at all.
    /// </para>
    /// <para>
    /// Nor does anything under an <see cref="OctoRobotSoftScenery"/>, such as seaweed: an arm swings through it as
    /// animated, and a punch into it does not stop on it.
    /// </para>
    /// <para>
    /// Nor does anything low, when the character says from how high up its arms bend (see <see cref="Solve"/>): the floor
    /// it walks on, a kerb, a pipe lying on the ground, a block no higher than its knees. Those are for its legs. A hand
    /// swinging down past them was lifted clear on every stride, which bent the arm 50 to 80 degrees and back for nothing:
    /// what stands wholly lower is left out, and of what stands higher only the part above that height counts.
    /// </para>
    /// <para>
    /// A fist thrown at a wall keeps its turn and lands flat; the hand of an arm at ease turns with its forearm. From the
    /// one to the other a hand goes over a moment (<see cref="HandTurnTime"/>), not at once.
    /// </para>
    /// <para>
    /// A slope the character can walk up is no wall to tuck in from, however steep (see <see cref="Solve"/>): a hand that
    /// dips into it on its forward swing is only brought out of it, that frame.
    /// </para>
    /// </summary>
    public sealed class CharacterArmGuard
    {
        #region [ ===== Types ===== ]

        /// <summary>What one arm was up against this frame.</summary>
        public struct Contact
        {
            /// <summary>Whether the arm was bent away from something solid this frame.</summary>
            public bool held;

            /// <summary>Where the hand is against it: the point of the hand's box nearest to it.</summary>
            public Vector3 point;

            /// <summary>The way out of what the hand is against, of length 1.</summary>
            public Vector3 normal;

            /// <summary>How far the hand was brought back out of it this frame, in metres. 0 for an arm held by its elbow alone.</summary>
            public float moved;
        }

        /// <summary>
        /// The room a character's arms at ease need beside it (see <see cref="Room"/>): for each arm, the step the character
        /// would have to take, level with the ground, for whatever is beside that arm to be clear of it as animated, over the
        /// whole of its swing, the gap to spare: out from the wall, as far as it takes, in metres. Zero for an arm with
        /// room, and for anything only ahead of or behind an arm, which a step aside would not clear (<see cref="RoomSideShare"/>).
        /// </summary>
        public struct ArmRoom
        {
            /// <summary>The step its left arm needs, in metres, level with the ground; zero for none.</summary>
            public Vector3 forLeftArm;

            /// <summary>The step its right arm needs.</summary>
            public Vector3 forRightArm;

            /// <summary>Whether either arm wants room.</summary>
            public bool Any => forLeftArm != Vector3.zero || forRightArm != Vector3.zero;
        }

        /// <summary>A box in a bone's space: its middle and half its size, before the bone's scale.</summary>
        private struct BoneBox
        {
            public Vector3 centre;
            public Vector3 half;
            public bool valid;
        }

        /// <summary>
        /// One arm: its three bones, the box round what is drawn on each, and what it was up against. The elbow is the half of
        /// the upper arm's box and the half of the forearm's box on either side of it: the shoulder end of the one and the
        /// wrist end of the other do not move as the elbow swings.
        /// </summary>
        private sealed class Arm
        {
            public HumanBodyBones handBone;
            public Transform upper;
            public Transform lower;
            public Transform hand;
            public BoneBox upperBox;
            public BoneBox lowerBox;
            public BoneBox handBox;
            public BoneBox upperElbow;
            public BoneBox lowerElbow;

            // As the last bend left the bones: an arm still turned exactly so has not been posed again since.
            public bool bent;
            public Quaternion bentUpper;
            public Quaternion bentLower;
            public Quaternion bentHand;

            // Tucked in at the shoulder (see Tuck): the turn, in the body's own space, as an axis times degrees (zero for an
            // arm as animated); and where the character's feet were when it was last looked at, for telling a teleport.
            public Vector3 tuck;
            public Vector3 tuckFeet;

            // The way the body faced when the arm was last looked at, for how fast it is turning; and whether the tuck could
            // not make room for the arm this frame (at its limit, or the body in the way), so it is bent out of the rest.
            public Vector3 tuckFacing;
            public bool tuckShort;

            // The swing it is making (see TrackSwing), in degrees forward at the shoulder: where it is now, the furthest
            // back and forward it has been lately, and for how long each of those has not been reached again.
            public bool swingKnown;
            public float swingNow;
            public float swingBack;
            public float swingFront;
            public float swingBackFor;
            public float swingFrontFor;
            public float swingSpeed;

            // How far its hand is at ease rather than keeping its own turn, from 0 (its own, as a fist thrown at a wall)
            // to 1 (at ease: it turns with its forearm, the wrist as posed), and the turn its wrist was posed with this frame.
            public float handAtEase;
            public Quaternion posedWrist;

            // The forearm's turn in the world as posed this frame.
            public Quaternion posedForearm;

            // The axis its elbow bends about, in the upper arm's space, as the arm last showed it bent (zero until it has).
            public Vector3 hinge;

            public Contact contact;
        }

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How near a box is let come to a face on top of the gap asked for, in metres for a character at size 1.</summary>
        private const float Skin = 0.02f;

        /// <summary>A hand or an elbow moved less than this, in metres for a character at size 1, is left where it was.</summary>
        private const float LeastMove = 0.01f;

        /// <summary>How many times an elbow left in a wall by a bend is swung out of it and the arm bent again, at most.</summary>
        private const int ElbowPasses = 2;

        /// <summary>How many times a forearm left in a wall at its wrist end has the wrist brought back further, at most.</summary>
        private const int ForearmPasses = 2;

        /// <summary>
        /// A way out of something that points back into the face the arm crossed by more than this (the cosine of the angle
        /// to the face's way out) is from the far side of something thin, such as the inside of a pipe, and is left out.
        /// </summary>
        private const float AgainstFace = -0.2f;

        /// <summary>The nearest an arm is let fold to its shoulder, against the forearm and upper arm folded flat together.</summary>
        private const float FoldMargin = 1.02f;

        /// <summary>How long a hand with no measured box is taken to be, as a multiple of the way from its wrist to its knuckles.</summary>
        private const float HandLength = 1.5f;

        /// <summary>
        /// How long an arm tucked in takes to be let out once it is busy (a punch is on its way, it reels, it charges up), in
        /// seconds: a fist must reach the wall it is thrown at.
        /// </summary>
        private const float BusyLetGoTime = 0.12f;

        /// <summary>
        /// How quickly an arm goes in as far as its tuck needs, in seconds (the time to come most of the way): quick
        /// enough to keep up with a swing into a wall, slow enough that a tuck that is suddenly needed does not jump.
        /// </summary>
        private const float TuckInTime = 0.06f;

        /// <summary>The share of the let-go time that is the time an arm takes to come most of the way back out of its tuck: in three, it is all but out.</summary>
        private const float LetGoShare = 1f / 3f;

        /// <summary>The fastest an arm is turned in or out at the shoulder by its tuck, in degrees a second: no tuck ever jumps.</summary>
        private const float MostTuckSpeed = 300f;

        /// <summary>How many steps the tuck an arm needs is worked out in (see <see cref="SolveTuck"/>).</summary>
        private const int TuckPasses = 4;

        /// <summary>The most one step of that turns the arm, in degrees.</summary>
        private const float MostTuckStep = 30f;

        /// <summary>
        /// The most an arm is tucked in, in degrees: about as far as an arm turns in at the shoulder to keep out of the way.
        /// Pressed so close to a wall that it would need more, the arm brushes the wall rather than being folded away.
        /// </summary>
        private const float MostTuck = 50f;

        /// <summary>A tuck smaller than this, in degrees, is none.</summary>
        private const float LeastTuckStep = 0.05f;

        /// <summary>
        /// A box pushed out of something along the line from the shoulder more than this (the share of its push square to
        /// that line below it) is not tucked out of it: turning the arm will not bring it out.
        /// </summary>
        private const float AcrossShare = 0.3f;

        /// <summary>
        /// The nearest the tuck brings a wrist in sideways to the body's upright middle, as a share of how far out to that
        /// side the shoulder is (a wrist posed nearer is not brought nearer still): it stops at the body's side rather than
        /// going into it. Sideways only: an arm swung forward or back is no further from the body's side for it.
        /// </summary>
        private const float BodyRoom = 0.75f;

        /// <summary>
        /// The feet moved further than this share of the arm's reach since the last frame is a teleport or a respawn, not a
        /// step: the swing is started afresh and the arm tucked at once as far as it needs where it is set down.
        /// </summary>
        private const float TeleportShare = 0.5f;

        /// <summary>
        /// How long the furthest back or forward an arm has swung is kept in mind after it was last reached, in seconds:
        /// longer than a stride of the slowest walk, so an arm stays tucked for the whole of its swing.
        /// </summary>
        private const float SwingMemory = 1.2f;

        /// <summary>How fast it is let go of after that, in degrees a second.</summary>
        private const float SwingForgetSpeed = 45f;

        /// <summary>
        /// An arm turning at the shoulder slower than this, in degrees a second (smoothed over <see cref="SwingSpeedTime"/>),
        /// is not swinging: the character has stopped walking, or stands. What it swung before is then let go of at
        /// <see cref="StillForgetSpeed"/> with no wait, so an arm standing beside a wall is tucked only as far as it is
        /// now, not as far as its walk swung it: standing in the Robot Building's doorway it stayed tucked 29 degrees for
        /// the swing it had stopped, where 2 were needed.
        /// </summary>
        private const float SwingStillSpeed = 20f;

        /// <summary>The time over which how fast an arm swings is smoothed, in seconds.</summary>
        private const float SwingSpeedTime = 0.2f;

        /// <summary>
        /// A body whose feet move less than this share of the arm's reach in a second has stopped walking: its arms are
        /// taken not to be swinging any more, though they are still settling out of the walk (about a second, in which an
        /// arm standing in a doorway stayed tucked for the swing it no longer made).
        /// </summary>
        private const float BodyStillShare = 0.25f;

        /// <summary>How fast a swing that has stopped is let go of, in degrees a second.</summary>
        private const float StillForgetSpeed = 180f;

        /// <summary>
        /// How many times the turn a tuck needs is halved towards the least that still clears the arm (see
        /// <see cref="SolveTuck"/>).
        /// </summary>
        private const int BackOffPasses = 7;

        /// <summary>A swing smaller than this, in degrees, from end to end, is none: only where the arm is now is looked at.</summary>
        private const float SwingShownAbove = 3f;

        /// <summary>
        /// How far ahead the tuck looks along the way the body is going and turning, in seconds: walking into a doorway or
        /// turning beside a wall, the arm is already going in as the wall comes within its reach, rather than turned in all
        /// at once when it gets there.
        /// </summary>
        private const float TuckLeadTime = 0.15f;

        /// <summary>The most that looks ahead by: this share of the arm's reach, and <see cref="MostLeadTurn"/> degrees of turn.</summary>
        private const float MostLeadShare = 0.5f;

        /// <summary>See <see cref="MostLeadShare"/>.</summary>
        private const float MostLeadTurn = 30f;

        /// <summary>
        /// The fastest an arm is turned in to be clear of what it is in where it is now, beyond the tuck worked out ahead of
        /// time, in degrees a second: a wall that comes within reach faster than the tuck saw it coming (a corner, a sharp
        /// turn) has the arm brush it for a frame or two rather than the arm jump in.
        /// </summary>
        private const float MostClearSpeed = 600f;

        /// <summary>
        /// How long a hand takes to go over from keeping its own turn to turning with its forearm, or back, in seconds.
        /// Going over at once, the hand of an arm folded in beside a wall jumped round by as far as its forearm was
        /// folded, 40 degrees, the moment a punch began.
        /// </summary>
        private const float HandTurnTime = 0.15f;

        /// <summary>
        /// An elbow posed straighter than this, in degrees, does not show which way it bends: it is taken to bend about the
        /// axis it last showed.
        /// </summary>
        private const float HingeShownAbove = 8f;

        /// <summary>
        /// How far an elbow bending only about its own axis may leave its forearm twisted about its own length, in degrees,
        /// against the least turn that points it the same way from where it was posed. An elbow swung round to the other
        /// side of the arm turned its forearm over, and the fist with it, by as much as 170 degrees for a frame or two; a
        /// forearm only twists so far.
        /// </summary>
        private const float MostForearmTwist = 45f;

        /// <summary>
        /// A hinged elbow is swung round the line from the shoulder to the wrist towards where it is asked to go not at all
        /// while it (or that place) stands off the line by less than this share of the upper arm's length, and fully from
        /// <see cref="SwingFullOffLine"/>: about 3 and 15 degrees of bend at the shoulder.
        /// </summary>
        private const float SwingFromOffLine = 0.05f;

        /// <summary>See <see cref="SwingFromOffLine"/>.</summary>
        private const float SwingFullOffLine = 0.25f;

        /// <summary>
        /// For the room an arm needs beside the character (see <see cref="Room"/>): a way out of something counts only if,
        /// level with the ground, it points at least this much in across the body from the arm's side (the cosine of its
        /// angle to that way: within about 37 degrees), and is at least this much level. A wall ahead of or behind an arm (a
        /// door's jamb as the character walks into the doorway, the slanting wall of a round room narrowing to its door)
        /// is no room a step aside makes: the arm is tucked in from that. Counted from 60 degrees off, the first touch of
        /// such a slanting wall held the robot back to a third of its walk.
        /// </summary>
        private const float RoomSideShare = 0.8f;

        /// <summary>
        /// Room kept for an arm on top of the gap, in metres for a character at size 1: the character is stopped beside a
        /// wall that much before its arm would have to be tucked in, so stepping up to the wall does not tuck it for a frame.
        /// </summary>
        private const float RoomMargin = 0.1f;

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly Collider[] Overlaps = new Collider[16];
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>Whether each collider met so far is part of a robot (see <see cref="IsInTheWay"/>), so it is looked up once.</summary>
        private static readonly Dictionary<Collider, bool> RobotParts = new Dictionary<Collider, bool>(64);

        /// <summary>The physics scene of the character being looked at: the level's, or an editor tool's preview scene.</summary>
        private static PhysicsScene _physics;

        /// <summary>
        /// For the character being looked at: its feet, its up, and how high above its feet something has to reach to bend
        /// its arms (0 for anything at all, the floor included).
        /// </summary>
        private static Vector3 _lowFrom;
        private static Vector3 _lowUp;
        private static float _lowHeight;

        /// <summary>
        /// The steepest slope the character being looked at can stand on, in degrees: a face no steeper is ground it walks
        /// up, never a wall its arms are tucked in from (see <see cref="IsGround"/>). 0 when it was not given one.
        /// </summary>
        private static float _steepestGround;

        /// <summary>Whether the character being looked at bends its elbows only about their own axes (see <see cref="Solve"/>).</summary>
        private static bool _hingedElbows;

        /// <summary>A static outlives Play mode when domain reload is off; the colliders it knows do not.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RobotParts.Clear();
        }

        #endregion

        #region [ ===== Private State ===== ]

        private readonly Arm[] _arms;

        // The room its arms at ease need beside it, from the last Solve (see Room); whether that Solve was asked for it; and
        // the room kept on top of the gap, in metres at the character's size.
        private ArmRoom _room;
        private bool _keepRoom;
        private float _roomMargin;

        #endregion

        #region [ ===== Construction ===== ]

        /// <summary>
        /// The arms of a humanoid <paramref name="__animator"/>, each made of the parts in <paramref name="__parts"/> on its
        /// upper arm, forearm and hand bones (fingers count as the hand). An arm with nothing drawn on its hand is left out.
        /// </summary>
        public CharacterArmGuard(Animator __animator, IReadOnlyList<OctoRobotBodyPart> __parts)
        {
            var __arms = new List<Arm>(2);
            if (__animator != null && __animator.isHuman && __parts != null)
            {
                AddArm(__arms, __animator, __parts, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                AddArm(__arms, __animator, __parts, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            }

            _arms = __arms.ToArray();
        }

        /// <summary>
        /// The arms of a humanoid <paramref name="__animator"/> with no measured parts to go by: each bone's box runs from its
        /// joint to the next and is <paramref name="__thickness"/> metres across, at the scale the model has now, and the
        /// hand's runs out from the wrist past the knuckles.
        /// </summary>
        public CharacterArmGuard(Animator __animator, float __thickness)
        {
            var __arms = new List<Arm>(2);
            if (__animator != null && __animator.isHuman && __thickness > 0f)
            {
                AddArm(__arms, __animator, __thickness, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
                AddArm(__arms, __animator, __thickness, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);
            }

            _arms = __arms.ToArray();
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How many arms it looks after: two, or none for a character without them measured.</summary>
        public int ArmCount => _arms.Length;

        /// <summary>
        /// The room its arms at ease needed beside it at the last <see cref="Solve"/> asked for it: how far the character
        /// would have to step aside for each arm, as animated over the whole of its swing, to be clear of what is beside it,
        /// <see cref="RoomMargin"/> and the gap to spare. For whatever moves the character, to keep that room (see
        /// OctoRobotMotor's Arms Keep Their Room). Nothing for busy arms, which are bent out of walls, not given room.
        /// </summary>
        public ArmRoom Room => _room;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Keeps each arm out of anything solid, as the character is posed right now: tucked in at the shoulder while it is
        /// at ease, given a time to let go over, and bent out of whatever it is still in. Call once a frame, after
        /// everything that poses the character has run.
        /// </summary>
        /// <param name="__self">The character: nothing that is part of it bends its arms.</param>
        /// <param name="__feet">Where the character stands: the bottom of its vertical axis.</param>
        /// <param name="__up">Its up.</param>
        /// <param name="__axisLow">The lowest point of its axis that is surely inside its body, above its feet, in metres.</param>
        /// <param name="__axisHigh">The highest.</param>
        /// <param name="__solid">The layers of what bends its arms.</param>
        /// <param name="__gap">Room kept between an arm and what it is against, in metres.</param>
        /// <param name="__size">The character's size, as a multiple of the size it was built at.</param>
        /// <param name="__fromHeight">
        /// How high above its feet something has to reach to bend an arm, in metres: what stands wholly lower (the floor, a
        /// kerb, a pipe on the ground) is left to its legs, and of what stands higher only the part above this counts. 0:
        /// anything at all bends an arm, the floor included.
        /// </param>
        /// <param name="__deltaTime">The time since it was last called, in seconds: for <paramref name="__letGoTime"/>.</param>
        /// <param name="__letGoTime">
        /// How long an arm tucked in at the shoulder takes to come back out once it has room again, in seconds (it goes in
        /// within <see cref="TuckInTime"/>). 0: no arm is tucked; one in something is bent out of it afresh every frame.
        /// </param>
        /// <param name="__fistsKeepTheirTurn">
        /// Whether the arms are busy (a punch on its way, reeling, charging up): then an arm is not tucked (one tucked is let
        /// out over <see cref="BusyLetGoTime"/>), and a hand keeps the turn it is posed with while its arm is bent, as a fist
        /// thrown at a wall must to land flat. Off for arms at ease: a hand turns with its forearm, the wrist as posed.
        /// </param>
        /// <param name="__steepestGround">
        /// The steepest slope the character can stand on, in degrees (for a character on a KinematicCharacterMotor, its
        /// Max Stable Slope Angle). A face no steeper is ground it can walk up, and an arm is never tucked in from it; one
        /// that dips into it is only brought out of it that frame. 0: any face bends an arm.
        /// </param>
        /// <param name="__hingedElbows">
        /// Whether an elbow bends only about its own axis, as a real one does, the shoulder turning the arm for the rest. The
        /// axis is read off the arm as it is posed, whenever it is bent enough to show it. Off: the forearm is turned
        /// straight at the wrist's new place, which bends the elbow sideways, up to 50 degrees and more off its axis on these
        /// robots, and turns the forearm over as the arm is drawn in.
        /// </param>
        /// <param name="__keepRoom">
        /// Whether to work out the room its arms at ease need beside it (<see cref="Room"/>), for whatever moves the
        /// character to keep. Only with a time to let go over and while the arms are at ease. Off: <see cref="Room"/> is empty.
        /// </param>
        public void Solve(Transform __self, Vector3 __feet, Vector3 __up, float __axisLow, float __axisHigh, LayerMask __solid,
            float __gap, float __size, float __fromHeight = 0f, float __deltaTime = 0f, float __letGoTime = 0f,
            bool __fistsKeepTheirTurn = true, float __steepestGround = 0f, bool __hingedElbows = false, bool __keepRoom = false)
        {
            _room = default;
            if (_arms.Length == 0) return;

            _keepRoom = __keepRoom && __letGoTime > 0f && !__fistsKeepTheirTurn;
            _roomMargin = RoomMargin * __size;

            UnityEngine.SceneManagement.Scene __scene = __self != null ? __self.gameObject.scene : default;
            _physics = __scene.IsValid() ? __scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
            _lowFrom = __feet;
            _lowUp = __up;
            _lowHeight = Mathf.Max(0f, __fromHeight);
            _steepestGround = Mathf.Clamp(__steepestGround, 0f, 90f);
            _hingedElbows = __hingedElbows;
            if (RobotParts.Count > 1024) RobotParts.Clear();

            // The face an arm crosses is looked for through the back of a face as well as its front: from inside the robot
            // building its ring wall's faces face away.
            bool __backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                for (int __i = 0; __i < _arms.Length; __i++)
                {
                    SolveArm(_arms[__i], __self, __feet, __up, __axisLow, __axisHigh, __solid, __gap + Skin * __size, LeastMove * __size,
                        __deltaTime, __letGoTime, __fistsKeepTheirTurn);
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = __backfaces;
            }
        }

        /// <summary>What the arm ending in <paramref name="__hand"/> was up against this frame. False for a hand it does not look after.</summary>
        public bool TryGetContact(HumanBodyBones __hand, out Contact __contact)
        {
            for (int __i = 0; __i < _arms.Length; __i++)
            {
                if (_arms[__i].handBone != __hand) continue;

                __contact = _arms[__i].contact;
                return true;
            }

            __contact = default;
            return false;
        }

        /// <summary>Forgets what the arms were up against: for a character whose arms are left as animated.</summary>
        public void Clear()
        {
            _room = default;
            for (int __i = 0; __i < _arms.Length; __i++)
            {
                _arms[__i].contact = default;
                _arms[__i].bent = false;
                _arms[__i].tuck = Vector3.zero;
                _arms[__i].tuckFacing = Vector3.zero;
                _arms[__i].tuckShort = false;
                _arms[__i].swingKnown = false;
                _arms[__i].swingSpeed = 0f;
            }
        }

        /// <summary>For the Inspector: what each arm is up against, in a line.</summary>
        public string Describe()
        {
            if (_arms.Length == 0) return "no arms measured";

            var __text = new System.Text.StringBuilder();
            for (int __i = 0; __i < _arms.Length; __i++)
            {
                Contact __contact = _arms[__i].contact;
                if (__i > 0) __text.Append(", ");
                __text.Append(_arms[__i].handBone == HumanBodyBones.LeftHand ? "left " : "right ");
                float __tucked = _arms[__i].tuck.magnitude;
                if (__tucked >= 0.5f) __text.Append("tucked in " + __tucked.ToString("0") + "°" + (__contact.held ? ", " : ""));
                if (!__contact.held && __tucked < 0.5f) __text.Append("free");
                else if (__contact.held && __contact.moved > 0f) __text.Append("hand held " + __contact.moved.ToString("0.0") + " m out");
                else if (__contact.held) __text.Append("elbow held out");
            }

            return __text.ToString();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private static void AddArm(List<Arm> __arms, Animator __animator, IReadOnlyList<OctoRobotBodyPart> __parts,
            HumanBodyBones __upperBone, HumanBodyBones __lowerBone, HumanBodyBones __handBone)
        {
            var __arm = new Arm
            {
                handBone = __handBone,
                upper = __animator.GetBoneTransform(__upperBone),
                lower = __animator.GetBoneTransform(__lowerBone),
                hand = __animator.GetBoneTransform(__handBone),
                upperBox = BoxOf(__parts, __upperBone),
                lowerBox = BoxOf(__parts, __lowerBone),
                handBox = BoxOf(__parts, __handBone),
            };

            if (__arm.upper == null || __arm.lower == null || __arm.hand == null || !__arm.handBox.valid) return;

            FinishArm(__arms, __arm);
        }

        /// <summary>An arm with no measured parts, of boxes <paramref name="__thickness"/> metres across along its bones.</summary>
        private static void AddArm(List<Arm> __arms, Animator __animator, float __thickness, HumanBodyBones __upperBone,
            HumanBodyBones __lowerBone, HumanBodyBones __handBone, HumanBodyBones __knuckleBone)
        {
            Transform __upper = __animator.GetBoneTransform(__upperBone);
            Transform __lower = __animator.GetBoneTransform(__lowerBone);
            Transform __hand = __animator.GetBoneTransform(__handBone);
            Transform __knuckle = __animator.GetBoneTransform(__knuckleBone);
            if (__upper == null || __lower == null || __hand == null || __knuckle == null) return;

            FinishArm(__arms, new Arm
            {
                handBone = __handBone,
                upper = __upper,
                lower = __lower,
                hand = __hand,
                upperBox = BoxAlong(__upper, __lower.position, __thickness),
                lowerBox = BoxAlong(__lower, __hand.position, __thickness),
                handBox = BoxAlong(__hand, __hand.position + (__knuckle.position - __hand.position) * HandLength, __thickness),
            });
        }

        private static void FinishArm(List<Arm> __arms, Arm __arm)
        {
            __arm.upperElbow = HalfTowards(__arm.upperBox, __arm.upper.InverseTransformPoint(__arm.lower.position), true);
            __arm.lowerElbow = HalfTowards(__arm.lowerBox, __arm.lower.InverseTransformPoint(__arm.hand.position), false);
            __arms.Add(__arm);
        }

        /// <summary>
        /// A box in <paramref name="__bone"/>'s space from the bone to <paramref name="__to"/>, along its axis most that way,
        /// and <paramref name="__thickness"/> metres across the other two.
        /// </summary>
        private static BoneBox BoxAlong(Transform __bone, Vector3 __to, float __thickness)
        {
            Vector3 __along = __bone.InverseTransformPoint(__to);
            Vector3 __scale = __bone.lossyScale;
            var __half = new Vector3(Mathf.Abs(__thickness / __scale.x), Mathf.Abs(__thickness / __scale.y), Mathf.Abs(__thickness / __scale.z)) * 0.5f;

            int __axis = LongestAxis(__along);
            __half[__axis] = Mathf.Abs(__along[__axis]) * 0.5f;

            var __centre = Vector3.zero;
            __centre[__axis] = __along[__axis] * 0.5f;
            return new BoneBox { centre = __centre, half = __half, valid = true };
        }

        /// <summary>Which of a bone's three axes runs most along <paramref name="__way"/>.</summary>
        private static int LongestAxis(Vector3 __way)
        {
            return Mathf.Abs(__way.x) >= Mathf.Abs(__way.y) && Mathf.Abs(__way.x) >= Mathf.Abs(__way.z) ? 0
                : Mathf.Abs(__way.y) >= Mathf.Abs(__way.z) ? 1 : 2;
        }

        /// <summary>
        /// Half of a bone's box, cut across the bone's length (the box's axis most along <paramref name="__toChild"/>, the
        /// way from the bone to the next one, in its space): the half towards the next bone, or the half towards the bone's
        /// own start.
        /// </summary>
        private static BoneBox HalfTowards(in BoneBox __box, Vector3 __toChild, bool __towardsChild)
        {
            if (!__box.valid) return __box;

            int __axis = LongestAxis(__toChild);
            float __way = (__toChild[__axis] >= 0f) == __towardsChild ? 1f : -1f;

            BoneBox __half = __box;
            Vector3 __centre = __box.centre;
            Vector3 __size = __box.half;
            __size[__axis] *= 0.5f;
            __centre[__axis] += __way * __size[__axis];
            __half.centre = __centre;
            __half.half = __size;
            return __half;
        }

        /// <summary>The box round every part on <paramref name="__bone"/>, in its space: their hulls' reach along its three axes.</summary>
        private static BoneBox BoxOf(IReadOnlyList<OctoRobotBodyPart> __parts, HumanBodyBones __bone)
        {
            var __low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var __high = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool __any = false;

            for (int __i = 0; __i < __parts.Count; __i++)
            {
                OctoRobotBodyPart __part = __parts[__i];
                if (__part.bone != __bone || !OctoRobotHull.IsValid(__part)) continue;

                // The hull's first three directions are the bone's own axes.
                __low = Vector3.Min(__low, new Vector3(__part.lows[0], __part.lows[1], __part.lows[2]));
                __high = Vector3.Max(__high, new Vector3(__part.highs[0], __part.highs[1], __part.highs[2]));
                __any = true;
            }

            if (!__any) return default;
            return new BoneBox { centre = (__low + __high) * 0.5f, half = (__high - __low) * 0.5f, valid = true };
        }

        private void SolveArm(Arm __arm, Transform __self, Vector3 __feet, Vector3 __up, float __axisLow, float __axisHigh,
            LayerMask __solid, float __gap, float __leastMove, float __deltaTime, float __letGoTime, bool __fistsKeepTheirTurn)
        {
            // Not posed again since the last bend (its Animator did not update this frame): still out of the wall, and
            // bending it again would bend it twice.
            if (__arm.bent && __arm.upper.localRotation == __arm.bentUpper && __arm.lower.localRotation == __arm.bentLower &&
                __arm.hand.localRotation == __arm.bentHand)
            {
                return;
            }

            __arm.bent = false;
            __arm.contact = default;

            // How its hand turns as the arm bends: over from the one way to the other a little at a time.
            float __atEase = __fistsKeepTheirTurn ? 0f : 1f;
            __arm.handAtEase = __deltaTime > 0f ? Mathf.MoveTowards(__arm.handAtEase, __atEase, __deltaTime / HandTurnTime) : __atEase;
            __arm.posedWrist = __arm.hand.localRotation;
            __arm.posedForearm = __arm.lower.rotation;

            // Which way its elbow bends, while the arm is as posed.
            if (_hingedElbows) NoteHinge(__arm);

            // Tucked in at the shoulder, the whole arm as one, as far as it takes to be clear over all of its swing.
            bool __tucking = __letGoTime > 0f;
            if (__tucking) Tuck(__arm, __self, __feet, __up, __solid, __gap, __deltaTime, __letGoTime, __fistsKeepTheirTurn);

            // Whatever a busy arm is still in it is bent out of, this frame: a fist thrown at a wall, an arm flung back into one
            // as it reels. Not an arm at ease that is tucked: it is never bent at the elbow, which made it flicker. One the tuck
            // is still bringing in catches up within a frame or two; one pressed so close to a wall that a full tuck cannot
            // clear it (MostTuck, the body in the way) brushes the wall.
            if (!__tucking || __fistsKeepTheirTurn)
            {
                BendOut(__arm, __self, __feet, __up, __axisLow, __axisHigh, __solid, __gap, __leastMove);
            }

            if (__arm.bent) Remember(__arm);
        }

        /// <summary>
        /// Bends an arm out of whatever solid it is in as it is now, this frame only (see the class summary): the hand to the
        /// near side of the first face the arm crosses and out of what it still overlaps, the forearm's wrist end and the
        /// hand after it, then the elbow. An arm pushed out of something is against it (<see cref="TryGetContact"/>).
        /// </summary>
        private void BendOut(Arm __arm, Transform __self, Vector3 __feet, Vector3 __up, float __axisLow, float __axisHigh,
            LayerMask __solid, float __gap, float __leastMove)
        {
            // Nothing solid anywhere near the arm: the usual case, out in the open or tucked in clear of a wall.
            if (!AnySolidNear(__arm, __self, __solid, __gap)) return;

            bool __bentHere = false;
            Vector3 __shoulder = __arm.upper.position;
            Quaternion __handTurn = __arm.hand.rotation;
            Place(__arm.hand, __arm.handBox, out Vector3 __handCentre, out Vector3 __handHalf);

            // The first solid face the arm crosses on its way out from inside the body.
            Vector3 __inside = __feet + __up * Mathf.Clamp(Vector3.Dot(__shoulder - __feet, __up), __axisLow, __axisHigh);
            bool __hasFace = Crossing(__self, __solid, __inside, __shoulder, out Vector3 __facePoint, out Vector3 __faceNormal) ||
                             Crossing(__self, __solid, __shoulder, __arm.lower.position, out __facePoint, out __faceNormal) ||
                             Crossing(__self, __solid, __arm.lower.position, __handCentre, out __facePoint, out __faceNormal);

            // The hand: on the near side of that face, moved no more than it takes, then out of whatever its box still
            // overlaps there, the shortest way.
            Vector3 __target = __handCentre;
            if (__hasFace)
            {
                float __past = Clearance(__target, __handHalf, __handTurn, __facePoint, __faceNormal, __gap);
                if (__past > 0f) __target += __faceNormal * __past;
            }

            __target += PushOut(__self, __solid, __target, __handHalf, __handTurn, __gap, __hasFace, __faceNormal);

            // The wrist goes as the middle of the hand goes, the hand keeping its turn; no nearer the shoulder than the arm folds.
            Vector3 __moved = __target - __handCentre;
            Vector3 __wristTarget = __arm.hand.position;
            if (__moved.sqrMagnitude > __leastMove * __leastMove)
            {
                __wristTarget = Reachable(__arm, __arm.hand.position + __moved, __hasFace, __faceNormal);
                Bend(__arm, __wristTarget, __arm.lower.position, __handTurn);
                __bentHere = true;
            }

            // The forearm, thicker than the hand on these robots, can still be in the wall at its wrist end: the wrist is
            // brought back further, as far as that end is in.
            for (int __pass = 0; __pass < ForearmPasses; __pass++)
            {
                Vector3 __forearmOut = BoxPush(__arm.lower, __arm.lowerBox, __self, __solid, __gap, __hasFace, __facePoint, __faceNormal);
                if (__forearmOut.sqrMagnitude < __leastMove * __leastMove) break;

                __moved += __forearmOut;
                __wristTarget = Reachable(__arm, __wristTarget + __forearmOut, __hasFace, __faceNormal);
                Bend(__arm, __wristTarget, __arm.lower.position, __handTurn);
                __bentHere = true;
            }

            // A hand at ease that has turned with its forearm no longer lies as it was looked at: out of whatever it is in now.
            if (__arm.handAtEase > 0f && __bentHere)
            {
                Vector3 __handOut = BoxPush(__arm.hand, __arm.handBox, __self, __solid, __gap, __hasFace, __facePoint, __faceNormal);
                if (__handOut.sqrMagnitude >= __leastMove * __leastMove)
                {
                    __moved += __handOut;
                    __wristTarget = Reachable(__arm, __wristTarget + __handOut, __hasFace, __faceNormal);
                    Bend(__arm, __wristTarget, __arm.lower.position, __handTurn);
                }
            }

            // What it has been pushed out of this frame, if anything, and the way out of it.
            bool __pushed = __bentHere;
            Vector3 __out = __hasFace ? __faceNormal : __moved.sqrMagnitude > 0.000001f ? __moved.normalized : Vector3.up;

            // The elbow: out of the face and out of whatever the upper arm or forearm still overlaps, swung that way round
            // the line from the shoulder to the wrist, which stays where it is.
            for (int __pass = 0; __pass < ElbowPasses; __pass++)
            {
                Vector3 __elbowOut = ElbowPush(__arm, __self, __solid, __gap, __hasFace, __facePoint, __faceNormal);
                if (__elbowOut.sqrMagnitude < __leastMove * __leastMove) break;

                // The middle of each box moves about half as far as the elbow does: the elbow is aimed twice as far.
                Bend(__arm, __wristTarget, __arm.lower.position + __elbowOut * 2f, __handTurn);
                __bentHere = true;
            }

            if (!__bentHere) return;

            __arm.bent = true;

            // Only an arm pushed out of something this frame is against it: one with only its elbow held out is not.
            if (!__pushed) return;

            // Where the hand is against it now, and the way out of it.
            Place(__arm.hand, __arm.handBox, out Vector3 __handNow, out _);
            __arm.contact = new Contact
            {
                held = true,
                point = __handNow - __out * Support(__handHalf, __arm.hand.rotation, __out),
                normal = __out,
                moved = __moved.sqrMagnitude > __leastMove * __leastMove ? __moved.magnitude : 0f,
            };
        }

        /// <summary>As the bend has left the arm's bones: for telling an arm that has not been posed again since (see <see cref="SolveArm"/>).</summary>
        private static void Remember(Arm __arm)
        {
            __arm.bentUpper = __arm.upper.localRotation;
            __arm.bentLower = __arm.lower.localRotation;
            __arm.bentHand = __arm.hand.localRotation;
        }

        /// <summary>
        /// Tucks an arm in at the shoulder (see the class summary): the whole arm turned there as one, its elbow, forearm and
        /// hand as animated. How far is worked out for where it is now, for both ends of the swing it has been making and for
        /// where the body is taking it (<see cref="TrackSwing"/>, <see cref="SolveTuck"/>, <see cref="TuckLeadTime"/>), so
        /// it is already in by the time it would reach the wall: that goes in over <see cref="TuckInTime"/> and comes back
        /// out over <paramref name="__letGoTime"/>, never faster than <see cref="MostTuckSpeed"/>. Wherever that leaves it, the
        /// arm is then turned on in to be clear of what it is in where it is now, at up to <see cref="MostClearSpeed"/>. Set
        /// down somewhere else altogether (<see cref="TeleportShare"/>), it is tucked at once as far as it needs there. The
        /// tuck is kept in the body's own space, so it turns with the body. A busy arm (<paramref name="__busy"/>: a punch on
        /// its way, reeling) is not tucked: one tucked as it became busy is let out over <see cref="BusyLetGoTime"/>, so a
        /// fist thrown from beside a wall reaches what it is thrown at, and whatever it is in it is bent out of
        /// (<see cref="BendOut"/>).
        /// </summary>
        private void Tuck(Arm __arm, Transform __self, Vector3 __feet, Vector3 __up, LayerMask __solid, float __gap,
            float __deltaTime, float __letGoTime, bool __busy)
        {
            Quaternion __body = __self != null ? __self.rotation : Quaternion.identity;
            Vector3 __facing = Vector3.ProjectOnPlane(__body * Vector3.forward, __up);
            float __reach = Reach(__arm);
            __arm.tuckShort = false;

            // Where the body is taking the arm: as far as it goes and turns over the lead time. Set down somewhere else
            // altogether (a respawn, a teleport): its swing afresh, nothing to go by, and tucked at once as far as it needs
            // there, as on its first frame. There is nothing on screen for it to come in from; brought in over a few frames
            // as after a step, an arm set down beside a wall was drawn in the wall for two frames.
            Vector3 __stepped = __feet - __arm.tuckFeet;
            Vector3 __leadMove = Vector3.zero;
            float __leadTurn = 0f;
            bool __afresh = __stepped.sqrMagnitude > TeleportShare * TeleportShare * __reach * __reach;
            if (__afresh)
            {
                __arm.swingKnown = false;
            }
            else if (__deltaTime > 0f)
            {
                __leadMove = Vector3.ClampMagnitude(__stepped * (TuckLeadTime / __deltaTime), MostLeadShare * __reach);
                if (__arm.tuckFacing.sqrMagnitude > 0.0001f && __facing.sqrMagnitude > 0.0001f)
                {
                    __leadTurn = Mathf.Clamp(Vector3.SignedAngle(__arm.tuckFacing, __facing, __up) * (TuckLeadTime / __deltaTime),
                        -MostLeadTurn, MostLeadTurn);
                }
            }

            __arm.tuckFeet = __feet;
            __arm.tuckFacing = __facing;
            bool __bodyStill = __deltaTime > 0f && __stepped.magnitude < BodyStillShare * __reach * __deltaTime;
            TrackSwing(__arm, __body, __deltaTime, __busy, __bodyStill);

            // The room it needs beside the body, on the arm as animated over its swing, before it is tucked (see Room).
            if (_keepRoom && !__busy) NoteRoom(__arm, __self, __feet, __up, __solid, __gap + _roomMargin);

            // Over the whole swing and where the body is going: in quickly, out gently, and never at a jump.
            Vector3 __needed = __busy
                ? Vector3.zero
                : InBody(SolveTuck(__arm, __self, __feet, __up, __solid, __gap, Quaternion.identity, true, __leadMove,
                    Quaternion.AngleAxis(__leadTurn, __up), out _), __body);
            if (__deltaTime > 0f && !__afresh)
            {
                float __time = __needed.sqrMagnitude > __arm.tuck.sqrMagnitude ? TuckInTime : (__busy ? BusyLetGoTime : __letGoTime) * LetGoShare;
                Vector3 __towards = Vector3.Lerp(__arm.tuck, __needed, 1f - Mathf.Exp(-__deltaTime / Mathf.Max(0.0001f, __time)));
                __arm.tuck = Vector3.MoveTowards(__arm.tuck, __towards, MostTuckSpeed * __deltaTime);
            }
            else
            {
                __arm.tuck = __needed;
            }

            // Where it is now: on in until it is clear, as fast as it may go.
            Quaternion __tuck = OutOfBody(__arm.tuck, __body);
            if (!__busy)
            {
                Quaternion __clear = SolveTuck(__arm, __self, __feet, __up, __solid, __gap, __tuck, false, Vector3.zero, Quaternion.identity,
                    out __arm.tuckShort);
                float __more = Quaternion.Angle(__tuck, __clear);
                if (__more > LeastTuckStep)
                {
                    float __most = __deltaTime > 0f && !__afresh ? MostClearSpeed * __deltaTime : 180f;
                    __tuck = __more > __most ? Quaternion.Slerp(__tuck, __clear, __most / __more) : __clear;
                    __arm.tuck = InBody(__tuck, __body);
                }
            }

            if (__arm.tuck.sqrMagnitude < 0.0001f) return;

            __arm.upper.rotation = __tuck * __arm.upper.rotation;
            __arm.bent = true;
        }

        /// <summary>A turn about the shoulder in the world, as an axis times degrees in the body's own space, the short way round.</summary>
        private static Vector3 InBody(Quaternion __turn, Quaternion __body)
        {
            (Quaternion.Inverse(__body) * __turn * __body).ToAngleAxis(out float __degrees, out Vector3 __axis);
            if (__degrees > 180f) __degrees -= 360f;
            if (Mathf.Abs(__degrees) < LeastTuckStep || !(__axis.sqrMagnitude > 0.5f)) return Vector3.zero;
            return __degrees * __axis.normalized;
        }

        /// <summary>The other way: an axis times degrees in the body's own space, as a turn in the world.</summary>
        private static Quaternion OutOfBody(Vector3 __tuck, Quaternion __body)
        {
            float __degrees = __tuck.magnitude;
            if (__degrees < 0.0001f) return Quaternion.identity;
            return __body * Quaternion.AngleAxis(__degrees, __tuck / __degrees) * Quaternion.Inverse(__body);
        }

        /// <summary>
        /// Keeps track of the swing the animation gives the arm, as how far it is turned forward at the shoulder about the
        /// body's own side-to-side axis (0 hanging straight down, forward positive): where it is now, and the furthest back
        /// and forward it has been lately, each held for <see cref="SwingMemory"/> after it was last reached and then let
        /// go of at <see cref="SwingForgetSpeed"/>; once the arm has stopped swinging (<see cref="SwingStillSpeed"/>) or the
        /// body has stopped walking (<paramref name="__bodyStill"/>, see <see cref="BodyStillShare"/>), let go of at once
        /// and fast (<see cref="StillForgetSpeed"/>). Started afresh while the arm is busy, so a punch's reach is never
        /// taken for a swing.
        /// </summary>
        private static void TrackSwing(Arm __arm, Quaternion __body, float __deltaTime, bool __busy, bool __bodyStill)
        {
            Vector3 __way = Quaternion.Inverse(__body) * (__arm.hand.position - __arm.upper.position);
            float __now = Mathf.Atan2(__way.z, -__way.y) * Mathf.Rad2Deg;
            if (__deltaTime > 0f && __arm.swingKnown)
            {
                float __speed = Mathf.Abs(Mathf.DeltaAngle(__arm.swingNow, __now)) / __deltaTime;
                __arm.swingSpeed = Mathf.Lerp(__arm.swingSpeed, __speed, 1f - Mathf.Exp(-__deltaTime / SwingSpeedTime));
            }

            __arm.swingNow = __now;

            if (__busy || !__arm.swingKnown || Mathf.Abs(__now - __arm.swingBack) > 180f || Mathf.Abs(__now - __arm.swingFront) > 180f)
            {
                __arm.swingBack = __now;
                __arm.swingFront = __now;
                __arm.swingBackFor = 0f;
                __arm.swingFrontFor = 0f;
                __arm.swingKnown = true;
                return;
            }

            bool __still = __bodyStill || __arm.swingSpeed < SwingStillSpeed;
            float __forget = (__still ? StillForgetSpeed : SwingForgetSpeed) * __deltaTime;
            if (__now <= __arm.swingBack)
            {
                __arm.swingBack = __now;
                __arm.swingBackFor = 0f;
            }
            else
            {
                __arm.swingBackFor += __deltaTime;
                if (__still || __arm.swingBackFor > SwingMemory) __arm.swingBack = Mathf.MoveTowards(__arm.swingBack, __now, __forget);
            }

            if (__now >= __arm.swingFront)
            {
                __arm.swingFront = __now;
                __arm.swingFrontFor = 0f;
            }
            else
            {
                __arm.swingFrontFor += __deltaTime;
                if (__still || __arm.swingFrontFor > SwingMemory) __arm.swingFront = Mathf.MoveTowards(__arm.swingFront, __now, __forget);
            }
        }

        /// <summary>
        /// The least turn at the shoulder, in the world and on top of <paramref name="__start"/>, that leaves the arm's boxes
        /// clear of everything solid by the gap: where the arm is now and, <paramref name="__withSwing"/> while it swings
        /// (<see cref="SwingShownAbove"/>), at both ends of its swing turned the same way. Worked out a step at a time
        /// (<see cref="TuckPasses"/>): each step turns the arm out of whichever box, at whichever end, has furthest to go
        /// (<see cref="TurnNeeded"/>), by as much as that takes, up to <see cref="MostTuckStep"/>; <see cref="MostTuck"/> in
        /// all. Never so far in that the wrist comes in sideways nearer the body's upright middle than <see cref="BodyRoom"/>
        /// of the shoulder's distance out to that side, or than it was posed if that is nearer: a turn that would is cut short
        /// there. Each step covers its box's whole way out along the turn, which overshoots where that way is not square to
        /// the arm (the solved turn often came to the whole 30-degree step where much less cleared the arm), so the turn
        /// found is then backed off to the least share of it that still leaves the arm clear (<see cref="BackOffPasses"/>).
        /// <paramref name="__start"/> when nothing is near.
        /// <para>
        /// With the swing, each of those is also looked at where the body is taking it: moved by
        /// <paramref name="__leadMove"/> and turned by <paramref name="__leadTurn"/> about the feet.
        /// </para>
        /// <paramref name="__short"/>: whether the turn found still leaves the arm in something, because it reached
        /// <see cref="MostTuck"/>, came up against the body, or a box was in something turning will not bring it out of.
        /// </summary>
        private Quaternion SolveTuck(Arm __arm, Transform __self, Vector3 __feet, Vector3 __up, LayerMask __solid, float __gap,
            Quaternion __start, bool __withSwing, Vector3 __leadMove, Quaternion __leadTurn, out bool __short)
        {
            __short = false;
            Vector3 __shoulder = __arm.upper.position;
            Vector3 __side = (__self != null ? __self.rotation : Quaternion.identity) * Vector3.right;
            int __poses = __withSwing && __arm.swingFront - __arm.swingBack > SwingShownAbove ? 3 : 1;
            bool __led = __withSwing && (__leadMove.sqrMagnitude > 0.0001f || Quaternion.Angle(__leadTurn, Quaternion.identity) > 0.1f);

            // The arm at the ends of its swing: turned back (or forward) about the side-to-side axis by as far as they are
            // from where it is now. A turn about that axis one way takes an arm hanging down backwards.
            Quaternion __toBack = Quaternion.AngleAxis(__arm.swingNow - __arm.swingBack, __side);
            Quaternion __toFront = Quaternion.AngleAxis(__arm.swingNow - __arm.swingFront, __side);

            // Looking ahead, anything within as far as the arm will have gone counts as near.
            float __leadRoom = __led
                ? __leadMove.magnitude + (Vector3.ProjectOnPlane(__shoulder - __feet, __up).magnitude + Reach(__arm)) *
                  Quaternion.Angle(__leadTurn, Quaternion.identity) * Mathf.Deg2Rad
                : 0f;
            if (!AnySolidNearSwing(__arm, __self, __shoulder, __start, __poses, __toBack, __toFront, __solid, __gap + __leadRoom))
            {
                return __start;
            }

            int __posesAll = __poses * (__led ? 2 : 1);
            Quaternion __tuck = __start;
            __start.ToAngleAxis(out float __tuckDegrees, out _);
            if (__tuckDegrees > 180f) __tuckDegrees = 360f - __tuckDegrees;
            bool __stuck = false;
            bool __done = false;
            for (int __pass = 0; __pass < TuckPasses && __tuckDegrees < MostTuck; __pass++)
            {
                float __most = 0f;
                Vector3 __mostAxis = Vector3.zero;
                __stuck = false;
                TurnsNeeded(__arm, __self, __feet, __up, __solid, __gap, __shoulder, __tuck, __posesAll, __poses, __toBack, __toFront, __leadMove,
                    __leadTurn, ref __most, ref __mostAxis, ref __stuck);

                if (__most < LeastTuckStep)
                {
                    __done = true;
                    break;
                }

                __tuck = Quaternion.AngleAxis(Mathf.Min(__most, Mathf.Min(MostTuckStep, MostTuck - __tuckDegrees)), __mostAxis) * __tuck;
                __tuck.ToAngleAxis(out __tuckDegrees, out _);
                if (__tuckDegrees > 180f) __tuckDegrees = 360f - __tuckDegrees;
            }

            // Back off to the least of the turn found that still clears the arm everywhere it was cleared.
            if (__done && Quaternion.Angle(__start, __tuck) > LeastTuckStep)
            {
                float __low = 0f, __high = 1f;
                for (int __i = 0; __i < BackOffPasses; __i++)
                {
                    float __share = (__low + __high) * 0.5f;
                    float __most = 0f;
                    Vector3 __mostAxis = Vector3.zero;
                    bool __stuckToo = false;
                    TurnsNeeded(__arm, __self, __feet, __up, __solid, __gap, __shoulder, Quaternion.Slerp(__start, __tuck, __share), __posesAll, __poses,
                        __toBack, __toFront, __leadMove, __leadTurn, ref __most, ref __mostAxis, ref __stuckToo);
                    if (__most < LeastTuckStep) __high = __share;
                    else __low = __share;
                }

                __tuck = Quaternion.Slerp(__start, __tuck, __high);
            }

            // Not into the body: as much of the turn as keeps the wrist out to its side where it may be.
            Vector3 __wristOut = __arm.hand.position - __shoulder;
            Vector3 __outward = Vector3.Dot(__shoulder - __feet, __side) >= 0f ? __side : -__side;
            float __shoulderOff = Vector3.Dot(__shoulder - __feet, __outward);
            float __posedOff = Vector3.Dot(__arm.hand.position - __feet, __outward);
            float __leastOff = Mathf.Min(__posedOff, __shoulderOff * BodyRoom);
            if (Vector3.Dot(__shoulder + __tuck * __wristOut - __feet, __outward) < __leastOff)
            {
                __tuck.ToAngleAxis(out float __all, out Vector3 __allAxis);
                float __low = 0f, __high = 1f;
                for (int __i = 0; __i < 8; __i++)
                {
                    float __share = (__low + __high) * 0.5f;
                    Vector3 __wrist = __shoulder + Quaternion.AngleAxis(__all * __share, __allAxis) * __wristOut;
                    if (Vector3.Dot(__wrist - __feet, __outward) >= __leastOff) __low = __share;
                    else __high = __share;
                }

                __tuck = Quaternion.AngleAxis(__all * __low, __allAxis);
                __done = false;
            }

            __short = !__done || __stuck;
            return __tuck;
        }

        /// <summary>
        /// For <see cref="SolveTuck"/>: the furthest any of the arm's boxes has to turn, and about what axis
        /// (<see cref="TurnNeeded"/>), with the arm turned by <paramref name="__tuck"/>: where it is now and, of
        /// <paramref name="__posesAll"/> ways of looking at it, at the ends of its swing (<paramref name="__poses"/> of them
        /// round where it is) and where the body is taking it (the rest).
        /// </summary>
        private void TurnsNeeded(Arm __arm, Transform __self, Vector3 __feet, Vector3 __up, LayerMask __solid, float __gap, Vector3 __shoulder,
            Quaternion __tuck, int __posesAll, int __poses, Quaternion __toBack, Quaternion __toFront, Vector3 __leadMove, Quaternion __leadTurn,
            ref float __most, ref Vector3 __mostAxis, ref bool __stuck)
        {
            for (int __p = 0; __p < __posesAll; __p++)
            {
                int __end = __p % __poses;
                Quaternion __pose = __end == 0 ? __tuck : __end == 1 ? __tuck * __toBack : __tuck * __toFront;
                bool __ahead = __p >= __poses;
                Quaternion __lead = __ahead ? __leadTurn : Quaternion.identity;
                Vector3 __move = __ahead ? __leadMove : Vector3.zero;
                // The upper arm by its elbow half: its shoulder end does not move as the arm turns there.
                TurnNeeded(__arm.upper, __arm.upperElbow, __shoulder, __pose, __feet, __lead, __move, __self, __up, __solid, __gap,
                    ref __most, ref __mostAxis, ref __stuck);
                TurnNeeded(__arm.lower, __arm.lowerBox, __shoulder, __pose, __feet, __lead, __move, __self, __up, __solid, __gap,
                    ref __most, ref __mostAxis, ref __stuck);
                TurnNeeded(__arm.hand, __arm.handBox, __shoulder, __pose, __feet, __lead, __move, __self, __up, __solid, __gap,
                    ref __most, ref __mostAxis, ref __stuck);
            }
        }

        /// <summary>
        /// How far the arm has to turn at the shoulder, and about what axis, for one of its boxes, with the arm turned by
        /// <paramref name="__pose"/> about the shoulder, to be out of everything solid there: out of what it overlaps
        /// (<see cref="TuckPush"/>), and back to the near side of a face the line from the shoulder to it crosses, which
        /// catches a box gone right through a wall, where it overlaps no face. Kept in <paramref name="__most"/> and
        /// <paramref name="__mostAxis"/> if further than any yet. Turned at the shoulder, the box's middle moves square to the
        /// line from the shoulder to it, so only the part of the push square to that line can be had by turning, and it has
        /// to go far enough for its share along the push to cover the push. A box pushed nearly along that line
        /// (<see cref="AcrossShare"/>) is left to <see cref="BendOut"/>: turning will not bring it out. Looked at where the
        /// body is taking it (<paramref name="__lead"/> about <paramref name="__pivot"/>, then <paramref name="__leadMove"/>),
        /// the turn found there is the one for the arm where it is. A box that is in something turning will not bring it out
        /// of sets <paramref name="__stuck"/>.
        /// </summary>
        private void TurnNeeded(Transform __bone, in BoneBox __box, Vector3 __shoulder, Quaternion __pose, Vector3 __pivot, Quaternion __lead,
            Vector3 __leadMove, Transform __self, Vector3 __up, LayerMask __solid, float __gap, ref float __most, ref Vector3 __mostAxis,
            ref bool __stuck)
        {
            if (!__box.valid) return;

            Place(__bone, __box, out Vector3 __centre, out Vector3 __half);
            __centre = __shoulder + __pose * (__centre - __shoulder);
            Quaternion __turn = __pose * __bone.rotation;
            Vector3 __from = __shoulder;
            bool __ahead = __leadMove != Vector3.zero || __lead != Quaternion.identity;
            if (__ahead)
            {
                __centre = __pivot + __lead * (__centre - __pivot) + __leadMove;
                __from = __pivot + __lead * (__shoulder - __pivot) + __leadMove;
                __turn = __lead * __turn;
            }

            Vector3 __push = TuckPush(__self, __up, __solid, __centre, __half, __turn, __gap);

            if (Crossing(__self, __solid, __from, __centre, out Vector3 __facePoint, out Vector3 __faceNormal) && !IsGround(__faceNormal, __up))
            {
                float __past = Clearance(__centre, __half, __turn, __facePoint, __faceNormal, __gap);
                if (__past > 0f) Combine(ref __push, __faceNormal * __past);
            }

            float __pushLength = __push.magnitude;
            if (__pushLength < 0.0001f) return;

            Vector3 __out = __centre - __from;
            float __radius = __out.magnitude;
            if (__radius < 0.0001f) return;

            Vector3 __across = Vector3.ProjectOnPlane(__push, __out / __radius);
            float __acrossLength = __across.magnitude;
            if (__acrossLength < __pushLength * AcrossShare)
            {
                if (!__ahead) __stuck = true;
                return;
            }

            float __travel = __pushLength * __pushLength / __acrossLength;
            float __degrees = 2f * Mathf.Asin(Mathf.Min(1f, __travel / (2f * __radius))) * Mathf.Rad2Deg;
            if (__degrees <= __most) return;

            __most = __degrees;
            __mostAxis = Vector3.Cross(__out, __across).normalized;
            if (__ahead) __mostAxis = Quaternion.Inverse(__lead) * __mostAxis;
        }

        /// <summary>
        /// Notes in <see cref="Room"/> the room an arm at ease needs beside the body: the step, level with the ground, out
        /// from whatever is beside the arm, that would leave the arm as animated clear of it, where it is now and at both
        /// ends of its swing (<see cref="StepNeeded"/>), the longest of them. Which arm it is goes by which side of the body
        /// its shoulder is on, so it holds for any humanoid.
        /// </summary>
        private void NoteRoom(Arm __arm, Transform __self, Vector3 __feet, Vector3 __up, LayerMask __solid, float __gap)
        {
            Quaternion __body = __self != null ? __self.rotation : Quaternion.identity;
            Vector3 __side = Vector3.ProjectOnPlane(__body * Vector3.right, __up);
            if (__side.sqrMagnitude < 0.0001f) return;
            __side.Normalize();

            Vector3 __shoulder = __arm.upper.position;
            bool __onRight = Vector3.Dot(__shoulder - __feet, __side) >= 0f;
            Vector3 __inward = __onRight ? -__side : __side;

            // Where it is now and the ends of its swing, turned about the body's own side-to-side axis as in SolveTuck.
            Vector3 __swingAxis = __body * Vector3.right;
            int __poses = __arm.swingFront - __arm.swingBack > SwingShownAbove ? 3 : 1;
            Quaternion __toBack = Quaternion.AngleAxis(__arm.swingNow - __arm.swingBack, __swingAxis);
            Quaternion __toFront = Quaternion.AngleAxis(__arm.swingNow - __arm.swingFront, __swingAxis);
            if (!AnySolidNearSwing(__arm, __self, __shoulder, Quaternion.identity, __poses, __toBack, __toFront, __solid, __gap)) return;

            Vector3 __step = Vector3.zero;
            for (int __p = 0; __p < __poses; __p++)
            {
                Quaternion __pose = __p == 0 ? Quaternion.identity : __p == 1 ? __toBack : __toFront;
                Longest(ref __step, StepNeeded(__arm.upper, __arm.upperElbow, __shoulder, __pose, __self, __up, __solid, __gap, __inward));
                Longest(ref __step, StepNeeded(__arm.lower, __arm.lowerBox, __shoulder, __pose, __self, __up, __solid, __gap, __inward));
                Longest(ref __step, StepNeeded(__arm.hand, __arm.handBox, __shoulder, __pose, __self, __up, __solid, __gap, __inward));
            }

            if (__step == Vector3.zero) return;

            if (__onRight) Longest(ref _room.forRightArm, __step);
            else Longest(ref _room.forLeftArm, __step);
        }

        /// <summary>Keeps in <paramref name="__longest"/> the longer of it and <paramref name="__step"/>.</summary>
        private static void Longest(ref Vector3 __longest, Vector3 __step)
        {
            if (__step.sqrMagnitude > __longest.sqrMagnitude) __longest = __step;
        }

        /// <summary>
        /// For <see cref="NoteRoom"/>: the step, level with the ground, that would take one of the arm's boxes, turned by
        /// <paramref name="__pose"/> about the shoulder, out of everything solid by the gap. Its way out is that of
        /// <see cref="TurnNeeded"/>: out of what it overlaps (<see cref="TuckPush"/>) and back to the near side of a face the
        /// line from the shoulder to it crosses. The step goes the way that points level with the ground, as far as it
        /// takes for its share along the way out to cover it. Zero for a box that is clear, and for one whose way out is
        /// not level enough or not in across the body from the arm's side (<paramref name="__inward"/>,
        /// <see cref="RoomSideShare"/>): a step aside would not clear it.
        /// </summary>
        private Vector3 StepNeeded(Transform __bone, in BoneBox __box, Vector3 __shoulder, Quaternion __pose, Transform __self, Vector3 __up,
            LayerMask __solid, float __gap, Vector3 __inward)
        {
            if (!__box.valid) return Vector3.zero;

            Place(__bone, __box, out Vector3 __centre, out Vector3 __half);
            __centre = __shoulder + __pose * (__centre - __shoulder);
            Quaternion __turn = __pose * __bone.rotation;

            Vector3 __push = TuckPush(__self, __up, __solid, __centre, __half, __turn, __gap);
            if (Crossing(__self, __solid, __shoulder, __centre, out Vector3 __facePoint, out Vector3 __faceNormal) && !IsGround(__faceNormal, __up))
            {
                float __past = Clearance(__centre, __half, __turn, __facePoint, __faceNormal, __gap);
                if (__past > 0f) Combine(ref __push, __faceNormal * __past);
            }

            float __length = __push.magnitude;
            if (__length < 0.0001f) return Vector3.zero;

            Vector3 __level = Vector3.ProjectOnPlane(__push, __up);
            float __levelLength = __level.magnitude;
            if (__levelLength < RoomSideShare * __length) return Vector3.zero;

            Vector3 __way = __level / __levelLength;
            if (Vector3.Dot(__way, __inward) < RoomSideShare) return Vector3.zero;

            // A step of s along the way takes the box s times the way's share along its way out further out of it.
            return __way * (__length * __length / __levelLength);
        }

        /// <summary>
        /// How far, and which way, a box has to go to be out of everything solid it overlaps, the gap to spare, for the
        /// tuck: as <see cref="PushOut"/>, but ground the character can walk on (<see cref="IsGround"/>) is no wall to tuck
        /// in from: a hand that dips into a slope on its forward swing is only lifted out of it, that frame
        /// (<see cref="BendOut"/>). Only what is above the height its arms bend from counts (<see cref="CutLow"/>).
        /// </summary>
        private Vector3 TuckPush(Transform __self, Vector3 __up, LayerMask __solid, Vector3 __centre, Vector3 __half, Quaternion __turn,
            float __gap)
        {
            if (!CutLow(ref __centre, ref __half, __turn)) return Vector3.zero;

            Vector3 __grown = __half + new Vector3(__gap, __gap, __gap);
            int __count = _physics.OverlapBox(__centre, __grown, Overlaps, __turn, __solid, QueryTriggerInteraction.Ignore);
            Vector3 __push = Vector3.zero;
            for (int __i = 0; __i < __count; __i++)
            {
                Collider __other = Overlaps[__i];
                if (!BendsArm(__other, __self)) continue;
                if (!CharacterBodyHull.BoxPenetration(__centre, __grown, __turn, __other, out Vector3 __way, out float __depth)) continue;
                if (IsGround(__way, __up)) continue;

                Combine(ref __push, __way * __depth);
            }

            return __push;
        }

        /// <summary>Whether anything solid is in or near the box round the whole arm, turned by <paramref name="__start"/>, where it is now and at the ends of its swing.</summary>
        private bool AnySolidNearSwing(Arm __arm, Transform __self, Vector3 __shoulder, Quaternion __start, int __poses, Quaternion __toBack,
            Quaternion __toFront, LayerMask __solid, float __gap)
        {
            var __bounds = new Bounds(__shoulder, Vector3.zero);
            for (int __p = 0; __p < __poses; __p++)
            {
                Quaternion __pose = __p == 0 ? __start : __p == 1 ? __start * __toBack : __start * __toFront;
                EncapsulateTurned(ref __bounds, __arm.upper, __arm.upperBox, __shoulder, __pose);
                EncapsulateTurned(ref __bounds, __arm.lower, __arm.lowerBox, __shoulder, __pose);
                EncapsulateTurned(ref __bounds, __arm.hand, __arm.handBox, __shoulder, __pose);
            }

            __bounds.Expand(2f * __gap);
            int __count = _physics.OverlapBox(__bounds.center, __bounds.extents, Overlaps, Quaternion.identity, __solid, QueryTriggerInteraction.Ignore);
            for (int __i = 0; __i < __count; __i++)
            {
                if (BendsArm(Overlaps[__i], __self)) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether <paramref name="__out"/>, a way out of something, is off ground the character can walk up: no further
        /// from its up than the steepest slope it stands on (see <see cref="Solve"/>). False when it was given none.
        /// </summary>
        private static bool IsGround(Vector3 __out, Vector3 __up)
        {
            return _steepestGround > 0f && Vector3.Angle(__out, __up) <= _steepestGround;
        }

        /// <summary>How far the arm reaches from its shoulder, straight: its upper arm and its forearm, as they are now.</summary>
        private static float Reach(Arm __arm)
        {
            return (__arm.lower.position - __arm.upper.position).magnitude + (__arm.hand.position - __arm.lower.position).magnitude;
        }

        /// <summary>
        /// Turns the upper arm and the forearm so the wrist comes to <paramref name="__wristTarget"/>, or as near as the arm
        /// reaches, the elbow bent towards <paramref name="__bendTowards"/>: about its own axis only, when the character's
        /// elbows are hinged and this one has shown its axis (<see cref="BendAtHinge"/>), else any way (<see cref="BendFreely"/>).
        /// Then the hand is turned (<see cref="TurnHand"/>) from <paramref name="__handTurn"/>, the turn it was posed with.
        /// </summary>
        private static void Bend(Arm __arm, Vector3 __wristTarget, Vector3 __bendTowards, Quaternion __handTurn)
        {
            bool __bent = _hingedElbows && __arm.hinge != Vector3.zero
                ? BendAtHinge(__arm, __wristTarget, __bendTowards)
                : BendFreely(__arm, __wristTarget, __bendTowards);
            if (__bent) TurnHand(__arm, __handTurn);
        }

        /// <summary>
        /// Notes the axis the arm's elbow bends about, in the upper arm's space, if the arm as it is posed now is bent enough
        /// to show it (<see cref="HingeShownAbove"/>): square to the upper arm and the forearm both, the way that bends it
        /// further. An elbow bends about one axis, fixed in the upper arm; the forearm's own twist does not move it.
        /// </summary>
        private static void NoteHinge(Arm __arm)
        {
            Vector3 __upper = __arm.lower.position - __arm.upper.position;
            Vector3 __fore = __arm.hand.position - __arm.lower.position;
            if (Vector3.Angle(__upper, __fore) < HingeShownAbove) return;

            __arm.hinge = Quaternion.Inverse(__arm.upper.rotation) * Vector3.Cross(__upper, __fore).normalized;
        }

        /// <summary>
        /// The bend of <see cref="Bend"/> with the elbow bending only about its own axis (<see cref="NoteHinge"/>), as a real
        /// one does: the forearm turns about that axis, the least way that puts the wrist as far from the shoulder as the
        /// target, then the whole arm turns at the shoulder to put the wrist on the target, and about the line from the
        /// shoulder to it to bring the elbow towards <paramref name="__bendTowards"/>. The forearm is never turned over:
        /// as far as the elbow bends, it is turned up or down, and the rest is the shoulder's. False for an arm too short to
        /// bend, left as it was.
        /// </summary>
        private static bool BendAtHinge(Arm __arm, Vector3 __wristTarget, Vector3 __bendTowards)
        {
            Vector3 __shoulder = __arm.upper.position;
            Vector3 __elbow = __arm.lower.position;
            Vector3 __wrist = __arm.hand.position;
            float __upperLength = (__elbow - __shoulder).magnitude;
            float __lowerLength = (__wrist - __elbow).magnitude;

            Vector3 __toTarget = __wristTarget - __shoulder;
            float __distance = __toTarget.magnitude;
            if (__upperLength < 0.0001f || __lowerLength < 0.0001f || __distance < 0.0001f) return false;

            __distance = Mathf.Clamp(__distance, Mathf.Abs(__upperLength - __lowerLength) * FoldMargin, (__upperLength + __lowerLength) * 0.999f);

            // The forearm about the elbow's axis. The wrist goes round a circle about it, and how far the wrist is from the
            // shoulder is then a cosine of the turn: of the two turns that put it at the distance, the smaller.
            Vector3 __axis = __arm.upper.rotation * __arm.hinge;
            Vector3 __fore = __wrist - __elbow;
            Vector3 __foreAlong = __axis * Vector3.Dot(__fore, __axis);
            Vector3 __foreAcross = __fore - __foreAlong;
            Vector3 __fromShoulder = __elbow - __shoulder;
            float __still = Vector3.Dot(__fromShoulder, __foreAlong);
            float __cos = Vector3.Dot(__fromShoulder, __foreAcross);
            float __sin = Vector3.Dot(__fromShoulder, Vector3.Cross(__axis, __foreAcross));
            float __swing = Mathf.Sqrt(__cos * __cos + __sin * __sin);
            if (__swing > 0.0001f)
            {
                float __wanted = (__distance * __distance - __upperLength * __upperLength - __lowerLength * __lowerLength) * 0.5f - __still;
                float __phase = Mathf.Atan2(__sin, __cos) * Mathf.Rad2Deg;
                float __off = Mathf.Acos(Mathf.Clamp(__wanted / __swing, -1f, 1f)) * Mathf.Rad2Deg;
                float __turn = Mathf.DeltaAngle(0f, __phase + __off);
                float __otherTurn = Mathf.DeltaAngle(0f, __phase - __off);
                if (Mathf.Abs(__otherTurn) < Mathf.Abs(__turn)) __turn = __otherTurn;

                __arm.lower.rotation = Quaternion.AngleAxis(__turn, __axis) * __arm.lower.rotation;
            }

            // The whole arm at the shoulder, the wrist onto the line to the target.
            Vector3 __along = __toTarget / __toTarget.magnitude;
            __arm.upper.rotation = Quaternion.FromToRotation(__arm.hand.position - __shoulder, __along) * __arm.upper.rotation;

            // And about that line, the elbow towards where it is asked to go: as far as the elbow stands off the line and the
            // place asked for does, against the upper arm's length. An arm all but straight has its elbow on the line, where
            // which way round it is means nothing for where the arm is and everything for how the forearm is turned: swung
            // round it all the same, the forearm of an arm stretched out to a wrist held far in flipped over and back from
            // one frame to the next.
            Vector3 __elbowNow = Vector3.ProjectOnPlane(__arm.lower.position - __shoulder, __along);
            Vector3 __elbowWanted = Vector3.ProjectOnPlane(__bendTowards - __shoulder, __along);
            float __offLine = Mathf.Sqrt(Mathf.Min(__elbowNow.sqrMagnitude, __elbowWanted.sqrMagnitude)) / __upperLength;
            float __swingShare = Mathf.InverseLerp(SwingFromOffLine, SwingFullOffLine, __offLine);
            if (__swingShare > 0f)
            {
                float __swingRound = Vector3.SignedAngle(__elbowNow, __elbowWanted, __along) * __swingShare;
                __arm.upper.rotation = Quaternion.AngleAxis(__swingRound, __along) * __arm.upper.rotation;
            }

            LimitForearmTwist(__arm);
            return true;
        }

        /// <summary>
        /// Twists the forearm back about its own length, which moves neither the elbow nor the wrist, as far as it is
        /// twisted past <see cref="MostForearmTwist"/> against the least turn that points it as it is now from where it was
        /// posed this frame.
        /// </summary>
        private static void LimitForearmTwist(Arm __arm)
        {
            Vector3 __length = __arm.hand.localPosition;
            Vector3 __pointing = __arm.hand.position - __arm.lower.position;
            if (__length.sqrMagnitude < 0.000001f || __pointing.sqrMagnitude < 0.000001f) return;

            __length.Normalize();
            Quaternion __least = Quaternion.FromToRotation(__arm.posedForearm * __length, __pointing) * __arm.posedForearm;
            Quaternion __off = Quaternion.Inverse(__least) * __arm.lower.rotation;
            float __twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(__off.x, __off.y, __off.z), __length), __off.w) * Mathf.Rad2Deg;
            __twist = Mathf.DeltaAngle(0f, __twist);
            if (Mathf.Abs(__twist) <= MostForearmTwist) return;

            __arm.lower.rotation *= Quaternion.AngleAxis(Mathf.Sign(__twist) * MostForearmTwist - __twist, __length);
        }

        /// <summary>
        /// The bend of <see cref="Bend"/> with the elbow free to bend any way: the elbow is put square to the line from the
        /// shoulder to the target, towards <paramref name="__bendTowards"/>, and the upper arm and then the forearm are
        /// each turned straight at their new places. False for an arm too short to bend, left as it was.
        /// </summary>
        private static bool BendFreely(Arm __arm, Vector3 __wristTarget, Vector3 __bendTowards)
        {
            Vector3 __shoulder = __arm.upper.position;
            Vector3 __elbow = __arm.lower.position;
            Vector3 __wrist = __arm.hand.position;
            float __upperLength = (__elbow - __shoulder).magnitude;
            float __lowerLength = (__wrist - __elbow).magnitude;

            Vector3 __toTarget = __wristTarget - __shoulder;
            float __distance = __toTarget.magnitude;
            if (__upperLength < 0.0001f || __lowerLength < 0.0001f || __distance < 0.0001f) return false;

            Vector3 __along = __toTarget / __distance;
            __distance = Mathf.Clamp(__distance, Mathf.Abs(__upperLength - __lowerLength) * FoldMargin, (__upperLength + __lowerLength) * 0.999f);

            // The elbow goes out square to the line from the shoulder to the wrist, the way it is asked to.
            Vector3 __bend = Vector3.ProjectOnPlane(__bendTowards - __shoulder, __along);
            if (__bend.sqrMagnitude < 0.000001f) __bend = Vector3.ProjectOnPlane(__elbow - __shoulder, __along);
            if (__bend.sqrMagnitude < 0.000001f) __bend = Vector3.ProjectOnPlane(Vector3.down, __along);
            if (__bend.sqrMagnitude < 0.000001f) __bend = Vector3.ProjectOnPlane(Vector3.forward, __along);
            __bend.Normalize();

            float __cos = Mathf.Clamp((__upperLength * __upperLength + __distance * __distance - __lowerLength * __lowerLength) /
                                      (2f * __upperLength * __distance), -1f, 1f);
            float __sin = Mathf.Sqrt(1f - __cos * __cos);
            Vector3 __newElbow = __shoulder + __along * (__upperLength * __cos) + __bend * (__upperLength * __sin);
            Vector3 __newWrist = __shoulder + __along * __distance;

            __arm.upper.rotation = Quaternion.FromToRotation(__elbow - __shoulder, __newElbow - __shoulder) * __arm.upper.rotation;

            Vector3 __elbowNow = __arm.lower.position;
            __arm.lower.rotation = Quaternion.FromToRotation(__arm.hand.position - __elbowNow, __newWrist - __elbowNow) * __arm.lower.rotation;
            return true;
        }

        /// <summary>
        /// Turns the hand of an arm just bent: keeping its turn (a fist thrown at a wall), it has <paramref name="__handTurn"/>,
        /// the turn it was posed with, whatever that does to its wrist; at ease, it turns with its forearm, its wrist as posed;
        /// between the two (<c>handAtEase</c>), between the two.
        /// </summary>
        private static void TurnHand(Arm __arm, Quaternion __handTurn)
        {
            if (__arm.handAtEase <= 0f) __arm.hand.rotation = __handTurn;
            else if (__arm.handAtEase >= 1f) __arm.hand.localRotation = __arm.posedWrist;
            else __arm.hand.rotation = Quaternion.Slerp(__handTurn, __arm.hand.parent.rotation * __arm.posedWrist, __arm.handAtEase);
        }

        /// <summary>
        /// <paramref name="__wristTarget"/>, or the nearest place to it the arm can bend to: no nearer the shoulder than the
        /// forearm and the upper arm folded together reach. One nearer, against a face, is slid along the face, away from
        /// the shoulder, until it is far enough; with no face, moved straight out from the shoulder.
        /// </summary>
        private static Vector3 Reachable(Arm __arm, Vector3 __wristTarget, bool __hasFace, Vector3 __faceNormal)
        {
            Vector3 __shoulder = __arm.upper.position;
            Vector3 __elbow = __arm.lower.position;
            Vector3 __wrist = __arm.hand.position;
            float __nearest = Mathf.Abs((__elbow - __shoulder).magnitude - (__wrist - __elbow).magnitude) * FoldMargin;

            Vector3 __fromShoulder = __wristTarget - __shoulder;
            if (__fromShoulder.sqrMagnitude >= __nearest * __nearest) return __wristTarget;

            if (!__hasFace)
            {
                Vector3 __way = __fromShoulder.sqrMagnitude > 0.000001f ? __fromShoulder.normalized : (__wrist - __shoulder).normalized;
                return __shoulder + __way * __nearest;
            }

            // How far off the face's plane the shoulder is stays as it is; the rest is made up along the face.
            float __off = Vector3.Dot(__fromShoulder, __faceNormal);
            Vector3 __across = __fromShoulder - __faceNormal * __off;
            if (__across.sqrMagnitude < 0.000001f) __across = Vector3.ProjectOnPlane(__wrist - __shoulder, __faceNormal);
            if (__across.sqrMagnitude < 0.000001f) __across = Vector3.ProjectOnPlane(Vector3.down, __faceNormal);
            if (__across.sqrMagnitude < 0.000001f) return __wristTarget;

            float __acrossLength = Mathf.Sqrt(Mathf.Max(0f, __nearest * __nearest - __off * __off));
            return __shoulder + __faceNormal * __off + __across.normalized * __acrossLength;
        }

        /// <summary>
        /// How far, and which way, the elbow has to go to take the upper arm and the forearm out of the face and out of
        /// whatever they overlap. Zero when they are clear.
        /// </summary>
        private Vector3 ElbowPush(Arm __arm, Transform __self, LayerMask __solid, float __gap, bool __hasFace, Vector3 __facePoint,
            Vector3 __faceNormal)
        {
            Vector3 __push = BoxPush(__arm.upper, __arm.upperElbow, __self, __solid, __gap, __hasFace, __facePoint, __faceNormal);
            Combine(ref __push, BoxPush(__arm.lower, __arm.lowerElbow, __self, __solid, __gap, __hasFace, __facePoint, __faceNormal));
            return __push;
        }

        /// <summary>
        /// How far, and which way, one of a bone's boxes has to go to be out of the face and out of whatever it overlaps.
        /// Zero when it is clear.
        /// </summary>
        private Vector3 BoxPush(Transform __bone, in BoneBox __box, Transform __self, LayerMask __solid, float __gap, bool __hasFace,
            Vector3 __facePoint, Vector3 __faceNormal)
        {
            if (!__box.valid) return Vector3.zero;

            Place(__bone, __box, out Vector3 __centre, out Vector3 __half);
            Quaternion __turn = __bone.rotation;

            Vector3 __need = Vector3.zero;
            if (__hasFace)
            {
                float __past = Clearance(__centre, __half, __turn, __facePoint, __faceNormal, __gap);
                if (__past > 0f) __need = __faceNormal * __past;
            }

            return __need + PushOut(__self, __solid, __centre + __need, __half, __turn, __gap, __hasFace, __faceNormal);
        }

        /// <summary>
        /// How far, and which way, a box at this pose has to go to be out of everything it overlaps, the shortest way out of
        /// each, with <paramref name="__gap"/> to spare. A way out that points back into the face the arm crossed is from the
        /// far side of something thin (the inside of a pipe), and is left out. Zero when it overlaps nothing.
        /// </summary>
        private Vector3 PushOut(Transform __self, LayerMask __solid, Vector3 __centre, Vector3 __half, Quaternion __turn, float __gap,
            bool __hasFace, Vector3 __faceNormal)
        {
            // Only as much of the box as is above the height its arms bend from.
            if (!CutLow(ref __centre, ref __half, __turn)) return Vector3.zero;

            Vector3 __grown = __half + new Vector3(__gap, __gap, __gap);
            int __count = _physics.OverlapBox(__centre, __grown, Overlaps, __turn, __solid, QueryTriggerInteraction.Ignore);
            Vector3 __push = Vector3.zero;

            for (int __i = 0; __i < __count; __i++)
            {
                Collider __other = Overlaps[__i];
                if (!BendsArm(__other, __self)) continue;
                if (!CharacterBodyHull.BoxPenetration(__centre, __grown, __turn, __other, out Vector3 __way, out float __depth)) continue;
                if (__hasFace && Vector3.Dot(__way, __faceNormal) < AgainstFace) continue;

                Combine(ref __push, __way * __depth);
            }

            return __push;
        }

        /// <summary>Adds to <paramref name="__push"/> only what it does not already give along <paramref name="__need"/>.</summary>
        private static void Combine(ref Vector3 __push, Vector3 __need)
        {
            float __needed = __need.magnitude;
            if (__needed < 0.000001f) return;

            Vector3 __way = __need / __needed;
            float __given = Vector3.Dot(__push, __way);
            if (__given < __needed) __push += __way * (__needed - __given);
        }

        /// <summary>
        /// Where the line from <paramref name="__from"/> to <paramref name="__to"/> first crosses a solid face, through its
        /// front or its back, and the face's way out, turned to face back along the line. False when it crosses none.
        /// </summary>
        private bool Crossing(Transform __self, LayerMask __solid, Vector3 __from, Vector3 __to, out Vector3 __point, out Vector3 __normal)
        {
            __point = Vector3.zero;
            __normal = Vector3.zero;

            Vector3 __way = __to - __from;
            float __length = __way.magnitude;
            if (__length < 0.0001f) return false;
            __way /= __length;

            int __count = _physics.Raycast(__from, __way, Hits, __length, __solid, QueryTriggerInteraction.Ignore);
            float __nearest = float.MaxValue;
            for (int __i = 0; __i < __count; __i++)
            {
                RaycastHit __hit = Hits[__i];
                if (__hit.distance >= __nearest || !BendsArm(__hit.collider, __self)) continue;

                // A face crossed lower than its arms bend from: the top of something low.
                if (_lowHeight > 0f && Vector3.Dot(__hit.point - _lowFrom, _lowUp) < _lowHeight) continue;

                __nearest = __hit.distance;
                __point = __hit.point;
                __normal = Vector3.Dot(__hit.normal, __way) > 0f ? -__hit.normal : __hit.normal;
            }

            return __nearest < float.MaxValue;
        }

        /// <summary>Whether anything solid is in or near the box round the whole arm.</summary>
        private bool AnySolidNear(Arm __arm, Transform __self, LayerMask __solid, float __gap)
        {
            var __bounds = new Bounds(__arm.upper.position, Vector3.zero);
            Encapsulate(ref __bounds, __arm.upper, __arm.upperBox);
            Encapsulate(ref __bounds, __arm.lower, __arm.lowerBox);
            Encapsulate(ref __bounds, __arm.hand, __arm.handBox);
            __bounds.Expand(2f * __gap);

            int __count = _physics.OverlapBox(__bounds.center, __bounds.extents, Overlaps, Quaternion.identity, __solid, QueryTriggerInteraction.Ignore);
            for (int __i = 0; __i < __count; __i++)
            {
                if (BendsArm(Overlaps[__i], __self)) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether <paramref name="__other"/> bends this character's arms: something that bends an arm at all (see
        /// <see cref="Bends"/>) and reaches above the height its arms bend from. What stands wholly lower is for its legs.
        /// </summary>
        private static bool BendsArm(Collider __other, Transform __self)
        {
            if (!Bends(__other, __self)) return false;
            if (_lowHeight <= 0f) return true;

            // The highest its bounds reach above the feet, along the character's up.
            Bounds __bounds = __other.bounds;
            Vector3 __extents = __bounds.extents;
            float __top = Vector3.Dot(__bounds.center - _lowFrom, _lowUp) +
                          Mathf.Abs(_lowUp.x) * __extents.x + Mathf.Abs(_lowUp.y) * __extents.y + Mathf.Abs(_lowUp.z) * __extents.z;
            return __top > _lowHeight;
        }

        /// <summary>
        /// Cuts a box at the height the character's arms bend from, so that only what is above it is looked at: a box
        /// reaching lower is shortened from its low end, along whichever of its own axes is nearest upright, until its
        /// lowest point is at that height. False for a box with nothing left above it. Left as it is with no such height.
        /// </summary>
        private static bool CutLow(ref Vector3 __centre, ref Vector3 __half, Quaternion __turn)
        {
            if (_lowHeight <= 0f) return true;

            Vector3 __x = __turn * Vector3.right;
            Vector3 __y = __turn * Vector3.up;
            Vector3 __z = __turn * Vector3.forward;
            float __upX = Vector3.Dot(__x, _lowUp);
            float __upY = Vector3.Dot(__y, _lowUp);
            float __upZ = Vector3.Dot(__z, _lowUp);

            float __middle = Vector3.Dot(__centre - _lowFrom, _lowUp);
            float __reach = Mathf.Abs(__upX) * __half.x + Mathf.Abs(__upY) * __half.y + Mathf.Abs(__upZ) * __half.z;
            if (__middle - __reach >= _lowHeight) return true;
            if (__middle + __reach <= _lowHeight) return false;

            int __axis = Mathf.Abs(__upX) >= Mathf.Abs(__upY) && Mathf.Abs(__upX) >= Mathf.Abs(__upZ) ? 0
                : Mathf.Abs(__upY) >= Mathf.Abs(__upZ) ? 1 : 2;
            float __rise = __axis == 0 ? __upX : __axis == 1 ? __upY : __upZ;
            Vector3 __along = __axis == 0 ? __x : __axis == 1 ? __y : __z;

            // How much comes off its low end, along that axis, for its lowest point to come up to the height.
            float __off = (_lowHeight - (__middle - __reach)) / Mathf.Abs(__rise);
            if (__off >= 2f * __half[__axis]) return false;

            __half[__axis] -= __off * 0.5f;
            __centre += __along * (Mathf.Sign(__rise) * __off * 0.5f);
            return true;
        }

        /// <summary>As <see cref="Encapsulate"/>, with the arm turned by <paramref name="__pose"/> about <paramref name="__shoulder"/>.</summary>
        private static void EncapsulateTurned(ref Bounds __bounds, Transform __bone, in BoneBox __box, Vector3 __shoulder, Quaternion __pose)
        {
            if (!__box.valid) return;

            Place(__bone, __box, out Vector3 __centre, out Vector3 __half);
            __centre = __shoulder + __pose * (__centre - __shoulder);
            Quaternion __turn = __pose * __bone.rotation;
            Vector3 __x = __turn * Vector3.right * __half.x;
            Vector3 __y = __turn * Vector3.up * __half.y;
            Vector3 __z = __turn * Vector3.forward * __half.z;
            var __extents = new Vector3(Mathf.Abs(__x.x) + Mathf.Abs(__y.x) + Mathf.Abs(__z.x),
                Mathf.Abs(__x.y) + Mathf.Abs(__y.y) + Mathf.Abs(__z.y),
                Mathf.Abs(__x.z) + Mathf.Abs(__y.z) + Mathf.Abs(__z.z));
            __bounds.Encapsulate(new Bounds(__centre, __extents * 2f));
        }

        private static void Encapsulate(ref Bounds __bounds, Transform __bone, in BoneBox __box)
        {
            if (!__box.valid) return;

            Place(__bone, __box, out Vector3 __centre, out Vector3 __half);
            Quaternion __turn = __bone.rotation;
            Vector3 __x = __turn * Vector3.right * __half.x;
            Vector3 __y = __turn * Vector3.up * __half.y;
            Vector3 __z = __turn * Vector3.forward * __half.z;
            var __extents = new Vector3(Mathf.Abs(__x.x) + Mathf.Abs(__y.x) + Mathf.Abs(__z.x),
                Mathf.Abs(__x.y) + Mathf.Abs(__y.y) + Mathf.Abs(__z.y),
                Mathf.Abs(__x.z) + Mathf.Abs(__y.z) + Mathf.Abs(__z.z));
            __bounds.Encapsulate(new Bounds(__centre, __extents * 2f));
        }

        /// <summary>Where a bone's box is in the world now: its middle, and half its size with the bone's scale.</summary>
        private static void Place(Transform __bone, in BoneBox __box, out Vector3 __centre, out Vector3 __half)
        {
            __centre = __bone.TransformPoint(__box.centre);
            Vector3 __scale = __bone.lossyScale;
            __half = new Vector3(Mathf.Abs(__box.half.x * __scale.x), Mathf.Abs(__box.half.y * __scale.y), Mathf.Abs(__box.half.z * __scale.z));
        }

        /// <summary>
        /// How far a box has to go along <paramref name="__normal"/> to be on its side of the face through
        /// <paramref name="__point"/>, <paramref name="__gap"/> off it. 0 or less for one that already is.
        /// </summary>
        private static float Clearance(Vector3 __centre, Vector3 __half, Quaternion __turn, Vector3 __point, Vector3 __normal, float __gap)
        {
            return Support(__half, __turn, __normal) + __gap - Vector3.Dot(__centre - __point, __normal);
        }

        /// <summary>How far a box reaches from its middle along <paramref name="__direction"/>, a direction of length 1.</summary>
        private static float Support(Vector3 __half, Quaternion __turn, Vector3 __direction)
        {
            Vector3 __local = Quaternion.Inverse(__turn) * __direction;
            return Mathf.Abs(__local.x) * __half.x + Mathf.Abs(__local.y) * __half.y + Mathf.Abs(__local.z) * __half.z;
        }

        /// <summary>
        /// Whether <paramref name="__other"/> is something solid of the level: not a trigger, not part of the character itself,
        /// and not part of any robot, whose body a fist meets by the punch shapes, not by its colliders (a parked robot's
        /// climbing shell stands well out of its drawn body). What bends an arm or the back is this, less soft scenery (see
        /// <see cref="Bends"/>).
        /// </summary>
        internal static bool IsInTheWay(Collider __other, Transform __self)
        {
            if (__other == null || __other.isTrigger || CharacterBodyHull.IsProbe(__other)) return false;
            if (__self != null && __other.transform.IsChildOf(__self)) return false;
            if (__other.gameObject.layer == OctoRobot.DrawnBodyLayer) return OctoRobot.IsRobotBody(__other);

            if (!RobotParts.TryGetValue(__other, out bool __robotPart))
            {
                __robotPart = __other.GetComponentInParent<OctoRobot>(true) != null;
                RobotParts[__other] = __robotPart;
            }

            return !__robotPart;
        }

        /// <summary>
        /// Whether <paramref name="__other"/> bends an arm, or the back (see <see cref="CharacterLeanGuard"/>): something solid
        /// of the level (<see cref="IsInTheWay"/>) that is not soft scenery they go through, such as seaweed (see
        /// <see cref="OctoRobotSoftScenery"/>).
        /// </summary>
        internal static bool Bends(Collider __other, Transform __self)
        {
            return IsInTheWay(__other, __self) && !OctoRobotSoftScenery.Holds(__other);
        }

        #endregion
    }
}
