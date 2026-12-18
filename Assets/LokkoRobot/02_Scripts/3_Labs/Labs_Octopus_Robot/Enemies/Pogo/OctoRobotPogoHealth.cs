using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Events;

namespace Octo.Robot.Pogo
{
    /// <summary>What a bare fist (no hammer) does to a pogo (see <see cref="OctoRobotPogoHealth"/>).</summary>
    public enum PogoFistEffect
    {
        /// <summary>Punches pass it by.</summary>
        Nothing,

        /// <summary>It is knocked back, unhurt.</summary>
        KnockBack,

        /// <summary>A punch counts as a hammer blow.</summary>
        SameAsHammer,
    }

    /// <summary>
    /// What hurts a pogo (<see cref="OctoRobotPogo"/>): the robots' blows, which reach it as they reach anything they
    /// can punch (<see cref="IRobotPunchable"/>), so nothing in the robots' code knows about pogos, and it knows nothing
    /// of theirs: a blow says what it is dealt with (<see cref="RobotPunchInfo.Blow"/>). One dealt with a weapon (the
    /// robot's hammer) costs it one of its Hammer Hits, and the last one kills it; any other knocks it back. A bare fist
    /// does what Fists Do says.
    /// <para>
    /// The ring of a robot's power slam (<see cref="OctoRobotHammerSlam.AnySlam"/>) reaches it as it reaches the robots,
    /// once a slam, and does what the layer of the ring it is in says (the hammer settings' Hits page), away from where the
    /// hammer came down: Layer 1 kills it at once, whatever Hammer Hits it has left, and throws it back; Layers 2 and 3
    /// knock it back, unhurt. How far is its Knocked Back times the layer's Push Back.
    /// </para>
    /// <para>
    /// A robot that dashes into it (<see cref="IRobotRammable"/>) knocks it back, unhurt, its Knocked Back times the Knock
    /// Back of that robot's dash.
    /// </para>
    /// </summary>
    [TypeInfoBox("What the robots' blows do to the pogo: the hammer kills it (Hammer Hits), fists do what Fists Do says. " +
                 "The power slam's ring does what the layer it is in says (hammer settings, Hits page): Layer 1 kills it " +
                 "and throws it back, Layers 2 and 3 knock it back. A robot dashing into it knocks it back, unhurt.")]
    [RequireComponent(typeof(OctoRobotPogo))]
    [DisallowMultipleComponent]
    public class OctoRobotPogoHealth : MonoBehaviour, IRobotPunchable, IRobotRammable
    {
        #region [ ===== Inspector Fields ===== ]

        [SerializeField]
        [TitleGroup("Hits", "What the robots' blows do to it")]
        [LabelText("Hammer Hits")]
        [Tooltip("How many hammer blows kill it: 2 dies to the second, 1 to the first. Every blow but the last knocks it " +
                 "back (Knocked Back), hurt; a blow as it comes down for a stomp, or before its stomp goes off (Stomp " +
                 "Delay), knocks it away before it stomps.")]
        [MinValue(1)] private int _hammerHits = 2;

        [SerializeField]
        [TitleGroup("Hits")]
        [LabelText("Fists Do")]
        [Tooltip("What a bare fist does to it. Nothing: punches pass it by. Knock Back: it is knocked back, unhurt. Same As " +
                 "Hammer: a punch counts as a hammer blow.")]
        private PogoFistEffect _fistsDo = PogoFistEffect.KnockBack;

        [SerializeField]
        [TitleGroup("Hits")]
        [LabelText("Knocked Back")]
        [SuffixLabel("m", true)]
        [Tooltip("How far a blow of a punch's strength that does not kill it knocks it back, along the blow: its weight. A " +
                 "stronger blow knocks it that many times as far: the hammer's (Hammer Knockback on the robot's settings, " +
                 "2: twice as far), a robot's dash into it (its settings' Knock Back, Dash), or a robot's made stronger by " +
                 "a power-up. With no ground there to come down on, it reels where it stands instead.")]
        [MinValue(0)] private float _knockBackDistance = 60f;

        [SerializeField]
        [TitleGroup("Killed")]
        [Tooltip("Invoked as it is killed, before its death plays out.")]
        private UnityEvent _onKilled = new UnityEvent();

        #endregion

        #region [ ===== Private State ===== ]

        private OctoRobotPogo _pogo;
        private int _hitsLeft;

        /// <summary>The power slams whose rings are still spreading and have not reached it yet.</summary>
        private readonly List<RobotHammerSlam> _slams = new List<RobotHammerSlam>();

        #endregion

        #region [ ===== Events ===== ]

        /// <summary>Raised as it is killed, before its death plays out.</summary>
        public event Action<OctoRobotPogoHealth> Killed;

        #endregion

        #region [ ===== Properties ===== ]

        /// <summary>How many hammer blows it has still to take.</summary>
        [ShowInInspector, ReadOnly, HideInEditorMode]
        [BoxGroup("Live (Play mode)", order: 100)]
        [LabelText("Hammer Hits Left")]
        public int HitsLeft => _hitsLeft;

        public bool IsDead => _hitsLeft <= 0;

        #endregion

        #region [ ===== Unity Lifecycle ===== ]

        private void Awake()
        {
            _pogo = GetComponent<OctoRobotPogo>();
            _hitsLeft = Mathf.Max(1, _hammerHits);
        }

        private void OnEnable()
        {
            OctoRobotHammerSlam.AnySlam += HandleSlam;
        }

        private void OnDisable()
        {
            OctoRobotHammerSlam.AnySlam -= HandleSlam;
            _slams.Clear();
        }

        private void Update()
        {
            if (_slams.Count > 0) HearRings(Time.time);
        }

        #endregion

        #region [ ===== IRobotPunchable ===== ]

        public bool ReceiveRobotPunch(in RobotPunchInfo __info)
        {
            if (!isActiveAndEnabled || IsDead || _pogo == null || _pogo.IsDead) return false;

            PogoFistEffect __effect = __info.Blow == RobotBlowKind.Weapon ? PogoFistEffect.SameAsHammer : _fistsDo;

            if (__effect == PogoFistEffect.Nothing) return false;
            if (__effect == PogoFistEffect.KnockBack) return _pogo.KnockBack(__info.Direction, KnockBackFor(__info));

            _hitsLeft--;
            if (_hitsLeft > 0) return _pogo.KnockBack(__info.Direction, KnockBackFor(__info));

            Kill(Vector3.zero, 0f);
            return true;
        }

        #endregion

        #region [ ===== IRobotRammable ===== ]

        /// <summary>
        /// Run into by a robot's dash: knocked back along it, unhurt, whatever Fists Do says, as far as a blow that strong
        /// knocks it (its Knocked Back, times the Knock Back of that robot's dash).
        /// </summary>
        public bool ReceiveRobotRam(in RobotPunchInfo __info)
        {
            if (!isActiveAndEnabled || IsDead || _pogo == null || _pogo.IsDead) return false;

            return _pogo.KnockBack(__info.Direction, KnockBackFor(__info));
        }

        #endregion

        #region [ ===== Event Handlers ===== ]

        private void HandleSlam(RobotHammerSlam __slam)
        {
            if (__slam.Settings == null || !__slam.Settings.ringHitsRobots || IsDead) return;

            _slams.Add(__slam);
        }

        #endregion

        #region [ ===== Private Methods ===== ]

        /// <summary>
        /// Every power slam whose ring is still spreading: the first to reach it (the nearest edge of its body, along the
        /// ground, within the ring; its feet within the hammer settings' Feet Up Or Down of where the hammer came down) does
        /// what the layer of the ring it is in says. Rings that have spread all the way are let go.
        /// </summary>
        private void HearRings(float __now)
        {
            for (int __i = _slams.Count - 1; __i >= 0; __i--)
            {
                RobotHammerSlam __slam = _slams[__i];
                if (IsDead || _pogo == null || _pogo.IsDead || __slam.HasSpread(__now))
                {
                    _slams.RemoveAt(__i);
                    continue;
                }

                Vector3 __feet = transform.position;
                if (Mathf.Abs(__feet.y - __slam.Point.y) > __slam.Settings.ringHitsUpDown * __slam.Size) continue;

                Vector3 __away = __feet - __slam.Point;
                __away.y = 0f;
                float __edge = Mathf.Max(0f, __away.magnitude - _pogo.BodyRadius);
                if (__edge > __slam.RadiusAt(__now)) continue;

                _slams.RemoveAt(__i);
                TakeSlam(__slam.LayerAt(__edge), __slam, __away);
            }
        }

        /// <summary>
        /// A power slam's ring has reached it, in <paramref name="__layer"/>: Layer 1 kills it, thrown back along
        /// <paramref name="__away"/>; Layers 2 and 3 knock it back that way, unhurt. As far as its Knocked Back times the
        /// layer's Push Back. Beyond Layer 3, nothing.
        /// </summary>
        private void TakeSlam(RobotSlamLayer __layer, in RobotHammerSlam __slam, Vector3 __away)
        {
            if (__layer == RobotSlamLayer.None) return;

            float __distance = _knockBackDistance * __slam.PushIn(__layer);
            if (__layer == RobotSlamLayer.Inner) Kill(__away, __distance);
            else _pogo.KnockBack(__away, __distance);
        }

        /// <summary>Killed, its death thrown <paramref name="__distance"/> metres along <paramref name="__away"/> (none at 0).</summary>
        private void Kill(Vector3 __away, float __distance)
        {
            _hitsLeft = 0;
            _pogo.Die(__away, __distance);
            Killed?.Invoke(this);
            _onKilled?.Invoke();
        }

        /// <summary>
        /// How far <paramref name="__info"/> knocks it back: its Knocked Back, times how much harder than a punch the blow
        /// shoves (<see cref="RobotPunchInfo.KnockbackScale"/>). The robot that strikes decides how hard: its hammer, or a
        /// power-up some day, makes every blow of its shove harder, and this needs no change for it.
        /// </summary>
        private float KnockBackFor(in RobotPunchInfo __info)
        {
            return _knockBackDistance * Mathf.Max(0f, __info.KnockbackScale);
        }

        #endregion
    }
}
