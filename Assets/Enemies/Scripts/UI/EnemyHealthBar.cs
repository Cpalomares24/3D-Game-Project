
using UnityEngine;
using UnityEngine.UI;

// Displays an enemy's health using a world-space UI bar.
// Listens to the shared Health component and updates the bar
// whenever the enemy takes damage or receives healing.
[RequireComponent(typeof(Health))]
public class EnemyHealthBar : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The green Image that displays remaining health.")]
    [SerializeField] private Image healthFill;

    [Tooltip("The world-space Canvas above the enemy.")]
    [SerializeField] private Transform healthCanvas;

    private Health health;
    private Camera mainCamera;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        // Subscribe to health changes instead of checking
        // the enemy's health every frame.
        health.OnHealthChanged += UpdateHealthBar;
    }

    private void Start()
    {
        mainCamera = Camera.main;

        // Display the enemy's starting health immediately.
        UpdateHealthBar(health.CurrentHealth, health.MaxHealth);
    }

    private void LateUpdate()
    {
        // Keep the bar facing the camera as the enemy moves.
        if (healthCanvas == null)
            return;

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera != null)
            healthCanvas.rotation = mainCamera.transform.rotation;
    }

    // Convert the current health into a percentage between 0 and 1.
    // The Image component uses this value to control its fill.
    private void UpdateHealthBar(float current, float max)
    {
        if (healthFill == null || max <= 0f)
            return;

        healthFill.fillAmount = Mathf.Clamp01(current / max);
    }

    private void OnDisable()
    {
        // Remove the event subscription when the enemy
        // is disabled or destroyed.
        if (health != null)
            health.OnHealthChanged -= UpdateHealthBar;
    }
}
