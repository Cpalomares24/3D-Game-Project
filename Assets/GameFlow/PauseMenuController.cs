using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PauseMenuController : MonoBehaviour
{
    //Pause menu panel assigned for the Inspector
    [SerializeField] private GameObject pauseMenu;
    //Script for controlling the camera movement while paused
    [SerializeField] private MonoBehaviour cameraMovement;

    //Check if the game is paused or not
    private bool isPaused = false;

    private void Start()
    {
        //Make sure the game is not paused at the start
        isPaused = false;

        //Make sure the pause menu is hidden at first
        if(pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        //Make sure the game is running 
        Time.timeScale = 1f;
    }

    private void Update()
    {
        //Check if the player pressed esc  
        if(Keyboard.current != null)
        {
            if(Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                TogglePauseMenu();
            }
        }
    }

    //Resumes the game if the player isnt on the paused menu
    public void ResumeGame()
    {
        if(cameraMovement != null)
        {
            cameraMovement.enabled = true;
        }
        
        isPaused = false;

        if(pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        Time.timeScale = 1f;
    }

    //Method to pause the game
    public void PauseGame()
    {
        if(cameraMovement != null)
        {
            cameraMovement.enabled = false;
        }

        isPaused = true;

        if(pauseMenu != null)
        {
            pauseMenu.SetActive(true);
        }

        //Pauses the game
        Time.timeScale = 0f;
    }

    //Method for pausing the game
    public void TogglePauseMenu()
    {
        if(isPaused == false)
        {
            PauseGame();
        }
        else
        {
            ResumeGame();
        }
    }

    //Return back to the main screen and load it
    public void MainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainGame");
    }

}

