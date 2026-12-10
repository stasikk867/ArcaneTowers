
using UnityEngine;

public class UnitMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 1f;
    public float stopDistance = 1.2f;
    public float detectionRange = 8f;

    [Header("Flight Settings")]
    public float flightHeight = 1.5f;

    [Header("Target Settings")]
    public float buildingLaneTolerance = 2.25f;
    public float targetRefreshInterval = 0.5f;

    private UnitTeam myTeam;
    private UnitCombat myCombat;
    private LaneRoute laneRoute;

    private Transform currentTarget;

    public Transform CurrentTarget => currentTarget;
    private float nextTargetRefresh;
    private float targetHeight;

    private void Start()
    {
        myTeam = GetComponent<UnitTeam>();
        myCombat = GetComponent<UnitCombat>();

        if (myTeam == null)
        {
            Debug.LogError(name + ": UnitTeam missing!");
            enabled = false;
            return;
        }

        laneRoute = GetComponent<LaneRoute>();

        if (laneRoute == null)
            laneRoute = gameObject.AddComponent<LaneRoute>();

        laneRoute.Initialize(myTeam);

        targetHeight = transform.position.y +
            (myTeam.isFlying ? flightHeight : 0f);
        lastSafePosition = transform.position;
    }

    private void Update()
    {
        if (myTeam == null || laneRoute == null)
            return;

        // Заморожений юніт стоїть на місці.
        if (UnitStatus.IsFrozenObject(this))
            return;

        laneRoute.UpdateBridgeProgress();

        // 1. Ворожий юніт поруч має пріоритет: зупиняємось і б'ємося з ним
        //    (раніше до переходу мосту юніт ігнорував ворогів і йшов далі).
        if (Time.time >= nextEnemyScan || !IsTargetValid(nearbyEnemy))
        {
            nearbyEnemy = Time.time < ignoreEnemiesUntil ? null : FindReachableEnemyUnit();
            nextEnemyScan = Time.time + 0.2f;
        }

        if (nearbyEnemy != null)
        {
            currentTarget = nearbyEnemy;
            MoveTowardsTarget(nearbyEnemy);
        }
        else if (!laneRoute.HasCrossedBridge)
        {
            currentTarget = null;
            MoveToBridge();
        }
        else
        {
            if (Time.time >= nextTargetRefresh ||
                !IsTargetValid(currentTarget))
            {
                currentTarget = FindTarget();
                nextTargetRefresh =
                    Time.time + targetRefreshInterval;
            }

            if (currentTarget != null)
                MoveTowardsTarget(currentTarget);
            else
                MoveForward();
        }

        KeepDistanceFromAllies();
        ConstrainToWalkable();

        if (myTeam.isFlying)
        {
            Vector3 position = transform.position;
            position.y = targetHeight;
            transform.position = position;
        }

        StuckWatchdog();
    }

    // ---------- Сторож застрягання ----------
    // Якщо юніт довго не рухається і нікого не б'є — примусово шукаємо
    // нову ціль (будь-яку ворожу будівлю), ігноруючи «недосяжних» ворогів.
    private Vector3 watchPos;
    private float watchTime;
    private float ignoreEnemiesUntil;

    private string NearestAnyUnitInfo()
    {
        string info = "-"; float best = 1.5f;
        foreach (UnitMovement o in all)
        {
            if (o == this || o == null) continue;
            float dd = HorizontalDistance(o.transform.position, transform.position);
            if (dd < best) { best = dd; info = o.name + "@" + dd.ToString("F2"); }
        }
        return info;
    }

    private void StuckWatchdog()
    {
        Vector3 d = transform.position - watchPos;
        d.y = 0f;
        if (d.sqrMagnitude > 0.04f)
        {
            watchPos = transform.position;
            watchTime = Time.time;
            return;
        }

        bool attacking = myCombat != null &&
            Time.time - myCombat.LastAttackTime < myCombat.attackCooldown + 0.4f;
        if (attacking)
        {
            watchTime = Time.time;
            return;
        }

        if (Time.time - watchTime < 0.6f)
            return;

#if UNITY_EDITOR
        Debug.Log("STUCK " + name + " target=" + (currentTarget != null ? currentTarget.name : "null") +
                  " crossed=" + laneRoute.HasCrossedBridge + " pos=" + transform.position.ToString("F1"));
#endif
        watchTime = Time.time;
        nearbyEnemy = null;

        // Юніт уже за серединою річки, але міст не зарахований — зараховуємо.
        if (!laneRoute.HasCrossedBridge)
        {
            float rel = transform.position.z - laneRoute.bridgeZ;
            if (myTeam.isPlayerUnit ? rel > 0f : rel < 0f)
                laneRoute.ForceCrossed();
        }
        ignoreEnemiesUntil = Time.time + 1.5f;
        if (laneRoute.HasCrossedBridge || myTeam.isFlying)
        {
            Transform b = FindNearestEnemyBuilding();
            if (b != null) currentTarget = b;
            nextTargetRefresh = Time.time + 1.5f;
        }
    }

    private Transform nearbyEnemy;
    private float nextEnemyScan;

    // Список усіх юнітів — для розштовхування, щоб не стояли один в одному.
    private static readonly System.Collections.Generic.List<UnitMovement> all =
        new System.Collections.Generic.List<UnitMovement>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all.Clear();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // Найближчий ворожий юніт, до якого можна дійти: на тому ж березі річки
    // (або юніт літає / вже перейшов міст). Голем ворогів-юнітів ігнорує.
    private Transform FindReachableEnemyUnit()
    {
        if (myCombat == null || myCombat.attacksBuildingsOnly)
            return null;

        Transform enemy = FindNearestEnemyUnit();
        if (enemy == null)
            return null;

        if (myTeam.isFlying || laneRoute.HasCrossedBridge)
            return enemy;

        float riverZ = laneRoute.bridgeZ;
        bool sameSide = Mathf.Sign(enemy.position.z - riverZ) == Mathf.Sign(transform.position.z - riverZ);
        return sameSide ? enemy : null;
    }

    private void KeepDistanceFromAllies()
    {
        const float minDist = 0.42f;
        Vector3 push = Vector3.zero;
        Vector3 me = transform.position;

        foreach (UnitMovement other in all)
        {
            if (other == this || other == null || other.myTeam == null) continue;
            if (other.myTeam.isFlying != myTeam.isFlying) continue;
            // Розштовхуємо лише союзників: ворог, що стоїть на мосту, не повинен
            // «відпихати» юніта назад (через це голем топтався на місці).
            if (other.myTeam.isPlayerUnit != myTeam.isPlayerUnit) continue;

            Vector3 d = me - other.transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist >= minDist) continue;

            if (dist < 0.001f)
                d = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));

            push += d.normalized * (minDist - dist);
        }

        if (push.sqrMagnitude > 0f)
            // Слабше за власний рух — юніт може протиснутися повз союзника
            // (раніше поштовх дорівнював швидкості й юніт стояв за спиною іншого).
            transform.position += Vector3.ClampMagnitude(push, moveSpeed * 0.55f * Time.deltaTime);
    }

    private bool IsTargetValid(Transform target)
    {
        if (target == null)
            return false;

        UnitHealth unitHealth =
            target.GetComponent<UnitHealth>();

        if (unitHealth != null)
            return !unitHealth.IsDestroyed;

        BuildingHealth buildingHealth =
            target.GetComponent<BuildingHealth>();

        if (buildingHealth != null)
            return !buildingHealth.IsDestroyed;

        return false;
    }

    // Спершу виходимо до входу на міст на своєму березі, потім ідемо прямо
    // по мосту (раніше юніт ішов навскіс і перетинав річку вбрід).
    private void MoveToBridge()
    {
        Vector3 bridgePosition =
            laneRoute.GetBridgePosition(transform.position.y);

        if (!myTeam.isFlying && ArenaLayout.Valid &&
            Mathf.Abs(transform.position.x - laneRoute.LaneX) > 0.12f)
        {
            float side = myTeam.isPlayerUnit ? -1f : 1f;
            float entryZ = ArenaLayout.RiverZ + side * (ArenaLayout.RiverHalfWidth + 0.35f);

            // Якщо юніт ще далеко від річки — не обов'язково підходити до самого краю.
            float z = transform.position.z;
            bool beforeEntry = myTeam.isPlayerUnit ? z < entryZ : z > entryZ;
            Vector3 entry = new Vector3(laneRoute.LaneX, transform.position.y, beforeEntry ? Mathf.MoveTowards(z, entryZ, 0.6f) : entryZ);
            MoveHorizontally(entry);
            return;
        }

        MoveHorizontally(bridgePosition);
    }

    // Наземні юніти не можуть заходити у воду (окрім мостів) і виходити за поле.
    private void ConstrainToWalkable()
    {
        if (myTeam.isFlying || !ArenaLayout.Valid) return;

        Vector3 p = transform.position;
        Bounds f = ArenaLayout.Field;
        p.x = Mathf.Clamp(p.x, f.min.x + 0.2f, f.max.x - 0.2f);
        p.z = Mathf.Clamp(p.z, f.min.z + 0.2f, f.max.z - 0.2f);

        if (ArenaLayout.IsInWater(p))
        {
            float rz = ArenaLayout.RiverZ;
            float half = ArenaLayout.RiverHalfWidth + 0.13f;
            float fromZ = lastSafePosition.z;
            p.z = fromZ >= rz ? rz + half : rz - half;
        }
        else
        {
            lastSafePosition = p;
        }

        transform.position = p;
    }

    private Vector3 lastSafePosition;

    private Transform FindTarget()
    {
        if (myCombat == null)
            return FindNearestEnemyBuilding();

        if (myCombat.attacksBuildingsOnly)
            return FindNearestEnemyBuilding();

        Transform enemyUnit = FindNearestEnemyUnit();

        if (enemyUnit != null)
            return enemyUnit;

        if (myCombat.attacksBuildings)
            return FindNearestEnemyBuilding();

        return null;
    }

    private Transform FindNearestEnemyUnit()
    {
        if (myCombat == null)
            return null;

        UnitTeam[] units =
            UnitTeam.Snapshot();

        Transform nearest = null;
        float nearestDistance = detectionRange;

        foreach (UnitTeam unit in units)
        {
            if (unit == null ||
                unit.gameObject == gameObject ||
                unit.isPlayerUnit == myTeam.isPlayerUnit)
                continue;

            if (!laneRoute.IsOnSameLane(unit.transform))
                continue;

            if (unit.isFlying && !myCombat.attacksAir)
                continue;

            if (!unit.isFlying && !myCombat.attacksGround)
                continue;

            UnitHealth health =
                unit.GetComponent<UnitHealth>();

            if (health == null || health.IsDestroyed)
                continue;

            float distance = HorizontalDistance(
                transform.position,
                unit.transform.position
            );

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = unit.transform;
            }
        }

        return nearest;
    }

    private Transform FindNearestEnemyBuilding()
    {
        BuildingHealth[] buildings =
            BuildingHealth.Snapshot();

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

            float distance = HorizontalDistance(
                transform.position,
                building.transform.position
            );

            if (distance < nearestAnyDistance)
            {
                nearestAnyDistance = distance;
                nearestAnyBuilding = building.transform;
            }

            if (Mathf.Abs(
                building.transform.position.x -
                laneRoute.LaneX) <= buildingLaneTolerance &&
                distance < nearestLaneDistance)
            {
                nearestLaneDistance = distance;
                nearestLaneBuilding = building.transform;
            }
        }

        return nearestLaneBuilding != null
            ? nearestLaneBuilding
            : nearestAnyBuilding;
    }

    private void MoveTowardsTarget(Transform target)
    {
        if (target == null)
            return;

        Vector3 targetPoint = GetClosestTargetPoint(target);

        // До будівель підходимо ближче (щоб удар голема/воїна виглядав природно).
        bool isBuilding = target.GetComponent<BuildingHealth>() != null;
        float desiredDistance = myCombat != null
            ? myCombat.attackRange * (isBuilding ? 0.5f : 0.85f)
            : stopDistance;

        float distance = HorizontalDistance(
            transform.position,
            targetPoint
        );

        if (distance > desiredDistance)
            MoveHorizontally(RiverDetour(targetPoint));
    }

    // Якщо ціль на іншому березі — йдемо через найближчий міст, а не навпростець
    // (раніше юніт упирався в берег і довго «тупцював» на місці).
    private Vector3 RiverDetour(Vector3 targetPoint)
    {
        if (myTeam.isFlying || !ArenaLayout.Valid)
            return targetPoint;

        float rz = ArenaLayout.RiverZ;
        float myRel = transform.position.z - rz;
        float tRel = targetPoint.z - rz;
        float edge = ArenaLayout.RiverHalfWidth + 0.15f;

        // Обидва на одному березі (або ціль на самому мосту) — йдемо прямо.
        if (Mathf.Sign(myRel) == Mathf.Sign(tRel) || Mathf.Abs(tRel) < edge && Mathf.Abs(myRel) < edge)
            return targetPoint;

        float lane = Mathf.Abs(transform.position.x - ArenaLayout.LeftLaneX) <=
                     Mathf.Abs(transform.position.x - ArenaLayout.RightLaneX)
            ? ArenaLayout.LeftLaneX : ArenaLayout.RightLaneX;

        float mySide = Mathf.Sign(myRel);
        if (Mathf.Abs(transform.position.x - lane) > 0.15f && Mathf.Abs(myRel) > ArenaLayout.RiverHalfWidth)
            return new Vector3(lane, transform.position.y, rz + mySide * (edge + 0.2f));

        return new Vector3(lane, transform.position.y, rz - mySide * (edge + 0.3f));
    }

    private Vector3 GetClosestTargetPoint(Transform target)
    {
        Collider[] colliders =
            target.GetComponentsInChildren<Collider>();

        Vector3 closestPoint = target.position;
        float closestDistance = Mathf.Infinity;
        bool found = false;

        foreach (Collider targetCollider in colliders)
        {
            if (targetCollider == null ||
                !targetCollider.enabled ||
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
                found = true;
            }
        }

        return found ? closestPoint : target.position;
    }

    private void MoveForward()
    {
        Vector3 direction = myTeam.isPlayerUnit
            ? Vector3.forward
            : Vector3.back;

        Vector3 destination = transform.position +
            direction * 2f;

        MoveHorizontally(destination);
    }

    private void MoveHorizontally(Vector3 destination)
    {
        Vector3 current = transform.position;

        Vector3 target = new Vector3(
            destination.x,
            current.y,
            destination.z
        );

        transform.position = Vector3.MoveTowards(
            current,
            target,
            moveSpeed * Time.deltaTime
        );
    }

    private float HorizontalDistance(
        Vector3 first,
        Vector3 second)
    {
        first.y = 0f;
        second.y = 0f;

        return Vector3.Distance(first, second);
    }
}
