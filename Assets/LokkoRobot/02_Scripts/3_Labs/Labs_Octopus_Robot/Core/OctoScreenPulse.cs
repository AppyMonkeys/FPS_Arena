using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Octo.Robot
{
    /// <summary>
    /// What one jolt of the screen does (see <see cref="OctoScreenPulse"/>), all at its fullest the moment it starts and
    /// easing off over its length. Each part at 0 is left alone, so whatever else drives it, such as the Jungle punch
    /// feedback's lens distortion, still shows.
    /// </summary>
    [Serializable]
    public struct OctoScreenPulseSettings
    {
        #region [ ===== Fields ===== ]

        [SuffixLabel("s", true)]
        [Tooltip("How long it takes to ease off, in seconds of real time. 0 for no jolt.")]
        [MinValue(0)] public float duration;

        [Tooltip("How far the picture bulges in (below 0) or pinches out (above 0), as the lens distortion effect " +
                 "has it. 0 leaves the lens alone.")]
        [Range(-100f, 100f)] public float lensDistortion;

        [LabelText("Lens Over Time")]
        [ShowIf("@lensDistortion != 0")]
        [Tooltip("How the lens goes over the jolt's length, from 0 to 1 across it, as a share of the Lens Distortion " +
                 "(below 0, the other way): a curve swinging either side of 0 makes the picture wobble, as the Coop " +
                 "Robot's landing does. Empty: up at once and smoothly back.")]
        public AnimationCurve lensCurve;

        [Tooltip("How far the colours split at the edges of the screen. Above 1 splits them further than the effect's own " +
                 "slider goes, as the Coop Robot's landing does.")]
        [Range(0f, 3f)] public float chromaticAberration;

        [LabelText("Colour Split Over Time")]
        [ShowIf("@chromaticAberration > 0")]
        [Tooltip("How the colour split goes over the jolt's length, from 0 to 1 across it, as a share of the Chromatic " +
                 "Aberration. Empty: up at once and smoothly back.")]
        public AnimationCurve chromaticCurve;

        [Tooltip("How dark the corners go.")]
        [Range(0f, 1f)] public float vignette;

        [ShowIf("@vignette > 0")]
        [ColorUsage(false)]
        [Tooltip("And in what colour: black, or red to say the player has been hurt.")]
        public Color vignetteColor;

        [LabelText("Flash")]
        [SuffixLabel("EV", true)]
        [Tooltip("How much brighter the whole picture goes for an instant, as exposure stops: the white frame of a " +
                 "heavy blow. 0 for none.")]
        [MinValue(0)] public float exposureFlash;

        [LabelText("Flash Length")]
        [ShowIf("@exposureFlash > 0")]
        [SuffixLabel("s", true)]
        [Tooltip("How long it stays that bright, in seconds of real time, before it drops away as fast.")]
        [MinValue(0)] public float exposureFlashTime;

        [LabelText("Colour Drain")]
        [Tooltip("How far the colours are drained, as colour grading's saturation: -100 for black and white.")]
        [Range(-100f, 0f)] public float saturation;

        #endregion
    }

    /// <summary>
    /// A short jolt of the whole screen, for a hit the player should feel: the picture bulges in (lens distortion),
    /// its colours split at the edges (chromatic aberration), the corners darken (vignette), it flashes bright for an
    /// instant and loses its colour, as much of each as the settings it is played with ask, then eases back out.
    /// Used when a robot's punch lands (see OctoCameraEffectHandler), when the player's robot lands from a jump or a
    /// fall (the picture wobbling, as the Coop Robot's does), and when a robot's stomp throws the octopus back.
    /// <para>
    /// Made the first time it is needed, as a post-processing volume of its own (Post Processing v2), global, on
    /// the layer the camera's post-processing reads, above the level's own volumes. It is a child of nothing, in
    /// the scene that is open, and goes with it; the next pulse after that makes a new one. Runs on unscaled time,
    /// so a hit stop does not hold it.
    /// </para>
    /// </summary>
    public class OctoScreenPulse : MonoBehaviour
    {
        #region [ ===== Constants ===== ]

        /// <summary>How long the jolt takes to come on, in seconds; the rest of the duration it eases off.</summary>
        private const float RiseTime = 0.06f;

        /// <summary>The stomp's jolt at full strength: how far the lens bulges in, how far the colours split, and how dark the corners go.</summary>
        private const float StompLensDistortion = -45f;
        private const float StompChromaticAberration = 1f;
        private const float StompVignette = 0.45f;

        /// <summary>Above every volume in the level.</summary>
        private const float Priority = 100f;

        #endregion

        #region [ ===== Static State ===== ]

        private static OctoScreenPulse _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        #endregion

        #region [ ===== Private State ===== ]

        private PostProcessVolume _volume;
        private LensDistortion _lens;
        private ChromaticAberration _chromatic;
        private Vignette _vignette;
        private ColorGrading _grading;

        private OctoScreenPulseSettings _settings;
        private float _strength;
        private float _startedAt = -1f;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// The stomp's jolt: lens, colour split and dark corners together. <paramref name="__strength"/> from 0
        /// (nothing) to 1 (full), over <paramref name="__duration"/> seconds. A pulse while one is playing starts it
        /// again from the top. Does nothing if the camera has no post-processing.
        /// </summary>
        public static void Play(float __strength, float __duration)
        {
            var __settings = new OctoScreenPulseSettings
            {
                duration = __duration,
                lensDistortion = StompLensDistortion,
                chromaticAberration = StompChromaticAberration,
                vignette = StompVignette,
                vignetteColor = Color.black,
            };

            Play(__settings, __strength);
        }

        /// <summary>
        /// A jolt as <paramref name="__settings"/> describe it, at <paramref name="__strength"/> of their size (0 to 1).
        /// A pulse while one is playing starts it again from the top. Does nothing if the camera has no
        /// post-processing.
        /// </summary>
        public static void Play(in OctoScreenPulseSettings __settings, float __strength = 1f)
        {
            if (__strength <= 0f || __settings.duration <= 0f) return;

            if (_instance == null) _instance = Create();
            if (_instance == null) return;

            _instance._settings = __settings;
            _instance._strength = Mathf.Clamp01(__strength);
            _instance._startedAt = Time.unscaledTime;
            _instance.SetOverrides();
            _instance.enabled = true;
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Update()
        {
            if (_volume == null) return;

            float __time = _startedAt < 0f ? float.MaxValue : Time.unscaledTime - _startedAt;
            float __length = Mathf.Max(_settings.duration, _settings.exposureFlashTime * 2f);
            if (__time >= __length)
            {
                _volume.weight = 0f;
                _startedAt = -1f;
                enabled = false;
                return;
            }

            // Straight up, then smoothly back down.
            float __amount = __time < RiseTime
                ? __time / RiseTime
                : 1f - (__time - RiseTime) / Mathf.Max(0.01f, _settings.duration - RiseTime);
            __amount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(__amount)) * _strength;

            // The flash: full for its length, then gone in as long again.
            float __flash = 0f;
            if (_settings.exposureFlash > 0f && _settings.exposureFlashTime > 0f)
            {
                __flash = __time < _settings.exposureFlashTime
                    ? 1f
                    : 1f - Mathf.Clamp01((__time - _settings.exposureFlashTime) / _settings.exposureFlashTime);
                __flash *= _strength;
            }

            // The lens and the colour split follow curves of their own where they have them.
            float __across = Mathf.Clamp01(__time / Mathf.Max(0.01f, _settings.duration));
            float __lens = HasKeys(_settings.lensCurve) ? _settings.lensCurve.Evaluate(__across) * _strength : __amount;
            float __chromatic = HasKeys(_settings.chromaticCurve) ? _settings.chromaticCurve.Evaluate(__across) * _strength : __amount;

            _volume.weight = 1f;
            _lens.intensity.value = _settings.lensDistortion * __lens;
            _chromatic.intensity.value = _settings.chromaticAberration * Mathf.Max(0f, __chromatic);
            _vignette.intensity.value = _settings.vignette * __amount;
            _grading.postExposure.value = _settings.exposureFlash * __flash;
            _grading.saturation.value = _settings.saturation * __amount;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this)) _instance = null;
            if (_volume == null) return;

            PostProcessProfile __profile = _volume.sharedProfile;
            if (__profile == null) return;

            for (int __i = 0; __i < __profile.settings.Count; __i++)
            {
                if (__profile.settings[__i] != null) Destroy(__profile.settings[__i]);
            }

            Destroy(__profile);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private static bool HasKeys(AnimationCurve __curve)
        {
            return __curve != null && __curve.length > 0;
        }

        /// <summary>
        /// Only the parts this pulse uses are laid over the level's own settings; the rest show as they would without
        /// it. The vignette's colour goes with it while it is on.
        /// </summary>
        private void SetOverrides()
        {
            _lens.intensity.overrideState = !Mathf.Approximately(_settings.lensDistortion, 0f);
            _chromatic.intensity.overrideState = _settings.chromaticAberration > 0f;
            _vignette.intensity.overrideState = _settings.vignette > 0f;
            _vignette.color.overrideState = _settings.vignette > 0f;
            _vignette.color.value = _settings.vignetteColor;
            _grading.postExposure.overrideState = _settings.exposureFlash > 0f;
            _grading.saturation.overrideState = !Mathf.Approximately(_settings.saturation, 0f);
        }

        /// <summary>The volume, on the first layer the camera's post-processing reads. Null without one.</summary>
        private static OctoScreenPulse Create()
        {
            Camera __camera = Camera.main;
            PostProcessLayer __layer = __camera != null ? __camera.GetComponent<PostProcessLayer>() : null;
            if (__layer == null) __layer = FindFirstObjectByType<PostProcessLayer>();
            if (__layer == null || __layer.volumeLayer.value == 0) return null;

            int __mask = __layer.volumeLayer.value;
            int __layerIndex = 0;
            while ((__mask & (1 << __layerIndex)) == 0) __layerIndex++;

            var __lens = ScriptableObject.CreateInstance<LensDistortion>();
            __lens.enabled.Override(true);
            __lens.intensity.Override(0f);

            var __chromatic = ScriptableObject.CreateInstance<ChromaticAberration>();
            __chromatic.enabled.Override(true);
            __chromatic.intensity.Override(0f);

            var __vignette = ScriptableObject.CreateInstance<Vignette>();
            __vignette.enabled.Override(true);
            __vignette.color.Override(Color.black);
            __vignette.intensity.Override(0f);

            // Only the exposure and the saturation: the grading mode, tone mapping and the rest stay the level's.
            var __grading = ScriptableObject.CreateInstance<ColorGrading>();
            __grading.enabled.Override(true);
            __grading.postExposure.Override(0f);
            __grading.saturation.Override(0f);

            PostProcessVolume __volume = PostProcessManager.instance.QuickVolume(__layerIndex, Priority, __lens, __chromatic, __vignette, __grading);
            if (__volume == null) return null;

            __volume.weight = 0f;
            __volume.gameObject.name = "Octo Screen Pulse";

            // A quick volume is made hidden and never destroyed with its scene, so in the Editor one would be
            // left behind by every Play session. Made an ordinary object of the scene that is open, it goes with it.
            __volume.gameObject.hideFlags = HideFlags.None;

            var __pulse = __volume.gameObject.AddComponent<OctoScreenPulse>();
            __pulse._volume = __volume;
            __pulse._lens = __lens;
            __pulse._chromatic = __chromatic;
            __pulse._vignette = __vignette;
            __pulse._grading = __grading;
            __pulse.enabled = false;
            return __pulse;
        }

        #endregion
    }
}
