using UnityEngine;

// Автоматично підлаштовує камеру так, щоб арена займала весь екран
// над панеллю карт — незалежно від роздільної здатності монітора.
// Кут нахилу камери зберігається, змінюється лише відстань і центр.
public class CameraFramer : MonoBehaviour
{
    [Tooltip("Частка екрана знизу, зайнята панеллю карт.")]
    public float bottomUiFraction = 0.27f;
    [Tooltip("Частка екрана зверху, зайнята таймером.")]
    public float topUiFraction = 0.06f;
    public float extraHeight = 1.6f;   // запас над баштами

    private Camera cam;
    private Bounds arena;
    private int lastWidth, lastHeight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<UnitPlacementController>() == null || Camera.main == null)
            return;

        if (Camera.main.GetComponent<CameraFramer>() == null)
            Camera.main.gameObject.AddComponent<CameraFramer>();
    }

    private void Start()
    {
        cam = GetComponent<Camera>();

        UnitPlacementController placement = FindFirstObjectByType<UnitPlacementController>();
        if (placement == null || placement.battlefieldCollider == null)
        {
            enabled = false;
            return;
        }

        arena = placement.battlefieldCollider.bounds;
        Frame();
    }

    private void LateUpdate()
    {
        if (Screen.width != lastWidth || Screen.height != lastHeight)
            Frame();
    }

    private void Frame()
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;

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
        Vector3 center = arena.center;

        // Бінарний пошук відстані, за якої всі кути арени влазять у
        // вільну частину екрана.
        float lo = 2f, hi = 60f;
        for (int i = 0; i < 30; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (Fits(center - forward * mid, corners, out _))
                hi = mid;
            else
                lo = mid;
        }

        Vector3 pos = center - forward * hi;

        // Центруємо по вертикалі в межах вільної зони.
        Fits(pos, corners, out Vector2 range);
        float targetMid = (bottomUiFraction + (1f - topUiFraction)) * 0.5f;
        float currentMid = (range.x + range.y) * 0.5f;
        Vector3 up = transform.up;
        float worldPerViewport = 2f * hi * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        pos -= up * (targetMid - currentMid) * worldPerViewport;

        // Після зсуву ще раз гарантуємо, що все влазить.
        for (int i = 0; i < 20 && !Fits(pos, corners, out _); i++)
            pos -= forward * 0.25f;

        transform.position = pos;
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
