using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Health))]
public class PlayerDamageFeedback : MonoBehaviour
{
    [SerializeField] private Image damageFlash;
    [SerializeField, Min(0f)] private float flashDuration = 0.35f;

    private Health health;
    private float previousHealth;

    private void Awake()
    {
        health = GetComponent<Health>();
        damageFlash.canvasRenderer.SetAlpha(0f);
        damageFlash.enabled = true;
    }

    private void OnEnable()
    {
        previousHealth = health.CurrentHealth;
        health.OnHealthChanged += HandleHealthChanged;
    }

    private void Start()
    {
        // Health sets its starting value in Awake.
        previousHealth = health.CurrentHealth;
    }

    private void HandleHealthChanged(float current, float maximum)
    {
        // Healing also raises this event.
        if (current < previousHealth)
        {
            damageFlash.canvasRenderer.SetAlpha(1f);
            damageFlash.CrossFadeAlpha(0f, flashDuration, true);
        }

        previousHealth = current;
    }

    private void OnDisable()
    {
        health.OnHealthChanged -= HandleHealthChanged;
    }
}
