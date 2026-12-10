using UnityEngine;
using UnityEngine.SceneManagement;

public class JoinRoom : MonoBehaviour
{
  public void joinroom()
  {
    SceneManager.LoadSceneAsync(13);
  }

  public void X()
  {
    SceneManager.LoadSceneAsync(1);
  }
}
