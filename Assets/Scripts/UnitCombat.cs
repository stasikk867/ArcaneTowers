
using UnityEngine;

public class UnitCombat : MonoBehaviour
{
    [Header("Attack Settings")]
    public int damage = 100;
    public float attackRange = 1.5f;
    public float attackCooldown = 1f;

    [Header("Allowed Targets")]
    public bool attacksGround = true;
    public bool attacksAir = false;
    public bool attacksBuildings = true;
    public bool attacksBuildingsOnly = false;

    [Header("Projectile Settings")]
    public bool usesProjectile = false;
    public GameObject projectilePrefab;
    public Transform projectileSpawnPoint;

    private float nextAttackTime;

    private UnitTeam myTeam;
    private LaneRoute laneRoute;

    private void Start()
    {
        myTeam = GetComponent<UnitTeam>();
        laneRoute = GetComponent<LaneRoute>();

        if (myTeam == null)
        {
            Debug.LogError(name + ": UnitTeam component is missing!");
            enabled = false;
        }
    }

    private void Update()
    {
        if (myTeam == null || Time.time < nextAttackTime)
            return;

        Transform target = FindTarget();

        if (target == null)
            return;

        float distance = GetDistanceToTarget(target);

        if (distance > attackRange)
            return;

        Attack(target);
        nextAttackTime = Time.time + attackCooldown;
    }

    private Transform FindTarget()
    {
        if (attacksBuildingsOnly)
            return attacksBuildings ? FindNearestEnemyBuilding() : null;

        Transform enemyUnit = FindNearestEnemyUnit();

        if (enemyUnit != null)
            return enemyUnit;

        if (attacksBuildings)
            return FindNearestEnemyBuilding();

        return null;
    }

    private Transform FindNearestEnemyUnit()
    {
        UnitTeam[] units = FindObjectsByType<UnitTeam>(
            FindObjectsSortMode.None
        );

        Transform nearestTarget = null;
        float nearestDistance = attackRange;

        foreach (UnitTeam unit in units)
        {
            if (unit == null || unit.gameObject == gameObject)
                continue;

            if (unit.isPlayerUnit == myTeam.isPlayerUnit)
                continue;

            if (unit.isFlying && !attacksAir)
                continue;

            if (!unit.isFlying && !attacksGround)
                continue;

            if (laneRoute != null &&
                !laneRoute.IsOnSameLane(unit.transform))
                continue;

            UnitHealth health = unit.GetComponent<UnitHealth>();

            if (health == null || health.IsDestroyed)
                continue;

            float distance = GetDistanceToTarget(unit.transform);

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearestTarget = unit.transform;
            }
        }

        return nearestTarget;
    }

    private Transform FindNearestEnemyBuilding()
    {
        BuildingHealth[] buildings = FindObjectsByType<BuildingHealth>(
            FindObjectsSortMode.None
        );

        Transform nearestLaneBuilding = null;
        float nearestLaneDistance = Mathf.Infinity;

        Transform nearestAnyBuilding = null;
        float nearestAnyDistance = Mathf.Infinity;

        foreach (BuildingHealth building in buildings)
        {
            if (building == null || building.IsDestroyed)
                continue;

            BuildingTeam team =
                building.GetComponent<BuildingTeam>();

            if (team == null ||
                team.isPlayerBuilding == myTeam.isPlayerUnit)
                continue;

            float distance = GetDistanceToTarget(building.transform);

            if (distance < nearestAnyDistance)
            {
                nearestAnyDistance = distance;
                nearestAnyBuilding = building.transform;
            }

            if (laneRoute != null &&
                Mathf.Abs(building.transform.position.x -
                          laneRoute.LaneX) > 1.35f)
                continue;

            if (distance < nearestLaneDistance)
            {
                nearestLaneDistance = distance;
                nearestLaneBuilding = building.transform;
            }
        }

        return nearestLaneBuilding != null
            ? nearestLaneBuilding
            : nearestAnyBuilding;
    }

    // Відстань до поверхні Collider, а не до центру об'єкта.
    private float GetDistanceToTarget(Transform target)
    {
        if (target == null)
            return Mathf.Infinity;

        Collider[] colliders =
            target.GetComponentsInChildren<Collider>();

        Vector3 closestPoint = target.position;
        float closestDistance = Mathf.Infinity;

        bool foundCollider = false;

        foreach (Collider targetCollider in colliders)
        {
            if (targetCollider == null || !targetCollider.enabled ||
                targetCollider.isTrigger)
                continue;

            Vector3 point =
                targetCollider.ClosestPoint(transform.position);

            float distance = HorizontalDistance(
                transform.position,
                point
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestPoint = point;
                foundCollider = true;
            }
        }

        if (!foundCollider)
        {
            closestDistance = HorizontalDistance(
                transform.position,
                target.position
            );
        }

        return closestDistance;
    }

    private void Attack(Transform target)
    {
        if (target == null)
            return;

        if (usesProjectile && projectilePrefab != null)
        {
            Transform spawnPoint = projectileSpawnPoint != null
                ? projectileSpawnPoint
                : transform;

            GameObject projectile = Instantiate(
                projectilePrefab,
                spawnPoint.position,
                spawnPoint.rotation
            );

            ArrowProjectile arrow =
                projectile.GetComponent<ArrowProjectile>();

            if (arrow != null)
                arrow.SetTarget(target);
            else
                Destroy(projectile, 3f);
        }
        else
        {
            UnitHealth unitHealth =
                target.GetComponent<UnitHealth>();

            if (unitHealth != null)
            {
                unitHealth.TakeDamage(damage);
                return;
            }

            BuildingHealth buildingHealth =
                target.GetComponent<BuildingHealth>();

            if (buildingHealth != null)
                buildingHealth.TakeDamage(damage);
        }
    }

    private float HorizontalDistance(Vector3 first, Vector3 second)
    {
        first.y = 0f;
        second.y = 0f;

        return Vector3.Distance(first, second);
    }
}
