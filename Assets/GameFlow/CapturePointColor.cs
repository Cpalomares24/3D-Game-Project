using UnityEngine;
using TMPro;

public class CapturePointColor : MonoBehaviour
{
    [SerializeField] private TMP_Text pointLabel;

    [SerializeField] private Color notCapturedColor = Color.red;
    [SerializeField] private Color capturedColor = Color.green;

    [SerializeField] private bool isCaptured = false;

    private bool previousCapturedState;

    private void Start()
    {
        if (pointLabel == null)
        {
            pointLabel = GetComponent<TMP_Text>();
        }

        previousCapturedState = isCaptured;
        UpdateLabelColor();
    }

    private void Update()
    {
        if (isCaptured != previousCapturedState)
        {
            previousCapturedState = isCaptured;
            UpdateLabelColor();
        }
    }

    private void UpdateLabelColor()
    {
        if (pointLabel == null)
        {
            return;
        }

        if (isCaptured)
        {
            pointLabel.color = capturedColor;
        }
        else
        {
            pointLabel.color = notCapturedColor;
        }
    }

    public void SetCaptured(bool captured)
    {
        isCaptured = captured;
        UpdateLabelColor();
    }
}