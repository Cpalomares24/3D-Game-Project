using UnityEngine;

// Handles enemy death and removal from the scene.
// Listens for the Health component's OnDeath event instead
// of repeatedly checking whether the enemy is dead.
[RequireComponent(typeof(Health))]
public class EnemyDeath : MonoBehaviour
{
    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();

        // Subscribe to the death event so Die() runs automatically
        // when this enemy's health reaches zero.
        health.OnDeath += Die;
    }

    // Removes the enemy shortly after its health reaches zero.
    // The delay can later be used for a death animation or effect.
    private void Die()
    {
        Debug.Log($"{gameObject.name} was defeated!");

        Destroy(gameObject, 0.1f);
    }

    private void OnDestroy()
    {
        // Unsubscribe when the object is destroyed to keep
        // event connections clean.
        if (health != null)
            health.OnDeath -= Die;
    }

    // Temporary testing command that defeats an enemy instantly.
    // Useful for testing waves before the player has a working weapon.
    // Access it through the EnemyDeath component's Inspector menu.
    [ContextMenu("Defeat Enemy (Play Mode)")]
    private void TestDeath()
    {
        if (Application.isPlaying)
            health.TakeDamage(9999f);
    }


    // Allows us to test the health bar without player combat.
    // Available in the component's Inspector menu during Play Mode.
    [ContextMenu("Take 10 Damage (Play Mode)")]
    private void TestDamage()
    {
        if (Application.isPlaying)
            health.TakeDamage(10f);
    }
}
