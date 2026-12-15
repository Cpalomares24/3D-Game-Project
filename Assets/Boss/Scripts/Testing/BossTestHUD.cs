using UnityEngine;

// Quick health readout for testing. The real HUD is Jason's part.
public class BossTestHUD : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [Tooltip("Any boss script (Sentinel or Cinder Wyrm).")]
    [SerializeField] private MonoBehaviour boss;
    [SerializeField] private string bossName = "Sentinel";

    private GUIStyle style;

    private void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            style.normal.textColor = Color.white;
        }

        float y = 10f;
        if (boss is IBoss b)
        {
            Health h = b.Health;
            string status = b.IsDead ? "DEFEATED" : $"{h.CurrentHealth:0} / {h.MaxHealth:0}   Phase {b.Phase}";
            GUI.Label(new Rect(10, y, 600, 30), $"{bossName}: {status}", style);
            y += 30f;
        }

        if (playerHealth != null)
        {
            string status = playerHealth.IsDead ? "DEAD (press R to restart)" : $"{playerHealth.CurrentHealth:0} / {playerHealth.MaxHealth:0}";
            GUI.Label(new Rect(10, y, 600, 30), $"Player: {status}", style);
            y += 30f;
        }

        GUI.Label(new Rect(10, y, 900, 30), "WASD move   Space dash   Left click shoot   F hit boss   R heal", style);
    }
}
