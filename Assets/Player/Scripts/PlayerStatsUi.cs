using UnityEngine;
using TMPro;

// Displays current player upgrade bonuses on the HUD.
public class PlayerStatsUI : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerUpgradeReceiver upgrades;

    [Header("HUD Text")]
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private TMP_Text fireRateText;

    private void Update()
    {
        if (upgrades == null)
            return;

        // Show the movement-speed bonus.
        if (speedText != null)
        {
            speedText.text =
                $"SPEED +{upgrades.MovementSpeedBonus:0.#}";
        }

        // Show the current firing-rate multiplier.
        if (fireRateText != null)
        {
            fireRateText.text =
                $"FIRE RATE {upgrades.FireRateMultiplier:0.00}x";
        }
    }
}
