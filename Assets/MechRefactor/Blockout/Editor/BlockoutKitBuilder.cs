using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using Object = UnityEngine.Object;

namespace Arena.Refactor.Blockout.EditorTools
{
    /// <summary>
    /// Generates a modular ProBuilder blockout kit (roads, ramps, enterable buildings, mech blocks, cover props) as
    /// prefabs under Assets/MechRefactor/Blockout/Prefabs, plus a showcase scene with every piece laid out.
    ///
    /// Grid: everything is sized in multiples of 4 m and pivots at the bottom centre of its footprint, so pieces snap
    /// together with a 4 m (or 2 m) grid snap and 90° rotations. Floors are 4 m apart; each floor's walkable top sits
    /// 0.3 m above the multiple of 4 (slab thickness).
    ///
    /// Scale reference: the player capsule is 2 m tall; the mech is 10 m tall with a 3 m radius, jumps ~10 m and can
    /// jetpack to ~20 m. Doors (2.4 × 3 m) are player-only; streets (10 m) and mech ramps (12 m) fit the mech.
    ///
    /// Re-running overwrites the generated prefabs (scene instances update, edits made inside the prefabs are lost).
    /// Materials are only created if missing, so colour tweaks survive a rebuild.
    /// </summary>
    public static partial class BlockoutKitBuilder
    {
        private const string Root = "Assets/MechRefactor/Blockout";
        private const string PrefabRoot = Root + "/Prefabs";
        private const string MaterialRoot = Root + "/Materials";
        private const string ScenePath = Root + "/Scenes/BlockoutKit_Showcase.unity";

        // Buildings (metres). The building specs below are written at the previous size and multiplied by
        // BuildingScale: footprints, wall positions, openings and indoor ramps all scale with it.
        private const float BuildingScale = 1.25f;
        private const float FloorHeight = 7.5f;          // 7.2 m clear between slabs
        private const float SlabThickness = 0.3f;
        private const float WallThickness = 0.3f;
        private const float DoorWidth = 3.75f;
        private const float DoorHeight = 4.4f;
        // Windows are easy to vault through: 1 m sill, 4.4 m tall opening, 1.8 m of wall left above.
        private const float WindowWidth = 4.5f;
        private const float WindowSill = 1f;
        private const float WindowHeight = 4.4f;

        // Indoor ramps: one floor (7.5 m) of rise over 12.5 m (~31°), 3.75 m wide. Each has >= 1.9 m free in
        // front of its low end and >= 2.5 m of floor beyond its high end, so neither end runs into a wall.

        // Roads (scaled with the buildings: 20 m tiles, 12.5 m road, 3.75 m sidewalks)
        private const float TileSize = 20f;
        private const float RoadHalfWidth = 6.25f;
        private const float SidewalkHeight = 0.2f;
        private const float GroundDepth = 0.5f;

        private enum Mat { Ground, Road, Sidewalk, Wall, Floor, Ramp, Cover, Mech }

        private static readonly Dictionary<Mat, Color> MaterialColors = new Dictionary<Mat, Color>
        {
            { Mat.Ground, new Color(0.45f, 0.48f, 0.44f) },
            { Mat.Road, new Color(0.30f, 0.30f, 0.33f) },
            { Mat.Sidewalk, new Color(0.62f, 0.62f, 0.60f) },
            { Mat.Wall, new Color(0.85f, 0.83f, 0.78f) },
            { Mat.Floor, new Color(0.66f, 0.58f, 0.50f) },
            { Mat.Ramp, new Color(0.95f, 0.60f, 0.20f) },
            { Mat.Cover, new Color(0.35f, 0.62f, 0.60f) },
            { Mat.Mech, new Color(0.38f, 0.50f, 0.80f) },
        };

        private static Dictionary<Mat, Material> s_Materials;
        private static int s_WallLayer;
        private static int s_GroundLayer;
        private static readonly List<(string category, string path, Bounds bounds)> s_Built = new List<(string, string, Bounds)>();

        [MenuItem("Tools/Mech Refactor/Build Blockout Kit")]
        public static void BuildAll()
        {
            BuildKitPrefabs();
            //BuildShowcaseScene();
        }

        private static void BuildKitPrefabs()
        {
            s_Built.Clear();
            s_WallLayer = LayerOrDefault("Wall");
            s_GroundLayer = LayerOrDefault("Ground");
            s_Materials = CreateMaterials();

            BuildGroundAndRoads();
            BuildRamps();
            BuildBuildings();
            BuildMechBlocks();
            BuildProps();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Blockout kit: built {s_Built.Count} prefabs in {PrefabRoot}\n" + string.Join("\n", s_Built.Select(b => b.path)));
        }

        #region Ground & roads

        private static void BuildGroundAndRoads()
        {
            foreach (int size in new[] { (int)TileSize, (int)TileSize * 4 })
            {
                var ground = new Piece($"Ground_Tile_{size}m");
                ground.Group("Ground", Mat.Ground, s_GroundLayer).Box(new Vector3(-size / 2f, -GroundDepth, -size / 2f), new Vector3(size / 2f, 0f, size / 2f));
                Save(ground, "Ground");
            }

            BuildLayeredGround();

            // Square tiles: road in the middle, raised sidewalks either side. Arms connect to the neighbouring tile.
            RoadTile("Road_Straight", north: true, east: false, south: true, west: false);
            RoadTile("Road_Corner", north: false, east: true, south: true, west: false);
            RoadTile("Road_TJunction", north: false, east: true, south: true, west: true);
            RoadTile("Road_Crossroads", north: true, east: true, south: true, west: true);
            RoadTile("Road_DeadEnd", north: false, east: false, south: true, west: false);
            RoadTile("Road_Plaza", true, true, true, true, allRoad: true);
            RoadTile("Sidewalk_Tile", false, false, false, false, allSidewalk: true);
        }

        /// <summary>
        /// Layered ground, for laying out a map quickly instead of tiling it:
        ///   1. Ground_Square_*: one big slab (top at y = 0) under the whole map.
        ///   2. Road_Sheet_*: thin asphalt sheets on top (top at y = 0.05) wherever streets may go.
        ///   3. Sidewalk_*: raised blocks (top at y = 0.25) dropped onto the road; whatever road is left uncovered
        ///      becomes the streets. Put buildings on the sidewalks at y = 0.
        /// All pivots are at the centre of the footprint at y = 0 and sizes are multiples of 10 m, so a 10 m grid snap
        /// lines everything up.
        /// </summary>
        private static void BuildLayeredGround()
        {
            foreach (int size in new[] { 120, 240, 500, 1000 })
            {
                var ground = new Piece($"Ground_Square_{size}m");
                ground.Group("Ground", Mat.Ground, s_GroundLayer).Box(new Vector3(-size / 2f, -GroundDepth, -size / 2f), new Vector3(size / 2f, 0f, size / 2f));
                Save(ground, "Ground");
            }

            foreach (int size in new[] { 40, 80, 160, 240, 320, 380, 480 })
            {
                var road = new Piece($"Road_Sheet_{size}m");
                road.Group("Road", Mat.Road, s_GroundLayer).Box(new Vector3(-size / 2f, -0.05f, -size / 2f), new Vector3(size / 2f, 0.05f, size / 2f));
                Save(road, "Roads");
            }
            foreach ((int width, int length) in new[] { (20, 80), (20, 160), (20, 320) })
            {
                var strip = new Piece($"Road_Strip_{width}x{length}m");
                strip.Group("Road", Mat.Road, s_GroundLayer).Box(new Vector3(-width / 2f, -0.05f, -length / 2f), new Vector3(width / 2f, 0.05f, length / 2f));
                Save(strip, "Roads");
            }

            foreach ((int width, int depth) in new[]
                     {
                         (10, 10), (10, 20), (10, 40), (10, 80), (20, 20), (20, 40), (40, 40), (40, 80),
                         (60, 60), (80, 80), (80, 120), (100, 100), (120, 120), (160, 160),
                     })
            {
                var sidewalk = new Piece($"Sidewalk_{width}x{depth}m");
                sidewalk.Group("Sidewalk", Mat.Sidewalk, s_GroundLayer).Box(new Vector3(-width / 2f, 0f, -depth / 2f), new Vector3(width / 2f, SidewalkHeight + 0.05f, depth / 2f));
                Save(sidewalk, "Sidewalks");
            }
        }

        private static void RoadTile(string name, bool north, bool east, bool south, bool west, bool allRoad = false, bool allSidewalk = false)
        {
            var piece = new Piece(name);
            MeshBuilder road = piece.Group("Road", Mat.Road, s_GroundLayer);
            MeshBuilder sidewalk = piece.Group("Sidewalk", Mat.Sidewalk, s_GroundLayer);
            float h = TileSize / 2f;
            float[] cuts = { -h, -RoadHalfWidth, RoadHalfWidth, h };

            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    bool isRoad = !allSidewalk && (allRoad || (i == 1 && j == 1) ||
                                                   (i == 1 && j == 2 && north) || (i == 1 && j == 0 && south) ||
                                                   (i == 2 && j == 1 && east) || (i == 0 && j == 1 && west));
                    var min = new Vector3(cuts[i], -GroundDepth, cuts[j]);
                    var max = new Vector3(cuts[i + 1], isRoad ? 0f : SidewalkHeight, cuts[j + 1]);
                    (isRoad ? road : sidewalk).Box(min, max);
                }
            }

            Save(piece, "Roads");
        }

        #endregion

        #region Ramps

        private static void BuildRamps()
        {
            // Player ramps (4 m wide). Mech ramps are 12 m wide so the 6 m-wide mech fits comfortably. All ~27°.
            RampPiece("Ramp_Player_2m", 4f, 4f, 2f);
            RampPiece("Ramp_Player_4m", 4f, 8f, 4f);
            RampPiece("Ramp_Mech_4m", 12f, 8f, 4f);
            RampPiece("Ramp_Mech_8m", 12f, 16f, 8f);
            RampPiece("Ramp_Mech_12m", 12f, 24f, 12f);
        }

        private static void RampPiece(string name, float width, float run, float rise)
        {
            var piece = new Piece(name);
            piece.Group("Ramp", Mat.Ramp, s_GroundLayer).Ramp(Vector3.zero, width, run, rise, Vector3.forward);
            Save(piece, "Ramps");
        }

        #endregion

        #region Buildings

        private enum Side { South, North, West, East, Interior }

        private struct Opening
        {
            public Side Side;
            public int Index;
            public int Floor;
            public float U;
            public bool IsDoor;
        }

        private struct InternalRamp
        {
            public int FromFloor;
            public Rect Footprint; // x = world X, y = world Z
            public Vector3 Direction;
        }

        private sealed class BuildingSpec
        {
            public string Name;
            public float Width;
            public float Depth;
            public int Floors;
            public float[] InteriorWalls = Array.Empty<float>();
            public readonly List<Opening> Openings = new List<Opening>();
            public readonly List<InternalRamp> Ramps = new List<InternalRamp>();
            public Action<Piece> Extras;

            // U is the position along the wall: X for south/north walls, Z for west/east/interior walls.
            public BuildingSpec Door(int floor, Side side, float u, int index = 0)
            {
                Openings.Add(new Opening { Side = side, Index = index, Floor = floor, U = u, IsDoor = true });
                return this;
            }

            public BuildingSpec Window(int floor, Side side, float u, int index = 0)
            {
                Openings.Add(new Opening { Side = side, Index = index, Floor = floor, U = u, IsDoor = false });
                return this;
            }

            public BuildingSpec Ramp(int fromFloor, float x0, float x1, float z0, float z1, Vector3 direction)
            {
                Ramps.Add(new InternalRamp { FromFloor = fromFloor, Footprint = Rect.MinMaxRect(x0, z0, x1, z1), Direction = direction });
                return this;
            }
        }

        private static void BuildBuildings()
        {
            // South = -Z (front), north = +Z, west = -X, east = +X. Specs are in pre-scale units (× BuildingScale = 1.25).
            // Floors are 7.5 m apart; walkable tops at 0.3, 7.8, 15.3, 22.8. Roofs are flat with no parapet, and every building has an indoor ramp onto the roof.
            // Ramp(fromFloor, x0, x1, z0, z1, direction): the footprint, rising along direction. The ramp from the top
            // floor leads onto the roof.

            // 22.5 × 20, one floor, two rooms. Roof at 7.8 m (the mech hops on it). Roof ramp in the east room.
            BuildBuilding(new BuildingSpec { Name = "Building_Small_1F", Width = 18f, Depth = 16f, Floors = 1, InteriorWalls = new[] { 0f } }
                .Ramp(0, 2.5f, 5.5f, -6.2f, 3.8f, Vector3.forward)
                .Door(0, Side.South, -4.5f).Window(0, Side.North, -4.5f).Window(0, Side.West, 0f)     // west room
                .Door(0, Side.North, 7f).Window(0, Side.South, 3f).Window(0, Side.East, 0f)            // east room
                .Door(0, Side.Interior, -4f));

            // 22.5 × 22.5, two floors. External ramp + landing up the east side to a first-floor door; roof ramp in
            // the first floor's west room. Roof at 15.3 m (jump + a little jetpack for the mech).
            BuildBuilding(new BuildingSpec
            {
                Name = "Building_Medium_2F_ExternalRamp", Width = 18f, Depth = 18f, Floors = 2, InteriorWalls = new[] { 0f },
                Extras = piece =>
                {
                    MeshBuilder ramps = piece.Group("Ramps", Mat.Ramp, s_GroundLayer);
                    // Extras are in final (scaled) metres: building is 22.5 × 22.5, east wall at x = 11.25.
                    float upperFloor = FloorHeight + SlabThickness;
                    ramps.Ramp(new Vector3(13.75f, 0f, -3.75f), 5f, 15f, upperFloor, Vector3.forward);  // x 11.25..16.25, z -11.25..3.75
                    ramps.Box(new Vector3(11.25f, 0f, 3.75f), new Vector3(16.25f, upperFloor, 11.25f)); // landing
                },
            }
                .Ramp(1, -4.5f, -1.5f, -6f, 4f, Vector3.forward)
                // ground floor
                .Door(0, Side.South, -4.5f).Window(0, Side.West, 0f).Window(0, Side.North, -4.5f)
                .Door(0, Side.North, 4.5f).Window(0, Side.South, 4.5f)
                .Door(0, Side.Interior, -4f)
                // first floor
                .Window(1, Side.North, -3f).Window(1, Side.South, -2.5f)
                .Door(1, Side.East, 6f).Window(1, Side.South, 4.5f).Window(1, Side.North, 4.5f)
                .Door(1, Side.Interior, 6f));

            // 37.5 × 22.5, two floors. Ramp 0→1 along the north wall of the west room, roof ramp along the south wall
            // of the east room. Roof at 15.3 m.
            BuildBuilding(new BuildingSpec { Name = "Building_Medium_2F_InternalRamp", Width = 30f, Depth = 18f, Floors = 2, InteriorWalls = new[] { 0f } }
                .Ramp(0, -13.2f, -3.2f, 5.2f, 8.2f, Vector3.right)
                .Ramp(1, 3.2f, 13.2f, -8.2f, -5.2f, Vector3.left)
                // ground floor
                .Door(0, Side.South, -7.5f).Window(0, Side.West, -3f)
                .Door(0, Side.East, 0f).Window(0, Side.South, 7.5f).Window(0, Side.North, 7.5f)
                .Door(0, Side.Interior, -3f)
                // first floor
                .Window(1, Side.West, -3f).Window(1, Side.South, -7.5f)
                .Window(1, Side.East, 3f).Window(1, Side.North, 7.5f)
                .Door(1, Side.Interior, 1f));

            // 45 × 30, three floors, three rooms per floor. Ramp 0→1 in the west room, 1→2 in the east room,
            // 2→roof in the centre room. Roof at 22.8 m: the mech needs the jetpack to get on top.
            BuildBuilding(new BuildingSpec { Name = "Building_Large_3F", Width = 36f, Depth = 24f, Floors = 3, InteriorWalls = new[] { -6f, 6f } }
                .Ramp(0, -17.2f, -14.2f, -10.2f, -0.2f, Vector3.forward)
                .Ramp(1, 14.2f, 17.2f, 0.2f, 10.2f, Vector3.back)
                .Ramp(2, -1.5f, 1.5f, -10.2f, -0.2f, Vector3.forward)
                // ground floor
                .Door(0, Side.South, -10f).Window(0, Side.North, -12f).Window(0, Side.West, 6f)  // west
                .Door(0, Side.South, 0f).Window(0, Side.North, 0f)                                // centre
                .Door(0, Side.North, 12f).Window(0, Side.South, 12f).Window(0, Side.East, -6f)    // east
                .Door(0, Side.Interior, -6f, 0).Door(0, Side.Interior, -6f, 1)
                // first floor
                .Window(1, Side.South, -12f).Window(1, Side.West, 6f)
                .Window(1, Side.South, 0f).Window(1, Side.North, 0f)
                .Window(1, Side.South, 12f).Window(1, Side.East, -6f)
                .Door(1, Side.Interior, 6f, 0).Door(1, Side.Interior, 6f, 1)
                // second floor
                .Window(2, Side.South, -12f).Window(2, Side.West, 0f)
                .Window(2, Side.North, 0f)
                .Window(2, Side.South, 12f).Window(2, Side.East, -6f)
                .Door(2, Side.Interior, -6f, 0).Door(2, Side.Interior, -6f, 1));

            // 30 × 30 towers, two rooms per floor, ramps alternating west/east wall floor by floor (switchback).
            BuildBuilding(TowerSpec("Building_Tower_4F", 4));  // roof 30.3 m
            BuildBuilding(TowerSpec("Building_Tower_5F", 5));  // roof 37.8 m
            BuildBuilding(TowerSpec("Building_Tower_6F", 6));  // roof 45.3 m
        }

        /// <summary>
        /// 24 × 24 (pre-scale) tower: west and east room on every floor. Ramps from even floors run up the west wall
        /// (rising north), from odd floors up the east wall (rising south); the top floor's ramp leads onto the roof.
        /// </summary>
        private static BuildingSpec TowerSpec(string name, int floors)
        {
            var spec = new BuildingSpec { Name = name, Width = 24f, Depth = 24f, Floors = floors, InteriorWalls = new[] { 0f } };
            for (int floor = 0; floor < floors; floor++)
            {
                bool west = floor % 2 == 0;
                if (west)
                {
                    spec.Ramp(floor, -11.2f, -8.2f, -10.2f, -0.2f, Vector3.forward);
                }
                else
                {
                    spec.Ramp(floor, 8.2f, 11.2f, 0.2f, 10.2f, Vector3.back);
                }

                spec.Door(floor, Side.Interior, west ? 6f : -6f);
                spec.Window(floor, Side.West, 6f).Window(floor, Side.East, -6f);
                if (floor == 0)
                {
                    spec.Door(0, Side.South, -6f).Door(0, Side.North, 6f);
                }
                else
                {
                    spec.Window(floor, Side.South, -6f).Window(floor, Side.North, 6f);
                }
            }
            return spec;
        }

        private static void BuildBuilding(BuildingSpec spec)
        {
            ScaleSpec(spec, BuildingScale);
            var piece = new Piece(spec.Name);
            MeshBuilder walls = piece.Group("Walls", Mat.Wall, s_WallLayer);
            MeshBuilder floors = piece.Group("Floors", Mat.Floor, s_GroundLayer);
            MeshBuilder ramps = piece.Group("Ramps", Mat.Ramp, s_GroundLayer);

            float hw = spec.Width / 2f;
            float hd = spec.Depth / 2f;
            const float t = WallThickness;

            // Slabs: ground floor, upper floors and roof. Ramps cut a hole in the slab they lead up to.
            for (int floor = 0; floor <= spec.Floors; floor++)
            {
                List<Rect> holes = spec.Ramps.Where(r => r.FromFloor + 1 == floor).Select(r => r.Footprint).ToList();
                SlabWithHoles(floors, -hw, hw, -hd, hd, floor * FloorHeight, floor * FloorHeight + SlabThickness, holes);
            }

            // Walls. South/north span the full width; west/east/interior walls fit between them.
            for (int floor = 0; floor < spec.Floors; floor++)
            {
                float y0 = floor * FloorHeight + SlabThickness;
                float y1 = (floor + 1) * FloorHeight;
                WallAlongX(walls, -hd, -hd + t, -hw, hw, y0, y1, Holes(spec, Side.South, 0, floor));
                WallAlongX(walls, hd - t, hd, -hw, hw, y0, y1, Holes(spec, Side.North, 0, floor));
                WallAlongZ(walls, -hw, -hw + t, -hd + t, hd - t, y0, y1, Holes(spec, Side.West, 0, floor));
                WallAlongZ(walls, hw - t, hw, -hd + t, hd - t, y0, y1, Holes(spec, Side.East, 0, floor));
                for (int i = 0; i < spec.InteriorWalls.Length; i++)
                {
                    float x = spec.InteriorWalls[i];
                    WallAlongZ(walls, x - t / 2f, x + t / 2f, -hd + t, hd - t, y0, y1, Holes(spec, Side.Interior, i, floor));
                }
            }

            // Internal ramps: one floor of rise, from this floor's top to the next floor's top.
            foreach (InternalRamp ramp in spec.Ramps)
            {
                bool alongX = Mathf.Abs(ramp.Direction.x) > 0.5f;
                float run = alongX ? ramp.Footprint.width : ramp.Footprint.height;
                float width = alongX ? ramp.Footprint.height : ramp.Footprint.width;
                var center = new Vector3(ramp.Footprint.center.x, ramp.FromFloor * FloorHeight + SlabThickness, ramp.Footprint.center.y);
                ramps.Ramp(center, width, run, FloorHeight, ramp.Direction);
            }

            // Grapple targets: water tanks on the roofs of buildings with 3+ floors, at two opposite corners, flush
            // with the outside walls so the rope runs up the facade and flings you over the edge.
            if (spec.Floors >= 3)
            {
                float roofTop = spec.Floors * FloorHeight + SlabThickness;
                List<Rect> roofHoles = spec.Ramps.Where(r => r.FromFloor + 1 == spec.Floors).Select(r => r.Footprint).ToList();
                MeshBuilder tanks = piece.Group("WaterTanks", Mat.Cover, s_WallLayer);
                int placed = 0;
                foreach (Vector2 corner in new[] { new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, -1) })
                {
                    var center = new Vector2(corner.x * (hw - WaterTankRadius), corner.y * (hd - WaterTankRadius));
                    Rect footprint = new Rect(center - Vector2.one * WaterTankRadius, Vector2.one * WaterTankRadius * 2f);
                    if (roofHoles.Any(h => h.Overlaps(footprint)))
                    {
                        continue;
                    }
                    WaterTank(tanks, new Vector3(center.x, roofTop, center.y));
                    if (++placed == 2)
                    {
                        break;
                    }
                }
            }

            spec.Extras?.Invoke(piece);
            Save(piece, "Buildings");
        }

        private const float WaterTankRadius = 2.5f;
        private const float WaterTankLegHeight = 4f;
        private const float WaterTankHeight = 5f;

        /// <summary>A 12-sided tank on four legs; <paramref name="baseCenter"/> is the bottom of the legs.</summary>
        private static void WaterTank(MeshBuilder mb, Vector3 baseCenter)
        {
            float leg = WaterTankRadius * 0.65f;
            foreach (Vector2 c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                Vector3 p = baseCenter + new Vector3(c.x * leg, 0f, c.y * leg);
                mb.Box(p + new Vector3(-0.25f, 0f, -0.25f), p + new Vector3(0.25f, WaterTankLegHeight, 0.25f));
            }
            mb.Cylinder(baseCenter + Vector3.up * WaterTankLegHeight, WaterTankRadius, WaterTankHeight, 12);
        }

        private static void ScaleSpec(BuildingSpec spec, float k)
        {
            spec.Width *= k;
            spec.Depth *= k;
            spec.InteriorWalls = spec.InteriorWalls.Select(x => x * k).ToArray();
            for (int i = 0; i < spec.Openings.Count; i++)
            {
                Opening opening = spec.Openings[i];
                opening.U *= k;
                spec.Openings[i] = opening;
            }
            for (int i = 0; i < spec.Ramps.Count; i++)
            {
                InternalRamp ramp = spec.Ramps[i];
                Rect r = ramp.Footprint;
                ramp.Footprint = Rect.MinMaxRect(r.xMin * k, r.yMin * k, r.xMax * k, r.yMax * k);
                spec.Ramps[i] = ramp;
            }
        }

        /// <summary>Openings as (start, end, bottom, top) along the wall; bottom/top are relative to the floor surface.</summary>
        private static List<Vector4> Holes(BuildingSpec spec, Side side, int index, int floor)
        {
            return spec.Openings
                .Where(o => o.Side == side && o.Index == index && o.Floor == floor)
                .Select(o => o.IsDoor
                    ? new Vector4(o.U - DoorWidth / 2f, o.U + DoorWidth / 2f, 0f, DoorHeight)
                    : new Vector4(o.U - WindowWidth / 2f, o.U + WindowWidth / 2f, WindowSill, WindowSill + WindowHeight))
                .ToList();
        }

        private static void WallAlongX(MeshBuilder mb, float z0, float z1, float u0, float u1, float y0, float y1, List<Vector4> holes)
        {
            WallSegments(u0, u1, y0, y1, holes, (a, b, ya, yb) => mb.Box(new Vector3(a, ya, z0), new Vector3(b, yb, z1)));
        }

        private static void WallAlongZ(MeshBuilder mb, float x0, float x1, float u0, float u1, float y0, float y1, List<Vector4> holes)
        {
            WallSegments(u0, u1, y0, y1, holes, (a, b, ya, yb) => mb.Box(new Vector3(x0, ya, a), new Vector3(x1, yb, b)));
        }

        private static void WallSegments(float u0, float u1, float y0, float y1, List<Vector4> holes, Action<float, float, float, float> box)
        {
            float cursor = u0;
            foreach (Vector4 hole in holes.OrderBy(h => h.x))
            {
                float a = Mathf.Max(hole.x, cursor);
                float b = Mathf.Min(hole.y, u1);
                if (b <= a)
                {
                    continue;
                }

                if (a > cursor)
                {
                    box(cursor, a, y0, y1);
                }

                float bottom = y0 + hole.z;
                float top = Mathf.Min(y1, y0 + hole.w);
                if (bottom > y0)
                {
                    box(a, b, y0, bottom);   // sill
                }
                if (top < y1)
                {
                    box(a, b, top, y1);      // lintel
                }
                cursor = b;
            }

            if (cursor < u1)
            {
                box(cursor, u1, y0, y1);
            }
        }

        private static void SlabWithHoles(MeshBuilder mb, float x0, float x1, float z0, float z1, float y0, float y1, List<Rect> holes)
        {
            List<float> xs = new List<float> { x0, x1 };
            List<float> zs = new List<float> { z0, z1 };
            foreach (Rect hole in holes)
            {
                xs.Add(Mathf.Clamp(hole.xMin, x0, x1));
                xs.Add(Mathf.Clamp(hole.xMax, x0, x1));
                zs.Add(Mathf.Clamp(hole.yMin, z0, z1));
                zs.Add(Mathf.Clamp(hole.yMax, z0, z1));
            }
            xs = xs.Distinct().OrderBy(v => v).ToList();
            zs = zs.Distinct().OrderBy(v => v).ToList();

            // Grid decomposition; solid cells in a row are merged into one box.
            for (int j = 0; j < zs.Count - 1; j++)
            {
                float za = zs[j], zb = zs[j + 1];
                int start = -1;
                for (int i = 0; i < xs.Count; i++)
                {
                    bool solid = i < xs.Count - 1 &&
                                 !holes.Any(h => h.Contains(new Vector2((xs[i] + xs[i + 1]) / 2f, (za + zb) / 2f)));
                    if (solid && start < 0)
                    {
                        start = i;
                    }
                    else if (!solid && start >= 0)
                    {
                        mb.Box(new Vector3(xs[start], y0, za), new Vector3(xs[i], y1, zb));
                        start = -1;
                    }
                }
            }
        }

        #endregion

        #region Mech blocks & props

        private static void BuildMechBlocks()
        {
            // Solid blocks for the mech to climb (Wall layer, so the player can wall-run and ledge-grab them too).
            // Mech: ~10 m jump, ~20 m with the jetpack.
            SolidBlock("MechBlock_8x4x8", 8f, 4f, 8f);
            SolidBlock("MechBlock_8x8x8", 8f, 8f, 8f);
            SolidBlock("MechBlock_16x4x8", 16f, 4f, 8f);
            SolidBlock("MechBlock_16x8x16", 16f, 8f, 16f);
            SolidBlock("MechBlock_16x12x16", 16f, 12f, 16f);

            // 28 × 28 stepped tower: tiers at 12, 24 and 36 m, stacked towards the -X/-Z corner so each tier leaves a
            // 10–12 m-wide ledge to land on. Each step is one mech jump plus a short jetpack burn.
            var tower = new Piece("MechTower_Stepped_28x36");
            MeshBuilder tiers = tower.Group("Tiers", Mat.Mech, s_WallLayer);
            tiers.Box(new Vector3(-14f, 0f, -14f), new Vector3(14f, 12f, 14f));
            tiers.Box(new Vector3(-14f, 12f, -14f), new Vector3(4f, 24f, 4f));
            tiers.Box(new Vector3(-14f, 24f, -14f), new Vector3(-4f, 36f, -4f));
            Save(tower, "MechBlocks");

            // 36 × 36 deck at 24 m on four 3 m pillars; 23 m clearance, so the mech walks underneath and jetpacks up.
            var stilts = new Piece("MechPlatform_Stilts_36x24");
            stilts.Group("Deck", Mat.Mech, s_GroundLayer).Box(new Vector3(-18f, 23f, -18f), new Vector3(18f, 24f, 18f));
            MeshBuilder pillars = stilts.Group("Pillars", Mat.Mech, s_WallLayer);
            foreach (Vector2 corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                var c = new Vector3(corner.x * 15.5f, 0f, corner.y * 15.5f);
                pillars.Box(c + new Vector3(-1.5f, 0f, -1.5f), c + new Vector3(1.5f, 23f, 1.5f));
            }
            Save(stilts, "MechBlocks");
        }

        private static void SolidBlock(string name, float width, float height, float depth)
        {
            var piece = new Piece(name);
            piece.Group("Block", Mat.Mech, s_WallLayer).Box(new Vector3(-width / 2f, 0f, -depth / 2f), new Vector3(width / 2f, height, depth / 2f));
            Save(piece, "MechBlocks");
        }

        private static void BuildProps()
        {
            PropBox("Cover_Low_4m", new Vector3(-2f, 0f, -0.5f), new Vector3(2f, 1.2f, 0.5f));
            PropBox("Cover_High_4m", new Vector3(-2f, 0f, -0.25f), new Vector3(2f, 3f, 0.25f));
            PropBox("Crate_2m", new Vector3(-1f, 0f, -1f), new Vector3(1f, 2f, 1f));
            PropBox("Container_12m", new Vector3(-6f, 0f, -1.2f), new Vector3(6f, 2.6f, 1.2f));
            PropBox("Pillar_8m", new Vector3(-0.75f, 0f, -0.75f), new Vector3(0.75f, 8f, 0.75f));

            var stack = new Piece("Crate_Stack");
            MeshBuilder crates = stack.Group("Crates", Mat.Cover, s_WallLayer);
            crates.Box(new Vector3(-2f, 0f, -1f), new Vector3(0f, 2f, 1f));
            crates.Box(new Vector3(0f, 0f, -1f), new Vector3(2f, 2f, 1f));
            crates.Box(new Vector3(-1f, 2f, -1f), new Vector3(1f, 4f, 1f));
            Save(stack, "Props");

            // Rooftop-to-rooftop bridges, 4 m wide, running along Z. The pivot is the deck surface at the centre, so
            // place it at roof height (7.8 / 15.3 / 22.8) midway between two roofs whose facing walls are exactly
            // the bridge's length apart; the ends then sit flush against the walls.
            foreach (float length in new[] { 7.5f, 10f, 12.5f, 15f, 20f, 25f, 30f })
            {
                float half = length / 2f;
                var bridge = new Piece($"Bridge_{length:0.#}m");
                bridge.Group("Deck", Mat.Floor, s_GroundLayer).Box(new Vector3(-2f, -0.4f, -half), new Vector3(2f, 0f, half));
                MeshBuilder rails = bridge.Group("Rails", Mat.Wall, s_WallLayer);
                rails.Box(new Vector3(-2f, 0f, -half), new Vector3(-1.8f, 1f, half));
                rails.Box(new Vector3(1.8f, 0f, -half), new Vector3(2f, 1f, half));
                Save(bridge, "Props");
            }

            // Bridge joints: 4 × 4 deck squares, same deck and rail profile as the bridges, pivot at the deck surface
            // centre. Open sides take a bridge end: a bridge of length L joins the -Z side when its centre is
            // 2 + L/2 m from the joint's centre (yaw 0), or the +X side with the bridge at yaw 90.
            //   Corner: open -Z and +X. T: open -Z, +X and -X. Cross: all four. Rotate in 90° steps for other sides.
            BridgeJoint("Bridge_Corner", south: true, east: true, north: false, west: false);
            BridgeJoint("Bridge_TJunction", south: true, east: true, north: false, west: true);
            BridgeJoint("Bridge_Cross", south: true, east: true, north: true, west: true);

            // 8 × 8 player platform at 4 m on stilts.
            var platform = new Piece("Platform_8x8_4m");
            platform.Group("Deck", Mat.Floor, s_GroundLayer).Box(new Vector3(-4f, 3.6f, -4f), new Vector3(4f, 4f, 4f));
            MeshBuilder legs = platform.Group("Legs", Mat.Cover, s_WallLayer);
            foreach (Vector2 corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                var c = new Vector3(corner.x * 3.6f, 0f, corner.y * 3.6f);
                legs.Box(c + new Vector3(-0.3f, 0f, -0.3f), c + new Vector3(0.3f, 3.6f, 0.3f));
            }
            Save(platform, "Props");

            var tank = new Piece("WaterTank");
            WaterTank(tank.Group("Tank", Mat.Cover, s_WallLayer), Vector3.zero);
            Save(tank, "Props");

            var boundary = new Piece($"Wall_Boundary_{TileSize:0}m");
            boundary.Group("Wall", Mat.Wall, s_WallLayer).Box(new Vector3(-TileSize / 2f, 0f, -1f), new Vector3(TileSize / 2f, 30f, 1f));
            Save(boundary, "Props");
        }

        private static void BridgeJoint(string name, bool south, bool east, bool north, bool west)
        {
            var joint = new Piece(name);
            joint.Group("Deck", Mat.Floor, s_GroundLayer).Box(new Vector3(-2f, -0.4f, -2f), new Vector3(2f, 0f, 2f));
            MeshBuilder rails = joint.Group("Rails", Mat.Wall, s_WallLayer);
            // Closed sides get a full rail; each corner where two open sides meet gets a 0.2 m post so rails from
            // the connecting bridges read as continuous.
            if (!north) rails.Box(new Vector3(-2f, 0f, 1.8f), new Vector3(2f, 1f, 2f));
            if (!south) rails.Box(new Vector3(-2f, 0f, -2f), new Vector3(2f, 1f, -1.8f));
            if (!west) rails.Box(new Vector3(-2f, 0f, -2f), new Vector3(-1.8f, 1f, 2f));
            if (!east) rails.Box(new Vector3(1.8f, 0f, -2f), new Vector3(2f, 1f, 2f));
            foreach ((bool a, bool b, float x, float z) in new[]
                     {
                         (south, east, 1.9f, -1.9f), (east, north, 1.9f, 1.9f), (north, west, -1.9f, 1.9f), (west, south, -1.9f, -1.9f),
                     })
            {
                if (a && b)
                {
                    rails.Box(new Vector3(x - 0.1f, 0f, z - 0.1f), new Vector3(x + 0.1f, 1f, z + 0.1f));
                }
            }
            Save(joint, "Props");
        }

        private static void PropBox(string name, Vector3 min, Vector3 max)
        {
            var piece = new Piece(name);
            piece.Group("Mesh", Mat.Cover, s_WallLayer).Box(min, max);
            Save(piece, "Props");
        }

        #endregion

        #region Showcase scene

        private static void BuildShowcaseScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("Blockout kit: showcase scene skipped (current scene not saved).");
                return;
            }

            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ShowcaseFloor";
            floor.transform.position = new Vector3(150f, -0.6f, 110f);
            floor.transform.localScale = new Vector3(40f, 1f, 40f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = s_Materials[Mat.Ground];

            // One row per category, pieces spaced by their footprint.
            float z = 0f;
            foreach (IGrouping<string, (string category, string path, Bounds bounds)> category in s_Built.GroupBy(b => b.category))
            {
                var row = new GameObject(category.Key).transform;
                float x = 0f;
                float rowDepth = 0f;
                foreach ((string _, string path, Bounds bounds) in category)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, row);
                    instance.transform.position = new Vector3(x - bounds.min.x, 0f, z - bounds.min.z);
                    x += bounds.size.x + 8f;
                    rowDepth = Mathf.Max(rowDepth, bounds.size.z);
                }
                z += rowDepth + 16f;
            }

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            Debug.Log("Blockout kit: showcase scene saved to " + ScenePath);
        }

        #endregion

        #region Mesh building

        private sealed class Piece
        {
            public readonly string Name;
            public readonly List<(string name, Mat mat, int layer, MeshBuilder builder)> Groups = new List<(string, Mat, int, MeshBuilder)>();

            public Piece(string name)
            {
                Name = name;
            }

            public MeshBuilder Group(string name, Mat mat, int layer)
            {
                foreach ((string n, Mat _, int _, MeshBuilder b) in Groups)
                {
                    if (n == name)
                    {
                        return b;
                    }
                }

                var builder = new MeshBuilder();
                Groups.Add((name, mat, layer, builder));
                return builder;
            }
        }

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _positions = new List<Vector3>();
            private readonly List<Face> _faces = new List<Face>();

            public bool IsEmpty => _faces.Count == 0;
            public IReadOnlyList<Vector3> Positions => _positions;

            /// <summary>Adds a convex polygon; winding is fixed up so the face points along <paramref name="outward"/>.</summary>
            public void Polygon(Vector3 outward, params Vector3[] vertices)
            {
                int start = _positions.Count;
                _positions.AddRange(vertices);
                bool flip = Vector3.Dot(Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]), outward) < 0f;
                var indices = new List<int>();
                for (int i = 1; i < vertices.Length - 1; i++)
                {
                    indices.Add(start);
                    indices.Add(start + (flip ? i + 1 : i));
                    indices.Add(start + (flip ? i : i + 1));
                }
                _faces.Add(new Face(indices));
            }

            public void Box(Vector3 a, Vector3 b)
            {
                Vector3 min = Vector3.Min(a, b);
                Vector3 max = Vector3.Max(a, b);
                if (max.x - min.x < 0.01f || max.y - min.y < 0.01f || max.z - min.z < 0.01f)
                {
                    return;
                }

                var p000 = new Vector3(min.x, min.y, min.z);
                var p100 = new Vector3(max.x, min.y, min.z);
                var p110 = new Vector3(max.x, max.y, min.z);
                var p010 = new Vector3(min.x, max.y, min.z);
                var p001 = new Vector3(min.x, min.y, max.z);
                var p101 = new Vector3(max.x, min.y, max.z);
                var p111 = new Vector3(max.x, max.y, max.z);
                var p011 = new Vector3(min.x, max.y, max.z);

                Polygon(Vector3.back, p000, p100, p110, p010);
                Polygon(Vector3.forward, p001, p011, p111, p101);
                Polygon(Vector3.left, p000, p010, p011, p001);
                Polygon(Vector3.right, p100, p101, p111, p110);
                Polygon(Vector3.down, p000, p001, p101, p100);
                Polygon(Vector3.up, p010, p110, p111, p011);
            }

            /// <summary>Solid wedge. <paramref name="baseCenter"/> is the centre of its footprint at the bottom; it rises along <paramref name="direction"/>.</summary>
            /// <summary>Vertical n-sided prism; <paramref name="baseCenter"/> is the centre of the bottom face.</summary>
            public void Cylinder(Vector3 baseCenter, float radius, float height, int sides)
            {
                var bottom = new Vector3[sides];
                var top = new Vector3[sides];
                for (int i = 0; i < sides; i++)
                {
                    float angle = (i + 0.5f) * Mathf.PI * 2f / sides;
                    bottom[i] = baseCenter + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    top[i] = bottom[i] + Vector3.up * height;
                }
                Polygon(Vector3.down, bottom);
                Polygon(Vector3.up, top);
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Vector3 outward = ((bottom[i] + bottom[j]) * 0.5f - baseCenter);
                    outward.y = 0f;
                    Polygon(outward.normalized, bottom[i], bottom[j], top[j], top[i]);
                }
            }

            public void Ramp(Vector3 baseCenter, float width, float run, float rise, Vector3 direction)
            {
                direction = direction.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, direction) * (width / 2f);
                Vector3 half = direction * (run / 2f);
                Vector3 up = Vector3.up * rise;

                Vector3 lowL = baseCenter - half - right;
                Vector3 lowR = baseCenter - half + right;
                Vector3 highL = baseCenter + half - right;
                Vector3 highR = baseCenter + half + right;
                Vector3 topL = highL + up;
                Vector3 topR = highR + up;

                Polygon(Vector3.down, lowL, lowR, highR, highL);
                Polygon(direction, highL, highR, topR, topL);
                Polygon((Vector3.up * run - direction * rise).normalized, lowL, lowR, topR, topL);
                Polygon(-right, lowL, highL, topL);
                Polygon(right, lowR, highR, topR);
            }

            public GameObject Build(Transform parent, string name, Material material, int layer)
            {
                if (IsEmpty)
                {
                    return null;
                }

                ProBuilderMesh mesh = ProBuilderMesh.Create(_positions, _faces);
                GameObject go = mesh.gameObject;
                go.name = name;
                go.layer = layer;
                go.transform.SetParent(parent, false);

                MeshRenderer meshRenderer = go.GetComponent<MeshRenderer>();
                if (meshRenderer == null)
                {
                    meshRenderer = go.AddComponent<MeshRenderer>();
                }
                meshRenderer.sharedMaterial = material;

                mesh.ToMesh();
                mesh.Refresh();
                EditorMeshUtility.Optimize(mesh);

                MeshCollider meshCollider = go.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;

                GameObjectUtility.SetStaticEditorFlags(go,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                return go;
            }
        }

        private static void Save(Piece piece, string category)
        {
            var root = new GameObject(piece.Name);
            try
            {
                var bounds = new Bounds();
                bool hasBounds = false;
                foreach ((string name, Mat mat, int layer, MeshBuilder builder) in piece.Groups)
                {
                    if (builder.IsEmpty)
                    {
                        continue;
                    }

                    builder.Build(root.transform, name, s_Materials[mat], layer);
                    foreach (Vector3 p in builder.Positions)
                    {
                        if (!hasBounds)
                        {
                            bounds = new Bounds(p, Vector3.zero);
                            hasBounds = true;
                        }
                        bounds.Encapsulate(p);
                    }
                }

                string folder = PrefabRoot + "/" + category;
                EnsureFolder(folder);
                string path = folder + "/" + piece.Name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success)
                {
                    throw new Exception("Failed to save " + path);
                }
                s_Built.Add((category, path, bounds));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        #endregion

        #region Assets

        private static Dictionary<Mat, Material> CreateMaterials()
        {
            EnsureFolder(MaterialRoot);
            Texture2D grid = CreateGridTexture();
            Shader shader = Shader.Find("Standard");
            var result = new Dictionary<Mat, Material>();

            foreach (KeyValuePair<Mat, Color> entry in MaterialColors)
            {
                string path = $"{MaterialRoot}/BO_{entry.Key}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader)
                    {
                        color = entry.Value,
                        mainTexture = grid,
                        mainTextureScale = new Vector2(0.25f, 0.25f), // one texture tile = 4 m (lines every 1 m)
                    };
                    material.SetFloat("_Glossiness", 0.1f);
                    AssetDatabase.CreateAsset(material, path);
                }
                result[entry.Key] = material;
            }

            return result;
        }

        private static Texture2D CreateGridTexture()
        {
            string path = MaterialRoot + "/BO_Grid.png";
            if (!File.Exists(path))
            {
                const int size = 256;
                var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool major = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                        bool minor = x % 64 < 2 || y % 64 < 2;
                        float v = major ? 0.55f : minor ? 0.8f : 1f;
                        texture.SetPixel(x, y, new Color(v, v, v));
                    }
                }
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static int LayerOrDefault(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            return layer >= 0 ? layer : 0;
        }

        #endregion
    }
}
