using System.Collections.Generic;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace Octo.Robot
{
    /// <summary>
    /// The jetpack's meter, drawn just above the jetpack on the robot's back, laid out as the 2D levels' ability icon
    /// (CustomAbilityImageUI, which the robot's code cannot reach): the jetpack's picture on a dark disc with the glide
    /// button under it, a ring round it showing what is left in the meter, and the dark sweep of the cooldown over it.
    /// A canvas in the world, made by the jetpack as the level starts from its settings' Meter Prefab (OctoRobot_JetpackMeter,
    /// built by Tools > Octopus Robot > Add Jetpack). It is not parented to the jetpack: each frame it is put just above the
    /// jetpack's Meter Point (the top middle of the jetpack), turned to face the camera, so it does not turn, lean or bank
    /// with the robot, and brought toward the camera until it is in front of all of the robot, so that turning the camera
    /// never makes the robot cut into it (made smaller to match, so on screen it looks the same); its size and gap are the
    /// settings' (Effects, Meter, Place). Shown while the octopus drives the robot that has the jetpack.
    /// <para>
    /// It pops in as the jetpack is picked up. The ring runs down as it glides, turning red and pulsing below the
    /// settings' Low At, and fills again as the meter refills. With too little to fire up, the picture dims, and Circle
    /// only shakes the meter. Run dry, the dark sweep covers it and winds back as the cooldown runs, the ring filling in
    /// grey; the picture punches as it is ready again. The button's picture (Circle, B or C) follows the device in use, as
    /// on the 2D icon (a DeviceLayoutSwitcher on the prefab).
    /// </para>
    /// <para>The colours are on the jetpack's settings (Effects, Meter); how it moves is here.</para>
    /// </summary>
    [TypeInfoBox("The jetpack's meter, drawn just above the jetpack, facing the camera: made by the jetpack " +
                 "as the level starts. Built by Tools > Octopus Robot > Add Jetpack; its colours, size and place are on the " +
                 "jetpack's settings (Effects, Meter).")]
    [DisallowMultipleComponent]
    // After the Cinemachine brain (100) has placed the camera, and after the robot is posed and leaned (up to the hammer's
    // scripts, 1000): it faces this frame's camera over this frame's jetpack.
    [DefaultExecutionOrder(1200)]
    public class OctoRobotJetpackMeter : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [TabGroup("Tabs", "Parts", SdfIconType.LayersFill, TextColor = "#9FD8FF")]
        [TitleGroup("Tabs/Parts/Parts", "As on the 2D levels' ability icon")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("What pops in, and shakes when there is too little to fire up: the icon with its ring and its button.")]
        [SerializeField] private RectTransform _indicator;

        [TitleGroup("Tabs/Parts/Parts")]
        [ChildGameObjectsOnly]
        [Tooltip("The soft glow behind it, warming to the ring's colour while it glides.")]
        [SerializeField] private Image _glow;

        [TitleGroup("Tabs/Parts/Parts")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The ring round the icon showing what is left: a disc filled round (Radial 360) behind the dark disc.")]
        [SerializeField] private Image _fuelRing;

        [TitleGroup("Tabs/Parts/Parts")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The jetpack's picture (the settings' Icon). Punches as it is ready again.")]
        [SerializeField] private Image _icon;

        [TitleGroup("Tabs/Parts/Parts")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The dark sweep over the icon while it is out: a disc filled round (Radial 360), winding back as the " +
                 "cooldown runs.")]
        [SerializeField] private Image _cooldownSweep;

        [TabGroup("Tabs", "Motion", SdfIconType.Activity, TextColor = "#FFB36B")]
        [TitleGroup("Tabs/Motion/Picked Up", "As the 2D icon pops in")]
        [LabelText("Pop To")]
        [SuffixLabel("× its size", true)]
        [Tooltip("How big it grows as the jetpack is picked up, before it settles back.")]
        [MinValue(1)] [SerializeField] private float _popScale = 1.5f;

        [TitleGroup("Tabs/Motion/Picked Up")]
        [LabelText("Pop Time")]
        [SuffixLabel("s each way", true)]
        [Tooltip("How long it takes to grow, and again to settle back.")]
        [MinValue(0.01)] [SerializeField] private float _popTime = 0.25f;

        [TitleGroup("Tabs/Motion/Ready Again", "Out of the cooldown, or refilled past Least To Start")]
        [LabelText("Punch")]
        [SuffixLabel("× its size", true)]
        [Tooltip("How hard the picture punches out as it can fire up again.")]
        [MinValue(0)] [SerializeField] private float _readyPunch = 0.15f;

        [TitleGroup("Tabs/Motion/Ready Again")]
        [LabelText("Punch Time")]
        [SuffixLabel("s", true)]
        [MinValue(0.01)] [SerializeField] private float _readyPunchTime = 0.35f;

        [TitleGroup("Tabs/Motion/Too Little", "Circle pressed with too little to fire up")]
        [LabelText("Shake")]
        [SuffixLabel("of its own units", true)]
        [Tooltip("How far it shakes from side to side, in the meter's own units (its ring is 184 of them across).")]
        [MinValue(0)] [SerializeField] private float _deniedShake = 14f;

        [TitleGroup("Tabs/Motion/Too Little")]
        [LabelText("Shake Time")]
        [SuffixLabel("s", true)]
        [MinValue(0.01)] [SerializeField] private float _deniedShakeTime = 0.3f;

        [TitleGroup("Tabs/Motion/Ring And Icon")]
        [LabelText("Ring Follow")]
        [SuffixLabel("s", true)]
        [Tooltip("How closely the ring follows the meter: about how long it takes to catch up.")]
        [MinValue(0)] [SerializeField] private float _ringFollow = 0.08f;

        [TitleGroup("Tabs/Motion/Ring And Icon")]
        [LabelText("Low Pulse Every")]
        [SuffixLabel("s", true)]
        [Tooltip("How long one pulse of the red ring takes while the meter is low.")]
        [MinValue(0.05)] [SerializeField] private float _lowPulseEvery = 0.4f;

        [TitleGroup("Tabs/Motion/Ring And Icon")]
        [LabelText("Low Pulse Depth")]
        [Tooltip("How far the red ring fades in each pulse: 0 not at all, 1 out of sight.")]
        [Range(0f, 1f)] [SerializeField] private float _lowPulseDepth = 0.55f;

        [TitleGroup("Tabs/Motion/Ring And Icon")]
        [LabelText("Dimmed Icon")]
        [Tooltip("How see-through the picture is while it cannot fire up (as the 2D icon in its cooldown).")]
        [Range(0f, 1f)] [SerializeField] private float _dimmedAlpha = 0.5f;

        [TitleGroup("Tabs/Motion/Ring And Icon")]
        [LabelText("Glow While Gliding")]
        [Tooltip("How far the glow behind it takes on the ring's colour while it glides.")]
        [Range(0f, 1f)] [SerializeField] private float _glideGlowTint = 0.6f;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How quickly the picture dims and comes back, as the share of the way a second.</summary>
        private const float DimRate = 8f;

        /// <summary>How often the punches and the shake swing, a second (as the 2D icon's).</summary>
        private const float SwingFrequency = 10f;

        /// <summary>
        /// A drawn part of the robot further than this from the meter, in the robot's heights, is not kept clear of (the
        /// hammer thrown far away): the meter would only be brought toward the camera for nothing.
        /// </summary>
        private const float ClearWithin = 2f;

        /// <summary>The least distance in front of the camera the meter is brought to, as a share of the camera's near clip distance.</summary>
        private const float NearestShare = 4f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobotJetpack _jetpack;
        private Transform _point;
        private readonly List<Renderer> _robotParts = new List<Renderer>();
        private float _ownScale = 1f;
        private float _ownWidth;
        private float _ownBelow;
        private Canvas _canvas;
        private bool _shown;
        private bool _wasHeld;
        private bool _wasStarved;
        private float _ringFill;
        private float _ringFillEase;
        private float _iconAlpha = 1f;
        private float _pulseTime;
        private Vector3 _indicatorHome;
        private Color _glowColour = Color.white;
        private Color _iconColour = Color.white;
        private Sequence _pop;
        private Tween _punch;
        private Tween _shake;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>The jetpack it shows.</summary>
        public OctoRobotJetpack Jetpack => _jetpack;

        /// <summary>Whether it is showing.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool IsShown => _shown;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>(true);
            if (_canvas == null) _canvas = GetComponentInChildren<Canvas>(true);

            // As made: one of its own units is this much of the jetpack's, so that its ring fits the disc. Its width, and
            // how far its bottom (the glide button's picture, the lowest of its parts) is below its middle, in its own units.
            _ownScale = Mathf.Abs(transform.localScale.x);
            _ownWidth = transform is RectTransform __rect ? __rect.rect.width : 0f;
            _ownBelow = transform is RectTransform __own ? Mathf.Max(0f, -__own.rect.yMin) : 0f;

            if (_indicator != null) _indicatorHome = _indicator.localPosition;
            if (_glow != null) _glowColour = _glow.color;
            if (_icon != null) _iconColour = _icon.color;
            SetShown(false);
        }

        private void OnDestroy()
        {
            Unbind();
            StopMotion();
        }

        private void LateUpdate()
        {
            OctoRobotJetpack __jetpack = _jetpack;
            OctoRobot __robot = __jetpack != null ? __jetpack.Robot : null;
            bool __held = __jetpack != null && __jetpack.IsHeld;

            SetShown(__held && __jetpack.isActiveAndEnabled && __robot != null && __robot.InputSource != null);
            if (!_shown)
            {
                _wasHeld = __held;
                return;
            }

            // Picked up while showing (the robot walks into it, so it is being driven): it pops in.
            if (__held && !_wasHeld) Pop();
            _wasHeld = __held;

            Place(__jetpack.Settings, Camera.main);
            Draw(__jetpack, Time.unscaledDeltaTime);
        }

        #endregion

        #region [ ===== Public Methods ===== ]

        /// <summary>
        /// Shows <paramref name="__jetpack"/>, as it is now, just above <paramref name="__point"/> (its Meter Point, the top
        /// middle of the jetpack): called by the jetpack as it makes the meter.
        /// </summary>
        public void Bind(OctoRobotJetpack __jetpack, Transform __point)
        {
            Unbind();
            _jetpack = __jetpack;
            _point = __point;
            FindRobotParts(__jetpack);
            if (_jetpack == null) return;

            _jetpack.Denied += HandleDenied;

            OctoRobotJetpackSettings __settings = _jetpack.Settings;
            if (_icon != null && __settings != null && __settings.icon != null) _icon.sprite = __settings.icon;

            _wasHeld = _jetpack.IsHeld;
            _wasStarved = IsStarved(_jetpack);
            _ringFill = _jetpack.Fuel;
            _ringFillEase = 0f;
            _iconAlpha = _wasStarved ? _dimmedAlpha : 1f;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void Unbind()
        {
            if (_jetpack == null) return;

            _jetpack.Denied -= HandleDenied;
            _jetpack = null;
        }

        private void SetShown(bool __shown)
        {
            if (_shown == __shown && _canvas != null && _canvas.enabled == __shown) return;

            _shown = __shown;
            if (_canvas != null) _canvas.enabled = __shown;
        }

        /// <summary>Whether it cannot fire up for want of fuel: run dry and not out of the cooldown, or below Least To Start.</summary>
        private static bool IsStarved(OctoRobotJetpack __jetpack)
        {
            switch (__jetpack.Phase)
            {
                case JetpackPhase.FlamedOut:
                case JetpackPhase.Cooling:
                    return true;

                case JetpackPhase.Ready:
                    return __jetpack.Settings != null && __jetpack.Fuel < __jetpack.Settings.leastToStart;

                default:
                    return false;
            }
        }

        /// <summary>
        /// The robot's drawn parts the meter is kept clear of: its body, the jetpack and the hammer (shown or not; those
        /// hidden are passed over each frame). Meshes only: its effects (flame, smoke, streaks) may go through the meter.
        /// </summary>
        private void FindRobotParts(OctoRobotJetpack __jetpack)
        {
            _robotParts.Clear();

            OctoRobot __robot = __jetpack != null ? __jetpack.Robot : null;
            Transform __drawn = __robot != null && __robot.Animation != null && __robot.Animation.Animator != null
                ? __robot.Animation.Animator.transform
                : __robot != null ? __robot.transform : null;
            if (__drawn == null) return;

            foreach (Renderer __renderer in __drawn.GetComponentsInChildren<Renderer>(true))
            {
                if (__renderer is SkinnedMeshRenderer || __renderer is MeshRenderer) _robotParts.Add(__renderer);
            }
        }

        /// <summary>
        /// Just above the jetpack, as big as the settings ask, and turned as the camera is, not as the robot is, so it reads
        /// upright and face on however the robot turns, leans or banks. Its middle is lifted from the Meter Point (the top
        /// middle of the jetpack) along its own up by its half height and Gap Above The Jetpack, so its bottom clears the
        /// jetpack as the camera sees it. It is then brought along the line from the camera (so it stays in the same place on
        /// screen) until it is in front of every drawn part of the robot by Clear Of The Robot, and made smaller as it comes,
        /// so it looks the same size: turning the camera, the robot never cuts into it. From in front of the robot it shows
        /// over its head. With no camera, it stands above the jetpack facing out of its back.
        /// </summary>
        private void Place(OctoRobotJetpackSettings __settings, Camera __camera)
        {
            if (_point == null) return;

            float __size = __settings != null ? __settings.meterSize : 1f;
            float __scale = _ownScale * Mathf.Abs(_point.lossyScale.x) * __size;
            float __lift = (_ownBelow + (__settings != null ? __settings.meterGap : 0f) * _ownWidth) * __scale;

            if (__camera == null)
            {
                transform.localScale = new Vector3(__scale, __scale, __scale);
                transform.SetPositionAndRotation(_point.position + _point.up * __lift, _point.rotation);
                return;
            }

            // How far in front of the camera (along its view) its middle is, and the nearest of the robot's drawn parts.
            Transform __view = __camera.transform;
            Vector3 __eye = __view.position;
            Vector3 __ahead = __view.forward;
            Vector3 __over = _point.position + __view.up * __lift;
            float __overDepth = Vector3.Dot(__over - __eye, __ahead);
            float __nearest = __overDepth;
            float __within = ClearWithin * (_jetpack != null ? _jetpack.BodyHeight : 0f);

            for (int __i = 0; __i < _robotParts.Count; __i++)
            {
                Renderer __part = _robotParts[__i];
                if (__part == null || !__part.enabled || !__part.gameObject.activeInHierarchy) continue;

                Bounds __box = __part.bounds;
                if (__within > 0f && (__box.center - __over).sqrMagnitude > __within * __within) continue;

                Vector3 __half = __box.extents;
                float __front = Vector3.Dot(__box.center - __eye, __ahead) -
                                (Mathf.Abs(__ahead.x) * __half.x + Mathf.Abs(__ahead.y) * __half.y + Mathf.Abs(__ahead.z) * __half.z);
                if (__front < __nearest) __nearest = __front;
            }

            // Its face is square to the view, so all of it is at one depth: in front of that nearest part by the clearance.
            float __clearance = __settings != null ? __settings.meterClearance * _ownWidth * __scale : 0f;
            float __depth = Mathf.Max(__nearest - __clearance, NearestShare * __camera.nearClipPlane);
            if (__overDepth <= __depth || __overDepth <= 0f)
            {
                // Already in front of all of it (or behind the camera): where it is.
                __depth = __overDepth;
            }

            Vector3 __at = __over;
            if (__depth < __overDepth)
            {
                // Along the line to the camera, so it stays in the same place on screen, and smaller so it looks the same size.
                __at = __eye + (__over - __eye) * (__depth / __overDepth);
                __scale *= __depth / __overDepth;
            }

            transform.localScale = new Vector3(__scale, __scale, __scale);
            transform.SetPositionAndRotation(__at, __view.rotation);
        }

        private void Draw(OctoRobotJetpack __jetpack, float __deltaTime)
        {
            OctoRobotJetpackSettings __settings = __jetpack.Settings;
            if (__settings == null) return;

            JetpackPhase __phase = __jetpack.Phase;
            bool __out = __phase == JetpackPhase.FlamedOut || __phase == JetpackPhase.Cooling;
            bool __starved = IsStarved(__jetpack);

            // Ready again: out of the cooldown, or refilled past Least To Start.
            if (_wasStarved && !__starved && __phase == JetpackPhase.Ready) Punch();
            _wasStarved = __starved;

            // The ring: what is left, or, cooling, how far through the cooldown (the meter fills with it).
            _ringFill = _ringFollow > 0f && __deltaTime > 0f
                ? Mathf.SmoothDamp(_ringFill, __jetpack.Fuel, ref _ringFillEase, _ringFollow, Mathf.Infinity, __deltaTime)
                : __jetpack.Fuel;
            _fuelRing.fillAmount = Mathf.Clamp01(_ringFill);

            Color __ring;
            if (__out)
            {
                __ring = __settings.coolingColour;
            }
            else if (__jetpack.IsLow)
            {
                _pulseTime += __deltaTime;
                float __pulse = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * _pulseTime / _lowPulseEvery);
                __ring = __settings.lowColour;
                __ring.a *= 1f - _lowPulseDepth * __pulse;
            }
            else
            {
                __ring = __starved ? __settings.lowColour : __settings.fuelColour;
            }

            if (!__jetpack.IsLow) _pulseTime = 0f;
            _fuelRing.color = __ring;

            // The glow warms to the ring's colour while it glides.
            if (_glow != null)
            {
                Color __glow = Color.Lerp(_glowColour, __ring, __jetpack.GlideWeight * _glideGlowTint);
                __glow.a = _glowColour.a;
                _glow.color = __glow;
            }

            // The picture dims while it cannot fire up.
            _iconAlpha = Mathf.MoveTowards(_iconAlpha, __starved ? _dimmedAlpha : 1f, DimRate * __deltaTime);
            Color __icon = _iconColour;
            __icon.a *= _iconAlpha;
            _icon.color = __icon;

            // The dark sweep while it is out: full on the way down, winding back as the cooldown runs.
            if (_cooldownSweep.gameObject.activeSelf != __out) _cooldownSweep.gameObject.SetActive(__out);
            if (__out) _cooldownSweep.fillAmount = __phase == JetpackPhase.Cooling ? 1f - __jetpack.CooldownDone : 1f;
        }

        /// <summary>As the 2D icon as an ability is picked up: it grows, then settles back.</summary>
        private void Pop()
        {
            if (_indicator == null) return;

            if (_pop.isAlive) _pop.Stop();
            _indicator.localScale = Vector3.one;
            _pop = Sequence.Create()
                .Chain(Tween.Scale(_indicator, Vector3.one * _popScale, _popTime))
                .Chain(Tween.Scale(_indicator, Vector3.one, _popTime));
        }

        /// <summary>As the 2D icon at the end of its cooldown: the picture punches out.</summary>
        private void Punch()
        {
            if (_icon == null || _readyPunch <= 0f) return;

            if (_punch.isAlive) _punch.Stop();
            _icon.transform.localScale = Vector3.one;
            _punch = Tween.PunchScale(_icon.transform, Vector3.one * _readyPunch, _readyPunchTime, SwingFrequency);
        }

        private void HandleDenied(OctoRobotJetpack __jetpack)
        {
            if (!_shown || _indicator == null || _deniedShake <= 0f) return;

            if (_shake.isAlive) _shake.Stop();
            _indicator.localPosition = _indicatorHome;
            _shake = Tween.ShakeLocalPosition(_indicator, new Vector3(_deniedShake, 0f, 0f), _deniedShakeTime, SwingFrequency);
        }

        private void StopMotion()
        {
            if (_pop.isAlive) _pop.Stop();
            if (_punch.isAlive) _punch.Stop();
            if (_shake.isAlive) _shake.Stop();
        }

        #endregion
    }
}
