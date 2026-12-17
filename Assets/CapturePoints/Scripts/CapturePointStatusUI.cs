using TMPro;
using UnityEngine;

// Updates HUD counter when capture points change state
public class CapturePointStatusUI : MonoBehaviour
{
    // Capture points
    [SerializeField] private CapturePoint[] capturePoints;

    // TextMeshPro label
    [SerializeField] private TMP_Text counterLabel;

    private void Awake()
    {
        // Use the TextMeshPro component
        if (counterLabel == null)
        {
            counterLabel = GetComponent<TMP_Text>();
        }

        // Find capture points in scene.
        if (capturePoints == null || capturePoints.Length == 0)
        {
            capturePoints = FindObjectsOfType<CapturePoint>();
        }
    }

    // Active counter for captured capture points
    private void Update()
    {
        if (counterLabel == null || capturePoints == null)
        {
            return;
        }

        int capturedCount = 0;
        int totalCount = 0;

        foreach (CapturePoint point in capturePoints)
        {
            if (point == null)
            {
                continue;
            }

            totalCount++;

            // Count only points that are currently captured.
            if (point.IsCaptured && !point.IsDestroyed)
            {
                capturedCount++;
            }
        }

        counterLabel.text =
            $"Capture Points: {capturedCount}/{totalCount}";
    }
}