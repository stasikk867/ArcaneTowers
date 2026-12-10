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
        DetachManagersFromBuildings();
        ArenaLayout.Invalidate();
        MaterialFixer.FixScene();
        MainMenuController.Bootstrap();
        GameAudio.Bootstrap();
        CameraFramer.Bootstrap();
        ArenaDecorator.Bootstrap();
        ArenaStyler.Bootstrap();
        HudController.Bootstrap();
    }

    // ВАЖЛИВО: у сцені об'єкти GameManager і GolemSpawner лежать усередині
    // EnemyRightTower. Коли цю башту руйнували (Destroy), разом із нею зникали
    // таймер, енергія, колода і менеджер результату — час зупинявся, матч не
    // закінчувався, а бійці стояли. Тут такі «службові» об'єкти виносимо в корінь
    // сцени (позиція у світі зберігається). Канвази з HP-смугами не чіпаємо.
    private static void DetachManagersFromBuildings()
    {
        foreach (BuildingHealth b in Object.FindObjectsByType<BuildingHealth>(FindObjectsInactive.Include))
        {
            for (int i = b.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = b.transform.GetChild(i);
                if (child.GetComponentInChildren<Canvas>(true) != null) continue;
                if (child.GetComponentInChildren<Renderer>(true) != null) continue;
                child.SetParent(null, true);
            }
        }
    }
}
