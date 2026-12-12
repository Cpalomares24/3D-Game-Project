using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Only the PlayerTest scene has this component.
public class PlayerDamageTest : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [SerializeField] private Text healthText;
    [SerializeField] private Text testHints;
    [SerializeField] private GameObject controls;

    private void Start()
    {
        if (gameObject.scene.path != "Assets/Scenes/PlayerTest.unity")
        {
            gameObject.SetActive(false);
            return;
        }

        playerHealth.OnHealthChanged += ShowHealth;
        ShowHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
    }

    private void ShowHealth(float current, float maximum)
    {
        healthText.text = $"{Mathf.CeilToInt(current)} / {maximum:0} HP";

        if (playerHealth.IsDead)
        {
            controls.SetActive(false);
            testHints.text = "Player defeated     R to restart test";
        }
    }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || !Application.isFocused)
            return;

        if (playerHealth.IsDead)
        {
            if (keys.rKey.wasPressedThisFrame)
                RestartTest();

            return;
        }

        if (keys.hKey.wasPressedThisFrame)
            playerHealth.TakeDamage(10f);

        if (keys.jKey.wasPressedThisFrame)
            playerHealth.TakeDamage(25f);
    }

    private void RestartTest()
    {
        enabled = false;
        // PlayerTest can run in the editor without being in the build list.
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadSceneAsync(gameObject.scene.buildIndex);
#endif
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged -= ShowHealth;
    }
}
