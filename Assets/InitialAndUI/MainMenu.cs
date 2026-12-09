using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public void StartGame()
    {
        SceneManager.LoadSceneAsync(0);
    }

    public void HowToPlay()
    {
        SceneManager.LoadSceneAsync(10);
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void Profile()
    {
        SceneManager.LoadSceneAsync(11);
    }

    public void Shop()
    {
        SceneManager.LoadSceneAsync(13);
    }

    public void CreditScene()
    {
        SceneManager.LoadSceneAsync(7);
    }

    public void Settings()
    {
        SceneManager.LoadSceneAsync(12);
    }

    public void HelpCenter()
    {
        SceneManager.LoadSceneAsync(9);
    }
}
