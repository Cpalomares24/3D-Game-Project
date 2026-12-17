using System;
using UnityEngine;

// Shared health system used by players, enemies, bosses, and capture points.
// Handles damage, healing, and death notifications.
// Other scripts can listen for health changes or death using events.
public class Health : MonoBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float maxHealth = 100f;

    // Current health can be read by other scripts but only changed here.
    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public bool IsDead => CurrentHealth <= 0f;

    // These events notify other systems when health changes or reaches zero.
    // OnHealthChanged sends the current and maximum health values.
    // OnDeath allows scripts like EnemyDeath to respond to an object's death.
    public event Action<float, float> OnHealthChanged;
    public event Action OnDeath;

    // (Evan's insertion) Adds maximum health and immediately grants the added health.
    public void IncreaseMaxHealth(
        float amount,
        bool healByIncrease = true)
    {
        if (amount <= 0f)
            return;

        maxHealth += amount;

        if (healByIncrease && !IsDead)
            CurrentHealth += amount;

        CurrentHealth = Mathf.Min(CurrentHealth, maxHealth);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    // Removes maximum health from health upgrade.
    public void DecreaseMaxHealth(float amount)
    {
        if (amount <= 0f)
            return;

        maxHealth = Mathf.Max(1f, maxHealth - amount);
        CurrentHealth = Mathf.Min(CurrentHealth, maxHealth);

        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    // Applies damage while preventing health from dropping below zero.
    // Once health reaches zero, the death event is triggered.
    public void TakeDamage(float damage)
    {
        // Ignore damage if the object is already dead or damage is invalid.
        if (IsDead || damage <= 0f)
            return;

        CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);

        // Notify other scripts so they can update health bars or effects.
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        Debug.Log(
            $"{gameObject.name} took {damage} damage. HP: {CurrentHealth}"
        );

        // Notify any scripts waiting for this object's death.
        if (IsDead)
            OnDeath?.Invoke();
    }

    // Restores health without exceeding the object's maximum health.
    // Dead objects cannot be healed.
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f)
            return;

        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);

        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}