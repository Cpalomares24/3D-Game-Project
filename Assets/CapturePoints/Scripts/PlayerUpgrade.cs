using System.Diagnostics;
using UnityEngine;

// Renewed PlayerUpgrade
// Has other versions of upgrades and now works better with integration (other files)

// Main file for upgrade controls on capture points, each capture point can be config'ed to give upgrades.
public class PlayerUpgrade : MonoBehaviour
{
    // Upgrade types
    public enum UpgradeType
    {
        MovementSpeed,
        MaxHealth,
        FireRate
    }

    [Header("Upgrade Type")]
    // Select upgrade for the capture point
    [SerializeField]
    private UpgradeType upgradeType =
        UpgradeType.MovementSpeed;

    [Header("Upgrade Values")]
    // Speed upgrade
    [SerializeField] private float movementSpeedBonus = 3f;
    // Max health upgrade
    [SerializeField] private float maxHealthBonus = 25f;

    // Fire-rate inc. in percentage
    [Tooltip("0.25 means a 25% increase to shots per second.")]
    [Range(0f, 0.9f)]
    [SerializeField] private float fireRateBonus = 0.25f;

    // One upgrade per capture point bool
    private bool upgradeApplied;
    // Stores player with upgrade
    private GameObject upgradedPlayer;
    // Stores upgraded movement and non-upgraded movement.
    private PlayerMovementTest upgradedPlayerMovement;

    // Apply upgrade to player
    public void ApplyUpgrade(GameObject player)
    {
        // Don't give upgrade twice
        if (upgradeApplied || player == null)
            return;

        // Find health on player
        Health playerHealth = player.GetComponentInParent<Health>();

        // Find object containing health and make player root.
        GameObject playerRoot =
            playerHealth != null
                ? playerHealth.gameObject
                : player;

        // Find upgrade receiver on player
        PlayerUpgradeReceiver receiver = playerRoot.GetComponent<PlayerUpgradeReceiver>();

        // Add receiver if not there
        if (receiver == null)
        {
            receiver = playerRoot.AddComponent<PlayerUpgradeReceiver>();
        }

        // Apply selected upgrade.
        switch (upgradeType)
        {
            case UpgradeType.MovementSpeed:
                // In receiver store the movement speed bonus
                receiver.AddMovementSpeed(movementSpeedBonus);

                // Apply speed upgrade for player movement
                PlayerMovementTest movement = playerRoot.GetComponent<PlayerMovementTest>();

                if (movement != null)
                {
                    movement.IncreaseMoveSpeed(movementSpeedBonus);
                    upgradedPlayerMovement = movement;
                }

                break;

            case UpgradeType.MaxHealth:
                // If player has no health (dead) then no more health upgrade
                if (playerHealth == null)
                {
                    UnityEngine.Debug.LogWarning(
                        "The player needs a Health component " +
                        "for a max-health upgrade."
                    );

                    return;
                }

                // Max health upgrade
                playerHealth.IncreaseMaxHealth(maxHealthBonus);
                // Store this bonus for removal later
                receiver.AddMaxHealth(maxHealthBonus);
                break;

            case UpgradeType.FireRate:
                // BowController can read this for the fire-rate increase
                receiver.AddFireRate(fireRateBonus);
                break;
        }

        upgradedPlayer = playerRoot;
        upgradeApplied = true;

        // A bit of help for when logic evades us
        UnityEngine.Debug.Log(
            $"{name}: {upgradeType} upgrade applied to " +
            $"{playerRoot.name}."
        );
    }

    // Remove capture point upgrade from player, used for when capture points are destroyed.
    public void RemoveUpgrade()
    {
        // If no upgrade then nothing to remove
        if (!upgradeApplied)
            return;

        if (upgradedPlayer != null)
        {
            // Find player upgrade values
            PlayerUpgradeReceiver receiver = upgradedPlayer.GetComponent<PlayerUpgradeReceiver>();

            if (receiver != null)
            {
                switch (upgradeType)
                {
                    // remove movement-speed buff
                    case UpgradeType.MovementSpeed:
                        receiver.AddMovementSpeed(-movementSpeedBonus);
                        break;

                    // remove Max-health buff
                    case UpgradeType.MaxHealth:
                        Health playerHealth =
                            upgradedPlayer.GetComponent<Health>();

                        if (playerHealth != null)
                        {
                            playerHealth.DecreaseMaxHealth(
                                maxHealthBonus
                            );
                        }

                        // remove stored value
                        receiver.AddMaxHealth(-maxHealthBonus);
                        break;

                    case UpgradeType.FireRate:
                        // Remove fire-rate buff.
                        receiver.AddFireRate(-fireRateBonus);
                        break;
                }
            }

            // remove movement speed change from current PlayerMovementTest (work with what I know)
            if (upgradeType == UpgradeType.MovementSpeed &&
                upgradedPlayerMovement != null)
            {
                upgradedPlayerMovement.IncreaseMoveSpeed(
                    -movementSpeedBonus
                );
            }
        }

        // Clear stored references for resetting at end of run
        upgradedPlayer = null;
        upgradedPlayerMovement = null;
        upgradeApplied = false;

        UnityEngine.Debug.Log(
            $"{name}: {upgradeType} upgrade removed."
        );
    }
}