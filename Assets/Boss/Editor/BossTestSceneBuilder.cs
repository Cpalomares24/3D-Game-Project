using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Editor menu that sets up everything the boss needs in one click:
//   Tools > Boss > Build Test Scene
// It creates the Sentinel materials, Animator Controller, boss prefab,
// and the BossTest scene with a placeholder player, camera and baked NavMesh.
// Running it again rebuilds everything from scratch.
public static class BossTestSceneBuilder
{
    private const string ModelPath = "Assets/Boss/Models/Sentinel.fbx";
    private const string MaterialFolder = "Assets/Boss/Materials";
    private const string AnimationFolder = "Assets/Boss/Animation";
    private const string PrefabFolder = "Assets/Boss/Prefabs";
    private const string ControllerPath = AnimationFolder + "/SentinelAnimator.controller";
    private const string PrefabPath = PrefabFolder + "/SentinelBoss.prefab";
    private const string ScenePath = "Assets/Scenes/BossTest.unity";
    private const string NavMeshPath = "Assets/Scenes/BossTest/NavMesh-BossTest.asset";

    private const float BossMaxHealth = 500f;
    private const float PlayerMaxHealth = 100f;
    private const float ArenaRadius = 15f;

    [MenuItem("Tools/Boss/Build Test Scene")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder("Assets/Boss", "Materials");
        EnsureFolder("Assets/Boss", "Animation");
        EnsureFolder("Assets/Boss", "Prefabs");
        EnsureFolder("Assets/Scenes", "BossTest");

        SetupMaterials();
        AnimatorController controller = BuildAnimatorController();
        GameObject bossPrefab = BuildBossPrefab(controller);
        BuildScene(bossPrefab);

        Debug.Log("Boss test scene built: " + ScenePath);
    }

    // ------------------------------------------------------------ materials

    private static void SetupMaterials()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);

        Remap(importer, "Sentinel_Hull", CreateLit("Sentinel_Hull", new Color(0.07f, 0.08f, 0.1f), 0.85f, 0.65f));
        Remap(importer, "Sentinel_Trim", CreateLit("Sentinel_Trim", new Color(0.3f, 0.32f, 0.36f), 0.9f, 0.7f));
        Remap(importer, "Sentinel_Core", CreateLit("Sentinel_Core", new Color(1f, 0.3f, 0.05f), 0f, 0.5f,
            new Color(1f, 0.25f, 0.04f) * 6f));
        Remap(importer, "Sentinel_Glow", CreateLit("Sentinel_Glow", new Color(1f, 0.45f, 0.1f), 0f, 0.5f,
            new Color(1f, 0.4f, 0.08f) * 3f));

        importer.SaveAndReimport();
    }

    private static Material CreateLit(string name, Color baseColor, float metallic, float smoothness,
        Color? emission = null)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", baseColor);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);

        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.Value);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Remap(ModelImporter importer, string sourceName, Material material)
    {
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceName), material);
    }

    // ------------------------------------------------------------ animator

    private static AnimatorController BuildAnimatorController()
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToArray();

        // States are played directly from BossController by name, so no transitions are needed.
        foreach (AnimationClip clip in clips)
        {
            string stateName = clip.name.Split('|').Last();
            AnimatorState state = machine.AddState(stateName);
            state.motion = clip;
            if (stateName == "Idle")
                machine.defaultState = state;
        }

        AssetDatabase.SaveAssets();
        return controller;
    }

    // ------------------------------------------------------------ prefab

    private static GameObject BuildBossPrefab(AnimatorController controller)
    {
        var root = new GameObject("SentinelBoss");

        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
        model.name = "Sentinel";
        model.transform.SetParent(root.transform, false);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        // Point light in the core: glows with the core and counts as a second light type.
        Transform core = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Core");
        var lightObject = new GameObject("CoreLight");
        lightObject.transform.SetParent(core != null ? core : model.transform, false);
        if (core == null)
            lightObject.transform.localPosition = new Vector3(0f, 3f, 0f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.35f, 0.1f);
        light.range = 9f;
        light.intensity = 6f;

        Bounds bounds = CalculateBounds(model);
        Debug.Log($"Sentinel size in Unity: {bounds.size} (expected about 5.6 x 4.3 x 3.2)");

        var collider = root.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 2.6f, 0f);
        collider.height = 4.4f;
        collider.radius = 1.4f;

        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 1.6f;
        agent.height = 4.5f;
        agent.acceleration = 12f;

        var health = root.AddComponent<Health>();
        SetFloat(health, "maxHealth", BossMaxHealth);

        var boss = root.AddComponent<BossController>();
        SetFloat(boss, "arenaRadius", ArenaRadius);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------ scene

    private static void BuildScene(GameObject bossPrefab)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Sun light
        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Arena floor with a baked NavMesh
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "ArenaFloor";
        floor.transform.localScale = new Vector3(5f, 1f, 5f);
        floor.GetComponent<Renderer>().sharedMaterial =
            CreateLit("BossTest_Floor", new Color(0.22f, 0.23f, 0.25f), 0f, 0.2f);

        var surface = floor.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset(NavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);

        // Boss in the middle of the arena
        var boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, scene);
        boss.transform.position = Vector3.zero;
        boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        // Placeholder player
        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "TestPlayer";
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 1f, -10f);
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
        player.AddComponent<CharacterController>();
        player.GetComponent<Renderer>().sharedMaterial =
            CreateLit("BossTest_Player", new Color(0.2f, 0.55f, 1f), 0f, 0.5f);
        var playerHealth = player.AddComponent<Health>();
        SetFloat(playerHealth, "maxHealth", PlayerMaxHealth);
        var testPlayer = player.AddComponent<BossTestPlayer>();
        SetObject(testPlayer, "bossHealth", boss.GetComponent<Health>());

        // Camera
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 14f, -24f);
        cameraObject.transform.LookAt(Vector3.zero);
        var follow = cameraObject.AddComponent<BossTestCamera>();
        SetObject(follow, "player", player.transform);
        SetObject(follow, "boss", boss.transform);

        // Debug readout
        var hud = new GameObject("BossTestHUD").AddComponent<BossTestHUD>();
        SetObject(hud, "playerHealth", playerHealth);
        SetObject(hud, "boss", boss.GetComponent<BossController>());

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------ helpers

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            AssetDatabase.CreateFolder(parent, name);
    }

    private static Bounds CalculateBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(obj.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    private static void SetFloat(Object target, string property, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObject(Object target, string property, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
