using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace Octo.Robot
{
    /// <summary>
    /// A "Press ... to Enter Robot", "Press ... to Exit Robot" or "Press ... to Punch" prompt. The scene has one of
    /// each; a seat asks for the first while a character is standing where it could sit down, and for the third
    /// once one has sat down; an exit zone asks for the second while a robot is being driven where its pilot may
    /// get out.
    /// <para>
    /// A prompt can wait a moment before it comes up (Show After: the Punch prompt's 1 s) and be up for a set time
    /// only (Show For: its 10 s), and then takes itself down. Both are game time, so the pause menu does not use
    /// them up. They all sit in the same spot on the screen,
    /// so only one shows at a time: of those wanted, the first in <see cref="RobotPrompt"/>'s order. The Punch
    /// prompt waits behind the Exit prompt, its time running on.
    /// </para>
    /// <para>
    /// It has four rows and shows one of them: the PlayStation button, the Xbox button, the keyboard key, or the
    /// on-screen button of the touch controls, whichever matches the device the player touched last. The lab's
    /// assemblies do not reference TextMeshPro, so nothing here touches a text component: the wording is in the
    /// prefab and this only switches the rows on and off.
    /// </para>
    /// <para>
    /// The device is found by looking at the pad, the keyboard and the touch screen directly rather than through
    /// Lokko's device events, so it works when the lab is played on its own without the boot scene. The pad the touch
    /// controls make for their on-screen buttons counts as touch, as it does for Lokko's own device events.
    /// </para>
    /// <para>
    /// While the game is paused it stays hidden, wanted or not: it sits on a canvas drawn above the pause menu,
    /// and the button it names does nothing until the game resumes.
    /// </para>
    /// </summary>
    public class OctoRobotBoardPrompt : MonoBehaviour
    {
        #region [ ===== Types ===== ]

        private enum Device
        {
            Keyboard,
            PlayStation,
            Xbox,
            Touch
        }

        #endregion

        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Prompt")]
        [EnumToggleButtons]
        [Tooltip("Which prompt this is. Getting into a robot and getting out of it each have their own, with " +
                 "their own wording.")]
        private RobotPrompt _prompt = RobotPrompt.Enter;

        [SerializeField]
        [TitleGroup("Prompt")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it stays up each time it is asked for, in seconds, unless it is taken down sooner. " +
                 "Game time: the pause menu does not use it up. 0 keeps it up for as long as it is wanted.")]
        [MinValue(0)] private float _showFor;

        [SerializeField]
        [TitleGroup("Prompt")]
        [SuffixLabel("s", true)]
        [Tooltip("How long after it is asked for it comes up, in seconds; Show For counts from then. Game time, " +
                 "as Show For. 0 brings it up at once.")]
        [MinValue(0)] private float _showAfter;

        [FormerlySerializedAs("panel")]
        [SerializeField]
        [TitleGroup("Prompt")]
        [Required("Without its panel the prompt has nothing to show.")]
        [ChildGameObjectsOnly]
        [Tooltip("The whole prompt: switched on while it is wanted, off otherwise.")]
        private GameObject _panel;

        [FormerlySerializedAs("playStationRow")]
        [SerializeField]
        [TitleGroup("Rows", "One is shown at a time: the one for the device the player touched last")]
        [ChildGameObjectsOnly]
        [LabelText("PlayStation", SdfIconType.Controller)]
        [Tooltip("The row shown for a PlayStation pad: the Square button to enter or exit, R2 to punch.")]
        private GameObject _playStationRow;

        [FormerlySerializedAs("xboxRow")]
        [SerializeField]
        [TitleGroup("Rows")]
        [ChildGameObjectsOnly]
        [LabelText("Xbox", SdfIconType.Controller)]
        [Tooltip("The row shown for any other pad: the X button, which sits where Square does, or RT to punch.")]
        private GameObject _xboxRow;

        [FormerlySerializedAs("keyboardRow")]
        [SerializeField]
        [TitleGroup("Rows")]
        [ChildGameObjectsOnly]
        [LabelText("Keyboard", SdfIconType.Keyboard)]
        [Tooltip("The row shown for the keyboard: the Shift key to enter or exit, F to punch.")]
        private GameObject _keyboardRow;

        [SerializeField]
        [TitleGroup("Rows")]
        [ChildGameObjectsOnly]
        [LabelText("Touch", SdfIconType.Phone)]
        [Tooltip("The row shown for touch play: the on-screen button that does it, as the touch controls draw it.")]
        private GameObject _touchRow;

        #endregion

        #region [ ===== Static State ===== ]

        private static readonly int PromptCount = Enum.GetValues(typeof(RobotPrompt)).Length;

        private static readonly OctoRobotBoardPrompt[] Instances = new OctoRobotBoardPrompt[PromptCount];
        private static readonly bool[] Wanted = new bool[PromptCount];

        /// <summary>When each prompt was last asked for, in game time: what Show For counts from.</summary>
        private static readonly float[] AskedAt = new float[PromptCount];

        /// <summary>Statics outlive Play mode when domain reload is off, so they are cleared on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Array.Clear(Instances, 0, Instances.Length);
            Array.Clear(Wanted, 0, Wanted.Length);
            Array.Clear(AskedAt, 0, AskedAt.Length);
        }

        #endregion

        #region [ ===== Private State ===== ]

        [ShowInInspector, ReadOnly, HideInEditorMode, EnumToggleButtons]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Device In Use")]
        private Device _device = Device.Keyboard;
        private bool _deviceKnown;

        /// <summary>Hidden for the pause menu, whether wanted or not.</summary>
        private bool _hiddenForPause;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Shows or hides the Enter Robot prompt. Safe to call with no prompt in the scene: nothing happens.
        /// </summary>
        public static void SetVisible(bool __visible)
        {
            SetVisible(RobotPrompt.Enter, __visible);
        }

        /// <summary>
        /// Shows or hides one of the prompts. Showing one that has a Show For time starts that time again. Safe to call
        /// with no such prompt in the scene: nothing happens.
        /// </summary>
        public static void SetVisible(RobotPrompt __prompt, bool __visible)
        {
            int __index = (int)__prompt;
            Wanted[__index] = __visible;
            if (__visible) AskedAt[__index] = Time.time;

            RefreshAll();
        }

        /// <summary>
        /// Whether one of the prompts is asked for right now, whether or not it is showing: another can have its spot, it
        /// can be waiting out its Show After, and the pause menu hides them all.
        /// </summary>
        public static bool IsWanted(RobotPrompt __prompt)
        {
            return Wanted[(int)__prompt];
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void OnEnable()
        {
            Instances[(int)_prompt] = this;
            _hiddenForPause = OctoHitStop.IsGamePaused;
            RefreshAll();
        }

        private void OnDisable()
        {
            int __index = (int)_prompt;
            if (Instances[__index] == this) Instances[__index] = null;
            RefreshAll();
        }

        private void Update()
        {
            Device __before = _device;
            // Typing in the developer console must not switch the prompts to keyboard glyphs.
            if (!OverlayInputBlock.IsBlocked) TrackDevice();

            int __index = (int)_prompt;
            if (Wanted[__index])
            {
                float __since = Time.time - AskedAt[__index];
                if (_showFor > 0f && __since >= _showAfter + _showFor)
                {
                    SetVisible(_prompt, false);
                    return;
                }

                // Its wait just over.
                if (__since >= _showAfter && _panel != null && !_panel.activeSelf) Refresh();
            }

            bool __paused = OctoHitStop.IsGamePaused;
            if (__paused != _hiddenForPause)
            {
                _hiddenForPause = __paused;
                Refresh();
                return;
            }

            if (Wanted[(int)_prompt] && _device != __before) Refresh();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Works out which device is in use from what is being pressed right now. Only a control actually moved
        /// counts for the pad: a pad lying on the desk reports tiny stick movements all the time. A finger on the
        /// screen is touch play.
        /// </summary>
        private void TrackDevice()
        {
            Keyboard __keyboard = Keyboard.current;
            Gamepad __pad = Gamepad.current;
            Touchscreen __screen = Touchscreen.current;

            if (__screen != null && __screen.primaryTouch.press.isPressed)
            {
                _device = Device.Touch;
                _deviceKnown = true;
            }
            else if (__keyboard != null && __keyboard.anyKey.isPressed)
            {
                _device = Device.Keyboard;
                _deviceKnown = true;
            }
            else if (__pad != null && IsPadInUse(__pad))
            {
                _device = KindOf(__pad);
                _deviceKnown = true;
            }
            else if (!_deviceKnown)
            {
                // Nothing touched yet: a connected pad is the better guess, and the only one on a console; with none, a
                // phone's or a tablet's screen.
                _device = __pad != null ? KindOf(__pad) : Application.isMobilePlatform ? Device.Touch : Device.Keyboard;
            }
        }

        private static Device KindOf(Gamepad __pad)
        {
            // Not a real pad: the one the touch controls make, which their on-screen buttons and stick press.
            if (!__pad.native) return Device.Touch;

            return InputGlyphUtility.IsPlaystationPad(__pad) ? Device.PlayStation : Device.Xbox;
        }

        private static bool IsPadInUse(Gamepad __pad)
        {
            const float __StickThreshold = 0.25f;

            return __pad.leftStick.ReadValue().sqrMagnitude > __StickThreshold * __StickThreshold
                   || __pad.rightStick.ReadValue().sqrMagnitude > __StickThreshold * __StickThreshold
                   || __pad.buttonSouth.isPressed || __pad.buttonWest.isPressed
                   || __pad.buttonEast.isPressed || __pad.buttonNorth.isPressed
                   || __pad.leftTrigger.isPressed || __pad.rightTrigger.isPressed
                   || __pad.leftShoulder.isPressed || __pad.rightShoulder.isPressed
                   || __pad.dpad.ReadValue().sqrMagnitude > 0.25f;
        }

        /// <summary>
        /// Refreshes every prompt in the scene: they share one spot on the screen, so one coming or going can uncover
        /// or cover another.
        /// </summary>
        private static void RefreshAll()
        {
            for (int __i = 0; __i < Instances.Length; __i++)
            {
                if (Instances[__i] != null) Instances[__i].Refresh();
            }
        }

        /// <summary>Whether a prompt before this one in <see cref="RobotPrompt"/>'s order is wanted, and so has the spot.</summary>
        private bool GivesWay()
        {
            for (int __i = 0; __i < (int)_prompt; __i++)
            {
                if (Wanted[__i] && Instances[__i] != null) return true;
            }

            return false;
        }

        private void Refresh()
        {
            int __index = (int)_prompt;
            bool __show = Wanted[__index] && !_hiddenForPause && !GivesWay() && Time.time - AskedAt[__index] >= _showAfter;

            if (_panel != null) _panel.SetActive(__show);
            if (!__show) return;

            if (_playStationRow != null) _playStationRow.SetActive(_device == Device.PlayStation);
            if (_xboxRow != null) _xboxRow.SetActive(_device == Device.Xbox);
            if (_keyboardRow != null) _keyboardRow.SetActive(_device == Device.Keyboard);
            if (_touchRow != null) _touchRow.SetActive(_device == Device.Touch);
        }

        #endregion
    }
}
