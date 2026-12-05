using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Інструменти редактора для Arcane Towers (меню "Arcane Towers").
public static class ArenaTools
{
    private const float ScaleX = 1.6f;   // ширина арени
    private const float ScaleZ = 1.3f;   // довжина арени

    // Збільшує арену: розсуває всі об'єкти поля, розтягує поле бою,
    // дороги та річку. Можна скасувати через Ctrl+Z або git.
    [MenuItem("Arcane Towers/Expand Arena")]
    public static void ExpandArena()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Arcane Towers: спочатку вийдіть з Play Mode.");
            return;
        }

        GameObject battlefield = GameObject.Find("Battlefield");
        if (battlefield == null)
        {
            Debug.LogError("Arcane Towers: об'єкт Battlefield не знайдено.");
            return;
        }

        if (battlefield.transform.localScale.x > 7f)
        {
            Debug.Log("Arcane Towers: арену вже збільшено — нічого не змінено.");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        int moved = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponent<RectTransform>() != null) continue; // UI
            if (root.GetComponent<Camera>() != null) continue;
            if (root.GetComponent<Light>() != null) continue;

            Transform t = root.transform;
            Undo.RecordObject(t, "Expand Arena");

            Vector3 p = t.position;
            t.position = new Vector3(p.x * ScaleX, p.y, p.z * ScaleZ);

            Vector3 s = t.localScale;
            switch (root.name)
            {
                case "Battlefield":
                    t.localScale = new Vector3(s.x * ScaleX, s.y, s.z * ScaleZ);
                    break;
                case "River":
                    t.localScale = new Vector3(s.x * ScaleX, s.y, s.z);
                    break;
                case "LeftRoad":
                case "RightRoad":
                    t.localScale = new Vector3(s.x, s.y, s.z * ScaleZ);
                    break;
            }

            moved++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Arcane Towers: арену збільшено (" + ScaleX + " × " + ScaleZ + "), переміщено об'єктів: " + moved);
    }
}
