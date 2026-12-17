using System.Collections.Generic;
using UnityEngine;

// Tracks which capture points enemies are allowed to attack.
// During capture, only the active point is eligible.
// During the boss fight, only captured points are eligible.
// GameFlow and CapturePoint scripts can update these references later.
public class EnemyTargetRegistry : MonoBehaviour
{
    public enum CombatPhase
    {
        Capture,
        Boss
    }

    [Header("Current Phase")]
    [SerializeField] private CombatPhase currentPhase =
        CombatPhase.Capture;

    [Header("Capture Points")]
    [Tooltip("The point the player is currently capturing.")]
    [SerializeField] private Health activeCapturePoint;

    [Tooltip("Points that have been successfully captured.")]
    [SerializeField] private List<Health> capturedPoints = new();

    public CombatPhase CurrentPhase => currentPhase;

    // Check whether a point is currently a valid enemy target.
    // Dead, destroyed, and inactive points are ignored.
    public bool IsEligiblePoint(Health point)
    {
        if (point == null || point.IsDead ||
            !point.isActiveAndEnabled)
            return false;

        if (currentPhase == CombatPhase.Capture)
        { // (Evan insertion)
            if (activeCapturePoint != null)
            {
                return point == activeCapturePoint;
            }
        }

        return capturedPoints.Contains(point);
    }

    // Find the nearest eligible capture point to an enemy.
    public Health GetClosestPoint(Vector3 position)
    {
        Health closest = null;
        float closestDistance = float.MaxValue;

        // (Evan insertion)
        if (currentPhase == CombatPhase.Capture && activeCapturePoint != null)
        {
            if (IsEligiblePoint(activeCapturePoint))
            {
                return activeCapturePoint;
            }
            return null;
        }
        /*
        if (currentPhase == CombatPhase.Capture)
        {
            if (IsEligiblePoint(activeCapturePoint))
                return activeCapturePoint;

            return null;
        }
        */

        foreach (Health point in capturedPoints)
        {
            if (!IsEligiblePoint(point))
                continue;

            float distance = Vector3.Distance(
                position,
                point.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = point;
            }
        }

        return closest;
    }

    
    // A capture point cannot override an active boss fight.
    public void SetActiveCapturePoint(Health point)
    {
        if (currentPhase == CombatPhase.Boss)
            return;

        activeCapturePoint = point;
    }


    // Clears the active capture point when capturing ends or is cancelled.
    public void ClearActiveCapturePoint(Health point)
    {
        if (activeCapturePoint == point)
            activeCapturePoint = null;
    }
    // Called when the player successfully captures a point.
    public void RegisterCapturedPoint(Health point)
    {
        if (point == null || capturedPoints.Contains(point))
            return;

        capturedPoints.Add(point);
    }

    // Called when a captured point is lost or destroyed.
    public void RemoveCapturedPoint(Health point)
    {
        capturedPoints.Remove(point);
    }

    // Called when the boss fight begins.
    public void StartBossPhase()
    {
        currentPhase = CombatPhase.Boss;
        activeCapturePoint = null;

        Debug.Log("Enemy targeting changed to boss phase.");
    }

    // Used to test boss targeting without the real GameManager.
    [ContextMenu("Test Boss Phase (Play Mode)")]
    private void TestBossPhase()
    {
        if (Application.isPlaying)
            StartBossPhase();
    }
}
