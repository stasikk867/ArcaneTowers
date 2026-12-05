using UnityEngine;

// Тимчасові стани юніта або будівлі. Зараз — заморожування
// (заклинання "Крижана буря"): ціль не рухається й не атакує.
public class UnitStatus : MonoBehaviour
{
    private float frozenUntil;
    private GameObject iceVisual;

    public bool IsFrozen => Time.time < frozenUntil;

    public static void Freeze(GameObject target, float duration)
    {
        if (target == null) return;

        UnitStatus s = target.GetComponent<UnitStatus>();
        if (s == null) s = target.AddComponent<UnitStatus>();

        s.frozenUntil = Mathf.Max(s.frozenUntil, Time.time + duration);
        s.ShowIce();
    }

    public static bool IsFrozenObject(Component c)
    {
        if (c == null) return false;
        UnitStatus s = c.GetComponent<UnitStatus>();
        return s != null && s.IsFrozen;
    }

    private void ShowIce()
    {
        if (iceVisual != null) return;

        // Крижана "скоринка": напівпрозорий блакитний ореол і сніжинки.
        Bounds b = new Bounds(transform.position, Vector3.one * 0.6f);
        bool first = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }

        iceVisual = new GameObject("Ice");
        iceVisual.transform.SetParent(transform, true);
        iceVisual.transform.position = b.center;

        VfxLibrary.Burst glow = new VfxLibrary.Burst
        {
            count = 0, rate = 12f, duration = 10f,
            lifetime = new Vector2(0.4f, 0.4f),
            speed = Vector2.zero,
            size = new Vector2(Mathf.Max(b.size.x, b.size.y) * 1.3f, Mathf.Max(b.size.x, b.size.y) * 1.3f),
            startColor = new Color(0.55f, 0.85f, 1f, 0.35f),
            endColor = new Color(0.55f, 0.85f, 1f, 0f),
            worldSpace = false
        };
        ParticleSystem a = VfxLibrary.Emit(b.center, glow, iceVisual.transform);
        var ma = a.main; ma.loop = true; ma.stopAction = ParticleSystemStopAction.None;

        VfxLibrary.Burst flakes = new VfxLibrary.Burst
        {
            count = 0, rate = 16f, duration = 10f,
            lifetime = new Vector2(0.6f, 1f),
            speed = new Vector2(0.1f, 0.3f),
            size = new Vector2(0.04f, 0.08f),
            startColor = new Color(0.9f, 0.97f, 1f),
            endColor = new Color(0.7f, 0.9f, 1f, 0f),
            radius = Mathf.Max(b.extents.x, 0.3f),
            gravity = 0.05f
        };
        ParticleSystem f = VfxLibrary.Emit(b.center, flakes, iceVisual.transform);
        var mf = f.main; mf.loop = true; mf.stopAction = ParticleSystemStopAction.None;
    }

    private void Update()
    {
        if (iceVisual != null && !IsFrozen)
        {
            Destroy(iceVisual);
            iceVisual = null;
        }
    }
}
