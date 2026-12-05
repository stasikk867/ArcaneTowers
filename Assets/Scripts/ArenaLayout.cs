using UnityEngine;

// Розмітка арени, яка визначається автоматично з об'єктів сцени:
// X лівої/правої дороги (за баштами гравця) і Z річки (мостів).
// Завдяки цьому арену можна збільшувати чи переставляти будівлі,
// не змінюючи чисел у коді LaneRoute.
public static class ArenaLayout
{
    private static bool computed;
    private static bool valid;
    private static float leftLaneX;
    private static float rightLaneX;
    private static float riverZ;

    public static bool Valid { get { Compute(); return valid; } }
    public static float LeftLaneX { get { Compute(); return leftLaneX; } }
    public static float RightLaneX { get { Compute(); return rightLaneX; } }
    public static float RiverZ { get { Compute(); return riverZ; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => computed = false;

    // Викликається з GameBootstrap при кожному завантаженні сцени.
    public static void Invalidate() => computed = false;

    private static void Compute()
    {
        if (computed) return;
        computed = true;
        valid = false;

        float minX = float.MaxValue, maxX = float.MinValue;
        int towers = 0;

        foreach (BuildingHealth b in Object.FindObjectsByType<BuildingHealth>())
        {
            if (b.isMainCastle) continue;
            BuildingTeam t = b.GetComponent<BuildingTeam>();
            if (t == null || !t.isPlayerBuilding) continue;

            minX = Mathf.Min(minX, b.transform.position.x);
            maxX = Mathf.Max(maxX, b.transform.position.x);
            towers++;
        }

        if (towers < 2) return;

        leftLaneX = minX;
        rightLaneX = maxX;

        GameObject river = GameObject.Find("River");
        riverZ = river != null ? river.transform.position.z : 0f;
        valid = true;
    }
}
