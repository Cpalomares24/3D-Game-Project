using UnityEngine;
using UnityEngine.AI;

// Plays an enemy's animations. Movement, targeting, damage and health all come from the
// other enemy scripts, this only reacts to what they do.
// The Animator needs states called Idle, Run, Hit and Death, plus the attack state below.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyAttack))]
[RequireComponent(typeof(Health))]
public class EnemyVisuals : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private string attackState = "Attack";
    [Tooltip("How long an attack plays before Run or Idle can take over.")]
    [SerializeField] private float attackTime = 0.6f;

    [Tooltip("Movement speed at which the Run animation looks right at normal speed.")]
    [SerializeField] private float runAnimationSpeed = 4.5f;
    [Tooltip("How fast it turns to face its target while standing still, in degrees per second.")]
    [SerializeField] private float turnSpeed = 540f;
    [Tooltip("How long the body stays after it dies.")]
    [SerializeField] private float corpseTime = 1.6f;

    private NavMeshAgent agent;
    private EnemyAttack attack;
    private Health health;
    private string currentState;
    private float lastHealth;
    private float busyUntil;   // an attack or flinch is playing, don't interrupt it with Run/Idle

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        attack = GetComponent<EnemyAttack>();
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        attack.OnAttack += PlayAttack;
        health.OnHealthChanged += HealthChanged;
        health.OnDeath += Die;
    }

    private void OnDisable()
    {
        attack.OnAttack -= PlayAttack;
        health.OnHealthChanged -= HealthChanged;
        health.OnDeath -= Die;
    }

    private void Start()
    {
        lastHealth = health.CurrentHealth;

        // start at a random point so a pack doesn't move in sync
        animator.Play("Idle", 0, Random.value);
        currentState = "Idle";
    }

    private void Update()
    {
        if (health.IsDead)
            return;

        float speed = agent.velocity.magnitude;
        if (speed < 0.5f)
            FaceTarget();

        if (Time.time < busyUntil)
            return;

        bool running = speed > 0.3f;
        animator.speed = running ? Mathf.Clamp(speed / runAnimationSpeed, 0.6f, 1.6f) : 1f;
        Play(running ? "Run" : "Idle", 0.12f);
    }

    // The NavMeshAgent only turns while it moves, so without this
    // an enemy that has reached its target could attack facing away from it.
    private void FaceTarget()
    {
        if (!agent.isOnNavMesh || !agent.hasPath)
            return;

        Vector3 direction = agent.destination - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
            return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
    }

    private void PlayAttack()
    {
        PlayOnce(attackState, attackTime);
    }

    private void HealthChanged(float current, float max)
    {
        bool hurt = current < lastHealth;
        lastHealth = current;

        if (hurt && current > 0f)
            PlayOnce("Hit", 0.3f);
    }

    // EnemyDeath removes the enemy almost immediately, so the model
    // is left behind to finish its death animation on its own.
    private void Die()
    {
        animator.speed = 1f;
        animator.transform.SetParent(null, true);
        animator.CrossFadeInFixedTime("Death", 0.05f, 0, 0f);
        Destroy(animator.gameObject, corpseTime);
    }

    private void PlayOnce(string state, float duration)
    {
        if (health.IsDead)
            return;

        busyUntil = Time.time + duration;
        animator.speed = 1f;
        currentState = state;
        animator.CrossFadeInFixedTime(state, 0.03f, 0, 0f);
    }

    private void Play(string state, float fade)
    {
        if (currentState == state)
            return;

        currentState = state;
        animator.CrossFadeInFixedTime(state, fade);
    }
}
