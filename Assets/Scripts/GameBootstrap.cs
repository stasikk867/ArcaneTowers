using UnityEngine;
using UnityEngine.SceneManagement;

// Єдина точка ініціалізації додаткових систем (меню, HUD, камера, оформлення,
// звук). Викликається при першому завантаженні сцени і після кожного
// перезапуску (SceneManager.LoadScene), бо RuntimeInitializeOnLoadMethod
// спрацьовує лише один раз за запуск гри.
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void FirstLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        InitScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            InitScene();
    }

    private static void InitScene()
    {
        ArenaLayout.Invalidate();
        MaterialFixer.FixScene();
        MainMenuController.Bootstrap();
        GameAudio.Bootstrap();
        CameraFramer.Bootstrap();
        ArenaDecorator.Bootstrap();
        ArenaStyler.Bootstrap();
        HudController.Bootstrap();
    }
}
