using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovementTest : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;

    private Rigidbody rb;
    private Vector3 movement;
    private PlayerLook playerLook;
    private Collider bodyCollider;
    private bool jumpRequested;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        bodyCollider = GetComponent<Collider>();
        playerLook = GetComponentInChildren<PlayerLook>();
    }

    private void Update()
    {
        movement = Vector3.zero;
        if (Keyboard.current == null || !Application.isFocused ||
            (playerLook != null && !playerLook.HasControl))
        {
            jumpRequested = false;
            return;
        }

        // Remember the press until the next physics step.
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
            jumpRequested = true;

        float horizontal = 0f;
        float vertical = 0f;

        // WASD movement
        if (Keyboard.current.aKey.isPressed)
            horizontal -= 1f;

        if (Keyboard.current.dKey.isPressed)
            horizontal += 1f;

        if (Keyboard.current.sKey.isPressed)
            vertical -= 1f;

        if (Keyboard.current.wKey.isPressed)
            vertical += 1f;

        Transform view = playerLook != null ? playerLook.transform : transform;
        Vector3 forward = view.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        // Looking up changes the view, not the height we walk at.
        movement = (forward * vertical + right * horizontal).normalized;
    }

    private void FixedUpdate()
    {
        // Keep the older kinematic test players working too.
        if (rb.isKinematic)
        {
            jumpRequested = false;
            rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
            return;
        }

        // Physics handles gravity and stops the capsule at walls.
        Vector3 velocity = movement * moveSpeed;
        velocity.y = rb.linearVelocity.y;

        if (jumpRequested && velocity.y <= 0.1f && IsGrounded())
            velocity.y = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * jumpHeight);

        // A new press is needed for each jump, including after landing.
        jumpRequested = false;
        rb.linearVelocity = velocity;
    }

    private bool IsGrounded()
    {
        if (bodyCollider == null)
            return false;

        Bounds bounds = bodyCollider.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f;
        float distance = bounds.extents.y - radius + 0.1f;

        // Check below the feet; capture triggers and walls are not ground.
        return Physics.SphereCast(bounds.center, radius, Vector3.down,
            out RaycastHit hit, distance, groundLayers, QueryTriggerInteraction.Ignore)
            && hit.normal.y >= 0.65f;
    }

    private void OnDisable()
    {
        movement = Vector3.zero;
        jumpRequested = false;
    }

    // Capture points use positive bonuses and remove them with negative amounts.
    public void IncreaseMoveSpeed(float amount)
    {
        moveSpeed += amount;

        Debug.Log("Player movement speed changed to: " + moveSpeed);
    }
}
