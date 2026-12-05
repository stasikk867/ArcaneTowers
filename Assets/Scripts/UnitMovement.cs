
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
    }

    private void Update()
    {
        if (myTeam == null || laneRoute == null)
            return;

        laneRoute.UpdateBridgeProgress();

        if (!laneRoute.HasCrossedBridge)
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

        if (myTeam.isFlying)
        {
            Vector3 position = transform.position;
            position.y = targetHeight;
            transform.position = position;
        }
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

    private void MoveToBridge()
    {
        Vector3 bridgePosition =
            laneRoute.GetBridgePosition(transform.position.y);

        MoveHorizontally(bridgePosition);
    }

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
            FindObjectsByType<UnitTeam>(
                FindObjectsSortMode.None
            );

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
            FindObjectsByType<BuildingHealth>(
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

        float desiredDistance = myCombat != null
            ? myCombat.attackRange * 0.85f
            : stopDistance;

        float distance = HorizontalDistance(
            transform.position,
            targetPoint
        );

        if (distance > desiredDistance)
            MoveHorizontally(targetPoint);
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
