using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// A character with a starting area of its own, where the NPC robots leave it alone while it is on its own feet: not
    /// noticed there, given up on there as in a zone they will not enter, and neither walked nor leapt in after. How far
    /// round the start that is, is the NPC robots' Safe Round Its Start (see OctoRobotConfig.startSafeRadius and
    /// OctoRobotNpcBrain.TryGetStartAreaAt).
    /// <para>
    /// For the octopus, which comes back at its start after dying: a robot standing by took it up again the moment it was
    /// back, and it never got away from its own starting place.
    /// </para>
    /// </summary>
    public interface IRobotSafeStart
    {
        #region [ ===== Members ===== ]

        /// <summary>Where the character began the level: the middle of its starting area.</summary>
        Vector3 StartPosition { get; }

        #endregion
    }
}
