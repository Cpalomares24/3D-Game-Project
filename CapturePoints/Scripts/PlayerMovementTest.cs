using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovementTest: MonoBehaviour
{
    // Player base move speed
    [SerializeField] private float moveSpeed = 5f;

    private Rigidbody rb;
    private Vector3 movement;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    // Movement magic
    private void Update()
    {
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

        movement = new Vector3(horizontal, 0f, vertical).normalized;
    }

    // Movement math
    private void FixedUpdate()
    {
        rb.MovePosition(
            rb.position + movement * moveSpeed * Time.fixedDeltaTime
        );
    }

    // Possible buff for point capture (used temp)
    public void IncreaseMoveSpeed(float amount)
    {
        moveSpeed += amount;

        UnityEngine.Debug.Log("Player movement speed increased to: " + moveSpeed);
    }
}