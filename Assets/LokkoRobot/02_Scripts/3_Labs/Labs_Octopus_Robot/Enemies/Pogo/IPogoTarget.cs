using UnityEngine;

namespace Octo.Robot.Pogo
{
    /// <summary>
    /// Someone a pogo (<see cref="OctoRobotPogo"/>) may go for: it jumps at them once they come within its reach, its
    /// stomp, landing near them, staggers them back, and coming down on them, on any part of their body as it is drawn, it
    /// destroys them and bounces off them. Their body as drawn is theirs to say (<see cref="ReachToward"/>,
    /// <see cref="TryGetTopUnder"/>), so the pogo lands clear of it and never comes down into it. The pogo knows
    /// its targets only through this, so any player character can be one: the robot the octopus drives
    /// (<see cref="OctoRobotPogoTarget"/>) today, and Lokko, the Coop Robot and the rest by an adapter of their own that
    /// registers with <see cref="PogoTargets"/>, with nothing in the pogo changed.
    /// </summary>
    public interface IPogoTarget
    {
        /// <summary>Where it stands: the point at its feet, on the ground.</summary>
        Vector3 Feet { get; }

        /// <summary>How far the core of its body reaches out from its middle, in metres: a stomp this near it and its Stomp Radius staggers it.</summary>
        float Radius { get; }

        /// <summary>How tall its body stands over its feet at its tallest, in metres: a pogo coming down on it lands on top of this.</summary>
        float Height { get; }

        /// <summary>
        /// How far its body, as it is drawn, reaches out from where it stands towards <paramref name="__point"/>, level, in
        /// metres, the way it faces now: a pogo going for it from there lands just beyond this, clear of it.
        /// </summary>
        float ReachToward(Vector3 __point);

        /// <summary>
        /// The top of its body, as it is drawn, in the world, under a round footprint <paramref name="__radius"/> metres
        /// across from its middle standing at <paramref name="__middle"/> (its height left out): how high the body a pogo
        /// that wide would come down on there stands. False, with nothing to come down on, where the footprint is clear of
        /// its body.
        /// </summary>
        bool TryGetTopUnder(Vector3 __middle, float __radius, out float __top);

        /// <summary>Whether a pogo may go for it right now: in play and able to be knocked about.</summary>
        bool CanBeTargeted { get; }

        /// <summary>A pogo's stomp has landed within its reach. True if it was knocked back by it.</summary>
        bool TakeStomp(in PogoStomp __stomp);

        /// <summary>
        /// A pogo has come down on top of it (see <see cref="PogoLanding"/>): it is destroyed, its usual death. True if so,
        /// and the pogo bounces off it. False, and nothing happens, if it cannot be.
        /// </summary>
        bool TakeLandedOn(in PogoLanding __landing);
    }

    /// <summary>A pogo coming down on top of someone (see <see cref="IPogoTarget.TakeLandedOn"/>).</summary>
    public readonly struct PogoLanding
    {
        /// <summary>Where the pogo's feet came down on them.</summary>
        public readonly Vector3 Point;

        /// <summary>The pogo.</summary>
        public readonly Component Source;

        public PogoLanding(Vector3 __point, Component __source)
        {
            Point = __point;
            Source = __source;
        }
    }

    /// <summary>What a pogo's stomp does to someone it lands near (see <see cref="IPogoTarget.TakeStomp"/>).</summary>
    public readonly struct PogoStomp
    {
        /// <summary>Where the pogo came down.</summary>
        public readonly Vector3 Point;

        /// <summary>Which way it pushes them: level, away from where it came down, of length 1.</summary>
        public readonly Vector3 Direction;

        /// <summary>How hard, against a punch they would take: 1 knocks them back as a punch does.</summary>
        public readonly float Strength;

        /// <summary>Whether it also counts as a hit taken, as a punch does; else it only staggers them back.</summary>
        public readonly bool CostsHit;

        /// <summary>The pogo that stomped.</summary>
        public readonly Component Source;

        public PogoStomp(Vector3 __point, Vector3 __direction, float __strength, bool __costsHit, Component __source)
        {
            Point = __point;
            Direction = __direction;
            Strength = __strength;
            CostsHit = __costsHit;
            Source = __source;
        }
    }
}
