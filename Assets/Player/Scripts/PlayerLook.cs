using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-10)]
public class PlayerLook : MonoBehaviour
{
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float lookLimit = 85f;

    private float yaw;
    private float pitch;
    private int captureFrame = -1;
    private Health health;

    // The click that locks the cursor should never fire a shot.
    public bool HasControl => isActiveAndEnabled && Application.isFocused &&
        Cursor.lockState == CursorLockMode.Locked && captureFrame != Time.frameCount &&
        (health == null || !health.IsDead);

    private void Awake()
    {
        health = GetComponentInParent<Health>();
        yaw = transform.localEulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, transform.localEulerAngles.x);
    }

    private void Update()
    {
        if ((health != null && health.IsDead) ||
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
        {
            ReleaseCursor();
            return;
        }

        if (Mouse.current == null || !Application.isFocused)
            return;

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                captureFrame = Time.frameCount;
                Cursor.visible = false;
            }
            return;
        }

        // Mouse delta is already the distance moved during this frame.
        Vector2 mouse = Mouse.current.delta.ReadValue();
        yaw += mouse.x * mouseSensitivity;
        pitch -= mouse.y * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, -lookLimit, lookLimit);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ReleaseCursor();
    }

    private void OnDisable()
    {
        ReleaseCursor();
    }

    private void ReleaseCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
