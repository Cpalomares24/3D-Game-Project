
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Connects the existing HUD to player and dragon health.
// Also displays victory or defeat screens.
public class BossEncounterUI : MonoBehaviour
{
    [Header("Health References")]
    [SerializeField] private Health playerHealth;
    [SerializeField] private Health bossHealth;
    [SerializeField] private DragonController dragon;

    [Header("Health Bars")]
    [SerializeField] private Slider playerHealthBar;
    [SerializeField] private Slider bossHealthBar;

    [Header("Health Text")]
    [SerializeField] private TMP_Text healthLabel;
    [SerializeField] private TMP_Text bossHPText;

    [Header("End Screens")]
    [SerializeField] private GameObject winScreen;
    [SerializeField] private GameObject loseScreen;

    [Header("Boss HUD Visibility")]
    [SerializeField] private GameObject bossHealthBarObject;
    [SerializeField] private GameObject bossHPTextObject;
    [Header("Player Controls")]
    [SerializeField] private PlayerLook playerLook;

    private bool gameEnded;


    // Refresh boss health after the Dragon spawns.
    public void RefreshBossHealth()
    {
        if (bossHealth == null)
            return;

        UpdateBossHealth(
            bossHealth.CurrentHealth,
            bossHealth.MaxHealth
        );
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += UpdatePlayerHealth;
            playerHealth.OnDeath += ShowLoseScreen;
        }

        if (bossHealth != null)
            bossHealth.OnHealthChanged += UpdateBossHealth;

        if (dragon != null)
            dragon.OnBossDefeated += ShowWinScreen;
    }

    private void Start()
    {
        gameEnded = false;
        SetBossHUDVisible(false);

        if (winScreen != null)
            winScreen.SetActive(false);

        if (loseScreen != null)
            loseScreen.SetActive(false);

        if (playerHealth != null)
        {
            UpdatePlayerHealth(
                playerHealth.CurrentHealth,
                playerHealth.MaxHealth
            );
        }

        if (bossHealth != null)
        {
            UpdateBossHealth(
                bossHealth.CurrentHealth,
                bossHealth.MaxHealth
            );
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= UpdatePlayerHealth;
            playerHealth.OnDeath -= ShowLoseScreen;
        }

        if (bossHealth != null)
            bossHealth.OnHealthChanged -= UpdateBossHealth;

        if (dragon != null)
            dragon.OnBossDefeated -= ShowWinScreen;
    }

    private void UpdatePlayerHealth(float current, float max)
    {
        if (playerHealthBar != null)
            playerHealthBar.value = current / Mathf.Max(1f, max);

        if (healthLabel != null)
            healthLabel.text = $"HP: {current:0} / {max:0}";
    }

    private void UpdateBossHealth(float current, float max)
    {
        if (bossHealthBar != null)
            bossHealthBar.value = current / Mathf.Max(1f, max);

        if (bossHPText != null)
            bossHPText.text = $"Cinder Wyrm: {current:0} / {max:0}";
    }

    private void ShowWinScreen()
    {
        SetBossHUDVisible(false);

        if (gameEnded)
            return;

        gameEnded = true;

        if (winScreen != null)
            winScreen.SetActive(true);

        FinishGame();
    }

    private void ShowLoseScreen()
    {
        SetBossHUDVisible(false);

        if (gameEnded)
            return;

        gameEnded = true;

        if (loseScreen != null)
            loseScreen.SetActive(true);

        FinishGame();
    }

    private void FinishGame()
    {
        // Stop camera movement and mouse recapture after the game ends.
        if (playerLook != null)
            playerLook.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }

    public void SetBossHUDVisible(bool visible)
    {
        if (bossHealthBarObject != null)
            bossHealthBarObject.SetActive(visible);

        if (bossHPTextObject != null)
            bossHPTextObject.SetActive(visible);
    }
}
