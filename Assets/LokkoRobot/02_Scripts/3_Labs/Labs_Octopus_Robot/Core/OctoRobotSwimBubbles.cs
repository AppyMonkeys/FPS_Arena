using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// The robot moving under water, in bubbles: the octopus's swim effect (Water_OctopusMove), made for the robot as
    /// OctoRobot_SwimBubbles, coming off it in three layers.
    /// <list type="bullet">
    /// <item>Its fists, shins and feet: bubbles off each for as far as it moves through the water, faster than a
    /// walking pace's sway, so a robot standing still puts out none, a walking one trails them off its swinging legs and
    /// arms, and a punch tears a line of them, with swirls along the fist's path. As each punch strikes, a burst blows
    /// out of the fist, fanning forward, out and up, so it shows round the robot from the camera behind it.</item>
    /// <item>Its body: a wake of bubbles peeling off the back of it, the side it is moving away from, while it goes
    /// through the water.</item>
    /// <item>Its vents: a thin stream always rising from the tops of its shoulders and its upper back, where its
    /// start-up steam comes out.</item>
    /// </list>
    /// How many and how big are on the settings asset, Movement tab, Bubbles Under Water.
    /// <para>
    /// Every bubble starts on the drawn robot, at or round the part that made it (the punch shapes, measured by Tools >
    /// Octopus Robot > Measure Punch Shapes: without them, none), and is left in the water there, not carried along
    /// with the robot: it drifts, rises and shrinks away, and is gone before it gets to the surface. Nothing comes off a
    /// part that is above the surface, or out of the water through the side of the pool.
    /// </para>
    /// <para>
    /// One copy of the effect is made per robot, the first time it is needed, at the scene's root (its particles stay
    /// where they are let go, in the world), and sized by code from the settings and the robot's Size: the prefab is
    /// made for the robot as built (Size 1).
    /// </para>
    /// </summary>
    [RequireComponent(typeof(OctoRobot))]
    [RequireComponent(typeof(OctoRobotWater))]
    [DefaultExecutionOrder(110)]
    public class OctoRobotSwimBubbles : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Bubbles Under Water", "How many and how big are on the settings asset, Movement tab")]
        [AssetsOnly]
        [Tooltip("OctoRobot_SwimBubbles: the octopus's swim effect (Water_OctopusMove) made for the robot, with its " +
                 "Bubbles and its Streaks (the swirls along a fast move). Made for the robot as built, and sized by the " +
                 "settings and the robot's Size as it plays.")]
        private GameObject _effectPrefab;

        #endregion

        #region [ ===== Constants ===== ]

        /// <summary>The bones of the parts bubbles come off as they move: the fists, the shins and the feet.</summary>
        private static readonly HumanBodyBones[] LimbBones =
        {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };

        /// <summary>Bones whose parts are left out of the body's wake, because they have bubbles of their own as they move.</summary>
        private static readonly HumanBodyBones[] NotBody =
        {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
        };

        /// <summary>The bones the back is looked for on: the biggest part of these is the body (the yellow robot's head bone carries all of it).</summary>
        private static readonly HumanBodyBones[] BackBones =
        {
            HumanBodyBones.UpperChest, HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Neck, HumanBodyBones.Head,
        };

        /// <summary>Parts smaller than this share of the biggest part (by the ball round them) are left out of the wake.</summary>
        private const float WakePartShare = 0.25f;

        /// <summary>The share of a fist's or foot's own speed its bubbles start with: the water it drags along.</summary>
        private const float LimbCarry = 0.25f;

        /// <summary>The share of a fist's or foot's own speed its swirls start with, shooting on along its path.</summary>
        private const float StreakCarry = 0.6f;

        /// <summary>Swirls for each bubble, off a move fast enough for them.</summary>
        private const float StreakShare = 0.4f;

        /// <summary>Swirls only come off a move this many times faster than the settings' Fists And Feet From: a punch, a stride's swing.</summary>
        private const float StreakFromFactor = 6f;

        /// <summary>
        /// A move faster than the swirls' start churns the water harder: bubbles for each metre go up with its speed
        /// over that start, to at most this many times as many. A punch, not a stroll, is what tears the water up.
        /// </summary>
        private const float MostChurn = 4f;

        /// <summary>How fast a punch's burst blows out of the fist, slowest and fastest, in m/s for the robot as built (times the bubbles' size).</summary>
        private const float BurstSpeedLow = 5f;
        private const float BurstSpeedHigh = 14f;

        /// <summary>How wide a punch's burst fans out round the way the robot faces (0 straight on, 1 about 45° out), and how much up.</summary>
        private const float BurstFan = 1.1f;
        private const float BurstUp = 0.3f;

        /// <summary>Swirls in a punch's burst, for each bubble in it, and how much faster than the bubbles they go.</summary>
        private const float BurstStreakShare = 0.4f;
        private const float BurstStreakSpeed = 1.8f;

        /// <summary>The share of the body's speed its wake starts with.</summary>
        private const float WakeCarry = 0.15f;

        /// <summary>How far a bubble starts from the middle of a fist or foot, as a share of the ball round it.</summary>
        private const float LimbScatter = 0.5f;

        /// <summary>The random part of a bubble's start speed, in m/s for the robot as built (times the bubbles' size).</summary>
        private const float Spread = 1.5f;

        /// <summary>How fast a vent's bubbles come out of it, in m/s for the robot as built (times the bubbles' size).</summary>
        private const float VentSpeed = 4f;

        /// <summary>How far round a vent its bubbles come out, in metres for the robot as built (times the bubbles' size).</summary>
        private const float VentScatter = 0.3f;

        /// <summary>How big a vent's bubbles are, against the others.</summary>
        private const float VentBubbleSize = 0.8f;

        /// <summary>How the back vents point: back, this much up, and this much out to each side.</summary>
        private const float BackVentUp = 0.5f;
        private const float BackVentOut = 0.45f;

        /// <summary>
        /// How far a part may go in one frame, in metres for the robot as built, before it counts as moved there rather
        /// than swung there (a respawn, a teleport), and puts out nothing.
        /// </summary>
        private const float JumpLimit = 20f;

        /// <summary>The most bubbles off one place in one frame.</summary>
        private const int MaxPerFrame = 40;

        /// <summary>How far under the surface a bubble has to start, in metres for the robot as built (times its Size).</summary>
        private const float SurfaceMargin = 0.5f;

        /// <summary>A bubble that would have less time than this before it got to the surface is not made, in seconds.</summary>
        private const float ShortestLife = 0.15f;

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobot _robot;
        private OctoRobotWater _water;

        // The parts it all comes off, by their numbers on the animation handler, looked for the first time they are needed.
        private bool _partsFound;
        private int[] _limbParts = new int[0];
        private int _backPart = -1;
        private int[] _shoulderParts = new int[0];
        private readonly List<int> _wakeParts = new List<int>();
        private readonly List<float> _wakeWeights = new List<float>();
        private float _wakeWeightTotal;

        // Where each was last frame, and the bubbles it is owed and has not yet made, as fractions of one.
        private bool _tracking;
        private Vector3[] _limbLast = new Vector3[0];
        private float[] _limbOwed = new float[0];
        private float[] _streakOwed = new float[0];
        private Vector3 _backLast;
        private float _wakeOwed;
        private readonly float[] _ventOwed = new float[4];

        // A punch that struck this frame (told from inside the Animator's update), burst out once the robot is posed.
        private OctoRobotAnimationHandler _subscribedTo;
        private bool _strikePending;

        // The effect's copy and its two systems, with their values as made (for the robot as built). Never serialized:
        // the Editor's script reload would bring them back empty rather than null, and the copy would never be made.
        [NonSerialized] private GameObject _effect;
        [NonSerialized] private ParticleSystem _bubbles;
        [NonSerialized] private ParticleSystem _streaks;
        private float _grow = -1f;
        private Vector2 _bubbleSize;
        private Vector2 _bubbleLife;
        private float _bubbleGravity;
        private float _bubbleDrag;
        private float _bubbleNoise;
        private float _bubbleNoiseFrequency;
        private float _streakNoise;
        private float _streakNoiseFrequency;
        private Vector3 _streakSize;

        /// <summary>The fastest a bubble rises at the size it is played at, in m/s, to keep it under the surface.</summary>
        private float _riseSpeed;

        private ParticleSystem.EmitParams _bubbleParams;
        private ParticleSystem.EmitParams _streakParams;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>Whether it is putting out bubbles: in the water, with somewhere to put them.</summary>
        [ShowInInspector, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        public bool Bubbling => _tracking;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _robot = GetComponent<OctoRobot>();
            _water = GetComponent<OctoRobotWater>();
        }

        private void OnEnable()
        {
            if (_robot != null) _robot.Respawned += HandleRespawned;
        }

        private void OnDisable()
        {
            if (_robot != null) _robot.Respawned -= HandleRespawned;
            if (_subscribedTo != null) _subscribedTo.PunchHitFrame -= HandlePunchHitFrame;
            _subscribedTo = null;
            _tracking = false;
            _strikePending = false;
        }

        private void OnDestroy()
        {
            if (_effect != null) Destroy(_effect);
            _effect = null;
        }

        private void LateUpdate()
        {
            // Told of each punch striking by the animation handler, which is there once the robot has woken.
            OctoRobotAnimationHandler __handler = _robot != null ? _robot.Animation : null;
            if (__handler != _subscribedTo)
            {
                if (_subscribedTo != null) _subscribedTo.PunchHitFrame -= HandlePunchHitFrame;
                _subscribedTo = __handler;
                if (_subscribedTo != null) _subscribedTo.PunchHitFrame += HandlePunchHitFrame;
            }

            bool __struck = _strikePending;
            _strikePending = false;

            if (!ShouldBubble(out OctoRobotConfig __config, out OctoRobotAnimationHandler __animation))
            {
                _tracking = false;
                return;
            }

            if (!_partsFound) FindParts(__animation);
            if (_effect == null) MakeEffect();
            if (_bubbles == null) return;

            float __size = Mathf.Max(0.01f, _robot.Size);
            SetGrow(__config.swimBubblesSize * __size);

            float __surface = _water.SurfaceHeight - SurfaceMargin * __size;
            Collider __volume = _water.WaterVolume;
            float __deltaTime = Time.deltaTime;
            bool __fresh = !_tracking;
            _tracking = true;

            BubbleOffLimbs(__animation, __config, __size, __surface, __volume, __deltaTime, __fresh);
            BubbleOffBody(__animation, __config, __size, __surface, __volume, __deltaTime, __fresh);
            BubbleOutOfVents(__animation, __config, __surface, __volume, __deltaTime);
            if (__struck) BurstOutOfFist(__animation, __config, __surface, __volume);
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        // From inside the Animator's update, where the fist is not yet where it will be drawn: burst out in LateUpdate.
        private void HandlePunchHitFrame()
        {
            _strikePending = true;
        }

        // Back where it started: nothing for the jump there.
        private void HandleRespawned(OctoRobot __robot)
        {
            _tracking = false;
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>Whether it should bubble this frame: in the water, there, with the settings and the effect.</summary>
        private bool ShouldBubble(out OctoRobotConfig __config, out OctoRobotAnimationHandler __animation)
        {
            __config = _robot != null ? _robot.Config : null;
            __animation = _robot != null ? _robot.Animation : null;

            if (_robot == null || _water == null || __config == null || __animation == null || _effectPrefab == null) return false;
            if (__config.swimBubblesSize <= 0f || !_water.InWater) return false;
            return !_robot.IsGone && _robot.State != RobotState.Respawning;
        }

        /// <summary>Bubbles, and swirls on a fast move, off each fist, shin and foot for as far as it went this frame.</summary>
        private void BubbleOffLimbs(OctoRobotAnimationHandler __animation, OctoRobotConfig __config, float __size, float __surface,
            Collider __volume, float __deltaTime, bool __fresh)
        {
            float __from = __config.limbBubblesFromSpeed * __size;
            float __streakFrom = __from * StreakFromFactor;

            for (int __i = 0; __i < _limbParts.Length; __i++)
            {
                if (!__animation.TryGetPartBall(_limbParts[__i], out Vector3 __centre, out float __radius)) continue;

                Vector3 __moved = __centre - _limbLast[__i];
                _limbLast[__i] = __centre;
                if (__fresh || __moved.sqrMagnitude > JumpLimit * JumpLimit * __size * __size || __deltaTime <= 0f) continue;

                float __speed = __moved.magnitude / __deltaTime;
                if (__speed <= __from || __config.limbBubbles <= 0f || !IsInWater(__centre, __surface, __volume)) continue;

                Vector3 __velocity = __moved / __deltaTime;
                float __churn = Mathf.Clamp(__speed / Mathf.Max(0.01f, __streakFrom), 1f, MostChurn);
                int __count = Take(ref _limbOwed[__i], (__speed - __from) * __deltaTime * __config.limbBubbles * __churn / __size);
                for (int __b = 0; __b < __count; __b++)
                {
                    Vector3 __at = __centre - __moved * UnityEngine.Random.value + UnityEngine.Random.insideUnitSphere * (__radius * LimbScatter);
                    EmitBubble(__at, __velocity * LimbCarry + UnityEngine.Random.insideUnitSphere * (Spread * _grow), 1f, __surface);
                }

                if (_streaks == null || __speed <= __streakFrom) continue;

                __count = Take(ref _streakOwed[__i], (__speed - __streakFrom) * __deltaTime * __config.limbBubbles * StreakShare / __size);
                for (int __s = 0; __s < __count; __s++)
                {
                    Vector3 __at = __centre - __moved * UnityEngine.Random.value + UnityEngine.Random.insideUnitSphere * (__radius * LimbScatter);
                    if (__at.y > __surface) continue;

                    _streakParams.position = __at;
                    _streakParams.velocity = __velocity * StreakCarry;
                    _streaks.Emit(_streakParams, 1);
                }
            }
        }

        /// <summary>The body's wake: bubbles off the back of its drawn parts, the side it is going away from, for as far as it went.</summary>
        private void BubbleOffBody(OctoRobotAnimationHandler __animation, OctoRobotConfig __config, float __size, float __surface,
            Collider __volume, float __deltaTime, bool __fresh)
        {
            if (!__animation.TryGetPartBall(_backPart, out Vector3 __middle, out float __middleRadius)) return;

            Vector3 __moved = __middle - _backLast;
            _backLast = __middle;
            if (__fresh || __moved.sqrMagnitude > JumpLimit * JumpLimit * __size * __size || __deltaTime <= 0f) return;

            float __from = __config.bodyWakeFromSpeed * __size;
            float __speed = __moved.magnitude / __deltaTime;
            if (__speed <= __from || __config.bodyWakeBubbles <= 0f || _wakeWeightTotal <= 0f || !IsInWater(__middle, __surface, __volume)) return;

            Vector3 __velocity = __moved / __deltaTime;
            Vector3 __away = -__moved.normalized;
            int __count = Take(ref _wakeOwed, (__speed - __from) * __deltaTime * __config.bodyWakeBubbles / __size);
            for (int __b = 0; __b < __count; __b++)
            {
                // Off a part picked by how big it is, on its side away from the way the robot is going.
                int __part = PickWakePart();
                Vector3 __out = (__away + UnityEngine.Random.insideUnitSphere * 0.9f).normalized;
                if (Vector3.Dot(__out, __away) < 0.1f) __out = __away;
                if (!__animation.TryGetPartSurface(__part, __out, out Vector3 __at)) continue;

                Vector3 __push = __out * (Spread * 0.5f * _grow) + UnityEngine.Random.insideUnitSphere * (Spread * 0.5f * _grow);
                EmitBubble(__at, __velocity * WakeCarry + __push, 1f, __surface);
            }
        }

        /// <summary>The thin streams out of the vents on the tops of the shoulders and the upper back.</summary>
        private void BubbleOutOfVents(OctoRobotAnimationHandler __animation, OctoRobotConfig __config, float __surface, Collider __volume,
            float __deltaTime)
        {
            if (__config.ventBubbles <= 0f || __deltaTime <= 0f) return;

            Transform __robot = _robot.transform;
            for (int __v = 0; __v < _ventOwed.Length; __v++)
            {
                // Two on the shoulders, pointing up, and two on the upper back, pointing back, up and out to their side.
                int __part;
                Vector3 __out;
                if (__v < 2)
                {
                    __part = __v < _shoulderParts.Length ? _shoulderParts[__v] : -1;
                    __out = __robot.up;
                }
                else
                {
                    __part = _backPart;
                    float __side = __v == 2 ? -BackVentOut : BackVentOut;
                    __out = (-__robot.forward + __robot.up * BackVentUp + __robot.right * __side).normalized;
                }

                if (!__animation.TryGetPartSurface(__part, __out, out Vector3 __vent) || !IsInWater(__vent, __surface, __volume))
                {
                    _ventOwed[__v] = 0f;
                    continue;
                }

                int __count = Take(ref _ventOwed[__v], __config.ventBubbles * __deltaTime);
                for (int __b = 0; __b < __count; __b++)
                {
                    Vector3 __at = __vent + UnityEngine.Random.insideUnitSphere * (VentScatter * _grow);
                    Vector3 __velocity = __out * (VentSpeed * _grow) + UnityEngine.Random.insideUnitSphere * (Spread * 0.2f * _grow);
                    EmitBubble(__at, __velocity, VentBubbleSize, __surface);
                }
            }
        }

        /// <summary>
        /// A punch striking: bubbles and swirls blown out of the fist further out in front, fanning forward, out and up,
        /// so the water it shoves aside shows round the robot even from behind.
        /// </summary>
        private void BurstOutOfFist(OctoRobotAnimationHandler __animation, OctoRobotConfig __config, float __surface, Collider __volume)
        {
            if (__config.punchBubbles <= 0 || _limbParts.Length < 2) return;

            Transform __robot = _robot.transform;
            bool __hasLeft = __animation.TryGetPartBall(_limbParts[0], out Vector3 __left, out float __leftRadius);
            bool __hasRight = __animation.TryGetPartBall(_limbParts[1], out Vector3 __right, out float __rightRadius);
            if (!__hasLeft && !__hasRight) return;

            bool __useLeft = __hasLeft && (!__hasRight || Vector3.Dot(__left - __right, __robot.forward) >= 0f);
            Vector3 __fist = __useLeft ? __left : __right;
            float __radius = __useLeft ? __leftRadius : __rightRadius;
            if (!IsInWater(__fist, __surface, __volume)) return;

            int __count = Mathf.Min(__config.punchBubbles, MaxPerFrame * 5);
            int __streaks = _streaks != null ? Mathf.RoundToInt(__count * BurstStreakShare) : 0;
            for (int __b = 0; __b < __count + __streaks; __b++)
            {
                Vector3 __out = (__robot.forward + UnityEngine.Random.insideUnitSphere * BurstFan + __robot.up * BurstUp).normalized;
                Vector3 __at = __fist + UnityEngine.Random.insideUnitSphere * (__radius * LimbScatter);
                float __speed = UnityEngine.Random.Range(BurstSpeedLow, BurstSpeedHigh) * _grow;

                if (__b < __count)
                {
                    EmitBubble(__at, __out * __speed, 1f, __surface);
                    continue;
                }

                if (__at.y > __surface) continue;

                _streakParams.position = __at;
                _streakParams.velocity = __out * (__speed * BurstStreakSpeed);
                _streaks.Emit(_streakParams, 1);
            }
        }

        /// <summary>
        /// One bubble at <paramref name="__at"/>, going at <paramref name="__velocity"/>, <paramref name="__sizeShare"/> of
        /// its usual size, living no longer than it takes to rise to <paramref name="__surface"/>. None above it.
        /// </summary>
        private void EmitBubble(Vector3 __at, Vector3 __velocity, float __sizeShare, float __surface)
        {
            float __depth = __surface - __at.y;
            if (__depth <= 0f) return;

            float __life = UnityEngine.Random.Range(_bubbleLife.x, _bubbleLife.y);
            float __rise = _riseSpeed + Mathf.Max(0f, __velocity.y);
            if (__rise > 0f) __life = Mathf.Min(__life, __depth / __rise);
            if (__life < ShortestLife) return;

            _bubbleParams.position = __at;
            _bubbleParams.velocity = __velocity;
            _bubbleParams.startLifetime = __life;
            _bubbleParams.startSize = UnityEngine.Random.Range(_bubbleSize.x, _bubbleSize.y) * _grow * __sizeShare;
            _bubbles.Emit(_bubbleParams, 1);
        }

        /// <summary>Adds <paramref name="__more"/> to what is owed and takes the whole bubbles out of it, no more than <see cref="MaxPerFrame"/>.</summary>
        private static int Take(ref float __owed, float __more)
        {
            __owed += __more;
            int __count = Mathf.FloorToInt(__owed);
            __owed -= __count;
            return Mathf.Min(__count, MaxPerFrame);
        }

        /// <summary>
        /// Whether <paramref name="__point"/> is under <paramref name="__surface"/> and inside the water the robot is in,
        /// not out through the side of the pool.
        /// </summary>
        private static bool IsInWater(Vector3 __point, float __surface, Collider __volume)
        {
            if (__point.y > __surface) return false;
            if (__volume == null || !__volume.enabled) return true;

            // A closest point is only there for convex shapes: a water volume of another kind is taken as reaching everywhere under its surface.
            if (__volume is MeshCollider __mesh && !__mesh.convex) return true;
            return (__volume.ClosestPoint(__point) - __point).sqrMagnitude < 0.01f;
        }

        /// <summary>A part of the body for the wake, picked by how big it is.</summary>
        private int PickWakePart()
        {
            float __pick = UnityEngine.Random.value * _wakeWeightTotal;
            for (int __i = 0; __i < _wakeParts.Count; __i++)
            {
                __pick -= _wakeWeights[__i];
                if (__pick <= 0f) return _wakeParts[__i];
            }

            return _wakeParts[_wakeParts.Count - 1];
        }

        /// <summary>Finds the parts it all comes off: the fists, shins and feet, the body for the wake, and the vents' parts.</summary>
        private void FindParts(OctoRobotAnimationHandler __animation)
        {
            _partsFound = true;

            _limbParts = new int[LimbBones.Length];
            for (int __i = 0; __i < LimbBones.Length; __i++) _limbParts[__i] = __animation.FindBiggestPart(LimbBones[__i]);
            _limbLast = new Vector3[LimbBones.Length];
            _limbOwed = new float[LimbBones.Length];
            _streakOwed = new float[LimbBones.Length];

            _backPart = -1;
            float __backRadius = 0f;
            for (int __i = 0; __i < BackBones.Length; __i++)
            {
                int __part = __animation.FindBiggestPart(BackBones[__i]);
                if (!__animation.TryGetPartBall(__part, out _, out float __radius) || __radius <= __backRadius) continue;

                _backPart = __part;
                __backRadius = __radius;
            }

            _shoulderParts = new[]
            {
                __animation.FindBiggestPart(HumanBodyBones.LeftShoulder),
                __animation.FindBiggestPart(HumanBodyBones.RightShoulder),
            };

            // The wake comes off every sizeable part that is not a fist, shin or foot, picked by the area it shows.
            _wakeParts.Clear();
            _wakeWeights.Clear();
            _wakeWeightTotal = 0f;
            float __biggest = 0f;
            for (int __i = 0; __i < __animation.PartCount; __i++)
            {
                if (__animation.TryGetPartBall(__i, out _, out float __radius)) __biggest = Mathf.Max(__biggest, __radius);
            }

            for (int __i = 0; __i < __animation.PartCount; __i++)
            {
                if (!__animation.TryGetPartBall(__i, out _, out float __radius) || __radius < __biggest * WakePartShare) continue;
                if (Array.IndexOf(NotBody, __animation.PartBone(__i)) >= 0) continue;

                _wakeParts.Add(__i);
                _wakeWeights.Add(__radius * __radius);
                _wakeWeightTotal += __radius * __radius;
            }
        }

        /// <summary>Makes the effect's copy at the scene's root, running with nothing in it, and notes its values as made.</summary>
        private void MakeEffect()
        {
            _effect = Instantiate(_effectPrefab);
            _effect.name = name + " " + _effectPrefab.name;
            _effect.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _effect.transform.localScale = Vector3.one;

            Transform __bubbles = _effect.transform.Find("Bubbles");
            Transform __streaks = _effect.transform.Find("Streaks");
            _bubbles = __bubbles != null ? __bubbles.GetComponent<ParticleSystem>() : null;
            _streaks = __streaks != null ? __streaks.GetComponent<ParticleSystem>() : null;
            _grow = -1f;

            if (_bubbles != null)
            {
                ParticleSystem.MainModule __main = _bubbles.main;
                _bubbleSize = Range(__main.startSize);
                _bubbleLife = Range(__main.startLifetime);
                _bubbleGravity = __main.gravityModifierMultiplier;
                _bubbleDrag = _bubbles.limitVelocityOverLifetime.enabled ? _bubbles.limitVelocityOverLifetime.dragMultiplier : 0f;
                _bubbleNoise = _bubbles.noise.strengthMultiplier;
                _bubbleNoiseFrequency = _bubbles.noise.frequency;
                _bubbles.Play(true);
            }

            if (_streaks != null)
            {
                ParticleSystem.MainModule __main = _streaks.main;
                _streakSize = new Vector3(__main.startSizeXMultiplier, __main.startSizeYMultiplier, __main.startSizeZMultiplier);
                _streakNoise = _streaks.noise.strengthMultiplier;
                _streakNoiseFrequency = _streaks.noise.frequency;
                _streaks.Play(true);
            }
        }

        /// <summary>The lowest and highest of a start value set as one number or as two (anything else: its multiplier, both ways).</summary>
        private static Vector2 Range(ParticleSystem.MinMaxCurve __curve)
        {
            switch (__curve.mode)
            {
                case ParticleSystemCurveMode.Constant: return new Vector2(__curve.constant, __curve.constant);
                case ParticleSystemCurveMode.TwoConstants: return new Vector2(__curve.constantMin, __curve.constantMax);
                default: return new Vector2(__curve.curveMultiplier, __curve.curveMultiplier);
            }
        }

        /// <summary>
        /// Plays the effect <paramref name="__grow"/> times as big as made: its sizes, its drift and its rise grow with it,
        /// and its wobble gets wider in step, so it looks the same at any size.
        /// </summary>
        private void SetGrow(float __grow)
        {
            if (Mathf.Approximately(__grow, _grow)) return;
            _grow = __grow;

            if (_bubbles != null)
            {
                ParticleSystem.MainModule __main = _bubbles.main;
                __main.gravityModifierMultiplier = _bubbleGravity * __grow;

                ParticleSystem.NoiseModule __noise = _bubbles.noise;
                __noise.strengthMultiplier = _bubbleNoise * __grow;
                __noise.frequency = _bubbleNoiseFrequency / Mathf.Max(0.01f, __grow);

                // Rising against linear drag it tops out at its push over the drag, plus what the wobble adds.
                float __lift = -Physics.gravity.y * -_bubbleGravity * __grow;
                float __rise = _bubbleDrag > 0f ? __lift / _bubbleDrag : __lift * _bubbleLife.y;
                _riseSpeed = Mathf.Max(0f, __rise) + _bubbleNoise * __grow;
            }

            if (_streaks != null)
            {
                ParticleSystem.MainModule __main = _streaks.main;
                __main.startSizeXMultiplier = _streakSize.x * __grow;
                __main.startSizeYMultiplier = _streakSize.y * __grow;
                __main.startSizeZMultiplier = _streakSize.z * __grow;

                ParticleSystem.NoiseModule __noise = _streaks.noise;
                __noise.strengthMultiplier = _streakNoise * __grow;
                __noise.frequency = _streakNoiseFrequency / Mathf.Max(0.01f, __grow);
            }
        }

        #endregion
    }
}
