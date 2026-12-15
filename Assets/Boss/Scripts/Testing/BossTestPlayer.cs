using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Temporary player for BossTest so I can test the boss without the real player.
// WASD = move, Space = dash, F = hit the boss, R = heal (or restart if dead)
// Left click = shoot whatever is under the mouse, like an arrow would (for testing weak spots)
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Health))]
public class BossTestPlayer : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float dashSpeed = 22f;
    [SerializeField] private float dashDuration = 0.15f;
    [SerializeField] private float dashCooldown = 0.8f;
    [SerializeField] private float testDamage = 50f;
    [SerializeField] private Health bossHealth;
    [SerializeField] private float shotDamage = 30f;

    private CharacterController controller;
    private Health health;
    private Vector3 lastMoveDirection = Vector3.forward;
    private float dashEndTime;
    private float nextDashTime;
    private float verticalVelocity;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
    }

    private void Start()
    {
        // works with any boss in the scene
        if (bossHealth == null)
        {
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (behaviour is IBoss boss)
                {
                    bossHealth = boss.Health;
                    break;
                }
            }
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        // Health can't heal a dead object, so just reload the scene
        if (health.IsDead)
        {
            if (keyboard.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        Vector3 input = Vector3.zero;
        if (keyboard.wKey.isPressed) input.z += 1f;
        if (keyboard.sKey.isPressed) input.z -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        input = Vector3.ClampMagnitude(input, 1f);

        if (input.sqrMagnitude > 0.01f)
        {
            lastMoveDirection = input.normalized;
            transform.rotation = Quaternion.LookRotation(lastMoveDirection);
        }

        if (keyboard.spaceKey.wasPressedThisFrame && Time.time >= nextDashTime)
        {
            dashEndTime = Time.time + dashDuration;
            nextDashTime = Time.time + dashCooldown;
        }

        bool dashing = Time.time < dashEndTime;
        Vector3 velocity = dashing ? lastMoveDirection * dashSpeed : input * moveSpeed;

        verticalVelocity = controller.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);

        if (keyboard.fKey.wasPressedThisFrame && bossHealth != null)
            bossHealth.TakeDamage(testDamage);

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            ShootAtMouse();

        if (keyboard.rKey.wasPressedThisFrame)
            health.Heal(health.MaxHealth);
    }

    // Same rules as Edwin's arrows: hit the first solid collider and damage the
    // closest Health above it, as long as it isn't the player.
    private void ShootAtMouse()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;

        Health victim = hit.collider.GetComponentInParent<Health>();
        if (victim != null && !victim.IsDead && !victim.CompareTag("Player"))
            victim.TakeDamage(shotDamage);

        // little marker so you can see where the shot landed
        GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(spark.GetComponent<Collider>());
        spark.transform.position = hit.point;
        spark.transform.localScale = Vector3.one * 0.35f;
        spark.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = Color.yellow };
        Destroy(spark, 0.3f);
    }
}
