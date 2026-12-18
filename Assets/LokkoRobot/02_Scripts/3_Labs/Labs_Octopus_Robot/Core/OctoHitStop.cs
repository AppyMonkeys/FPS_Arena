using PrimeTween;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>The hit stop a punch asks for, by how it went.</summary>
    public enum HitStopKind
    {
        /// <summary>A punch that landed: the freeze.</summary>
        Landed,

        /// <summary>A punch that was shrugged off: a shorter freeze (see <see cref="OctoHitStop.Request(float)"/>).</summary>
        Blocked,

        /// <summary>
        /// The punch that destroyed a robot: with Finishing Blow Different on, a longer freeze, then a moment of slow
        /// motion; with it off, the same as <see cref="Landed"/>.
        /// </summary>
        Finishing,

        /// <summary>
        /// A blow of the hammer that landed (see OctoRobotHammer): the freeze, for the hammer's own length (Hammer blow,
        /// Freeze Length). The hammer blow that destroys a robot asks for <see cref="Finishing"/> instead.
        /// </summary>
        Hammer
    }

    /// <summary>
    /// The hit stop: when a robot's punch lands, the game all but stops for a tenth of a second or so, with the fist
    /// on the body, and then carries on at full speed at once. That freeze, with the camera and the punched robot
    /// shaking through it on real time, is what makes a blow read as heavy. The punch that destroys a robot can get a
    /// hit stop of its own (Finishing Blow Different): a longer freeze and then a moment of slow motion, eased back to
    /// normal speed. Without it, it gets the same freeze as any punch that lands. A blow of the player robot's hammer
    /// that lands gets a freeze of its own length (Hammer blow).
    /// <para>
    /// It is done on the global time scale, which nothing else in the robot code touches; the way back from the slow
    /// motion with PrimeTween's <c>Tween.GlobalTimeScale</c>. One of these sits in the scene.
    /// </para>
    /// <para>
    /// The pause menu owns the time scale as well: 0 to pause, normal to resume. A hit stop left running would write
    /// straight over a pause and set the game going again behind the menu. So nothing is started while the game is
    /// paused, and a hit stop in progress is dropped the moment it is: the clock is left to the pause, which puts it
    /// back to normal itself when the menu closes.
    /// </para>
    /// <para>
    /// Three things see to that. The lab's pause flag, when it is wired, drops the hit stop from inside the pause
    /// itself. Failing that, a time scale of 0 is looked for at both ends of every frame: this component runs ahead of
    /// PrimeTween's own update (which is at -2000), so a pause made late in one frame is seen before the tween's next
    /// write, and one made during a frame is seen in LateUpdate.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-3000)]
    public class OctoHitStop : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Hit stop", "The freeze when a robot's punch lands: the game all but stops, then carries on at full speed")]
        [LabelText("Freeze Speed")]
        [Tooltip("How slow the game runs during the freeze, as a fraction of normal speed. Kept clear of 0, which is " +
                 "what a pause looks like.")]
        [Range(0.01f, 0.5f)] private float _freezeScale = 0.03f;

        [SerializeField]
        [TitleGroup("Hit stop")]
        [LabelText("Freeze Length")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the freeze lasts when a punch lands, in seconds of real time. A shrugged-off punch's is a " +
                 "share of this (Blocked Hit Stop Length, on the punched robot's settings).")]
        [MinValue(0)] private float _landedFreeze = 0.1f;

        [SerializeField]
        [TitleGroup("Hammer blow", "A blow of the player robot's hammer that lands, on a red robot, a pogo or anything else")]
        [LabelText("Freeze Length")]
        [SuffixLabel("s", true)]
        [Tooltip("How long the freeze lasts when a hammer blow lands, in seconds of real time, as slow as a punch's " +
                 "(Freeze Speed, above). Longer than a punch's makes the hammer feel heavier; 0 for none. The hammer " +
                 "blow that destroys a robot gets the finishing blow's hit stop, below.")]
        [MinValue(0)] private float _hammerFreeze = 0.1f;

        [SerializeField]
        [TitleGroup("Finishing blow", "The punch that destroys a robot")]
        [LabelText("Finishing Blow Different")]
        [Tooltip("On: the punch that destroys a robot gets a hit stop of its own, set below: a longer freeze and then a " +
                 "moment of slow motion. Off: it gets the same freeze as any punch that lands (Hit stop, above), and the " +
                 "settings below are not used.")]
        private bool _finishingDifferent = true;

        [SerializeField]
        [TitleGroup("Finishing blow")]
        [LabelText("Freeze Length")]
        [ShowIf(nameof(_finishingDifferent))]
        [SuffixLabel("s", true)]
        [Tooltip("How long the freeze lasts for the punch that destroys a robot, in seconds of real time.")]
        [MinValue(0)] private float _finishingFreeze = 0.18f;

        [SerializeField]
        [TitleGroup("Finishing blow")]
        [LabelText("Slow Motion Speed")]
        [ShowIf(nameof(_finishingDifferent))]
        [Tooltip("And then the game runs this slow for a moment, as a fraction of normal speed, as the robot goes " +
                 "down. 1 for no slow motion.")]
        [Range(0.05f, 1f)] private float _finishingSlowScale = 0.3f;

        [SerializeField]
        [TitleGroup("Finishing blow")]
        [LabelText("Slow Motion Length")]
        [ShowIf(nameof(_finishingDifferent))]
        [SuffixLabel("s", true)]
        [Tooltip("How long it runs that slow, in seconds of real time, before it eases back to normal speed.")]
        [MinValue(0)] private float _finishingSlowTime = 0.4f;

        [SerializeField]
        [TitleGroup("Finishing blow")]
        [LabelText("Ease Back")]
        [ShowIf(nameof(_finishingDifferent))]
        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to ease back from the slow motion to normal speed, in seconds of real time.")]
        [MinValue(0.01)] private float _finishingRecoverTime = 0.3f;

        [FormerlySerializedAs("isGamePaused")]
        [SerializeField]
        [TitleGroup("Pause", "So that a hit stop never sets a paused game going again")]
        [AssetsOnly]
        [Tooltip("The lab's Is Game Paused flag, the one its pause bridge sets. With it, a hit stop is dropped " +
                 "the instant the game is paused. Left empty, the time scale reading 0 is taken as a pause.")]
        private BoolVariable _isGamePaused;

        #endregion

        #region [ ===== Static State ===== ]

        private static OctoHitStop _instance;

        /// <summary>A static outlives Play mode when domain reload is off, so it is cleared on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private enum Phase
        {
            None,
            Freeze,
            Slow,
            EaseBack
        }

        /// <summary>Where the hit stop has got to.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        private Phase _phase = Phase.None;

        /// <summary>Real time at which the freeze ends, and at which the slow motion does.</summary>
        private float _freezeUntil;
        private float _slowUntil;

        /// <summary>A finishing blow's slow motion is to follow the freeze.</summary>
        private bool _slowToFollow;

        /// <summary>The way back from the slow motion.</summary>
        private Tween _tween;

        private bool _listening;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Asks for the hit stop of a punch that landed. Does nothing in a scene without one of these, or while the game is paused.</summary>
        public static void Request()
        {
            Request(HitStopKind.Landed);
        }

        /// <summary>Asks for the hit stop of a punch that went this way.</summary>
        public static void Request(HitStopKind __kind)
        {
            if (_instance == null) return;

            switch (__kind)
            {
                case HitStopKind.Finishing when _instance._finishingDifferent:
                    _instance.Begin(_instance._finishingFreeze, true);
                    break;

                case HitStopKind.Hammer:
                    _instance.Begin(_instance._hammerFreeze, false);
                    break;

                default:
                    _instance.Begin(_instance._landedFreeze, false);
                    break;
            }
        }

        /// <summary>
        /// Asks for a shorter freeze, or a longer one: as slow as a landed punch's, for <paramref name="__lengthShare"/>
        /// of its time. What a punch that is shrugged off gets. Nothing at 0.
        /// </summary>
        public static void Request(float __lengthShare)
        {
            if (_instance != null && __lengthShare > 0f) _instance.Begin(_instance._landedFreeze * __lengthShare, false);
        }

        /// <summary>
        /// Asks for a freeze of <paramref name="__seconds"/> of real time, as slow as a landed punch's: what a dash that knocks
        /// back a red robot or a pogo gets (the robot's settings, Pilot tab, Dash hit, Hit Stop). Nothing at 0.
        /// </summary>
        public static void RequestFreeze(float __seconds)
        {
            if (_instance != null && __seconds > 0f) _instance.Begin(__seconds, false);
        }

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>
        /// Whether the game is paused right now, read from the clock: the pause stops it, and a hit stop never takes
        /// it down to 0. For anything in the robot code that has to sit still behind the pause menu, such as a
        /// button press that would otherwise carry on into the game. Not from the lab's pause flag: that is an
        /// asset, and it keeps whatever value the last level left in it until something sets it again.
        /// </summary>
        public static bool IsGamePaused => Time.timeScale <= 0f;

        /// <summary>
        /// Whether a hit stop's freeze is holding the game still right now: not its slow motion or the way back from
        /// it. For whatever is to wait for the freeze to end, such as a robot's hit shake set to come after it.
        /// </summary>
        public static bool IsFrozen => _instance != null && _instance._phase == Phase.Freeze;

        private bool IsPaused => (_isGamePaused != null && _isGamePaused.Value) || Time.timeScale <= 0f;

        private static float NormalScale => DeviceFormFactor.NormalTimeScale;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void OnEnable()
        {
            _instance = this;

            if (_isGamePaused != null && !_listening)
            {
                _isGamePaused.AddListener(HandlePausedChanged);
                _listening = true;
            }
        }

        private void OnDisable()
        {
            if (_listening && _isGamePaused != null) _isGamePaused.RemoveListener(HandlePausedChanged);
            _listening = false;

            // Going away part way through one: the clock is not left slow for whatever comes next. A pause
            // keeps it, though; that is not this component's to undo.
            if (_phase != Phase.None)
            {
                bool __paused = IsPaused;
                Drop();
                if (!__paused) Time.timeScale = NormalScale;
            }

            if (_instance == this) _instance = null;
        }

        // On real time, in Update: this still runs while the game is held still. First thing in the frame, ahead of
        // PrimeTween, so a pause made since the last frame is seen before the tween can write over it.
        private void Update()
        {
            if (_phase == Phase.None) return;

            if (IsPaused)
            {
                Drop();
                return;
            }

            float __now = Time.unscaledTime;
            switch (_phase)
            {
                case Phase.Freeze:
                    if (__now < _freezeUntil) return;

                    if (_slowToFollow && _finishingSlowTime > 0f && _finishingSlowScale < NormalScale)
                    {
                        _slowToFollow = false;
                        Time.timeScale = _finishingSlowScale;
                        _slowUntil = __now + _finishingSlowTime;
                        _phase = Phase.Slow;
                        return;
                    }

                    // Straight back to full speed: the snap out of the freeze is half of what makes it hit.
                    _slowToFollow = false;
                    Time.timeScale = NormalScale;
                    _phase = Phase.None;
                    return;

                case Phase.Slow:
                    if (__now < _slowUntil) return;

                    _tween.Stop();
                    _tween = Tween.GlobalTimeScale(NormalScale, _finishingRecoverTime);
                    _phase = Phase.EaseBack;
                    return;

                case Phase.EaseBack:
                    if (!_tween.isAlive) _phase = Phase.None;
                    return;
            }
        }

        // And last thing in the frame, for a pause made during it.
        private void LateUpdate()
        {
            if (_phase != Phase.None && IsPaused) Drop();
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        // Runs inside the pause bridge's own Pause, straight after it has set the time scale to 0, so the tween
        // is gone before it can write again.
        private void HandlePausedChanged(bool __paused)
        {
            if (__paused) Drop();
        }

        #endregion

        #region [ ===== Inspector Buttons ===== ]

        [TitleGroup("Hit stop")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        private void TryLanded()
        {
            Begin(_landedFreeze, false);
        }

        [TitleGroup("Finishing blow")]
        [Button(SdfIconType.PlayFill, "Try It"), DisableInEditorMode]
        [ShowIf(nameof(_finishingDifferent))]
        private void TryFinishing()
        {
            Begin(_finishingFreeze, true);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// A freeze of <paramref name="__length"/> seconds of real time, and the slow motion after it for a finishing
        /// blow. One that comes during another freeze only makes it last longer, never shorter; one during the slow
        /// motion, or on the way back from it, freezes again from there.
        /// </summary>
        private void Begin(float __length, bool __finishing)
        {
            if (IsPaused || __length <= 0f) return;

            float __now = Time.unscaledTime;
            _freezeUntil = _phase == Phase.Freeze ? Mathf.Max(_freezeUntil, __now + __length) : __now + __length;
            _slowToFollow |= __finishing;

            _tween.Stop();
            Time.timeScale = Mathf.Min(_freezeScale, NormalScale);
            _phase = Phase.Freeze;
        }

        /// <summary>Lets go of the clock where it is. Stopping a tween that has already finished does nothing.</summary>
        private void Drop()
        {
            _tween.Stop();
            _phase = Phase.None;
            _slowToFollow = false;
        }

        #endregion
    }
}
