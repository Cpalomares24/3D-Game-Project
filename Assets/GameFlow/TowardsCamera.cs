using UnityEngine;

public class TowardsCamera:MonoBehaviour
{
    private Camera playerCamera;

    private void Start()
    {
        // Find the main camera when the scene starts
        playerCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (playerCamera == null)
        {
            return;
        }
            
        Vector3 directionToCamera = playerCamera.transform.position - transform.position;
        directionToCamera.y = 0f;
        transform.rotation = Quaternion.LookRotation(directionToCamera) * Quaternion.Euler(0f, 180f, 0f);
    }
}