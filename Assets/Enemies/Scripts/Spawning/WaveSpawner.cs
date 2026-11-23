
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Controls enemy wave spawning for the test arena.
// Each wave spawns more enemies than the previous one.
// Enemies are assigned a target when spawned, and the next
// wave begins only after all enemies have been defeated.
public class WaveSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private Health playerTarget;
    [SerializeField] private Transform enemyContainer;
    [Tooltip("Temporary capture point used to test enemy targeting.")]
    [SerializeField] private Health objectiveTarget;

    // The target currently assigned to spawned enemies.
    private Health currentEnemyTarget;


    [Header("Wave Settings")]
    [SerializeField] private int totalWaves = 3;
    [SerializeField] private int startingEnemies = 2;
    [SerializeField] private int enemiesAddedPerWave = 1;
    [SerializeField] private float spawnInterval = 1f;
    [SerializeField] private float timeBetweenWaves = 3f;

    [Header("Spawn Area")]
    [SerializeField] private float spawnRadius = 12f;
    [SerializeField] private float minimumSpawnDistance = 5f;

    // Tracks the current wave and how many spawned enemies remain alive.
    private int currentWave;
    private int enemiesAlive;

    // Runs the wave sequence automatically when the scene starts.
    // A coroutine allows us to wait between spawns and waves
    // without freezing the rest of the game.
    private IEnumerator Start()
    {
        // Check that the necessary objects have been assigned.
        if (enemyPrefab == null ||
            playerTarget == null ||
            enemyContainer == null)
        {
            Debug.LogError(
                "WaveSpawner: Missing required references!"
            );
            yield break;
        }

        // Make sure the prefab contains everything needed
        // for navigation, attacking, and tracking enemy deaths.
        if (enemyPrefab.GetComponent<NavMeshAgent>() == null ||
            enemyPrefab.GetComponent<EnemyAI>() == null ||
            enemyPrefab.GetComponent<EnemyAttack>() == null ||
            enemyPrefab.GetComponent<Health>() == null)
        {
            Debug.LogError(
                "WaveSpawner: Enemy prefab is missing components!"
            );
            yield break;
        }


        // Enemies initially attack the player until a different
        // target is assigned by the game or our testing controls.
        currentEnemyTarget = playerTarget;

        // Go through each wave until they are all completed
        // or the player is defeated.
        for (int wave = 1; wave <= totalWaves; wave++)
        {
            if (playerTarget.IsDead)
                yield break;

            currentWave = wave;

            // Increase the enemy count each wave.
            // With the default settings:
            // Wave 1 = 2 enemies, Wave 2 = 3, Wave 3 = 4.
            int enemyCount = startingEnemies +
                (wave - 1) * enemiesAddedPerWave;

            // Spawn the enemies for this wave one at a time.
            yield return StartCoroutine(SpawnWave(enemyCount));

            // Wait until all enemies have been defeated
            // or the player runs out of health.
            yield return new WaitUntil(
                () => enemiesAlive == 0 || playerTarget.IsDead
            );

            if (playerTarget.IsDead)
            {
                Debug.Log("Player defeated. Waves stopped.");
                yield break;
            }

            Debug.Log($"Wave {currentWave} complete!");

            // Give the player a short break before the next wave.
            if (wave < totalWaves)
                yield return new WaitForSeconds(timeBetweenWaves);
        }

        Debug.Log("All waves completed!");
    }

    // Spawns the requested number of enemies with a short delay
    // between each spawn instead of creating them all at once.
    private IEnumerator SpawnWave(int enemyCount)
    {
        Debug.Log($"Starting Wave {currentWave}");

        for (int i = 0; i < enemyCount; i++)
        {
            if (playerTarget.IsDead)
                yield break;

            SpawnEnemy();

            yield return new WaitForSeconds(spawnInterval);
        }
    }

    // Searches for a valid location on the NavMesh and creates
    // an enemy using the BasicEnemy prefab.
    private void SpawnEnemy()
    {
        // Try multiple random locations in case some positions
        // are outside the walkable area or blocked.
        for (int attempt = 0; attempt < 30; attempt++)
        {
            Vector2 offset =
                Random.insideUnitCircle * spawnRadius;

            // Avoid spawning too close to the spawner's center.
            if (offset.magnitude < minimumSpawnDistance)
                continue;

            Vector3 desiredPosition = transform.position +
                new Vector3(offset.x, 0f, offset.y);

            // Check whether the chosen position is on a
            // walkable part of the NavMesh.
            if (!NavMesh.SamplePosition(
                desiredPosition,
                out NavMeshHit hit,
                2f,
                NavMesh.AllAreas))
            {
                continue;
            }

            // Adjust the spawn height using the agent's base offset.
            NavMeshAgent prefabAgent =
                enemyPrefab.GetComponent<NavMeshAgent>();

            Vector3 spawnPosition = hit.position +
                Vector3.up * prefabAgent.baseOffset;

            // Instantiate a new enemy and place it under
            // the organized _ENEMIES Hierarchy container.
            GameObject enemy = Instantiate(
                enemyPrefab,
                spawnPosition,
                Quaternion.identity,
                enemyContainer
            );

            NavMeshAgent agent =
                enemy.GetComponent<NavMeshAgent>();

            // Remove an enemy if it was not placed on a valid NavMesh.
            if (!agent.isOnNavMesh)
            {
                Debug.LogWarning(
                    "Enemy spawned off the NavMesh."
                );

                Destroy(enemy);
                continue;
            }

            EnemyAI ai = enemy.GetComponent<EnemyAI>();
            EnemyAttack attack = enemy.GetComponent<EnemyAttack>();
            Health health = enemy.GetComponent<Health>();
            
            // New enemies use the currently selected target.
            // If that target is unavailable, they attack the player.
            Health assignedTarget =
                currentEnemyTarget != null && !currentEnemyTarget.IsDead
                    ? currentEnemyTarget
                    : playerTarget;

            ai.SetTarget(assignedTarget.transform);
            attack.SetTarget(assignedTarget);


            // Count the enemy and listen for its death.
            // This allows the spawner to know when the wave is cleared.
            enemiesAlive++;
            health.OnDeath += OnEnemyDefeated;

            Debug.Log(
                $"Enemy spawned. Alive: {enemiesAlive}"
            );

            return;
        }

        // Warn us if none of the attempted locations were valid.
        Debug.LogWarning(
            "WaveSpawner: No valid spawn position found."
        );
    }

    // Called whenever a spawned enemy reaches zero health.
    // Reduces the active enemy count so the next wave can begin
    // once all enemies have been defeated.
    private void OnEnemyDefeated()
    {
        enemiesAlive = Mathf.Max(0, enemiesAlive - 1);

        Debug.Log(
            $"Enemies remaining: {enemiesAlive}"
        );
    }


    // Changes the target for existing enemies and future spawns.
    // The capture-point system can call this method later.
    public void SetWaveTarget(Health newTarget)
    {
        if (newTarget == null || newTarget.IsDead)
            return;

        currentEnemyTarget = newTarget;

        // Update every active enemy managed by this spawner.
        foreach (EnemyAI ai in
            enemyContainer.GetComponentsInChildren<EnemyAI>())
        {
            EnemyAttack attack = ai.GetComponent<EnemyAttack>();
            Health enemyHealth = ai.GetComponent<Health>();

            // Dead enemies should not receive new targets.
            if (enemyHealth != null && enemyHealth.IsDead)
                continue;

            ai.SetTarget(newTarget.transform);

            if (attack != null)
                attack.SetTarget(newTarget);
        }

        Debug.Log($"Enemies now targeting: {newTarget.name}");
    }

    // These Inspector commands let us test targeting
    // without needing the completed capture-point system.
    [ContextMenu("Target Capture Point (Play Mode)")]
    private void TestTargetObjective()
    {
        if (Application.isPlaying)
            SetWaveTarget(objectiveTarget);
    }

    [ContextMenu("Target Player (Play Mode)")]
    private void TestTargetPlayer()
    {
        if (Application.isPlaying)
            SetWaveTarget(playerTarget);
    }

    // Return enemies to the player when their objective
    // is destroyed or reaches zero health.
    private void Update()
    {
        if (currentEnemyTarget == null ||
            currentEnemyTarget == playerTarget)
            return;

        if (currentEnemyTarget.IsDead)
            SetWaveTarget(playerTarget);
    }
}
