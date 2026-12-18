using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The player robot's dash, seen (the dash itself: <see cref="OctoRobotMotor.TryDash"/>). The robot has no dash
    /// animation: it holds its idle pose and slides, so the legs carry the speed.
    /// <list type="bullet">
    /// <item>Leg boosters: a jet out of the back of each heel for as long as the dash lasts (OctoRobot_DashBooster): a
    /// flare as it sets off, a hot flame with a glow at the nozzle, and a streak of burning cubes and embers left behind
    /// each leg. They burn at full while the dash is at full speed and die down as it eases off (Weakest). On the ground
    /// and in the air; none in water.</item>
    /// <item>Ground sparks: while the dash slides it along the ground, sparks off the soles of its feet thrown back and up,
    /// and a low streak of dust behind each foot (the booster's At Sole part, moved to the foot).</item>
    /// <item>In a glide: the same jets for as long as the robot's jetpack (<see cref="OctoRobotJetpack"/>) glides, out of the
    /// middle of its soles (its feet hang toes down in the air), pointing down and leaning back as it goes, with the flare
    /// as it fires up; their size is on the jetpack's settings (Effects, Thruster, Leg Boosters). A dash in a glide has
    /// them its way while it lasts. None in water.</item>
    /// <item>The dash's hit: where a dash meets a red robot or a pogo it knocks back (OctoRobotCombat's
    /// <see cref="OctoRobotCombat.Rammed"/>), a burst (OctoRobot_DashImpact): a white-hot flash and a star of orange
    /// blades flat across the contact, on real time so they show through the hit stop, then sparks and dark grit thrown
    /// the way it is knocked and a dark puff of air, on game time, bursting out as the hit stop ends. The burst goes with
    /// what it hit: it is kept on that robot or pogo as it is shoved away, for as long as it lasts, not left behind where
    /// they met. A red robot also flashes all over, as under a punch. The hit stop itself is OctoRobotCombat's.</item>
    /// </list>
    /// <para>
    /// The effects are laid out for a robot of Size 1 and play at its <see cref="OctoRobot.Size"/> times the settings'
    /// sizes (Pilot tab, Dash look and Dash hit). Their particles speed up with that scale and their gravity and
    /// speed-squared drag do not, so those are scaled to match, as for the robot's other effects.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(OctoRobot))]
    [TypeInfoBox("The dash's look: a booster jet out of the back of each heel and sparks off the soles while it slides, " +
                 "and a burst where it knocks back a red robot or a pogo. Sizes, the hit stop and the flash are on the " +
                 "settings asset (Pilot tab, Dash look and Dash hit). The same jets burn out of its feet while the jetpack " +
                 "glides (size on the jetpack's settings: Effects, Thruster, Leg Boosters).")]
    public class OctoRobotDashEffects : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Leg Boosters", "A jet out of the back of each heel while it dashes. Sizes: settings asset, Pilot tab, Dash look")]
        [AssetsOnly]
        [Tooltip("OctoRobot_DashBooster, one copy for each leg: Ignition (the flare as it sets off), the burning jet (Jet, " +
                 "Core Glow, Exhaust, Embers) and At Sole (Sole Sparks, Sole Dust), which is moved to the foot on the ground. " +
                 "Laid out for a robot of Size 1, its forward the way the flame goes.")]
        private GameObject _boosterPrefab;

        [SerializeField]
        [TitleGroup("Leg Boosters")]
        [LabelText("Nozzle")]
        [SuffixLabel("× Size", true)]
        [Tooltip("Where each jet comes out, from the foot's bone, in the robot's own space for a robot of Size 1 (times its " +
                 "Size): x outwards from its middle, y up, z ahead. The back of the heel block, measured on the idle pose the " +
                 "dash holds (2026-12-16).")]
        private Vector3 _nozzle = new Vector3(0f, 0.4f, -2.2f);

        [SerializeField]
        [TitleGroup("Leg Boosters")]
        [LabelText("Aim Down")]
        [SuffixLabel("degrees", true)]
        [Tooltip("How far below straight back the jets point, so that their flame licks the ground behind it.")]
        [Range(0f, 45f)] private float _aimDown = 10f;

        [SerializeField]
        [TitleGroup("Leg Boosters")]
        [LabelText("Weakest")]
        [Tooltip("How hard the jets still burn at the very end of a dash, as a share of their full burn: full while the dash " +
                 "goes at its full speed, dying down to this as it eases off to its Speed After.")]
        [Range(0f, 1f)] private float _weakest = 0.3f;

        [SerializeField]
        [TitleGroup("Leg Boosters In A Glide", "The same jets out of its feet while the jetpack glides. Size: the jetpack's settings, Effects > Thruster")]
        [LabelText("Nozzle (Right Foot)")]
        [SuffixLabel("foot bone's own space", true)]
        [Tooltip("Where each jet comes out in a glide: the middle of the sole, on the foot's bone, in that bone's own space, " +
                 "for the right foot (the left foot's is the same with x turned round). Measured at the middle of the sole's " +
                 "bottom face on the idle pose (2026-12-16). In the air the foot hangs toes down, so it is about 7-8 m below " +
                 "the ankle at the robot's Size 5.06, with nothing of the foot under it.")]
        private Vector3 _glideSole = new Vector3(-0.168f, 0.146f, -0.007f);

        [SerializeField]
        [TitleGroup("Leg Boosters In A Glide")]
        [LabelText("Trail Back")]
        [SuffixLabel("degrees", true)]
        [Tooltip("How far back from straight down the jets lean at full glide speed, against the way it goes. Straight down " +
                 "while it hovers on the spot.")]
        [Range(0f, 80f)] private float _glideTrail = 30f;

        [SerializeField]
        [TitleGroup("Dash Hit", "Where it meets what it knocks back. Size, hit stop and flash: settings asset, Pilot tab, Dash hit")]
        [AssetsOnly]
        [Tooltip("OctoRobot_DashImpact: played where the dash meets a red robot or a pogo it knocks back, its forward the way " +
                 "that is knocked, and carried along with it as it is shoved away. Laid out for a robot of Size 1.")]
        private GameObject _impactPrefab;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>The booster's part that is moved to the foot, on the ground.</summary>
        private const string SoleName = "At Sole";

        /// <summary>The booster's flare as it sets off: played once, not kept burning.</summary>
        private const string IgnitionName = "Ignition";

        /// <summary>How many impacts can be playing at once.</summary>
        private const int ImpactCopies = 3;

        /// <summary>How far above the ground under a foot its sparks start, for a robot of Size 1 (times its Size).</summary>
        private const float SoleLift = 0.15f;

        /// <summary>How steeply up from straight back the sparks off a sole are thrown, as a share of straight up.</summary>
        private const float SoleThrowUp = 0.6f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotMotor _motor;
        private OctoRobotCombat _combat;
        private OctoRobotWater _water;
        private OctoRobotJetpack _jetpack;
        private bool _started;
        private bool _subscribed;

        /// <summary>One booster for each leg, left then right, made the first time the robot dashes. Never serialized.</summary>
        [NonSerialized] private Booster[] _boosters;

        /// <summary>The bursts of its hits, made the first time it knocks something back. Never serialized.</summary>
        [NonSerialized] private Impact[] _impacts;
        private int _nextImpact;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Boosters Burning")]
        private bool _burning;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Boosters Burning In A Glide")]
        private bool _gliding;

        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Soles Sparking")]
        private bool _soles;

        #endregion

        #region [ ===== Nested Types ===== ]

        /// <summary>A copy of an effect: its systems, and how each was made (gravity, drag, rates), which are scaled.</summary>
        private class Pooled
        {
            public Transform root;
            public ParticleSystem[] systems;
            public float[] gravity;
            public float[] drag;
            public float[] ratePerSecond;
            public float[] ratePerMetre;

            public Pooled(GameObject __copy)
            {
                root = __copy.transform;
                systems = __copy.GetComponentsInChildren<ParticleSystem>(true);
                gravity = new float[systems.Length];
                drag = new float[systems.Length];
                ratePerSecond = new float[systems.Length];
                ratePerMetre = new float[systems.Length];

                for (int __i = 0; __i < systems.Length; __i++)
                {
                    ParticleSystem __system = systems[__i];
                    gravity[__i] = __system.main.gravityModifierMultiplier;
                    drag[__i] = __system.limitVelocityOverLifetime.dragMultiplier;
                    ratePerSecond[__i] = __system.emission.rateOverTimeMultiplier;
                    ratePerMetre[__i] = __system.emission.rateOverDistanceMultiplier;
                    __system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            /// <summary>
            /// Scales it to <paramref name="__scale"/>: the copy itself, and its systems' gravity and speed-squared drag,
            /// which do not grow with it as their speeds do.
            /// </summary>
            public void Fit(float __scale)
            {
                root.localScale = Vector3.one * __scale;
                for (int __i = 0; __i < systems.Length; __i++)
                {
                    ParticleSystem __system = systems[__i];
                    if (__system == null) continue;

                    ParticleSystem.MainModule __main = __system.main;
                    __main.gravityModifierMultiplier = gravity[__i] * __scale;

                    ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                    if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = drag[__i] / __scale;
                }
            }

            /// <summary>
            /// Its rates at <paramref name="__strength"/> of how they were made. Per metre is for a copy of Size 1: a bigger one
            /// leaves its cubes as far apart for its size, so fewer to the metre.
            /// </summary>
            public void SetRates(float __strength, float __scale)
            {
                for (int __i = 0; __i < systems.Length; __i++)
                {
                    ParticleSystem __system = systems[__i];
                    if (__system == null) continue;

                    ParticleSystem.EmissionModule __emission = __system.emission;
                    __emission.rateOverTimeMultiplier = ratePerSecond[__i] * __strength;
                    __emission.rateOverDistanceMultiplier = ratePerMetre[__i] * __strength / Mathf.Max(0.01f, __scale);
                }
            }

            /// <summary>Starts it afresh; or, without <paramref name="__clear"/>, goes on making more, what it made before living on.</summary>
            public void Play(bool __clear = true)
            {
                for (int __i = 0; __i < systems.Length; __i++)
                {
                    if (systems[__i] == null) continue;

                    if (__clear) systems[__i].Clear(false);
                    systems[__i].Play(false);
                }
            }

            /// <summary>Stops it making more; what it has made lives on, unless <paramref name="__clear"/>.</summary>
            public void Stop(bool __clear)
            {
                for (int __i = 0; __i < systems.Length; __i++)
                {
                    if (systems[__i] == null) continue;

                    systems[__i].Stop(false, __clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        /// <summary>One leg's booster: its foot's bone, its burning jet, its flare and its sole's sparks, each a copy of its own.</summary>
        private sealed class Booster
        {
            public bool right;
            public Transform foot;
            public Pooled jet;
            public Pooled ignition;
            public Pooled sole;
        }

        /// <summary>
        /// A copy of the dash's hit: the burst, under an anchor of its own out at the scene root, never turned or scaled,
        /// which its particles live in (Custom simulation space). The anchor is kept on what the dash knocked back, so the
        /// whole burst, what it has thrown out included, goes with that as it is shoved away.
        /// </summary>
        private sealed class Impact
        {
            public Transform anchor;
            public Pooled burst;

            /// <summary>What it goes with: what the dash knocked back. Null once the burst is over, or that is gone.</summary>
            public Transform follows;

            /// <summary>Whether any of it is still to be seen, or still to come.</summary>
            public bool IsAlive
            {
                get
                {
                    foreach (ParticleSystem __system in burst.systems)
                    {
                        if (__system != null && __system.IsAlive(false)) return true;
                    }

                    return false;
                }
            }
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _combat = GetComponent<OctoRobotCombat>();
            _water = GetComponentInChildren<OctoRobotWater>(true);
            if (_water == null) _water = GetComponentInParent<OctoRobotWater>();
            _jetpack = GetComponent<OctoRobotJetpack>();
        }

        private void Start()
        {
            // The robot hands out its motor from its own Awake, which may have run after this one's.
            _started = true;
            Subscribe();
        }

        private void OnEnable()
        {
            if (_started) Subscribe();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                if (_motor != null) _motor.Dashed -= HandleDashed;
                if (_combat != null) _combat.Rammed -= HandleRammed;
                if (_jetpack != null) _jetpack.Ignited -= HandleJetpackIgnited;
            }

            _subscribed = false;
            StopBurning(true);
        }

        private void OnDestroy()
        {
            // The bursts of its hits are out at the scene root (see PlayImpact): they go with the robot.
            if (_impacts != null)
            {
                foreach (Impact __impact in _impacts)
                {
                    if (__impact != null && __impact.anchor != null) Destroy(__impact.anchor.gameObject);
                }
            }

            // The soles and the flares are moved out from under their boosters (see MakeBoosters): they go with the robot.
            if (_boosters == null) return;

            foreach (Booster __booster in _boosters)
            {
                if (__booster == null) continue;
                if (__booster.sole != null && __booster.sole.root != null) Destroy(__booster.sole.root.gameObject);
                if (__booster.ignition != null && __booster.ignition.root != null) Destroy(__booster.ignition.root.gameObject);
            }
        }

        // After the robot has been posed, leaned by its jetpack (which runs ahead of this) and moved for the frame: the jets
        // go where its feet are now. A dash in a glide has the jets while it lasts; the glide has them back after it. The
        // bursts of its hits go where what they hit has been shoved to this frame.
        private void LateUpdate()
        {
            TickImpacts();
            if (_burning) TickBurning();
            if (!_burning) TickGlide();
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private void Subscribe()
        {
            if (_subscribed || _robot == null) return;

            _motor = _robot.Motor;
            if (_motor == null) return;

            _subscribed = true;
            _motor.Dashed += HandleDashed;
            if (_combat != null) _combat.Rammed += HandleRammed;
            if (_jetpack != null) _jetpack.Ignited += HandleJetpackIgnited;
        }

        /// <summary>Whether it is driven, not parked, reeling, dead or gone.</summary>
        private bool CanPlay => _robot != null && !_robot.IsGone && _robot.State == RobotState.Active && _robot.Config != null;

        private bool InWater => _water != null && _water.InWater;

        /// <summary>The way the flames go: back from the way it dashes, a little down (Aim Down).</summary>
        private Quaternion FlameTurn
        {
            get
            {
                Vector3 __way = _motor != null ? _motor.DashWay : Vector3.zero;
                __way.y = 0f;
                if (__way.sqrMagnitude < 0.0001f) __way = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                __way = __way.sqrMagnitude > 0.0001f ? __way.normalized : Vector3.forward;

                float __down = _aimDown * Mathf.Deg2Rad;
                Vector3 __flame = -__way * Mathf.Cos(__down) + Vector3.down * Mathf.Sin(__down);
                return Quaternion.LookRotation(__flame, Vector3.up);
            }
        }

        /// <summary>
        /// Makes the two boosters the first time they are needed: a copy of the booster for each leg under the robot, with
        /// its flare and its sole taken out from under it into copies of their own, so each is placed, scaled and played on
        /// its own. False when there is no booster or no legs to put it on.
        /// </summary>
        private bool MakeBoosters()
        {
            if (_boosters != null) return _boosters.Length > 0;

            _boosters = Array.Empty<Booster>();
            Animator __animator = _robot.Animation != null ? _robot.Animation.Animator : null;
            if (_boosterPrefab == null || __animator == null || !__animator.isHuman) return false;

            var __made = new Booster[2];
            for (int __side = 0; __side < 2; __side++)
            {
                bool __right = __side == 1;
                Transform __foot = __animator.GetBoneTransform(__right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
                if (__foot == null) return false;

                GameObject __copy = Instantiate(_boosterPrefab, transform);
                __copy.name = _boosterPrefab.name + (__right ? "_R" : "_L");

                // The flare and the sole come out first, so the jet's copy holds only the jet.
                Transform __ignition = __copy.transform.Find(IgnitionName);
                Transform __sole = __copy.transform.Find(SoleName);
                if (__ignition != null) __ignition.SetParent(transform, false);
                if (__sole != null) __sole.SetParent(transform, false);

                __made[__side] = new Booster
                {
                    right = __right,
                    foot = __foot,
                    jet = new Pooled(__copy),
                    ignition = __ignition != null ? new Pooled(__ignition.gameObject) : null,
                    sole = __sole != null ? new Pooled(__sole.gameObject) : null,
                };
            }

            _boosters = __made;
            return true;
        }

        /// <summary>Where the jet comes out of one leg: the back of its heel, from its foot's bone (Nozzle).</summary>
        private Vector3 NozzleOf(Booster __booster)
        {
            Vector3 __offset = _nozzle;
            if (!__booster.right) __offset.x = -__offset.x;
            return __booster.foot.position + transform.rotation * (__offset * _robot.Size);
        }

        /// <summary>
        /// Where one foot's sparks start: on the ground under the middle of the foot, a little up, and the way they are thrown,
        /// back from the dash and up.
        /// </summary>
        private void SoleOf(Booster __booster, Quaternion __flameTurn, out Vector3 __at, out Quaternion __turn)
        {
            __at = _robot.Animation.GetFootPosition(__booster.right, transform) + Vector3.up * (SoleLift * _robot.Size);

            Vector3 __back = __flameTurn * Vector3.forward;
            __back.y = 0f;
            __back = __back.sqrMagnitude > 0.0001f ? __back.normalized : -transform.forward;
            __turn = Quaternion.LookRotation((__back + Vector3.up * SoleThrowUp).normalized, Vector3.up);
        }

        /// <summary>
        /// The boosters as the dash sets off: each leg's flare and jet, at the settings' Leg Boosters, and its sole's sparks
        /// at their Ground Sparks if it is on the ground. None in water.
        /// </summary>
        private void Ignite()
        {
            OctoRobotConfig __config = _robot.Config;
            if (InWater || (__config.dashBoosterSize <= 0f && __config.dashGroundSparksSize <= 0f) || !MakeBoosters()) return;

            float __jetScale = __config.dashBoosterSize * _robot.Size;
            Quaternion __flameTurn = FlameTurn;

            foreach (Booster __booster in _boosters)
            {
                if (__jetScale > 0f)
                {
                    Vector3 __nozzle = NozzleOf(__booster);
                    __booster.jet.root.SetPositionAndRotation(__nozzle, __flameTurn);
                    __booster.jet.Fit(__jetScale);
                    __booster.jet.SetRates(1f, __jetScale);
                    __booster.jet.Play();

                    if (__booster.ignition != null)
                    {
                        __booster.ignition.root.SetPositionAndRotation(__nozzle, __flameTurn);
                        __booster.ignition.Fit(__jetScale);
                        __booster.ignition.Play();
                    }
                }
                else
                {
                    __booster.jet.Stop(true);
                }
            }

            // A dash in a glide: the jets are the dash's while it lasts (they were just started afresh, its way).
            _gliding = false;
            _burning = true;
            _soles = false;
            TickSoles(__flameTurn, 1f);
        }

        /// <summary>
        /// While the dash lasts: the jets follow the heels, burning less as the dash eases off (Weakest), and the soles spark
        /// while it is on the ground. Out when the dash is over, or the robot is reeling, in water or not driven.
        /// </summary>
        private void TickBurning()
        {
            if (_motor == null || !_motor.IsDashing || !CanPlay || InWater || _boosters == null)
            {
                StopBurning(false);
                return;
            }

            float __strength = Mathf.Lerp(_weakest, 1f, _motor.DashWeight);
            float __jetScale = _robot.Config.dashBoosterSize * _robot.Size;
            Quaternion __flameTurn = FlameTurn;

            if (__jetScale > 0f)
            {
                foreach (Booster __booster in _boosters)
                {
                    __booster.jet.root.SetPositionAndRotation(NozzleOf(__booster), __flameTurn);
                    __booster.jet.SetRates(__strength, __jetScale);
                }
            }

            TickSoles(__flameTurn, __strength);
        }

        /// <summary>The soles' sparks this frame: at the feet while it is on the ground, out while it is in the air.</summary>
        private void TickSoles(Quaternion __flameTurn, float __strength)
        {
            float __scale = _robot.Config.dashGroundSparksSize * _robot.Size;
            bool __on = __scale > 0f && _motor.IsGrounded && _robot.Animation != null;

            foreach (Booster __booster in _boosters)
            {
                if (__booster.sole == null) continue;

                if (!__on)
                {
                    if (_soles) __booster.sole.Stop(false);
                    continue;
                }

                SoleOf(__booster, __flameTurn, out Vector3 __at, out Quaternion __turn);
                __booster.sole.root.SetPositionAndRotation(__at, __turn);
                if (!_soles) __booster.sole.Fit(__scale);
                __booster.sole.SetRates(__strength, __scale);
                if (!_soles) __booster.sole.Play();
            }

            _soles = __on;
        }

        /// <summary>The jets and soles stop making more; what they made fades out where it is, unless <paramref name="__clear"/>.</summary>
        private void StopBurning(bool __clear)
        {
            if (_boosters != null)
            {
                foreach (Booster __booster in _boosters)
                {
                    if (__booster == null) continue;

                    __booster.jet?.Stop(__clear);
                    __booster.sole?.Stop(__clear);
                    if (__clear) __booster.ignition?.Stop(true);
                }
            }

            _burning = false;
            _gliding = false;
            _soles = false;
        }

        /// <summary>How big the jets are in a glide: the jetpack's settings' Leg Boosters times the robot's Size; 0 for none.</summary>
        private float GlideJetScale => _jetpack != null && _jetpack.Settings != null ? Mathf.Max(0f, _jetpack.Settings.legBoosterSize) * _robot.Size : 0f;

        /// <summary>Whether the jets burn for the glide now: the jetpack flying the robot, driven, out of the water, the jets wanted.</summary>
        private bool GlideBurns => _jetpack != null && _jetpack.IsFlying && CanPlay && !InWater && GlideJetScale > 0f;

        /// <summary>
        /// Where the jet comes out of one leg in a glide: the middle of its sole, on its foot's bone (Nozzle (Right Foot),
        /// Leg Boosters In A Glide; mirrored for the left foot), so it goes with the foot however it hangs and the body leans.
        /// </summary>
        private Vector3 GlideNozzleOf(Booster __booster)
        {
            Vector3 __sole = _glideSole;
            if (!__booster.right) __sole.x = -__sole.x;
            return __booster.foot.TransformPoint(__sole);
        }

        /// <summary>
        /// The way the flames go in a glide: straight down while it hovers, leaning back against the way it goes as it gets up
        /// to glide speed, by up to Trail Back.
        /// </summary>
        private Quaternion GlideTurn
        {
            get
            {
                Vector3 __ahead = _motor != null ? Vector3.ProjectOnPlane(_motor.Velocity, Vector3.up) : Vector3.zero;
                if (__ahead.sqrMagnitude < 0.01f) __ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                __ahead = __ahead.sqrMagnitude > 0.0001f ? __ahead.normalized : Vector3.forward;

                float __back = _glideTrail * _jetpack.TravelShare * Mathf.Deg2Rad;
                Vector3 __flame = Vector3.down * Mathf.Cos(__back) - __ahead * Mathf.Sin(__back);
                return Quaternion.LookRotation(__flame, __ahead);
            }
        }

        /// <summary>
        /// While the jetpack glides (and no dash has the jets): the jets burn out of the middle of its soles, at the jetpack's
        /// settings' Leg Boosters Size, following the feet. Out when the glide ends, or the robot is reeling, in
        /// water or not driven.
        /// No sparks off the soles: it is off the ground.
        /// </summary>
        private void TickGlide()
        {
            if (!GlideBurns || !MakeBoosters())
            {
                if (_gliding) StopGlide();
                return;
            }

            float __scale = GlideJetScale;
            Quaternion __turn = GlideTurn;

            foreach (Booster __booster in _boosters)
            {
                __booster.jet.root.SetPositionAndRotation(GlideNozzleOf(__booster), __turn);
                if (_gliding) continue;

                // Lit (or back after a dash): on from what the dash left, not cleared.
                __booster.jet.Fit(__scale);
                __booster.jet.SetRates(1f, __scale);
                __booster.jet.Play(false);
            }

            _gliding = true;
        }

        /// <summary>The glide's jets stop making more; what they made fades out where it is.</summary>
        private void StopGlide()
        {
            if (_boosters != null)
            {
                foreach (Booster __booster in _boosters) __booster?.jet?.Stop(false);
            }

            _gliding = false;
        }

        /// <summary>
        /// The burst where the dash met <paramref name="__point"/>, turned the way what it met is knocked
        /// (<paramref name="__push"/>), at the settings' Impact (Dash hit) times the robot's Size. Nothing at 0. It goes
        /// with <paramref name="__follow"/>, what was knocked back, as that is shoved away (see <see cref="TickImpacts"/>);
        /// without one it stays where it was played.
        /// </summary>
        private void PlayImpact(Vector3 __point, Vector3 __push, Transform __follow)
        {
            float __scale = _robot.Config.dashHitImpactSize * _robot.Size;
            if (_impactPrefab == null || __scale <= 0f) return;

            if (_impacts == null)
            {
                _impacts = new Impact[ImpactCopies];
                for (int __c = 0; __c < ImpactCopies; __c++)
                {
                    // Out at the scene root, not under this robot, which goes on past what it hit. Its particles live in
                    // the anchor's space, which is the world's moved along: the burst looks as made, and moves with it.
                    Transform __anchor = new GameObject(_impactPrefab.name + "_" + __c).transform;
                    GameObject __copy = Instantiate(_impactPrefab, __anchor);
                    __copy.name = _impactPrefab.name;

                    var __made = new Impact { anchor = __anchor, burst = new Pooled(__copy) };
                    foreach (ParticleSystem __system in __made.burst.systems)
                    {
                        if (__system == null) continue;

                        ParticleSystem.MainModule __main = __system.main;
                        __main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                        __main.customSimulationSpace = __anchor;
                    }

                    _impacts[__c] = __made;
                }
            }

            Impact __impact = _impacts[_nextImpact % ImpactCopies];
            _nextImpact = (_nextImpact + 1) % ImpactCopies;

            Vector3 __way = Vector3.ProjectOnPlane(__push, Vector3.up);
            if (__way.sqrMagnitude < 0.0001f) __way = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (__way.sqrMagnitude < 0.0001f) __way = Vector3.forward;

            // Cleared before it is moved, so nothing of its last hit is carried over to this one.
            __impact.burst.Stop(true);
            __impact.follows = __follow;
            __impact.anchor.SetPositionAndRotation(__follow != null ? __follow.position : __point, Quaternion.identity);
            __impact.burst.root.SetPositionAndRotation(__point, Quaternion.LookRotation(__way.normalized, Vector3.up));
            __impact.burst.Fit(__scale);
            __impact.burst.Play();
        }

        /// <summary>
        /// Keeps each burst of a hit on what it knocked back, moved as that has been shoved this frame, till the burst is
        /// over or that is gone. Moved only, never turned: a robot turning as it reels does not swing it round.
        /// </summary>
        private void TickImpacts()
        {
            if (_impacts == null) return;

            foreach (Impact __impact in _impacts)
            {
                if (__impact == null || __impact.follows == null) continue;

                if (!__impact.IsAlive)
                {
                    __impact.follows = null;
                    continue;
                }

                __impact.anchor.position = __impact.follows.position;
            }
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        /// <summary>The robot has set off on a dash: the boosters light.</summary>
        private void HandleDashed()
        {
            if (!CanPlay) return;

            Ignite();
        }

        /// <summary>
        /// The jetpack has fired up into a glide: a flare out of the middle of each sole, pointing down, as the jets light (they
        /// burn from this frame's LateUpdate on: see <see cref="TickGlide"/>).
        /// </summary>
        private void HandleJetpackIgnited(OctoRobotJetpack __jetpack)
        {
            if (!GlideBurns || !MakeBoosters()) return;

            float __scale = GlideJetScale;
            Quaternion __turn = GlideTurn;
            foreach (Booster __booster in _boosters)
            {
                if (__booster.ignition == null) continue;

                __booster.ignition.root.SetPositionAndRotation(GlideNozzleOf(__booster), __turn);
                __booster.ignition.Fit(__scale);
                __booster.ignition.Play();
            }
        }

        /// <summary>
        /// The dash has knocked back <paramref name="__target"/>, meeting it at <paramref name="__point"/>: the impact there,
        /// going with it as it is shoved away, and a red robot flashes all over (Flash The Robot Hit). The hit stop is
        /// OctoRobotCombat's.
        /// </summary>
        private void HandleRammed(IRobotRammable __target, Vector3 __point, Vector3 __push)
        {
            if (_robot == null || _robot.Config == null) return;

            // A robot, or a pogo's health, which is on the pogo that is knocked about.
            PlayImpact(__point, __push, __target is Component __hit && __hit != null ? __hit.transform : null);

            if (_robot.Config.dashHitFlash && __target is OctoRobot __robotHit && __robotHit.TryGetComponent(out OctoRobotEffects __effects))
            {
                __effects.PlayBodyFlash();
            }
        }

        #endregion
    }
}
