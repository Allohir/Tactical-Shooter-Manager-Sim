using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public void StartGame()
    {
        SceneManager.LoadScene(SceneRoutes.MatchSetup);
    }

    public void Quit()
    {
        Application.Quit();
    }
}