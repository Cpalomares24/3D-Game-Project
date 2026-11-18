using UnityEngine;
using UnityEngine.AI;

// Controls enemy movement using Unity's NavMesh navigation system.
// The enemy follows an assigned target and stops when close enough.
// Targets can be assigned manually or by the WaveSpawner when spawned.
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Movement")]
    [SerializeField] private float stoppingDistance = 2f;
    [SerializeField] private float moveSpeed = 3.5f;

    // NavMeshAgent handles pathfinding and movement around obstacles.
    private NavMeshAgent agent;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        // Configure the enemy's movement using Inspector values.
        agent.speed = moveSpeed;
        agent.stoppingDistance = stoppingDistance;
    }

    private void Update()
    {
        // Do not attempt navigation without a target or valid NavMesh.
        if (target == null || !agent.isOnNavMesh)
            return;

        // Continuously update the destination so moving targets
        // can be followed instead of navigating to an old position.
        agent.SetDestination(target.position);
    }

    // Allows other scripts to change the enemy's target.
    // This will eventually let enemies switch between the player
    // and captured objectives during boss fights.
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }
}
