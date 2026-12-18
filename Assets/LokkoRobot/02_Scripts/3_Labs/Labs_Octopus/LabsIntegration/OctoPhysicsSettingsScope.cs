using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Octo
{
    /// <summary>
    /// Runs the Octopus lab under the physics settings of the project it was built in, and puts Lokko's back
    /// when the scene goes away.
    /// <para>
    /// The scene came from a separate project whose layers 6 to 12 are Stair, Player, PP, ComplicatedGeometry,
    /// Rope, NPC Layer and Ground. Lokko uses all 32 layers for its own things, so the scene keeps its layer
    /// numbers (the Inspector shows Lokko's names for them) and this swaps in the Octopus collision matrix, in
    /// which nearly every layer collides with every other, for as long as the scene is loaded. Under Lokko's
    /// matrix, layer 7 (the octopus) ignores layers 2, 4, 6, 10, 11 and 12, so it would fall through the ground,
    /// never touch water, ropes or NPCs, and <c>KinematicCharacterMotor</c> reads the matrix in Awake to decide
    /// what it can stand on.
    /// </para>
    /// <para>
    /// It also runs physics at the Octopus project's fixed timestep, which its movement tuning assumes.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-32000)] // before any KinematicCharacterMotor.Awake reads the matrix
    public class OctoPhysicsSettingsScope : MonoBehaviour
    {
        /// <summary>
        /// m_LayerCollisionMatrix from the Octopus project's DynamicsManager: bit j of row i set means layers i
        /// and j collide.
        /// </summary>
        private static readonly uint[] OctopusLayerCollisionMatrix =
        {
            0xFFFFFFFDu, 0xFFFFFFFCu, 0xFFFFFFFFu, 0xFFFFFFFFu,
            0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFF7Fu,
            0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFF7FFu,
            0xFFFFEFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu,
            0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu,
            0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu,
            0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu,
            0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu
        };

        private const float OctopusFixedDeltaTime = 0.02f;

        // Lokko's settings, captured when the scope was applied. Null while nothing is applied.
        private static uint[] s_savedMatrix;
        private static float s_savedFixedDeltaTime;

        private void Awake() => Apply();

        private void OnDestroy() => Restore();

        private static void Apply()
        {
            if (s_savedMatrix != null) return;

            s_savedMatrix = CaptureMatrix();
            s_savedFixedDeltaTime = Time.fixedDeltaTime;

            SetMatrix(OctopusLayerCollisionMatrix);
            Time.fixedDeltaTime = OctopusFixedDeltaTime;
        }

        private static void Restore()
        {
            if (s_savedMatrix == null) return;

            SetMatrix(s_savedMatrix);
            Time.fixedDeltaTime = s_savedFixedDeltaTime;
            s_savedMatrix = null;
        }

        private static uint[] CaptureMatrix()
        {
            var rows = new uint[32];
            for (int i = 0; i < 32; i++)
                for (int j = 0; j < 32; j++)
                    if (!Physics.GetIgnoreLayerCollision(i, j))
                        rows[i] |= 1u << j;
            return rows;
        }

        private static void SetMatrix(uint[] rows)
        {
            for (int i = 0; i < 32; i++)
                for (int j = i; j < 32; j++)
                    Physics.IgnoreLayerCollision(i, j, (rows[i] & (1u << j)) == 0);
        }

#if UNITY_EDITOR
        // Physics.IgnoreLayerCollision writes into the project's physics settings, which outlive Play mode in the
        // Editor. OnDestroy normally restores Lokko's matrix on the way out; this covers the case where it never ran.
        [InitializeOnLoadMethod]
        private static void RestoreOnLeavingPlayMode()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) Restore();
            };
        }
#endif
    }
}
