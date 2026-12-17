using UnityEngine;
using TMPro;

// Updates capture point visuals based on gameplay state.
public class CapturePointColor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CapturePoint capturePoint;
    [SerializeField] private TMP_Text pointLabel;
    [SerializeField] private GameObject visualRoot;

    [Header("Colors")]
    [SerializeField] private Color notCapturedColor = Color.red;
    [SerializeField] private Color capturedColor = Color.green;

    private bool previousCapturedState;

    private void Start()
    {
        if (pointLabel == null)
            pointLabel = GetComponent<TMP_Text>();

        if (capturePoint != null)
            previousCapturedState = capturePoint.IsCaptured;

        UpdateLabelColor();
    }

    private void Update()
    {
        if (capturePoint == null)
            return;

        // Hide the decorative point after destruction.
        if (capturePoint.IsDestroyed)
        {
            if (visualRoot != null && visualRoot.activeSelf)
                visualRoot.SetActive(false);

            return;
        }

        // Change the label when the point is captured.
        if (capturePoint.IsCaptured != previousCapturedState)
        {
            previousCapturedState = capturePoint.IsCaptured;
            UpdateLabelColor();
        }
    }

    private void UpdateLabelColor()
    {
        if (pointLabel == null)
            return;

        pointLabel.color = previousCapturedState
            ? capturedColor
            : notCapturedColor;
    }

    // Preserves compatibility with existing calls.
    public void SetCaptured(bool captured)
    {
        previousCapturedState = captured;
        UpdateLabelColor();
    }
}
