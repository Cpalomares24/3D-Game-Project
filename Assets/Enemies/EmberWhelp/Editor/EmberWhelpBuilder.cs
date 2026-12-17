using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Tools > Enemies > Build Ember Whelp
// Sets up the whelp's material, animations and prefab, plus the WhelpTest scene.
// Safe to run again, it rebuilds everything (so tune the stats here).
// The prefab is a variant of BasicEnemy, so it works in any WaveSpawner's Enemy Prefab slot.
public static class EmberWhelpBuilder
{
    private const string Folder = "Assets/Enemies/EmberWhelp/";
    private const string ModelPath = Folder + "Models/EmberWhelp.fbx";
    private const string TexturePath = Folder + "Models/Textures/EmberWhelp_";

    // faster and weaker than BasicEnemy (100 health, speed 3.5, 10 damage every 1.5s)
    private static readonly EnemyBuildTools.Stats Stats = new EnemyBuildTools.Stats
    {
        health = 40f, speed = 5.5f, damage = 6f, cooldown = 1f,
        stoppingDistance = 1.85f, attackRange = 2.5f,
        attackState = "Bite", attackTime = 0.6f, runAnimationSpeed = 4.5f, healthBarHeight = 1.5f,
    };

    [MenuItem("Tools/Enemies/Build Ember Whelp")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();
        EnemyBuildTools.SetUpModel(ModelPath, SetUpMaterial());
        var controller = EnemyBuildTools.BuildAnimator(ModelPath, Folder + "EmberWhelpAnimator.controller");
        GameObject whelp = EnemyBuildTools.StartEnemy("EmberWhelp", ModelPath, controller, Stats);

        // lies along the body, roomy enough that arrows don't feel unfair
        var capsule = whelp.GetComponent<CapsuleCollider>();
        capsule.direction = 2;
        capsule.radius = 0.42f;
        capsule.height = 1.7f;
        capsule.center = new Vector3(0f, 0.58f, 0.1f);
        var agent = whelp.GetComponent<NavMeshAgent>();
        agent.radius = 0.4f;
        agent.height = 1.1f;

        EnemyBuildTools.BuildTestScene(EnemyBuildTools.SavePrefab(whelp, Folder + "EmberWhelp.prefab"), "WhelpTest");
        Debug.Log("Ember Whelp built");
    }

    private static Material SetUpMaterial()
    {
        var normalImporter = (TextureImporter)AssetImporter.GetAtPath(TexturePath + "Normal.png");
        if (normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        Material mat = EnemyBuildTools.LitMaterial(Folder + "EmberWhelp.mat", Color.white, 0.5f);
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
}
