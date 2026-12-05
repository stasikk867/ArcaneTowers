using UnityEngine;

// Автоматично підлаштовує камеру так, щоб арена займала весь екран
// над панеллю карт — незалежно від роздільної здатності монітора.
// Кут нахилу камери зберігається, змінюється лише відстань і центр.
public class CameraFramer : MonoBehaviour
{
    [Tooltip("Частка екрана знизу, зайнята панеллю карт.")]
    public float bottomUiFraction = 0.27f;
    [Tooltip("Частка екрана зверху, зайнята таймером.")]
    public float topUiFraction = 0.14f;
    public float extraHeight = 1.6f;   // запас над баштами

    private Camera cam;
    private Bounds arena;
    private int lastWidth, lastHeight;
    private Quaternion baseRotation;

    // Підібрана позиція камери (використовує головне меню для повернення).
    public static bool HasPose { get; private set; }
    public static Vector3 PosePosition { get; private set; }
    public static Quaternion PoseRotation { get; private set; }
    public static Vector3 ArenaCenter { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => HasPose = false;

    internal static void Bootstrap()
    {
        if (FindAnyObjectByType<UnitPlacementController>() == null || Camera.main == null)
            return;

        if (Camera.main.GetComponent<CameraFramer>() == null)
            Camera.main.gameObject.AddComponent<CameraFramer>();
    }

    private void Start()
    {
        cam = GetComponent<Camera>();

        UnitPlacementController placement = FindAnyObjectByType<UnitPlacementController>();
        if (placement == null || placement.battlefieldCollider == null)
        {
            enabled = false;
            return;
        }

        arena = placement.battlefieldCollider.bounds;
        baseRotation = transform.rotation;
        ArenaCenter = arena.center;
        Frame();
    }

    private void LateUpdate()
    {
        if (Screen.width != lastWidth || Screen.height != lastHeight)
        {
            Vector3 p = transform.position;
            Quaternion r = transform.rotation;
            Frame();

            // У меню камерою керує MainMenuController — лише оновлюємо позу.
            if (MainMenuController.IsOpen)
            {
                transform.position = p;
                transform.rotation = r;
            }
        }
    }

    private void Frame()
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        transform.rotation = baseRotation;

        Vector3 min = arena.min;
        Vector3 max = arena.max + Vector3.up * extraHeight;
        Vector3[] corners =
        {
            new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
            new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
            new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z),
            new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z)
        };

        Vector3 forward = transform.forward;
        Vector3 up = transform.up;
        Vector3 center = arena.center;
        float allowed = 1f - topUiFraction - bottomUiFraction;

        // 1) Найменша відстань, за якої арена влазить у вільну смугу екрана
        //    за висотою (зсув по вертикалі на висоту майже не впливає).
        float lo = 2f, hi = 60f;
        for (int i = 0; i < 30; i++)
        {
            float mid = (lo + hi) * 0.5f;
            Measure(center - forward * mid, corners, out Vector2 yr, out bool xOk);
            if (xOk && yr.y - yr.x <= allowed)
                hi = mid;
            else
                lo = mid;
        }

        // 2) Зсуваємо камеру вгору/вниз, щоб арена стала по центру вільної зони.
        Vector3 pos = center - forward * hi;
        float targetMid = bottomUiFraction + allowed * 0.5f;
        float worldPerViewport = 2f * hi * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

        for (int i = 0; i < 6; i++)
        {
            Measure(pos, corners, out Vector2 yr, out _);
            float currentMid = (yr.x + yr.y) * 0.5f;
            pos -= up * (targetMid - currentMid) * worldPerViewport;
        }

        // 3) Невеликий запас, якщо після зсуву щось виходить за межі.
        for (int i = 0; i < 20 && !Fits(pos, corners, out _); i++)
            pos -= forward * 0.2f;

        transform.position = pos;

        HasPose = true;
        PosePosition = pos;
        PoseRotation = baseRotation;
    }

    private void Measure(Vector3 position, Vector3[] corners, out Vector2 yRange, out bool xOk)
    {
        Vector3 saved = transform.position;
        transform.position = position;

        float yMin = 1f, yMax = 0f;
        xOk = true;

        foreach (Vector3 c in corners)
        {
            Vector3 v = cam.WorldToViewportPoint(c);
            yMin = Mathf.Min(yMin, v.y);
            yMax = Mathf.Max(yMax, v.y);
            if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f) xOk = false;
        }

        transform.position = saved;
        yRange = new Vector2(yMin, yMax);
    }

    private bool Fits(Vector3 position, Vector3[] corners, out Vector2 yRange)
    {
        Vector3 saved = transform.position;
        transform.position = position;

        float yMin = 1f, yMax = 0f;
        bool ok = true;

        foreach (Vector3 c in corners)
        {
            Vector3 v = cam.WorldToViewportPoint(c);
            yMin = Mathf.Min(yMin, v.y);
            yMax = Mathf.Max(yMax, v.y);

            if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f ||
                v.y < bottomUiFraction || v.y > 1f - topUiFraction)
                ok = false;
        }

        transform.position = saved;
        yRange = new Vector2(yMin, yMax);
        return ok;
    }
}
