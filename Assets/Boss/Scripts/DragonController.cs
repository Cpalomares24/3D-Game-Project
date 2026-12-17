using System;
using UnityEngine;

// The Cinder Wyrm boss fight.
//
// Phase 1 (ground): walks after the player, bites, whips its tail at anyone
//   behind it and breathes fire. Its throat glows before it breathes, and
//   enough damage to the throat makes it choke and get stunned.
// Phase 2 (66% health): roars, takes off and circles the arena dropping
//   fireballs that leave burning ground. Breaking both wings brings it crashing
//   down, stunned. If you can't, it lands on its own after a while.
// Phase 3 (33% health): lands for good, roars and gets faster, and sweeps
//   its fire breath from side to side.
//
// Every roar opens its chest plates for a moment, so the glowing heart takes huge damage.
// Damage comes in through DragonHitZone parts so arrows can hit weak spots.
public class DragonController : MonoBehaviour, IBoss
{
    private enum State
    {
        Dormant, Roaring, Idle, Walking, Bite, TailSwipe, FireCharge, FireBreath,
        Flying, Crashing, Stunned, Dead
    }

    [Header("Setup")]
    [SerializeField] private Animator animator;
    [SerializeField] private Transform target;
    [SerializeField] private string damageTag = "Player";
    [SerializeField] private bool startOnPlay = true;
    [SerializeField] private bool showHints = true;

    [Header("Arena")]
    [SerializeField] private Vector3 arenaCenter = Vector3.zero;
    [SerializeField] private float arenaRadius = 26f;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float turnSpeed = 70f;
    [SerializeField] private float thinkDelay = 0.8f;

    [Header("Bite")]
    [SerializeField] private float biteRange = 9f;
    [SerializeField] private float biteDamage = 30f;
    [SerializeField] private float biteRadius = 3f;
    [SerializeField] private float biteHitTime = 0.6f;
    [SerializeField] private float biteDuration = 1.25f;
    [SerializeField] private float biteCooldown = 2.5f;

    [Header("Tail swipe")]
    [SerializeField] private float tailRange = 15f;
    [SerializeField] private float tailDamage = 25f;
    [SerializeField] private float tailRadius = 2.6f;
    [SerializeField] private float tailHitStart = 0.55f;
    [SerializeField] private float tailHitEnd = 0.95f;
    [SerializeField] private float tailDuration = 1.67f;
    [SerializeField] private float tailCooldown = 4f;

    [Header("Fire breath")]
    [SerializeField] private float fireMinRange = 7f;
    [SerializeField] private float fireMaxRange = 20f;
    [SerializeField] private float fireChargeTime = 1.4f;
    [SerializeField] private float fireStart = 0.83f;
    [SerializeField] private float fireEnd = 2f;
    [SerializeField] private float fireDuration = 2.5f;
    [SerializeField] private float fireReach = 16f;
    [SerializeField] private float fireConeAngle = 22f;
    [SerializeField] private float fireTickDamage = 7f;
    [SerializeField] private float fireTickRate = 0.2f;
    [SerializeField] private float fireCooldown = 7f;
    [SerializeField] private float chokeDamage = 50f;
    [SerializeField] private ParticleSystem fireEffect;
    [SerializeField] private Light throatGlow;

    [Header("Flight (phase 2)")]
    [SerializeField] private float flightRadius = 16f;
    [SerializeField] private float flightSpeed = 9f;
    [SerializeField] private float flightDuration = 24f;
    [SerializeField] private float fireballEvery = 2.2f;
    [SerializeField] private float fireballSpeed = 20f;
    [SerializeField] private float fireballDamage = 15f;
    [SerializeField] private float wingBreakDamage = 150f;
    [Tooltip("In phase 2, how long it stays on the ground before taking off again.")]
    [SerializeField] private float groundTimeBetweenFlights = 18f;

    [Header("Weak spots")]
    [SerializeField] private float armorMultiplier = 0.3f;
    [SerializeField] private float headMultiplier = 2.5f;
    [SerializeField] private float throatMultiplier = 3f;
    [SerializeField] private float heartMultiplier = 4f;
    [SerializeField] private float stunnedMultiplier = 1.5f;
    [SerializeField] private float stunDuration = 4f;
    [Tooltip("How far into the death clip it freezes while stunned.")]
    [SerializeField] private float slumpTime = 1.2f;
    [SerializeField] private Light heartGlow;

    [Header("Phases")]
    [SerializeField] private float phase2At = 0.66f;
    [SerializeField] private float phase3At = 0.33f;
    [SerializeField] private float phase3SpeedBoost = 1.35f;
    [SerializeField] private float phase3CooldownScale = 0.7f;

    public event Action OnBossDefeated;
    public event Action<int> OnPhaseChanged;

    // Tells other scripts (like DragonAudio) what it's doing, and where.
    public enum Moment
    {
        Roar, Bite, TailSwipe, FireCharge, FireStart, FireStop,
        Fireball, FireballHit, Land, Stunned, Death
    }
    public event Action<Moment, Vector3> OnMoment;

    public Health Health => health;
    public bool IsDead => state == State.Dead;
    public bool FightStarted => state != State.Dormant;
    public int Phase => phase;
    public bool IsFlying => state == State.Flying;

    private Health health;
    private State state = State.Dormant;
    private float stateTime;
    private int phase = 1;
    private int pendingPhase;
    private bool hitLanded;
    private float nextThink;
    private float nextBite, nextTail, nextFire;
    private float nextFireTick;
    private float throatDamageTaken;
    private float leftWingDamage, rightWingDamage;
    private float flightAngle;
    private float nextFireball;
    private float landTime;
    private float nextTakeOff;
    private float breathSweep;
    private bool chestOpen;
    private bool breathingFire;
    private string hint = "";

    private Transform head, jaw, chest;
    private Transform[] tailBones;
    private Vector3 snoutLocal;

    private void Awake()
    {
        health = GetComponent<Health>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        head = FindBone("Head");
        jaw = FindBone("Jaw");
        chest = FindBone("Chest");
        tailBones = new[] { FindBone("Tail3"), FindBone("Tail4"), FindBone("Tail5"), FindBone("Tail6") };

        // where the mouth is compared to the head bone, measured in the rest pose
        // (the dragon's nose sits about 3.3m in front of the head bone)
        if (head != null)
            snoutLocal = head.InverseTransformPoint(head.position + transform.forward * 3.3f - transform.up * 0.1f);

        SetGlow(throatGlow, 0f);
        SetGlow(heartGlow, 0f);
        if (fireEffect != null)
            fireEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnHealthChanged += HandleHealthChanged;
            health.OnDeath += HandleDeath;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnHealthChanged -= HandleHealthChanged;
            health.OnDeath -= HandleDeath;
        }
    }

    private void Start()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag(damageTag);
            if (player != null)
                target = player.transform;
        }

        Play("Idle", 0f);
        if (startOnPlay)
            StartFight();
    }

    public void SetTarget(Transform newTarget) => target = newTarget;

    public void StartFight()
    {
        if (state != State.Dormant)
            return;
        Roar();
    }

    // ------------------------------------------------------------ damage in

    // Called by DragonHitZone when an arrow (or anything else) hits a part of the dragon.
    public void TakeHit(DragonHitZone.Part part, float amount)
    {
        if (state == State.Dead || state == State.Dormant)
            return;

        float multiplier = armorMultiplier;
        switch (part)
        {
            case DragonHitZone.Part.Head:
                multiplier = headMultiplier;
                break;

            case DragonHitZone.Part.Throat:
                if (state == State.FireCharge)
                {
                    multiplier = throatMultiplier;
                    throatDamageTaken += amount;
                    if (throatDamageTaken >= chokeDamage)
                        Choke();
                }
                else
                {
                    multiplier = 1f;
                }
                break;

            case DragonHitZone.Part.Chest:
                multiplier = chestOpen ? heartMultiplier : armorMultiplier;
                break;

            case DragonHitZone.Part.LeftWing:
            case DragonHitZone.Part.RightWing:
                if (state == State.Flying)
                {
                    multiplier = 1f;
                    if (part == DragonHitZone.Part.LeftWing)
                        leftWingDamage += amount;
                    else
                        rightWingDamage += amount;

                    if (leftWingDamage >= wingBreakDamage && rightWingDamage >= wingBreakDamage)
                        Crash();
                }
                else
                {
                    multiplier = 0.5f;
                }
                break;
        }

        if (state == State.Stunned || state == State.Crashing)
            multiplier *= stunnedMultiplier;

        health.TakeDamage(amount * multiplier);
    }

    private void HandleHealthChanged(float current, float max)
    {
        float fraction = current / max;
        if (phase == 1 && fraction <= phase2At)
            pendingPhase = 2;
        if (phase < 3 && fraction <= phase3At)
            pendingPhase = 3;

        // getting knocked into phase 3 while flying brings it straight down
        if (pendingPhase == 3 && state == State.Flying)
            Crash();
    }

    private void HandleDeath()
    {
        StopFire();
        SetGlow(throatGlow, 0f);
        SetGlow(heartGlow, 0f);
        chestOpen = false;
        state = State.Dead;
        stateTime = 0f;
        hint = "";
        Play("Death", 0.2f);
        Announce(Moment.Death);
        OnBossDefeated?.Invoke();
    }

    // ------------------------------------------------------------ main loop

    private void Update()
    {
        if (state == State.Dead || state == State.Dormant)
            return;

        stateTime += Time.deltaTime;

        switch (state)
        {
            case State.Roaring: UpdateRoar(); break;
            case State.Idle: UpdateIdle(); break;
            case State.Walking: UpdateWalk(); break;
            case State.Bite: UpdateBite(); break;
            case State.TailSwipe: UpdateTail(); break;
            case State.FireCharge: UpdateFireCharge(); break;
            case State.FireBreath: UpdateFireBreath(); break;
            case State.Flying: UpdateFlight(); break;
            case State.Crashing: UpdateCrash(); break;
            case State.Stunned: UpdateStun(); break;
        }
    }

    private void UpdateIdle()
    {
        hint = "";
        if (pendingPhase > phase)
        {
            EnterPhase(pendingPhase);
            return;
        }

        if (!HasTarget())
            return;

        // phase 2 keeps going back up into the air
        if (phase == 2 && Time.time >= nextTakeOff)
        {
            Roar();
            return;
        }

        TurnTowards(target.position, 1f);
        if (Time.time < nextThink)
            return;

        ChooseAttack();
    }

    private void ChooseAttack()
    {
        float distance = FlatDistance(target.position);
        float angle = AngleTo(target.position);

        if (distance <= biteRange && angle < 45f && Time.time >= nextBite)
        {
            Begin(State.Bite, "Bite");
            Announce(Moment.Bite);
            nextBite = Time.time + biteCooldown * CooldownScale;
        }
        else if (distance <= tailRange && angle > 100f && Time.time >= nextTail)
        {
            Begin(State.TailSwipe, "TailSwipe");
            Announce(Moment.TailSwipe);
            nextTail = Time.time + tailCooldown * CooldownScale;
        }
        else if (distance >= fireMinRange && distance <= fireMaxRange && angle < 30f && Time.time >= nextFire)
        {
            // throat lights up first: this is the window to shoot it
            Begin(State.FireCharge, "Idle");
            Announce(Moment.FireCharge);
            throatDamageTaken = 0f;
            hint = "Its throat is glowing! Shoot the throat!";
        }
        else if (distance > biteRange * 0.8f || angle > 45f)
        {
            Begin(State.Walking, "Walk");
        }
    }

    private void UpdateWalk()
    {
        if (!HasTarget())
        {
            Begin(State.Idle, "Idle");
            return;
        }

        TurnTowards(target.position, 1f);
        float distance = FlatDistance(target.position);
        float angle = AngleTo(target.position);

        if (angle < 60f)
        {
            Vector3 next = transform.position + transform.forward * walkSpeed * SpeedScale * Time.deltaTime;
            transform.position = KeepInArena(next);
        }

        // stop and think every couple of seconds so it actually uses its attacks
        bool closeEnough = distance <= biteRange * 0.8f && angle < 30f;
        bool canBreathe = distance >= fireMinRange && distance <= fireMaxRange && angle < 30f && Time.time >= nextFire;
        if (closeEnough || canBreathe || stateTime > 2.5f || pendingPhase > phase)
        {
            Begin(State.Idle, "Idle");
            nextThink = Time.time + 0.15f;
        }
    }

    // ------------------------------------------------------------ attacks

    private void UpdateBite()
    {
        if (!hitLanded && stateTime >= biteHitTime)
        {
            hitLanded = true;
            Vector3 mouth = MouthPosition();
            DamageAround(mouth, biteRadius, biteDamage);
        }

        if (stateTime >= biteDuration)
            BackToIdle();
    }

    private void UpdateTail()
    {
        if (!hitLanded && stateTime >= tailHitStart && stateTime <= tailHitEnd)
        {
            foreach (Transform bone in tailBones)
            {
                if (bone != null && DamageAround(bone.position, tailRadius, tailDamage))
                {
                    hitLanded = true;
                    break;
                }
            }
        }

        if (stateTime >= tailDuration)
            BackToIdle();
    }

    private void UpdateFireCharge()
    {
        if (HasTarget())
            TurnTowards(target.position, 0.6f);

        // glow builds up while it charges
        float charge = Mathf.Clamp01(stateTime / FireChargeTime);
        SetGlow(throatGlow, Mathf.Lerp(2f, 10f, charge) * (1f + 0.15f * Mathf.Sin(Time.time * 30f)));

        if (stateTime >= FireChargeTime)
        {
            SetGlow(throatGlow, 0f);
            Begin(State.FireBreath, "FireBreath");
            nextFire = Time.time + fireCooldown * CooldownScale;
            breathSweep = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            hint = "";
        }
    }

    private void UpdateFireBreath()
    {
        bool breathing = stateTime >= fireStart && stateTime <= fireEnd;

        // in phase 3 the breath sweeps across instead of staying still
        if (breathing && phase >= 3)
        {
            float sweepSpeed = 55f * breathSweep;
            transform.Rotate(0f, sweepSpeed * Time.deltaTime, 0f);
        }

        if (breathing)
        {
            if (!breathingFire)
            {
                breathingFire = true;
                Announce(Moment.FireStart);
            }

            if (fireEffect != null && !fireEffect.isPlaying)
                fireEffect.Play();

            if (Time.time >= nextFireTick)
            {
                nextFireTick = Time.time + fireTickRate;
                BurnInCone();
            }
        }
        else
        {
            StopFire();
        }

        if (stateTime >= fireDuration)
        {
            StopFire();
            BackToIdle();
        }
    }

    private void Choke()
    {
        SetGlow(throatGlow, 0f);
        Stun("It's choking on its own fire! Hit it while it's down!");
        nextFire = Time.time + fireCooldown * CooldownScale;
    }

    // ------------------------------------------------------------ flight

    private void TakeOff()
    {
        leftWingDamage = rightWingDamage = 0f;
        flightAngle = Mathf.Atan2(transform.position.z - arenaCenter.z, transform.position.x - arenaCenter.x);
        nextFireball = Time.time + 1.5f;
        landTime = Time.time + flightDuration;
        Begin(State.Flying, "Fly");
        hint = "It's flying! Shoot both wings to bring it down!";
    }

    private void UpdateFlight()
    {
        // circle the arena, facing the way it flies
        float angularSpeed = flightSpeed / flightRadius;
        flightAngle += angularSpeed * Time.deltaTime;
        Vector3 offset = new Vector3(Mathf.Cos(flightAngle), 0f, Mathf.Sin(flightAngle)) * flightRadius;
        Vector3 next = arenaCenter + offset;
        Vector3 travel = next - transform.position;
        transform.position = Vector3.MoveTowards(transform.position, next, flightSpeed * 1.5f * Time.deltaTime);
        if (travel.sqrMagnitude > 0.001f)
        {
            Quaternion facing = Quaternion.LookRotation(new Vector3(travel.x, 0f, travel.z));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 120f * Time.deltaTime);
        }

        int leftWing = Mathf.RoundToInt(100f * Mathf.Clamp01(1f - leftWingDamage / wingBreakDamage));
        int rightWing = Mathf.RoundToInt(100f * Mathf.Clamp01(1f - rightWingDamage / wingBreakDamage));
        hint = $"It's flying! Shoot both wings to bring it down!   Left wing {leftWing}%   Right wing {rightWing}%";

        if (HasTarget() && Time.time >= nextFireball)
        {
            nextFireball = Time.time + fireballEvery;
            ShootFireball();
        }

        if (Time.time >= landTime)
            Land();
    }

    private void ShootFireball()
    {
        Vector3 mouth = MouthPosition();

        // aim a little ahead of where the player is heading
        Vector3 aim = target.position;
        Vector3 moving = TargetVelocity();
        aim += new Vector3(moving.x, 0f, moving.z) * 0.6f;

        Color fire = new Color(1f, 0.4f, 0.08f);
        BossProjectile.Spawn(mouth, aim - mouth, fireballSpeed, fireballDamage, damageTag, fire, this,
            hit => LeaveBurningGround(hit));
        Announce(Moment.Fireball);
    }

    private void LeaveBurningGround(RaycastHit hit)
    {
        // hit.point is empty if the fireball was already touching something when it spawned
        Vector3 spot = hit.distance > 0f ? hit.point : hit.collider.transform.position;
        // always on the floor, even if the fireball hit the player in the chest
        spot.y = arenaCenter.y;
        AcidPool.Spawn(spot, 2.6f, 6f, 0.5f, 4f, damageTag, new Color(1f, 0.35f, 0.05f, 0.75f));
        OnMoment?.Invoke(Moment.FireballHit, spot);
    }

    // the real player moves with a Rigidbody, the test player with a CharacterController
    private Vector3 TargetVelocity()
    {
        if (target.TryGetComponent(out Rigidbody body))
            return body.linearVelocity;
        if (target.TryGetComponent(out CharacterController mover))
            return mover.velocity;
        return Vector3.zero;
    }

    private void Crash()
    {
        hint = "";
        Stun("Its wings gave out! It's down, hit it hard!");
        state = State.Crashing;
        nextTakeOff = Time.time + groundTimeBetweenFlights;
    }

    private void UpdateCrash()
    {
        // drop back down to the ground inside the arena, then stay stunned
        transform.position = KeepInArena(transform.position);
        if (stateTime >= 0.5f)
            state = State.Stunned;
    }

    private void Land()
    {
        hint = "";
        transform.position = KeepInArena(transform.position);
        BackToIdle();
        Announce(Moment.Land);
        nextThink = Time.time + 1.2f;
        nextTakeOff = Time.time + groundTimeBetweenFlights;
    }

    // ------------------------------------------------------------ roars, stuns, phases

    private void Roar()
    {
        Begin(State.Roaring, "Roar");
        Announce(Moment.Roar);
        hint = "Its chest is open! Shoot the glowing heart!";
    }

    private void UpdateRoar()
    {
        // chest plates open between 0.4 and 1.8 seconds into the roar
        chestOpen = stateTime >= 0.4f && stateTime <= 1.8f;
        SetGlow(heartGlow, chestOpen ? 7f + 2f * Mathf.Sin(Time.time * 12f) : 0f);
        if (!chestOpen && stateTime > 1.8f)
            hint = "";

        if (stateTime >= 2f)
        {
            chestOpen = false;
            SetGlow(heartGlow, 0f);
            if (phase == 2)
                TakeOff();
            else
                BackToIdle();
        }
    }

    private void Stun(string message)
    {
        StopFire();
        // slumps down using the start of the death clip, UpdateStun holds it there
        Begin(State.Stunned, "Death");
        Announce(Moment.Stunned);
        hint = message;
    }

    private void UpdateStun()
    {
        if (animator != null && stateTime >= slumpTime)
            animator.speed = 0f;

        if (stateTime >= stunDuration)
        {
            hint = "";
            BackToIdle();
        }
    }

    private void EnterPhase(int newPhase)
    {
        phase = newPhase;
        pendingPhase = 0;
        OnPhaseChanged?.Invoke(phase);
        Roar();
    }

    // ------------------------------------------------------------ helpers

    private float SpeedScale => phase >= 3 ? phase3SpeedBoost : 1f;
    private float CooldownScale => phase >= 3 ? phase3CooldownScale : 1f;
    private float FireChargeTime => phase >= 3 ? fireChargeTime * 0.75f : fireChargeTime;

    private void Begin(State next, string clip)
    {
        state = next;
        stateTime = 0f;
        hitLanded = false;
        Play(clip, 0.25f);
    }

    private void Announce(Moment moment) => OnMoment?.Invoke(moment, transform.position);

    private void BackToIdle()
    {
        Begin(State.Idle, "Idle");
        nextThink = Time.time + thinkDelay * CooldownScale;
    }

    private void Play(string clip, float fade)
    {
        if (animator == null)
            return;
        animator.speed = 1f;   // a stun pauses it
        animator.CrossFadeInFixedTime(clip, fade);
    }

    private bool HasTarget()
    {
        if (target == null)
            return false;
        Health targetHealth = target.GetComponent<Health>();
        return targetHealth == null || !targetHealth.IsDead;
    }

    private void TurnTowards(Vector3 point, float speedScale)
    {
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f)
            return;
        Quaternion want = Quaternion.LookRotation(flat);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want,
            turnSpeed * SpeedScale * speedScale * Time.deltaTime);
    }

    private float FlatDistance(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private float AngleTo(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        return Vector3.Angle(transform.forward, d);
    }

    private Vector3 KeepInArena(Vector3 position)
    {
        Vector3 fromCenter = position - arenaCenter;
        fromCenter.y = 0f;
        // leave room for the dragon's body inside the edge
        float limit = Mathf.Max(1f, arenaRadius - 6f);
        if (fromCenter.magnitude > limit)
            fromCenter = fromCenter.normalized * limit;
        return new Vector3(arenaCenter.x + fromCenter.x, arenaCenter.y, arenaCenter.z + fromCenter.z);
    }

    private Vector3 MouthPosition()
    {
        return head != null ? head.TransformPoint(snoutLocal) : transform.position + transform.forward * 7f + Vector3.up * 7f;
    }

    private Vector3 FireDirection()
    {
        // straight ahead, angled down so it reaches the floor near the end of its range
        Vector3 ahead = transform.forward * (fireReach * 0.85f);
        float height = MouthPosition().y - transform.position.y;
        return (ahead + Vector3.down * Mathf.Max(0f, height - 0.5f)).normalized;
    }

    // Runs after the animation. The breath clip drops the snout toward the floor,
    // so turn the head to point where the fire is actually going.
    private void LateUpdate()
    {
        if (state != State.FireBreath || head == null)
            return;

        float blendIn = Mathf.InverseLerp(fireStart - 0.3f, fireStart, stateTime);
        float blendOut = Mathf.InverseLerp(fireDuration, fireEnd, stateTime);
        float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(blendIn, blendOut));

        Vector3 snout = MouthPosition() - head.position;
        Quaternion turn = Quaternion.FromToRotation(snout, FireDirection());
        head.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * head.rotation;
        AimFire();
    }

    private void AimFire()
    {
        if (fireEffect == null)
            return;
        fireEffect.transform.position = MouthPosition();
        fireEffect.transform.rotation = Quaternion.LookRotation(FireDirection());
    }

    private void StopFire()
    {
        if (breathingFire)
        {
            breathingFire = false;
            Announce(Moment.FireStop);
        }
        if (fireEffect != null && fireEffect.isPlaying)
            fireEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void BurnInCone()
    {
        if (target == null)
            return;
        Vector3 mouth = MouthPosition();
        Vector3 dir = FireDirection();
        Vector3 toTarget = (target.position + Vector3.up) - mouth;

        if (toTarget.magnitude > fireReach)
            return;

        // flatten both so standing under the head doesn't dodge the fire
        Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
        Vector3 flatTo = new Vector3(toTarget.x, 0f, toTarget.z);
        if (Vector3.Angle(flatDir, flatTo) > fireConeAngle)
            return;

        Health victim = target.GetComponent<Health>();
        if (victim != null && !victim.IsDead && victim.CompareTag(damageTag))
            victim.TakeDamage(fireTickDamage);
    }

    // hurts the player if they're inside the sphere. Returns true if it hit.
    private bool DamageAround(Vector3 center, float radius, float amount)
    {
        foreach (Collider hit in Physics.OverlapSphere(center, radius))
        {
            Health victim = hit.GetComponentInParent<Health>();
            if (victim == null || victim.IsDead || !victim.CompareTag(damageTag))
                continue;
            victim.TakeDamage(amount);
            return true;
        }
        return false;
    }

    private static void SetGlow(Light light, float intensity)
    {
        if (light == null)
            return;
        light.intensity = intensity;
        light.enabled = intensity > 0.01f;

        // the glowing spot on the skin shows and hides with its light
        foreach (Renderer spot in light.GetComponentsInChildren<Renderer>(true))
            spot.enabled = light.enabled;
    }

    private Transform FindBone(string boneName)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == boneName)
                return t;
        }
        return null;
    }

    private GUIStyle hintStyle;

    private void OnGUI()
    {
        if (!showHints || string.IsNullOrEmpty(hint))
            return;
        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            hintStyle.normal.textColor = new Color(1f, 0.75f, 0.3f);
        }
        GUI.Label(new Rect(0, Screen.height - 90, Screen.width, 40), hint, hintStyle);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireSphere(arenaCenter, arenaRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, biteRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(arenaCenter, flightRadius);
    }
}
