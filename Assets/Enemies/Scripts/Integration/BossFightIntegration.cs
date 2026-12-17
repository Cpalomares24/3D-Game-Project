
using UnityEngine;

// Connects either boss to enemy targeting and reinforcements.
public class BossFightIntegration : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Assign either Sentinel's or Dragon's controller.")]
    [SerializeField] private DragonController boss;
    [SerializeField] private EnemyTargetRegistry targetRegistry;
    [SerializeField] private WaveSpawner bossSpawner;

    [Header("Capture Points")]
    [SerializeField] private CapturePoint[] capturePoints;
    [SerializeField] private BossEncounterUI encounterUI;

    private bool bossPhaseStarted;

    // Both boss controllers implement IBoss.
    private IBoss ActiveBoss => boss;

    private void OnEnable()
    {
        if (ActiveBoss != null)
            ActiveBoss.OnBossDefeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        if (ActiveBoss != null)
            ActiveBoss.OnBossDefeated -= HandleBossDefeated;
    }

    public void BeginBossFight()
    {
        if (bossPhaseStarted)
            return;

        if (ActiveBoss == null || targetRegistry == null ||
            bossSpawner == null)
        {
            Debug.LogError("BossFightIntegration: Missing or invalid references.");
            return;
        }

        if (ActiveBoss.IsDead)
            return;

        bossPhaseStarted = true;

        targetRegistry.StartBossPhase();

        if (capturePoints != null)
        {
            foreach (CapturePoint point in capturePoints)
            {
                if (point != null && !point.IsCaptured)
                    point.enabled = false;
            }
        }

        ActiveBoss.StartFight();
        bossSpawner.StartWaves();

        Debug.Log("Boss fight and reinforcements started.");

        if (encounterUI != null)
            encounterUI.SetBossHUDVisible(true);
    }

    private void HandleBossDefeated()
    {
        if (bossSpawner != null)
        {
            bossSpawner.StopWaves();
            bossSpawner.ClearRemainingEnemies();
        }

        Debug.Log("Boss defeated. Reinforcements stopped.");
    }

    [ContextMenu("Begin Boss Fight (Play Mode)")]
    private void TestBeginBossFight()
    {
        if (Application.isPlaying)
            BeginBossFight();
    }
}
