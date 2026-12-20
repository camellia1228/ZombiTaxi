using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The 8 x 8 km open world, laid out after the "데드라인 택시" concept map.
// Everything is generated from code when the scene loads, so the scene file stays small and
// the layout can be changed by editing the tables below. Meshes are merged per 500 m chunk to
// keep draw calls down. Layout coordinates are in km as read off the map: (0,0) is its top-left
// corner, x goes east and y goes south. In the scene the map is centred on the origin.
[ExecuteAlways]
public class OpenWorld : MonoBehaviour
{
    public const float HalfSize = 4000f;
    const float ChunkSize = 500f;
    const int ChunksPerSide = 16;
    const float GridPitch = 120f;
    const float StreetHalfWidth = 6f;
    const float SidewalkWidth = 3f;
    const float RiverHalfWidth = 110f;
    const float MaskCell = 10f;
    const int MaskSize = 800;
    const float ZoneCell = 50f;
    const int ZoneSize = 160;
    const float IndexCell = 100f;
    const int IndexSize = 80;

    // Surface heights. The physics ground is a flat plane at 0; the visual layers sit just below
    // it, far enough apart that they don't flicker at a distance.
    const float GroundY = -0.15f;
    const float PadY = -0.13f;
    const float WaterY = -0.12f;
    const float SidewalkY = -0.09f;
    const float StreetY = -0.06f;
    const float MajorY = -0.03f;
    const float HighwayY = 0f;
    const float LineLift = 0.025f;

    // Mask flags, stamped onto a 10 m grid so later steps know what is already taken.
    const byte FRoad = 1, FRiver = 2, FHighway = 4, FPoi = 8, FBuilt = 16, FMajor = 32;
    const byte FAnything = 255;

    public enum Zone { Downtown, Commercial, Residential, Park, Industrial, Burned, Suburban, Forest, Mountain, Farmland }

    public enum LandmarkKind
    {
        Citadel, Spire, Bunker, TidalGate, Hospital, GasStation, Depot, JunkCastle, Garage, Bazaar, ScrapYard, Plaza
    }

    [System.Serializable]
    public struct Landmark
    {
        public string name;
        public LandmarkKind kind;
        public Vector2 center;
        public Vector2 size;

        public bool IsShelter => kind == LandmarkKind.Citadel || kind == LandmarkKind.Spire
            || kind == LandmarkKind.Bunker || kind == LandmarkKind.TidalGate;
        public Vector3 Position => new Vector3(center.x, 0f, center.y);
    }

    public struct RoadSegment
    {
        public Vector2 a, b;
        public float halfWidth;
        public bool curb;
    }

    // Material slots, in the order of MaterialSpecs.
    const int Grass = 0, ForestFloor = 1, FarmA = 2, FarmB = 3, Concrete = 4, IndustrialLot = 5, BurnedLot = 6,
        Street = 7, Highway = 8, LineYellow = 9, LineWhite = 10, Water = 11, RiverWall = 12, Trunk = 13,
        Leaves = 14, LeavesDark = 15, Hill = 16, Tower0 = 17, Shop0 = 20, House0 = 23, Roof = 26,
        Warehouse0 = 27, Charred = 29, Ember = 30, ShelterWall = 31, Beacon = 32, HospitalWhite = 33,
        HospitalRed = 34, GasPurple = 35, DepotYellow = 36, Barrier = 37, Rust = 38, Container = 39,
        Olive = 40, Boundary = 41, Car0 = 42;

    public static readonly (string name, Color color)[] MaterialSpecs =
    {
        ("WorldGrass", new Color(0.45f, 0.62f, 0.32f)),
        ("WorldForestFloor", new Color(0.32f, 0.5f, 0.26f)),
        ("WorldFarmA", new Color(0.66f, 0.74f, 0.36f)),
        ("WorldFarmB", new Color(0.76f, 0.68f, 0.4f)),
        ("WorldConcrete", new Color(0.62f, 0.62f, 0.6f)),
        ("WorldIndustrialLot", new Color(0.54f, 0.5f, 0.44f)),
        ("WorldBurnedLot", new Color(0.24f, 0.22f, 0.2f)),
        ("WorldStreet", new Color(0.27f, 0.27f, 0.29f)),
        ("WorldHighway", new Color(0.17f, 0.17f, 0.19f)),
        ("WorldLineYellow", new Color(0.92f, 0.8f, 0.3f)),
        ("WorldLineWhite", new Color(0.9f, 0.9f, 0.88f)),
        ("WorldWater", new Color(0.3f, 0.56f, 0.78f)),
        ("WorldRiverWall", new Color(0.52f, 0.52f, 0.5f)),
        ("WorldTrunk", new Color(0.42f, 0.3f, 0.2f)),
        ("WorldLeaves", new Color(0.27f, 0.52f, 0.24f)),
        ("WorldLeavesDark", new Color(0.2f, 0.4f, 0.2f)),
        ("WorldHill", new Color(0.4f, 0.52f, 0.3f)),
        ("WorldTower0", new Color(0.56f, 0.66f, 0.8f)),
        ("WorldTower1", new Color(0.42f, 0.5f, 0.62f)),
        ("WorldTower2", new Color(0.72f, 0.76f, 0.82f)),
        ("WorldShop0", new Color(0.9f, 0.78f, 0.45f)),
        ("WorldShop1", new Color(0.82f, 0.6f, 0.42f)),
        ("WorldShop2", new Color(0.76f, 0.72f, 0.6f)),
        ("WorldHouse0", new Color(0.92f, 0.62f, 0.36f)),
        ("WorldHouse1", new Color(0.84f, 0.78f, 0.66f)),
        ("WorldHouse2", new Color(0.8f, 0.52f, 0.44f)),
        ("WorldRoof", new Color(0.46f, 0.3f, 0.28f)),
        ("WorldWarehouse0", new Color(0.6f, 0.52f, 0.42f)),
        ("WorldWarehouse1", new Color(0.5f, 0.53f, 0.56f)),
        ("WorldCharred", new Color(0.16f, 0.14f, 0.13f)),
        ("WorldEmber", new Color(1f, 0.45f, 0.1f)),
        ("WorldShelterWall", new Color(0.42f, 0.5f, 0.4f)),
        ("WorldShelterBeacon", new Color(0.3f, 0.95f, 0.4f)),
        ("WorldHospitalWhite", new Color(0.93f, 0.93f, 0.91f)),
        ("WorldHospitalRed", new Color(0.85f, 0.15f, 0.15f)),
        ("WorldGasPurple", new Color(0.56f, 0.36f, 0.82f)),
        ("WorldDepotYellow", new Color(0.95f, 0.72f, 0.1f)),
        ("WorldBarrier", new Color(0.85f, 0.3f, 0.25f)),
        ("WorldRust", new Color(0.6f, 0.36f, 0.25f)),
        ("WorldContainer", new Color(0.32f, 0.45f, 0.58f)),
        ("WorldOlive", new Color(0.48f, 0.52f, 0.34f)),
        ("WorldBoundary", new Color(0.4f, 0.42f, 0.45f)),
        ("WorldCarRed", new Color(0.58f, 0.2f, 0.2f)),
        ("WorldCarBlue", new Color(0.26f, 0.34f, 0.52f)),
        ("WorldCarGray", new Color(0.56f, 0.56f, 0.56f)),
    };

    // ---- Layout, in km off the concept map ----

    static readonly Vector2[] RingKm =
    {
        new Vector2(3.0f, 1.05f), new Vector2(4.2f, 0.95f), new Vector2(5.4f, 1.0f), new Vector2(6.3f, 1.3f),
        new Vector2(6.9f, 1.9f), new Vector2(7.25f, 2.7f), new Vector2(7.3f, 3.6f), new Vector2(7.2f, 4.6f),
        new Vector2(7.05f, 5.4f), new Vector2(7.0f, 6.2f), new Vector2(6.55f, 6.85f), new Vector2(5.6f, 7.1f),
        new Vector2(4.5f, 7.2f), new Vector2(3.4f, 7.2f), new Vector2(2.3f, 7.1f), new Vector2(1.45f, 6.85f),
        new Vector2(0.95f, 6.3f), new Vector2(0.85f, 5.4f), new Vector2(0.8f, 4.6f), new Vector2(0.8f, 3.6f),
        new Vector2(0.95f, 2.8f), new Vector2(1.4f, 2.1f), new Vector2(2.1f, 1.45f),
    };

    static readonly Vector2[] RiverKm =
    {
        new Vector2(0f, 4.35f), new Vector2(0.6f, 4.4f), new Vector2(1.2f, 4.75f), new Vector2(2.0f, 4.95f),
        new Vector2(3.0f, 5.15f), new Vector2(3.9f, 5.25f), new Vector2(4.8f, 5.3f), new Vector2(5.6f, 5.25f),
        new Vector2(6.4f, 5.05f), new Vector2(7.2f, 4.85f), new Vector2(8f, 4.7f),
    };

    // 상업대로: the commercial boulevard from the west edge to 정크캐슬's west gate.
    static readonly Vector2[] BoulevardKm =
    {
        new Vector2(0.03f, 2.7f), new Vector2(0.8f, 2.78f), new Vector2(1.5f, 2.88f), new Vector2(2.4f, 3.05f),
        new Vector2(2.85f, 3.3f), new Vector2(3.4f, 3.32f), new Vector2(4.5f, 3.22f), new Vector2(5.5f, 3.55f),
        new Vector2(6.0f, 3.9f), new Vector2(6.27f, 4.1f),
    };

    static readonly Vector2[] AvenueKm = { new Vector2(4f, 0.03f), new Vector2(4f, 7.97f) };

    static readonly Vector2[][] RuralRoadsKm =
    {
        // 서부 산악도로, from the ring up through the hills to 이지스 시타델's east gate.
        new[] { new Vector2(3.0f, 1.05f), new Vector2(2.75f, 0.65f), new Vector2(2.25f, 0.45f), new Vector2(1.75f, 0.65f),
                new Vector2(1.9f, 0.95f), new Vector2(1.6f, 1.2f), new Vector2(1.21f, 1.4f) },
        // 시타델 south gate down to the boulevard.
        new[] { new Vector2(1.0f, 1.61f), new Vector2(0.85f, 2.0f), new Vector2(0.9f, 2.45f), new Vector2(0.95f, 2.79f) },
        new[] { new Vector2(0.8f, 3.45f), new Vector2(0.03f, 3.5f) },
        new[] { new Vector2(7.28f, 3.3f), new Vector2(7.97f, 3.1f) },
        new[] { new Vector2(6.0f, 1.18f), new Vector2(6.1f, 0.6f), new Vector2(6.0f, 0.03f) },
        new[] { new Vector2(1.0f, 6.45f), new Vector2(0.5f, 6.9f), new Vector2(0.03f, 7.0f) },
        new[] { new Vector2(1.6f, 6.92f), new Vector2(1.3f, 7.0f), new Vector2(1.25f, 7.17f) },
        new[] { new Vector2(6.55f, 6.86f), new Vector2(6.5f, 7.1f), new Vector2(6.5f, 7.35f) },
        new[] { new Vector2(7.0f, 6.2f), new Vector2(7.5f, 6.6f), new Vector2(7.97f, 6.7f) },
    };

    static readonly Vector2 DowntownKm = new Vector2(3.8f, 4.0f);
    static readonly Vector2 OldTownKm = new Vector2(2.0f, 4.5f);
    static readonly Vector2[] BarricadesKm = { new Vector2(3.25f, 2.5f), new Vector2(2.45f, 3.55f) };

    public int seed = 4560;
    public Material[] materials;

    public Vector3 SpawnPoint { get; private set; }
    public Quaternion SpawnRotation { get; private set; } = Quaternion.identity;
    public IReadOnlyList<Landmark> Landmarks => landmarks;
    public IReadOnlyList<RoadSegment> Roads => roads;

    class Chunk
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<int>[] triangles;
        public readonly List<Vector3> colliderVertices = new List<Vector3>();
        public readonly List<int> colliderTriangles = new List<int>();
        public Chunk(int materialCount) { triangles = new List<int>[materialCount]; }
    }

    class Road
    {
        public List<Vector2> points;
        public bool closed;
        public float halfWidth;
        public float y;
        public int material = Street;
        public bool curb = true;
        public bool sidewalk;
        public bool centerLine;
        public bool highway;
    }

    readonly List<RoadSegment> roads = new List<RoadSegment>();
    readonly List<Road> majorRoads = new List<Road>();
    readonly List<Landmark> landmarks = new List<Landmark>();
    List<int>[] roadIndex;
    byte[] mask;
    Zone[] zones;
    Chunk[] chunks;
    List<Vector2> ring, river;
    System.Random rng;

    const string GeneratedName = "Generated";

    // ---- Lifecycle ----

    void OnEnable()
    {
        if (Application.isPlaying)
        {
            // A fresh play-mode scene has no generated objects; if they survived (scene reload
            // turned off), only the road data needs rebuilding.
            Generate(transform.Find(GeneratedName) == null);
            return;
        }
#if UNITY_EDITOR
        // Destroying objects while this one is being enabled isn't allowed, so wait a moment.
        UnityEditor.EditorApplication.delayCall += RegenerateIfAlive;
#endif
    }

    void OnDisable()
    {
        // Free the meshes now; the objects go with the scene or the next regenerate.
        foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            DestroyNow(filter.sharedMesh);
        foreach (var meshCollider in GetComponentsInChildren<MeshCollider>(true))
            DestroyNow(meshCollider.sharedMesh);
    }

    void RegenerateIfAlive()
    {
        if (this != null && isActiveAndEnabled)
            Regenerate();
    }

    [ContextMenu("Regenerate")]
    public void Regenerate()
    {
        Clear();
        Generate(true);
    }

    bool MaterialsReady()
    {
        if (materials == null || materials.Length < MaterialSpecs.Length)
            return false;
        foreach (var material in materials)
        {
            if (material == null)
                return false;
        }
        return true;
    }

    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child.name != GeneratedName)
                continue;
            foreach (var filter in child.GetComponentsInChildren<MeshFilter>(true))
                DestroyNow(filter.sharedMesh);
            foreach (var meshCollider in child.GetComponentsInChildren<MeshCollider>(true))
                DestroyNow(meshCollider.sharedMesh);
            DestroyNow(child.gameObject);
        }
    }

    static void DestroyNow(Object target)
    {
        if (target == null)
            return;
        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    void Generate(bool createObjects)
    {
        if (!MaterialsReady())
            return;

        rng = new System.Random(seed);
        roads.Clear();
        majorRoads.Clear();
        landmarks.Clear();
        mask = new byte[MaskSize * MaskSize];
        chunks = new Chunk[ChunksPerSide * ChunksPerSide];
        for (int i = 0; i < chunks.Length; i++)
            chunks[i] = new Chunk(materials.Length);

        ring = Smooth(ToWorld(RingKm), true, 25f);
        river = Smooth(ToWorld(RiverKm), false, 25f);

        ClassifyZones();
        BuildMajorRoads();
        PlaceLandmarks();
        BuildGridStreets();
        BuildRiver();
        BuildLandmarks();
        BuildBarricades();
        BuildCarJam();
        BuildBlocks();
        BuildHills();
        BuildTrees();
        BuildGround();
        BuildBoundary();
        BuildRoadIndex();

        if (createObjects)
            CreateObjects();

        chunks = null;
    }

    // ---- Zones ----

    void ClassifyZones()
    {
        zones = new Zone[ZoneSize * ZoneSize];
        for (int z = 0; z < ZoneSize; z++)
        {
            for (int x = 0; x < ZoneSize; x++)
            {
                var center = new Vector2(-HalfSize + (x + 0.5f) * ZoneCell, -HalfSize + (z + 0.5f) * ZoneCell);
                zones[z * ZoneSize + x] = Classify(center);
            }
        }
    }

    Zone Classify(Vector2 p)
    {
        float u = p.x / 1000f + 4f;
        float v = 4f - p.y / 1000f;

        if (Mathf.Abs(p.x) > HalfSize - 150f || Mathf.Abs(p.y) > HalfSize - 150f)
            return Zone.Forest;
        if (Vector2.Distance(p, K(OldTownKm)) < 380f)
            return Zone.Burned;

        if (InsidePolygon(ring, p))
        {
            float toCenter = Vector2.Distance(p, K(DowntownKm));
            if (toCenter < 800f && p.y > RiverZ(p.x))
                return Zone.Downtown;
            if (toCenter < 1300f)
                return Zone.Commercial;
            if (u > 5.6f && v < 2.6f)
                return Zone.Industrial;
            if (Noise(p, 1f / 380f, 11) > 0.7f)
                return Zone.Park;
            return Zone.Residential;
        }

        if (u > 5.3f && v < 2.6f)
            return Zone.Industrial;
        if (u < 2.8f && v < 2.8f)
            return Zone.Mountain;
        if (v > 6.9f)
            return Noise(p, 1f / 500f, 23) > 0.68f ? Zone.Forest : Zone.Farmland;
        return Noise(p, 1f / 450f, 37) > 0.58f ? Zone.Forest : Zone.Suburban;
    }

    Zone ZoneAt(Vector2 p)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt((p.x + HalfSize) / ZoneCell), 0, ZoneSize - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt((p.y + HalfSize) / ZoneCell), 0, ZoneSize - 1);
        return zones[z * ZoneSize + x];
    }

    float RiverZ(float x)
    {
        for (int i = 0; i < river.Count - 1; i++)
        {
            if (x >= river[i].x && x <= river[i + 1].x)
            {
                float t = Mathf.InverseLerp(river[i].x, river[i + 1].x, x);
                return Mathf.Lerp(river[i].y, river[i + 1].y, t);
            }
        }
        return river[river.Count - 1].y;
    }

    float Noise(Vector2 p, float frequency, int salt)
    {
        float offset = (seed % 1000) * 0.137f + salt * 17.3f;
        return Mathf.PerlinNoise(p.x * frequency + offset, p.y * frequency + offset * 0.61f);
    }

    // ---- Roads ----

    void BuildMajorRoads()
    {
        majorRoads.Add(new Road
        {
            points = ring, closed = true, halfWidth = 12f, y = HighwayY, material = Highway,
            curb = false, highway = true,
        });
        majorRoads.Add(new Road
        {
            points = Smooth(ToWorld(BoulevardKm), false, 15f), halfWidth = 10f, y = MajorY,
            sidewalk = true, centerLine = true,
        });
        majorRoads.Add(new Road
        {
            points = Smooth(ToWorld(AvenueKm), false, 20f), halfWidth = 10f, y = MajorY,
            sidewalk = true, centerLine = true,
        });

        // Riverside roads on both banks, so the streets cut by the river end in a junction.
        foreach (float side in new[] { -1f, 1f })
        {
            var points = new List<Vector2>();
            for (int i = 0; i < river.Count; i++)
            {
                Vector2 p = river[i] + Right(Dir(river, i, false)) * side * (RiverHalfWidth + 20f);
                if (Mathf.Abs(p.x) < HalfSize - 10f && Mathf.Abs(p.y) < HalfSize - 10f)
                    points.Add(p);
            }
            majorRoads.Add(new Road { points = points, halfWidth = StreetHalfWidth, y = MajorY, sidewalk = true });
        }

        foreach (var rural in RuralRoadsKm)
            majorRoads.Add(new Road { points = Smooth(ToWorld(rural), false, 15f), halfWidth = 5f, y = MajorY });

        foreach (var road in majorRoads)
            DrawRoad(road);
    }

    void DrawRoad(Road road)
    {
        var points = road.points;
        if (road.sidewalk)
            Strip(points, road.closed, road.halfWidth + SidewalkWidth, SidewalkY, Concrete);
        Strip(points, road.closed, road.halfWidth, road.y, road.material);

        float lineY = road.y + LineLift;
        if (road.highway)
        {
            Strip(points, road.closed, 0.14f, lineY, LineYellow, -0.35f);
            Strip(points, road.closed, 0.14f, lineY, LineYellow, 0.35f);
            Strip(points, road.closed, 0.15f, lineY, LineWhite, -(road.halfWidth - 0.8f));
            Strip(points, road.closed, 0.15f, lineY, LineWhite, road.halfWidth - 0.8f);
        }
        else if (road.centerLine)
        {
            Strip(points, road.closed, 0.15f, lineY, LineYellow);
        }

        byte flag = road.highway ? FHighway : FMajor;
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 a = points[i], b = points[i + 1];
            roads.Add(new RoadSegment { a = a, b = b, halfWidth = road.halfWidth, curb = road.curb });
            StampLine(a, b, road.halfWidth + SidewalkWidth, flag | FRoad);

            // Rails along the stretch that crosses the river.
            Vector2 mid = (a + b) * 0.5f;
            if (DistanceToPolyline(river, mid) < RiverHalfWidth + 2f)
            {
                Vector2 dir = (b - a).normalized;
                float yaw = Yaw(dir);
                float length = Vector2.Distance(a, b) + 0.3f;
                foreach (float side in new[] { -1f, 1f })
                    Box(mid + Right(dir) * side * (road.halfWidth + 0.4f), road.y, new Vector3(0.5f, 1.2f, length),
                        yaw, RiverWall, true);
            }

            if (road.highway && rng.NextDouble() < 0.025)
                Wreck(mid + Right((b - a).normalized) * Range(-8f, 8f), Yaw(b - a) + Range(-40f, 40f), false);
        }
    }

    void BuildGridStreets()
    {
        int lines = Mathf.FloorToInt((HalfSize - 60f) / GridPitch);
        var samples = new Vector2[7];

        for (int axis = 0; axis < 2; axis++)
        {
            for (int k = -lines; k <= lines; k++)
            {
                float across = k * GridPitch;
                for (int m = -lines; m < lines; m++)
                {
                    float s0 = m * GridPitch, s1 = s0 + GridPitch;
                    Vector2 a = axis == 0 ? new Vector2(across, s0) : new Vector2(s0, across);
                    Vector2 b = axis == 0 ? new Vector2(across, s1) : new Vector2(s1, across);
                    Vector2 mid = (a + b) * 0.5f;

                    int every = StreetEvery(ZoneAt(mid));
                    if (every == 0 || Mod(k, every) != 0)
                        continue;
                    if ((Flags(mid) & FPoi) != 0)
                        continue;

                    bool crossesRiver = false;
                    int alongMajor = 0;
                    for (int i = 0; i < samples.Length; i++)
                    {
                        byte flags = Flags(Vector2.Lerp(a, b, i / (samples.Length - 1f)));
                        if ((flags & FRiver) != 0)
                            crossesRiver = true;
                        if ((flags & (FMajor | FHighway)) != 0)
                            alongMajor++;
                    }
                    if (crossesRiver || alongMajor >= 4)
                        continue;

                    var segment = new List<Vector2> { a, b };
                    Strip(segment, false, StreetHalfWidth + SidewalkWidth, SidewalkY, Concrete);
                    Strip(segment, false, StreetHalfWidth, StreetY, Street);
                    Strip(segment, false, 0.12f, StreetY + LineLift, LineYellow);
                    roads.Add(new RoadSegment { a = a, b = b, halfWidth = StreetHalfWidth, curb = true });
                    StampLine(a, b, StreetHalfWidth + SidewalkWidth, FRoad);

                    Zone zone = ZoneAt(mid);
                    double wreckChance = zone == Zone.Burned ? 0.3 : 0.04;
                    if (rng.NextDouble() < wreckChance)
                    {
                        Vector2 dir = (b - a).normalized;
                        Vector2 spot = Vector2.Lerp(a, b, Range(0.15f, 0.85f)) + Right(dir) * Range(-3f, 3f);
                        Wreck(spot, Yaw(dir) + Range(-40f, 40f), zone == Zone.Burned);
                    }
                }
            }
        }
    }

    static int StreetEvery(Zone zone)
    {
        switch (zone)
        {
            case Zone.Industrial:
            case Zone.Suburban:
                return 2;
            case Zone.Farmland:
                return 3;
            case Zone.Forest:
            case Zone.Mountain:
                return 0;
            default:
                return 1;
        }
    }

    void BuildRiver()
    {
        Strip(river, false, RiverHalfWidth, WaterY, Water);
        for (int i = 0; i < river.Count - 1; i++)
            StampLine(river[i], river[i + 1], RiverHalfWidth + 3f, FRiver);

        // Low walls on both banks keep the taxi out of the water; bridges leave gaps.
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < river.Count - 1; i++)
            {
                Vector2 a = river[i] + Right(Dir(river, i, false)) * side * (RiverHalfWidth + 1f);
                Vector2 b = river[i + 1] + Right(Dir(river, i + 1, false)) * side * (RiverHalfWidth + 1f);
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 8f));
                for (int p = 0; p < pieces; p++)
                {
                    Vector2 p0 = Vector2.Lerp(a, b, p / (float)pieces);
                    Vector2 p1 = Vector2.Lerp(a, b, (p + 1) / (float)pieces);
                    Vector2 mid = (p0 + p1) * 0.5f;
                    if (Mathf.Abs(mid.x) > HalfSize - 2f || (Flags(mid) & (FMajor | FHighway)) != 0)
                        continue;
                    Box(mid, GroundY, new Vector3(0.8f, 1.2f, Vector2.Distance(p0, p1) + 0.2f), Yaw(p1 - p0),
                        RiverWall, true);
                }
            }
        }
    }

    // ---- Landmarks ----

    void PlaceLandmarks()
    {
        AddLandmark("이지스 시타델", LandmarkKind.Citadel, K(1.0f, 1.4f), new Vector2(460f, 460f));
        AddLandmark("아크 스파이어", LandmarkKind.Spire, K(4.4f, 2.2f), new Vector2(300f, 250f));
        AddLandmark("에덴 볼트", LandmarkKind.Bunker, K(1.25f, 7.3f), new Vector2(300f, 250f));
        AddLandmark("타이달 게이트", LandmarkKind.TidalGate, K(6.5f, 7.5f), new Vector2(400f, 300f));
        AddLandmark("병원", LandmarkKind.Hospital, K(5.6f, 3.3f), new Vector2(260f, 200f));
        AddLandmark("택시 차고지", LandmarkKind.Depot, K(2.3f, 6.0f), new Vector2(240f, 170f));
        AddLandmark("정크캐슬", LandmarkKind.JunkCastle, K(6.5f, 4.1f), new Vector2(450f, 350f));
        AddLandmark("레드라인 개러지", LandmarkKind.Garage, K(1.6f, 5.8f), new Vector2(320f, 240f));
        AddLandmark("아이언 바자", LandmarkKind.Bazaar, K(3.0f, 3.1f), new Vector2(200f, 150f));
        AddLandmark("스크랩 야드", LandmarkKind.ScrapYard, K(6.4f, 2.2f), new Vector2(400f, 280f));
        AddLandmark("라스트콜 광장", LandmarkKind.Plaza, K(4.5f, 7.0f), new Vector2(260f, 180f));

        // Gas stations sit beside the nearest big road.
        foreach (var spot in new[] { K(1.5f, 2.75f), K(6.85f, 2.6f), K(4.0f, 7.6f) })
        {
            NearestMajor(spot, out Vector2 point, out Vector2 dir, out float halfWidth);
            Vector2 side = Right(dir) * (Vector2.Dot(spot - point, Right(dir)) >= 0f ? 1f : -1f);
            AddLandmark("주유소", LandmarkKind.GasStation, point + side * (halfWidth + SidewalkWidth + 22f),
                new Vector2(50f, 40f));
        }
    }

    void AddLandmark(string name, LandmarkKind kind, Vector2 center, Vector2 size)
    {
        landmarks.Add(new Landmark { name = name, kind = kind, center = center, size = size });
        StampRect(center, size * 0.5f + new Vector2(15f, 15f), FPoi);
    }

    void BuildLandmarks()
    {
        foreach (var landmark in landmarks)
        {
            Vector2 c = landmark.center;
            Vector2 half = landmark.size * 0.5f;
            int padMaterial = landmark.kind == LandmarkKind.JunkCastle || landmark.kind == LandmarkKind.ScrapYard
                ? IndustrialLot : Concrete;
            if (landmark.kind != LandmarkKind.Citadel)
                FlatRect(c - half, c + half, PadY, padMaterial);

            switch (landmark.kind)
            {
                case LandmarkKind.Citadel: BuildCitadel(c, half.x - 30f); break;
                case LandmarkKind.Spire: BuildShelter(c, half, false); BuildSpireTower(c); break;
                case LandmarkKind.Bunker: BuildShelter(c, half, true); BuildBunkers(c); break;
                case LandmarkKind.TidalGate: BuildShelter(c, half, true); BuildTanks(c); break;
                case LandmarkKind.Hospital: BuildHospital(c); break;
                case LandmarkKind.GasStation: BuildGasStation(c); break;
                case LandmarkKind.Depot: BuildDepot(c, half); break;
                case LandmarkKind.JunkCastle: BuildJunkCastle(c, half); break;
                case LandmarkKind.Garage: BuildGarage(c, half); break;
                case LandmarkKind.Bazaar: BuildBazaar(c, half); break;
                case LandmarkKind.ScrapYard: BuildScrapYard(c, half); break;
                case LandmarkKind.Plaza: BuildPlaza(c, half); break;
            }
        }
    }

    // Perimeter walls with a gate in the middle of each side.
    void Walls(Vector2 c, Vector2 half, float height, float thickness, int material, float gate)
    {
        foreach (float side in new[] { -1f, 1f })
        {
            float pieceX = (half.x * 2f - gate) * 0.5f;
            float offsetX = gate * 0.5f + pieceX * 0.5f;
            foreach (float s in new[] { -1f, 1f })
                Box(c + new Vector2(s * offsetX, side * half.y), 0f, new Vector3(pieceX, height, thickness), 0f, material, true);

            float pieceZ = (half.y * 2f - gate) * 0.5f;
            float offsetZ = gate * 0.5f + pieceZ * 0.5f;
            foreach (float s in new[] { -1f, 1f })
                Box(c + new Vector2(side * half.x, s * offsetZ), 0f, new Vector3(thickness, height, pieceZ), 0f, material, true);
        }
    }

    void BeaconAt(Vector2 c, float baseHeight)
    {
        Box(c, baseHeight, new Vector3(3f, 70f, 3f), 0f, Beacon, true);
        Box(c, baseHeight + 70f, new Vector3(8f, 8f, 8f), 0f, Beacon, false, true);
    }

    void BuildShelter(Vector2 c, Vector2 half, bool beacon)
    {
        Walls(c, half, 5f, 2f, ShelterWall, 24f);
        if (beacon)
            BeaconAt(c, 0f);

        for (int i = 0; i < 10; i++)
        {
            Vector2 spot = c + new Vector2(Range(-half.x + 20f, half.x - 20f), Range(-half.y + 20f, half.y - 20f));
            if (Vector2.Distance(spot, c) < 50f)
                continue;
            Box(spot, 0f, new Vector3(6f, 3f, 9f), rng.Next(2) * 90f, Olive, true);
        }
    }

    void BuildCitadel(Vector2 c, float apothem)
    {
        FlatRect(c - new Vector2(apothem + 30f, apothem + 30f), c + new Vector2(apothem + 30f, apothem + 30f), PadY, Concrete);
        float sideLength = 2f * apothem * Mathf.Tan(22.5f * Mathf.Deg2Rad);
        const float gate = 26f;

        for (int k = 0; k < 8; k++)
        {
            float angle = k * 45f;
            Vector2 dir = FromYaw(angle);
            Vector2 sideCenter = c + dir * apothem;
            Vector2 along = Right(dir);

            if (k % 2 == 0)
            {
                float piece = (sideLength - gate) * 0.5f;
                foreach (float s in new[] { -1f, 1f })
                    Box(sideCenter + along * s * (gate * 0.5f + piece * 0.5f), 0f, new Vector3(piece, 9f, 3f), angle, ShelterWall, true);
            }
            else
            {
                Box(sideCenter, 0f, new Vector3(sideLength + 1f, 9f, 3f), angle, ShelterWall, true);
            }

            Vector2 corner = c + FromYaw(angle + 22.5f) * (apothem / Mathf.Cos(22.5f * Mathf.Deg2Rad));
            Box(corner, 0f, new Vector3(12f, 14f, 12f), angle + 22.5f, ShelterWall, true);
        }

        Box(c, 0f, new Vector3(70f, 28f, 70f), 0f, ShelterWall, true);
        Box(c, 28f, new Vector3(34f, 18f, 34f), 0f, Tower1(), true);
        BeaconAt(c, 46f);
    }

    void BuildSpireTower(Vector2 c)
    {
        Box(c, 0f, new Vector3(60f, 30f, 60f), 0f, Tower0 + 1, true);
        Box(c, 30f, new Vector3(40f, 90f, 40f), 0f, Tower0 + 2, true);
        Box(c, 120f, new Vector3(24f, 60f, 24f), 0f, Tower0, true);
        BeaconAt(c, 180f);
    }

    void BuildBunkers(Vector2 c)
    {
        foreach (var offset in new[] { new Vector2(-70f, 50f), new Vector2(70f, 50f), new Vector2(-70f, -50f), new Vector2(70f, -50f) })
        {
            Box(c + offset, 0f, new Vector3(40f, 7f, 30f), 0f, ShelterWall, true);
            Box(c + offset + new Vector2(0f, -17f), 0f, new Vector3(8f, 4f, 4f), 0f, Container, true);
        }
    }

    void BuildTanks(Vector2 c)
    {
        foreach (var offset in new[] { new Vector2(-110f, 70f), new Vector2(-60f, 70f), new Vector2(60f, 70f), new Vector2(110f, 70f) })
        {
            Box(c + offset, 0f, new Vector3(22f, 14f, 22f), 45f, Container, true);
            Box(c + offset, 14f, new Vector3(14f, 2f, 14f), 45f, LineWhite, false);
        }
    }

    void BuildHospital(Vector2 c)
    {
        Box(c + new Vector2(-20f, 20f), 0f, new Vector3(140f, 36f, 80f), 0f, HospitalWhite, true);
        Box(c + new Vector2(80f, 10f), 0f, new Vector3(50f, 22f, 100f), 0f, HospitalWhite, true);
        Box(c + new Vector2(-20f, 20f), 36f, new Vector3(36f, 1f, 10f), 0f, HospitalRed, false);
        Box(c + new Vector2(-20f, 20f), 36f, new Vector3(10f, 1f, 36f), 0f, HospitalRed, false);
        Box(c + new Vector2(-20f, -21f), 24f, new Vector3(20f, 6f, 1.2f), 0f, HospitalRed, false);
        for (int i = 0; i < 6; i++)
            Wreck(c + new Vector2(Range(-110f, 110f), Range(-90f, -40f)), Range(0f, 360f), rng.NextDouble() < 0.3);
    }

    void BuildGasStation(Vector2 c)
    {
        Box(c, 5.5f, new Vector3(28f, 1.2f, 16f), 0f, HospitalWhite, false, true);
        Box(c, 6.7f, new Vector3(28.4f, 0.6f, 16.4f), 0f, GasPurple, false);
        foreach (var x in new[] { -12f, 12f })
        {
            foreach (var z in new[] { -6f, 6f })
                Box(c + new Vector2(x, z), 0f, new Vector3(0.8f, 5.5f, 0.8f), 0f, HospitalWhite, true);
        }
        foreach (var x in new[] { -7f, 0f, 7f })
            Box(c + new Vector2(x, 0f), 0f, new Vector3(1.2f, 1.6f, 0.8f), 0f, Barrier, true);
        Box(c + new Vector2(0f, 14f), 0f, new Vector3(16f, 5f, 10f), 0f, Shop0 + 2, true);
        Box(c + new Vector2(20f, -15f), 0f, new Vector3(1.5f, 12f, 1.5f), 0f, GasPurple, true);
        Box(c + new Vector2(20f, -15f), 12f, new Vector3(5f, 4f, 1f), 0f, GasPurple, false, true);
    }

    void BuildDepot(Vector2 c, Vector2 half)
    {
        Walls(c, half, 1.5f, 0.8f, Boundary, 30f);
        Box(c + new Vector2(0f, half.y - 25f), 0f, new Vector3(70f, 12f, 36f), 0f, Warehouse0 + 1, true);
        Box(c + new Vector2(0f, half.y - 25f), 10f, new Vector3(70.4f, 1.2f, 36.4f), 0f, DepotYellow, false);
        for (int i = 0; i < 10; i++)
        {
            Vector2 spot = c + new Vector2(-54f + i * 12f, -half.y + 14f);
            Box(spot, 0f, new Vector3(1.9f, 1.1f, 4.2f), 0f, DepotYellow, true);
            Box(spot, 1.1f, new Vector3(1.7f, 0.6f, 2.2f), 0f, Container, false);
        }

        SpawnPoint = new Vector3(c.x, 0.05f, c.y);
        SpawnRotation = Quaternion.identity;
    }

    void BuildJunkCastle(Vector2 c, Vector2 half)
    {
        const float gate = 30f;
        // Walls of stacked shipping containers.
        foreach (float side in new[] { -1f, 1f })
        {
            for (float x = -half.x + 6f; x <= half.x - 6f; x += 12.5f)
            {
                if (Mathf.Abs(x) < gate * 0.5f + 6f)
                    continue;
                ContainerStack(c + new Vector2(x, side * half.y), false);
            }
            for (float z = -half.y + 6f; z <= half.y - 6f; z += 12.5f)
            {
                if (Mathf.Abs(z) < gate * 0.5f + 6f)
                    continue;
                ContainerStack(c + new Vector2(side * half.x, z), true);
            }
        }

        Box(c + new Vector2(0f, 90f), 0f, new Vector3(16f, 28f, 16f), 0f, Rust, true);
        Box(c + new Vector2(0f, 90f), 28f, new Vector3(22f, 4f, 22f), 0f, Container, false, true);
        for (int i = 0; i < 24; i++)
        {
            Vector2 spot = c + new Vector2(Range(-half.x + 30f, half.x - 30f), Range(-half.y + 30f, half.y - 30f));
            if (Vector2.Distance(spot, c) < 45f)
                continue;
            Box(spot, 0f, new Vector3(8f, 3.5f, 6f), 0f, Shop0 + rng.Next(3), true);
        }
    }

    void ContainerStack(Vector2 spot, bool alongZ)
    {
        int[] colors = { Rust, Container, Olive, Car0 };
        Vector3 size = alongZ ? new Vector3(5f, 5.5f, 12f) : new Vector3(12f, 5.5f, 5f);
        Box(spot, 0f, size, 0f, colors[rng.Next(colors.Length)], true);
        if (rng.NextDouble() < 0.7)
            Box(spot, 5.5f, size, 0f, colors[rng.Next(colors.Length)], true);
    }

    void BuildGarage(Vector2 c, Vector2 half)
    {
        Walls(c, half, 1.5f, 0.8f, Barrier, 30f);
        Vector2 building = c + new Vector2(-half.x + 45f, 0f);
        Box(building, 0f, new Vector3(70f, 14f, 50f), 0f, Warehouse0 + 1, true);
        Box(building, 12f, new Vector3(70.4f, 1.5f, 50.4f), 0f, Barrier, false);

        // A test-course oval for drift practice.
        var track = new List<Vector2>();
        Vector2 trackCenter = c + new Vector2(40f, 0f);
        for (int i = 0; i <= 48; i++)
        {
            float t = i / 48f * Mathf.PI * 2f;
            track.Add(trackCenter + new Vector2(Mathf.Cos(t) * 95f, Mathf.Sin(t) * 75f));
        }
        DrawRoad(new Road { points = track, closed = true, halfWidth = 7f, y = MajorY, curb = false });
    }

    void BuildBazaar(Vector2 c, Vector2 half)
    {
        Walls(c, half, 3.5f, 1f, Barrier, 22f);
        for (int x = 0; x < 6; x++)
        {
            for (int z = 0; z < 4; z++)
            {
                Vector2 spot = c + new Vector2(-62.5f + x * 25f, -42f + z * 28f);
                if (Mathf.Abs(spot.x - c.x) < 14f)
                    continue;
                Box(spot, 0f, new Vector3(9f, 3f, 6f), 0f, Shop0 + rng.Next(3), true);
                Box(spot, 3f, new Vector3(10f, 0.6f, 7f), 0f, Roof, false, true);
            }
        }
        foreach (float side in new[] { -1f, 1f })
            Box(c + new Vector2(side * (half.x - 6f), 0f), 0f, new Vector3(4f, 3f, 4f), 0f, Container, true);
    }

    void BuildScrapYard(Vector2 c, Vector2 half)
    {
        Walls(c, half, 3f, 0.6f, Rust, 30f);
        int[] colors = { Rust, Container, Car0 + 2, Olive, Charred };
        for (int pile = 0; pile < 35; pile++)
        {
            Vector2 spot = c + new Vector2(Range(-half.x + 25f, half.x - 25f), Range(-half.y + 25f, half.y - 25f));
            if (Mathf.Abs(spot.x - c.x) < 18f || Mathf.Abs(spot.y - c.y) < 18f)
                continue;
            float y = 0f;
            int pieces = rng.Next(3, 7);
            for (int i = 0; i < pieces; i++)
            {
                var size = new Vector3(Range(3f, 8f), Range(1.5f, 3f), Range(3f, 8f));
                Box(spot + new Vector2(Range(-3f, 3f), Range(-3f, 3f)), y, size, Range(0f, 90f),
                    colors[rng.Next(colors.Length)], true, y > 0f);
                y += size.y * 0.8f;
            }
        }

        Vector2 crane = c + new Vector2(half.x - 60f, half.y - 60f);
        Box(crane, 0f, new Vector3(4f, 42f, 4f), 0f, DepotYellow, true);
        Box(crane + new Vector2(-15f, 0f), 42f, new Vector3(50f, 3f, 3f), 0f, DepotYellow, false, true);
        Box(crane + new Vector2(8f, 0f), 38f, new Vector3(6f, 4f, 6f), 0f, Container, false, true);
    }

    void BuildPlaza(Vector2 c, Vector2 half)
    {
        Box(c, 0f, new Vector3(24f, 1.2f, 24f), 0f, RiverWall, true);
        Box(c, 1.2f, new Vector3(22f, 0.05f, 22f), 0f, Water, false);
        Box(c, 1.2f, new Vector3(3f, 5f, 3f), 0f, RiverWall, true);
        for (int i = 0; i < 10; i++)
        {
            float t = i / 10f * Mathf.PI * 2f;
            Vector2 spot = c + new Vector2(Mathf.Cos(t) * (half.x - 25f), Mathf.Sin(t) * (half.y - 25f));
            Box(spot, 0f, new Vector3(8f, 3f, 6f), Yaw(c - spot), Shop0 + rng.Next(3), true);
        }
    }

    // ---- Obstacles ----

    void BuildBarricades()
    {
        foreach (var km in BarricadesKm)
        {
            if (!NearestSegment(K(km), out int index))
                continue;
            var segment = roads[index];
            Vector2 point = ClosestPoint(segment.a, segment.b, K(km));
            Vector2 dir = (segment.b - segment.a).normalized;
            float yaw = Yaw(dir) + 90f;
            float width = segment.halfWidth * 2f + 4f;
            int count = Mathf.CeilToInt(width / 2.2f);

            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < count; i++)
                {
                    float offset = -width * 0.5f + (i + 0.5f + row * 0.5f) * (width / count);
                    Vector2 spot = point + Right(dir) * offset + dir * (row * 1.6f);
                    Box(spot, 0f, new Vector3(2.1f, 1.1f, 0.9f), yaw, (i + row) % 2 == 0 ? Barrier : LineWhite, true);
                }
            }
            StampRect(point, new Vector2(width, width) * 0.5f, FBuilt);
        }
    }

    // Abandoned cars along the north riverside road west of the 중앙대교 bridge.
    void BuildCarJam()
    {
        var road = majorRoads[3];
        float x0 = K(new Vector2(2.6f, 0f)).x, x1 = K(new Vector2(3.6f, 0f)).x;
        for (int i = 0; i < road.points.Count - 1; i++)
        {
            Vector2 a = road.points[i], b = road.points[i + 1];
            if (a.x < x0 || a.x > x1)
                continue;
            Vector2 dir = (b - a).normalized;
            float length = Vector2.Distance(a, b);
            for (float d = 0f; d < length; d += 8f)
            {
                if (rng.NextDouble() < 0.3)
                    continue;
                Vector2 spot = a + dir * d + Right(dir) * Range(-4f, 4f);
                Wreck(spot, Yaw(dir) + Range(-30f, 30f), rng.NextDouble() < 0.2);
            }
        }
    }

    void Wreck(Vector2 spot, float yaw, bool burned)
    {
        int body = burned ? Charred : Car0 + rng.Next(3);
        Box(spot, 0f, new Vector3(1.9f, 1.1f, 4.2f), yaw, body, true);
        Box(spot - FromYaw(yaw) * 0.2f, 1.1f, new Vector3(1.7f, 0.6f, 2.2f), yaw, burned ? Charred : Container, false);
    }

    // ---- Buildings and nature ----

    void BuildBlocks()
    {
        int lines = Mathf.FloorToInt((HalfSize - 60f) / GridPitch);
        float inner = GridPitch - 2f * (StreetHalfWidth + SidewalkWidth);

        for (int i = -lines; i < lines; i++)
        {
            for (int j = -lines; j < lines; j++)
            {
                var center = new Vector2((i + 0.5f) * GridPitch, (j + 0.5f) * GridPitch);
                Zone zone = ZoneAt(center);
                switch (zone)
                {
                    case Zone.Downtown: Lots(center, inner, 2, zone, 0.05); break;
                    case Zone.Commercial: Lots(center, inner, 3, zone, 0.1); break;
                    case Zone.Residential: Lots(center, inner, 3, zone, 0.15); break;
                    case Zone.Suburban: Lots(center, inner, 3, zone, 0.6); break;
                    case Zone.Burned: Lots(center, inner, 3, zone, 0.35); break;
                    case Zone.Industrial: Lots(center, inner, 1, zone, 0.1); break;
                    case Zone.Farmland:
                        if (rng.NextDouble() < 0.06)
                            Lots(center, inner, 2, Zone.Suburban, 0.5);
                        break;
                }
            }
        }
    }

    void Lots(Vector2 blockCenter, float inner, int perSide, Zone zone, double emptyChance)
    {
        float lot = inner / perSide;
        for (int x = 0; x < perSide; x++)
        {
            for (int z = 0; z < perSide; z++)
            {
                if (rng.NextDouble() < emptyChance)
                    continue;

                Vector2 lotCenter = blockCenter + new Vector2(-inner * 0.5f + (x + 0.5f) * lot, -inner * 0.5f + (z + 0.5f) * lot);
                Building(lotCenter, lot, zone);
            }
        }
    }

    void Building(Vector2 lotCenter, float lot, Zone zone)
    {
        float width = lot * Range(0.6f, 0.9f);
        float depth = lot * Range(0.6f, 0.9f);
        Vector2 center = lotCenter + new Vector2(Range(-1f, 1f) * (lot - width) * 0.5f, Range(-1f, 1f) * (lot - depth) * 0.5f);
        Vector2 half = new Vector2(width, depth) * 0.5f;
        if (!AreaClear(center, half + new Vector2(2f, 2f), FAnything))
            return;
        StampRect(center, half, FBuilt);

        float height;
        switch (zone)
        {
            case Zone.Downtown:
            {
                float closeness = 1f - Mathf.Clamp01(Vector2.Distance(center, K(DowntownKm)) / 800f);
                height = Range(40f, 70f) + closeness * Range(30f, 90f);
                int material = Tower0 + rng.Next(3);
                Box(center, 0f, new Vector3(width, height, depth), 0f, material, true);
                if (rng.NextDouble() < 0.5)
                    Box(center, height, new Vector3(width * 0.6f, height * 0.25f, depth * 0.6f), 0f, material, true);
                break;
            }
            case Zone.Commercial:
                height = Range(10f, 36f);
                Box(center, 0f, new Vector3(width, height, depth), 0f, Shop0 + rng.Next(3), true);
                if (rng.NextDouble() < 0.4)
                    Box(center + new Vector2(Range(-3f, 3f), Range(-3f, 3f)), height, new Vector3(4f, 2.5f, 4f), 0f, Warehouse0 + 1, false);
                break;
            case Zone.Industrial:
                height = Range(10f, 18f);
                Box(center, 0f, new Vector3(width, height, depth), 0f, Warehouse0 + rng.Next(2), true);
                if (rng.NextDouble() < 0.35)
                    Box(center + new Vector2(half.x * 0.6f, half.y * 0.6f), height, new Vector3(5f, Range(10f, 25f), 5f), 0f, Rust, false);
                break;
            case Zone.Burned:
                height = Range(2f, 7f);
                Box(center, 0f, new Vector3(width, height, depth), Range(-6f, 6f), Charred, true);
                if (rng.NextDouble() < 0.3)
                    Box(center + new Vector2(Range(-3f, 3f), Range(-3f, 3f)), height, new Vector3(2f, 1f, 2f), 0f, Ember, false);
                break;
            default:
                // Houses: a box with a slightly wider roof slab.
                width = Mathf.Min(width, 20f);
                depth = Mathf.Min(depth, 20f);
                height = Range(6f, 12f);
                Box(center, 0f, new Vector3(width, height, depth), 0f, House0 + rng.Next(3), true);
                Box(center, height, new Vector3(width + 1.2f, 1f, depth + 1.2f), 0f, Roof, false, true);
                break;
        }
    }

    // Blocky stepped hills across the north-west mountains.
    void BuildHills()
    {
        const float cell = 20f;
        for (float x = -HalfSize; x < -1200f; x += cell)
        {
            for (float z = 1200f; z < HalfSize; z += cell)
            {
                var center = new Vector2(x + cell * 0.5f, z + cell * 0.5f);
                if (ZoneAt(center) != Zone.Mountain)
                    continue;

                float n = Noise(center, 1f / 420f, 51) * 0.75f + Noise(center, 1f / 120f, 53) * 0.25f;
                int level = Mathf.FloorToInt((n - 0.5f) * 14f);
                if (level <= 0)
                    continue;
                if (!AreaClear(center, new Vector2(cell * 0.5f + 12f, cell * 0.5f + 12f), FAnything & ~FBuilt))
                    continue;

                Box(center, 0f, new Vector3(cell, Mathf.Min(level, 7) * 4f, cell), 0f, Hill, true);
                StampRect(center, new Vector2(cell, cell) * 0.5f, FBuilt);
            }
        }
    }

    void BuildTrees()
    {
        const float spacing = 26f;
        for (float x = -HalfSize + spacing * 0.5f; x < HalfSize; x += spacing)
        {
            for (float z = -HalfSize + spacing * 0.5f; z < HalfSize; z += spacing)
            {
                var spot = new Vector2(x + Range(-9f, 9f), z + Range(-9f, 9f));
                double chance;
                switch (ZoneAt(spot))
                {
                    case Zone.Forest:
                    case Zone.Mountain: chance = 0.75; break;
                    case Zone.Park: chance = 0.55; break;
                    case Zone.Suburban: chance = 0.15; break;
                    case Zone.Residential: chance = 0.06; break;
                    case Zone.Farmland:
                    case Zone.Commercial: chance = 0.02; break;
                    default: chance = 0; break;
                }
                if (rng.NextDouble() >= chance || !AreaClear(spot, new Vector2(4f, 4f), FAnything))
                    continue;

                float trunk = Range(3f, 5f);
                Box(spot, 0f, new Vector3(1.2f, trunk, 1.2f), 0f, Trunk, true);
                float crown = Range(4.5f, 7f);
                Box(spot, trunk - 0.5f, new Vector3(crown, Range(4f, 6f), crown), Range(0f, 90f),
                    rng.NextDouble() < 0.5 ? Leaves : LeavesDark, false, true);
            }
        }
    }

    // Ground tiles coloured by zone, merged into rectangles within each chunk.
    void BuildGround()
    {
        int cellsPerChunk = Mathf.RoundToInt(ChunkSize / ZoneCell);
        var materialGrid = new int[ZoneSize * ZoneSize];
        for (int z = 0; z < ZoneSize; z++)
        {
            for (int x = 0; x < ZoneSize; x++)
                materialGrid[z * ZoneSize + x] = GroundMaterial(zones[z * ZoneSize + x], x, z);
        }

        var used = new bool[cellsPerChunk, cellsPerChunk];
        for (int cz = 0; cz < ChunksPerSide; cz++)
        {
            for (int cx = 0; cx < ChunksPerSide; cx++)
            {
                System.Array.Clear(used, 0, used.Length);
                for (int z = 0; z < cellsPerChunk; z++)
                {
                    for (int x = 0; x < cellsPerChunk; x++)
                    {
                        if (used[x, z])
                            continue;
                        int gx = cx * cellsPerChunk + x, gz = cz * cellsPerChunk + z;
                        int material = materialGrid[gz * ZoneSize + gx];

                        // Capped at 5 cells (250 m): Unity warns about triangles longer than 500 m.
                        const int maxCells = 5;
                        int w = 1;
                        while (w < maxCells && x + w < cellsPerChunk && !used[x + w, z] && materialGrid[gz * ZoneSize + gx + w] == material)
                            w++;
                        int h = 1;
                        bool grow = true;
                        while (grow && h < maxCells && z + h < cellsPerChunk)
                        {
                            for (int i = 0; i < w; i++)
                            {
                                if (used[x + i, z + h] || materialGrid[(gz + h) * ZoneSize + gx + i] != material)
                                {
                                    grow = false;
                                    break;
                                }
                            }
                            if (grow)
                                h++;
                        }
                        for (int i = 0; i < w; i++)
                        {
                            for (int j = 0; j < h; j++)
                                used[x + i, z + j] = true;
                        }

                        var min = new Vector2(-HalfSize + gx * ZoneCell, -HalfSize + gz * ZoneCell);
                        FlatRect(min, min + new Vector2(w, h) * ZoneCell, GroundY, material);
                    }
                }
            }
        }
    }

    static int GroundMaterial(Zone zone, int x, int z)
    {
        switch (zone)
        {
            case Zone.Downtown:
            case Zone.Commercial: return Concrete;
            case Zone.Industrial: return IndustrialLot;
            case Zone.Burned: return BurnedLot;
            case Zone.Forest:
            case Zone.Mountain: return ForestFloor;
            case Zone.Farmland: return ((x / 4) * 7 + (z / 4) * 13) % 3 == 0 ? FarmB : FarmA;
            default: return Grass;
        }
    }

    void BuildBoundary()
    {
        // In 250 m pieces: physics warns about collider triangles longer than 500 m.
        const float piece = 250f;
        float extent = HalfSize - 1f;
        for (float s = -HalfSize + piece * 0.5f; s < HalfSize; s += piece)
        {
            Box(new Vector2(extent, s), 0f, new Vector3(2f, 8f, piece), 0f, Boundary, true);
            Box(new Vector2(-extent, s), 0f, new Vector3(2f, 8f, piece), 0f, Boundary, true);
            Box(new Vector2(s, extent), 0f, new Vector3(piece, 8f, 2f), 0f, Boundary, true);
            Box(new Vector2(s, -extent), 0f, new Vector3(piece, 8f, 2f), 0f, Boundary, true);
        }
    }

    // ---- Queries used by gameplay ----

    public bool InsideMap(Vector3 point)
    {
        return Mathf.Abs(point.x) < HalfSize - 20f && Mathf.Abs(point.z) < HalfSize - 20f;
    }

    // A random spot on a road between minDistance and maxDistance from near.
    public bool RandomRoadPoint(Vector3 near, float minDistance, float maxDistance, out Vector3 point)
    {
        point = default;
        if (roadIndex == null)
            return false;

        Vector2 origin = new Vector2(near.x, near.z);
        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector2 probe = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(minDistance, maxDistance);
        if (!NearestRoad(probe, 120f, false, out Vector2 onRoad, out Vector2 dir, out float halfWidth))
            return false;

        Vector2 spot = onRoad + Right(dir) * Random.Range(-(halfWidth - 1f), halfWidth - 1f);
        float distance = Vector2.Distance(spot, origin);
        if (distance < minDistance || distance > maxDistance * 1.3f)
            return false;

        point = new Vector3(spot.x, 0f, spot.y);
        return InsideMap(point);
    }

    // A curbside spot for pickups and drop-offs; curb points from the road towards the sidewalk.
    public bool RandomCurbSpot(Vector3 from, float minDistance, float maxDistance, out Vector3 spot, out Vector3 curb)
    {
        spot = default;
        curb = Vector3.right;
        if (roadIndex == null)
            return false;

        Vector2 origin = new Vector2(from.x, from.z);
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector2 probe = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(minDistance, maxDistance);
            if (!NearestRoad(probe, 150f, true, out Vector2 onRoad, out Vector2 dir, out float halfWidth))
                continue;

            Vector2 side = Right(dir) * (Random.value < 0.5f ? -1f : 1f);
            Vector2 candidate = onRoad + side * (halfWidth - 2f);
            float distance = Vector2.Distance(candidate, origin);
            if (distance < minDistance * 0.8f || distance > maxDistance * 1.2f)
                continue;

            spot = new Vector3(candidate.x, 0f, candidate.y);
            if (!InsideMap(spot))
                continue;
            curb = new Vector3(side.x, 0f, side.y);
            return true;
        }
        return false;
    }

    void BuildRoadIndex()
    {
        roadIndex = new List<int>[IndexSize * IndexSize];
        for (int i = 0; i < roads.Count; i++)
        {
            var segment = roads[i];
            Vector2 min = Vector2.Min(segment.a, segment.b) - Vector2.one * segment.halfWidth;
            Vector2 max = Vector2.Max(segment.a, segment.b) + Vector2.one * segment.halfWidth;
            int x0 = IndexCoord(min.x), x1 = IndexCoord(max.x), z0 = IndexCoord(min.y), z1 = IndexCoord(max.y);
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var bucket = roadIndex[z * IndexSize + x] ??= new List<int>();
                    bucket.Add(i);
                }
            }
        }
    }

    static int IndexCoord(float value)
    {
        return Mathf.Clamp(Mathf.FloorToInt((value + HalfSize) / IndexCell), 0, IndexSize - 1);
    }

    bool NearestRoad(Vector2 probe, float maxDistance, bool curbOnly, out Vector2 point, out Vector2 dir, out float halfWidth)
    {
        point = default;
        dir = Vector2.up;
        halfWidth = 0f;
        float best = maxDistance * maxDistance;
        bool found = false;
        int cx = IndexCoord(probe.x), cz = IndexCoord(probe.y);

        for (int z = Mathf.Max(cz - 1, 0); z <= Mathf.Min(cz + 1, IndexSize - 1); z++)
        {
            for (int x = Mathf.Max(cx - 1, 0); x <= Mathf.Min(cx + 1, IndexSize - 1); x++)
            {
                var bucket = roadIndex[z * IndexSize + x];
                if (bucket == null)
                    continue;
                foreach (int i in bucket)
                {
                    var segment = roads[i];
                    if (curbOnly && !segment.curb)
                        continue;
                    Vector2 closest = ClosestPoint(segment.a, segment.b, probe);
                    float distance = (closest - probe).sqrMagnitude;
                    if (distance >= best)
                        continue;
                    best = distance;
                    point = closest;
                    dir = (segment.b - segment.a).normalized;
                    halfWidth = segment.halfWidth;
                    found = true;
                }
            }
        }
        return found;
    }

    bool NearestSegment(Vector2 probe, out int index)
    {
        index = -1;
        float best = float.MaxValue;
        for (int i = 0; i < roads.Count; i++)
        {
            float distance = (ClosestPoint(roads[i].a, roads[i].b, probe) - probe).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                index = i;
            }
        }
        return index >= 0;
    }

    void NearestMajor(Vector2 probe, out Vector2 point, out Vector2 dir, out float halfWidth)
    {
        point = probe;
        dir = Vector2.up;
        halfWidth = 0f;
        float best = float.MaxValue;
        foreach (var road in majorRoads)
        {
            for (int i = 0; i < road.points.Count - 1; i++)
            {
                Vector2 closest = ClosestPoint(road.points[i], road.points[i + 1], probe);
                float distance = (closest - probe).sqrMagnitude;
                if (distance >= best)
                    continue;
                best = distance;
                point = closest;
                dir = (road.points[i + 1] - road.points[i]).normalized;
                halfWidth = road.halfWidth;
            }
        }
    }

    // ---- Mask ----

    int MaskIndex(Vector2 p)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt((p.x + HalfSize) / MaskCell), 0, MaskSize - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt((p.y + HalfSize) / MaskCell), 0, MaskSize - 1);
        return z * MaskSize + x;
    }

    byte Flags(Vector2 p) => mask[MaskIndex(p)];

    void StampRect(Vector2 center, Vector2 half, int flag)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt((center.x - half.x + HalfSize) / MaskCell), 0, MaskSize - 1);
        int x1 = Mathf.Clamp(Mathf.FloorToInt((center.x + half.x + HalfSize) / MaskCell), 0, MaskSize - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((center.y - half.y + HalfSize) / MaskCell), 0, MaskSize - 1);
        int z1 = Mathf.Clamp(Mathf.FloorToInt((center.y + half.y + HalfSize) / MaskCell), 0, MaskSize - 1);
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
                mask[z * MaskSize + x] |= (byte)flag;
        }
    }

    void StampLine(Vector2 a, Vector2 b, float radius, int flag)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / (MaskCell * 0.5f)));
        for (int s = 0; s <= steps; s++)
            StampDisc(Vector2.Lerp(a, b, s / (float)steps), radius, flag);
    }

    void StampDisc(Vector2 center, float radius, int flag)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt((center.x - radius + HalfSize) / MaskCell), 0, MaskSize - 1);
        int x1 = Mathf.Clamp(Mathf.FloorToInt((center.x + radius + HalfSize) / MaskCell), 0, MaskSize - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((center.y - radius + HalfSize) / MaskCell), 0, MaskSize - 1);
        int z1 = Mathf.Clamp(Mathf.FloorToInt((center.y + radius + HalfSize) / MaskCell), 0, MaskSize - 1);
        float limit = (radius + MaskCell * 0.5f) * (radius + MaskCell * 0.5f);
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                var cell = new Vector2(-HalfSize + (x + 0.5f) * MaskCell, -HalfSize + (z + 0.5f) * MaskCell);
                if ((cell - center).sqrMagnitude <= limit)
                    mask[z * MaskSize + x] |= (byte)flag;
            }
        }
    }

    bool AreaClear(Vector2 center, Vector2 half, int flags)
    {
        if (Mathf.Abs(center.x) + half.x > HalfSize - 5f || Mathf.Abs(center.y) + half.y > HalfSize - 5f)
            return false;
        int x0 = Mathf.FloorToInt((center.x - half.x + HalfSize) / MaskCell);
        int x1 = Mathf.FloorToInt((center.x + half.x + HalfSize) / MaskCell);
        int z0 = Mathf.FloorToInt((center.y - half.y + HalfSize) / MaskCell);
        int z1 = Mathf.FloorToInt((center.y + half.y + HalfSize) / MaskCell);
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if ((mask[z * MaskSize + x] & flags) != 0)
                    return false;
            }
        }
        return true;
    }

    // ---- Mesh building ----

    Chunk ChunkAt(Vector2 p)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt((p.x + HalfSize) / ChunkSize), 0, ChunksPerSide - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt((p.y + HalfSize) / ChunkSize), 0, ChunksPerSide - 1);
        return chunks[z * ChunksPerSide + x];
    }

    // Four corners in clockwise order as seen from the side the face points to.
    static void Face(Chunk chunk, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int material, bool solid)
    {
        int start = chunk.vertices.Count;
        chunk.vertices.Add(a);
        chunk.vertices.Add(b);
        chunk.vertices.Add(c);
        chunk.vertices.Add(d);
        for (int i = 0; i < 4; i++)
            chunk.normals.Add(normal);

        var triangles = chunk.triangles[material] ??= new List<int>();
        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);

        if (!solid)
            return;
        int colliderStart = chunk.colliderVertices.Count;
        chunk.colliderVertices.Add(a);
        chunk.colliderVertices.Add(b);
        chunk.colliderVertices.Add(c);
        chunk.colliderVertices.Add(d);
        chunk.colliderTriangles.Add(colliderStart); chunk.colliderTriangles.Add(colliderStart + 1); chunk.colliderTriangles.Add(colliderStart + 2);
        chunk.colliderTriangles.Add(colliderStart); chunk.colliderTriangles.Add(colliderStart + 2); chunk.colliderTriangles.Add(colliderStart + 3);
    }

    // A box standing on y0 (no bottom face unless asked), turned by yaw degrees around Y.
    void Box(Vector2 center, float y0, Vector3 size, float yaw, int material, bool solid, bool bottom = false)
    {
        var chunk = ChunkAt(center);
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 r = rotation * Vector3.right * (size.x * 0.5f);
        Vector3 f = rotation * Vector3.forward * (size.z * 0.5f);
        Vector3 b = new Vector3(center.x, y0, center.y);
        Vector3 up = Vector3.up * size.y;
        Vector3 t = b + up;

        Face(chunk, t - r + f, t + r + f, t + r - f, t - r - f, Vector3.up, material, solid);
        Side(chunk, b, f, -r, up, material, solid);
        Side(chunk, b, -f, r, up, material, solid);
        Side(chunk, b, r, f, up, material, solid);
        Side(chunk, b, -r, -f, up, material, solid);
        if (bottom)
            Face(chunk, b - r - f, b + r - f, b + r + f, b - r + f, Vector3.down, material, solid);
    }

    // out is the offset to the face, across points to the viewer's right when facing it.
    static void Side(Chunk chunk, Vector3 b, Vector3 out_, Vector3 across, Vector3 up, int material, bool solid)
    {
        Vector3 c = b + out_;
        Face(chunk, c + up - across, c + up + across, c + across, c - across, out_.normalized, material, solid);
    }

    // Tiled at 250 m at most: Unity warns about triangles longer than 500 m.
    void FlatRect(Vector2 min, Vector2 max, float y, int material)
    {
        int tilesX = Mathf.CeilToInt((max.x - min.x) / 250f), tilesZ = Mathf.CeilToInt((max.y - min.y) / 250f);
        Vector2 tile = new Vector2((max.x - min.x) / tilesX, (max.y - min.y) / tilesZ);
        for (int x = 0; x < tilesX; x++)
        {
            for (int z = 0; z < tilesZ; z++)
            {
                Vector2 a = min + Vector2.Scale(tile, new Vector2(x, z));
                Vector2 b = a + tile;
                Face(ChunkAt((a + b) * 0.5f), new Vector3(a.x, y, b.y), new Vector3(b.x, y, b.y),
                    new Vector3(b.x, y, a.y), new Vector3(a.x, y, a.y), Vector3.up, material, false);
            }
        }
    }

    void Strip(List<Vector2> points, bool closed, float halfWidth, float y, int material, float offset = 0f)
    {
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 r0 = Right(Dir(points, i, closed)), r1 = Right(Dir(points, i + 1, closed));
            Vector2 a = points[i], b = points[i + 1];
            Vector2 left0 = a + r0 * (offset - halfWidth), right0 = a + r0 * (offset + halfWidth);
            Vector2 left1 = b + r1 * (offset - halfWidth), right1 = b + r1 * (offset + halfWidth);
            Face(ChunkAt((a + b) * 0.5f), V(left1, y), V(right1, y), V(right0, y), V(left0, y), Vector3.up, material, false);
        }
    }

    void CreateObjects()
    {
        const HideFlags flags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;
        var root = new GameObject(GeneratedName) { hideFlags = flags };
        root.transform.SetParent(transform, false);

        var ground = root.AddComponent<BoxCollider>();
        ground.center = new Vector3(0f, -0.5f, 0f);
        ground.size = new Vector3(HalfSize * 2f, 1f, HalfSize * 2f);

        for (int z = 0; z < ChunksPerSide; z++)
        {
            for (int x = 0; x < ChunksPerSide; x++)
            {
                var chunk = chunks[z * ChunksPerSide + x];
                if (chunk.vertices.Count == 0)
                    continue;

                var go = new GameObject($"Chunk {x},{z}") { hideFlags = flags };
                go.transform.SetParent(root.transform, false);

                var mesh = new Mesh { name = go.name, hideFlags = HideFlags.DontSave };
                if (chunk.vertices.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(chunk.vertices);
                mesh.SetNormals(chunk.normals);

                var used = new List<Material>();
                var submeshes = new List<List<int>>();
                for (int m = 0; m < chunk.triangles.Length; m++)
                {
                    if (chunk.triangles[m] == null)
                        continue;
                    used.Add(materials[m]);
                    submeshes.Add(chunk.triangles[m]);
                }
                mesh.subMeshCount = submeshes.Count;
                for (int s = 0; s < submeshes.Count; s++)
                    mesh.SetTriangles(submeshes[s], s);
                mesh.RecalculateBounds();

                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = used.ToArray();

                if (chunk.colliderVertices.Count == 0)
                    continue;
                var colliderMesh = new Mesh { name = go.name + " Collider", hideFlags = HideFlags.DontSave };
                if (chunk.colliderVertices.Count > 65000)
                    colliderMesh.indexFormat = IndexFormat.UInt32;
                colliderMesh.SetVertices(chunk.colliderVertices);
                colliderMesh.SetTriangles(chunk.colliderTriangles, 0);
                go.AddComponent<MeshCollider>().sharedMesh = colliderMesh;
            }
        }
    }

    // ---- Geometry helpers ----

    static Vector2 K(Vector2 km) => new Vector2((km.x - 4f) * 1000f, (4f - km.y) * 1000f);
    static Vector2 K(float x, float y) => K(new Vector2(x, y));

    static Vector2[] ToWorld(Vector2[] km)
    {
        var result = new Vector2[km.Length];
        for (int i = 0; i < km.Length; i++)
            result[i] = K(km[i]);
        return result;
    }

    static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
    static Vector2 Right(Vector2 dir) => new Vector2(dir.y, -dir.x);
    static float Yaw(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
    static Vector2 FromYaw(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
    static int Mod(int a, int b) => ((a % b) + b) % b;

    float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);
    int Tower1() => Tower0 + 1;

    // Direction at point i; closed polylines repeat their first point at the end.
    static Vector2 Dir(List<Vector2> points, int i, bool closed)
    {
        int n = points.Count;
        Vector2 previous, next;
        if (closed)
        {
            previous = i == 0 ? points[n - 2] : points[i - 1];
            next = i == n - 1 ? points[1] : points[i + 1];
        }
        else
        {
            previous = points[Mathf.Max(i - 1, 0)];
            next = points[Mathf.Min(i + 1, n - 1)];
        }
        return (next - previous).normalized;
    }

    static List<Vector2> Smooth(Vector2[] points, bool closed, float step)
    {
        var result = new List<Vector2>();
        int n = points.Length;
        int spans = closed ? n : n - 1;
        for (int i = 0; i < spans; i++)
        {
            Vector2 p0 = points[closed ? (i - 1 + n) % n : Mathf.Max(i - 1, 0)];
            Vector2 p1 = points[i];
            Vector2 p2 = points[(i + 1) % n];
            Vector2 p3 = points[closed ? (i + 2) % n : Mathf.Min(i + 2, n - 1)];
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(p1, p2) / step));
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                float t2 = t * t, t3 = t2 * t;
                result.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                    + (3f * p1 - p0 - 3f * p2 + p3) * t3));
            }
        }
        result.Add(closed ? result[0] : points[n - 1]);
        return result;
    }

    static Vector2 ClosestPoint(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.sqrMagnitude;
        if (lengthSquared < 1e-6f)
            return a;
        return a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSquared);
    }

    static float DistanceToPolyline(List<Vector2> points, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < points.Count - 1; i++)
            best = Mathf.Min(best, (ClosestPoint(points[i], points[i + 1], p) - p).sqrMagnitude);
        return Mathf.Sqrt(best);
    }

    static bool InsidePolygon(List<Vector2> polygon, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            Vector2 a = polygon[i], b = polygon[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }
}
