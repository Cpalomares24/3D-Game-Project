
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Spawns enemies for capture-point defense and boss fights.
// Capture waves progress when enemies are defeated, while boss
// reinforcements spawn repeatedly until another system stops them.
// Each enemy selects targets through EnemyTargeting.
public class WaveSpawner : MonoBehaviour
{
    public enum SpawnMode
    {
        CaptureDefense,
        BossReinforcements
    }

    [Header("References")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private Health playerTarget;
    [SerializeField] private Transform enemyContainer;
    [SerializeField] private EnemyTargetRegistry targetRegistry;

    [Header("Spawner Mode")]
    [Tooltip("Capture waves or ongoing boss reinforcements.")]
    [SerializeField] private SpawnMode spawnMode =
        SpawnMode.CaptureDefense;

    [Header("Wave Settings")]
    [SerializeField] private int totalWaves = 3;
    [SerializeField] private int startingEnemies = 2;
    [SerializeField] private int enemiesAddedPerWave = 1;
    [SerializeField] private float spawnInterval = 1f;
    [SerializeField] private float timeBetweenWaves = 3f;

    [Header("Boss Reinforcements")]
    [Tooltip("Maximum number of living enemies from this spawner.")]
    [SerializeField] private int maxAliveEnemies = 8;

    [Header("Spawn Area")]
    [SerializeField] private float spawnRadius = 12f;
    [SerializeField] private float minimumSpawnDistance = 5f;

    private readonly List<Health> activeEnemies = new();

    private Coroutine waveRoutine;
    private int currentWave;
    private bool wavesRunning;
    private bool wavesCompleted;

    public bool IsRunning => wavesRunning;

    // GameManager and capture points can listen for the end
    // of a complete capture-defense sequence.
    public event Action OnWavesCompleted;

    // Starts this spawner when activated by another system.
    // Prevents duplicate starts and repeated completed captures.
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

        waveRoutine = StartCoroutine(RunWaves());
    }

    // Stops further spawning, such as when the boss is defeated.
    // Existing enemies remain until removed separately.
    public void StopWaves()
    {
        wavesRunning = false;

        if (waveRoutine != null)
        {
            StopCoroutine(waveRoutine);
            waveRoutine = null;
        }

        Debug.Log($"{name}: Wave spawning stopped.");
    }

    // Optional cleanup when a level ends.
    // Removes only enemies created by this spawner.
    public void ClearRemainingEnemies()
    {
        foreach (Health enemy in activeEnemies)
        {
            if (enemy != null)
                Destroy(enemy.gameObject);
        }

        activeEnemies.Clear();
    }

    // Make sure the prefab and scene references are ready.
    private bool ValidateSetup()
    {
        if (enemyPrefab == null ||
            playerTarget == null ||
            enemyContainer == null ||
            targetRegistry == null)
        {
            Debug.LogError($"{name}: Missing spawner references.");
            return false;
        }

        if (enemyPrefab.GetComponent<NavMeshAgent>() == null ||
            enemyPrefab.GetComponent<EnemyAI>() == null ||
            enemyPrefab.GetComponent<EnemyAttack>() == null ||
            enemyPrefab.GetComponent<EnemyTargeting>() == null ||
            enemyPrefab.GetComponent<Health>() == null)
        {
            Debug.LogError(
                $"{name}: Enemy prefab is missing components."
            );
            return false;
        }

        return true;
    }

    // Runs the appropriate wave sequence based on the mode.
    private IEnumerator RunWaves()
    {
        if (spawnMode == SpawnMode.CaptureDefense)
            yield return RunCaptureWaves();
        else
            yield return RunBossReinforcements();

        waveRoutine = null;
    }

    // Capture waves wait for all enemies to be defeated
    // before starting the next wave.
    private IEnumerator RunCaptureWaves()
    {
        for (int wave = 1; wave <= totalWaves; wave++)
        {
            if (!CanContinue())
                break;

            currentWave = wave;

            int enemyCount = startingEnemies +
                (wave - 1) * enemiesAddedPerWave;

            Debug.Log($"Starting capture wave {currentWave}");

            yield return SpawnBatch(enemyCount);

            // Wait for the current wave to be cleared.
            yield return new WaitUntil(
                () => CountLivingEnemies() == 0 ||
                      !CanContinue()
            );

            if (!CanContinue())
                break;

            Debug.Log($"Capture wave {currentWave} complete!");

            if (wave < totalWaves)
                yield return new WaitForSeconds(timeBetweenWaves);
        }

        if (CanContinue() && currentWave >= totalWaves)
        {
            wavesCompleted = true;
            wavesRunning = false;

            Debug.Log("All capture waves completed!");
            OnWavesCompleted?.Invoke();
        }
        else
        {
            wavesRunning = false;
        }
    }

    // Boss reinforcements spawn repeatedly without waiting
    // for every enemy to die. A population limit prevents
    // the arena from filling with unlimited enemies.
    private IEnumerator RunBossReinforcements()
    {
        while (CanContinue())
        {
            currentWave++;

            int enemyCount = startingEnemies +
                (currentWave - 1) * enemiesAddedPerWave;

            Debug.Log($"Boss reinforcement wave {currentWave}");

            yield return SpawnBatch(enemyCount);

            yield return new WaitForSeconds(timeBetweenWaves);
        }

        wavesRunning = false;
        Debug.Log("Boss reinforcement spawning ended.");
    }

    // Spawns enemies individually and respects the boss
    // reinforcement population limit.
    private IEnumerator SpawnBatch(int enemyCount)
    {
        for (int i = 0; i < enemyCount; i++)
        {
            if (!CanContinue())
                yield break;

            if (spawnMode == SpawnMode.BossReinforcements &&
                CountLivingEnemies() >= maxAliveEnemies)
            {
                yield break;
            }

            SpawnEnemy();

            yield return new WaitForSeconds(
                Mathf.Max(0.1f, spawnInterval)
            );
        }
    }

    // Finds a walkable spawn position and creates an enemy
    // with automatic player/capture-point targeting.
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

            // Let each enemy independently choose its closest
            // valid target based on the current game phase.
            targeting.Initialize(playerTarget, targetRegistry);

            activeEnemies.Add(health);

            Debug.Log(
                $"{name}: Enemy spawned. Alive: {CountLivingEnemies()}"
            );

            return;
        }

        Debug.LogWarning($"{name}: No valid spawn position found.");
    }

    // Removes destroyed or defeated enemies from tracking.
    // Also handles enemies removed by systems other than Health.
    private int CountLivingEnemies()
    {
        activeEnemies.RemoveAll(
            enemy => enemy == null || enemy.IsDead
        );

        return activeEnemies.Count;
    }

    // Checks whether the sequence can continue safely.
    private bool CanContinue()
    {
        return wavesRunning &&
               playerTarget != null &&
               !playerTarget.IsDead;
    }

    // Testing commands for the EnemyTest scene.
    [ContextMenu("Start Waves (Play Mode)")]
    private void TestStartWaves()
    {
        if (Application.isPlaying)
            StartWaves();
    }

    [ContextMenu("Stop Waves (Play Mode)")]
    private void TestStopWaves()
    {
        if (Application.isPlaying)
            StopWaves();
    }
}
