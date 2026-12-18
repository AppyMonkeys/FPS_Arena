using System.Collections.Generic;
using FMODUnity;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Octo.Robot.Pogo
{
    /// <summary>
    /// How a pogo (<see cref="OctoRobotPogo"/>) looks and sounds: the black pogo's animations (its NPC_Pogo_Boss
    /// controller), the warning on the ground where it will land, its landing, hurt and death effects, and its sounds. The
    /// pogo says what happens; this shows it.
    /// <para>
    /// The effects are the black pogo's, grown with the pogo: they scale with its transform, and their pull down is
    /// grown with it here, so what they throw up comes down as far for their size. The warning is grown to the pogo's
    /// Stomp Radius each time it is shown.
    /// </para>
    /// <para>
    /// A stomp's dust goes as far as the stomp reaches: the slam throws its dust as far as its size does, so one of its
    /// dusts (Dust Out To The Edge) is also thrown up along the shockwave as it spreads, a scatter of it on the way out and
    /// a wall of it all the way round at the Stomp Radius, only where there is ground.
    /// </para>
    /// </summary>
    [TypeInfoBox("How the pogo looks and sounds: the black pogo's animations, effects and sounds, grown with it.")]
    [DisallowMultipleComponent]
    public class OctoRobotPogoView : MonoBehaviour
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Animations", "The black pogo's (NPC_Pogo_Boss controller)")]
        [Required, ChildGameObjectsOnly]
        private Animator _animator;

        [SerializeField]
        [TitleGroup("Effects", "The black pogo's, grown with it")]
        [ChildGameObjectsOnly]
        [Tooltip("Shown on the ground where it will land while it aims, grown to its Stomp Radius.")]
        private ParticleSystem _warning;

        [SerializeField]
        [TitleGroup("Effects")]
        [LabelText("Warning Radius At Scale 1")]
        [SuffixLabel("m", true)]
        [ShowIf(nameof(_warning))]
        [Tooltip("How far out the warning's circle reaches on a pogo of scale 1, in metres: what it is grown from to the " +
                 "Stomp Radius. Measured when the prefab was made.")]
        [MinValue(0.01)] private float _warningRadiusAsMade = 10f;

        [SerializeField]
        [TitleGroup("Effects")]
        [ChildGameObjectsOnly]
        [Tooltip("Played as it lands.")]
        private ParticleSystem _landing;

        [SerializeField]
        [TitleGroup("Effects")]
        [ChildGameObjectsOnly]
        [Tooltip("Played as a blow knocks it back.")]
        private ParticleSystem _hurt;

        [SerializeField]
        [TitleGroup("Effects")]
        [ChildGameObjectsOnly]
        [Tooltip("Played where it dies.")]
        private ParticleSystem _death;

        [SerializeField]
        [TitleGroup("Stomp", "Where it comes down on a stomp: the robots' own heavy landing")]
        [AssetsOnly]
        [Tooltip("The dust, rubble and grit thrown up where it lands on a stomp: OctoRobot_DeathSlam, which a red robot's " +
                 "leap lands with too. None: no slam.")]
        private GameObject _stompSlam;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Slam Size")]
        [SuffixLabel("x its scale", true)]
        [ShowIf(nameof(_stompSlam))]
        [Tooltip("How big the slam plays, times the pogo's own scale: 0.7 on a pogo of scale 6 plays it 4.2 times as big as " +
                 "made (a red robot's leap lands with it 5.5 times).")]
        [MinValue(0)] private float _stompSlamSize = 0.7f;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Shockwave")]
        [ChildGameObjectsOnly]
        [Tooltip("The ring that spreads over the ground from where it lands out to its Stomp Radius, so the stomp's reach " +
                 "shows: the robots' punch ring laid flat, as their own stomps show it. None: no ring.")]
        private ParticleSystem _stompWave;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Dust Out To The Edge")]
        [ShowIf(nameof(_stompSlam))]
        [ValueDropdown(nameof(SlamDusts))]
        [InfoBox("The slam has no dust of that name: none goes out to the edge.", InfoMessageType.Warning, nameof(EdgeDustMissing))]
        [Tooltip("Which of the slam's dusts is also thrown up along the shockwave as it spreads: a scatter of it on the way " +
                 "out and a wall of it all the way round at the Stomp Radius, so the dust goes as far as the stomp reaches, " +
                 "whatever the radius. Only where there is ground. None: only the slam's own dust, which goes as far as the " +
                 "slam's size throws it.")]
        private string _edgeDustFrom = "DustWave";

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Edge Dust Size")]
        [SuffixLabel("x the slam's", true)]
        [ShowIf(nameof(ThrowsEdgeDust))]
        [Tooltip("How big its puffs are, times the slam's own: 2.5 makes them two and a half times the slam's dust.")]
        [MinValue(0.1)] private float _edgeDustSize = 2.5f;

        [SerializeField]
        [TitleGroup("Stomp")]
        [LabelText("Edge Dust Amount")]
        [ShowIf(nameof(ThrowsEdgeDust))]
        [PropertyRange(0.1, 2)]
        [Tooltip("How many puffs: at 1 the wall at the Stomp Radius is closed, its puffs side by side; at 0.5 there are half " +
                 "as many, with gaps. The count comes from the radius and the puffs' size, so a wider stomp throws up more.")]
        private float _edgeDustAmount = 1f;

        [SerializeField]
        [TitleGroup("Sounds", "FMOD, the black pogo's and the green's")]
        [ChildGameObjectsOnly]
        private StudioEventEmitter _jumpSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [ChildGameObjectsOnly]
        private StudioEventEmitter _landSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [ChildGameObjectsOnly]
        private StudioEventEmitter _hurtSound;

        [SerializeField]
        [TitleGroup("Sounds")]
        [ChildGameObjectsOnly]
        private StudioEventEmitter _deathSound;

        #endregion

        #region [ ===== Constants ===== ]

        private static readonly int JumpParam = Animator.StringToHash("Jump");
        private static readonly int LandParam = Animator.StringToHash("Land");
        private static readonly int HurtParam = Animator.StringToHash("Hurt");
        private static readonly int DeathParam = Animator.StringToHash("Death");
        private static readonly int IdleParam = Animator.StringToHash("Idle");

        /// <summary>The most puffs one stomp throws out to the edge: half of them at most on the way out.</summary>
        private const int EdgeDustMostPuffs = 400;

        /// <summary>How far apart the puffs are, times their size: in the wall at the Stomp Radius, and in the scatter on the way out.</summary>
        private const float EdgeWallGap = 0.6f;
        private const float EdgeScatterGap = 2.2f;

        /// <summary>
        /// How fast the puffs are thrown out and up, as shares of the dust's own start speed (grown with it): low, so they
        /// billow over the ground rather than rise; the wall's not out at all, so it stays on the Stomp Radius.
        /// </summary>
        private const float EdgeWallOut = 0f;
        private const float EdgeWallUp = 0.1f;
        private const float EdgeScatterOut = 0.03f;
        private const float EdgeScatterUp = 0.1f;

        /// <summary>How long the dust takes to reach the Stomp Radius with no shockwave to go with.</summary>
        private const float EdgeSpreadNoWave = 0.6f;

        #endregion

        #region [ ===== Private State ===== ]

        /// <summary>
        /// The warning's size and turn in the level as it is on this pogo, and how far out its circle reaches at that size,
        /// before it is grown to a Stomp Radius.
        /// </summary>
        private Vector3 _warningScaleAsMade = Vector3.one;
        private Quaternion _warningTurnAsMade = Quaternion.identity;
        private float _warningRadiusHere = 10f;

        /// <summary>The stomp's slam, one copy out in the level beside it, and the pull and drag each of its systems was made with.</summary>
        private GameObject _slam;
        private ParticleSystem[] _slamSystems = new ParticleSystem[0];
        private float[] _slamPull = new float[0];
        private float[] _slamDrag = new float[0];

        /// <summary>How wide the shockwave ring is as made, at a scale of 1: what it is grown from to the Stomp Radius.</summary>
        private float _stompWaveSize;

        /// <summary>
        /// The dust thrown out to the Stomp Radius: its own copy of one of the slam's dusts, puffed by hand, with the pull,
        /// drag, puff size and speed it was made with, and how much it is grown for this stomp.
        /// </summary>
        private ParticleSystem _edgeDust;
        private float _edgeDustPull;
        private float _edgeDustDrag;
        private float _edgeDustPuffAsMade;
        private float _edgeDustSpeedAsMade;
        private float _edgeDustScale = 1f;

        /// <summary>
        /// The spread under way: from where, how far, how long since the stomp (below 0: none), how long the shockwave
        /// takes to reach the Stomp Radius, and the part of a scatter puff left over from the last frame.
        /// </summary>
        private Vector3 _spreadFrom;
        private float _spreadRadius;
        private float _spreadClock = -1f;
        private float _spreadTime = EdgeSpreadNoWave;
        private float _scatterOwed;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            GrowEffectsPull();

            // The warning is shown where it will land, not where it is: it goes into the level beside the pogo.
            if (_warning != null)
            {
                _warningScaleAsMade = _warning.transform.lossyScale;
                _warningTurnAsMade = _warning.transform.rotation;
                _warningRadiusHere = _warningRadiusAsMade * Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
                _warning.transform.SetParent(transform.parent, true);
                _warning.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            // The stomp's slam and shockwave play where it lands, so they go into the level beside it too.
            if (_stompSlam != null)
            {
                _slam = Instantiate(_stompSlam, transform.parent);
                _slam.name = _stompSlam.name + " (" + name + ")";
                _slamSystems = _slam.GetComponentsInChildren<ParticleSystem>(true);
                _slamPull = new float[_slamSystems.Length];
                _slamDrag = new float[_slamSystems.Length];
                for (int __i = 0; __i < _slamSystems.Length; __i++)
                {
                    _slamPull[__i] = _slamSystems[__i].main.gravityModifierMultiplier;
                    _slamDrag[__i] = _slamSystems[__i].limitVelocityOverLifetime.dragMultiplier;
                    _slamSystems[__i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                if (!string.IsNullOrEmpty(_edgeDustFrom))
                {
                    ParticleSystem __from = System.Array.Find(_slamSystems, __s => __s != null && __s.name == _edgeDustFrom);
                    if (__from != null) MakeEdgeDust(__from);
                }
            }

            if (_stompWave != null)
            {
                _stompWaveSize = _stompWave.main.startSize.constantMax;
                _spreadTime = Mathf.Max(0.05f, Most(_stompWave.main.startLifetime));
                _stompWave.transform.SetParent(transform.parent, true);
                _stompWave.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void Update()
        {
            if (_spreadClock >= 0f) TickSpread(Time.deltaTime);
        }

        private void OnDestroy()
        {
            // Out in the level beside it, the warning, the stomp's slam, shockwave and dust, and the death are gone with it.
            if (_warning != null) Destroy(_warning.gameObject);
            if (_slam != null) Destroy(_slam);
            if (_edgeDust != null) Destroy(_edgeDust.gameObject);
            if (_stompWave != null) Destroy(_stompWave.gameObject);
            if (_death != null && !_death.transform.IsChildOf(transform)) Destroy(_death.gameObject, 5f);
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Its idle: looking about for someone to go for, or watching someone it has in its sights.</summary>
        public void SetSearching(bool __searching)
        {
            if (_animator != null && _animator.isActiveAndEnabled) _animator.SetBool(IdleParam, __searching);
        }

        /// <summary>The warning on the ground at <paramref name="__at"/>, as big as a stomp reaching <paramref name="__radius"/>.</summary>
        public void ShowWarning(Vector3 __at, float __radius)
        {
            if (_warning == null) return;

            Transform __marker = _warning.transform;
            __marker.SetPositionAndRotation(__at, _warningTurnAsMade);

            Vector3 __parent = __marker.parent != null ? __marker.parent.lossyScale : Vector3.one;
            Vector3 __grown = _warningScaleAsMade * (__radius / Mathf.Max(0.01f, _warningRadiusHere));
            __marker.localScale = new Vector3(__grown.x / Mathf.Max(0.0001f, __parent.x), __grown.y / Mathf.Max(0.0001f, __parent.y),
                                              __grown.z / Mathf.Max(0.0001f, __parent.z));

            _warning.Clear(true);
            _warning.Play(true);
        }

        public void HideWarning()
        {
            if (_warning != null) _warning.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void PlayJump()
        {
            if (_animator != null && _animator.isActiveAndEnabled)
            {
                _animator.ResetTrigger(LandParam);
                _animator.SetTrigger(JumpParam);
            }

            Play(_jumpSound);
        }

        /// <summary>
        /// Its touching down, without a sound: the dust, and with <paramref name="__animated"/> its Land animation (not
        /// after a hop knocked back, which played its hurt). For a landing whose stomp brings the slam's sound
        /// (<see cref="PlayStomp"/>).
        /// </summary>
        public void PlayTouchDown(bool __animated)
        {
            if (__animated && _animator != null && _animator.isActiveAndEnabled) _animator.SetTrigger(LandParam);
            if (_landing != null) _landing.Play(true);
        }

        /// <summary>A landing that is not a stomp: its touching down (<see cref="PlayTouchDown"/>), with the slam's sound.</summary>
        public void PlayLand(bool __animated)
        {
            PlayTouchDown(__animated);
            Play(_landSound);
        }

        /// <summary>
        /// Its stomp coming down at <paramref name="__at"/>: the robots' heavy-landing slam, grown with the pogo (Slam
        /// Size), laid along the way it faces, and the shockwave ring spreading over the ground out to
        /// <paramref name="__radius"/>, where its stomp reaches, with the slam's sound. As a red robot's leap lands
        /// (OctoRobotEffects). Dust goes out with the ring to <paramref name="__radius"/> (Dust Out To The Edge).
        /// </summary>
        public void PlayStomp(Vector3 __at, float __radius)
        {
            Play(_landSound);

            float __size = _stompSlamSize * Mathf.Abs(transform.lossyScale.y);
            if (_slam != null && __size > 0f)
            {
                Vector3 __along = transform.forward;
                __along.y = 0f;
                if (__along.sqrMagnitude < 0.0001f) __along = Vector3.forward;

                Transform __slam = _slam.transform;
                __slam.SetPositionAndRotation(__at, Quaternion.LookRotation(__along.normalized, Vector3.up));
                float __parent = __slam.parent != null ? Mathf.Abs(__slam.parent.lossyScale.x) : 1f;
                __slam.localScale = Vector3.one * (__size / Mathf.Max(0.0001f, __parent));

                for (int __i = 0; __i < _slamSystems.Length; __i++)
                {
                    ParticleSystem __system = _slamSystems[__i];
                    if (__system == null) continue;

                    // Grown with the slam: its pull down; and drag that goes with the speed squared comes down as the speeds go up.
                    ParticleSystem.MainModule __main = __system.main;
                    __main.gravityModifierMultiplier = _slamPull[__i] * __size;
                    ParticleSystem.LimitVelocityOverLifetimeModule __limit = __system.limitVelocityOverLifetime;
                    if (__limit.enabled) __limit.dragMultiplier = __limit.multiplyDragByParticleVelocity ? _slamDrag[__i] / __size : _slamDrag[__i];

                    __system.Clear(false);
                    __system.Play(false);
                }

                if (_edgeDust != null && __radius > 0f) StartSpread(__at, __radius, __size * _edgeDustSize);
            }

            if (_stompWave != null && _stompWaveSize > 0f && __radius > 0f)
            {
                // The ring is its start size times its scale across: grown to reach the Stomp Radius.
                Transform __wave = _stompWave.transform;
                float __parent = __wave.parent != null ? Mathf.Abs(__wave.parent.lossyScale.x) : 1f;
                float __scale = 2f * __radius / (_stompWaveSize * Mathf.Max(0.0001f, __parent));
                __wave.localScale = new Vector3(__scale, __scale, __scale);
                __wave.position = __at + Vector3.up * 0.3f;

                _stompWave.Clear(true);
                _stompWave.Play(true);
            }
        }

        public void PlayHurt()
        {
            if (_animator != null && _animator.isActiveAndEnabled) _animator.SetTrigger(HurtParam);
            if (_hurt != null) _hurt.Play(true);
            Play(_hurtSound);
        }

        /// <summary>Its death where it is: the animation, and the explosion left in the level to play out after it has gone.</summary>
        public void PlayDeath()
        {
            HideWarning();
            if (_animator != null && _animator.isActiveAndEnabled) _animator.SetTrigger(DeathParam);

            if (_death != null)
            {
                _death.transform.SetParent(transform.parent, true);
                _death.Play(true);
            }

            Play(_deathSound);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        private static void Play(StudioEventEmitter __sound)
        {
            if (__sound != null && __sound.isActiveAndEnabled) __sound.Play();
        }

        /// <summary>
        /// Its own copy of the slam's dust <paramref name="__from"/>, out in the level beside it, for the dust going out to
        /// the edge: nothing of its own is let out (no bursts), it is puffed by hand along the shockwave.
        /// </summary>
        private void MakeEdgeDust(ParticleSystem __from)
        {
            _edgeDust = Instantiate(__from, transform.parent);
            _edgeDust.name = __from.name + " To The Edge (" + name + ")";
            _edgeDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule __main = _edgeDust.main;
            _edgeDustPull = __main.gravityModifierMultiplier;
            _edgeDustPuffAsMade = Middle(__main.startSize);
            _edgeDustSpeedAsMade = Most(__main.startSpeed);
            _edgeDustDrag = _edgeDust.limitVelocityOverLifetime.dragMultiplier;
            __main.loop = true;
            __main.playOnAwake = false;
            __main.maxParticles = Mathf.Max(__main.maxParticles, 2 * EdgeDustMostPuffs);

            ParticleSystem.EmissionModule __emission = _edgeDust.emission;
            __emission.enabled = false;
        }

        /// <summary>
        /// The dust starting out from <paramref name="__at"/> with the shockwave, to <paramref name="__radius"/>, its puffs
        /// grown <paramref name="__scale"/> times: grown as the slam is, pull and drag with it.
        /// </summary>
        private void StartSpread(Vector3 __at, float __radius, float __scale)
        {
            if (__scale <= 0f) return;

            Transform __dust = _edgeDust.transform;
            float __parent = __dust.parent != null ? Mathf.Abs(__dust.parent.lossyScale.x) : 1f;
            __dust.SetPositionAndRotation(__at, Quaternion.identity);
            __dust.localScale = Vector3.one * (__scale / Mathf.Max(0.0001f, __parent));
            _edgeDustScale = __scale;

            ParticleSystem.MainModule __main = _edgeDust.main;
            __main.gravityModifierMultiplier = _edgeDustPull * __scale;
            ParticleSystem.LimitVelocityOverLifetimeModule __limit = _edgeDust.limitVelocityOverLifetime;
            if (__limit.enabled) __limit.dragMultiplier = __limit.multiplyDragByParticleVelocity ? _edgeDustDrag / __scale : _edgeDustDrag;
            if (!_edgeDust.isPlaying) _edgeDust.Play(false);

            _spreadFrom = __at;
            _spreadRadius = __radius;
            _spreadClock = 0f;
            _scatterOwed = 0f;
        }

        /// <summary>
        /// The spread <paramref name="__dt"/> on: a scatter of puffs over the ground the shockwave has just crossed, and once
        /// it reaches the Stomp Radius, the wall of them all the way round there.
        /// </summary>
        private void TickSpread(float __dt)
        {
            if (_edgeDust == null)
            {
                _spreadClock = -1f;
                return;
            }

            float __before = FrontAt(_spreadClock) * _spreadRadius;
            _spreadClock += __dt;
            float __front = FrontAt(_spreadClock) * _spreadRadius;
            float __puff = Mathf.Max(0.01f, _edgeDustPuffAsMade * _edgeDustScale);
            float __amount = Mathf.Max(0.01f, _edgeDustAmount);

            // On the way out: as many for every bit of ground crossed, wherever the ring is.
            float __gap = __puff * EdgeScatterGap / Mathf.Sqrt(__amount);
            _scatterOwed += Mathf.PI * (__front * __front - __before * __before) / (__gap * __gap);
            int __scatter = Mathf.Min((int)_scatterOwed, EdgeDustMostPuffs / 2);
            _scatterOwed -= (int)_scatterOwed;
            for (int __i = 0; __i < __scatter; __i++)
            {
                float __out = Mathf.Sqrt(Mathf.Lerp(__before * __before, __front * __front, Random.value));
                Puff(Random.value * 360f, __out, EdgeScatterOut, EdgeScatterUp);
            }

            if (_spreadClock < _spreadTime) return;

            // Where it stops: side by side all the way round, their outsides on the Stomp Radius, so the wall is its reach.
            int __wall = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * _spreadRadius / (__puff * EdgeWallGap) * __amount), 8, EdgeDustMostPuffs);
            float __step = 360f / __wall;
            for (int __i = 0; __i < __wall; __i++)
            {
                float __in = Mathf.Min(__puff * Random.Range(0.15f, 0.5f), 0.2f * _spreadRadius);
                Puff((__i + Random.Range(-0.4f, 0.4f)) * __step, _spreadRadius - __in, EdgeWallOut, EdgeWallUp);
            }

            _spreadClock = -1f;
        }

        /// <summary>
        /// How far out the shockwave's ring is <paramref name="__clock"/> seconds after the stomp, as a share of the Stomp
        /// Radius: it grows as its size over its life does. Without one, evenly.
        /// </summary>
        private float FrontAt(float __clock)
        {
            if (__clock >= _spreadTime) return 1f;

            float __u = Mathf.Clamp01(__clock / _spreadTime);
            if (_stompWave == null) return __u;

            ParticleSystem.SizeOverLifetimeModule __grow = _stompWave.sizeOverLifetime;
            if (!__grow.enabled) return 1f;

            float __end = __grow.size.Evaluate(1f);
            return __end > 0f ? Mathf.Clamp01(__grow.size.Evaluate(__u) / __end) : __u;
        }

        /// <summary>
        /// One puff <paramref name="__distance"/> out from the stomp, <paramref name="__angle"/> degrees round, on the
        /// ground there (none where there is no ground within the stomp's reach above and below, or only a robot or
        /// pogo), thrown out and up by those shares of its speed.
        /// </summary>
        private void Puff(float __angle, float __distance, float __out, float __up)
        {
            float __a = __angle * Mathf.Deg2Rad;
            Vector3 __away = new Vector3(Mathf.Sin(__a), 0f, Mathf.Cos(__a));
            Vector3 __spot = _spreadFrom + __away * __distance;
            float __above = 0.5f * _spreadRadius;
            if (!Physics.Raycast(__spot + Vector3.up * __above, Vector3.down, out RaycastHit __ground, __above + _spreadRadius,
                                 Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (__ground.rigidbody != null) return;

            float __puff = _edgeDustPuffAsMade * _edgeDustScale;
            float __speed = _edgeDustSpeedAsMade * _edgeDustScale * Random.Range(0.5f, 1f);
            ParticleSystem.EmitParams __params = new ParticleSystem.EmitParams
            {
                position = __ground.point + Vector3.up * (0.3f * __puff),
                velocity = (__away * __out + Vector3.up * __up) * __speed,
                applyShapeToPosition = false,
            };
            _edgeDust.Emit(__params, 1);
        }

        /// <summary>The middle of a start value, and the most it can be.</summary>
        private static float Middle(ParticleSystem.MinMaxCurve __value) => __value.mode switch
        {
            ParticleSystemCurveMode.Constant => __value.constant,
            ParticleSystemCurveMode.TwoConstants => 0.5f * (__value.constantMin + __value.constantMax),
            _ => __value.curveMultiplier,
        };

        private static float Most(ParticleSystem.MinMaxCurve __value) => __value.mode switch
        {
            ParticleSystemCurveMode.Constant => __value.constant,
            ParticleSystemCurveMode.TwoConstants => __value.constantMax,
            _ => __value.curveMultiplier,
        };

        /// <summary>
        /// The effects' pull down grown with the pogo's size: they are grown with its transform, which their pull is not, so
        /// sparks and debris thrown up by a pogo grown six times would fall a sixth as far for their size.
        /// </summary>
        private void GrowEffectsPull()
        {
            float __size = Mathf.Abs(transform.lossyScale.y);
            if (Mathf.Approximately(__size, 1f) || __size <= 0f) return;

            foreach (ParticleSystem __effect in new[] { _warning, _landing, _hurt, _death })
            {
                if (__effect == null) continue;

                foreach (ParticleSystem __system in __effect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.MainModule __main = __system.main;
                    __main.gravityModifierMultiplier *= __size;
                }
            }
        }

        #endregion

        #region [ ===== Inspector Helpers ===== ]

        private bool ThrowsEdgeDust => _stompSlam != null && !string.IsNullOrEmpty(_edgeDustFrom);

        private bool EdgeDustMissing => ThrowsEdgeDust && System.Array.TrueForAll(_stompSlam.GetComponentsInChildren<ParticleSystem>(true),
                                                                                    __s => __s.name != _edgeDustFrom);

        /// <summary>The slam's dusts to pick from, and none.</summary>
        private IEnumerable<ValueDropdownItem<string>> SlamDusts()
        {
            yield return new ValueDropdownItem<string>("None", "");
            if (_stompSlam == null) yield break;

            foreach (ParticleSystem __system in _stompSlam.GetComponentsInChildren<ParticleSystem>(true))
                yield return new ValueDropdownItem<string>(__system.name, __system.name);
        }

        #endregion
    }
}
