using UnityEngine;
using UnityEngine.SceneManagement;

public class CreateRoom : MonoBehaviour
{
  public void X()
  {
    SceneManager.LoadSceneAsync(1);
  }

  public void CreateLobby()
  {
    SceneManager.LoadSceneAsync(13);
  }
}
