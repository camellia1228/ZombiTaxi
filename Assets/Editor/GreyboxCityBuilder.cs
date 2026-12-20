using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the placeholder city and taxi. Rerunning overwrites Assets/Scenes/GreyboxCity.unity.
public static class GreyboxCityBuilder
{
    const string ScenePath = "Assets/Scenes/GreyboxCity.unity";
    const string MaterialFolder = "Assets/Materials/Greybox";

    const int BlocksPerSide = 6;
    const float BlockSize = 40f;
    const float RoadWidth = 14f;
    const float Pitch = BlockSize + RoadWidth;
    const int Seed = 4560;

    static readonly Color[] BuildingColors =
    {
        new Color(0.82f, 0.76f, 0.66f),
        new Color(0.66f, 0.72f, 0.78f),
        new Color(0.78f, 0.58f, 0.52f),
        new Color(0.58f, 0.68f, 0.62f),
        new Color(0.72f, 0.70f, 0.74f),
    };

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    [MenuItem("Ultra Taxi/Rebuild Greybox City")]
    public static void Build()
    {
        Materials.Clear();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var city = new GameObject("City").transform;
        BuildGround(city);
        BuildRoadLines(city);
        BuildBlocks(city);
        BuildBoundary(city);

        var taxi = BuildTaxi();
        var camera = Camera.main;
        camera.gameObject.AddComponent<FollowCamera>().target = taxi;
        camera.transform.position = taxi.position + new Vector3(0f, 3.6f, -8.5f);
        camera.transform.LookAt(taxi.position + Vector3.up * 1.2f);

        BuildFareSystem();
        ZombieBuilder.AddSpawner();
        ZombieBuilder.AddTaxiBlood();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    // Adds or replaces only the fare objects, leaving the rest of the open scene untouched.
    [MenuItem("Ultra Taxi/Rebuild Fare System")]
    public static void RebuildFareSystem()
    {
        Materials.Clear();
        BuildFareSystem();

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
    }

    internal static void BuildFareSystem()
    {
        var existing = GameObject.Find("FareSystem");
        if (existing != null)
            Object.DestroyImmediate(existing);

        var root = new GameObject("FareSystem");
        var fares = root.AddComponent<FareManager>();
        fares.taxi = Object.FindAnyObjectByType<TaxiController>();
        fares.pickupMarker = BuildMarker("PickupMarker", root.transform, Mat("MarkerPickup", new Color(0.3f, 0.85f, 0.4f)));
        fares.dropoffMarker = BuildMarker("DropoffMarker", root.transform, Mat("MarkerDropoff", new Color(0.3f, 0.55f, 0.95f)));
        fares.passenger = BuildPassenger(root.transform);
        fares.arrow = BuildArrow(root.transform);
    }

    static Transform BuildMarker(string name, Transform parent, Material material)
    {
        var marker = new GameObject(name).transform;
        marker.SetParent(parent, false);
        Box("Zone", marker, new Vector3(0f, 0.04f, 0f), new Vector3(8f, 0.06f, 8f), material, false);
        Box("Beam", marker, new Vector3(0f, 30f, 0f), new Vector3(0.6f, 60f, 0.6f), material, false);
        return marker;
    }

    static Transform BuildPassenger(Transform parent)
    {
        var passenger = new GameObject("Passenger").transform;
        passenger.SetParent(parent, false);
        Box("Body", passenger, new Vector3(0f, 0.8f, 0f), new Vector3(0.7f, 1.3f, 0.45f),
            Mat("PassengerCoat", new Color(0.75f, 0.25f, 0.3f)), false);
        Box("Head", passenger, new Vector3(0f, 1.75f, 0f), new Vector3(0.55f, 0.55f, 0.55f),
            Mat("PassengerSkin", new Color(0.9f, 0.75f, 0.6f)), false);
        return passenger;
    }

    static Transform BuildArrow(Transform parent)
    {
        var material = Mat("GuideArrow", new Color(1f, 0.95f, 0.3f));
        var arrow = new GameObject("GuideArrow").transform;
        arrow.SetParent(parent, false);
        Box("Shaft", arrow, new Vector3(0f, 0f, -0.3f), new Vector3(0.3f, 0.15f, 1.2f), material, false);

        var head = Box("Head", arrow, new Vector3(0f, 0f, 0.4f), new Vector3(0.75f, 0.15f, 0.75f), material, false);
        head.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        return arrow;
    }

    static void BuildGround(Transform parent)
    {
        float size = BlocksPerSide * Pitch + 60f;
        Box("Ground", parent, new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size),
            Mat("Asphalt", new Color(0.24f, 0.24f, 0.26f)), true);
    }

    static void BuildRoadLines(Transform parent)
    {
        int half = BlocksPerSide / 2;
        float length = BlocksPerSide * Pitch;
        var line = Mat("RoadLine", new Color(0.9f, 0.8f, 0.35f));

        for (int i = -half; i <= half; i++)
        {
            float offset = i * Pitch;
            Box("LineZ", parent, new Vector3(offset, 0f, 0f), new Vector3(0.25f, 0.04f, length), line, false);
            Box("LineX", parent, new Vector3(0f, 0f, offset), new Vector3(length, 0.04f, 0.25f), line, false);
        }
    }

    static void BuildBlocks(Transform parent)
    {
        var random = new System.Random(Seed);
        int half = BlocksPerSide / 2;
        var sidewalk = Mat("Sidewalk", new Color(0.55f, 0.55f, 0.53f));

        for (int x = -half; x < half; x++)
        {
            for (int z = -half; z < half; z++)
            {
                var center = new Vector3((x + 0.5f) * Pitch, 0f, (z + 0.5f) * Pitch);
                Box("Sidewalk", parent, center + Vector3.up * 0.075f,
                    new Vector3(BlockSize, 0.15f, BlockSize), sidewalk, false);

                // One empty block next to the spawn point for practicing drifts.
                if (x == 0 && z == 0)
                    continue;

                BuildLots(parent, center, random);
            }
        }
    }

    static void BuildLots(Transform parent, Vector3 center, System.Random random)
    {
        const float lotOffset = 10f;

        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                if (random.NextDouble() < 0.15)
                    continue;

                float width = Range(random, 11f, 16f);
                float depth = Range(random, 11f, 16f);
                float height = Range(random, 7f, 32f);
                int colorIndex = random.Next(BuildingColors.Length);

                var position = center + new Vector3(x * lotOffset, height * 0.5f, z * lotOffset);
                Box("Building", parent, position, new Vector3(width, height, depth),
                    Mat($"Building{colorIndex}", BuildingColors[colorIndex]), true);
            }
        }
    }

    static void BuildBoundary(Transform parent)
    {
        float extent = BlocksPerSide * Pitch * 0.5f + 10f;
        float length = extent * 2f + 4f;
        var wall = Mat("Boundary", new Color(0.4f, 0.42f, 0.45f));

        Box("Wall", parent, new Vector3(extent, 2f, 0f), new Vector3(2f, 4f, length), wall, true);
        Box("Wall", parent, new Vector3(-extent, 2f, 0f), new Vector3(2f, 4f, length), wall, true);
        Box("Wall", parent, new Vector3(0f, 2f, extent), new Vector3(length, 4f, 2f), wall, true);
        Box("Wall", parent, new Vector3(0f, 2f, -extent), new Vector3(length, 4f, 2f), wall, true);
    }

    internal static Transform BuildTaxi()
    {
        var root = new GameObject("Taxi");
        root.transform.position = new Vector3(0f, 0.05f, 0f);

        var body = root.AddComponent<Rigidbody>();
        body.mass = 1200f;
        body.linearDamping = 0f;
        body.angularDamping = 0f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.5f, 0f);
        collider.size = new Vector3(1.9f, 1f, 4.2f);
        collider.sharedMaterial = SlipperyPhysics();

        root.AddComponent<TaxiController>();

        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);

        var paint = Mat("TaxiYellow", new Color(0.95f, 0.72f, 0.1f));
        var glass = Mat("TaxiGlass", new Color(0.2f, 0.28f, 0.34f));
        var tyre = Mat("TaxiTyre", new Color(0.08f, 0.08f, 0.09f));
        var sign = Mat("TaxiSign", new Color(0.95f, 0.95f, 0.9f));

        Box("Body", visual, new Vector3(0f, 0.75f, 0f), new Vector3(1.9f, 0.7f, 4.2f), paint, false);
        Box("Cabin", visual, new Vector3(0f, 1.4f, -0.2f), new Vector3(1.7f, 0.6f, 2.2f), glass, false);
        Box("Roof", visual, new Vector3(0f, 1.74f, -0.2f), new Vector3(1.75f, 0.08f, 2.25f), paint, false);
        Box("RoofSign", visual, new Vector3(0f, 1.92f, -0.2f), new Vector3(0.8f, 0.28f, 0.35f), sign, false);

        const float wheelX = 0.98f;
        const float wheelZ = 1.35f;
        foreach (var x in new[] { -wheelX, wheelX })
        {
            foreach (var z in new[] { -wheelZ, wheelZ })
                Box("Wheel", visual, new Vector3(x, 0.35f, z), new Vector3(0.3f, 0.7f, 0.7f), tyre, false);
        }

        return root.transform;
    }

    static PhysicsMaterial SlipperyPhysics()
    {
        const string path = MaterialFolder + "/TaxiSlippery.physicMaterial";
        EnsureMaterialFolder();

        var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (material != null)
            return material;

        // Zero friction lets the taxi slide along walls instead of sticking to them.
        material = new PhysicsMaterial("TaxiSlippery")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0.1f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
        };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    internal static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale,
        Material material, bool solid)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;

        if (!solid)
            Object.DestroyImmediate(box.GetComponent<BoxCollider>());

        return box;
    }

    internal static Material Mat(string name, Color color)
    {
        if (Materials.TryGetValue(name, out var cached))
            return cached;

        EnsureMaterialFolder();
        string path = $"{MaterialFolder}/{name}.mat";

        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        EditorUtility.SetDirty(material);
        Materials[name] = material;
        return material;
    }

    static void EnsureMaterialFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "Greybox");
    }

    static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
