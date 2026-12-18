using System.Collections.Generic;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// Every character in the scene that could pilot a robot. Seats look here for someone standing on them, and
    /// NPC robots look here for someone to chase, so neither has to go searching the scene or know what kind of
    /// character it will find.
    /// </summary>
    public static class RobotPilotRegistry
    {
        #region [ ===== Static State ===== ]

        private static readonly List<IRobotPilot> Registered = new List<IRobotPilot>();

        /// <summary>The pilots switched on in the scene right now.</summary>
        public static IReadOnlyList<IRobotPilot> Pilots => Registered;

        /// <summary>A static list outlives Play mode when domain reload is off, so it is emptied on load.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registered.Clear();
        }

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>Call from the pilot's OnEnable.</summary>
        public static void Register(IRobotPilot __pilot)
        {
            if (__pilot != null && !Registered.Contains(__pilot)) Registered.Add(__pilot);
        }

        /// <summary>Call from the pilot's OnDisable.</summary>
        public static void Unregister(IRobotPilot __pilot)
        {
            Registered.Remove(__pilot);
        }

        #endregion
    }
}
