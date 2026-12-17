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

// Tools > Enemies > Build Ember Whelp
// Sets up the whelp's material, animations and prefab, plus a small test scene with a
// WaveSpawner. Safe to run again, it rebuilds everything (so tune the stats here).
// The prefab is a variant of BasicEnemy, so it works in any WaveSpawner's Enemy Prefab slot.
public static class EmberWhelpBuilder
{
    private const string Folder = "Assets/Enemies/EmberWhelp/";
    private const string ModelPath = Folder + "Models/EmberWhelp.fbx";
    private const string TexturePath = Folder + "Models/Textures/EmberWhelp_";
    private const string MaterialPath = Folder + "EmberWhelp.mat";
    private const string ControllerPath = Folder + "EmberWhelpAnimator.controller";
    private const string PrefabPath = Folder + "EmberWhelp.prefab";
    private const string BasicEnemyPath = "Assets/Enemies/Prefabs/BasicEnemy.prefab";
    private const string ScenePath = "Assets/Scenes/WhelpTest.unity";
    private const string SceneFolder = "Assets/Scenes/WhelpTest";

    // faster and weaker than BasicEnemy (100 health, speed 3.5, 10 damage every 1.5s)
    private const float MaxHealth = 40f;
    private const float MoveSpeed = 5.5f;
    private const float Damage = 6f;
    private const float AttackCooldown = 1f;

    [MenuItem("Tools/Enemies/Build Ember Whelp")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();
        SetUpModel(SetUpMaterial());
        GameObject prefab = BuildPrefab(BuildAnimator());
        BuildTestScene(prefab);
        Debug.Log("Ember Whelp built: " + PrefabPath);
    }

    private static Material SetUpMaterial()
    {
        var normalImporter = (TextureImporter)AssetImporter.GetAtPath(TexturePath + "Normal.png");
        if (normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        Material mat = LitMaterial(MaterialPath, Color.white, 0.5f);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "Albedo.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "Normal.png"));
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "Emission.png"));
        mat.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.2f) * 2f);   // above 1 so bloom picks it up
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static void SetUpModel(Material material)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "EmberWhelp"), material);
        importer.SaveAndReimport();

        // Blender names the clips "WhelpRig|Idle", keep just "Idle"
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.name.Split('|').Last();
            clip.loopTime = clip.name == "Idle" || clip.name == "Run";
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    // one state per clip, EmberWhelpVisuals plays them by name
    private static AnimatorController BuildAnimator()
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>())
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

    private static GameObject BuildPrefab(AnimatorController controller)
    {
        var basicEnemy = AssetDatabase.LoadAssetAtPath<GameObject>(BasicEnemyPath);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(basicEnemy);
        root.name = "EmberWhelp";
        root.transform.position = Vector3.zero;

        // swap the capsule for the whelp model
        Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(root.GetComponent<MeshFilter>());
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        if (!model.TryGetComponent(out Animator animator))
            animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        // lies along the body, roomy enough that arrows don't feel unfair
        var capsule = root.GetComponent<CapsuleCollider>();
        capsule.direction = 2;
        capsule.radius = 0.42f;
        capsule.height = 1.7f;
        capsule.center = new Vector3(0f, 0.58f, 0.1f);

        var agent = root.GetComponent<NavMeshAgent>();
        agent.baseOffset = -0.07f;   // origin is at its feet, and the NavMesh sits a little above the floor
        agent.radius = 0.4f;
        agent.height = 1.1f;
        agent.acceleration = 30f;
        agent.angularSpeed = 540f;

        SetFloat(root.GetComponent<Health>(), "maxHealth", MaxHealth);
        SetFloat(root.GetComponent<EnemyAI>(), "moveSpeed", MoveSpeed);
        SetFloat(root.GetComponent<EnemyAI>(), "stoppingDistance", 1.85f);
        SetFloat(root.GetComponent<EnemyAttack>(), "attackDamage", Damage);
        SetFloat(root.GetComponent<EnemyAttack>(), "attackCooldown", AttackCooldown);
        SetObject(root.AddComponent<EmberWhelpVisuals>(), "animator", animator);

        // float the health bar just above the horns
        Transform bar = root.GetComponentInChildren<Canvas>(true).transform;
        bar.parent.position += Vector3.up * (1.5f - bar.position.y);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------ test scene

    private static void BuildTestScene(GameObject whelp)
    {
        Directory.CreateDirectory(SceneFolder);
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
            LitMaterial(SceneFolder + "/Floor.mat", new Color(0.25f, 0.22f, 0.21f), 0.1f);
        var surface = floor.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset(SceneFolder + "/NavMesh.asset");
        AssetDatabase.CreateAsset(surface.navMeshData, SceneFolder + "/NavMesh.asset");

        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "TestPlayer";
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 1f, 0f);
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
        player.AddComponent<CharacterController>();
        player.GetComponent<Renderer>().sharedMaterial =
            LitMaterial(SceneFolder + "/Player.mat", new Color(0.2f, 0.55f, 1f), 0.4f);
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

        var spawner = new GameObject("WhelpSpawner").AddComponent<WaveSpawner>();
        SetObject(spawner, "enemyPrefab", whelp);
        SetObject(spawner, "playerTarget", playerHealth);
        SetObject(spawner, "enemyContainer", new GameObject("Enemies").transform);
        SetObject(spawner, "targetRegistry", new GameObject("TargetRegistry").AddComponent<EnemyTargetRegistry>());
        new GameObject("StartWhelpWaves").AddComponent<WhelpTestStarter>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------ helpers

    private static Material LitMaterial(string path, Color color, float smoothness)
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
