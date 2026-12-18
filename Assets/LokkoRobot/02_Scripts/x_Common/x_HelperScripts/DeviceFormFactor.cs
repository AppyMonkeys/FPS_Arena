using UnityEngine;

/// <summary>
/// iPhone-vs-iPad, which one iOS build has to answer at runtime because it serves both.
///
/// ON DEVICE the answer comes from UnityEngine.iOS.Device.generation and is exact. IN THE EDITOR that returns
/// Unknown, so it falls back to guessing from the Game view's aspect ratio - and that guess is load-bearing:
/// around thirty callers branch on it, including which CharacterCameraSettings asset Player applies and which
/// min/max the camera settings read. A Game view under 1.6:1 reads as iPad, so setting the build target to iOS is
/// NOT enough to test the iPhone path, which looks exactly like an override being ignored.
///
/// Hence <see cref="EditorOverride"/>: Lokko > Device Form Factor lets you pin the answer while working in the
/// editor. It lives here rather than in any one caller so all of them agree. Auto keeps the original heuristic,
/// and nothing here exists in a player build.
/// </summary>
public static class DeviceFormFactor
{
#if UNITY_EDITOR

    public enum FormFactorOverride { Auto, IPhone, IPad }

    private const string PREF_KEY  = "Lokko.DeviceFormFactor.EditorOverride";
    private const string MENU_ROOT = "Lokko/Device Form Factor/";
    private const string MENU_AUTO   = MENU_ROOT + "Auto (Game view aspect ratio)";
    private const string MENU_IPHONE = MENU_ROOT + "Force iPhone";
    private const string MENU_IPAD   = MENU_ROOT + "Force iPad";

    /// <summary>
    /// Editor-only pin for the form factor. Kept in EditorPrefs, matching LokkoBuildVariants: it is a per-machine
    /// working preference, so it must not dirty an asset or reach source control.
    /// </summary>
    public static FormFactorOverride EditorOverride
    {
        get => (FormFactorOverride)UnityEditor.EditorPrefs.GetInt(PREF_KEY, 0);
        set => UnityEditor.EditorPrefs.SetInt(PREF_KEY, (int)value);
    }

    [UnityEditor.MenuItem(MENU_AUTO, false, 0)]   private static void SetAuto()   => EditorOverride = FormFactorOverride.Auto;
    [UnityEditor.MenuItem(MENU_IPHONE, false, 1)] private static void SetIPhone() => EditorOverride = FormFactorOverride.IPhone;
    [UnityEditor.MenuItem(MENU_IPAD, false, 2)]   private static void SetIPad()   => EditorOverride = FormFactorOverride.IPad;

    [UnityEditor.MenuItem(MENU_AUTO, true)]
    private static bool ValidateAuto()   { UnityEditor.Menu.SetChecked(MENU_AUTO,   EditorOverride == FormFactorOverride.Auto);   return true; }
    [UnityEditor.MenuItem(MENU_IPHONE, true)]
    private static bool ValidateIPhone() { UnityEditor.Menu.SetChecked(MENU_IPHONE, EditorOverride == FormFactorOverride.IPhone); return true; }
    [UnityEditor.MenuItem(MENU_IPAD, true)]
    private static bool ValidateIPad()   { UnityEditor.Menu.SetChecked(MENU_IPAD,   EditorOverride == FormFactorOverride.IPad);   return true; }

    /// <summary>Human-readable state, for inspector readouts that would otherwise report a misleading branch.</summary>
    public static string EditorOverrideDescription => EditorOverride switch
    {
        FormFactorOverride.IPhone => "forced iPhone via Lokko > Device Form Factor",
        FormFactorOverride.IPad   => "forced iPad via Lokko > Device Form Factor",
        _                         => null,
    };

#endif

    public static bool IsIPad()
    {
#if UNITY_EDITOR
        // Deliberately ahead of the UNITY_IOS gate: forcing a form factor is also how you exercise the iOS camera
        // and player sets from a PC/PS5 target, which the build tool's Platform Variants table already allows.
        if (EditorOverride == FormFactorOverride.IPad)   return true;
        if (EditorOverride == FormFactorOverride.IPhone) return false;
#endif

#if UNITY_IOS
#if UNITY_EDITOR
        // UnityEngine.iOS.Device.generation is Unknown in the Editor, so detect iPad via
        // landscape screen aspect ratio instead - iPhone ~2.16, iPad ~1.33 - matching the
        // same heuristic used by ScaleToFitContainer.IsPhone(). Works with Device Simulator.
        float __w = Mathf.Max(Screen.width, Screen.height);
        float __h = Mathf.Min(Screen.width, Screen.height);
        return (__w / __h) < 1.6f;
#else
        return UnityEngine.iOS.Device.generation.ToString().StartsWith("iPad");
#endif
#else
        return false;
#endif
    }

    public static bool IsIPhone()
    {
#if UNITY_EDITOR
        if (EditorOverride == FormFactorOverride.IPhone) return true;
        if (EditorOverride == FormFactorOverride.IPad)   return false;
#endif

#if UNITY_IOS
        return !IsIPad();
#else
        return false;
#endif
    }

    /// <summary>
    /// The timescale gameplay should run at when "unpaused"/at normal speed. 0.9 on iPhone, 1 everywhere else.
    /// </summary>
    public static float NormalTimeScale => IsIPhone() ? 1f : 1f;
}
