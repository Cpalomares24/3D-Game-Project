using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    //Method for exiting the game
    public void Exit()
    {
        //Exits the game if it is running through a built version
        Application.Quit();

        #if UNITY_EDITOR

        //Stops if inside unity
        UnityEditor.EditorApplication.isPlaying = false;

        #endif
    }

    //Start the game and load the map
    public void StartGame()
    {
        SceneManager.LoadScene("FinalGameplay");
    }
}
