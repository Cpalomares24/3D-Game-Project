using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Health), typeof(Rigidbody), typeof(PlayerMovementTest))]
public class PlayerDeath : MonoBehaviour
{
    [SerializeField] private PlayerLook playerLook;
    [SerializeField] private GameObject equipment;
    [SerializeField] private Image deathFade;
    [SerializeField, Min(0f)] private float fadeDuration = 0.8f;

    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
        deathFade.canvasRenderer.SetAlpha(0f);
        deathFade.enabled = true;
    }

    private void OnEnable()
    {
        health.OnDeath += HandleDeath;
    }

    private void HandleDeath()
    {
        GetComponent<PlayerMovementTest>().enabled = false;

        // Stop walking but let gravity finish a fall.
        Rigidbody body = GetComponent<Rigidbody>();
        if (!body.isKinematic)
            body.linearVelocity = Vector3.up * Mathf.Min(body.linearVelocity.y, 0f);

        // Disabling look releases the cursor. The camera stays active.
        playerLook.enabled = false;
        if (equipment != null)
            equipment.SetActive(false);

        // Game flow can listen to the same Health.OnDeath event.
        deathFade.CrossFadeAlpha(1f, fadeDuration, true);
    }

    private void OnDisable()
    {
        health.OnDeath -= HandleDeath;
    }
}
