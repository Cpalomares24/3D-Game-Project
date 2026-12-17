
using UnityEngine;
using UnityEngine.UI;

// Displays captured point health during the boss fight.
public class CapturePointHealthUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BossFightIntegration bossFight;
    [SerializeField] private GameObject healthPanel;

    [Header("Capture Points")]
    [SerializeField] private CapturePoint[] capturePoints;

    [Header("Health Bars")]
    [SerializeField] private Slider[] healthBars;

    private void Update()
    {
        if (bossFight == null || healthPanel == null)
            return;

        // Only display point health during the boss phase.
        bool showPanel = bossFight.BossPhaseStarted;
        healthPanel.SetActive(showPanel);

        if (!showPanel)
            return;

        // Update each point's health bar.
        int count = Mathf.Min(capturePoints.Length, healthBars.Length);

        for (int i = 0; i < count; i++)
        {
            CapturePoint point = capturePoints[i];
            Slider bar = healthBars[i];

            if (point == null || bar == null)
                continue;

            // Show only captured or destroyed points.
            bool showBar = point.IsCaptured || point.IsDestroyed;
            bar.gameObject.SetActive(showBar);

            if (!showBar)
                continue;

            Health health = point.GetComponent<Health>();

            if (health == null)
                continue;

            // Display current health as a percentage.
            bar.value = health.CurrentHealth /
                Mathf.Max(1f, health.MaxHealth);
        }
    }
}
