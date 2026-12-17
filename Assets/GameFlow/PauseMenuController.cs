
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Handles pausing, resuming, and returning to the main menu.
public class PauseMenuController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private PlayerLook cameraMovement;

    private bool isPaused;

    private void Start()
    {
        isPaused = false;
        Time.timeScale = 1f;

        if (pauseMenu != null)
            pauseMenu.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePauseMenu();
        }
    }

    public void PauseGame()
    {
        if (isPaused)
            return;

        isPaused = true;

        // PlayerLook releases the cursor when disabled.
        if (cameraMovement != null)
            cameraMovement.enabled = false;

        if (pauseMenu != null)
            pauseMenu.SetActive(true);

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        if (!isPaused)
            return;

        isPaused = false;

        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        Time.timeScale = 1f;

        if (cameraMovement != null)
            cameraMovement.enabled = true;

        // Relock after this frame so Escape handling
        // in PlayerLook cannot immediately unlock it.
        StartCoroutine(LockCursorAfterResume());
    }

    private IEnumerator LockCursorAfterResume()
    {
        yield return new WaitForEndOfFrame();

        if (!isPaused && Application.isFocused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void TogglePauseMenu()
    {
        if (isPaused)
            ResumeGame();
        else
            PauseGame();
    }

    public void MainMenu()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene("MainGame");
    }
}
