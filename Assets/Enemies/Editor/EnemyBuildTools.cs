using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Shared steps for the enemy builders (Ember Whelp, Skeleton): model import, animator,
// a prefab based on BasicEnemy, and a small test scene with a WaveSpawner.
public static class EnemyBuildTools
{
    private const string BasicEnemyPath = "Assets/Enemies/Prefabs/BasicEnemy.prefab";

    public struct Stats
    {
        public float health, speed, damage, cooldown, stoppingDistance, attackRange;
        public float runAnimationSpeed, attackTime, healthBarHeight;
        public string attackState;
    }

    internal static void SetUpModel(string modelPath, Material material)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), material);
        importer.SaveAndReimport();

        // Blender names the clips "SomeRig|Idle", keep just "Idle"
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.name.Split('|').Last();
            clip.loopTime = clip.name == "Idle" || clip.name == "Run";
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    // one state per clip, EnemyVisuals plays them by name
    internal static AnimatorController BuildAnimator(string modelPath, string controllerPath)
    {
        AssetDatabase.DeleteAsset(controllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>())
        {
            if (clip.name.StartsWith("__preview__"))
                continue;
            AnimatorState state = machine.AddState(clip.name);
            state.motion = clip;
            if (clip.name == "Idle")
                machine.defaultState = state;
        }
        AssetDatabase.SaveAssets();
        return controller;
    }

    // Starts a variant of BasicEnemy with its capsule swapped for the model. The builder
    // adjusts the collider and agent size on it, then saves it with SavePrefab.
    internal static GameObject StartEnemy(string name, string modelPath, AnimatorController controller, Stats stats)
    {
        var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BasicEnemyPath));
        root.name = name;
        root.transform.position = Vector3.zero;

        Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(root.GetComponent<MeshFilter>());
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        if (!model.TryGetComponent(out Animator animator))
            animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        var agent = root.GetComponent<NavMeshAgent>();
        agent.baseOffset = -0.07f;   // origin is at its feet, and the NavMesh sits a little above the floor
        agent.acceleration = 30f;
        agent.angularSpeed = 540f;

        SetFloat(root.GetComponent<Health>(), "maxHealth", stats.health);
        SetFloat(root.GetComponent<EnemyAI>(), "moveSpeed", stats.speed);
        SetFloat(root.GetComponent<EnemyAI>(), "stoppingDistance", stats.stoppingDistance);
        SetFloat(root.GetComponent<EnemyAttack>(), "attackDamage", stats.damage);
        SetFloat(root.GetComponent<EnemyAttack>(), "attackCooldown", stats.cooldown);
        SetFloat(root.GetComponent<EnemyAttack>(), "attackRange", stats.attackRange);

        var visuals = root.AddComponent<EnemyVisuals>();
        SetObject(visuals, "animator", animator);
        SetFloat(visuals, "runAnimationSpeed", stats.runAnimationSpeed);
        SetFloat(visuals, "attackTime", stats.attackTime);
        var settings = new SerializedObject(visuals);
        settings.FindProperty("attackState").stringValue = stats.attackState;
        settings.ApplyModifiedPropertiesWithoutUndo();

        Transform bar = root.GetComponentInChildren<Canvas>(true).transform;
        bar.parent.position += Vector3.up * (stats.healthBarHeight - bar.position.y);
        return root;
    }

    internal static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        AudioSetup.Run();   // the new prefab needs its sounds back
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------ test scene

    internal static void BuildTestScene(GameObject enemy, string sceneName)
    {
        string folder = "Assets/Scenes/" + sceneName;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.4f, 0.36f, 0.36f);

        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = Vector3.one * 4f;
        floor.GetComponent<Renderer>().sharedMaterial =
            LitMaterial(folder + "/Floor.mat", new Color(0.25f, 0.22f, 0.21f), 0.1f);
        var surface = floor.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset(folder + "/NavMesh.asset");
        AssetDatabase.CreateAsset(surface.navMeshData, folder + "/NavMesh.asset");

        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "TestPlayer";
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 1f, 0f);
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
        player.AddComponent<CharacterController>();
        player.GetComponent<Renderer>().sharedMaterial =
            LitMaterial(folder + "/Player.mat", new Color(0.2f, 0.55f, 1f), 0.4f);
        var playerHealth = player.AddComponent<Health>();
        player.AddComponent<BossTestPlayer>();

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 9f, -9f);
        cameraObject.transform.LookAt(player.transform);
        var follow = cameraObject.AddComponent<BossTestCamera>();
        SetObject(follow, "player", player.transform);
        var followSettings = new SerializedObject(follow);
        followSettings.FindProperty("offset").vector3Value = new Vector3(0f, 8f, -9f);
        followSettings.ApplyModifiedPropertiesWithoutUndo();

        SetObject(new GameObject("HUD").AddComponent<BossTestHUD>(), "playerHealth", playerHealth);

        var spawner = new GameObject("EnemySpawner").AddComponent<WaveSpawner>();
        SetObject(spawner, "enemyPrefab", enemy);
        SetObject(spawner, "playerTarget", playerHealth);
        SetObject(spawner, "enemyContainer", new GameObject("Enemies").transform);
        SetObject(spawner, "targetRegistry", new GameObject("TargetRegistry").AddComponent<EnemyTargetRegistry>());
        new GameObject("StartWaves").AddComponent<EnemyTestStarter>();

        EditorSceneManager.SaveScene(scene, folder + ".unity");
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------ helpers

    internal static Material LitMaterial(string path, Color color, float smoothness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    internal static void SetFloat(Object target, string property, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void SetObject(Object target, string property, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
