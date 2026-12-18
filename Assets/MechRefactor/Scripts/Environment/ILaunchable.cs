using UnityEngine;

namespace Arena.Refactor
{
    /// <summary>
    /// Anything a <see cref="JumpPad"/> can throw into the air: the player's character controller, enemies, ...
    /// The pad finds it on (or above) the collider that touched its trigger.
    /// </summary>
    public interface ILaunchable
    {
        /// <summary>
        /// Throws the character along <paramref name="velocity"/>. With <paramref name="resetVelocity"/> its own
        /// velocity is discarded first, so every launch follows the same path; otherwise the launch is added to it.
        /// </summary>
        void Launch(Vector3 velocity, bool resetVelocity);
    }
}
