
using UnityEngine;

// Displays player and boss health during integration testing.
// The final game HUD will be handled separately.
public class BossTestHUD : MonoBehaviour
{
    [SerializeField] private Health playerHealth;

    [Tooltip("Drag the boss GameObject here.")]
    [SerializeField] private GameObject bossObject;

    [SerializeField] private string bossName = "Sentinel";

    private IBoss boss;
    private GUIStyle style;

    private void Start()
    {
        // Find the boss controller on the assigned object
        // or any of its children.
        if (bossObject != null)
        {
            MonoBehaviour[] components =
                bossObject.GetComponentsInChildren<MonoBehaviour>(true);

            foreach (MonoBehaviour component in components)
            {
                if (component is IBoss foundBoss)
                {
                    boss = foundBoss;
                    break;
                }
            }
        }

        if (boss == null)
            Debug.LogWarning("BossTestHUD: No IBoss controller found.");
    }

    private void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            style.normal.textColor = Color.white;
        }

        float y = 10f;

        if (boss != null)
        {
            Health h = boss.Health;

            if (h != null)
            {
                string status = boss.IsDead
                    ? "DEFEATED"
                    : $"{h.CurrentHealth:0} / {h.MaxHealth:0}   Phase {boss.Phase}";

                GUI.Label(
                    new Rect(10, y, 600, 30),
                    $"{bossName}: {status}",
                    style
                );

                y += 30f;
            }
        }

        if (playerHealth != null)
        {
            string status = playerHealth.IsDead
                ? "DEAD (press R to restart)"
                : $"{playerHealth.CurrentHealth:0} / {playerHealth.MaxHealth:0}";

            GUI.Label(
                new Rect(10, y, 600, 30),
                $"Player: {status}",
                style
            );

            y += 30f;
        }

        GUI.Label(
            new Rect(10, y, 900, 30),
            "WASD move   Space dash   Left click shoot   F hit boss   R heal",
            style
        );
    }
}
