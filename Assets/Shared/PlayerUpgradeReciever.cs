using UnityEngine;


// Stores upgrades earned from capture points for player system.
public class PlayerUpgradeReceiver : MonoBehaviour
{
    // Upgrades
    public float MovementSpeedBonus { get; private set; }
    public float MaxHealthBonus { get; private set; }
    public float FireRateBonus { get; private set; }

    // 1 means normal movement speed.
    public float MovementSpeedMultiplier =>
        1f + Mathf.Max(0f, MovementSpeedBonus);

    // 1 means normal fire rate.
    public float FireRateMultiplier =>
        1f + Mathf.Max(0f, FireRateBonus);

    // Normal weapon cooldown to updraded cooldown. 
    public float GetAdjustedFireCooldown(float baseCooldown)
    {
        return baseCooldown / FireRateMultiplier;
    }

    // Movement upgrade
    public void AddMovementSpeed(float amount)
    {
        MovementSpeedBonus =
            Mathf.Max(0f, MovementSpeedBonus + amount);
    }

    // Health upgrade
    public void AddMaxHealth(float amount)
    {
        MaxHealthBonus =
            Mathf.Max(0f, MaxHealthBonus + amount);
    }

    // FireRate upgrade
    public void AddFireRate(float amount)
    {
        FireRateBonus =
            Mathf.Max(0f, FireRateBonus + amount);
    }
}