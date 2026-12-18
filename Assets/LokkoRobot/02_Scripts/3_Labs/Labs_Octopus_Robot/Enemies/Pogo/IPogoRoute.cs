using System.Collections.Generic;
using UnityEngine;

namespace Octo.Robot.Pogo
{
    /// <summary>
    /// The way a pogo (<see cref="OctoRobotPogo"/>) gets about when it is not to go straight at whoever it goes for: what
    /// sets it off, how long it keeps after them, and where each of its hops comes down on the way to them (or home). A
    /// component on the pogo that has this (today <see cref="OctoRobotPogoPathChase"/>, along a <see cref="PogoPath"/>) is
    /// asked in place of the pogo's own Detection Range, Forget Beyond and straight-line landing, for as long as it is
    /// <see cref="IsActive"/>. Without one, or with it switched off, the pogo does as it always has.
    /// </summary>
    public interface IPogoRoute
    {
        /// <summary>Whether the pogo goes by this now: switched on and with somewhere to go.</summary>
        bool IsActive { get; }

        /// <summary>
        /// Whom the pogo goes for now, looking about from <paramref name="__from"/>, its feet; null for no one.
        /// <paramref name="__detectionRange"/> is the pogo's own, for a route that uses it.
        /// </summary>
        IPogoTarget FindTarget(Vector3 __from, float __detectionRange);

        /// <summary>
        /// Whether the pogo, at <paramref name="__from"/>, keeps going for <paramref name="__target"/>.
        /// <paramref name="__forgetRange"/> is the pogo's own (its Detection Range times its Forget Beyond), for a route
        /// that uses it.
        /// </summary>
        bool KeepsGoingFor(IPogoTarget __target, Vector3 __from, float __forgetRange);

        /// <summary>
        /// Where the pogo's next hop from <paramref name="__from"/> may come down, on its way to <paramref name="__goal"/>:
        /// the places to try, the best first, into <paramref name="__spots"/> (cleared first). It stops
        /// <paramref name="__shortBy"/> metres short of the goal, hops no further than <paramref name="__longestJump"/>
        /// across the ground, and its body reaches <paramref name="__bodyRadius"/> out from its middle.
        /// </summary>
        /// <returns>True if the hop gets there (the last one), false if it is one on the way.</returns>
        bool GetHopSpots(Vector3 __from, Vector3 __goal, float __shortBy, float __longestJump, float __bodyRadius, List<PogoHopSpot> __spots);

        /// <summary>How long it rests after a hop on the way, in seconds: picked afresh each time it is asked.</summary>
        float RestOnTheWay { get; }
    }

    /// <summary>A place a pogo's hop may come down (see <see cref="IPogoRoute.GetHopSpots"/>): the ground under it, looked for between two heights.</summary>
    public readonly struct PogoHopSpot
    {
        /// <summary>Where, across the ground; its height is where the ground is looked for about.</summary>
        public readonly Vector3 Point;

        /// <summary>The ground there is looked for from this height down to <see cref="Bottom"/>, in the world.</summary>
        public readonly float Top;
        public readonly float Bottom;

        public PogoHopSpot(Vector3 __point, float __top, float __bottom)
        {
            Point = __point;
            Top = __top;
            Bottom = __bottom;
        }
    }
}
