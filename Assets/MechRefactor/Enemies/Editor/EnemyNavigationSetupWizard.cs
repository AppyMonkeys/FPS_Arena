using Pathfinding;
using Pathfinding.Serialization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arena.Refactor.Enemies.Editor
{
    /// <summary>
    /// Adds A* Pathfinding to the open scene (or reuses the one there) with a Layered Grid Graph, the graph type the
    /// enemies were built for: it handles floors above floors (bridges, building storeys, ramps). The graph is sized
    /// to the level's colliders on <see cref="_environmentLayers"/>, scanned now so it can be inspected, and set to
    /// scan again when play starts, so later level changes are picked up without re-baking.
    /// Running it again re-fits and rescans the same graph.
    /// </summary>
    public class EnemyNavigationSetupWizard : ScriptableWizard
    {
        private const string GraphName = "Enemy Layered Grid";

        [Header("Level")]
        [Tooltip("Colliders that form the level: walked on, and blocking. Their bounds size the graph.")]
        [SerializeField] private LayerMask _environmentLayers = (1 << 0) | (1 << 3) | (1 << 7);
        [Tooltip("Extra space around the level's bounds, in metres.")]
        [SerializeField] private float _margin = 5f;

        [Header("Grid")]
        [Tooltip("Size of one node in metres. Grows automatically if the level would need more nodes than the limit.")]
        [SerializeField] private float _nodeSize = 1f;
        [SerializeField] private int _maxNodesPerLayer = 250000;

        [Header("Agent (the enemy)")]
        [Tooltip("Width of the enemy in metres: nodes closer than half of this to a wall are unwalkable.")]
        [SerializeField] private float _agentDiameter = 0.8f;
        [Tooltip("Height of the enemy in metres (used for the obstacle check).")]
        [SerializeField] private float _agentHeight = 1.8f;
        [Tooltip("Free height needed above a floor for it to be walkable (e.g. under a bridge or a ceiling).")]
        [SerializeField] private float _characterHeight = 1.8f;
        [Tooltip("Highest step the enemy walks up, in metres.")]
        [SerializeField] private float _maxClimb = 0.6f;
        [Tooltip("Steepest walkable slope, in degrees (ramps).")]
        [SerializeField] private float _maxSlope = 45f;

        [MenuItem("Tools/Mech Refactor/Set Up Enemy Navigation (A*) In Open Scene")]
        private static void Open()
        {
            DisplayWizard<EnemyNavigationSetupWizard>("Enemy Navigation (A*)", "Set Up And Scan");
        }

        private void OnWizardUpdate()
        {
            helpString = "Adds an A* object with a Layered Grid Graph fitted to the open scene's level geometry, " +
                         "scans it, and leaves 'Scan On Startup' on. Save the scene afterwards.";
            isValid = _nodeSize > 0f && _agentDiameter > 0f && _agentHeight > 0f;
        }

        private void OnWizardCreate()
        {
            if (!TryGetLevelBounds(out Bounds __bounds))
            {
                Debug.LogError("Enemy navigation: no level colliders found on the chosen layers in the open scene.");
                return;
            }
            __bounds.Expand(new Vector3(_margin * 2f, 0f, _margin * 2f));

            AstarPath __astar = Object.FindFirstObjectByType<AstarPath>();
            if (__astar == null)
            {
                GameObject __go = new GameObject("A*");
                Undo.RegisterCreatedObjectUndo(__go, "Add A*");
                __astar = __go.AddComponent<AstarPath>();
            }
            Undo.RecordObject(__astar, "Set Up Enemy Navigation");
            AstarPath.FindAstarPath();
            // Outside Play mode A* only loads its list of graph types when its inspector is drawn; load it here.
            __astar.data.FindGraphTypes();
            if (__astar.data.graphs == null || __astar.data.graphs.Length == 0)
            {
                // Load graphs saved with the scene (if any) before looking for ours.
                __astar.data.DeserializeGraphs();
            }

            LayerGridGraph __graph = FindOrAddGraph(__astar);
            Configure(__graph, __bounds, out float __nodeSize, out int __width, out int __depth);

            __astar.scanOnStartup = true;
            __astar.data.cacheStartup = false;
            // Store the graph settings in the component, the same way the A* inspector does.
            __astar.data.SetData(__astar.data.SerializeGraphs(SerializeSettings.Settings));
            __astar.Scan(__graph);

            EditorUtility.SetDirty(__astar);
            EditorSceneManager.MarkSceneDirty(__astar.gameObject.scene);
            Selection.activeObject = __astar.gameObject;

            int __walkable = 0;
            __graph.GetNodes(n =>
            {
                if (n.Walkable) __walkable++;
                return true;
            });
            Debug.Log($"Enemy navigation: '{GraphName}' {__width} x {__depth} nodes of {__nodeSize:0.##} m over " +
                      $"{__bounds.size.x:0} x {__bounds.size.z:0} m, {__walkable} walkable nodes. Save the scene to keep it.",
                __astar);
        }

        private static LayerGridGraph FindOrAddGraph(AstarPath __astar)
        {
            if (__astar.data.graphs != null)
            {
                foreach (NavGraph __existing in __astar.data.graphs)
                {
                    if (__existing is LayerGridGraph __layered && __existing.name == GraphName)
                    {
                        return __layered;
                    }
                }
            }
            LayerGridGraph __graph = (LayerGridGraph)__astar.data.AddGraph(typeof(LayerGridGraph));
            __graph.name = GraphName;
            return __graph;
        }

        private void Configure(LayerGridGraph __graph, Bounds __bounds, out float __nodeSize, out int __width, out int __depth)
        {
            // Grow the node size if the level would need too many nodes per layer.
            float __area = __bounds.size.x * __bounds.size.z;
            __nodeSize = Mathf.Max(_nodeSize, Mathf.Sqrt(__area / Mathf.Max(1, _maxNodesPerLayer)));
            __width = Mathf.Max(1, Mathf.CeilToInt(__bounds.size.x / __nodeSize));
            __depth = Mathf.Max(1, Mathf.CeilToInt(__bounds.size.z / __nodeSize));

            __graph.center = new Vector3(__bounds.center.x, __bounds.min.y, __bounds.center.z);
            __graph.rotation = Vector3.zero;
            __graph.SetDimensions(__width, __depth, __nodeSize);
            __graph.neighbours = NumNeighbours.Eight;
            __graph.cutCorners = false;
            __graph.maxClimb = _maxClimb;
            __graph.maxSlope = _maxSlope;
            __graph.characterHeight = _characterHeight;
            __graph.erodeIterations = 0;

            if (__graph.collision == null)
            {
                __graph.collision = new GraphCollision();
            }
            GraphCollision __collision = __graph.collision;
            float __radius = _agentDiameter * 0.5f;
            __collision.collisionCheck = true;
            __collision.type = ColliderType.Capsule;
            __collision.diameter = _agentDiameter / __nodeSize; // A* measures the diameter in nodes
            // The capsule's lower sphere starts above the floor (plus a climbable step), so the floor itself and
            // small steps don't count as obstacles; it reaches up to the agent's height.
            __collision.collisionOffset = __radius + _maxClimb;
            __collision.height = Mathf.Max(0.01f, _agentHeight - __collision.collisionOffset - __radius);
            __collision.mask = _environmentLayers;
            __collision.heightCheck = true;
            __collision.heightMask = _environmentLayers;
            __collision.fromHeight = __bounds.size.y + 5f; // rays start above the tallest building
            __collision.thickRaycast = false;
            __collision.unwalkableWhenNoGround = true;
            __collision.use2D = false;
        }

        /// <summary>Bounds of the open scene's solid colliders on the environment layers (players and enemies excluded).</summary>
        private bool TryGetLevelBounds(out Bounds __bounds)
        {
            __bounds = default;
            bool __any = false;
            foreach (Collider __collider in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!__collider.enabled || __collider.isTrigger || __collider is CharacterController ||
                    (_environmentLayers.value & (1 << __collider.gameObject.layer)) == 0 ||
                    IsCharacter(__collider.transform))
                {
                    continue;
                }
                if (!__any)
                {
                    __bounds = __collider.bounds;
                    __any = true;
                }
                else
                {
                    __bounds.Encapsulate(__collider.bounds);
                }
            }
            return __any;
        }

        private static bool IsCharacter(Transform __t)
        {
            for (; __t != null; __t = __t.parent)
            {
                if (__t.CompareTag("Player") || __t.CompareTag("Enemy") || __t.GetComponent<Rigidbody>() != null)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
