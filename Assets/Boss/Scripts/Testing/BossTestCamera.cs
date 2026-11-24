using UnityEngine;

// Simple follow camera for the BossTest scene. Keeps both the player
// and the boss in view so attacks are easy to see when recording.
public class BossTestCamera : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform boss;
    [SerializeField] private Vector3 offset = new Vector3(0f, 14f, -14f);
    [SerializeField] private float followSpeed = 5f;

    private void LateUpdate()
    {
        if (player == null)
            return;

        Vector3 focus = player.position;
        if (boss != null)
            focus = Vector3.Lerp(player.position, boss.position, 0.35f);

        Vector3 desired = focus + offset;
        transform.position = Vector3.Lerp(transform.position, desired, followSpeed * Time.deltaTime);
        transform.LookAt(focus + Vector3.up * 1.5f);
    }
}
