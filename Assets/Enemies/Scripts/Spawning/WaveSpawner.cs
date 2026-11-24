
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Spawns enemies for timed captures, traditional waves, and boss fights.
// Each enemy chooses its own valid target through EnemyTargeting.
public class WaveSpawner : MonoBehaviour
{
    public enum SpawnMode
    {
        CaptureDefense,
        BossReinforcements,
        TimedCapture
    }

    [Header("References")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private Health playerTarget;
    [SerializeField] private Transform enemyContainer;
    [SerializeField] private EnemyTargetRegistry targetRegistry;

    [Header("Spawner Mode")]
    [SerializeField] private SpawnMode spawnMode = SpawnMode.TimedCapture;

    [Header("Wave Settings")]
    [SerializeField] private int totalWaves = 3;
    [SerializeField] private int startingEnemies = 2;
    [SerializeField] private int enemiesAddedPerWave = 1;
    [SerializeField] private float spawnInterval = 1f;
    [SerializeField] private float timeBetweenWaves = 3f;

    [Header("Timed Capture Settings")]
    [Tooltip("Seconds between individual enemy spawns.")]
    [SerializeField] private float timedSpawnInterval = 3f;

    [Tooltip("Maximum living enemies created by this spawner.")]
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

    // Signals the end of a traditional capture-defense sequence.
    public event Action OnWavesCompleted;

    // Called by a capture point or GameManager.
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

    // Stops new spawns without automatically removing living enemies.
    public void StopWaves()
    {
        wavesRunning = false;

        if (waveRoutine != null)
        {
            StopCoroutine(waveRoutine);
            waveRoutine = null;
        }

        Debug.Log($"{name}: Enemy spawning stopped.");
    }

    // Removes enemies created by this specific spawner.
    public void ClearRemainingEnemies()
    {
        foreach (Health enemy in activeEnemies)
        {
            if (enemy != null)
                Destroy(enemy.gameObject);
        }

        activeEnemies.Clear();
    }

    // Verify the prefab and scene references before spawning.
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
            Debug.LogError($"{name}: Enemy prefab is missing components.");
            return false;
        }

        return true;
    }

    // Choose the correct spawn behavior.
    private IEnumerator RunWaves()
    {
        switch (spawnMode)
        {
            case SpawnMode.CaptureDefense:
                yield return RunCaptureWaves();
                break;

            case SpawnMode.BossReinforcements:
                yield return RunBossReinforcements();
                break;

            case SpawnMode.TimedCapture:
                yield return RunTimedCapture();
                break;
        }

        waveRoutine = null;
    }

    // Spawns one enemy immediately, then another every few seconds.
    // The capture-point integration stops this when capture completes.
    private IEnumerator RunTimedCapture()
    {
        Debug.Log($"{name}: Timed capture spawning started.");

        while (CanContinue())
        {
            if (CountLivingEnemies() < maxAliveEnemies)
                SpawnEnemy();

            yield return new WaitForSeconds(
                Mathf.Max(0.1f, timedSpawnInterval)
            );
        }

        wavesRunning = false;
    }

    // Original wave-based behavior, retained for testing.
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

            yield return new WaitUntil(
                () => CountLivingEnemies() == 0 || !CanContinue()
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

    // Continually spawns reinforcement batches during the boss fight.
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
    }

    // Spawn individual enemies while respecting the population cap.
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

    // Find a valid position on the NavMesh and initialize targeting.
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

            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();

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
                    $"{name}: Spawned enemy is missing components."
                );
                Destroy(enemy);
                return;
            }

            // Each enemy picks the player or nearest eligible point.
            targeting.Initialize(playerTarget, targetRegistry);
            activeEnemies.Add(health);

            Debug.Log(
                $"{name}: Enemy spawned. Alive: {CountLivingEnemies()}"
            );
            return;
        }

        Debug.LogWarning($"{name}: No valid NavMesh spawn position.");
    }

    // Remove defeated or destroyed enemies from the active count.
    private int CountLivingEnemies()
    {
        activeEnemies.RemoveAll(
            enemy => enemy == null || enemy.IsDead
        );

        return activeEnemies.Count;
    }

    private bool CanContinue()
    {
        return wavesRunning &&
               playerTarget != null &&
               !playerTarget.IsDead;
    }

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
