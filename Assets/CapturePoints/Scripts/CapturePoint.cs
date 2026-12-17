using System.Diagnostics;
using UnityEngine;

// Handles player capture progress capture points.
// The point can be captured once, or destroyed by enemies.
public class CapturePoint : MonoBehaviour
{
    [Header("Capture Settings")]

    // Time the player must remain inside the zone.
    [SerializeField] private float captureTimeRequired = 20f;

    // Tracks how long the player has remained inside zone.
    private float captureTimer;
    // Tracks whether the player is currently inside zone.
    private bool playerInZone;
    // Tracks whether the point has already been captured.
    private bool isCaptured;
    // Tracks whether enemies have permanently destroyed the point.
    private bool isDestroyed;
    // Stores the player currently capturing this point.
    private GameObject player;
    // References the upgrade granted by this point.
    private PlayerUpgrade playerUpgrade;

    // Returns true when player successfully captures this point.
    public bool IsCaptured => isCaptured;

    // Returns true after enemies permanently destroy this point.
    public bool IsDestroyed => isDestroyed;

    // Lets the HUD know when the player is inside this point.
    public bool IsPlayerInZone => playerInZone;

    // Returns capture progress from 0 to 1.
    public float CaptureProgress
    {
        get
        {
            // Destroyed points have no remaining capture progress.
            if (isDestroyed)
                return 0f;

            // Prevent divide by 0 if the value is configured with 0.
            if (captureTimeRequired <= 0f)
                return 1f;

            return Mathf.Clamp01(
                captureTimer / captureTimeRequired
            );
        }
    }

    private void Start()
    {
        // Find the upgrade component tied to this point.
        playerUpgrade = GetComponent<PlayerUpgrade>();
    }

    private void Update()
    {
        // Captured and destroyed points no longer process capture progress.
        if (isCaptured || isDestroyed)
            return;

        // Only increase progress when player is inside zone.
        if (!playerInZone)
            return;

        captureTimer += Time.deltaTime;

        // Capture the point once the required time has passed.
        if (captureTimer >= captureTimeRequired)
        {
            Capture();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Destroyed points cannot be entered or captured.
        if (isDestroyed)
            return;

        // Only object tagged Player can capture this point.
        if (!other.CompareTag("Player"))
            return;

        playerInZone = true;
        player = other.gameObject;

        UnityEngine.Debug.Log(
            $"{name}: Player entered capture point."
        );
    }

    private void OnTriggerExit(Collider other)
    {
        // Only trigger when the player leaves.
        if (!other.CompareTag("Player"))
            return;

        playerInZone = false;

        // Leaving before captured resets progress
        if (!isCaptured && !isDestroyed)
        {
            captureTimer = 0f;
        }

        UnityEngine.Debug.Log(
            $"{name}: Player left capture point."
        );
    }

    // Marks capture point as captured and grants it's upgrade to player
    private void Capture()
    {
        // Safety check in case destruction and capture happen together.
        if (isDestroyed)
            return;

        isCaptured = true;
        captureTimer = captureTimeRequired;
        // Restore the point to full health after a successful capture.
        Health pointHealth = GetComponent<Health>();

        if (pointHealth != null && !pointHealth.IsDead)
        {
            pointHealth.Heal(
                pointHealth.MaxHealth - pointHealth.CurrentHealth
            );
        }

        UnityEngine.Debug.Log(
            $"{name}: Capture point captured."
        );

        // Apply the capture point's upgrade to the player
        if (playerUpgrade != null && player != null)
        {
            playerUpgrade.ApplyUpgrade(player);
        }
    }

    // Permanently marks the point as destroyed.
    // CaptureEnemyIntegration will call when point's health reaches zero.
    public void DestroyPoint()
    {
        // Do not process destruction more than once.
        if (isDestroyed)
            return;

        isDestroyed = true;
        isCaptured = false;
        playerInZone = false;
        captureTimer = 0f;

        UnityEngine.Debug.Log(
            $"{name}: Capture point destroyed."
        );
    }
}