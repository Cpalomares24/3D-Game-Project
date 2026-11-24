
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Spawns enemies in increasingly difficult waves.
// Waves start when another system calls StartWaves(), rather
// than automatically starting when the scene loads.
// Each spawned enemy chooses its own target through EnemyTargeting.
public class WaveSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private Health playerTarget;
    [SerializeField] private Transform enemyContainer;
    [SerializeField] private EnemyTargetRegistry targetRegistry;

    [Header("Wave Settings")]
    [SerializeField] private int totalWaves = 3;
    [SerializeField] private int startingEnemies = 2;
    [SerializeField] private int enemiesAddedPerWave = 1;
    [SerializeField] private float spawnInterval = 1f;
    [SerializeField] private float timeBetweenWaves = 3f;

    [Header("Spawn Area")]
    [SerializeField] private float spawnRadius = 12f;
    [SerializeField] private float minimumSpawnDistance = 5f;

    private int currentWave;
    private int enemiesAlive;
    private bool wavesRunning;
    private bool wavesCompleted;

    public bool IsRunning => wavesRunning;

    // Other systems can subscribe to this event to know
    // when the player has successfully completed all waves.
    public event Action OnWavesCompleted;

    // Called by capture points or GameManager to start the waves.
    // Prevents the same spawner from starting multiple times.
    public void StartWaves()
    {
        if (wavesRunning || wavesCompleted)
            return;

        if (!ValidateSetup())
            return;

        if (playerTarget.IsDead)
            return;

        wavesRunning = true;
        currentWave = 0;
        enemiesAlive = 0;

        StartCoroutine(RunWaves());
    }

    // Checks references before attempting to spawn enemies.
    private bool ValidateSetup()
    {
        if (enemyPrefab == null ||
            playerTarget == null ||
            enemyContainer == null ||
            targetRegistry == null)
        {
            Debug.LogError(
                "WaveSpawner: Missing required references!"
            );
            return false;
        }

        if (enemyPrefab.GetComponent<NavMeshAgent>() == null ||
            enemyPrefab.GetComponent<EnemyAI>() == null ||
            enemyPrefab.GetComponent<EnemyAttack>() == null ||
            enemyPrefab.GetComponent<EnemyTargeting>() == null ||
            enemyPrefab.GetComponent<Health>() == null)
        {
            Debug.LogError(
                "WaveSpawner: Enemy prefab is missing components!"
            );
            return false;
        }

        return true;
    }

    // Runs the wave sequence and waits for enemies to be defeated.
    private IEnumerator RunWaves()
    {
        for (int wave = 1; wave <= totalWaves; wave++)
        {
            if (playerTarget == null || playerTarget.IsDead)
            {
                StopWaves();
                yield break;
            }

            currentWave = wave;

            // Increase the enemy count each wave.
            // Defaults: Wave 1 = 2, Wave 2 = 3, Wave 3 = 4.
            int enemyCount = startingEnemies +
                (wave - 1) * enemiesAddedPerWave;

            yield return StartCoroutine(SpawnWave(enemyCount));

            // Wait for every enemy to die or for the player to lose.
            yield return new WaitUntil(
                () => enemiesAlive == 0 ||
                playerTarget == null ||
                playerTarget.IsDead
            );

            if (playerTarget == null || playerTarget.IsDead)
            {
                StopWaves();
                yield break;
            }

            Debug.Log($"Wave {currentWave} complete!");

            if (wave < totalWaves)
                yield return new WaitForSeconds(timeBetweenWaves);
        }

        // Notify other systems that the capture-defense
        // waves have been successfully completed.
        wavesRunning = false;
        wavesCompleted = true;

        Debug.Log("All waves completed!");
        OnWavesCompleted?.Invoke();
    }

    // Creates enemies one at a time during the current wave.
    private IEnumerator SpawnWave(int enemyCount)
    {
        Debug.Log($"Starting Wave {currentWave}");

        for (int i = 0; i < enemyCount; i++)
        {
            if (playerTarget == null || playerTarget.IsDead)
                yield break;

            SpawnEnemy();
            yield return new WaitForSeconds(spawnInterval);
        }
    }

    // Finds a walkable position, spawns an enemy, and
    // initializes its automatic targeting system.
    private void SpawnEnemy()
    {
        NavMeshAgent prefabAgent =
            enemyPrefab.GetComponent<NavMeshAgent>();

        for (int attempt = 0; attempt < 30; attempt++)
        {
            Vector2 offset =
                UnityEngine.Random.insideUnitCircle * spawnRadius;

            if (offset.magnitude < minimumSpawnDistance)
                continue;

            Vector3 desiredPosition = transform.position +
                new Vector3(offset.x, 0f, offset.y);

            // Spawn only on walkable NavMesh areas.
            if (!NavMesh.SamplePosition(
                desiredPosition,
                out NavMeshHit hit,
                2f,
                NavMesh.AllAreas))
            {
                continue;
            }

            Vector3 spawnPosition = hit.position +
                Vector3.up * prefabAgent.baseOffset;

            // Keep spawned enemies organized in the Hierarchy.
            GameObject enemy = Instantiate(
                enemyPrefab,
                spawnPosition,
                Quaternion.identity,
                enemyContainer
            );

            NavMeshAgent agent =
                enemy.GetComponent<NavMeshAgent>();

            if (agent == null || !agent.isOnNavMesh)
            {
                Destroy(enemy);
                continue;
            }

            Health health = enemy.GetComponent<Health>();
            EnemyTargeting targeting =
                enemy.GetComponent<EnemyTargeting>();

            if (health == null || targeting == null)
            {
                Debug.LogError(
                    "Spawned enemy is missing required components."
                );
                Destroy(enemy);
                return;
            }

            // Each enemy independently chooses the closest
            // valid player or capture-point target.
            targeting.Initialize(playerTarget, targetRegistry);

            // Track enemy deaths to determine when
            // the current wave has been cleared.
            enemiesAlive++;
            health.OnDeath += OnEnemyDefeated;

            Debug.Log($"Enemy spawned. Alive: {enemiesAlive}");
            return;
        }

        Debug.LogWarning("No valid spawn position found.");
    }

    // Decrease the enemy count whenever an enemy dies.
    private void OnEnemyDefeated()
    {
        enemiesAlive = Mathf.Max(0, enemiesAlive - 1);

        Debug.Log($"Enemies remaining: {enemiesAlive}");
    }

    // Stop progressing through waves if the player dies.
    private void StopWaves()
    {
        wavesRunning = false;
        Debug.Log("Player defeated. Waves stopped.");
    }

    // Temporary testing command for EnemyTest.
    // Later, Person 5 will call StartWaves() from game flow.
    [ContextMenu("Start Waves (Play Mode)")]
    private void TestStartWaves()
    {
        if (Application.isPlaying)
            StartWaves();
    }
}
