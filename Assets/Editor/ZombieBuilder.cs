using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the zombie ragdoll prefab and adds a spawner to the open scene.
public static class ZombieBuilder
{
    const string PrefabFolder = "Assets/Prefabs";
    const string PrefabPath = PrefabFolder + "/Zombie.prefab";

    [MenuItem("Ultra Taxi/Rebuild Zombies")]
    public static void Rebuild()
    {
        AddSpawner();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Ultra Taxi/Rebuild Taxi Blood")]
    public static void RebuildTaxiBlood()
    {
        AddTaxiBlood();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
    }

    public static void AddTaxiBlood()
    {
        var taxi = Object.FindAnyObjectByType<TaxiController>();

        var oldSpray = taxi.transform.Find("BloodSpray");
        if (oldSpray != null)
            Object.DestroyImmediate(oldSpray.gameObject);
        if (taxi.TryGetComponent(out TaxiBlood oldBlood))
            Object.DestroyImmediate(oldBlood);

        var red = GreyboxCityBuilder.Mat("BloodRed", new Color(0.30f, 0.06f, 0.05f));
        var green = GreyboxCityBuilder.Mat("BloodGreen", new Color(0.33f, 0.40f, 0.14f));
        red.SetFloat("_Smoothness", 0.55f);
        green.SetFloat("_Smoothness", 0.55f);

        var blood = taxi.gameObject.AddComponent<TaxiBlood>();
        blood.redStain = red;
        blood.greenStain = green;
        blood.spray = BuildSpray(taxi.transform);
    }

    static ParticleSystem BuildSpray(Transform parent)
    {
        var holder = new GameObject("BloodSpray");
        holder.transform.SetParent(parent, false);

        var spray = holder.AddComponent<ParticleSystem>();
        spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = spray.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 1.6f;
        main.startSpeed = 0f;
        main.startSize = 0.14f;
        main.startRotation3D = true;
        main.gravityModifier = 1.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 4000;

        var emission = spray.emission;
        emission.enabled = false;
        var shape = spray.shape;
        shape.enabled = false;

        // Drops land and stop on the road instead of falling through it.
        var collision = spray.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.dampen = 0.9f;
        collision.bounce = 0.05f;
        collision.lifetimeLoss = 0f;

        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        renderer.sharedMaterial = ParticleMaterial();
        return spray;
    }

    static Material ParticleMaterial()
    {
        const string path = "Assets/Materials/Greybox/BloodParticle.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    public static void AddSpawner()
    {
        var prefab = BuildPrefab();

        var existing = GameObject.Find("ZombieSpawner");
        if (existing != null)
            Object.DestroyImmediate(existing);

        var spawner = new GameObject("ZombieSpawner").AddComponent<ZombieSpawner>();
        spawner.zombiePrefab = prefab;
        spawner.taxi = Object.FindAnyObjectByType<TaxiController>().transform;
    }

    static ZombieController BuildPrefab()
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        var skin = GreyboxCityBuilder.Mat("ZombieSkin", new Color(0.45f, 0.62f, 0.38f));
        var shirt = GreyboxCityBuilder.Mat("ZombieShirt", new Color(0.42f, 0.36f, 0.48f));
        var pants = GreyboxCityBuilder.Mat("ZombiePants", new Color(0.28f, 0.3f, 0.36f));

        var root = new GameObject("Zombie");
        var rootBody = root.AddComponent<Rigidbody>();
        rootBody.isKinematic = true;
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1f, 0f);
        trigger.size = new Vector3(1f, 2f, 1f);

        var rig = new GameObject("Rig").transform;
        rig.SetParent(root.transform, false);

        var body = Part("Body", rig, new Vector3(0f, 1.1f, 0f), new Vector3(0.7f, 0.8f, 0.4f), Vector3.zero, shirt, 40f);
        var head = Part("Head", rig, new Vector3(0f, 1.5f, 0f), new Vector3(0.45f, 0.45f, 0.45f), new Vector3(0f, 0.25f, 0f), skin, 8f);
        var leftArm = Part("LeftArm", rig, new Vector3(-0.47f, 1.45f, 0f), new Vector3(0.22f, 0.7f, 0.22f), new Vector3(0f, -0.35f, 0f), skin, 7f);
        var rightArm = Part("RightArm", rig, new Vector3(0.47f, 1.45f, 0f), new Vector3(0.22f, 0.7f, 0.22f), new Vector3(0f, -0.35f, 0f), skin, 7f);
        var leftLeg = Part("LeftLeg", rig, new Vector3(-0.18f, 0.7f, 0f), new Vector3(0.26f, 0.7f, 0.26f), new Vector3(0f, -0.35f, 0f), pants, 10f);
        var rightLeg = Part("RightLeg", rig, new Vector3(0.18f, 0.7f, 0f), new Vector3(0.26f, 0.7f, 0.26f), new Vector3(0f, -0.35f, 0f), pants, 10f);

        Joint(head, body, 30f, 20f);
        Joint(leftArm, body, 80f, 60f);
        Joint(rightArm, body, 80f, 60f);
        Joint(leftLeg, body, 60f, 25f);
        Joint(rightLeg, body, 60f, 25f);

        var zombie = root.AddComponent<ZombieController>();
        zombie.body = body;
        zombie.head = head;
        zombie.leftArm = leftArm;
        zombie.rightArm = rightArm;
        zombie.leftLeg = leftLeg;
        zombie.rightLeg = rightLeg;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ZombieController>();
    }

    // The part's own transform is the joint pivot (shoulder, hip, neck); the visible box hangs off it.
    static Rigidbody Part(string name, Transform parent, Vector3 pivot, Vector3 size, Vector3 boxOffset,
        Material material, float mass)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pivot;

        GreyboxCityBuilder.Box("Mesh", part.transform, boxOffset, size, material, true);

        var rigidbody = part.AddComponent<Rigidbody>();
        rigidbody.mass = mass;
        rigidbody.isKinematic = true;
        return rigidbody;
    }

    static void Joint(Rigidbody part, Rigidbody connectedTo, float swing, float twist)
    {
        var joint = part.gameObject.AddComponent<CharacterJoint>();
        joint.connectedBody = connectedTo;
        joint.anchor = Vector3.zero;
        joint.axis = Vector3.right;
        joint.swingAxis = Vector3.forward;
        joint.lowTwistLimit = new SoftJointLimit { limit = -twist };
        joint.highTwistLimit = new SoftJointLimit { limit = twist };
        joint.swing1Limit = new SoftJointLimit { limit = swing };
        joint.swing2Limit = new SoftJointLimit { limit = swing * 0.5f };
        joint.enableProjection = true;
    }
}
