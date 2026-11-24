using UnityEngine;

// Chooses which target an enemy should chase and attack.
// Enemies initially target the closest valid object.
// Player targets can be abandoned when they move too far away.
// Capture-point targets remain locked until they become invalid.
[RequireComponent(typeof(EnemyAI))]
[RequireComponent(typeof(EnemyAttack))]
public class EnemyTargeting : MonoBehaviour
{
    [Header("Targeting Settings")]
    [Tooltip("Distance at which an enemy gives up chasing the player.")]
    [SerializeField] private float playerChaseRange = 12f;

    [Tooltip("Time between target validity checks.")]
    [SerializeField] private float checkInterval = 0.25f;

    private Health playerTarget;
    private Health currentTarget;
    private EnemyTargetRegistry registry;

    private EnemyAI movement;
    private EnemyAttack attack;

    private bool lockedToPoint;
    private float nextCheckTime;

    private void Awake()
    {
        movement = GetComponent<EnemyAI>();
        attack = GetComponent<EnemyAttack>();
    }

    // Called by WaveSpawner after creating the enemy.
    // Provides the player and shared capture-point registry.
    public void Initialize(
        Health player,
        EnemyTargetRegistry targetRegistry)
    {
        playerTarget = player;
        registry = targetRegistry;

        ChooseClosestTarget();
    }

    private void Update()
    {
        if (registry == null ||
            Time.time < nextCheckTime)
            return;

        nextCheckTime = Time.time + checkInterval;

        // When the current target dies, is destroyed, or
        // becomes ineligible, find the next closest target.
        if (!IsValidTarget(currentTarget))
        {
            ChooseClosestTarget();
            return;
        }

        // Once committed to a point, ignore the player.
        // This lock only ends if the point becomes invalid.
        if (lockedToPoint)
            return;

        // If the player runs too far away, redirect the
        // enemy toward an eligible capture point.
        float distanceToPlayer = Vector3.Distance(
            transform.position,
            playerTarget.transform.position
        );

        if (distanceToPlayer > playerChaseRange)
        {
            Health closestPoint =
                registry.GetClosestPoint(transform.position);

            if (closestPoint != null)
                AssignTarget(closestPoint);
        }
    }

    // Check whether an existing target can still be attacked.
    private bool IsValidTarget(Health target)
    {
        if (target == null || target.IsDead ||
            !target.isActiveAndEnabled)
            return false;

        if (target == playerTarget)
            return true;

        return registry.IsEligiblePoint(target);
    }

    // Compare the player with the nearest eligible point.
    // This runs when an enemy spawns or loses its target.
    private void ChooseClosestTarget()
    {
        Health closestPoint =
            registry.GetClosestPoint(transform.position);

        bool playerAvailable =
            playerTarget != null &&
            !playerTarget.IsDead &&
            playerTarget.isActiveAndEnabled;

        if (!playerAvailable)
        {
            AssignTarget(closestPoint);
            return;
        }

        if (closestPoint == null)
        {
            AssignTarget(playerTarget);
            return;
        }

        float playerDistance = Vector3.Distance(
            transform.position,
            playerTarget.transform.position
        );

        float pointDistance = Vector3.Distance(
            transform.position,
            closestPoint.transform.position
        );

        if (pointDistance < playerDistance)
            AssignTarget(closestPoint);
        else
            AssignTarget(playerTarget);
    }

    // Update both movement and attacking together so
    // the enemy never chases one target but attacks another.
    private void AssignTarget(Health target)
    {
        currentTarget = target;

        lockedToPoint =
            target != null && target != playerTarget;

        movement.SetTarget(
            target != null ? target.transform : null
        );

        attack.SetTarget(target);

        if (target != null)
        {
            Debug.Log(
                $"{gameObject.name} targeting {target.name}"
            );
        }
        else
        {
            Debug.Log($"{gameObject.name} has no valid target.");
        }
    }
}
 