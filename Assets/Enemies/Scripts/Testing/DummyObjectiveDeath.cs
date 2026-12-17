using UnityEngine;

// Removes the temporary capture point when its health reaches zero.
// Used only for testing enemy targeting in EnemyTest.
// The real capture-point destruction system belongs to Person 3.
[RequireComponent(typeof(Health))]
public class DummyObjectiveDeath : MonoBehaviour
{
    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        // Listen for the shared Health component's death event.
        health.OnDeath += DestroyObjective;
    }

    private void OnDisable()
    {
        // Unsubscribe when the object is disabled or destroyed.
        if (health != null)
            health.OnDeath -= DestroyObjective;
    }

    // Destroy the testing objective after enemies reduce its HP to zero.
    private void DestroyObjective()
    {
        Debug.Log("Dummy capture point destroyed!");

        Destroy(gameObject);
    }
}
