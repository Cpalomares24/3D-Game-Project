using UnityEngine;

// Temporary on-screen readout for the BossTest scene.
// The real HUD belongs to the UI system (Person 5); this is only for testing.
public class BossTestHUD : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [SerializeField] private BossController boss;

    private GUIStyle style;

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
            string status = boss.IsDead ? "DEFEATED" : $"{h.CurrentHealth:0} / {h.MaxHealth:0}";
            GUI.Label(new Rect(10, y, 600, 30), $"Sentinel: {status}", style);
            y += 30f;
        }

        if (playerHealth != null)
        {
            string status = playerHealth.IsDead ? "DEAD (press R)" : $"{playerHealth.CurrentHealth:0} / {playerHealth.MaxHealth:0}";
            GUI.Label(new Rect(10, y, 600, 30), $"Player: {status}", style);
            y += 30f;
        }

        GUI.Label(new Rect(10, y, 900, 30), "WASD move   Space dash   F hit boss   R heal", style);
    }
}
