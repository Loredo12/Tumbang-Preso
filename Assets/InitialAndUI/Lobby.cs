using UnityEngine;
using UnityEngine.SceneManagement;

public class Lobby : MonoBehaviour
{
  public void X()
  {
    SceneManager.LoadSceneAsync(5);
  }

  public void StartGame()
  {
    SceneManager.LoadSceneAsync(18);
  }

  public void invply1()
  {
    SceneManager.LoadSceneAsync(11);
  }
}
