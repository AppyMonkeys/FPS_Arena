using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Arena.Refactor.Blockout.EditorTools
{
    /// <summary>
    /// Builds Assets/MechRefactor/Blockout/Prefabs/SampleArena.prefab: a playable 500 × 500 m arena made only of
    /// blockout kit prefabs (nested, so re-running the kit builder updates it).
    ///
    /// Layout (2-fold rotationally symmetric around the centre for fair spawns):
    ///   - Layered ground: one 500 m ground square, one 380 m road sheet under the city, a 100 m sidewalk block on
    ///     each city block. The road left showing is a ring road plus two streets each way; the centre is a plaza.
    ///   - 60 m outskirts band all round: open ground with mech hills (blocks, ramps, stepped towers, stilt decks).
    ///   - Corner blocks: a 5- or 6-floor tower beside 3-floor and 2-floor buildings, or a stepped mech tower.
    ///     Edge blocks: a stilt deck over bridged small buildings (N/S), and a 3-floor building, a 4-floor tower
    ///     and bridged small buildings (W/E).
    ///   - Rooftop bridges between equal-height roofs, plus containers, cover and pillars on the streets.
    /// Only half the map is authored; every placement is mirrored by a 180° rotation about the centre.
    /// </summary>
    public static partial class BlockoutKitBuilder
    {
        private const string ArenaPath = PrefabRoot + "/SampleArena.prefab";
        // 500 × 500 m. City: ring road 170..190 from the centre, inner streets 50..70, 100 m blocks between them.
        private const float ArenaHalf = 250f;
        private const float CityHalf = 190f;
        private const float BlockSize = 100f;
        private static readonly float[] BlockCenters = { -120f, 0f, 120f };

        private struct Placement
        {
            public string Group;
            public string Path;
            public Vector3 Position;
            public float Yaw;
        }

        [MenuItem("Tools/Mech Refactor/Build Sample Arena Prefab")]
        public static void BuildSampleArena()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(KitPath("Ground", $"Ground_Square_{ArenaHalf * 2f:0}m")) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(KitPath("Sidewalks", $"Sidewalk_{BlockSize:0}x{BlockSize:0}m")) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(KitPath("Buildings", "Building_Tower_6F")) == null)
            {
                BuildKitPrefabs();
            }

            var placements = new List<Placement>();
            AddGround(placements);

            var half = new List<Placement>();
            AddLayout(half);
            AddBoundary(half);
            AddSpawnMarkers(half);

            foreach (Placement p in half)
            {
                placements.Add(p);
                placements.Add(Mirror(p));
            }

            // Centre piece, placed once (it sits on the symmetry point).
            placements.Add(At("Plaza", "Props", "Platform_8x8_4m", 0f, 0f));

            var root = new GameObject("SampleArena");
            try
            {
                var groups = new Dictionary<string, Transform>();
                int missing = 0;
                foreach (Placement p in placements)
                {
                    if (!groups.TryGetValue(p.Group, out Transform parent))
                    {
                        parent = new GameObject(p.Group).transform;
                        parent.SetParent(root.transform, false);
                        groups[p.Group] = parent;
                    }

                    if (p.Path == null)
                    {
                        var marker = new GameObject("SpawnPoint");
                        marker.transform.SetParent(parent, false);
                        marker.transform.SetPositionAndRotation(p.Position, Quaternion.Euler(0f, p.Yaw, 0f));
                        continue;
                    }

                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.Path);
                    if (prefab == null)
                    {
                        missing++;
                        Debug.LogWarning("Sample arena: missing kit prefab " + p.Path);
                        continue;
                    }

                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    instance.transform.SetPositionAndRotation(p.Position, Quaternion.Euler(0f, p.Yaw, 0f));
                }

                PrefabUtility.SaveAsPrefabAsset(root, ArenaPath, out bool success);
                Debug.Log(success
                    ? $"Sample arena: saved {ArenaPath} ({placements.Count - missing} placements)."
                    : "Sample arena: failed to save " + ArenaPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        #region Ground

        // Layered ground (see BlockoutKitBuilder.BuildLayeredGround): one ground square under everything, one road
        // sheet under the city, and a 100 m sidewalk block on each of the eight city blocks. The road left between
        // the sidewalks forms the streets; the uncovered centre block is the paved plaza.
        private static void AddGround(List<Placement> placements)
        {
            placements.Add(At("Ground", "Ground", $"Ground_Square_{ArenaHalf * 2f:0}m", 0f, 0f));
            placements.Add(At("Ground", "Roads", $"Road_Sheet_{CityHalf * 2f:0}m", 0f, 0f));
            foreach (float bx in BlockCenters)
            {
                foreach (float bz in BlockCenters)
                {
                    if (bx != 0f || bz != 0f)
                    {
                        placements.Add(At("Ground", "Sidewalks", $"Sidewalk_{BlockSize:0}x{BlockSize:0}m", bx, bz));
                    }
                }
            }
        }

        #endregion

        #region Half-map content (mirrored)

        // 500 × 500 m. Outskirts: 60 m band (190..250). Streets (x and z): -190..-170, -70..-50, 50..70, 170..190.
        // City blocks (100 m, on sidewalks): -170..-70 | -50..50 | 70..170; the centre block is the plaza.
        // Roof heights: Small 7.8, Medium 15.3, Large 22.8, Towers 30.3 / 37.8 / 45.3 (towers and Large carry
        // grapple water tanks). Bridges join roofs of equal height, their ends flush with the facing walls.
        // Generated from a layout script that checks overlaps, street clearance, ramp and bridge alignment.
        private static void AddLayout(List<Placement> p)
        {
            p.Add(At("Buildings", "Buildings", "Building_Large_3F", -140f, -92.5f));
            p.Add(At("Buildings", "Buildings", "Building_Medium_2F_InternalRamp", -148.75f, -150f));
            p.Add(At("Buildings", "Buildings", "Building_Medium_2F_ExternalRamp", -111.25f, -150f));
            p.Add(At("Buildings", "Buildings", "Building_Tower_5F", -87.5f, -87.5f));
            p.Add(At("Mech", "MechBlocks", "MechBlock_16x12x16", -80f, -125f));
            p.Add(At("Props", "Props", "Container_12m", -140f, -122f));
            p.Add(At("Buildings", "Buildings", "Building_Large_3F", -140f, -25f, 90f));
            p.Add(At("Buildings", "Buildings", "Building_Small_1F", -95f, -30f, 90f));
            p.Add(At("Buildings", "Buildings", "Building_Small_1F", -95f, 12.5f, 90f));
            p.Add(At("Buildings", "Buildings", "Building_Tower_4F", -140f, 30f));
            p.Add(At("Mech", "MechBlocks", "MechBlock_8x4x8", -162f, 10f));
            p.Add(At("Mech", "MechBlocks", "MechBlock_8x8x8", -162f, -2f));
            p.Add(At("Mech", "MechBlocks", "MechPlatform_Stilts_36x24", 0f, -110f));
            p.Add(At("Buildings", "Buildings", "Building_Small_1F", -21.25f, -155f));
            p.Add(At("Buildings", "Buildings", "Building_Small_1F", 21.25f, -155f));
            p.Add(At("Props", "Props", "Crate_Stack", -35f, -80f));
            p.Add(At("Props", "Props", "Cover_Low_4m", 35f, -80f));
            p.Add(At("Mech", "MechBlocks", "MechTower_Stepped_28x36", 150f, -150f));
            p.Add(At("Mech", "Ramps", "Ramp_Mech_12m", 150f, -124f, 180f));
            p.Add(At("Buildings", "Buildings", "Building_Tower_6F", 95f, -145f));
            p.Add(At("Buildings", "Buildings", "Building_Medium_2F_InternalRamp", 100f, -95f));
            p.Add(At("Buildings", "Buildings", "Building_Medium_2F_ExternalRamp", 150f, -90f));
            p.Add(At("Props", "Props", "Cover_High_4m", 125f, -130f, 90f));
            p.Add(At("Plaza", "Props", "Cover_High_4m", 0f, -20f));
            p.Add(At("Plaza", "Props", "Cover_High_4m", -20f, 0f, 90f));
            p.Add(At("Plaza", "Props", "Crate_Stack", -15f, -15f));
            p.Add(At("Plaza", "Props", "Crate_Stack", 15f, -15f, 90f));
            p.Add(At("Plaza", "MechBlocks", "MechBlock_8x4x8", 30f, -30f));
            p.Add(At("Plaza", "MechBlocks", "MechBlock_16x8x16", -35f, -35f));
            p.Add(At("Props", "Props", "Container_12m", -110f, -180f));
            p.Add(At("Props", "Props", "Container_12m", 100f, -178f));
            p.Add(At("Props", "Props", "Cover_Low_4m", 0f, -180f));
            p.Add(At("Props", "Props", "Crate_2m", -180f, -100f));
            p.Add(At("Props", "Props", "Container_12m", -60f, -110f, 90f));
            p.Add(At("Props", "Props", "Cover_Low_4m", 60f, -110f, 90f));
            p.Add(At("Props", "Props", "Pillar_8m", -60f, -60f));
            p.Add(At("Props", "Props", "Pillar_8m", 60f, -60f));
            p.Add(At("Props", "Props", "Cover_Low_4m", -120f, -60f));
            p.Add(At("Props", "Props", "Crate_2m", -180f, 50f));
            p.Add(At("Outskirts", "MechBlocks", "MechPlatform_Stilts_36x24", -220f, -220f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_16x12x16", -160f, -220f));
            p.Add(At("Outskirts", "Ramps", "Ramp_Mech_12m", -140f, -220f, -90f));
            p.Add(At("Outskirts", "MechBlocks", "MechTower_Stepped_28x36", 0f, -220f));
            p.Add(At("Outskirts", "Ramps", "Ramp_Mech_12m", 26f, -220f, -90f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_16x8x16", 90f, -220f));
            p.Add(At("Outskirts", "Ramps", "Ramp_Mech_8m", 74f, -220f, 90f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_8x4x8", 130f, -218f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_8x8x8", 148f, -218f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_16x12x16", 175f, -218f));
            p.Add(At("Outskirts", "Props", "Container_12m", -60f, -205f));
            p.Add(At("Outskirts", "Props", "Crate_Stack", -45f, -235f));
            p.Add(At("Outskirts", "MechBlocks", "MechTower_Stepped_28x36", -220f, -100f, 180f));
            p.Add(At("Outskirts", "Ramps", "Ramp_Mech_12m", -220f, -126f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_16x8x16", -220f, 0f));
            p.Add(At("Outskirts", "Ramps", "Ramp_Mech_8m", -220f, 16f, 180f));
            p.Add(At("Outskirts", "MechBlocks", "MechBlock_16x12x16", -220f, 100f));
            p.Add(At("Outskirts", "Ramps", "Ramp_Mech_12m", -220f, 120f, 180f));
            p.Add(At("Outskirts", "Props", "Platform_8x8_4m", -218f, 50f));
            p.Add(At("Outskirts", "Props", "Container_12m", -205f, 150f, 90f));
            p.Add(At("Outskirts", "Props", "Crate_Stack", -235f, 160f));
            p.Add(Place("Bridges", "Props", "Bridge_30m", new Vector3(-140f, 22.8f, -62.5f), 0f));
            p.Add(Place("Bridges", "Props", "Bridge_7.5m", new Vector3(-126.25f, 15.3f, -150f), 90f));
            p.Add(Place("Bridges", "Props", "Bridge_20m", new Vector3(-95f, 7.8f, -8.75f), 0f));
            p.Add(Place("Bridges", "Props", "Bridge_20m", new Vector3(0f, 7.8f, -155f), 90f));
            p.Add(Place("Bridges", "Props", "Bridge_20m", new Vector3(128.75f, 15.3f, -95f), 90f));
        }

        private static void AddBoundary(List<Placement> p)
        {
            // South and west walls (the mirror adds north and east). 2 m thick, just outside the ground square.
            string wall = $"Wall_Boundary_{TileSize:0}m";
            float edge = ArenaHalf + 1f;
            for (float along = -ArenaHalf + TileSize / 2f; along < ArenaHalf; along += TileSize)
            {
                p.Add(Place("Boundary", "Props", wall, new Vector3(along, 0f, -edge), 0f));
                p.Add(Place("Boundary", "Props", wall, new Vector3(-edge, 0f, along), 90f));
            }
        }

        private static void AddSpawnMarkers(List<Placement> p)
        {
            // Empty transforms facing the centre; not wired to any spawn system.
            foreach (Vector3 position in new[]
                     {
                         new Vector3(-220f, 0.5f, -160f), new Vector3(0f, 0.5f, -185f), new Vector3(110f, 0.5f, -185f), new Vector3(-120f, 0.5f, -55f)
                     })
            {
                float yaw = Mathf.Atan2(-position.x, -position.z) * Mathf.Rad2Deg;
                p.Add(new Placement { Group = "SpawnPoints", Path = null, Position = position, Yaw = yaw });
            }
        }

        #endregion

        #region Helpers

        private static string KitPath(string category, string name) => $"{PrefabRoot}/{category}/{name}.prefab";

        private static Placement At(string group, string category, string name, float x, float z, float yaw = 0f) =>
            Place(group, category, name, new Vector3(x, 0f, z), yaw);

        private static Placement Place(string group, string category, string name, Vector3 position, float yaw) =>
            new Placement { Group = group, Path = KitPath(category, name), Position = position, Yaw = yaw };

        private static Placement Mirror(Placement p)
        {
            p.Position = new Vector3(-p.Position.x, p.Position.y, -p.Position.z);
            p.Yaw += 180f;
            return p;
        }

        #endregion
    }
}
