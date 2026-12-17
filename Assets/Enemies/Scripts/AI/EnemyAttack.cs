using System;
using UnityEngine;

// Handles basic enemy attacks against an assigned target.
// The enemy attacks when the target is within range and the
// cooldown has finished. Damage is applied through Health.cs.
public class EnemyAttack : MonoBehaviour
{
    [Header("Attack Settings")]
    [SerializeField] private float attackDamage = 10f;
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackCooldown = 1.5f;

    [Header("Target")]
    [SerializeField] private Health targetHealth;

    // Stores when the enemy is allowed to attack again.
    private float nextAttackTime;

    // Lets other scripts react to each attack, such as playing an animation.
    public event Action OnAttack;

    private void Update()
    {
        // Stop attacking if there is no target or it has already died.
        if (targetHealth == null || targetHealth.IsDead)
            return;

        float distance = Vector3.Distance(
            transform.position,
            targetHealth.transform.position
        );

        // Both conditions must be met before attacking:
        // the target must be close enough and the cooldown must be over.
        if (distance <= attackRange &&
            Time.time >= nextAttackTime)
        {
            Attack();
        }
    }

    // Deals damage to the target and starts the next attack cooldown.
    private void Attack()
    {
        targetHealth.TakeDamage(attackDamage);

        nextAttackTime = Time.time + attackCooldown;
        OnAttack?.Invoke();

        Debug.Log(
            $"{gameObject.name} attacked {targetHealth.name}"
        );
    }

    // Assigns a new target for the enemy to attack.
    // Since this accepts a Health component, the same attack system
    // can damage players, capture points, or other destructible objects.
    public void SetTarget(Health newTarget)
    {
        targetHealth = newTarget;
    }
}
