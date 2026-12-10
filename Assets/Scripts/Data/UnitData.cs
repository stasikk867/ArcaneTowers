using System.Collections.Generic;
using UnityEngine;

// Характеристики одного типу бійця (ScriptableObject).
// Усі числа бійців — ціна, HP, шкода, дальність, швидкість, цілі —
// зберігаються в окремих файлах Assets/Resources/Units/*.asset
// і змінюються в Inspector без правки коду чи префабів.
// Під час появи бійця (UnitHealth.Awake) дані застосовуються до його компонентів.
[CreateAssetMenu(fileName = "NewUnitData", menuName = "Arcane Towers/Unit Data")]
public class UnitData : ScriptableObject
{
    [Header("Картка")]
    [Tooltip("Ідентифікатор карти: warrior, archer, golem, drone, mage, spirit.")]
    public string id;
    public string title;
    [TextArea] public string description;
    [Min(1)] public int energyCost = 3;

    [Header("Здоров'я та рух")]
    [Min(1)] public int maxHealth = 500;
    [Min(0f)] public float moveSpeed = 1f;
    public bool isFlying;

    [Header("Атака")]
    [Min(0)] public int damage = 100;
    [Min(0.1f)] public float attackRange = 1f;
    [Min(0.1f)] public float attackCooldown = 1f;

    [Header("Цілі")]
    public bool attacksGround = true;
    public bool attacksAir;
    public bool attacksBuildings = true;
    [Tooltip("Атакує лише будівлі (як Голем).")]
    public bool attacksBuildingsOnly;

    [Header("Особливі властивості")]
    [Tooltip("Радіус шкоди по області (Маг). 0 — звичайна атака.")]
    [Min(0f)] public float splashRadius;
    [Tooltip("Вибухає при першій атаці (Вогняний дух).")]
    public bool explodeOnAttack;
    [Min(0f)] public float explodeRadius = 1.3f;

    // ---------- завантаження ----------

    private static Dictionary<string, UnitData> cache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache = null;

    // Дані за ідентифікатором карти (null, якщо такого файлу немає).
    public static UnitData Get(string unitId)
    {
        if (string.IsNullOrEmpty(unitId)) return null;

        if (cache == null)
        {
            cache = new Dictionary<string, UnitData>();
            foreach (UnitData d in Resources.LoadAll<UnitData>("Units"))
                if (d != null && !string.IsNullOrEmpty(d.id))
                    cache[d.id] = d;
        }

        return cache.TryGetValue(unitId, out UnitData data) ? data : null;
    }

    // Знаходить дані для бійця за назвою його об'єкта (PlayerGolem(Clone) → golem)
    // і переносить характеристики в компоненти. Повертає false, якщо даних немає.
    public static bool ApplyToUnit(GameObject unit)
    {
        if (unit == null) return false;
        UnitData data = Get(CardLibrary.IdFromName(unit.name));
        if (data == null) return false;
        data.ApplyTo(unit);
        return true;
    }

    public void ApplyTo(GameObject unit)
    {
        UnitHealth health = unit.GetComponent<UnitHealth>();
        if (health != null)
            health.maxHealth = maxHealth;

        UnitMovement movement = unit.GetComponent<UnitMovement>();
        if (movement != null)
            movement.moveSpeed = moveSpeed;

        UnitTeam team = unit.GetComponent<UnitTeam>();
        if (team != null)
            team.isFlying = isFlying;

        UnitCombat combat = unit.GetComponent<UnitCombat>();
        if (combat != null)
        {
            combat.damage = damage;
            combat.attackRange = attackRange;
            combat.attackCooldown = attackCooldown;
            combat.attacksGround = attacksGround;
            combat.attacksAir = attacksAir;
            combat.attacksBuildings = attacksBuildings;
            combat.attacksBuildingsOnly = attacksBuildingsOnly;
            combat.splashRadius = splashRadius;
            combat.explodeOnAttack = explodeOnAttack;
            combat.explodeRadius = explodeRadius;
        }
    }
}
