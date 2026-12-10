using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [Header("Quit Confirmation Panel")]
    [SerializeField] private GameObject quitConfirmPanel;

    private void Start()
    {
        // Ensures the panel starts hidden when the game opens
        if (quitConfirmPanel != null)
        {
            quitConfirmPanel.SetActive(false);
        }
    }

    // 1. Assign this to your Main Menu "Quit" button
    public void OpenQuitConfirmation()
    {
        if (quitConfirmPanel != null)
        {
            quitConfirmPanel.SetActive(true);
        }
    }

    // 2. Assign this to the "No" button inside the panel
    public void CloseQuitConfirmation()
    {
        if (quitConfirmPanel != null)
        {
            quitConfirmPanel.SetActive(false);
        }
    }

    // 3. Assign this to the "Yes" button inside the panel
    public void QuitGame()
    {
        Debug.Log("Game is exiting...");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void StartGame()
    {
        SceneManager.LoadSceneAsync(0);
    }

    public void HowToPlay()
    {
        SceneManager.LoadSceneAsync(10);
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
