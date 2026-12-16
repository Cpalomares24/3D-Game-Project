using UnityEngine;

// Connects the capture-point timer to enemy targeting and waves.
// CapturePoint still handles capture progress and upgrades.
[RequireComponent(typeof(CapturePoint))]
[RequireComponent(typeof(Health))]
public class CaptureEnemyIntegration : MonoBehaviour
{
    [Header("Enemy System")]
    [Tooltip("Registry that tracks active and captured objectives.")]
    [SerializeField] private EnemyTargetRegistry targetRegistry;

    [Tooltip("Wave spawner assigned to this capture point.")]
    [SerializeField] private WaveSpawner waveSpawner;

    private CapturePoint capturePoint;
    private Health pointHealth;

    private bool defenseStarted;
    private bool captureRegistered;
    private bool pointDestroyed;

    private void Awake()
    {
        capturePoint = GetComponent<CapturePoint>();
        pointHealth = GetComponent<Health>();
    }

    private void OnEnable()
    {
        if (pointHealth != null)
            pointHealth.OnDeath += HandlePointDestroyed;
    }

    private void OnDisable()
    {
        if (pointHealth != null)
            pointHealth.OnDeath -= HandlePointDestroyed;
    }

    // Begin enemy defense when the player enters the capture zone.
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (defenseStarted || captureRegistered ||
            pointDestroyed || capturePoint.IsCaptured)
            return;

        if (targetRegistry == null || waveSpawner == null)
        {
            Debug.LogError(
                $"{name}: Missing enemy integration references."
            );
            return;
        }

        // Boss fights take priority over unfinished captures.
        if (targetRegistry.CurrentPhase ==
            EnemyTargetRegistry.CombatPhase.Boss)
        {
            return;
        }

        targetRegistry.SetActiveCapturePoint(pointHealth);

        defenseStarted = true;
        waveSpawner.StartWaves();

        Debug.Log($"{name}: Capture defense started.");
    }

    // Cancel spawning when the player leaves before capturing.
    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (!defenseStarted || captureRegistered)
            return;

        defenseStarted = false;

        waveSpawner.StopWaves();
        waveSpawner.ClearRemainingEnemies();

        targetRegistry.ClearActiveCapturePoint(pointHealth);

        Debug.Log($"{name}: Capture defense cancelled.");
    }

    // Detect capture completion from Person 3's existing script.
    private void Update()
    {
        if (captureRegistered || pointDestroyed)
            return;

        if (capturePoint.IsCaptured)
            HandleCaptureCompleted();
    }

    // Register a successful capture for the later boss phase.
    private void HandleCaptureCompleted()
    {
        captureRegistered = true;
        defenseStarted = false;

        if (waveSpawner != null)
            waveSpawner.StopWaves();

        if (targetRegistry != null)
        {
            targetRegistry.RegisterCapturedPoint(pointHealth);
            targetRegistry.ClearActiveCapturePoint(pointHealth);
        }

        Debug.Log($"{name}: Registered as captured.");
    }

    // Remove destroyed points from enemy targeting.
    private void HandlePointDestroyed()
    {
        if (pointDestroyed)
            return;

        pointDestroyed = true;
        defenseStarted = false;

        // Prevent Person 3's capture timer from continuing.
        capturePoint.enabled = false;

        
        // Stop this point's capture defense.
        // Captured points should not despawn surviving enemies
        // when they are destroyed during the boss fight.
        if (waveSpawner != null)
        {
            waveSpawner.StopWaves();

            if (!capturePoint.IsCaptured)
                waveSpawner.ClearRemainingEnemies();
        }

        // Remove the destroyed point from valid enemy targets.
        if (targetRegistry != null)
        {
            targetRegistry.ClearActiveCapturePoint(pointHealth);
            targetRegistry.RemoveCapturedPoint(pointHealth);
        }

        // Remove the upgrade if this point previously granted one.
        PlayerUpgrade upgrade = GetComponent<PlayerUpgrade>();

        if (upgrade != null)
            upgrade.RemoveUpgrade();

        Debug.Log($"{name}: Capture point destroyed.");
    }
}
