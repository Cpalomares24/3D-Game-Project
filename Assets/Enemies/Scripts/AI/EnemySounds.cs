using UnityEngine;

// Plays an enemy's sounds. Only reacts to the other enemy scripts. Anything left empty stays silent.
[RequireComponent(typeof(EnemyAttack))]
[RequireComponent(typeof(Health))]
public class EnemySounds : MonoBehaviour
{
    [Tooltip("How close you need to be to hear it at full volume.")]
    [SerializeField] private float fullVolumeRange = 4f;

    [SerializeField] private SoundSet spawn;
    [SerializeField] private SoundSet attack;
    [SerializeField] private SoundSet attackHit;
    [SerializeField] private SoundSet hurt;
    [SerializeField] private SoundSet death;

    private EnemyAttack enemyAttack;
    private Health health;
    private float lastHealth;

    private void Awake()
    {
        enemyAttack = GetComponent<EnemyAttack>();
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        enemyAttack.OnAttack += HandleAttack;
        health.OnHealthChanged += HandleHealthChanged;
        health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        enemyAttack.OnAttack -= HandleAttack;
        health.OnHealthChanged -= HandleHealthChanged;
        health.OnDeath -= HandleDeath;
    }

    private void Start()
    {
        lastHealth = health.CurrentHealth;
        Play(spawn);
    }

    private void HandleAttack()
    {
        Play(attack);
        Play(attackHit);
    }

    private void HandleHealthChanged(float current, float max)
    {
        bool wasHurt = current < lastHealth;
        lastHealth = current;
        if (wasHurt && current > 0f)
            Play(hurt);
    }

    private void HandleDeath() => Play(death);

    // not attached to the enemy, because EnemyDeath removes it right away
    private void Play(SoundSet sound) => GameAudio.Play(sound, transform.position + Vector3.up, fullVolumeRange);
}
