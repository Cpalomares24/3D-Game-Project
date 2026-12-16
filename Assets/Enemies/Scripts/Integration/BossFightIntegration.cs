
using UnityEngine;

// Connects the Sentinel boss fight to enemy targeting
// and reinforcement spawning without changing the boss AI.
public class BossFightIntegration : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BossController boss;
    [SerializeField] private EnemyTargetRegistry targetRegistry;
    [SerializeField] private WaveSpawner bossSpawner;

    [Header("Capture Points")]
    [Tooltip("Uncaptured points become unavailable during the boss fight.")]
    [SerializeField] private CapturePoint[] capturePoints;

    private bool bossPhaseStarted;

    private void OnEnable()
    {
        if (boss != null)
            boss.OnBossDefeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        if (boss != null)
            boss.OnBossDefeated -= HandleBossDefeated;
    }

    // Starts the Sentinel and enemy reinforcements together.
    public void BeginBossFight()
    {
        if (bossPhaseStarted)
            return;

        if (boss == null || targetRegistry == null ||
            bossSpawner == null)
        {
            Debug.LogError("BossFightIntegration: Missing references.");
            return;
        }

        if (boss.IsDead)
            return;

        bossPhaseStarted = true;

        // Lock targeting to the boss phase.
        targetRegistry.StartBossPhase();

        // Prevent unfinished captures from continuing.
        if (capturePoints != null)
        {
            foreach (CapturePoint point in capturePoints)
            {
                if (point != null && !point.IsCaptured)
                    point.enabled = false;
            }
        }

        boss.StartFight();
        bossSpawner.StartWaves();

        Debug.Log("Boss fight and reinforcements started.");
    }

    // Stop new reinforcements when the boss dies.
    private void HandleBossDefeated()
    {
        bossSpawner.StopWaves();
        bossSpawner.ClearRemainingEnemies();

        Debug.Log("Boss defeated. Reinforcements stopped.");
    }

    // Temporary test command until Person 5 connects game flow.
    [ContextMenu("Begin Boss Fight (Play Mode)")]
    private void TestBeginBossFight()
    {
        if (Application.isPlaying)
            BeginBossFight();
    }
}
