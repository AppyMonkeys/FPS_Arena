using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The jetpack's thruster effects, driven by the jetpack beside it (<see cref="OctoRobotJetpack"/>): the flame, going
    /// all the way down to the ground with white smoke bursting out across it where it hits, its glow and embers, and
    /// exhaust smoke falling to the ground and spreading out across it, while it glides; a burst of
    /// flame and dust as it fires up, and near the ground a heavy blast off it (its own prefab, left on the ground as it
    /// climbs away); a sputter of smoke as it runs dry (and a cough when Circle is pressed with too little
    /// in the meter); dust blown off the ground under it while the ground is near; over water instead, the water's surface
    /// pushed out from under it, with spray and mist; and streaks off its wing tips at speed.
    /// <para>
    /// The smoke falls at the settings' Fall Speed and lasts long enough to get down to the ground below, however high it
    /// glides. It lands on what the robot stands on (the smoke's collision, set to the robot's Stand On Layers less its own
    /// body's) and breaks into puffs rolling out across the ground (its sub-emitter, Smoke Spread), as far as the settings'
    /// Spreads Out. Over water or nothing it fades away at the height of the water, or of the glide.
    /// </para>
    /// <para>
    /// Over water the surface itself is pushed out from under it, as under a water jetpack: the water's own ripples stream
    /// out from the point below its feet, choppier there, with ripples running out through them in broken arcs and churned
    /// foam in the middle breaking up as it goes. The water's shader (BuiltInWater/Water Surface) draws it, from two shader
    /// globals set here (<c>_OctoJetWash</c>, <c>_OctoJetWashLook</c>): one robot at a time, the player's, which is the one
    /// that has the jetpack. Its spray and mist are particles on the thruster prefab, moved onto the water each frame.
    /// </para>
    /// <para>
    /// Gliding in deep water, with the nozzle under it, bubbles are shot down out of the nozzle and rise to the surface;
    /// the surface itself is left as it is.
    /// </para>
    /// <para>
    /// The particles are on the thruster prefab under the jetpack's nozzle (OctoRobot_JetpackThruster) and the streaks on
    /// its wing tips, put there by Tools > Octopus Robot > Add Jetpack. This only turns them up and down: the flame comes
    /// in quickly as the thrust starts and dies away as it stops, and flickers while the meter is low. How big and how
    /// much, where the dust shows and when the streaks start are on the jetpack's settings (Effects, Thruster); the rest
    /// is on the prefab's particle systems.
    /// </para>
    /// </summary>
    [TypeInfoBox("The jetpack's flame, smoke, dust and streaks, driven by the jetpack beside it. Built by Tools > Octopus " +
                 "Robot > Add Jetpack; how big and how much is on the jetpack's settings (Effects, Thruster).")]
    [DisallowMultipleComponent]
    public class OctoRobotJetpackEffects : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [TabGroup("Tabs", "Thruster", SdfIconType.BrightnessHighFill, TextColor = "#FFB36B")]
        [TitleGroup("Tabs/Thruster/While It Glides", "Turned up and down with the thrust (the rates and sizes as made are full thrust)")]
        [Required, ChildGameObjectsOnly]
        [Tooltip("The flame out of the nozzle.")]
        [SerializeField] private ParticleSystem _flame;

        [TitleGroup("Tabs/Thruster/While It Glides")]
        [ChildGameObjectsOnly]
        [Tooltip("White smoke bursting out across the ground where the flame hits it: moved there each frame. How big, how " +
                 "far and how long is on the jetpack's settings (Effects, Thruster, White Smoke).")]
        [SerializeField] private ParticleSystem _flameSmoke;

        [TitleGroup("Tabs/Thruster/While It Glides")]
        [ChildGameObjectsOnly]
        [Tooltip("The glow round the nozzle's mouth.")]
        [SerializeField] private ParticleSystem _glow;

        [TitleGroup("Tabs/Thruster/While It Glides")]
        [ChildGameObjectsOnly]
        [Tooltip("Embers thrown out of the flame, falling behind.")]
        [SerializeField] private ParticleSystem _embers;

        [TitleGroup("Tabs/Thruster/While It Glides")]
        [ChildGameObjectsOnly]
        [Tooltip("The dark exhaust smoke, falling to the ground below and spreading out across it (its collision's sub-emitter, " +
                 "Smoke Spread): how much, how big, how fast and how far is on the jetpack's settings (Effects, Thruster, " +
                 "Dark Smoke).")]
        [SerializeField] private ParticleSystem _smoke;

        [TabGroup("Tabs", "Moments", SdfIconType.LightningChargeFill, TextColor = "#FFD27F")]
        [TitleGroup("Tabs/Moments/Moments", "Played once")]
        [ChildGameObjectsOnly]
        [Tooltip("The burst of flame and smoke as it fires up.")]
        [SerializeField] private ParticleSystem _ignition;

        [TitleGroup("Tabs/Moments/Moments")]
        [ChildGameObjectsOnly]
        [Tooltip("The sputter of smoke as it runs dry; a puff or two of it when Circle is pressed with too little in the meter.")]
        [SerializeField] private ParticleSystem _sputter;

        [TitleGroup("Tabs/Moments/Moments")]
        [AssetsOnly]
        [Tooltip("The blast off the ground as it fires up near it (OctoRobot_JetpackTakeOff): the flame splashing across " +
                 "the ground, heavy smoke shoved out across it and punched up round its feet, a skirt of dust, bits of the " +
                 "ground kicked up, and smoke left rising where it stood. Copies of it are put on the ground under its feet " +
                 "and left there as it climbs away. How big, and from how high, is on the jetpack's settings (Effects, " +
                 "Thruster, Take-Off Blast).")]
        [SerializeField] private GameObject _takeOffBlast;

        [TabGroup("Tabs", "Around It", SdfIconType.Wind, TextColor = "#9FD8FF")]
        [TitleGroup("Tabs/Around It/Around It", "Where the dust shows and when the streaks start: the settings' Ground Wash Under and Trails Above")]
        [ChildGameObjectsOnly]
        [Tooltip("The dust blown off the ground under it: moved onto the ground below its feet each frame.")]
        [SerializeField] private ParticleSystem _groundWash;

        [TitleGroup("Tabs/Around It/Around It")]
        [ChildGameObjectsOnly]
        [Tooltip("The streaks off its wing tips at speed.")]
        [SerializeField] private TrailRenderer[] _trails = new TrailRenderer[0];

        [TitleGroup("Tabs/Around It/Over Water", "Instead of the dust over water, with its surface pushed out: how far and how high is on the settings (Effects, Water)")]
        [ChildGameObjectsOnly]
        [Tooltip("Spray thrown up and out across the water from under it, coming down onto it: moved onto the water below its " +
                 "feet each frame.")]
        [SerializeField] private ParticleSystem _waterSpray;

        [TitleGroup("Tabs/Around It/Over Water")]
        [ChildGameObjectsOnly]
        [Tooltip("Mist hanging over the water under it, drifting out: moved onto the water below its feet each frame.")]
        [SerializeField] private ParticleSystem _waterMist;

        [TitleGroup("Tabs/Around It/Under Water", "With the nozzle under water: bubbles only (the surface above is left as it is)")]
        [ChildGameObjectsOnly]
        [Tooltip("Bubbles shot down out of the nozzle, turning and rising to the surface, where they end (their collision " +
                 "with the plane under it, kept on the surface above). How fast they rise is on the settings (Effects, Water).")]
        [SerializeField] private ParticleSystem _waterBubbles;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>How long the flame takes to come up to full as the thrust starts, in seconds.</summary>
        private const float FlameRiseTime = 0.06f;

        /// <summary>How long the flame takes to die away as the thrust stops, in seconds.</summary>
        private const float FlameFallTime = 0.18f;

        /// <summary>How long the dust under it takes to come and go, in seconds.</summary>
        private const float WashEaseTime = 0.25f;

        /// <summary>How quickly the low meter's flicker changes, as the speed through the noise it goes by.</summary>
        private const float LowFlickerRate = 14f;

        /// <summary>Below this much of the flicker's noise the flame all but cuts out: a sputter, not a wobble.</summary>
        private const float LowCutOut = 0.3f;

        /// <summary>How much flame is left in a cut-out, as a share of full.</summary>
        private const float LowCutOutFlame = 0.2f;

        /// <summary>How small the flame is at the very start and end of the thrust, against full.</summary>
        private const float SmallestFlame = 0.55f;

        /// <summary>How many puffs of dust burst off the ground as it fires up near it.</summary>
        private const int IgnitionWashBurst = 28;

        /// <summary>How many copies of the take-off blast: one can still be fading on the ground as it fires up again.</summary>
        private const int TakeOffCopies = 2;

        /// <summary>How big the take-off blast is firing up at the top of the settings' From Up To, against from the ground.</summary>
        private const float TakeOffSmallest = 0.4f;

        /// <summary>How many puffs of smoke cough out as Circle is pressed with too little in the meter.</summary>
        private const int DeniedCough = 4;

        /// <summary>A move this far in one frame is a jump (a Go To, a respawn), not flight: the streaks are cleared, not drawn across it.</summary>
        private const float TeleportDistance = 100f;

        /// <summary>
        /// How far through its life the smoke gets down to the ground below: it fades away over the rest, so it still lands
        /// on ground a little lower than that below the robot, and goes no further than that where there is none.
        /// </summary>
        private const float SmokeReachesAt = 0.85f;

        /// <summary>The shortest and longest the smoke lasts, in seconds, however near or far the ground is.</summary>
        private const float SmokeShortest = 0.3f;
        private const float SmokeLongest = 8f;

        /// <summary>The least share of the smoke's speed taken as downward, with the nozzle tipped far over.</summary>
        private const float LeastDownward = 0.25f;

        /// <summary>How high the middle of a cube of smoke is over the ground as it lands, as a share of its size.</summary>
        private const float SmokeSettlesAt = 0.3f;

        /// <summary>The slowest and shortest-lived puffs of the smoke spreading over the ground, against the fastest and longest.</summary>
        private const float SpreadSlowest = 0.6f;
        private const float SpreadShortest = 0.8f;

        /// <summary>How long the spray thrown furthest is in the air, in seconds: the rest, thrown slower, comes down sooner and nearer.</summary>
        private const float SprayFlightTime = 0.7f;

        /// <summary>The slowest spray, against the fastest: it comes down this much of the way out.</summary>
        private const float SpraySlowest = 0.55f;

        /// <summary>How far out from right under it the spray is thrown up from, as a share of how far it reaches.</summary>
        private const float SprayFrom = 0.15f;

        /// <summary>How far the mist drifts out across the water, as a share of how far the spray reaches.</summary>
        private const float MistDrift = 0.7f;

        /// <summary>How many drops of spray and puffs of mist burst off the water as it fires up near it.</summary>
        private const int IgnitionSprayBurst = 40;
        private const int IgnitionMistBurst = 10;

        /// <summary>How far down the bubbles are shot out of the nozzle before they turn and rise, as a share of its height.</summary>
        private const float BubbleShotDown = 0.35f;

        /// <summary>The slowest bubbles out of the nozzle, against the fastest: they are shot this much of the way down.</summary>
        private const float BubbleSlowest = 0.6f;

        /// <summary>How many bubbles burst out of the nozzle as it fires up under water.</summary>
        private const int IgnitionBubbleBurst = 30;

        /// <summary>
        /// The water's shader (BuiltInWater/Water Surface) reads these globals for the water pushed out from under it: the
        /// point on the surface under it and how far round it (xyz, w), and how strong, how fast it streams out and how much
        /// foam (x, y, z). Nothing is drawn while the strength is 0, as it is everywhere this has not set it.
        /// </summary>
        private static readonly int WaterPushId = Shader.PropertyToID("_OctoJetWash");
        private static readonly int WaterPushLookId = Shader.PropertyToID("_OctoJetWashLook");

        #endregion

        #region [ ===== Private State ===== ]

        /// <summary>A particle system's full-thrust rates and size, as made: its start size from smallest to biggest.</summary>
        private struct Full
        {
            public float Rate;
            public float DistanceRate;
            public float SizeMin;
            public float Size;
        }

        /// <summary>
        /// A copy of the take-off blast, out on the ground where it was played (not under the robot, which climbs away from
        /// it): its systems and how each was made (gravity, and speed-squared drag), which do not grow with it as its speeds
        /// do and are scaled here.
        /// </summary>
        private sealed class TakeOffCopy
        {
            public readonly Transform Root;
            private readonly ParticleSystem[] _systems;
            private readonly float[] _gravity;
            private readonly float[] _drag;

            public TakeOffCopy(GameObject __copy)
            {
                Root = __copy.transform;
                _systems = __copy.GetComponentsInChildren<ParticleSystem>(true);
                _gravity = new float[_systems.Length];
                _drag = new float[_systems.Length];
                for (int __i = 0; __i < _systems.Length; __i++)
                {
                    _gravity[__i] = _systems[__i].main.gravityModifierMultiplier;
                    _drag[__i] = _systems[__i].limitVelocityOverLifetime.dragMultiplier;
                    _systems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            /// <summary>Played afresh at <paramref name="__at"/>, turned to <paramref name="__turn"/> (its up the ground's), at <paramref name="__scale"/>.</summary>
            public void Play(Vector3 __at, Quaternion __turn, float __scale)
            {
                Root.SetPositionAndRotation(__at, __turn);
                Root.localScale = Vector3.one * __scale;
                for (int __i = 0; __i < _systems.Length; __i++)
                {
                    ParticleSystem __system = _systems[__i];
                    if (__system == null) continue;

                    __system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ParticleSystem.MainModule __main = __system.main;
                    __main.gravityModifierMultiplier = _gravity[__i] * __scale;
                    ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                    if (__limit.enabled && __limit.multiplyDragByParticleVelocity) __limit.dragMultiplier = _drag[__i] / __scale;
                    __system.Play(false);
                }
            }

            public void Stop()
            {
                foreach (ParticleSystem __system in _systems)
                {
                    if (__system != null) __system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        private OctoRobotJetpack _jetpack;
        private OctoRobotWater _robotWater;

        /// <summary>The take-off blast's copies (made the first time it plays), and the one to play next.</summary>
        private TakeOffCopy[] _takeOffs;
        private int _nextTakeOff;
        private ParticleSystem _smokeSpread;
        private bool _smokeLandsSet;
        private Full _flameFull;
        private Full _flameSmokeFull;
        private Full _glowFull;
        private Full _embersFull;
        private Full _smokeFull;
        private Full _smokeSpreadFull;
        private Full _washFull;
        private Full _sprayFull;
        private Full _mistFull;
        private Full _bubblesFull;

        /// <summary>The bubbles' collision plane: kept on the surface above, facing down, so they end as they get there.</summary>
        private Transform _bubblesEndAt;

        private float[] _trailWidths = new float[0];
        private float _flameLevel;
        private float _washLevel;

        /// <summary>How much white smoke bursts out where the flame hits the ground: eased in and out as it gets there and leaves, 0 to 1.</summary>
        private float _flameSmokeLevel;

        /// <summary>What the flame ends on: what the robot stands on, less its own body's layers (-1 until the robot's config is known).</summary>
        private int _flameEndsOn = -1;

        /// <summary>How many bubbles come out of the nozzle: eased in and out with the thrust while it is under water, 0 to 1.</summary>
        private float _bubbleLevel;

        /// <summary>How strongly the water under it is pushed out, and its spray thrown: eased in and out, 0 to 1.</summary>
        private float _waterLevel;

        /// <summary>The point on the water right below its feet, as last seen over water: where it eases away as it leaves.</summary>
        private Vector3 _waterPoint;

        /// <summary>Whether the water's shader is drawing the water pushed out (the globals set to anything but nothing).</summary>
        private bool _waterPushShown;
        private Vector3 _lastPosition;
        private bool _hasLastPosition;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _jetpack = GetComponent<OctoRobotJetpack>();
            _robotWater = GetComponent<OctoRobotWater>();

            _flameFull = Measure(_flame);
            _flameSmokeFull = Measure(_flameSmoke);
            _glowFull = Measure(_glow);
            _embersFull = Measure(_embers);
            _smokeFull = Measure(_smoke);
            _washFull = Measure(_groundWash);
            _sprayFull = Measure(_waterSpray);
            _mistFull = Measure(_waterMist);
            _bubblesFull = Measure(_waterBubbles);
            _bubblesEndAt = _waterBubbles != null && _waterBubbles.collision.planeCount > 0 ? _waterBubbles.collision.GetPlane(0) : null;

            // The puffs the smoke breaks into on the ground: its sub-emitter.
            _smokeSpread = _smoke != null && _smoke.subEmitters.subEmittersCount > 0 ? _smoke.subEmitters.GetSubEmitterSystem(0) : null;
            _smokeSpreadFull = Measure(_smokeSpread);

            // A streak's width is in metres at the size the robot is drawn in its prefab: kept per unit of that, so it grows
            // with the robot as it is drawn at its settings' Size (in its Start, after this).
            _trailWidths = new float[_trails.Length];
            for (int __i = 0; __i < _trails.Length; __i++)
            {
                if (_trails[__i] == null) continue;

                _trailWidths[__i] = _trails[__i].widthMultiplier / Mathf.Max(0.0001f, Mathf.Abs(_trails[__i].transform.lossyScale.y));
                _trails[__i].emitting = false;
            }

            Clear();
        }

        private void OnEnable()
        {
            if (_jetpack == null) return;

            _jetpack.PickedUp += HandleReset;
            _jetpack.Ignited += HandleIgnited;
            _jetpack.FlamedOut += HandleFlamedOut;
            _jetpack.Denied += HandleDenied;

            OctoRobot __robot = _jetpack.Robot;
            if (__robot != null) __robot.Respawned += HandleRespawned;
        }

        private void OnDisable()
        {
            if (_jetpack != null)
            {
                _jetpack.PickedUp -= HandleReset;
                _jetpack.Ignited -= HandleIgnited;
                _jetpack.FlamedOut -= HandleFlamedOut;
                _jetpack.Denied -= HandleDenied;

                OctoRobot __robot = _jetpack.Robot;
                if (__robot != null) __robot.Respawned -= HandleRespawned;
            }

            Clear();
        }

        private void OnDestroy()
        {
            // The take-off blast's copies are out on the ground, not under the robot: they go with it.
            if (_takeOffs == null) return;

            foreach (TakeOffCopy __copy in _takeOffs)
            {
                if (__copy != null && __copy.Root != null) Destroy(__copy.Root.gameObject);
            }
        }

        private void LateUpdate()
        {
            OctoRobotJetpack __jetpack = _jetpack;
            OctoRobotJetpackSettings __settings = __jetpack != null ? __jetpack.Settings : null;
            OctoRobot __robot = __jetpack != null ? __jetpack.Robot : null;
            if (__settings == null || __robot == null) return;

            // A Go To or a respawn: nothing drawn across the jump.
            Vector3 __position = __robot.transform.position;
            if (_hasLastPosition && (__position - _lastPosition).sqrMagnitude > TeleportDistance * TeleportDistance) ClearTrails();
            _lastPosition = __position;
            _hasLastPosition = true;

            float __deltaTime = Time.deltaTime;
            float __thrust = __jetpack.IsHeld ? __jetpack.Thrust : 0f;
            _flameLevel = Mathf.MoveTowards(_flameLevel, __thrust, __deltaTime / (__thrust > _flameLevel ? FlameRiseTime : FlameFallTime));

            // A low meter: the flame wobbles and every so often all but cuts out.
            float __flicker = 1f;
            if (__jetpack.IsLow)
            {
                float __noise = Mathf.PerlinNoise(Time.time * LowFlickerRate, 0.37f);
                __flicker = __noise < LowCutOut ? LowCutOutFlame : Mathf.Lerp(0.6f, 1f, __noise);
            }

            float __amount = _flameLevel * __flicker * __settings.flameAmount;
            float __size = __settings.flameSize * Mathf.Lerp(SmallestFlame, 1f, _flameLevel) * Mathf.Lerp(0.7f, 1f, __flicker);

            DriveFlameReach(__jetpack, __settings, __robot, __deltaTime);
            Drive(_flame, _flameFull, __amount, __size);
            Drive(_flameSmoke, _flameSmokeFull, _flameSmokeLevel * __amount, __settings.flameSmokeSize);
            Drive(_glow, _glowFull, __amount, __size);
            Drive(_embers, _embersFull, __amount, 1f);
            DriveSmoke(__jetpack, __settings, __robot);
            Drive(_smoke, _smokeFull, _flameLevel * __settings.flameAmount * __settings.smokeAmount, __settings.smokeSize);

            DriveGroundWash(__jetpack, __settings, __deltaTime);
            DriveWater(__jetpack, __settings, __robot, __deltaTime);
            DriveTrails(__jetpack, __settings, __robot);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private static Full Measure(ParticleSystem __system)
        {
            if (__system == null) return default;

            ParticleSystem.EmissionModule __emission = __system.emission;
            ParticleSystem.MinMaxCurve __startSize = __system.main.startSize;
            return new Full
            {
                Rate = __emission.rateOverTimeMultiplier,
                DistanceRate = __emission.rateOverDistanceMultiplier,
                SizeMin = __startSize.mode == ParticleSystemCurveMode.TwoConstants ? __startSize.constantMin : __system.main.startSizeMultiplier,
                Size = __system.main.startSizeMultiplier
            };
        }

        /// <summary>
        /// A system's particles started at <paramref name="__size"/> of their size as made: both ends of a start size given
        /// as two numbers (smallest to biggest), as all of the thruster's are. Its multiplier alone would move only the
        /// biggest, leaving the smallest as made.
        /// </summary>
        private static void SizeTo(ParticleSystem __system, Full __full, float __size)
        {
            if (__system == null) return;

            float __share = Mathf.Max(0f, __size);
            ParticleSystem.MainModule __main = __system.main;
            if (__main.startSize.mode == ParticleSystemCurveMode.TwoConstants)
            {
                __main.startSize = new ParticleSystem.MinMaxCurve(__full.SizeMin * __share, __full.Size * __share);
            }
            else
            {
                __main.startSizeMultiplier = __full.Size * __share;
            }
        }

        /// <summary>A system turned to <paramref name="__amount"/> of its full-thrust rates and <paramref name="__size"/> of its size, emitting only while there is any.</summary>
        private static void Drive(ParticleSystem __system, Full __full, float __amount, float __size)
        {
            if (__system == null) return;

            ParticleSystem.EmissionModule __emission = __system.emission;
            __emission.rateOverTimeMultiplier = __full.Rate * __amount;
            __emission.rateOverDistanceMultiplier = __full.DistanceRate * __amount;
            SizeTo(__system, __full, __size);

            bool __on = __amount > 0.001f;
            if (__on && !__system.isEmitting) __system.Play(true);
            else if (!__on && __system.isEmitting) __system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>
        /// The flame's reach: it pours out of the nozzle at the settings' Flame Speed, all of it at that one speed, and goes
        /// all the way down to the ground it points at, ending there, while that is no further below its feet than Reaches
        /// Down To (of glide height); further than that, it ends in the air there. Water on the way ends it on the water's top.
        /// <para>
        /// Where it hits the ground, white smoke bursts out across it, at the settings' White Smoke Size, as far as their
        /// Spreads Out over Lasts. None where it ends in the air, on water (where the spray and mist are) or with the nozzle
        /// under water.
        /// </para>
        /// </summary>
        private void DriveFlameReach(OctoRobotJetpack __jetpack, OctoRobotJetpackSettings __settings, OctoRobot __robot, float __deltaTime)
        {
            float __height = __jetpack.BodyHeight;
            if (_flame == null || __height <= 0f) return;

            if (_flameEndsOn < 0 && __robot.Config != null) _flameEndsOn = __robot.Config.standOnLayers & ~OwnLayers(__robot);

            Transform __nozzle = _flame.transform;
            Vector3 __from = __nozzle.position;
            Vector3 __way = __nozzle.forward;
            float __nozzleUp = Mathf.Max(0f, __from.y - __robot.transform.position.y);
            float __reach = __nozzleUp + Mathf.Max(0.1f, __settings.flameReach) * Mathf.Max(0f, __settings.glideHeight) * __height;
            float __speed = Mathf.Max(0.5f, __settings.flameSpeed) * __height;

            RaycastHit __ground = default;
            bool __hitsGround = _flameEndsOn > 0 &&
                                Physics.Raycast(__from, __way, out __ground, __reach, _flameEndsOn, QueryTriggerInteraction.Ignore);
            float __length = __hitsGround ? __ground.distance : __reach;

            // Water on the way down: it ends on the water's top. (A ray from under the water's surface does not find it.)
            RaycastHit __water = default;
            bool __onWater = __settings.waterLayers.value != 0 &&
                             Physics.Raycast(__from, __way, out __water, __length, __settings.waterLayers, QueryTriggerInteraction.Collide);
            if (__onWater) __length = __water.distance;

            bool __underWater = _robotWater != null && _robotWater.InWater && __from.y < _robotWater.SurfaceHeight;

            // Its speed is in the thruster's own units, which grow with the robot as it is drawn. A cube's life is set as it
            // comes out: it lasts just as long as it takes to get down to the ground.
            ParticleSystem.MainModule __main = _flame.main;
            __main.startSpeed = __speed / WorldScale(_flame);
            __main.startLifetime = Mathf.Max(0.01f, __length / __speed);

            if (_flameSmoke == null) return;

            // Its puffs (at the settings' White Smoke Size: see LateUpdate) start a little over the ground, as the smoke's
            // land (SmokeSettlesAt of their size), not half in it.
            float __scale = WorldScale(_flameSmoke);
            ParticleSystem.MainModule __smokeMain = _flameSmoke.main;
            bool __smokes = __hitsGround && !__onWater && !__underWater;
            if (__smokes)
            {
                float __over = SmokeSettlesAt * _flameSmokeFull.Size * Mathf.Max(0f, __settings.flameSmokeSize) * __scale;
                _flameSmoke.transform.SetPositionAndRotation(__ground.point + __ground.normal * __over, Quaternion.FromToRotation(Vector3.up, __ground.normal));
            }

            _flameSmokeLevel = Mathf.MoveTowards(_flameSmokeLevel, __smokes ? 1f : 0f, __deltaTime / WashEaseTime);

            // Slowing to a stop over its life (its speed over lifetime runs 1 down to 0), a puff goes half as far as its
            // start speed would take it in that time.
            float __spreadTime = Mathf.Max(0.05f, __settings.flameSmokeTime);
            float __spreadSpeed = 2f * Mathf.Max(0f, __settings.flameSmokeSpread) * __height / __spreadTime;
            __smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(__spreadTime * SpreadShortest, __spreadTime);
            __smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(__spreadSpeed * SpreadSlowest / __scale, __spreadSpeed / __scale);
        }

        /// <summary>
        /// The smoke as it leaves the nozzle: at the settings' Dark Smoke Size, falling at their Fall Speed, all of it at that
        /// one speed, and lasting long enough to get down to the ground below (as if at glide height over nothing), however
        /// high that is. Where it lands it breaks into puffs rolling out across the ground, as far as Spreads Out, slowing to
        /// a stop over Spread Lasts.
        /// </summary>
        private void DriveSmoke(OctoRobotJetpack __jetpack, OctoRobotJetpackSettings __settings, OctoRobot __robot)
        {
            float __height = __jetpack.BodyHeight;
            if (_smoke == null || __height <= 0f) return;

            // The smoke's sizes and speeds are in the thruster's own units, which grow with the robot as it is drawn.
            float __scale = WorldScale(_smoke);
            Transform __nozzle = _smoke.transform;

            float __ground = float.IsInfinity(__jetpack.GroundBelow)
                ? __robot.transform.position.y - __settings.glideHeight * __height
                : __jetpack.GroundBelow;
            float __drop = Mathf.Max(0f, __nozzle.position.y - __ground);
            float __fall = Mathf.Max(0.1f, __settings.smokeFallSpeed) * __height;
            float __downward = Mathf.Max(LeastDownward, -__nozzle.forward.y);

            ParticleSystem.MainModule __main = _smoke.main;
            __main.startSpeed = __fall / __scale;
            __main.startLifetime = Mathf.Clamp(__drop / (__fall * __downward) / SmokeReachesAt, SmokeShortest, SmokeLongest);

            // It lands as a cube's middle comes down to SmokeSettlesAt of its size over the ground. The collision goes by
            // the particle's own size, not as it is drawn, so its radius is grown here. It lands on what the robot stands
            // on, less its own body's layers: the smoke goes past its legs, not onto them.
            ParticleSystem.CollisionModule __collision = _smoke.collision;
            __collision.radiusScale = 2f * SmokeSettlesAt * __scale;
            if (!_smokeLandsSet && __robot.Config != null)
            {
                __collision.collidesWith = __robot.Config.standOnLayers & ~OwnLayers(__robot);
                _smokeLandsSet = true;
            }

            // The puffs its cubes break into at the settings' Dark Smoke Size, as the cubes are (see LateUpdate): they take
            // nothing from the cube they come from.
            SizeTo(_smokeSpread, _smokeSpreadFull, __settings.smokeSize);

            if (_smokeSpread == null) return;

            // Slowing to a stop over its life (its speed over lifetime runs 1 down to 0), a puff goes half as far as its
            // start speed would take it in that time.
            float __spreadTime = Mathf.Max(0.05f, __settings.smokeSpreadTime);
            float __spreadSpeed = 2f * Mathf.Max(0f, __settings.smokeSpread) * __height / __spreadTime;
            ParticleSystem.MainModule __spreadMain = _smokeSpread.main;
            __spreadMain.startLifetime = new ParticleSystem.MinMaxCurve(__spreadTime * SpreadShortest, __spreadTime);
            __spreadMain.startSpeed = new ParticleSystem.MinMaxCurve(__spreadSpeed * SpreadSlowest / __scale, __spreadSpeed / __scale);
        }

        /// <summary>How many metres one of a system's own units is as it is drawn: its sizes and speeds grow with its scale.</summary>
        private static float WorldScale(ParticleSystem __system)
        {
            switch (__system.main.scalingMode)
            {
                case ParticleSystemScalingMode.Hierarchy:
                    return Mathf.Max(0.0001f, Mathf.Abs(__system.transform.lossyScale.y));
                case ParticleSystemScalingMode.Local:
                    return Mathf.Max(0.0001f, Mathf.Abs(__system.transform.localScale.y));
                default:
                    return 1f;
            }
        }

        /// <summary>The layers of the robot's own colliders, body and limbs.</summary>
        private static int OwnLayers(OctoRobot __robot)
        {
            int __layers = 0;
            foreach (Collider __collider in __robot.GetComponentsInChildren<Collider>(true)) __layers |= 1 << __collider.gameObject.layer;
            return __layers;
        }

        /// <summary>
        /// The dust under it: on the ground right below its feet, thicker the nearer the ground is, while the ground is
        /// within the settings' Ground Wash Under (none over water, which is pushed out instead (<see cref="DriveWater"/>), or over nothing).
        /// </summary>
        private void DriveGroundWash(OctoRobotJetpack __jetpack, OctoRobotJetpackSettings __settings, float __deltaTime)
        {
            if (_groundWash == null) return;

            float __reach = __settings.groundWashUnder * __settings.glideHeight * __jetpack.BodyHeight;
            float __height = __jetpack.HeightOverGround;
            bool __overGround = __jetpack.IsFlying && !__jetpack.IsOverWater && !float.IsInfinity(__jetpack.GroundBelow) && __reach > 0f;
            float __near = __overGround ? 1f - Mathf.Clamp01((__jetpack.Robot.transform.position.y - __jetpack.GroundBelow) / __reach) : 0f;

            _washLevel = Mathf.MoveTowards(_washLevel, __near * _flameLevel, __deltaTime / WashEaseTime);
            if (__overGround && !float.IsInfinity(__height))
            {
                Vector3 __feet = __jetpack.Robot.transform.position;
                _groundWash.transform.SetPositionAndRotation(new Vector3(__feet.x, __jetpack.GroundBelow, __feet.z), Quaternion.identity);
            }

            Drive(_groundWash, _washFull, _washLevel * __settings.flameAmount, Mathf.Lerp(0.6f, 1f, __near));
        }

        /// <summary>
        /// Over water, instead of the dust: the water's surface pushed out from under it (drawn by the water's shader, from
        /// the globals set here), spray thrown up and out across it and mist hanging over it, on the water right below its
        /// feet. At full while the water is no further below its feet than glide height, thinning out to nothing at the
        /// settings' Ground Wash Under. Leaving the water, it all eases away where it last was.
        /// <para>
        /// With the nozzle under water (gliding in deep water, where the ground it glides over is the bottom): only bubbles
        /// shot out of the nozzle and rising to the surface. The surface itself is left as it is.
        /// </para>
        /// </summary>
        private void DriveWater(OctoRobotJetpack __jetpack, OctoRobotJetpackSettings __settings, OctoRobot __robot, float __deltaTime)
        {
            float __height = __jetpack.BodyHeight;
            float __reach = __settings.groundWashUnder * __settings.glideHeight * __height;
            bool __canReach = __jetpack.IsFlying && __reach > 0f && __height > 0f;

            Transform __nozzle = __jetpack.Nozzle != null ? __jetpack.Nozzle : transform;
            float __surface = _robotWater != null && _robotWater.InWater ? _robotWater.SurfaceHeight : float.NegativeInfinity;
            bool __underWater = __canReach && !float.IsInfinity(__surface) && __nozzle.position.y < __surface;
            bool __overWater = !__underWater && __canReach && __jetpack.IsOverWater && !float.IsInfinity(__jetpack.GroundBelow);

            float __near = 0f;
            if (__overWater)
            {
                Vector3 __feet = __robot.transform.position;
                _waterPoint = new Vector3(__feet.x, __jetpack.GroundBelow, __feet.z);

                float __full = Mathf.Min(__settings.glideHeight * __height, 0.5f * __reach);
                __near = Mathf.InverseLerp(__reach, __full, __feet.y - __jetpack.GroundBelow);

                if (_waterSpray != null) _waterSpray.transform.SetPositionAndRotation(_waterPoint, Quaternion.identity);
                if (_waterMist != null) _waterMist.transform.SetPositionAndRotation(_waterPoint, Quaternion.identity);
                ShapeSpray(__settings, __height);
            }
            else if (__underWater)
            {
                Vector3 __from = __nozzle.position;
                ShapeBubbles(__settings, __height, __surface - __from.y, new Vector3(__from.x, __surface, __from.z));
            }

            _waterLevel = Mathf.MoveTowards(_waterLevel, __near * _flameLevel, __deltaTime / WashEaseTime);
            PushWater(__settings, __height);

            Drive(_waterSpray, _sprayFull, _waterLevel * __settings.flameAmount, 1f);
            Drive(_waterMist, _mistFull, _waterLevel * __settings.flameAmount, Mathf.Lerp(0.6f, 1f, _waterLevel));

            _bubbleLevel = Mathf.MoveTowards(_bubbleLevel, __underWater ? _flameLevel : 0f, __deltaTime / WashEaseTime);
            Drive(_waterBubbles, _bubblesFull, _bubbleLevel * __settings.flameAmount, 1f);
        }

        /// <summary>
        /// The bubbles' throw, from the settings: shot down out of the nozzle <see cref="BubbleShotDown"/> of its height,
        /// turning and rising faster and faster, as far as glide height in the settings' Bubbles Rise In. Lasting long enough
        /// to get up to the surface from <paramref name="__depth"/> under it, where their collision plane ends them (kept at
        /// <paramref name="__onSurface"/>, facing down).
        /// </summary>
        private void ShapeBubbles(OctoRobotJetpackSettings __settings, float __height, float __depth, Vector3 __onSurface)
        {
            if (_waterBubbles == null) return;

            float __rise = Mathf.Max(0.01f, __settings.glideHeight * __height);
            float __riseTime = Mathf.Max(0.1f, __settings.bubbleRiseTime);
            float __lift = 2f * __rise / (__riseTime * __riseTime);
            float __down = BubbleShotDown * __height;
            float __speed = Mathf.Sqrt(2f * __lift * __down);
            float __toSurface = __speed / __lift + Mathf.Sqrt(2f * (Mathf.Max(0f, __depth) + __down) / __lift);

            // Its speeds are in the thruster's own units, which grow with the robot as it is drawn; its gravity is not.
            float __scale = WorldScale(_waterBubbles);
            ParticleSystem.MainModule __main = _waterBubbles.main;
            __main.startSpeed = new ParticleSystem.MinMaxCurve(__speed * BubbleSlowest / __scale, __speed / __scale);
            __main.gravityModifierMultiplier = -__lift / Mathf.Max(0.01f, -Physics.gravity.y);
            __main.startLifetime = __toSurface * 1.15f;

            if (_bubblesEndAt != null) _bubblesEndAt.SetPositionAndRotation(__onSurface, Quaternion.Euler(180f, 0f, 0f));
        }

        /// <summary>
        /// Tells the water's shader where the water is pushed out from under it, how far round, how strongly, how fast and
        /// with how much foam; and that there is none once it has eased away.
        /// </summary>
        private void PushWater(OctoRobotJetpackSettings __settings, float __height)
        {
            if (_waterLevel <= 0.001f || __settings.waterPushOut <= 0f || __height <= 0f)
            {
                if (_waterPushShown) StopPushingWater();
                return;
            }

            float __across = __settings.waterPushOut * __height * Mathf.Lerp(0.6f, 1f, _waterLevel);
            Shader.SetGlobalVector(WaterPushId, new Vector4(_waterPoint.x, _waterPoint.y, _waterPoint.z, __across));
            Shader.SetGlobalVector(WaterPushLookId, new Vector4(_waterLevel, __settings.waterPushSpeed * __height, __settings.waterFoam, 0f));
            _waterPushShown = true;
        }

        private void StopPushingWater()
        {
            Shader.SetGlobalVector(WaterPushLookId, Vector4.zero);
            _waterPushShown = false;
        }

        /// <summary>
        /// The spray's throw and the mist's drift, from the settings: the spray is thrown up and out from a ring a little
        /// out from right under it, so that the furthest of it goes up Spray Height and comes down Spray Reach out after
        /// <see cref="SprayFlightTime"/>, the rest thrown slower and coming down nearer. It ends as it comes back down onto
        /// the water (its collision with the plane it is on). The mist drifts out <see cref="MistDrift"/> of that way.
        /// </summary>
        private void ShapeSpray(OctoRobotJetpackSettings __settings, float __height)
        {
            float __reach = Mathf.Max(0.01f, __settings.sprayReach * __height);

            if (_waterSpray != null)
            {
                // Its sizes and speeds are in the thruster's own units, which grow with the robot as it is drawn; its gravity is not.
                float __scale = WorldScale(_waterSpray);
                float __from = SprayFrom * __reach;
                float __rise = Mathf.Max(0f, __settings.sprayHeight * __height);
                float __up = 4f * __rise / SprayFlightTime;
                float __out = (__reach - __from) / SprayFlightTime;
                float __speed = Mathf.Max(0.01f, Mathf.Sqrt(__up * __up + __out * __out));

                ParticleSystem.MainModule __main = _waterSpray.main;
                __main.startSpeed = new ParticleSystem.MinMaxCurve(__speed * SpraySlowest / __scale, __speed / __scale);
                __main.startLifetime = SprayFlightTime * 1.1f;
                __main.gravityModifierMultiplier = 8f * __rise / (SprayFlightTime * SprayFlightTime) / Mathf.Max(0.01f, -Physics.gravity.y);

                ParticleSystem.ShapeModule __shape = _waterSpray.shape;
                __shape.angle = Mathf.Clamp(Mathf.Atan2(__out, __up) * Mathf.Rad2Deg, 0f, 89f);
                __shape.radius = Mathf.Max(0.0001f, __from / __scale);
            }

            if (_waterMist != null)
            {
                // Slowing to a stop over its life (its speed over lifetime runs 1 down to 0), a puff goes half as far as its
                // start speed would take it in that time.
                float __scale = WorldScale(_waterMist);
                ParticleSystem.MainModule __main = _waterMist.main;
                float __life = Mathf.Max(0.05f, __main.startLifetime.constantMax);
                float __speed = 2f * MistDrift * __reach / __life;
                __main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * __speed / __scale, __speed / __scale);

                ParticleSystem.ShapeModule __shape = _waterMist.shape;
                __shape.radius = Mathf.Max(0.0001f, SprayFrom * __reach / __scale);
            }
        }

        /// <summary>The streaks off its wing tips: on above the settings' Trails Above of glide speed, growing in to full width at glide speed.</summary>
        private void DriveTrails(OctoRobotJetpack __jetpack, OctoRobotJetpackSettings __settings, OctoRobot __robot)
        {
            if (_trails.Length == 0) return;

            float __glideSpeed = __robot.Config != null && __robot.Motor != null
                ? __settings.glideSpeed * __robot.Config.maxGroundSpeed * __robot.Motor.Pace
                : 0f;
            float __speed = __jetpack.IsFlying && __glideSpeed > 0f && __robot.Motor != null
                ? Vector3.ProjectOnPlane(__robot.Motor.Velocity, Vector3.up).magnitude / __glideSpeed
                : 0f;
            float __strength = __settings.trailsAbove < 1f ? Mathf.InverseLerp(__settings.trailsAbove, 1f, __speed) : 0f;

            for (int __i = 0; __i < _trails.Length; __i++)
            {
                TrailRenderer __trail = _trails[__i];
                if (__trail == null) continue;

                __trail.emitting = __strength > 0.01f;
                if (__trail.emitting) __trail.widthMultiplier = _trailWidths[__i] * Mathf.Abs(__trail.transform.lossyScale.y) * __strength;
            }
        }

        private void HandleIgnited(OctoRobotJetpack __jetpack)
        {
            if (_ignition != null) _ignition.Play(true);
            BurstDust(__jetpack);
            PlayTakeOffBlast(__jetpack);
        }

        private void HandleFlamedOut(OctoRobotJetpack __jetpack)
        {
            if (_sputter != null) _sputter.Play(true);
        }

        private void HandleDenied(OctoRobotJetpack __jetpack)
        {
            if (_sputter != null) _sputter.Emit(DeniedCough);
        }

        private void HandleReset(OctoRobotJetpack __jetpack)
        {
            Clear();
        }

        private void HandleRespawned(OctoRobot __robot)
        {
            Clear();
        }

        /// <summary>
        /// Firing up near the ground: a ring of dust bursts off it. Near water, or standing in it, spray and mist burst off
        /// the water instead; with the nozzle under water, a burst of bubbles out of it.
        /// </summary>
        private void BurstDust(OctoRobotJetpack __jetpack)
        {
            OctoRobot __robot = __jetpack.Robot;
            OctoRobotJetpackSettings __settings = __jetpack.Settings;
            if (__robot == null || __robot.Config == null || __settings == null) return;

            float __height = __jetpack.BodyHeight;
            float __reach = __settings.groundWashUnder * __settings.glideHeight * __height;
            if (__reach <= 0f) return;

            Vector3 __feet = __robot.transform.position;
            Vector3 __from = __feet + Vector3.up * (__height * 0.5f);
            float __length = __height * 0.5f + __reach;
            bool __onGround = Physics.Raycast(__from, Vector3.down, out RaycastHit __hit, __length, __robot.Config.standOnLayers, QueryTriggerInteraction.Ignore);

            // Water over the ground below, or round its legs (a ray from under the water's surface does not find it).
            OctoRobotWater __wading = _robotWater;
            if (__wading != null && __wading.InWater)
            {
                Transform __nozzle = __jetpack.Nozzle != null ? __jetpack.Nozzle : transform;
                if (_waterBubbles != null && __nozzle.position.y < __wading.SurfaceHeight)
                {
                    ShapeBubbles(__settings, __height, __wading.SurfaceHeight - __nozzle.position.y,
                        new Vector3(__nozzle.position.x, __wading.SurfaceHeight, __nozzle.position.z));
                    _waterBubbles.Emit(Mathf.RoundToInt(IgnitionBubbleBurst * __settings.flameAmount));
                    return;
                }

                BurstSpray(new Vector3(__feet.x, __wading.SurfaceHeight, __feet.z), __settings, __height);
                return;
            }

            if (__settings.waterLayers.value != 0 &&
                Physics.Raycast(__from, Vector3.down, out RaycastHit __water, __length, __settings.waterLayers, QueryTriggerInteraction.Collide) &&
                (!__onGround || __water.point.y > __hit.point.y))
            {
                BurstSpray(__water.point, __settings, __height);
                return;
            }

            if (_groundWash == null || !__onGround) return;

            _groundWash.transform.SetPositionAndRotation(__hit.point, Quaternion.identity);
            _groundWash.Emit(Mathf.RoundToInt(IgnitionWashBurst * __settings.flameAmount));
        }

        /// <summary>Firing up over water: a burst of spray and mist off it at <paramref name="__at"/>, on its surface.</summary>
        private void BurstSpray(Vector3 __at, OctoRobotJetpackSettings __settings, float __height)
        {
            if (_waterSpray != null) _waterSpray.transform.SetPositionAndRotation(__at, Quaternion.identity);
            if (_waterMist != null) _waterMist.transform.SetPositionAndRotation(__at, Quaternion.identity);
            ShapeSpray(__settings, __height);

            if (_waterSpray != null) _waterSpray.Emit(Mathf.RoundToInt(IgnitionSprayBurst * __settings.flameAmount));
            if (_waterMist != null) _waterMist.Emit(Mathf.RoundToInt(IgnitionMistBurst * __settings.flameAmount));
        }

        /// <summary>
        /// Firing up near the ground: the take-off blast, on the ground right below its feet and turned to it, at the
        /// settings' Take-Off Blast Size times the robot's Size; from higher up smaller, down to
        /// <see cref="TakeOffSmallest"/> of that at their From Up To, and none from there up. None in water or over it,
        /// where its spray bursts out instead (<see cref="BurstDust"/>), or over nothing. A copy is left where it played,
        /// on the ground, as the robot climbs away from it.
        /// </summary>
        private void PlayTakeOffBlast(OctoRobotJetpack __jetpack)
        {
            OctoRobot __robot = __jetpack.Robot;
            OctoRobotJetpackSettings __settings = __jetpack.Settings;
            if (_takeOffBlast == null || __robot == null || __robot.Config == null || __settings == null) return;

            float __height = __jetpack.BodyHeight;
            float __upTo = __settings.takeOffBlastUpTo * __height;
            float __size = __settings.takeOffBlastSize * __robot.Size;
            if (__upTo <= 0f || __size <= 0f) return;
            if (_robotWater != null && _robotWater.InWater) return;

            if (_flameEndsOn < 0) _flameEndsOn = __robot.Config.standOnLayers & ~OwnLayers(__robot);

            Vector3 __feet = __robot.transform.position;
            Vector3 __from = __feet + Vector3.up * (__height * 0.5f);
            float __length = __height * 0.5f + __upTo;
            if (!Physics.Raycast(__from, Vector3.down, out RaycastHit __ground, __length, _flameEndsOn, QueryTriggerInteraction.Ignore)) return;

            if (__settings.waterLayers.value != 0 &&
                Physics.Raycast(__from, Vector3.down, out RaycastHit __water, __length, __settings.waterLayers, QueryTriggerInteraction.Collide) &&
                __water.point.y > __ground.point.y)
            {
                return;
            }

            float __near = 1f - Mathf.Clamp01(Mathf.Max(0f, __feet.y - __ground.point.y) / __upTo);
            float __scale = __size * Mathf.Lerp(TakeOffSmallest, 1f, __near);

            if (_takeOffs == null)
            {
                _takeOffs = new TakeOffCopy[TakeOffCopies];
                for (int __c = 0; __c < TakeOffCopies; __c++)
                {
                    GameObject __copy = Instantiate(_takeOffBlast);
                    __copy.name = _takeOffBlast.name + "_" + __c;
                    _takeOffs[__c] = new TakeOffCopy(__copy);
                }
            }

            TakeOffCopy __blast = _takeOffs[_nextTakeOff % TakeOffCopies];
            _nextTakeOff = (_nextTakeOff + 1) % TakeOffCopies;

            // Its up the ground's; facing the way the robot faces along it.
            Vector3 __up = __ground.normal;
            Vector3 __ahead = Vector3.ProjectOnPlane(__robot.transform.forward, __up);
            if (__ahead.sqrMagnitude < 0.0001f) __ahead = Vector3.ProjectOnPlane(Vector3.forward, __up);
            if (__ahead.sqrMagnitude < 0.0001f) __ahead = Vector3.ProjectOnPlane(Vector3.right, __up);
            __blast.Play(__ground.point, Quaternion.LookRotation(__ahead.normalized, __up), __scale);
        }

        private void Clear()
        {
            _flameLevel = 0f;
            _flameSmokeLevel = 0f;
            _washLevel = 0f;
            _waterLevel = 0f;
            _bubbleLevel = 0f;

            foreach (ParticleSystem __system in new[] { _flame, _flameSmoke, _glow, _embers, _smoke, _ignition, _sputter, _groundWash, _waterSpray, _waterMist, _waterBubbles })
            {
                if (__system != null) __system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (_takeOffs != null)
            {
                foreach (TakeOffCopy __copy in _takeOffs)
                {
                    if (__copy != null && __copy.Root != null) __copy.Stop();
                }
            }

            StopPushingWater();
            ClearTrails();
        }

        private void ClearTrails()
        {
            for (int __i = 0; __i < _trails.Length; __i++)
            {
                if (_trails[__i] == null) continue;

                _trails[__i].emitting = false;
                _trails[__i].Clear();
            }
        }

        #endregion
    }
}
