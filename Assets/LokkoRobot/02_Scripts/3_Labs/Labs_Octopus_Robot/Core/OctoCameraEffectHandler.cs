using Unity.Cinemachine;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The camera effects of the Octopus Robot level, after the project's CameraEffectHandler: it listens for what
    /// happens in the level and moves the camera to suit, with its settings on this component. So far, the robots'
    /// punches, between the player's robot and the NPC robots, the blows of the player's robot's hammer, and their
    /// bodies hitting the ground:
    /// <list type="bullet">
    /// <item>The player's robot lands a punch: the camera is knocked towards where it landed and swings back past
    /// where it was before it settles, as CameraEffectHandler's super punch shake does; it tightens in for an
    /// instant, rolls a little towards the blow and shakes; the screen flashes and its colours split.</item>
    /// <item>A blow of the hammer the player's robot holds lands (see OctoRobotHammer), on anything: a red robot, a
    /// pogo, a character on foot, someone on a wall. All of the above with HAMMER HIT SETTINGS, in place of the
    /// punch's: knocked further and for longer, shaken harder, tightened in and rolled more, for the hammer's
    /// weight. With Finishing Blow Different on, the blow that destroys a robot gets the finishing blow's trauma,
    /// kicks and screen, with the hammer's knock.</item>
    /// <item>An NPC robot's punch lands on the player's robot: the camera is shaken about at random for a moment, as
    /// CameraEffectHandler's robot boss shake does, knocked along the blow, widens, rolls and shakes harder; the
    /// screen's corners go red.</item>
    /// <item>The punch that destroys a robot, either way: all of that, bigger, and longer, with Finishing Blow
    /// Different on; with it off, the same as any other punch that lands.</item>
    /// <item>A punch that is shrugged off: a small shake.</item>
    /// <item>A destroyed robot's body slams into the ground (its death slam): the camera drops and bounces up and
    /// down, rocking a little, less the further the slam is from it. An NPC robot's blast at the end of its charge-up
    /// (OctoRobotChargeUp) bounces it the same way.</item>
    /// <item>The hammer's power slam comes down (OctoRobotHammerSlam): the camera drops and bounces as for a death slam,
    /// by its own settings (POWER SLAM SETTINGS), and shakes hard, with as much trauma as a finishing blow. In full for
    /// the player's robot's own slam; another robot's fades with the distance.</item>
    /// <item>The player's robot jumps, and lands from a jump or a fall (OctoRobotJumpEffects): the camera is shaken
    /// about for a moment, a little on take-off and harder on landing, and on landing the screen's colours split and
    /// the picture wobbles, as the Coop Robot's do.</item>
    /// <item>The player's robot glides on its jetpack (OctoRobotJetpack): the lens widens as it takes off (with Widen Field
    /// Of View on), as OctopusRobotPilot pulls the camera back, and the camera takes a little trauma as the jetpack fires
    /// up and as it runs dry. Their numbers are on the jetpack's settings (Camera tab).</item>
    /// </list>
    /// <para>
    /// The shake is a "trauma" one: every blow adds trauma, which drains away over time, and the camera turns about
    /// its own axes by the square of it, following smooth noise. Turning, unlike moving, looks the same however far the
    /// camera is from what it follows, which at the robots' size is a long way.
    /// </para>
    /// <para>
    /// It goes on the Cinemachine virtual camera that the octopus's camera script drives (KccCineCamera in the
    /// Octopus Robot level), as one of its extensions. The shake is added to the camera Cinemachine works out from
    /// that virtual camera, after its noise stage, and is never written to the virtual camera's own transform,
    /// which the octopus's camera script sets every frame. CameraEffectHandler moves its camera's framing instead;
    /// the octopus's camera has none. The screen effects are played through <see cref="OctoScreenPulse"/>.
    /// </para>
    /// </summary>
    [AddComponentMenu("Octopus Robot/Octo Camera Effect Handler")]
    [TypeInfoBox("Shakes this virtual camera when the robots' punches land: the player's robot landing one, and an " +
                 "NPC robot landing one on it; when the player's robot's hammer lands a blow on anything, or comes down " +
                 "in a power slam; when a destroyed robot's body slams into the ground; and as the player's robot jumps " +
                 "and lands. Limits are in metres across and up the screen; turns are in degrees.")]
    public class OctoCameraEffectHandler : CinemachineExtension
    {
        #region [ ===== Inspector Fields ===== ]

        [FoldoutGroup("GENERAL"), SerializeField]
        [Tooltip("On: the limits below are for a robot as built, and are multiplied by the Size of the robot in " +
                 "question, as the camera's distance is. Off: they are metres as they stand.")]
        private bool _scaleWithRobotSize = true;

        [FoldoutGroup("GENERAL"), SerializeField]
        [Tooltip("On: the shakes run on real time, so a hit stop does not slow them down. Off: on game time, as " +
                 "CameraEffectHandler's do, so they play in slow motion during a hit stop.")]
        private bool _useUnscaledTime = true;

        [FoldoutGroup("GENERAL"), SerializeField, MinValue(0)]
        [SuffixLabel("s", true)]
        [Tooltip("How long the field of view and roll kicks of a landed punch or hammer blow, or of the player's robot " +
                 "being punched, take to spring back, in seconds. A finishing blow's have their own (FINISHING BLOW SETTINGS).")]
        private float _kickTime = 0.4f;

        [FoldoutGroup("TRAUMA SHAKE"), SerializeField, MinValue(0)]
        [Tooltip("How far the camera turns up, down and to the sides at full trauma, in degrees. Every blow adds " +
                 "trauma; the camera shakes by the square of it, so a light blow is a tremor and a heavy one a jolt.")]
        private float _traumaMaxTurn = 2.5f;

        [FoldoutGroup("TRAUMA SHAKE"), SerializeField, MinValue(0)]
        [Tooltip("And how far it rolls at full trauma, in degrees.")]
        private float _traumaMaxRoll = 3f;

        [FoldoutGroup("TRAUMA SHAKE"), SerializeField, MinValue(0)]
        [Tooltip("How fast it shakes: about how many times a second it changes direction.")]
        private float _traumaFrequency = 18f;

        [FoldoutGroup("TRAUMA SHAKE"), SerializeField, MinValue(0)]
        [Tooltip("How much trauma drains away each second: at 2, a blow at full trauma has died away in half a second.")]
        private float _traumaRecovery = 2f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField]
        [Tooltip("How far across the screen the camera is knocked towards where the player's robot's punch landed, " +
                 "at most. CameraEffectHandler's Super Punch Camera Shake X Limit.")]
        private float _punchLandedCameraShakeXLimit = 1.5f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField]
        [Tooltip("And how far up or down. CameraEffectHandler's Super Punch Camera Shake Y Limit.")]
        private float _punchLandedCameraShakeYLimit = 1.5f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField]
        [Tooltip("How long the knock lasts, there and back, in seconds.")]
        private float _punchLandedCameraShakeDuration = 0.25f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField]
        [Tooltip("How far it swings past rest on the way back: 0 for no swing past.")]
        private float _punchLandedShakeOvershootStrength = 1.7f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField, Range(0.05f, 0.9f)]
        [Tooltip("The share of the duration spent knocking out; the rest is the way back.")]
        private float _punchLandedShakeOutRatio = 0.125f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField, Range(0f, 1f)]
        [Tooltip("The trauma it adds to the shake above (TRAUMA SHAKE).")]
        private float _punchLandedTrauma = 0.45f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField]
        [Tooltip("How much the field of view changes for an instant, in degrees, and springs back: below 0 tightens " +
                 "in on the blow.")]
        private float _punchLandedFovKick = -3f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How far it rolls towards the side the blow landed on, in degrees, and springs back.")]
        private float _punchLandedRollKick = 2f;

        [FoldoutGroup("PUNCH LANDED SETTINGS"), SerializeField, HideLabel]
        [Title("Screen", bold: false)]
        private OctoScreenPulseSettings _punchLandedScreen = new OctoScreenPulseSettings
        {
            duration = 0.3f,
            chromaticAberration = 0.6f,
            vignette = 0.25f,
            vignetteColor = Color.black,
            exposureFlash = 0.3f,
            exposureFlashTime = 0.05f,
            saturation = -25f,
        };

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField]
        [Tooltip("How far across the screen the camera is knocked towards where a blow of the player's robot's hammer " +
                 "landed, at most: on a red robot, a pogo or anything else. A hammer blow gets these settings in place of " +
                 "PUNCH LANDED SETTINGS; the knock swings back past rest as a punch's does (Punch Landed Shake Overshoot " +
                 "Strength and Out Ratio).")]
        private float _hammerHitCameraShakeXLimit = 2.5f;

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField]
        [Tooltip("And how far up or down.")]
        private float _hammerHitCameraShakeYLimit = 2.5f;

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField]
        [Tooltip("How long the knock lasts, there and back, in seconds: longer than a punch's, for the hammer's weight.")]
        private float _hammerHitCameraShakeDuration = 0.35f;

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField, Range(0f, 1f)]
        [Tooltip("The trauma it adds to the shake above (TRAUMA SHAKE).")]
        private float _hammerHitTrauma = 0.7f;

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField]
        [Tooltip("How much the field of view changes for an instant, in degrees, and springs back: below 0 tightens " +
                 "in on the blow.")]
        private float _hammerHitFovKick = -5f;

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How far it rolls towards the side the blow landed on, in degrees, and springs back.")]
        private float _hammerHitRollKick = 3f;

        [FoldoutGroup("HAMMER HIT SETTINGS"), SerializeField, HideLabel]
        [Title("Screen", bold: false)]
        private OctoScreenPulseSettings _hammerHitScreen = new OctoScreenPulseSettings
        {
            duration = 0.35f,
            chromaticAberration = 0.8f,
            vignette = 0.3f,
            vignetteColor = Color.black,
            exposureFlash = 0.6f,
            exposureFlashTime = 0.05f,
            saturation = -30f,
        };

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField]
        [Tooltip("How far across the screen the camera is shaken when an NPC robot's punch lands on the player's " +
                 "robot, at most. CameraEffectHandler's Robot Camera Shake X Limit.")]
        private float _punchedCameraShakeXLimit = 3f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField]
        [Tooltip("And how far up or down. CameraEffectHandler's Robot Camera Shake Y Limit.")]
        private float _punchedCameraShakeYLimit = 3f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField]
        [Tooltip("How often the shake picks a new spot to head for, in seconds. Below a frame, it picks one every " +
                 "frame. CameraEffectHandler's Robot Camera Shake Interval.")]
        private float _punchedCameraShakeInterval = 0.0075f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField]
        [Tooltip("How long the shake lasts, in seconds. CameraEffectHandler's Robot Camera Shake Duration.")]
        private float _punchedCameraShakeDuration = 0.3f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How far the camera is knocked along the blow, the way the player's robot is pushed, across and up " +
                 "the screen, at most. It goes out and back as the punch landed knock does.")]
        private float _punchedKnockLimit = 2.5f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField, Range(0f, 1f)]
        [Tooltip("The trauma it adds to the shake above (TRAUMA SHAKE).")]
        private float _punchedTrauma = 0.75f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField]
        [Tooltip("How much the field of view changes for an instant, in degrees, and springs back: above 0 widens, " +
                 "as if thrown back.")]
        private float _punchedFovKick = 5f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How far it rolls with the blow, in degrees, and springs back.")]
        private float _punchedRollKick = 4f;

        [FoldoutGroup("PUNCHED SETTINGS"), SerializeField, HideLabel]
        [Title("Screen", bold: false)]
        private OctoScreenPulseSettings _punchedScreen = new OctoScreenPulseSettings
        {
            duration = 0.45f,
            chromaticAberration = 1f,
            vignette = 0.45f,
            vignetteColor = new Color(0.55f, 0f, 0f),
            saturation = -45f,
        };

        [FoldoutGroup("FINISHING BLOW SETTINGS"), SerializeField]
        [LabelText("Finishing Blow Different")]
        [Tooltip("On: the punch that destroys a robot, landed by the player's robot or on it, gets the camera and " +
                 "screen effects set below: bigger, and longer. Off: it gets the same as any punch that lands (PUNCH " +
                 "LANDED SETTINGS, or PUNCHED SETTINGS when it lands on the player's robot), and the settings below are " +
                 "not used.")]
        private bool _finishingDifferent = true;

        [FoldoutGroup("FINISHING BLOW SETTINGS"), SerializeField, Range(0f, 1f)]
        [ShowIf(nameof(_finishingDifferent))]
        [Tooltip("The trauma the punch that destroys a robot adds, landed by the player's robot or on it.")]
        private float _finishingTrauma = 1f;

        [FoldoutGroup("FINISHING BLOW SETTINGS"), SerializeField]
        [ShowIf(nameof(_finishingDifferent))]
        [Tooltip("How much the field of view changes for it, in degrees, and springs back.")]
        private float _finishingFovKick = -7f;

        [FoldoutGroup("FINISHING BLOW SETTINGS"), SerializeField, MinValue(0)]
        [ShowIf(nameof(_finishingDifferent))]
        [Tooltip("How long the field of view and roll kicks take to spring back, for it, in seconds. The other " +
                 "blows' have their own (Kick Time, GENERAL).")]
        private float _finishingKickTime = 0.8f;

        [FoldoutGroup("FINISHING BLOW SETTINGS"), SerializeField, HideLabel]
        [ShowIf(nameof(_finishingDifferent))]
        [Title("Screen", bold: false)]
        private OctoScreenPulseSettings _finishingScreen = new OctoScreenPulseSettings
        {
            duration = 0.8f,
            chromaticAberration = 1f,
            vignette = 0.4f,
            vignetteColor = Color.black,
            exposureFlash = 0.8f,
            exposureFlashTime = 0.06f,
            saturation = -60f,
        };

        [FoldoutGroup("BLOCKED SETTINGS"), SerializeField, Range(0f, 1f)]
        [Tooltip("The trauma a punch shrugged off adds, thrown by the player's robot or at it.")]
        private float _blockedTrauma = 0.2f;

        [FoldoutGroup("BLOCKED SETTINGS"), SerializeField, HideLabel]
        [Title("Screen", bold: false)]
        private OctoScreenPulseSettings _blockedScreen = new OctoScreenPulseSettings
        {
            duration = 0.15f,
            chromaticAberration = 0.3f,
            vignetteColor = Color.black,
        };

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField]
        [Tooltip("How far up and down the camera bounces when a destroyed robot's body slams into the ground, at " +
                 "most. It drops first, as if the ground had dropped under it.")]
        private float _groundSlamCameraShakeYLimit = 1.6f;

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField]
        [Tooltip("And how far across the screen it rocks, at most, at half the speed of the bounce.")]
        private float _groundSlamCameraShakeXLimit = 0.4f;

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField]
        [Tooltip("How long it lasts, in seconds, dying away to nothing.")]
        private float _groundSlamCameraShakeDuration = 0.6f;

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How many times a second it bounces.")]
        private float _groundSlamCameraShakeFrequency = 8f;

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("Within this distance of the camera, a slam shakes it in full: metres for a robot as built, " +
                 "multiplied by the robot's Size like the limits are.")]
        private float _groundSlamFullShakeDistance = 40f;

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("Beyond this distance, a slam does not shake the camera at all; in between, the shake fades out " +
                 "with the distance. Measured as the one above.")]
        private float _groundSlamNoShakeDistance = 160f;

        [FoldoutGroup("GROUND SLAM SETTINGS"), SerializeField, Range(0f, 1f)]
        [Tooltip("A robot knocked back into a wall hard enough to slam into it (its settings' Slams Into Walls) bounces the " +
                 "camera the same way, fading with the distance the same way, at this share of a body hitting the ground. " +
                 "When it is the player's robot, the camera also shakes as for a shrugged-off punch. 0 for none.")]
        private float _wallSlamShare = 0.7f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField]
        [Tooltip("How far up and down the camera bounces when the hammer's power slam comes down (see OctoRobotHammerSlam), " +
                 "at most. It drops first, as if the ground had dropped under it.")]
        private float _powerSlamCameraShakeYLimit = 2.4f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField]
        [Tooltip("And how far across the screen it rocks, at most, at half the speed of the bounce.")]
        private float _powerSlamCameraShakeXLimit = 0.6f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How long it lasts, in seconds, dying away to nothing. 0: no shake for a power slam.")]
        private float _powerSlamCameraShakeDuration = 0.6f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("How many times a second it bounces.")]
        private float _powerSlamCameraShakeFrequency = 8f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField, Range(0f, 1f)]
        [Tooltip("The trauma it adds to the shake (TRAUMA SHAKE): the camera turns and rolls hard and dies down, on top of " +
                 "the bounce. 1, the most there is, is a finishing blow's. 0 for the bounce alone.")]
        private float _powerSlamTrauma = 1f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("Within this distance of the camera, where the hammer came down, another robot's power slam shakes it in " +
                 "full: metres for a robot as built, multiplied by the robot's Size like the limits are. The player's " +
                 "robot's own slam always shakes it in full.")]
        private float _powerSlamFullShakeDistance = 40f;

        [FoldoutGroup("POWER SLAM SETTINGS"), SerializeField, MinValue(0)]
        [Tooltip("Beyond this distance, another robot's power slam does not shake the camera at all; in between, the shake " +
                 "fades out with the distance. Measured as the one above.")]
        private float _powerSlamNoShakeDistance = 160f;

        [FoldoutGroup("JUMP SETTINGS"), SerializeField]
        [Tooltip("How far across the screen the camera is shaken as the player's robot jumps, at most. The Coop " +
                 "Robot's Jump Camera Shake X Limit, which on this camera looks as big on the screen as it does there.")]
        private float _jumpCameraShakeXLimit = 2f;

        [FoldoutGroup("JUMP SETTINGS"), SerializeField]
        [Tooltip("And how far up or down. The Coop Robot's Jump Camera Shake Y Limit.")]
        private float _jumpCameraShakeYLimit = 2f;

        [FoldoutGroup("JUMP SETTINGS"), SerializeField]
        [Tooltip("How often the shake picks a new spot to head for, in seconds. Below a frame, it picks one every " +
                 "frame. The Coop Robot's Jump Camera Shake Interval.")]
        private float _jumpCameraShakeInterval = 0.0075f;

        [FoldoutGroup("JUMP SETTINGS"), SerializeField]
        [Tooltip("How long the shake lasts, in seconds. The Coop Robot's Jump Camera Shake Duration.")]
        private float _jumpCameraShakeDuration = 0.15f;

        [FoldoutGroup("LANDING SETTINGS"), SerializeField]
        [Tooltip("How far across the screen the camera is shaken as the player's robot lands from a jump or a fall, at " +
                 "most. The Coop Robot's Land Camera Shake X Limit.")]
        private float _landingCameraShakeXLimit = 5f;

        [FoldoutGroup("LANDING SETTINGS"), SerializeField]
        [Tooltip("And how far up or down. The Coop Robot's Land Camera Shake Y Limit.")]
        private float _landingCameraShakeYLimit = 5f;

        [FoldoutGroup("LANDING SETTINGS"), SerializeField]
        [Tooltip("How often the shake picks a new spot to head for, in seconds. The Coop Robot's Land Camera Shake " +
                 "Interval.")]
        private float _landingCameraShakeInterval = 0.0075f;

        [FoldoutGroup("LANDING SETTINGS"), SerializeField]
        [Tooltip("How long the shake lasts, in seconds. The Coop Robot's Land Camera Shake Duration.")]
        private float _landingCameraShakeDuration = 0.15f;

        [FoldoutGroup("LANDING SETTINGS"), SerializeField, HideLabel]
        [Title("Screen", "The Coop Robot's landing feedback (ApexFallFeedback): the colours split and the picture wobbles", bold: false)]
        private OctoScreenPulseSettings _landingScreen = new OctoScreenPulseSettings
        {
            duration = 0.4f,
            lensDistortion = 25f,
            lensCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.25f, -1f), new Keyframe(0.35f, 0.7f),
                new Keyframe(0.4f, -0.7f), new Keyframe(0.6f, 0.3f), new Keyframe(0.65f, -0.3f), new Keyframe(0.8f, 0.1f),
                new Keyframe(0.85f, -0.1f), new Keyframe(1f, 0f)),
            chromaticAberration = 2.4f,
            chromaticCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f)),
        };

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How quickly the random shake moves towards the spot it has picked, a rate per second. As CameraEffectHandler's.</summary>
        private const float JitterFollowRate = 10f;

        /// <summary>The share of a field of view or roll kick spent going out; the rest is the spring back.</summary>
        private const float KickOutShare = 0.08f;

        /// <summary>How far the field of view and roll kicks swing past rest on the way back.</summary>
        private const float KickOvershoot = 1.2f;

        /// <summary>How far the hammer aim's shoulder shift stays from a wall in its way, in metres at Size 1. The
        /// shift is cut short there, so the camera never ends up inside a wall or behind it.</summary>
        private const float AimWallMargin = 0.5f;

        /// <summary>How quickly the lens widens for a dash and narrows again, in seconds (the smoothing time of a critically damped spring).</summary>
        private const float DashWidenTime = 0.08f;

        #endregion

        #region [ ===== Private State ===== ]

        // The knock: when it started (below 0 when there is none), how long it lasts, how far it swings back past
        // rest, the share spent going out, and the furthest it goes, across and up the screen, in metres.
        private float _knockStartedAt = -1f;
        private float _knockDuration;
        private float _knockOvershoot;
        private float _knockOutShare;
        private Vector2 _knockPeak;

        // The random shake: until when, how far it may go, how often it picks a spot, and where it is and is heading.
        private float _jitterUntil = -1f;
        private Vector2 _jitterLimit;
        private float _jitterInterval;
        private float _jitterTimer;
        private Vector2 _jitterTarget;
        private Vector2 _jitterOffset;

        // The ground slam's bounce: when it started (below 0 when there is none), how far it goes up and down and
        // across, already faded for the distance, how long it lasts and how fast it bounces.
        private float _slamStartedAt = -1f;
        private Vector2 _slamPeak;
        private float _slamDuration;
        private float _slamFrequency;

        // The trauma shake, and where in its noise it is.
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [ProgressBar(0, 1)]
        private float _trauma;
        private float _noiseTime;

        // The field of view and roll kicks: when they started (below 0 when there are none), how long they take, and
        // the furthest each goes.
        private float _kickStartedAt = -1f;
        private float _kickDuration;
        private float _fovKickPeak;
        private float _rollKickPeak;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Shake Now"), SuffixLabel("m", true)]
        private Vector2 _lastOffset;

        // The lens widened for a dash (see DashLens): the player's robot that last dashed, until the widening is gone again,
        // and how far it is widened now, in degrees, and how fast that is changing.
        private OctoRobot _dashRobot;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Dash Widen Now"), SuffixLabel("degrees", true)]
        private float _dashWiden;
        private float _dashWidenSpeed;

        #endregion

        #region [ ===== Properties ===== ]

        private float Now => _useUnscaledTime ? Time.unscaledTime : Time.time;
        private float DeltaTime => _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        protected override void OnEnable()
        {
            base.OnEnable();
            OctoRobotCombat.AnyPunchImpact += HandleAnyPunchImpact;
            OctoRobotCombat.AnyPunchLanded += HandleAnyPunchLanded;
            OctoRobotCombat.AnyWallPunch += HandleAnyWallPunch;
            OctoRobotCombat.AnyFistOnWall += HandleAnyFistOnWall;
            OctoRobotCombat.AnyWallSlam += HandleAnyWallSlam;
            OctoRobotEffects.AnyDeathSlam += HandleAnyDeathSlam;
            OctoRobotChargeUp.AnyBlast += HandleAnyChargeBlast;
            OctoRobotJumpEffects.AnyJumped += HandleAnyJumped;
            OctoRobotJumpEffects.AnyLanded += HandleAnyLanded;
            OctoRobotLeap.AnyLanded += HandleAnyLeapLanded;
            OctoRobotHammerSlam.AnySlam += HandleAnySlam;
            OctoRobotJetpack.AnyIgnited += HandleAnyJetpackIgnited;
            OctoRobotJetpack.AnyFlamedOut += HandleAnyJetpackFlamedOut;
            OctoRobotJumpEffects.AnyDashed += HandleAnyDashed;
            OctoRobotJumpEffects.AnyDashStopped += HandleAnyDashStopped;
        }

        private void OnDisable()
        {
            OctoRobotCombat.AnyPunchImpact -= HandleAnyPunchImpact;
            OctoRobotCombat.AnyPunchLanded -= HandleAnyPunchLanded;
            OctoRobotCombat.AnyWallPunch -= HandleAnyWallPunch;
            OctoRobotCombat.AnyFistOnWall -= HandleAnyFistOnWall;
            OctoRobotCombat.AnyWallSlam -= HandleAnyWallSlam;
            OctoRobotEffects.AnyDeathSlam -= HandleAnyDeathSlam;
            OctoRobotChargeUp.AnyBlast -= HandleAnyChargeBlast;
            OctoRobotJumpEffects.AnyJumped -= HandleAnyJumped;
            OctoRobotJumpEffects.AnyLanded -= HandleAnyLanded;
            OctoRobotLeap.AnyLanded -= HandleAnyLeapLanded;
            OctoRobotHammerSlam.AnySlam -= HandleAnySlam;
            OctoRobotJetpack.AnyIgnited -= HandleAnyJetpackIgnited;
            OctoRobotJetpack.AnyFlamedOut -= HandleAnyJetpackFlamedOut;
            OctoRobotJumpEffects.AnyDashed -= HandleAnyDashed;
            OctoRobotJumpEffects.AnyDashStopped -= HandleAnyDashStopped;

            _dashRobot = null;
            _dashWiden = 0f;
            _dashWidenSpeed = 0f;
            _knockStartedAt = -1f;
            _slamStartedAt = -1f;
            _kickStartedAt = -1f;
            _jitterUntil = -1f;
            _jitterOffset = Vector2.zero;
            _trauma = 0f;
            _lastOffset = Vector2.zero;
        }

        private void Update()
        {
            float __deltaTime = DeltaTime;
            bool __shaking = Now < _jitterUntil;

            if (__shaking)
            {
                _jitterTimer += __deltaTime;
                if (_jitterTimer >= _jitterInterval)
                {
                    _jitterTimer = 0f;
                    _jitterTarget = new Vector2(Random.Range(-_jitterLimit.x, _jitterLimit.x), Random.Range(-_jitterLimit.y, _jitterLimit.y));
                }
            }
            else
            {
                // Eased back to rest rather than snapped there: at the robot's size a snap is a jump of metres.
                _jitterTarget = Vector2.zero;
            }

            _jitterOffset = Vector2.Lerp(_jitterOffset, _jitterTarget, Mathf.Clamp01(__deltaTime * JitterFollowRate));
            if (!__shaking && _jitterOffset.sqrMagnitude < 0.0001f) _jitterOffset = Vector2.zero;

            _trauma = Mathf.Max(0f, _trauma - _traumaRecovery * __deltaTime);
            _noiseTime += __deltaTime * _traumaFrequency;

            // The lens widening for the player's robot's dash (see DashLens): after the dash's burst, eased so that it neither
            // snaps out nor snaps back.
            OctoRobotMotor __dashMotor = _dashRobot != null ? _dashRobot.Motor : null;
            float __widen = __dashMotor != null && _dashRobot.Config != null ? _dashRobot.Config.dashCameraWiden * __dashMotor.DashWeight : 0f;
            if (__deltaTime > 0f) _dashWiden = Mathf.SmoothDamp(_dashWiden, __widen, ref _dashWidenSpeed, DashWidenTime, Mathf.Infinity, __deltaTime);
            if (__widen <= 0f && Mathf.Abs(_dashWiden) < 0.01f)
            {
                _dashRobot = null;
                _dashWiden = 0f;
                _dashWidenSpeed = 0f;
            }
        }

        #endregion

        #region [ ===== Cinemachine ===== ]

        /// <summary>The shake, added after the noise stage: moved across and up the camera's own view, turned, and the lens widened or tightened.</summary>
        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase __vcam, CinemachineCore.Stage __stage,
            ref CameraState __state, float __deltaTime)
        {
            if (__stage != CinemachineCore.Stage.Noise) return;

            Vector2 __offset = KnockOffset() + _jitterOffset + SlamOffset();
            _lastOffset = __offset;
            if (__offset.sqrMagnitude > 0f)
            {
                __state.PositionCorrection += __state.GetCorrectedOrientation() * new Vector3(__offset.x, __offset.y, 0f);
            }

            KickNow(out float __fovKick, out float __rollKick);

            // The trauma shake: smooth noise, a different stretch of it for each axis, by the square of the trauma.
            float __shake = _trauma * _trauma;
            float __pitch = 0f;
            float __yaw = 0f;
            float __roll = __rollKick;
            if (__shake > 0f)
            {
                __pitch = _traumaMaxTurn * __shake * Noise(0f);
                __yaw = _traumaMaxTurn * __shake * Noise(31.7f);
                __roll += _traumaMaxRoll * __shake * Noise(73.1f);
            }

            if (__pitch != 0f || __yaw != 0f || __roll != 0f)
            {
                __state.OrientationCorrection = __state.OrientationCorrection * Quaternion.Euler(__pitch, __yaw, __roll);
            }

            if (__fovKick != 0f && !__state.Lens.Orthographic)
            {
                __state.Lens.FieldOfView = Mathf.Clamp(__state.Lens.FieldOfView + __fovKick, 1f, 179f);
            }

            GlideLens(ref __state);
            DashLens(ref __state);
            AimHammer(ref __state);
        }

        /// <summary>
        /// The player's robot dashing (its settings' Camera Widen, Pilot tab, Dash look): the lens widened for the speed, out
        /// quickly as it sets off and back as the dash eases off (worked out in Update).
        /// </summary>
        private void DashLens(ref CameraState __state)
        {
            if (_dashWiden <= 0.001f || __state.Lens.Orthographic) return;

            __state.Lens.FieldOfView = Mathf.Clamp(__state.Lens.FieldOfView + _dashWiden, 1f, 179f);
        }

        /// <summary>
        /// The player's robot gliding on its jetpack (see OctoRobotJetpack, its settings' Camera tab), as far
        /// as the camera is into the glide's view (its CameraWeight): the lens widened by Widen By, for the speed, with Widen
        /// Field Of View on. Its hammer aimed, the widening goes as the aim's view comes in (see AimHammer), so that the aim
        /// is framed as it is on the ground. The pull back (Zoom Out) is the camera's own distance, from OctopusRobotPilot.
        /// </summary>
        private static void GlideLens(ref CameraState __state)
        {
            OctoRobotJetpack __jetpack = OctoRobotJetpack.Current;
            OctoRobotJetpackSettings __settings = __jetpack != null ? __jetpack.Settings : null;
            OctoRobotHammerThrow __throw = OctoRobotHammerThrow.Current;
            float __aim = __jetpack != null && __throw != null && __throw.Robot == __jetpack.Robot ? __throw.AimWeight : 0f;
            float __weight = __jetpack != null ? __jetpack.CameraWeight * (1f - __aim) : 0f;
            if (__settings == null || !__settings.widenFieldOfView || __weight <= 0f || __state.Lens.Orthographic) return;

            __state.Lens.FieldOfView = Mathf.Clamp(__state.Lens.FieldOfView + __settings.cameraWiden * __weight, 1f, 179f);
        }

        /// <summary>
        /// The hammer aimed for a throw (see OctoRobotHammerThrow, its settings' Throw tab, Aim page), as far as the camera is
        /// in for it: the lens narrowed by Zoom, and the camera moved over the robot's shoulder and in, as far as no wall is in
        /// the way, so that the crosshair in the middle of the view sits beside the robot rather than on it.
        /// </summary>
        private static void AimHammer(ref CameraState __state)
        {
            OctoRobotHammerThrow __throw = OctoRobotHammerThrow.Current;
            OctoRobotHammerSettings __settings = __throw != null ? __throw.Settings : null;
            float __weight = __throw != null ? __throw.AimWeight : 0f;
            if (__settings == null || __weight <= 0f || __throw.Robot == null) return;

            if (!__state.Lens.Orthographic)
            {
                float __zoom = Mathf.Lerp(1f, Mathf.Clamp(__settings.aimZoom, 0.05f, 1f), __weight);
                __state.Lens.FieldOfView = Mathf.Clamp(__state.Lens.FieldOfView * __zoom, 1f, 179f);
            }

            float __size = Mathf.Max(0.01f, __throw.Robot.Size);
            Vector3 __local = new Vector3(__settings.aimShoulder.x, __settings.aimShoulder.y, __settings.aimMoveIn) * (__size * __weight);
            float __length = __local.magnitude;
            if (__length < 0.001f) return;

            // Cut short where a wall is in the way, a little short of touching it.
            Vector3 __shift = __state.GetCorrectedOrientation() * __local;
            Vector3 __way = __shift / __length;
            float __keepOff = AimWallMargin * __size;
            if (Physics.SphereCast(__state.GetCorrectedPosition(), __keepOff, __way, out RaycastHit __wall, __length, __throw.WorldLayers,
                    QueryTriggerInteraction.Ignore))
            {
                __shift = __way * Mathf.Max(0f, __wall.distance);
            }

            __state.PositionCorrection += __shift;
        }

        #endregion

        #region [ ===== Inspector Buttons ===== ]

        [FoldoutGroup("PUNCH LANDED SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryPunchLanded()
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __ahead = __camera.GetFinalPosition() + __camera.GetFinalOrientation() * new Vector3(0.5f, -0.3f, 1f) * 100f;
            PunchLanded(__ahead, PlayerRobotSize(), false);
        }

        [FoldoutGroup("HAMMER HIT SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryHammerHit()
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __ahead = __camera.GetFinalPosition() + __camera.GetFinalOrientation() * new Vector3(0.4f, 0.2f, 1f) * 100f;
            HammerHit(__ahead, PlayerRobotSize(), false);
        }

        [FoldoutGroup("PUNCHED SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryPunched()
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Punched(__camera.GetFinalOrientation() * Vector3.right, PlayerRobotSize(), false);
        }

        [FoldoutGroup("FINISHING BLOW SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        [ShowIf(nameof(_finishingDifferent))]
        private void TryFinishing()
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __ahead = __camera.GetFinalPosition() + __camera.GetFinalOrientation() * new Vector3(-0.3f, 0.1f, 1f) * 100f;
            PunchLanded(__ahead, PlayerRobotSize(), true);
        }

        [FoldoutGroup("BLOCKED SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryBlocked()
        {
            Blocked();
        }

        [FoldoutGroup("GROUND SLAM SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryGroundSlam()
        {
            // Right at the camera: in full.
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Slam(__camera.GetFinalPosition(), PlayerRobotSize());
        }

        [FoldoutGroup("JUMP SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryJump()
        {
            Jumped(PlayerRobotSize());
        }

        [FoldoutGroup("LANDING SETTINGS")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryLanding()
        {
            Landed(PlayerRobotSize());
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>The player's robot has landed a punch at <paramref name="__point"/>: everything the PUNCH LANDED settings ask for, or the finishing blow's.</summary>
        private void PunchLanded(Vector3 __point, float __robotSize, bool __finishing)
        {
            Knock(__point, new Vector2(_punchLandedCameraShakeXLimit, _punchLandedCameraShakeYLimit), _punchLandedCameraShakeDuration, __robotSize);

            // Rolled towards the side of the screen the blow is on; straight ahead, either way.
            float __side = ScreenSide(__point);
            AddTrauma(__finishing ? _finishingTrauma : _punchLandedTrauma);
            Kick(__finishing ? _finishingFovKick : _punchLandedFovKick, _punchLandedRollKick * __side * (__finishing ? 1.5f : 1f), __finishing);
            OctoScreenPulse.Play(__finishing ? _finishingScreen : _punchLandedScreen);
        }

        /// <summary>
        /// A blow of the player's robot's hammer has landed at <paramref name="__point"/>, on anything: as a landed punch,
        /// with the HAMMER HIT settings. The blow that destroyed a robot gets the hammer's knock and roll, and the finishing
        /// blow's trauma, field of view kick and screen, as a finishing punch does.
        /// </summary>
        private void HammerHit(Vector3 __point, float __robotSize, bool __finishing)
        {
            Knock(__point, new Vector2(_hammerHitCameraShakeXLimit, _hammerHitCameraShakeYLimit), _hammerHitCameraShakeDuration, __robotSize);

            float __side = ScreenSide(__point);
            AddTrauma(__finishing ? _finishingTrauma : _hammerHitTrauma);
            Kick(__finishing ? _finishingFovKick : _hammerHitFovKick, _hammerHitRollKick * __side * (__finishing ? 1.5f : 1f), __finishing);
            OctoScreenPulse.Play(__finishing ? _finishingScreen : _hammerHitScreen);
        }

        /// <summary>A punch has landed on the player's robot, pushing it along <paramref name="__push"/>: everything the PUNCHED settings ask for, or the finishing blow's.</summary>
        private void Punched(Vector3 __push, float __robotSize, bool __finishing)
        {
            Jitter(new Vector2(_punchedCameraShakeXLimit, _punchedCameraShakeYLimit), _punchedCameraShakeInterval,
                _punchedCameraShakeDuration, __robotSize);
            KnockAlong(__push, __robotSize);

            // Rolled with the blow: a push to the right of the screen tips the top of the picture that way.
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __local = Quaternion.Inverse(__camera.GetFinalOrientation()) * __push;
            float __side = Mathf.Abs(__local.x) > 0.05f ? -Mathf.Sign(__local.x) : (Random.value < 0.5f ? -1f : 1f);

            AddTrauma(__finishing ? _finishingTrauma : _punchedTrauma);
            Kick(__finishing ? -_finishingFovKick : _punchedFovKick, _punchedRollKick * __side * (__finishing ? 1.5f : 1f), __finishing);
            OctoScreenPulse.Play(__finishing ? _finishingScreen : _punchedScreen);
        }

        /// <summary>A punch shrugged off, thrown by the player's robot or at it.</summary>
        private void Blocked()
        {
            AddTrauma(_blockedTrauma);
            OctoScreenPulse.Play(_blockedScreen);
        }

        /// <summary>The player's robot has jumped: the camera is shaken about for a moment, as the Coop Robot's is.</summary>
        private void Jumped(float __robotSize)
        {
            Jitter(new Vector2(_jumpCameraShakeXLimit, _jumpCameraShakeYLimit), _jumpCameraShakeInterval,
                _jumpCameraShakeDuration, __robotSize);
        }

        /// <summary>
        /// The player's robot has come down from a jump or a fall: the camera is shaken about harder, and the screen's
        /// colours split and the picture wobbles, as the Coop Robot's do.
        /// </summary>
        private void Landed(float __robotSize)
        {
            Jitter(new Vector2(_landingCameraShakeXLimit, _landingCameraShakeYLimit), _landingCameraShakeInterval,
                _landingCameraShakeDuration, __robotSize);
            OctoScreenPulse.Play(_landingScreen);
        }

        private void AddTrauma(float __amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, __amount));
        }

        /// <summary>Smooth noise from -1 to 1, a stretch of it picked by <paramref name="__seed"/>, moving with the shake's own clock.</summary>
        private float Noise(float __seed)
        {
            return Mathf.PerlinNoise(__seed, _noiseTime) * 2f - 1f;
        }

        /// <summary>1 when <paramref name="__point"/> is right of the middle of the camera's view, -1 left of it, and either at random dead ahead.</summary>
        private float ScreenSide(Vector3 __point)
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __local = Quaternion.Inverse(__camera.GetFinalOrientation()) * (__point - __camera.GetFinalPosition());
            if (Mathf.Abs(__local.x) < 0.05f * Mathf.Max(1f, __local.z)) return Random.value < 0.5f ? -1f : 1f;
            return -Mathf.Sign(__local.x);
        }

        /// <summary>
        /// Starts the field of view and roll kicks: out at once, then springing back, a little past rest, over the Kick
        /// Time, or the finishing blow's kick time for a finishing blow. One still going is started again.
        /// </summary>
        private void Kick(float __fov, float __roll, bool __finishing)
        {
            float __duration = __finishing ? _finishingKickTime : _kickTime;
            if (__duration <= 0f || (__fov == 0f && __roll == 0f)) return;

            _fovKickPeak = __fov;
            _rollKickPeak = __roll;
            _kickDuration = __duration;
            _kickStartedAt = Now;
        }

        /// <summary>Where the field of view and roll kicks have got to now.</summary>
        private void KickNow(out float __fov, out float __roll)
        {
            __fov = 0f;
            __roll = 0f;
            if (_kickStartedAt < 0f) return;

            float __time = Now - _kickStartedAt;
            if (__time >= _kickDuration)
            {
                _kickStartedAt = -1f;
                return;
            }

            float __out = Mathf.Max(0.0001f, _kickDuration * KickOutShare);
            float __share = __time < __out
                ? 1f - Mathf.Pow(1f - __time / __out, 3f)
                : 1f - EaseOutBack((__time - __out) / Mathf.Max(0.0001f, _kickDuration - __out), KickOvershoot);

            __fov = _fovKickPeak * __share;
            __roll = _rollKickPeak * __share;
        }

        /// <summary>
        /// Starts the knock towards <paramref name="__point"/> as the camera sees it, as far as <paramref name="__limits"/>
        /// across and up, lasting <paramref name="__duration"/>. A knock that is still going is started again.
        /// </summary>
        private void Knock(Vector3 __point, Vector2 __limits, float __duration, float __robotSize)
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __local = Quaternion.Inverse(__camera.GetFinalOrientation()) * (__point - __camera.GetFinalPosition());
            StartKnock(new Vector2(__local.x, __local.y), __limits, __duration, __robotSize);
        }

        /// <summary>Starts the knock along <paramref name="__push"/> as the camera sees it, the way the player's robot is pushed.</summary>
        private void KnockAlong(Vector3 __push, float __robotSize)
        {
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            Vector3 __local = Quaternion.Inverse(__camera.GetFinalOrientation()) * __push;

            // A push straight away from the camera reads as a drop on the screen.
            Vector2 __direction = new Vector2(__local.x, __local.y - Mathf.Abs(__local.z) * 0.5f);
            StartKnock(__direction, new Vector2(_punchedKnockLimit, _punchedKnockLimit), _punchLandedCameraShakeDuration, __robotSize);
        }

        /// <summary>The knock along <paramref name="__direction"/> on the screen; every knock swings back past rest as the punch landed one does.</summary>
        private void StartKnock(Vector2 __direction, Vector2 __limits, float __duration, float __robotSize)
        {
            float __scale = _scaleWithRobotSize ? __robotSize : 1f;
            if (__duration <= 0f) return;

            __direction = __direction.sqrMagnitude > 0.0001f ? __direction.normalized : Vector2.up;

            _knockPeak = new Vector2(__direction.x * __limits.x, __direction.y * __limits.y) * __scale;
            _knockDuration = __duration;
            _knockOvershoot = _punchLandedShakeOvershootStrength;
            _knockOutShare = _punchLandedShakeOutRatio;
            _knockStartedAt = Now;
        }

        /// <summary>
        /// Starts the random shake within <paramref name="__limits"/>, picking a new spot every <paramref name="__interval"/>
        /// seconds, or makes one that is going last at least <paramref name="__duration"/> from now, within these limits.
        /// </summary>
        private void Jitter(Vector2 __limits, float __interval, float __duration, float __robotSize)
        {
            float __scale = _scaleWithRobotSize ? __robotSize : 1f;
            if (__duration <= 0f) return;

            _jitterLimit = __limits * __scale;
            _jitterInterval = __interval;
            _jitterUntil = Mathf.Max(_jitterUntil, Now + __duration);
        }

        /// <summary>
        /// Starts the bounce of a robot's body slamming into the ground at <paramref name="__point"/>: in full near
        /// the camera, fading out with the distance, nothing far away, at <paramref name="__share"/> of the settings' size.
        /// One that is still going is started again.
        /// </summary>
        private void Slam(Vector3 __point, float __robotSize, float __share = 1f)
        {
            Bounce(__point, __robotSize, __share, _groundSlamCameraShakeXLimit, _groundSlamCameraShakeYLimit,
                _groundSlamCameraShakeDuration, _groundSlamCameraShakeFrequency, _groundSlamFullShakeDistance,
                _groundSlamNoShakeDistance);
        }

        /// <summary>
        /// Starts a bounce at <paramref name="__point"/> of the size, length and speed given: in full within
        /// <paramref name="__fullDistance"/> of the camera, fading out to nothing at <paramref name="__noDistance"/> (both
        /// times the robot's Size, as the limits are). One that is still going is started again.
        /// </summary>
        private void Bounce(Vector3 __point, float __robotSize, float __share, float __xLimit, float __yLimit,
            float __duration, float __frequency, float __fullDistance, float __noDistance)
        {
            if (__duration <= 0f || __share <= 0f) return;

            float __strength = DistanceStrength(__point, __robotSize, __fullDistance, __noDistance);
            StartBounce(__robotSize, __strength * __share, __xLimit, __yLimit, __duration, __frequency);
        }

        /// <summary>
        /// How much of a shake at <paramref name="__point"/> reaches the camera: 1 within <paramref name="__fullDistance"/>
        /// of it, fading out to 0 at <paramref name="__noDistance"/> (both times the robot's Size, as the limits are).
        /// </summary>
        private float DistanceStrength(Vector3 __point, float __robotSize, float __fullDistance, float __noDistance)
        {
            float __scale = _scaleWithRobotSize ? __robotSize : 1f;
            CameraState __camera = ComponentOwner != null ? ComponentOwner.State : CameraState.Default;
            float __distance = Vector3.Distance(__camera.GetFinalPosition(), __point);
            float __full = __fullDistance * __scale;
            float __none = Mathf.Max(__full, __noDistance * __scale);

            return __none > __full
                ? 1f - Mathf.Clamp01((__distance - __full) / (__none - __full))
                : (__distance <= __full ? 1f : 0f);
        }

        /// <summary>Starts a bounce at <paramref name="__strength"/> of the size given, for as long and as fast as given. One that is still going is started again.</summary>
        private void StartBounce(float __robotSize, float __strength, float __xLimit, float __yLimit, float __duration, float __frequency)
        {
            if (__duration <= 0f || __strength <= 0f) return;
            float __scale = _scaleWithRobotSize ? __robotSize : 1f;

            // Which way it rocks first is left to chance.
            float __side = Random.value < 0.5f ? -1f : 1f;
            _slamPeak = new Vector2(__side * __xLimit, __yLimit) * (__scale * __strength);
            _slamDuration = __duration;
            _slamFrequency = __frequency;
            _slamStartedAt = Now;
        }

        /// <summary>
        /// Where the ground slam's bounce has the camera now: down first and then up and down, rocking across at half
        /// the speed, dying away to rest by the end. It starts from rest, so it never jumps.
        /// </summary>
        private Vector2 SlamOffset()
        {
            if (_slamStartedAt < 0f) return Vector2.zero;

            float __time = Now - _slamStartedAt;
            if (__time >= _slamDuration)
            {
                _slamStartedAt = -1f;
                return Vector2.zero;
            }

            float __fade = 1f - __time / _slamDuration;
            float __phase = 2f * Mathf.PI * _slamFrequency * __time;
            return new Vector2(_slamPeak.x * Mathf.Sin(__phase * 0.5f), -_slamPeak.y * Mathf.Sin(__phase)) * (__fade * __fade);
        }

        /// <summary>Where the knock has the camera now: out fast and easing into the furthest point, then back past rest and settling on it.</summary>
        private Vector2 KnockOffset()
        {
            if (_knockStartedAt < 0f) return Vector2.zero;

            float __out = Mathf.Max(0.0001f, _knockDuration * _knockOutShare);
            float __back = Mathf.Max(0.0001f, _knockDuration - __out);
            float __time = Now - _knockStartedAt;

            if (__time < __out)
            {
                float __t = __time / __out;
                return _knockPeak * (1f - Mathf.Pow(1f - __t, 3f));
            }

            __time -= __out;
            if (__time < __back) return _knockPeak * (1f - EaseOutBack(__time / __back, _knockOvershoot));

            _knockStartedAt = -1f;
            return Vector2.zero;
        }

        /// <summary>0 to 1 with a swing past 1 on the way, by <paramref name="__overshoot"/>. As CameraEffectHandler's.</summary>
        private static float EaseOutBack(float __t, float __overshoot)
        {
            float __c3 = __overshoot + 1f;
            float __x = __t - 1f;
            return 1f + __c3 * __x * __x * __x + __overshoot * __x * __x;
        }

        /// <summary>
        /// Whether <paramref name="__robot"/>'s blows are its hammer's: while it holds one in its hand (see OctoRobotHammer),
        /// and for the blow its thrown hammer is landing as it flies (see OctoRobotHammerThrow).
        /// </summary>
        private static bool HitsWithHammer(OctoRobot __robot)
        {
            if (__robot == null) return false;
            if (__robot.Animation != null && __robot.Animation.HasWeapon) return true;

            return __robot.TryGetComponent(out OctoRobotCombat __combat) && __combat.IsLandingThrownBlow;
        }

        /// <summary>The Size of the robot the player drives, for the Try It buttons. 1 if there is none.</summary>
        private static float PlayerRobotSize()
        {
            foreach (OctoRobot __robot in FindObjectsByType<OctoRobot>(FindObjectsSortMode.None))
            {
                if (__robot.Team == RobotTeam.Player) return __robot.Size;
            }

            return 1f;
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>
        /// A robot's punch has met another robot. The player's robot landing one knocks the camera towards it, with the
        /// HAMMER HIT settings while it holds the hammer; an NPC robot's landing on the player's robot shakes it and
        /// knocks it along the blow; a shrugged-off one either way shakes it a little. Anything else, an NPC's punch on
        /// another NPC say, leaves the camera alone. The punch that destroys a robot is played with the finishing blow's
        /// settings only with Finishing Blow Different on.
        /// </summary>
        private void HandleAnyPunchImpact(RobotImpact __impact)
        {
            OctoRobot __attacker = __impact.Attacker;
            OctoRobot __target = __impact.Target;
            if (__attacker == null || __target == null) return;

            bool __playerHit = __attacker.Team == RobotTeam.Player;
            bool __playerTookIt = __target.Team == RobotTeam.Player;
            if (!__playerHit && !__playerTookIt) return;

            if (__impact.Kind == RobotImpactKind.Blocked)
            {
                Blocked();
                return;
            }

            bool __finishing = _finishingDifferent && __impact.Kind == RobotImpactKind.Finishing;
            if (!__playerHit) Punched(__impact.Direction, __target.Size, __finishing);
            else if (HitsWithHammer(__attacker)) HammerHit(__impact.Point, __attacker.Size, __finishing);
            else PunchLanded(__impact.Point, __attacker.Size, __finishing);
        }

        /// <summary>
        /// A blow has landed, from any robot, on anything. One of the player's robot's hammer on something other than a
        /// robot (a pogo, a character on foot, someone crushed on a wall) is played here, with the HAMMER HIT settings;
        /// one on a robot comes through <see cref="HandleAnyPunchImpact"/>, which knows whether it destroyed it.
        /// </summary>
        private void HandleAnyPunchLanded(OctoRobot __attacker, IRobotPunchable __target, Vector3 __point)
        {
            if (__target is OctoRobot || __attacker == null || __attacker.Team != RobotTeam.Player || !HitsWithHammer(__attacker)) return;

            HammerHit(__point, __attacker.Size, false);
        }

        /// <summary>
        /// A blow has come down on a wall someone is holding on to and shaken them off: for the player's robot's hammer,
        /// the HAMMER HIT settings. One that crushed them has landed on them, above.
        /// </summary>
        private void HandleAnyWallPunch(OctoRobot __robot, Vector3 __point, bool __crushed)
        {
            if (__crushed || __robot == null || __robot.Team != RobotTeam.Player || !HitsWithHammer(__robot)) return;

            HammerHit(__point, __robot.Size, false);
        }

        /// <summary>The player's robot has punched a wall, its fist stopped on it: the camera shakes as for a shrugged-off punch.</summary>
        private void HandleAnyFistOnWall(OctoRobot __robot, Vector3 __point, Vector3 __outOfWall)
        {
            if (__robot == null || __robot.Team != RobotTeam.Player) return;

            Blocked();
        }

        /// <summary>
        /// A robot, the player's or an NPC's, has been knocked back into a wall and slammed into it: the camera bounces as for
        /// a ground slam, at the Wall Slam Share, fading with the distance; for the player's robot it also shakes as for a
        /// shrugged-off punch.
        /// </summary>
        private void HandleAnyWallSlam(OctoRobot __robot, Vector3 __point, Vector3 __outOfWall)
        {
            if (__robot == null || _wallSlamShare <= 0f) return;

            Slam(__point, __robot.Size, _wallSlamShare);
            if (__robot.Team == RobotTeam.Player) Blocked();
        }

        /// <summary>A destroyed robot's body has slammed into the ground, the player's or an NPC's: the camera bounces.</summary>
        private void HandleAnyDeathSlam(OctoRobot __robot, Vector3 __point)
        {
            if (__robot == null) return;

            Slam(__point, __robot.Size);
        }

        /// <summary>An NPC robot has let go of its charge-up in a blast: the camera bounces as for a ground slam, fading with the distance.</summary>
        private void HandleAnyChargeBlast(OctoRobot __robot, Vector3 __point)
        {
            if (__robot == null) return;

            Slam(__point, __robot.Size);
        }

        /// <summary>A robot has jumped: the camera shakes for the player's robot only.</summary>
        private void HandleAnyJumped(OctoRobot __robot)
        {
            if (__robot == null || __robot.Team != RobotTeam.Player) return;

            Jumped(__robot.Size);
        }

        /// <summary>A robot has landed from a jump or a fall: the camera and the screen go for the player's robot only.</summary>
        private void HandleAnyLanded(OctoRobot __robot, Vector3 __point)
        {
            if (__robot == null || __robot.Team != RobotTeam.Player) return;

            Landed(__robot.Size);
        }

        /// <summary>
        /// An NPC robot has come down from its leap over pipes (see <see cref="OctoRobotLeap"/>): the camera bounces as for a
        /// ground slam, fading with the distance, at the share its settings give the landing's jolt (Screen Jolt, Leap page).
        /// </summary>
        private void HandleAnyLeapLanded(OctoRobot __robot, Vector3 __point)
        {
            if (__robot == null || __robot.Config == null) return;

            Slam(__point, __robot.Size, __robot.Config.leapScreenEffectStrength);
        }

        /// <summary>
        /// The hammer's power slam has come down (see <see cref="OctoRobotHammerSlam"/>): the camera bounces and takes the
        /// slam's trauma, by its own settings (POWER SLAM SETTINGS). In full for the player's robot's own slam; another
        /// robot's fades with the distance.
        /// </summary>
        private void HandleAnySlam(RobotHammerSlam __slam)
        {
            if (__slam.Robot == null) return;

            float __strength = __slam.Robot.Team == RobotTeam.Player
                ? 1f
                : DistanceStrength(__slam.Point, __slam.Size, _powerSlamFullShakeDistance, _powerSlamNoShakeDistance);
            if (__strength <= 0f) return;

            StartBounce(__slam.Size, __strength, _powerSlamCameraShakeXLimit, _powerSlamCameraShakeYLimit,
                _powerSlamCameraShakeDuration, _powerSlamCameraShakeFrequency);
            AddTrauma(_powerSlamTrauma * __strength);
        }

        /// <summary>A robot's jetpack has fired up (see OctoRobotJetpack): for the player's robot, its settings' Take-off Shake as trauma.</summary>
        private void HandleAnyJetpackIgnited(OctoRobotJetpack __jetpack)
        {
            if (!IsPlayersJetpack(__jetpack)) return;

            AddTrauma(__jetpack.Settings.takeOffShake);
        }

        /// <summary>A robot's jetpack has run dry in the air (see OctoRobotJetpack): for the player's robot, its settings' Flame-out Shake as trauma.</summary>
        private void HandleAnyJetpackFlamedOut(OctoRobotJetpack __jetpack)
        {
            if (!IsPlayersJetpack(__jetpack)) return;

            AddTrauma(__jetpack.Settings.flameOutShake);
        }

        private static bool IsPlayersJetpack(OctoRobotJetpack __jetpack)
        {
            return __jetpack != null && __jetpack.Settings != null && __jetpack.Robot != null && __jetpack.Robot.Team == RobotTeam.Player;
        }

        /// <summary>
        /// A robot has set off on a dash (see OctoRobotMotor.TryDash): for the player's robot, its settings' Camera Shake as
        /// trauma, and the lens widened while it dashes (see DashLens).
        /// </summary>
        private void HandleAnyDashed(OctoRobot __robot)
        {
            if (__robot == null || __robot.Team != RobotTeam.Player || __robot.Config == null) return;

            AddTrauma(__robot.Config.dashCameraShake);
            _dashRobot = __robot;
        }

        /// <summary>A robot's dash has been stopped head on by a wall, a pipe or another robot: for the player's robot, its settings' Wall Shake as trauma.</summary>
        private void HandleAnyDashStopped(OctoRobot __robot, Vector3 __point)
        {
            if (__robot == null || __robot.Team != RobotTeam.Player || __robot.Config == null) return;

            AddTrauma(__robot.Config.dashWallShake);
        }

        #endregion
    }
}
