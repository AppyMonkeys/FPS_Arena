using System;
using ScriptableObjectArchitecture;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// A robot in the lab's water, which the octopus swims in. Where it breaks the surface, going in and coming out, it
    /// throws up a splash with the octopus's splash sound, and it keeps track of whether it is in and where the surface
    /// is. Whoever drives it takes the camera under with it from that (see OctopusRobotPilot), and with the camera the
    /// underwater look and the underwater ambience. While it is in, it also wades: its top speed is the settings' Max
    /// Speed In Water, its walk plays at their Walk Animation Speed In Water, and its own time runs at their Pace In
    /// Water (<see cref="OctoRobotMotor.TimeScale"/>), so everything else it does, from its stomps to its jumps, plays
    /// slower, as in slow motion, with the same animations; its turning and its punches at their own Turn Speed In
    /// Water and Punch Speed In Water. The paces and the walk ease in and out over a moment, so it slows as it goes in.
    /// <para>
    /// Water is found the way the octopus finds it: trigger volumes on the Water layer, here any its capsule touches.
    /// The robot is in once its feet are below that water's surface, and out again once they are a little above it,
    /// so that one walking at the waterline does not splash in and out at every step.
    /// </para>
    /// <para>
    /// The splash is the crocodiles' one, Water_Splash_Big, played on the surface straight above the robot's feet, as
    /// big as the robot (Water Splash Size on the settings, Movement tab). A few copies are made the first time one
    /// plays and used in turn. They are made at the scene's root, not under the robot: their particles move with the
    /// object they are on, and under the robot they would walk off with it.
    /// </para>
    /// <para>
    /// Nothing happens while the robot dies or comes back: a robot that respawns is taken out of the water without a
    /// splash. One falling far enough to count as out of the level is let reach water under it first (see
    /// <see cref="IsOverWater"/>), so that it goes in with its splash before it dies.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(OctoRobot))]
    public class OctoRobotWater : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Water", "How big the splash plays is on the settings asset, Movement tab")]
        [Tooltip("Layers the water volumes are on: the Water layer, as for the octopus.")]
        private LayerMask _waterMask = 1 << 4;

        [SerializeField]
        [TitleGroup("Water")]
        [AssetsOnly]
        [Tooltip("The splash where the robot breaks the water's surface, going in and coming out: Water_Splash_Big, " +
                 "the crocodiles' splash. Played as big as the robot.")]
        private GameObject _splashPrefab;

        [SerializeField]
        [TitleGroup("Water")]
        [AssetsOnly]
        [Tooltip("Raised, with where the splash is, as it plays: the octopus's splash sound, OctoWaterSplashSound, " +
                 "played by the game's sound manager (only there when the game starts from Boot). Left empty, the " +
                 "splash is silent.")]
        private Vector3GameEvent _splashSound;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>
        /// How far above the surface the feet have to come to count as out of the water again, in metres for a robot
        /// as built (times its Size).
        /// </summary>
        private const float LeaveMargin = 0.5f;

        /// <summary>The shortest time between two splashes, in seconds.</summary>
        private const float SplashCooldown = 0.5f;

        /// <summary>How many splashes can be playing at once.</summary>
        private const int SplashCopies = 3;

        /// <summary>The most water volumes looked at in one go.</summary>
        private const int MaxWaterHits = 8;

        /// <summary>How long the robot's paces (<see cref="OctoRobotMotor.TimeScale"/> and the rest) take to change going in or out of the water, in seconds.</summary>
        private const float PaceBlendTime = 0.25f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private readonly Collider[] _waterHits = new Collider[MaxWaterHits];

        private bool _inWater;
        private bool _looked;
        private float _surfaceHeight = float.NegativeInfinity;
        private Vector3 _surfacePoint;
        private Collider _waterVolume;
        private float _nextSplashAt;

        /// <summary>How far the robot's paces have gone over to their water values: 0 on land, 1 in water.</summary>
        private float _paceBlend;

        // The splash copies, made the first time one plays, with each system's gravity and drag as made. Never
        // serialized: the Editor's script reload would bring a null array back as an empty one, and they would never
        // be made.
        [NonSerialized] private SplashCopy[] _splashes;
        private int _nextSplash;
        private float _splashPrefabScale = 1f;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether the robot's feet are in water.</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool InWater => _inWater;

        /// <summary>
        /// The height of the surface of the water the robot is in, or was last in. Negative infinity before it has
        /// been in any.
        /// </summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [SuffixLabel("m", true)]
        public float SurfaceHeight => _surfaceHeight;

        /// <summary>The water volume the robot is in, or was last in. Null before it has been in any.</summary>
        public Collider WaterVolume => _waterVolume;

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// Whether there is water for the robot to come down into: water its capsule already touches, or any straight
        /// below its feet, however far down. Asked of a robot falling: one over water is let reach it before its fall
        /// counts as leaving the level, so that it goes in with its splash.
        /// </summary>
        public bool IsOverWater()
        {
            if (_robot == null) return false;
            if (FindWater(out _, out _, out _)) return true;

            return Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, Mathf.Infinity, _waterMask, QueryTriggerInteraction.Collide);
        }

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
        }

        private void OnEnable()
        {
            if (_robot != null) _robot.Respawned += HandleRespawned;
        }

        private void OnDisable()
        {
            if (_robot != null)
            {
                _robot.Respawned -= HandleRespawned;
                if (_robot.Motor != null) _robot.Motor.Wading = false;
                SetPaces(0f);
            }

            // Switched back on, it starts over quietly from wherever it is then.
            _looked = false;
        }

        private void OnDestroy()
        {
            if (_splashes == null) return;

            for (int __i = 0; __i < _splashes.Length; __i++)
            {
                if (_splashes[__i] != null && _splashes[__i].root != null) Destroy(_splashes[__i].root);
            }

            _splashes = null;
        }

        private void Update()
        {
            if (_robot == null) return;

            bool __found = FindWater(out float __surface, out Vector3 __point, out Collider __volume);
            if (__found)
            {
                _surfaceHeight = __surface;
                _surfacePoint = __point;
                _waterVolume = __volume;
            }

            float __feet = transform.position.y;
            bool __in = __found && __feet < (_inWater ? __surface + LeaveMargin * _robot.Size : __surface);

            // Wading: the motor reads the top speeds from the settings every time, so they can be tuned while it plays.
            OctoRobotMotor __motor = _robot.Motor;
            if (__motor != null) __motor.Wading = __in && _robot.Config != null;
            SetPaces(Mathf.MoveTowards(_paceBlend, __in ? 1f : 0f, Time.deltaTime / PaceBlendTime));

            if (__in == _inWater && _looked) return;

            bool __quiet = !_looked || _robot.IsGone || _robot.State == RobotState.Dead || _robot.State == RobotState.Respawning;
            _looked = true;

            if (__in == _inWater) return;
            _inWater = __in;

            if (!__quiet) Splash(_surfacePoint);
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        // Back where it started: looked at again quietly, so leaving the water it died in makes no splash, and back
        // to its full pace at once.
        private void HandleRespawned(OctoRobot __robot)
        {
            _looked = false;
            SetPaces(0f);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Puts the robot's paces <paramref name="__blend"/> of the way from their land values (1) to the settings' water
        /// ones: its own time (Pace In Water), its turning (Turn Speed In Water) and its punches (Punch Speed In Water);
        /// and its walk as far from its Walk Animation Speed to its Walk Animation Speed In Water
        /// (<see cref="OctoRobotMotor.WaterShare"/>, which the animation handler plays the walk at).
        /// </summary>
        private void SetPaces(float __blend)
        {
            _paceBlend = __blend;

            OctoRobotMotor __motor = _robot != null ? _robot.Motor : null;
            if (__motor == null) return;

            OctoRobotConfig __config = _robot.Config;
            if (__config == null) __blend = 0f;

            __motor.WaterShare = __blend;
            __motor.TimeScale = Mathf.Lerp(1f, __config != null ? __config.waterTimeScale : 1f, __blend);
            __motor.TurnTimeScale = Mathf.Lerp(1f, __config != null ? __config.waterTurnSpeed : 1f, __blend);
            __motor.PunchTimeScale = Mathf.Lerp(1f, __config != null ? __config.waterPunchSpeed : 1f, __blend);
        }

        /// <summary>
        /// The water the robot's capsule is touching, if any: the height of its surface, the point on that surface
        /// straight above the robot's feet, and the volume itself. With more than one, the one whose surface is highest.
        /// </summary>
        private bool FindWater(out float __surface, out Vector3 __point, out Collider __volume)
        {
            __surface = float.NegativeInfinity;
            __point = transform.position;
            __volume = null;

            OctoRobotMotor __motor = _robot.Motor;
            CapsuleCollider __capsule = __motor != null && __motor.Motor != null ? __motor.Motor.Capsule : null;
            if (__capsule == null) return false;

            Transform __capsuleTransform = __capsule.transform;
            Vector3 __up = __capsuleTransform.up;
            Vector3 __centre = __capsuleTransform.TransformPoint(__capsule.center);
            float __half = Mathf.Max(0f, __capsule.height * 0.5f - __capsule.radius);

            int __count = Physics.OverlapCapsuleNonAlloc(__centre - __up * __half, __centre + __up * __half, __capsule.radius,
                _waterHits, _waterMask, QueryTriggerInteraction.Collide);

            Vector3 __feet = transform.position;
            bool __found = false;
            for (int __i = 0; __i < __count; __i++)
            {
                Collider __water = _waterHits[__i];
                if (__water == null) continue;

                // Cast down onto this water alone from just above it. Going in through its side, where there is no top
                // surface overhead, the top of its bounds is used.
                Bounds __bounds = __water.bounds;
                Vector3 __from = new Vector3(__feet.x, __bounds.max.y + 0.1f, __feet.z);
                float __top = __water.Raycast(new Ray(__from, Vector3.down), out RaycastHit __hit, __bounds.size.y + 0.2f)
                    ? __hit.point.y
                    : __bounds.max.y;

                if (__found && __top <= __surface) continue;

                __found = true;
                __surface = __top;
                __point = new Vector3(__feet.x, __top, __feet.z);
                __volume = __water;
            }

            return __found;
        }

        /// <summary>The splash and its sound at <paramref name="__at"/>, on the surface, unless one has just played.</summary>
        private void Splash(Vector3 __at)
        {
            if (Time.time < _nextSplashAt) return;
            _nextSplashAt = Time.time + SplashCooldown;

            if (_splashSound != null) _splashSound.Raise(__at);
            PlaySplashEffect(__at);
        }

        /// <summary>
        /// Plays the next splash copy at <paramref name="__at"/>, as big as the settings and the robot's Size make it.
        /// Its particles speed up with its scale while gravity and speed-squared drag do not, so those are scaled to
        /// match, keeping the shape of the splash at any size.
        /// </summary>
        private void PlaySplashEffect(Vector3 __at)
        {
            OctoRobotConfig __config = _robot.Config;
            if (_splashPrefab == null || __config == null || __config.waterSplashSize <= 0f) return;

            if (_splashes == null) MakeSplashes();

            SplashCopy __splash = _splashes[_nextSplash % SplashCopies];
            _nextSplash = (_nextSplash + 1) % SplashCopies;
            if (__splash == null || __splash.root == null) return;

            // The splash as made is played at its prefab's own scale: this is how many times that.
            float __grow = __config.waterSplashSize * _robot.Size;

            Transform __transform = __splash.root.transform;
            __transform.SetPositionAndRotation(__at, Quaternion.identity);
            __transform.localScale = Vector3.one * (_splashPrefabScale * __grow);

            for (int __i = 0; __i < __splash.systems.Length; __i++)
            {
                ParticleSystem __system = __splash.systems[__i];
                if (__system == null) continue;

                ParticleSystem.MainModule __main = __system.main;
                __main.gravityModifierMultiplier = __splash.gravity[__i] * __grow;

                ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = __splash.drag[__i] / __grow;

                __system.Clear(false);
                __system.Play(false);
            }
        }

        /// <summary>Makes the splash copies at the scene's root, stopped, and notes each system's gravity and drag.</summary>
        private void MakeSplashes()
        {
            _splashPrefabScale = Mathf.Max(0.0001f, _splashPrefab.transform.localScale.x);
            _splashes = new SplashCopy[SplashCopies];

            for (int __c = 0; __c < SplashCopies; __c++)
            {
                GameObject __copy = Instantiate(_splashPrefab);
                __copy.name = name + " " + _splashPrefab.name + "_" + __c;

                ParticleSystem[] __systems = __copy.GetComponentsInChildren<ParticleSystem>(true);
                var __splash = new SplashCopy
                {
                    root = __copy,
                    systems = __systems,
                    gravity = new float[__systems.Length],
                    drag = new float[__systems.Length],
                };

                for (int __i = 0; __i < __systems.Length; __i++)
                {
                    if (__systems[__i] == null) continue;

                    __splash.gravity[__i] = __systems[__i].main.gravityModifierMultiplier;
                    __splash.drag[__i] = __systems[__i].limitVelocityOverLifetime.dragMultiplier;
                    __systems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                _splashes[__c] = __splash;
            }
        }

        /// <summary>One splash copy: its object, its systems, and each system's gravity and drag as made.</summary>
        private sealed class SplashCopy
        {
            public GameObject root;
            public ParticleSystem[] systems;
            public float[] gravity;
            public float[] drag;
        }

        [TitleGroup("Water")]
        [Button(SdfIconType.PlayFill, "Play The Splash Here"), DisableInEditorMode]
        private void TrySplash()
        {
            if (_robot == null) return;
            PlaySplashEffect(new Vector3(transform.position.x, _inWater ? _surfaceHeight : transform.position.y, transform.position.z));
        }

        #endregion
    }
}
