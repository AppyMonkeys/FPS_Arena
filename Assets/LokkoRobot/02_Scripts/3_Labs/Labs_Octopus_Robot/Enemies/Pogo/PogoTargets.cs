using System.Collections.Generic;
using UnityEngine;

namespace Octo.Robot.Pogo
{
    /// <summary>
    /// Every <see cref="IPogoTarget"/> in play: each registers itself while it is switched on, so a pogo looking for
    /// someone to go for runs down this short list instead of searching the scene.
    /// </summary>
    public static class PogoTargets
    {
        private static readonly List<IPogoTarget> Registered = new List<IPogoTarget>();

        /// <summary>Everyone a pogo may go for that is switched on, whether or not they can be gone for right now.</summary>
        public static IReadOnlyList<IPogoTarget> All => Registered;

        public static void Register(IPogoTarget __target)
        {
            if (__target != null && !Registered.Contains(__target)) Registered.Add(__target);
        }

        public static void Unregister(IPogoTarget __target)
        {
            Registered.Remove(__target);
        }

        // The project plays without reloading its scripts between Play sessions, so a list kept on a static outlives one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearOnPlay()
        {
            Registered.Clear();
        }
    }
}
