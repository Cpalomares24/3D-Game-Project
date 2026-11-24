using System.Diagnostics;
using UnityEngine;

public class CapturePoint : MonoBehaviour
{
    // Capturing time base
    [SerializeField] private float captureTimeRequired = 5f;

    // Current capture progress
    private float captureTimer = 0f;

    // States of the capture point
    private bool playerInZone = false;
    private bool isCaptured = false;

    // Upgrade vars
    private GameObject player;
    private PlayerUpgrade playerUpgrade;

    // bool for if point is captured
    public bool IsCaptured
    {
        get { return isCaptured; }
    }

    // Checking upgrades for player
    private void Start()
    {
        playerUpgrade = GetComponent<PlayerUpgrade>();
    }

    // Capture progress from 0 to 1
    public float CaptureProgress
    {
        get
        {
            if (captureTimeRequired <= 0f)
                return 1f;

            return captureTimer / captureTimeRequired;
        }
    }

    private void Update()
    {
        // If point captured no more capturing
        if (isCaptured)
            return;

        if (playerInZone)
        {
            captureTimer += Time.deltaTime;

            // Minimum time hit for player in capture zone
            if (captureTimer >= captureTimeRequired)
            {
                Capture();
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Safety check only player can capture the point
        if (other.CompareTag("Player"))
        {
            playerInZone = true;
            player = other.gameObject;

            UnityEngine.Debug.Log("Player entered capture point.");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInZone = false;

            // Leaving zone resets capture progress
            if (!isCaptured)
            {
                captureTimer = 0f;
            }

            UnityEngine.Debug.Log("Player left capture point.");
        }
    }

    // Output/visual for capturing & upgrade application
    private void Capture()
    {
        isCaptured = true;
        captureTimer = captureTimeRequired;

        UnityEngine.Debug.Log("CAPTURE POINT CAPTURED!");

        if (playerUpgrade != null && player != null)
        {
            playerUpgrade.ApplyUpgrade(player);
        }
    }
}