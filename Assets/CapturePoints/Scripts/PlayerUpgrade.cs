using System.Diagnostics;
using UnityEngine;

public class PlayerUpgrade : MonoBehaviour
{
    // Movement speed buff value
    [SerializeField] private float movementSpeedBonus = 3f;

    private bool upgradeApplied = false;

    // Remembers which player received this point's upgrade.
    private PlayerMovementTest upgradedPlayer;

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

            upgradedPlayer = playerMovement;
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

    // Removes this point's speed bonus if its upgrade was applied.
    public void RemoveUpgrade()
    {
        if (!upgradeApplied)
            return;

        if (upgradedPlayer != null)
            upgradedPlayer.IncreaseMoveSpeed(-movementSpeedBonus);

        upgradedPlayer = null;
        upgradeApplied = false;

        UnityEngine.Debug.Log("Capture point upgrade removed!");
    }
}