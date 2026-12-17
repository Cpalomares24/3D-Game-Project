using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Sentinel boss AI. Wakes up, chases the player around its arena, and uses
// three attacks (slam, charge, shoot) that unlock as its health drops.
//
// Game flow: call StartFight() when the boss phase starts and listen to
// OnBossDefeated for the win. Boss HP is on the shared Health script.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Health))]
public class BossController : MonoBehaviour, IBoss
{
    private enum BossState
    {
        Dormant, Awakening, Chasing, Idle,
        SlamWindup, SlamRecover,
        ChargeWindup, Charging, ChargeRecover,
        Shooting,
        Dead
    }

    [Header("Target")]
    [SerializeField] private Transform target;
    [Tooltip("Only objects with this tag take damage, so the boss doesn't hit enemies or capture points.")]
    [SerializeField] private string damageTag = "Player";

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
    [Tooltip("Short pause after any attack before the next one can start.")]
    [SerializeField] private float attackGap = 0.6f;

    [Header("Slam Attack (all phases)")]
    [SerializeField] private float slamTriggerRange = 4.5f;
    [SerializeField] private float slamRadius = 4.5f;
    [SerializeField] private float slamForwardOffset = 1f;
    [SerializeField] private float slamDamage = 25f;
    [SerializeField] private float slamCooldown = 2.5f;
    [Tooltip("Seconds from the start of the Slam animation to the fists hitting the ground (frame 21 at 24 fps).")]
    [SerializeField] private float slamImpactTime = 0.875f;
    [Tooltip("Total length of the Slam animation (40 frames at 24 fps).")]
    [SerializeField] private float slamDuration = 1.667f;

    [Header("Charge Attack (phase 2+)")]
    [SerializeField] private float chargeMinRange = 8f;
    [SerializeField] private float chargeWindupTime = 0.9f;
    [SerializeField] private float chargeSpeed = 18f;
    [SerializeField] private float chargeDistance = 16f;
    [SerializeField] private float chargeHitRadius = 2.2f;
    [SerializeField] private float chargeDamage = 30f;
    [SerializeField] private float chargeRecoverTime = 1.2f;
    [SerializeField] private float chargeCooldown = 6f;

    [Header("Shoot Attack (phase 2+)")]
    [SerializeField] private float shootMinRange = 6f;
    [SerializeField] private float shootMaxRange = 22f;
    [Tooltip("Seconds into the Shoot animation when the projectiles fire (frame 12 at 24 fps).")]
    [SerializeField] private float shootFireTime = 0.5f;
    [SerializeField] private float shootDuration = 1f;
    [SerializeField] private float shootCooldown = 4f;
    [SerializeField] private int projectilesPhase2 = 3;
    [SerializeField] private int projectilesPhase3 = 5;
    [SerializeField] private float projectileSpread = 40f;
    [SerializeField] private float projectileSpeed = 12f;
    [SerializeField] private float projectileDamage = 10f;

    [Header("Phases")]
    [Tooltip("Health fraction where phase 2 starts (charge and shoot unlock).")]
    [SerializeField, Range(0f, 1f)] private float phase2Threshold = 0.66f;
    [Tooltip("Health fraction where phase 3 starts (faster, more projectiles).")]
    [SerializeField, Range(0f, 1f)] private float phase3Threshold = 0.33f;
    [SerializeField] private float phase3SpeedMultiplier = 1.35f;
    [SerializeField] private float phase3CooldownMultiplier = 0.7f;

    [Header("Visuals")]
    [SerializeField] private Color telegraphColor = new Color(1f, 0.15f, 0.05f, 0.45f);
    [SerializeField] private float hitReactionCooldown = 1f;

    // Fires once when the boss dies (for the win condition)
    public event Action OnBossDefeated;
    // Fires when the boss hits phase 2 or 3
    public event Action<int> OnPhaseChanged;

    // Tells other scripts (like SentinelAudio) what it's doing
    public enum Moment { Awaken, SlamHit, ChargeWindup, Charge, Shoot }
    public event Action<Moment> OnMoment;

    public bool IsDead => state == BossState.Dead;
    public bool FightStarted => state != BossState.Dormant;
    public int Phase => phase;
    public Health Health => health;

    // Have to match the state names in SentinelAnimator.controller
    private const string AnimIdle = "Idle";
    private const string AnimAwaken = "Awaken";
    private const string AnimSlam = "Slam";
    private const string AnimChargeWindup = "ChargeWindup";
    private const string AnimCharge = "Charge";
    private const string AnimShoot = "Shoot";
    private const string AnimHit = "Hit";
    private const string AnimDeath = "Death";

    private NavMeshAgent agent;
    private Health health;
    private Animator animator;
    private Light coreLight;
    private float baseLightIntensity;

    private BossState state = BossState.Dormant;
    private int phase = 1;
    private float stateTimer;
    private float nextAttackTime;
    private float nextSlamTime;
    private float nextChargeTime;
    private float nextShootTime;
    private float nextHitReactionTime;
    private bool attackLanded;
    private float lastHealth;
    private Vector3 arenaOrigin;
    private Health targetHealth;

    private Vector3 chargeDirection;
    private float chargeTravelled;

    private Material telegraphMaterial;
    private Transform slamTelegraph;
    private Transform slamFill;
    private Transform chargeTelegraph;
    private Transform chargeFill;

    // ------------------------------------------------------------ setup

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        animator = GetComponentInChildren<Animator>();
        coreLight = GetComponentInChildren<Light>();
        if (coreLight != null)
            baseLightIntensity = coreLight.intensity;

        agent.speed = moveSpeed;
        agent.angularSpeed = turnSpeed;
        agent.stoppingDistance = slamTriggerRange * 0.8f;

        arenaOrigin = arenaCenter != null ? arenaCenter.position : transform.position;
        BuildTelegraphs();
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
        SetTarget(target);

        // Freeze on the first frame of Awaken (still underground) until the fight starts
        PlayAnim(AnimAwaken, 0f);
        if (animator != null)
            animator.speed = 0f;

        if (startOnPlay)
            StartFight();
    }

    public void StartFight()
    {
        if (state != BossState.Dormant)
            return;

        if (animator != null)
            animator.speed = 1f;
        PlayAnim(AnimAwaken, 0f);
        SetState(BossState.Awakening);
        OnMoment?.Invoke(Moment.Awaken);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        targetHealth = target != null ? target.GetComponentInParent<Health>() : null;
    }

    // ------------------------------------------------------------ state machine

    private void Update()
    {
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case BossState.Awakening:
                if (stateTimer >= awakenDuration)
                    ReturnToChase();
                break;

            case BossState.Chasing:
                UpdateChasing();
                break;

            case BossState.Idle:
                // player is dead, just wait
                if (HasLivingTarget())
                    ReturnToChase();
                break;

            case BossState.SlamWindup:
                UpdateSlam();
                break;

            case BossState.SlamRecover:
                if (stateTimer >= slamDuration - slamImpactTime)
                    ReturnToChase();
                break;

            case BossState.ChargeWindup:
                UpdateChargeWindup();
                break;

            case BossState.Charging:
                UpdateCharging();
                break;

            case BossState.ChargeRecover:
                if (stateTimer >= chargeRecoverTime)
                    ReturnToChase();
                break;

            case BossState.Shooting:
                UpdateShooting();
                break;
        }
    }

    private void ReturnToChase()
    {
        PlayAnim(AnimIdle);
        SetState(BossState.Chasing);
    }

    // ------------------------------------------------------------ chasing

    private void UpdateChasing()
    {
        if (!HasLivingTarget())
        {
            StopMoving();
            PlayAnim(AnimIdle);
            SetState(BossState.Idle);
            return;
        }

        if (!agent.isOnNavMesh)
            return;

        // chase the player but stay inside the arena
        agent.isStopped = false;
        agent.SetDestination(ClampToArena(target.position));

        float distance = FlatDistance(transform.position, target.position);
        if (distance <= slamTriggerRange)
            FaceTarget();

        if (Time.time >= nextAttackTime)
            ChooseAttack(distance);
    }

    // Slam if close. From phase 2 on, charge if far away or shoot at mid range.
    private void ChooseAttack(float distance)
    {
        if (distance <= slamTriggerRange && Time.time >= nextSlamTime)
        {
            BeginSlam();
            return;
        }

        if (phase < 2)
            return;

        if (distance >= chargeMinRange && Time.time >= nextChargeTime)
        {
            BeginChargeWindup();
            return;
        }

        if (distance >= shootMinRange && distance <= shootMaxRange && Time.time >= nextShootTime)
            BeginShoot();
    }

    private Vector3 ClampToArena(Vector3 position)
    {
        Vector3 offset = position - arenaOrigin;
        offset.y = 0f;
        if (offset.magnitude > arenaRadius)
            offset = offset.normalized * arenaRadius;
        return arenaOrigin + offset;
    }

    private bool HasLivingTarget()
    {
        return target != null && (targetHealth == null || !targetHealth.IsDead);
    }

    // ------------------------------------------------------------ slam

    private void BeginSlam()
    {
        StopMoving();
        attackLanded = false;
        PlayAnim(AnimSlam, 0.1f);
        SetState(BossState.SlamWindup);
        slamTelegraph.gameObject.SetActive(true);
        UpdateSlamTelegraph(0f);
    }

    private void UpdateSlam()
    {
        // Stop turning partway through so the player has a chance to dodge
        if (stateTimer < slamImpactTime * 0.6f)
            FaceTarget();

        UpdateSlamTelegraph(Mathf.Clamp01(stateTimer / slamImpactTime));

        if (!attackLanded && stateTimer >= slamImpactTime)
        {
            attackLanded = true;
            DamageInRadius(SlamCenter(), slamRadius, slamDamage);
            slamTelegraph.gameObject.SetActive(false);
            nextSlamTime = Time.time + Cooldown(slamCooldown);
            nextAttackTime = Time.time + attackGap;
            SetState(BossState.SlamRecover);
            OnMoment?.Invoke(Moment.SlamHit);
        }
    }

    private Vector3 SlamCenter()
    {
        return transform.position + FlatForward() * slamForwardOffset;
    }

    // ------------------------------------------------------------ charge

    private void BeginChargeWindup()
    {
        StopMoving();
        PlayAnim(AnimChargeWindup, 0.1f);
        SetState(BossState.ChargeWindup);
        OnMoment?.Invoke(Moment.ChargeWindup);
        chargeTelegraph.gameObject.SetActive(true);
    }

    private void UpdateChargeWindup()
    {
        // Same idea as the slam, lock the direction near the end so it can be sidestepped
        if (stateTimer < chargeWindupTime * 0.7f)
            FaceTarget();

        UpdateChargeTelegraph(Mathf.Clamp01(stateTimer / chargeWindupTime));

        if (stateTimer >= chargeWindupTime)
        {
            chargeDirection = FlatForward();
            chargeTravelled = 0f;
            attackLanded = false;
            chargeTelegraph.gameObject.SetActive(false);
            PlayAnim(AnimCharge, 0.05f);
            SetState(BossState.Charging);
            OnMoment?.Invoke(Moment.Charge);
        }
    }

    private void UpdateCharging()
    {
        float step = CurrentSpeed(chargeSpeed) * Time.deltaTime;
        Vector3 next = transform.position + chargeDirection * step;

        // stop at the arena edge or after going the full distance
        bool leavingArena = FlatDistance(next, arenaOrigin) > arenaRadius;
        if (leavingArena || chargeTravelled >= chargeDistance)
        {
            EndCharge();
            return;
        }

        if (agent.isOnNavMesh)
            agent.Move(chargeDirection * step);
        else
            transform.position = next;
        chargeTravelled += step;

        // only hit once per charge
        if (!attackLanded)
            attackLanded = DamageInRadius(transform.position, chargeHitRadius, chargeDamage);
    }

    private void EndCharge()
    {
        PlayAnim(AnimIdle, 0.2f);
        nextChargeTime = Time.time + Cooldown(chargeCooldown);
        nextAttackTime = Time.time + attackGap;
        SetState(BossState.ChargeRecover);
    }

    // ------------------------------------------------------------ shoot

    private void BeginShoot()
    {
        StopMoving();
        attackLanded = false;
        PlayAnim(AnimShoot, 0.1f);
        SetState(BossState.Shooting);
    }

    private void UpdateShooting()
    {
        FaceTarget();

        if (!attackLanded && stateTimer >= shootFireTime)
        {
            attackLanded = true;
            FireProjectiles();
            OnMoment?.Invoke(Moment.Shoot);
        }

        if (stateTimer >= shootDuration)
        {
            nextShootTime = Time.time + Cooldown(shootCooldown);
            nextAttackTime = Time.time + attackGap;
            ReturnToChase();
        }
    }

    private void FireProjectiles()
    {
        if (target == null)
            return;

        // shoot from the core, aimed a bit above the player's feet
        Vector3 origin = coreLight != null ? coreLight.transform.position : transform.position + Vector3.up * 3f;
        Vector3 aimPoint = target.position + Vector3.up * 0.8f;
        Vector3 aim = (aimPoint - origin).normalized;

        int count = phase >= 3 ? projectilesPhase3 : projectilesPhase2;
        for (int i = 0; i < count; i++)
        {
            // spread them out in a fan
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = Mathf.Lerp(-projectileSpread / 2f, projectileSpread / 2f, t);
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * aim;

            BossProjectile.Spawn(origin + direction * 1.2f, direction, projectileSpeed,
                projectileDamage, damageTag, new Color(1f, 0.35f, 0.08f), this);
        }
    }

    // ------------------------------------------------------------ damage

    // Hits everything with the damage tag in range. Returns true if it hit something.
    private bool DamageInRadius(Vector3 center, float radius, float damage)
    {
        var alreadyHit = new HashSet<Health>();
        bool hitSomething = false;

        foreach (Collider hit in Physics.OverlapSphere(center, radius))
        {
            Health victim = hit.GetComponentInParent<Health>();
            if (victim == null || victim == health || victim.IsDead || !victim.CompareTag(damageTag))
                continue;
            if (!alreadyHit.Add(victim))
                continue;

            victim.TakeDamage(damage);
            hitSomething = true;
        }

        return hitSomething;
    }

    // ------------------------------------------------------------ health, phases, death

    private void HandleHealthChanged(float current, float max)
    {
        bool tookDamage = current < lastHealth;
        lastHealth = current;

        if (!tookDamage || IsDead || current <= 0f)
            return;

        UpdatePhase(current / max);

        // only flinch while chasing so arrows don't cancel its attacks
        if (state == BossState.Chasing && Time.time >= nextHitReactionTime)
        {
            nextHitReactionTime = Time.time + hitReactionCooldown;
            PlayAnim(AnimHit, 0.05f);
            Invoke(nameof(ReturnToIdleAfterHit), 0.5f);
        }
    }

    private void UpdatePhase(float healthFraction)
    {
        int newPhase = healthFraction <= phase3Threshold ? 3
            : healthFraction <= phase2Threshold ? 2 : 1;

        // phases only go up (healing shouldn't put it back to phase 1)
        if (newPhase <= phase)
            return;

        phase = newPhase;

        if (phase == 3)
        {
            // Left the animation speed alone so the hit timings still line up
            agent.speed = moveSpeed * phase3SpeedMultiplier;
            if (coreLight != null)
                coreLight.intensity = baseLightIntensity * 2f;
        }

        // so the new attacks show up right away
        nextChargeTime = Mathf.Min(nextChargeTime, Time.time + 1f);
        nextShootTime = Mathf.Min(nextShootTime, Time.time + 1f);

        OnPhaseChanged?.Invoke(phase);
        Debug.Log($"{name} entered phase {phase}.");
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

        StopMoving();
        agent.enabled = false;

        slamTelegraph.gameObject.SetActive(false);
        chargeTelegraph.gameObject.SetActive(false);
        if (animator != null)
            animator.speed = 1f;
        if (coreLight != null)
            coreLight.intensity = baseLightIntensity * 0.3f;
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

    private void StopMoving()
    {
        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private float Cooldown(float baseCooldown)
    {
        return phase >= 3 ? baseCooldown * phase3CooldownMultiplier : baseCooldown;
    }

    private float CurrentSpeed(float baseSpeed)
    {
        return phase >= 3 ? baseSpeed * phase3SpeedMultiplier : baseSpeed;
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

    private Vector3 FlatForward()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        return forward.normalized;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ------------------------------------------------------------ warning shapes

    // Red warning shapes on the ground. Faint outline shows the full area and
    // the solid part fills up until the attack hits.
    private void BuildTelegraphs()
    {
        telegraphMaterial = new Material(Shader.Find("Sprites/Default")) { color = telegraphColor };
        Color faint = new Color(telegraphColor.r, telegraphColor.g, telegraphColor.b, telegraphColor.a * 0.4f);

        slamTelegraph = new GameObject("SlamTelegraph").transform;
        slamTelegraph.SetParent(transform, false);
        Transform outline = CreateShape("Outline", PrimitiveType.Cylinder, slamTelegraph, faint);
        outline.localScale = new Vector3(slamRadius * 2f, 0.01f, slamRadius * 2f);
        slamFill = CreateShape("Fill", PrimitiveType.Cylinder, slamTelegraph, telegraphColor);
        slamTelegraph.gameObject.SetActive(false);

        chargeTelegraph = new GameObject("ChargeTelegraph").transform;
        chargeTelegraph.SetParent(transform, false);
        Transform lane = CreateShape("Lane", PrimitiveType.Cube, chargeTelegraph, faint);
        lane.localScale = new Vector3(chargeHitRadius * 2f, 0.01f, chargeDistance);
        lane.localPosition = new Vector3(0f, 0f, chargeDistance / 2f);
        chargeFill = CreateShape("Fill", PrimitiveType.Cube, chargeTelegraph, telegraphColor);
        chargeTelegraph.gameObject.SetActive(false);
    }

    private Transform CreateShape(string shapeName, PrimitiveType type, Transform parent, Color color)
    {
        GameObject shape = GameObject.CreatePrimitive(type);
        shape.name = shapeName;
        Destroy(shape.GetComponent<Collider>());
        Renderer renderer = shape.GetComponent<Renderer>();
        renderer.sharedMaterial = telegraphMaterial;
        renderer.material.color = color;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shape.transform.SetParent(parent, false);
        return shape.transform;
    }

    private void UpdateSlamTelegraph(float progress)
    {
        Vector3 center = SlamCenter();
        center.y = transform.position.y + 0.05f;
        slamTelegraph.position = center;
        slamTelegraph.rotation = Quaternion.identity;

        float size = slamRadius * 2f * progress;
        slamFill.localScale = new Vector3(size, 0.02f, size);
    }

    private void UpdateChargeTelegraph(float progress)
    {
        chargeTelegraph.position = transform.position + Vector3.up * 0.05f;
        chargeTelegraph.rotation = Quaternion.LookRotation(FlatForward());

        // don't draw past the arena edge since the charge stops there
        float length = Mathf.Min(chargeDistance, DistanceToArenaEdge()) * progress;
        chargeFill.localScale = new Vector3(chargeHitRadius * 2f, 0.02f, length);
        chargeFill.localPosition = new Vector3(0f, 0f, length / 2f);
    }

    private float DistanceToArenaEdge()
    {
        // ray vs circle: how far forward until we leave the arena
        Vector3 offset = transform.position - arenaOrigin;
        offset.y = 0f;
        Vector3 dir = FlatForward();
        float b = Vector3.Dot(offset, dir);
        float c = offset.sqrMagnitude - arenaRadius * arenaRadius;
        return Mathf.Max(0f, -b + Mathf.Sqrt(Mathf.Max(0f, b * b - c)));
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Application.isPlaying ? arenaOrigin
            : (arenaCenter != null ? arenaCenter.position : transform.position);

        Gizmos.color = Color.yellow;
        DrawCircle(origin, arenaRadius);

        Gizmos.color = Color.red;
        DrawCircle(transform.position + transform.forward * slamForwardOffset, slamRadius);

        Gizmos.color = new Color(1f, 0.5f, 0f);
        DrawCircle(transform.position, chargeMinRange);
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
