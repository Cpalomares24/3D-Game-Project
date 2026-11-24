using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovementTest : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;

    private Rigidbody rb;
    private Vector3 movement;
    private PlayerLook playerLook;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerLook = GetComponentInChildren<PlayerLook>();
    }

    private void Update()
    {
        movement = Vector3.zero;
        if (Keyboard.current == null || !Application.isFocused)
            return;

        if (playerLook != null && Cursor.lockState != CursorLockMode.Locked)
            return;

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
            rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
            return;
        }

        // Physics handles gravity and stops the capsule at walls.
        Vector3 velocity = movement * moveSpeed;
        velocity.y = rb.linearVelocity.y;
        rb.linearVelocity = velocity;
    }

    // Capture points use positive bonuses and remove them with negative amounts.
    public void IncreaseMoveSpeed(float amount)
    {
        moveSpeed += amount;

        Debug.Log("Player movement speed changed to: " + moveSpeed);
    }
}
