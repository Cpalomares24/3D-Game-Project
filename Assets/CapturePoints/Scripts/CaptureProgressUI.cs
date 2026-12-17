
using UnityEngine;
using UnityEngine.UI;

// Displays capture progress for the point the player is inside.
public class CaptureProgressUI : MonoBehaviour
{
    [Header("Capture Points")]
    [SerializeField] private CapturePoint[] capturePoints;

    [Header("UI")]
    [SerializeField] private Slider captureProgressBar;

    private void Update()
    {
        if (captureProgressBar == null)
            return;

        // Find the point the player is currently capturing.
        foreach (CapturePoint point in capturePoints)
        {
            if (point == null)
                continue;

            if (point.IsPlayerInZone &&
                !point.IsCaptured &&
                !point.IsDestroyed)
            {
                captureProgressBar.gameObject.SetActive(true);
                captureProgressBar.value = point.CaptureProgress;
                return;
            }
        }

        // Hide the bar when no point is being captured.
        captureProgressBar.gameObject.SetActive(false);
    }
}
