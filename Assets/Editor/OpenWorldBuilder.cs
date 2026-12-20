using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds Assets/Scenes/OpenWorld.unity: the generated 8 x 8 km map plus the taxi, camera,
// fares, zombies and blood. The old GreyboxCity scene is left as it is.
public static class OpenWorldBuilder
{
    const string ScenePath = "Assets/Scenes/OpenWorld.unity";
    const string ZombiePrefabPath = "Assets/Prefabs/Zombie.prefab";

    [MenuItem("Ultra Taxi/Build Open World Scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var world = new GameObject("OpenWorld").AddComponent<OpenWorld>();
        AssignMaterials(world);
        world.Regenerate();

        var taxi = GreyboxCityBuilder.BuildTaxi();
        taxi.SetPositionAndRotation(world.SpawnPoint, world.SpawnRotation);

        var camera = Camera.main;
        camera.farClipPlane = 1500f;
        camera.gameObject.AddComponent<FollowCamera>().target = taxi;
        camera.transform.position = taxi.position + taxi.rotation * new Vector3(0f, 3.6f, -8.5f);
        camera.transform.LookAt(taxi.position + Vector3.up * 1.2f);

        GreyboxCityBuilder.BuildFareSystem();
        Object.FindAnyObjectByType<FareManager>().world = world;

        var spawner = new GameObject("ZombieSpawner").AddComponent<ZombieSpawner>();
        spawner.zombiePrefab = AssetDatabase.LoadAssetAtPath<ZombieController>(ZombiePrefabPath);
        spawner.taxi = taxi;
        spawner.world = world;

        ZombieBuilder.AddTaxiBlood();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();
        AssetDatabase.SaveAssets();
    }

    // Re-applies the material list to the world in the open scene, e.g. after adding a slot.
    [MenuItem("Ultra Taxi/Refresh Open World Materials")]
    public static void RefreshMaterials()
    {
        var world = Object.FindAnyObjectByType<OpenWorld>();
        if (world == null)
            return;
        AssignMaterials(world);
        world.Regenerate();
        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
    }

    static void AssignMaterials(OpenWorld world)
    {
        var specs = OpenWorld.MaterialSpecs;
        var materials = new Material[specs.Length];
        for (int i = 0; i < specs.Length; i++)
            materials[i] = GreyboxCityBuilder.Mat(specs[i].name, specs[i].color);

        var water = materials[11];
        water.SetFloat("_Smoothness", 0.85f);
        EditorUtility.SetDirty(water);

        world.materials = materials;
        EditorUtility.SetDirty(world);
    }

    static void AddToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == ScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
