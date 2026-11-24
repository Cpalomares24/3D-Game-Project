using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Controls the Sentinel boss: waking up, chasing the player inside its arena,
// telegraphed slam attacks, hit reactions, and death.
//
// Game flow (Person 5) should call StartFight() when the boss phase begins
// and listen to OnBossDefeated for the victory condition.
// Health comes from the shared Health script, so UI can read it directly.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Health))]
public class BossController : MonoBehaviour
{
    private enum BossState { Dormant, Awakening, Chasing, SlamWindup, SlamRecover, Dead }

    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Fight Start")]
    [Tooltip("Starts the fight as soon as the scene plays. Turn off when game flow calls StartFight().")]
    [SerializeField] private bool startOnPlay = true;
    [SerializeField] private float awakenDuration = 2f;

    [Header("Arena")]
    [Tooltip("Center of the area the boss is restricted to. Uses the spawn position if empty.")]
    [SerializeField] private Transform arenaCenter;
    [SerializeField] private float arenaRadius = 15f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Slam Attack")]
    [SerializeField] private float slamTriggerRange = 4.5f;
    [SerializeField] private float slamRadius = 4.5f;
    [SerializeField] private float slamForwardOffset = 1f;
    [SerializeField] private float slamDamage = 25f;
    [SerializeField] private float slamCooldown = 2.5f;
    [Tooltip("Seconds from the start of the Slam animation to the fists hitting the ground (frame 21 at 24 fps).")]
    [SerializeField] private float slamImpactTime = 0.875f;
    [Tooltip("Total length of the Slam animation (40 frames at 24 fps).")]
    [SerializeField] private float slamDuration = 1.667f;
    [SerializeField] private Color telegraphColor = new Color(1f, 0.15f, 0.05f, 0.45f);

    [Header("Hit Reaction")]
    [SerializeField] private float hitReactionCooldown = 1f;

    // Raised once when the boss dies. Game flow uses this for the win condition.
    public event Action OnBossDefeated;

    public bool IsDead => state == BossState.Dead;
    public bool FightStarted => state != BossState.Dormant;
    public Health Health => health;

    // Animator state names. These match the states in SentinelAnimator.controller.
    private const string AnimIdle = "Idle";
    private const string AnimAwaken = "Awaken";
    private const string AnimSlam = "Slam";
    private const string AnimHit = "Hit";
    private const string AnimDeath = "Death";

    private NavMeshAgent agent;
    private Health health;
    private Animator animator;

    private BossState state = BossState.Dormant;
    private float stateTimer;
    private float nextSlamTime;
    private float nextHitReactionTime;
    private bool slamLanded;
    private float lastHealth;
    private Vector3 arenaOrigin;

    private Transform telegraphRoot;
    private Transform telegraphFill;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        animator = GetComponentInChildren<Animator>();

        agent.speed = moveSpeed;
        agent.angularSpeed = turnSpeed;
        agent.stoppingDistance = slamTriggerRange * 0.8f;

        arenaOrigin = arenaCenter != null ? arenaCenter.position : transform.position;
        BuildTelegraph();
    }

    private void OnEnable()
    {
        health.OnHealthChanged += HandleHealthChanged;
        health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        health.OnHealthChanged -= HandleHealthChanged;
        health.OnDeath -= HandleDeath;
    }

    private void Start()
    {
        lastHealth = health.CurrentHealth;

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                target = player.transform;
        }

        // Hold the first frame of Awaken (boss underground) until the fight starts.
        PlayAnim(AnimAwaken, 0f);
        if (animator != null)
            animator.speed = 0f;

        if (startOnPlay)
            StartFight();
    }

    // Called by game flow when the boss phase begins.
    public void StartFight()
    {
        if (state != BossState.Dormant)
            return;

        if (animator != null)
            animator.speed = 1f;
        PlayAnim(AnimAwaken, 0f);
        SetState(BossState.Awakening);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    private void Update()
    {
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case BossState.Awakening:
                if (stateTimer >= awakenDuration)
                {
                    PlayAnim(AnimIdle);
                    SetState(BossState.Chasing);
                }
                break;

            case BossState.Chasing:
                UpdateChasing();
                break;

            case BossState.SlamWindup:
                UpdateSlam();
                break;

            case BossState.SlamRecover:
                if (stateTimer >= slamDuration - slamImpactTime)
                {
                    PlayAnim(AnimIdle);
                    SetState(BossState.Chasing);
                }
                break;
        }
    }

    // ------------------------------------------------------------ chasing

    private void UpdateChasing()
    {
        if (target == null || !agent.isOnNavMesh)
            return;

        // Follow the target, but never leave the arena circle.
        Vector3 destination = ClampToArena(target.position);
        agent.isStopped = false;
        agent.SetDestination(destination);

        float distance = FlatDistance(transform.position, target.position);
        if (distance <= slamTriggerRange)
            FaceTarget();

        if (distance <= slamTriggerRange && Time.time >= nextSlamTime)
            BeginSlam();
    }

    private Vector3 ClampToArena(Vector3 position)
    {
        Vector3 offset = position - arenaOrigin;
        offset.y = 0f;
        if (offset.magnitude > arenaRadius)
            offset = offset.normalized * arenaRadius;
        return arenaOrigin + offset;
    }

    // ------------------------------------------------------------ slam

    private void BeginSlam()
    {
        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
        slamLanded = false;
        PlayAnim(AnimSlam, 0.1f);
        SetState(BossState.SlamWindup);
        telegraphRoot.gameObject.SetActive(true);
        UpdateTelegraph(0f);
    }

    private void UpdateSlam()
    {
        // Keep turning toward the player for most of the wind-up so dodging takes timing.
        if (stateTimer < slamImpactTime * 0.6f)
            FaceTarget();

        UpdateTelegraph(Mathf.Clamp01(stateTimer / slamImpactTime));

        if (!slamLanded && stateTimer >= slamImpactTime)
        {
            slamLanded = true;
            DealSlamDamage();
            telegraphRoot.gameObject.SetActive(false);
            nextSlamTime = Time.time + slamCooldown;
            SetState(BossState.SlamRecover);
        }
    }

    private Vector3 SlamCenter()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        return transform.position + forward.normalized * slamForwardOffset;
    }

    private void DealSlamDamage()
    {
        Vector3 center = SlamCenter();
        var alreadyHit = new HashSet<Health>();

        foreach (Collider hit in Physics.OverlapSphere(center, slamRadius))
        {
            Health victim = hit.GetComponentInParent<Health>();
            if (victim == null || victim == health || !alreadyHit.Add(victim))
                continue;

            victim.TakeDamage(slamDamage);
        }
    }

    // ------------------------------------------------------------ hit & death

    private void HandleHealthChanged(float current, float max)
    {
        bool tookDamage = current < lastHealth;
        lastHealth = current;

        if (!tookDamage || IsDead || current <= 0f)
            return;

        // Flinch only while moving, so attacks are not cancelled by every bullet.
        if (state == BossState.Chasing && Time.time >= nextHitReactionTime)
        {
            nextHitReactionTime = Time.time + hitReactionCooldown;
            PlayAnim(AnimHit, 0.05f);
            Invoke(nameof(ReturnToIdleAfterHit), 0.5f);
        }
    }

    private void ReturnToIdleAfterHit()
    {
        if (state == BossState.Chasing)
            PlayAnim(AnimIdle, 0.15f);
    }

    private void HandleDeath()
    {
        if (state == BossState.Dead)
            return;

        SetState(BossState.Dead);
        CancelInvoke();

        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
        agent.enabled = false;

        telegraphRoot.gameObject.SetActive(false);
        PlayAnim(AnimDeath, 0.1f);

        OnBossDefeated?.Invoke();
        Debug.Log($"{name} was defeated.");
    }

    // ------------------------------------------------------------ helpers

    private void SetState(BossState newState)
    {
        state = newState;
        stateTimer = 0f;
    }

    private void PlayAnim(string stateName, float fade = 0.15f)
    {
        if (animator == null)
            return;

        if (fade <= 0f)
            animator.Play(stateName, 0, 0f);
        else
            animator.CrossFadeInFixedTime(stateName, fade);
    }

    private void FaceTarget()
    {
        if (target == null)
            return;

        Vector3 direction = target.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
            return;

        Quaternion look = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, look, turnSpeed * Time.deltaTime);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // The telegraph is a flat red circle on the ground: a faint outline at full size
    // and a fill that grows until the slam lands.
    private void BuildTelegraph()
    {
        telegraphRoot = new GameObject("SlamTelegraph").transform;
        telegraphRoot.SetParent(transform, false);

        var material = new Material(Shader.Find("Sprites/Default")) { color = telegraphColor };

        Transform outline = CreateDisc("Outline", material, telegraphRoot);
        outline.localScale = new Vector3(slamRadius * 2f, 0.01f, slamRadius * 2f);
        outline.GetComponent<Renderer>().material.color =
            new Color(telegraphColor.r, telegraphColor.g, telegraphColor.b, telegraphColor.a * 0.4f);

        telegraphFill = CreateDisc("Fill", material, telegraphRoot);

        telegraphRoot.gameObject.SetActive(false);
    }

    private static Transform CreateDisc(string discName, Material material, Transform parent)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = discName;
        Destroy(disc.GetComponent<Collider>());
        disc.GetComponent<Renderer>().sharedMaterial = material;
        disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        disc.transform.SetParent(parent, false);
        return disc.transform;
    }

    private void UpdateTelegraph(float progress)
    {
        Vector3 center = SlamCenter();
        center.y = transform.position.y + 0.05f;
        telegraphRoot.position = center;
        telegraphRoot.rotation = Quaternion.identity;

        float size = slamRadius * 2f * progress;
        telegraphFill.localScale = new Vector3(size, 0.02f, size);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Application.isPlaying ? arenaOrigin
            : (arenaCenter != null ? arenaCenter.position : transform.position);

        Gizmos.color = Color.yellow;
        DrawCircle(origin, arenaRadius);

        Gizmos.color = Color.red;
        DrawCircle(transform.position + transform.forward * slamForwardOffset, slamRadius);
    }

    private static void DrawCircle(Vector3 center, float radius)
    {
        const int segments = 48;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
}
