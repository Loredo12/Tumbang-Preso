using UnityEngine;
using UnityEngine.SceneManagement;

public class plyr2invplayer : MonoBehaviour
{
 public void Yes()
 {
    SceneManager.LoadSceneAsync(13);
 }

 public void No()
 {
    SceneManager.LoadSceneAsync(0);
 }
}
