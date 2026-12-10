using UnityEngine;
using UnityEngine.SceneManagement;

public class StartCreateorjoinroom : MonoBehaviour
{
    public void JoinRoom()
    {
        SceneManager.LoadSceneAsync(2);
    }

    public void CreateRoom()
    {
        SceneManager.LoadSceneAsync(3);
    }

    public void X()
    {
        SceneManager.LoadSceneAsync(0);
    }
}
