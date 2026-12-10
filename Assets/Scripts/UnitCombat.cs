
using System;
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

    [Header("Special (нові юніти)")]
    [Tooltip("Радіус шкоди по області для магічного снаряда (Маг). 0 — звичайна атака.")]
    public float splashRadius = 0f;
    [Tooltip("Юніт вибухає при першій атаці (Вогняний дух).")]
    public bool explodeOnAttack = false;
    public float explodeRadius = 1.3f;

    [Header("Projectile Settings")]
    public bool usesProjectile = false;
    public GameObject projectilePrefab;
    public Transform projectileSpawnPoint;

    private float nextAttackTime;

    // Час останньої атаки (для «сторожа» застрягання в UnitMovement).
    public float LastAttackTime { get; private set; } = -100f;
    private float nextSearchTime;

    // Подія атаки: використовується анімацією та звуком.
    public event Action<Transform> OnAttack;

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

        if (UnitStatus.IsFrozenObject(this))
            return;

        // Пошук цілі не частіше, ніж 10 разів на секунду (продуктивність).
        if (Time.time < nextSearchTime)
            return;

        Transform target = FindTarget();

        if (target == null)
        {
            nextSearchTime = Time.time + 0.1f;
            return;
        }

        float distance = GetDistanceToTarget(target);

        if (distance > attackRange)
            return;

        Attack(target);
        nextAttackTime = Time.time + attackCooldown;
    }

    private Transform FindTarget()
    {
        // Атакуємо ту саму ціль, до якої йде юніт (раніше рух і атака могли
        // обрати різні будівлі — юніт зупинявся й нікого не бив).
        UnitMovement movement = GetComponent<UnitMovement>();
        Transform moveTarget = movement != null ? movement.CurrentTarget : null;
        if (moveTarget != null && IsAllowedTarget(moveTarget) &&
            GetDistanceToTarget(moveTarget) <= attackRange)
            return moveTarget;

        if (attacksBuildingsOnly)
            return attacksBuildings ? FindNearestEnemyBuilding() : null;

        Transform enemyUnit = FindNearestEnemyUnit();

        if (enemyUnit != null)
            return enemyUnit;

        if (attacksBuildings)
            return FindNearestEnemyBuilding();

        return null;
    }

    private bool IsAllowedTarget(Transform t)
    {
        UnitTeam unit = t.GetComponent<UnitTeam>();
        if (unit != null)
        {
            if (attacksBuildingsOnly || unit.isPlayerUnit == myTeam.isPlayerUnit) return false;
            if (unit.isFlying ? !attacksAir : !attacksGround) return false;
            UnitHealth h = unit.GetComponent<UnitHealth>();
            return h != null && !h.IsDestroyed;
        }

        BuildingHealth b = t.GetComponent<BuildingHealth>();
        if (b != null && attacksBuildings && !b.IsDestroyed)
        {
            BuildingTeam team = b.GetComponent<BuildingTeam>();
            return team != null && team.isPlayerBuilding != myTeam.isPlayerUnit;
        }

        return false;
    }

    private Transform FindNearestEnemyUnit()
    {
        UnitTeam[] units = UnitTeam.Snapshot();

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
        BuildingHealth[] buildings = BuildingHealth.Snapshot();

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

        LastAttackTime = Time.time;
        OnAttack?.Invoke(target);

        // Вогняний дух: вибух по області та загибель.
        if (explodeOnAttack)
        {
            Explode();
            return;
        }

        // Маг: магічна куля зі шкодою по області.
        if (usesProjectile && projectilePrefab == null && splashRadius > 0f)
        {
            Transform from = projectileSpawnPoint != null ? projectileSpawnPoint : transform;
            ArcaneOrb.Launch(from.position + Vector3.up * 0.5f, target, damage, splashRadius,
                myTeam.isPlayerUnit, attacksGround, attacksAir, attacksBuildings);
            return;
        }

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

            VfxLibrary.HitSpark(target.position + Vector3.up * 0.4f, false);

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

    private void Explode()
    {
        Vector3 center = transform.position;
        SplashDamage.Apply(center, explodeRadius, damage, myTeam.isPlayerUnit, attacksGround, attacksAir, attacksBuildings);
        SpellVfx.Explosion(new Vector3(center.x, VfxLibrary.GroundY(center), center.z), explodeRadius * 0.8f);

        UnitHealth health = GetComponent<UnitHealth>();
        if (health != null)
            health.TakeDamage(health.maxHealth * 10);
    }
}
