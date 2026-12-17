using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Tools > Enemies > Build Skeleton
// Sets up the skeleton's material, animations and prefab, plus the SkeletonTest scene.
// Safe to run again, it rebuilds everything (so tune the stats here).
// The prefab is a variant of BasicEnemy, so it works in any WaveSpawner's Enemy Prefab slot.
public static class SkeletonBuilder
{
    private const string Folder = "Assets/Enemies/Skeleton/";
    private const string ModelPath = Folder + "Models/Skeleton.fbx";

    // a slower, harder hitter than the Ember Whelp, with the reach of its sword
    private static readonly EnemyBuildTools.Stats Stats = new EnemyBuildTools.Stats
    {
        health = 70f, speed = 3f, damage = 14f, cooldown = 1.8f,
        stoppingDistance = 1.7f, attackRange = 2.6f,
        attackState = "Attack", attackTime = 0.75f, runAnimationSpeed = 2.6f, healthBarHeight = 1.95f,
    };

    [MenuItem("Tools/Enemies/Build Skeleton")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();
        Material material = EnemyBuildTools.LitMaterial(Folder + "Skeleton.mat", Color.white, 0.15f);
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Models/Textures/Skeleton_Albedo.png"));
        EnemyBuildTools.SetUpModel(ModelPath, material);
        var controller = EnemyBuildTools.BuildAnimator(ModelPath, Folder + "SkeletonAnimator.controller");
        GameObject skeleton = EnemyBuildTools.StartEnemy("Skeleton", ModelPath, controller, Stats);

        // wide enough to cover the oversized skull
        var capsule = skeleton.GetComponent<CapsuleCollider>();
        capsule.radius = 0.36f;
        capsule.height = 1.7f;
        capsule.center = new Vector3(0f, 0.85f, 0.15f);
        var agent = skeleton.GetComponent<NavMeshAgent>();
        agent.radius = 0.4f;
        agent.height = 1.7f;

        EnemyBuildTools.BuildTestScene(EnemyBuildTools.SavePrefab(skeleton, Folder + "Skeleton.prefab"), "SkeletonTest");
        Debug.Log("Skeleton built");
    }
}
