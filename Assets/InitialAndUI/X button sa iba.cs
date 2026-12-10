using UnityEngine;
using UnityEngine.SceneManagement;

public class Xbuttonsaiba : MonoBehaviour
{
    public void X()
    {
        SceneManager.LoadSceneAsync(5);
    }
    
   public void yes()
    {
        Application.Quit();
    }

    public void oo()
    {
        SceneManager.LoadSceneAsync(5);
    }

    
}
