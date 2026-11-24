using System.Diagnostics;
using UnityEngine;

public class PlayerUpgrade : MonoBehaviour
{
    // Movement speed buff value
    [SerializeField] private float movementSpeedBonus = 3f;

    private bool upgradeApplied = false;

    public void ApplyUpgrade(GameObject player)
    {
        // Ensures only one type of each upgrade
        if (upgradeApplied)
            return;

        PlayerMovementTest playerMovement =
            player.GetComponent<PlayerMovementTest>();

        if (playerMovement != null)
        {
            playerMovement.IncreaseMoveSpeed(movementSpeedBonus);

            upgradeApplied = true;

            UnityEngine.Debug.Log("Capture point upgrade applied to player!");
        }
        else
        {
            UnityEngine.Debug.LogWarning(
                "PlayerMovementTest was not found on the player."
            );
        }
    }
}