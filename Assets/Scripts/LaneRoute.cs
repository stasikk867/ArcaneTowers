
using UnityEngine;

public class LaneRoute : MonoBehaviour
{
    [Header("Bridge Positions")]
    public float leftBridgeX = -1.97f;
    public float rightBridgeX = 2.03f;
    public float bridgeZ = -0.073f;

    [Header("Route Settings")]
    public float bridgeCrossingOffset = 0.55f;
    public float laneTolerance = 2.25f;

    public float LaneX { get; private set; }
    public bool HasCrossedBridge { get; private set; }

    private UnitTeam unitTeam;
    private bool initialized;

    public void Initialize(UnitTeam team)
    {
        if (team == null)
            return;

        unitTeam = team;

        // Беремо реальні позиції доріг і річки зі сцени.
        if (ArenaLayout.Valid)
        {
            leftBridgeX = ArenaLayout.LeftLaneX;
            rightBridgeX = ArenaLayout.RightLaneX;
            bridgeZ = ArenaLayout.RiverZ;
            // Міст вважається пройденим лише після виходу на протилежний берег.
            bridgeCrossingOffset = ArenaLayout.RiverHalfWidth + 0.25f;
        }

        // Визначаємо дорогу за найближчим мостом.
        LaneX = Mathf.Abs(transform.position.x - leftBridgeX) <=
                Mathf.Abs(transform.position.x - rightBridgeX)
            ? leftBridgeX
            : rightBridgeX;

        HasCrossedBridge = unitTeam.isPlayerUnit
            ? transform.position.z >= bridgeZ + bridgeCrossingOffset
            : transform.position.z <= bridgeZ - bridgeCrossingOffset;

        initialized = true;
    }

    private void Start()
    {
        if (!initialized)
        {
            unitTeam = GetComponent<UnitTeam>();
            Initialize(unitTeam);
        }
    }

    public void UpdateBridgeProgress()
    {
        if (unitTeam == null || HasCrossedBridge)
            return;

        // Невеликий допуск: юніт зупиняється рівно в точці виходу з мосту,
        // і через похибку float умова могла не спрацювати (ворог «стояв» за мостом).
        const float eps = 0.05f;
        if (unitTeam.isPlayerUnit)
        {
            if (transform.position.z >= bridgeZ + bridgeCrossingOffset - eps)
                HasCrossedBridge = true;
        }
        else
        {
            if (transform.position.z <= bridgeZ - bridgeCrossingOffset + eps)
                HasCrossedBridge = true;
        }
    }

   public Vector3 GetBridgePosition(float height)
{
    float crossingZ = unitTeam.isPlayerUnit
        ? bridgeZ + bridgeCrossingOffset
        : bridgeZ - bridgeCrossingOffset;

    return new Vector3(LaneX, height, crossingZ);
}

    // Позначити міст пройденим (запасний варіант для «сторожа» застрягання).
    public void ForceCrossed() => HasCrossedBridge = true;

    public bool IsOnSameLane(Transform target)
    {
        if (target == null)
            return false;

        return Mathf.Abs(target.position.x - LaneX) <= laneTolerance;
    }
}
