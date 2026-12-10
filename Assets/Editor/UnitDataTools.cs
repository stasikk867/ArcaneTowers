using System.IO;
using UnityEditor;
using UnityEngine;

// Створює файли UnitData (Assets/Resources/Units) з поточними характеристиками бійців.
// Значення для Воїна, Лучника, Голема й Дрона беруться з їхніх префабів,
// для Мага й Вогняного духу — ті, що були задані в CardLibrary.
// Наявні файли не перезаписуються, тож зміни, зроблені в Inspector, зберігаються.
public static class UnitDataTools
{
    private const string Folder = "Assets/Resources/Units";

    [MenuItem("Arcane Towers/Create Unit Data")]
    public static void CreateAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Resources", "Units");

        FromPrefab("warrior", "Воїн", 3, "Ближній бій. Б'є лише наземні цілі.", "Assets/Prefabs/PlayerWarrior.prefab");
        FromPrefab("archer", "Лучник", 3, "Стріляє здалеку, б'є і дронів.", "Assets/Prefabs/PlayerArcher.prefab");
        FromPrefab("golem", "Голем", 5, "Багато HP. Атакує лише будівлі.", "Assets/Prefabs/PlayerGolem.prefab");
        FromPrefab("drone", "Дрон", 4, "Літає. Воїни й голем його не дістають.", "Assets/Prefabs/PlayerDrone.prefab");

        Create("mage", d =>
        {
            d.title = "Маг"; d.energyCost = 4;
            d.description = "НОВИЙ. Магічна куля б'є по області — проти груп.";
            d.maxHealth = 320; d.moveSpeed = 0.9f;
            d.damage = 90; d.attackRange = 3.6f; d.attackCooldown = 1.7f;
            d.attacksGround = true; d.attacksAir = true; d.attacksBuildings = true;
            d.splashRadius = 1.1f;
        });

        Create("spirit", d =>
        {
            d.title = "Вогняний дух"; d.energyCost = 2;
            d.description = "НОВИЙ. Швидкий, вибухає при першій атаці.";
            d.maxHealth = 130; d.moveSpeed = 1.9f;
            d.damage = 170; d.attackRange = 0.9f; d.attackCooldown = 0.5f;
            d.attacksGround = true; d.attacksAir = false; d.attacksBuildings = true;
            d.explodeOnAttack = true; d.explodeRadius = 1.3f;
        });

        AssetDatabase.SaveAssets();
        Debug.Log("Unit Data: готово (" + Folder + ")");
    }

    private static void FromPrefab(string id, string title, int cost, string description, string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Create(id, d =>
        {
            d.title = title;
            d.energyCost = cost;
            d.description = description;
            if (prefab == null) return;

            UnitHealth h = prefab.GetComponent<UnitHealth>();
            if (h != null) d.maxHealth = h.maxHealth;

            UnitMovement m = prefab.GetComponent<UnitMovement>();
            if (m != null) d.moveSpeed = m.moveSpeed;

            UnitTeam t = prefab.GetComponent<UnitTeam>();
            if (t != null) d.isFlying = t.isFlying;

            UnitCombat c = prefab.GetComponent<UnitCombat>();
            if (c != null)
            {
                d.damage = c.damage;
                d.attackRange = c.attackRange;
                d.attackCooldown = c.attackCooldown;
                d.attacksGround = c.attacksGround;
                d.attacksAir = c.attacksAir;
                d.attacksBuildings = c.attacksBuildings;
                d.attacksBuildingsOnly = c.attacksBuildingsOnly;
                d.splashRadius = c.splashRadius;
                d.explodeOnAttack = c.explodeOnAttack;
                d.explodeRadius = c.explodeRadius;
            }
        });
    }

    private static void Create(string id, System.Action<UnitData> fill)
    {
        string path = Folder + "/" + id + ".asset";
        if (File.Exists(path)) return;

        UnitData data = ScriptableObject.CreateInstance<UnitData>();
        data.id = id;
        fill(data);
        AssetDatabase.CreateAsset(data, path);
    }
}
