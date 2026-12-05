
using UnityEngine;
using UnityEngine.SceneManagement;

public class RestartManager : MonoBehaviour
{
    public void RestartGame()
    {
        Time.timeScale = 1f;

        Scene scene = SceneManager.GetActiveScene();

        // Якщо сцена є в Build Settings — звичайне перезавантаження.
        if (scene.buildIndex >= 0)
        {
            SceneManager.LoadScene(scene.buildIndex);
            return;
        }

#if UNITY_EDITOR
        // Запасний варіант для Editor, якщо сцену не додано в Build Settings.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            scene.path,
            new LoadSceneParameters(LoadSceneMode.Single)
        );
#else
        SceneManager.LoadScene(scene.name);
#endif
    }
}
