using UnityEngine;

// Plays a sound when the player takes damage.
[RequireComponent(typeof(Health))]
public class PlayerHurtSound : MonoBehaviour
{
    [SerializeField] private SoundSet hurt;
    [Tooltip("Shortest time between sounds, so fire damage doesn't turn into a machine gun.")]
    [SerializeField] private float minimumGap = 0.4f;

    private Health health;
    private float previousHealth;
    private float nextSound;

    private void Awake() => health = GetComponent<Health>();
    private void Start() => previousHealth = health.CurrentHealth;
    private void OnEnable() => health.OnHealthChanged += HandleHealthChanged;
    private void OnDisable() => health.OnHealthChanged -= HandleHealthChanged;

    private void HandleHealthChanged(float current, float maximum)
    {
        // healing raises this event too
        if (current < previousHealth && Time.time >= nextSound)
        {
            nextSound = Time.time + minimumGap;
            GameAudio.Play(hurt, transform.position, 5f, transform);
        }
        previousHealth = current;
    }
}
