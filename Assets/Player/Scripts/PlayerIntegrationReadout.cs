using UnityEngine;
using UnityEngine.UI;

// Read-only test display for PlayerIntegrationTest.
public class PlayerIntegrationReadout : MonoBehaviour
{
    [System.Serializable]
    private class Zone
    {
        public string letter;
        public CapturePoint point;
        public Health health;
        public Text label;
    }

    [SerializeField] private Health player;
    [SerializeField] private Text playerStats;
    [SerializeField] private Text instructions;
    [SerializeField] private Zone[] zones;

    private Rigidbody body;

    private void Start()
    {
        body = player.GetComponent<Rigidbody>();
        InvokeRepeating(nameof(Refresh), 0f, 0.1f);
    }

    private void Refresh()
    {
        // Show actual walking speed, ignoring jumps and falls.
        Vector3 velocity = body.linearVelocity;
        velocity.y = 0f;
        playerStats.text = $"HP  {player.CurrentHealth:0} / {player.MaxHealth:0}     Speed  {velocity.magnitude:0.0}";

        int captured = 0;
        string hint = "Stand on a blue pad to capture it. Leaving early resets progress.";

        foreach (Zone zone in zones)
        {
            string status = "Ready";
            if (zone.health.IsDead)
            {
                status = "Lost";
            }
            else if (zone.point.IsCaptured)
            {
                status = "Captured";
                captured++;
            }
            else if (zone.point.CaptureProgress > 0f)
            {
                status = $"{Mathf.FloorToInt(zone.point.CaptureProgress * 100f)}%";
                hint = $"Defend {zone.letter}     Point HP  {zone.health.CurrentHealth:0} / {zone.health.MaxHealth:0}";
            }

            zone.label.text = $"{zone.letter}    {status}";
        }

        if (captured == zones.Length)
            hint = "All points captured";

        if (player.IsDead)
            hint = "Player defeated. Stop and start Play Mode to try again.";

        instructions.text = hint;
    }
}
