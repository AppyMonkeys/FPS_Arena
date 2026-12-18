using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.XInput;

/// <summary>
/// Device classification shared by every "press to claim / press to start" prompt: which pads may own a
/// player slot, and which button glyph to draw for a given pad.
///
/// Lives here rather than in any one scene's UI script because three separate flows ask the same two
/// questions — the UGC couch PVP match start (09_PVPPlayMode), the couch PVP level editor's claim
/// prompts (08_PVPLevelEditor), and the device slot managers behind both.
/// </summary>
public static class InputGlyphUtility
{
    /// <summary>
    /// Name of the synthetic pad the on-screen touch controls spawn (see LeftStickTouchControl).
    /// </summary>
    private const string VirtualGamepadName = "VirtualGamepad";

    /// <summary>
    /// Physical pads only. The touch controls spawn a synthetic <c>VirtualGamepad</c> that reports as a
    /// perfectly ordinary <see cref="Gamepad"/>; without this filter it would claim a player slot on a
    /// phone and leave a real player with nothing to press.
    /// </summary>
    public static bool IsRealGamepad(InputDevice __device)
        => __device is Gamepad && __device.native && __device.name != VirtualGamepadName;

    /// <summary>
    /// Whether keyboard+mouse may own a player slot in this session.
    ///
    /// False on a mobile PLAYER. iOS reports a keyboard/mouse device on a bare handset with nothing
    /// attached, so a device-exists test there publishes a source nobody can press: every claim prompt
    /// reads "PRESS space", and the "connect a controller" message — the only thing that tells a phone
    /// player what the couch modes actually need — never appears, because a free source is still on offer.
    ///
    /// IN THE EDITOR the answer follows the ACTIVE BUILD TARGET, so switching the target to iOS (or
    /// Android) reproduces the handset's prompts at your desk — which is the only way to check this
    /// without a device build. The cost is that the keyboard then cannot claim a player in the editor
    /// either, exactly as on the phone; <see cref="EditorForceKeyboardMouse"/> (a toggle on
    /// InputSourceTracker in the boot scene) hands it back for anyone who needs to drive two players
    /// while the iOS target is active.
    ///
    /// Read live rather than through #if UNITY_IOS: the editor defines that symbol for the iOS target
    /// too, but a compile-time answer could not offer the override above, and Application.isMobilePlatform
    /// alone is false in the editor whatever the target — which is what left the editor showing the
    /// PRESS row while a phone showed something else.
    ///
    /// The couch modes are pad-only on a phone as a result. That is what they already were in practice —
    /// touch cannot claim a player (the synthetic VirtualGamepad is filtered by
    /// <see cref="IsRealGamepad"/>), and an iPad with a hardware keyboard is indistinguishable from a
    /// bare handset here: iOS surfaces both as the same device.
    /// </summary>
    public static bool KeyboardMouseCanClaim
    {
        get
        {
#if UNITY_EDITOR
            if (EditorForceKeyboardMouse) return true;

            UnityEditor.BuildTarget __target = UnityEditor.EditorUserBuildSettings.activeBuildTarget;
            return __target != UnityEditor.BuildTarget.iOS && __target != UnityEditor.BuildTarget.Android;
#else
            return !Application.isMobilePlatform;
#endif
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// EDITOR-ONLY override: keep keyboard+mouse claimable even while a mobile build target is active.
    ///
    /// Pushed in by InputSourceTracker from its inspector toggle rather than read from EditorPrefs, so
    /// the flag lives with the boot-scene object that owns device discovery and one lookup answers for
    /// every claim flow. Compiled out of a player entirely — a build decides from its own platform.
    /// </summary>
    public static bool EditorForceKeyboardMouse;
#endif

    /// <summary>
    /// True when this pad should be drawn with the PlayStation cross rather than the Xbox A glyph.
    ///
    /// Decided from the DEVICE, never from the build target. A PS5 build can have an Xbox pad attached,
    /// and the editor defines UNITY_PS5 whenever the active build target is PS5 — so a platform check up
    /// front would paint the cross on every pad, including in the editor, and a mixed PS + Xbox couch
    /// session could never show the right glyph for both.
    ///
    /// The platform IS consulted, but only as the last resort for a pad that answered none of the
    /// positive tests: on a PlayStation console an unrecognised pad is far more likely to be a DualSense
    /// than an Xbox pad, so defaulting to the console's own pad beats defaulting to Xbox.
    ///
    /// Ordering matters: PlayStation is proven first, then Xbox is proven (which rules PlayStation out),
    /// and only an unidentifiable pad reaches the platform fallback.
    /// </summary>
    public static bool IsPlaystationPad(Gamepad __pad)
    {
        if (__pad == null) return false;

        string __product = __pad.description.product;

        // --- Positively PlayStation? ---
        // On a PS5 console the layout "PS5DualSenseGamepad" resolves to DualSenseGamepad : DualShockGamepad,
        // and a DualSense on PC resolves to DualSenseGamepadPC : DualSenseGamepadHID : DualShockGamepad —
        // so the type test alone covers real hardware on both. The layout-ancestry and HID product checks
        // remain for pads surfaced by a driver that does not subclass DualShockGamepad.
        if (__pad is DualShockGamepad) return true;
        if (InputSystem.IsFirstLayoutBasedOnSecond(__pad.layout, "DualShockGamepad")) return true;
        if (ProductContainsAny(__product, "DualSense", "DualShock", "Wireless Controller")) return true;

        // --- Positively Xbox? Then it is definitely not PlayStation, whatever the platform. ---
        if (__pad is XInputController) return false;
        if (InputSystem.IsFirstLayoutBasedOnSecond(__pad.layout, "XInputController")) return false;
        if (ProductContainsAny(__product, "Xbox", "XInput")) return false;

        // --- Unidentifiable: fall back to whatever this platform's native pad is. ---
#if UNITY_PS5 || UNITY_PS4
        return true;
#else
        return false;
#endif
    }

    private static bool ProductContainsAny(string __product, params string[] __needles)
    {
        if (string.IsNullOrEmpty(__product)) return false;

        for (int __i = 0; __i < __needles.Length; __i++)
        {
            if (__product.IndexOf(__needles[__i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }
}
