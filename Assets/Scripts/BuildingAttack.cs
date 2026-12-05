
using UnityEngine;

public class BuildingAttack : MonoBehaviour
{
    [Header("Attack Settings")]
    public int damage = 100;
    public float attackRange = 5f;
    public float attackCooldown = 1.5f;
    public bool isPlayerBuilding = true;

    [Header("Allowed Targets")]
    public bool attacksGround = true;
    public bool attacksAir = true;
    public bool attacksBuildings = false;

    private float nextAttackTime;

    private void Awake()
    {
        // Єдине джерело правди про команду — BuildingTeam.
        // Раніше прапорець дублювався і на PlayerRightTower був хибним.
        BuildingTeam team = GetComponent<BuildingTeam>();

        if (team != null)
            isPlayerBuilding = team.isPlayerBuilding;
    }

    private void Update()
    {
        if (Time.time < nextAttackTime)
            return;

        if (UnitStatus.IsFrozenObject(this))
            return;

        UnitTeam[] units = FindObjectsByType<UnitTeam>();

        UnitHealth unitTarget = null;
        float nearestDistance = attackRange;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || unit.isPlayerUnit == isPlayerBuilding)
                continue;

            UnitHealth health = unit.GetComponent<UnitHealth>();

            if (health == null || health.IsDestroyed)
                continue;

            // Перевіряємо, чи може будівля атакувати цей тип юніта
            if (unit.isFlying && !attacksAir)
                continue;

            if (!unit.isFlying && !attacksGround)
                continue;

            float distance = Vector3.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                unitTarget = health;
            }
        }

        // Атакуємо найближчого допустимого юніта
        if (unitTarget != null)
        {
            MagicProjectile.Launch(GetMuzzle(), unitTarget.transform, damage, isPlayerBuilding);
            nextAttackTime = Time.time + attackCooldown;
            return;
        }

        // Якщо юнітів немає, за потреби шукаємо ворожу будівлю
        if (!attacksBuildings)
            return;

        BuildingHealth[] buildings = FindObjectsByType<BuildingHealth>();

        BuildingHealth buildingTarget = null;
        nearestDistance = attackRange;

        foreach (BuildingHealth building in buildings)
        {
            if (building == null || building.IsDestroyed)
                continue;

            BuildingTeam team = building.GetComponent<BuildingTeam>();

            if (team == null || team.isPlayerBuilding == isPlayerBuilding)
                continue;

            float distance = Vector3.Distance(
                transform.position,
                building.transform.position
            );

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                buildingTarget = building;
            }
        }

        if (buildingTarget != null)
        {
            MagicProjectile.Launch(GetMuzzle(), buildingTarget.transform, damage, isPlayerBuilding);
            nextAttackTime = Time.time + attackCooldown;
        }
    }

    // Точка вильоту снаряда — верх будівлі.
    private Vector3 GetMuzzle()
    {
        ArcaneCrystal crystal = GetComponentInChildren<ArcaneCrystal>();
        if (crystal != null)
        {
            crystal.Pulse();
            return crystal.transform.position;
        }

        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool first = true;

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }

        return new Vector3(transform.position.x, first ? transform.position.y + 1f : b.max.y, transform.position.z);
    }
}
