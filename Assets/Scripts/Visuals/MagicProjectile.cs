using UnityEngine;

// Магічний снаряд башт і фортець: летить по дузі до цілі
// та завдає шкоди в момент влучання.
public class MagicProjectile : MonoBehaviour
{
    private Transform target;
    private Vector3 lastTargetPos;
    private Vector3 start;
    private int damage;
    private float speed = 9f;
    private float travel;
    private float distance;
    private Color color;
    private ParticleSystem trail;

    public static void Launch(Vector3 from, Transform target, int damage, bool isPlayer)
    {
        GameObject go = new GameObject("MagicProjectile");
        go.transform.position = from;

        MagicProjectile p = go.AddComponent<MagicProjectile>();
        p.target = target;
        p.damage = damage;
        p.start = from;
        p.lastTargetPos = target.position;
        p.distance = Mathf.Max(0.5f, Vector3.Distance(from, target.position));
        p.color = isPlayer ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.45f, 0.3f);
        p.Build();

        VfxLibrary.Emit(from, new VfxLibrary.Burst
        {
            count = 1,
            lifetime = new Vector2(0.15f, 0.15f),
            speed = Vector2.zero,
            size = new Vector2(0.9f, 0.9f),
            startColor = new Color(p.color.r, p.color.g, p.color.b, 0.8f),
            endColor = new Color(p.color.r, p.color.g, p.color.b, 0f),
            sizeEnd = 0.2f
        });

        GameAudio.Play(GameAudio.Sfx.TowerShot, from);
    }

    private void Build()
    {
        // Ядро снаряда.
        VfxLibrary.Emit(transform.position, new VfxLibrary.Burst
        {
            count = 0,
            rate = 40f,
            duration = 5f,
            lifetime = new Vector2(0.08f, 0.12f),
            speed = Vector2.zero,
            size = new Vector2(0.45f, 0.5f),
            startColor = Color.Lerp(color, Color.white, 0.5f),
            endColor = new Color(color.r, color.g, color.b, 0f),
            worldSpace = false
        }, transform);

        // Хвіст.
        trail = VfxLibrary.Emit(transform.position, new VfxLibrary.Burst
        {
            count = 0,
            rate = 70f,
            duration = 5f,
            lifetime = new Vector2(0.2f, 0.35f),
            speed = new Vector2(0f, 0.2f),
            size = new Vector2(0.12f, 0.22f),
            startColor = color,
            endColor = new Color(color.r * 0.5f, color.g * 0.5f, color.b, 0f),
            radius = 0.05f
        }, transform);

        Light l = gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = 2f;
        l.intensity = 2f;
        l.shadows = LightShadows.None;
    }

    private void Update()
    {
        if (target != null)
            lastTargetPos = target.position;

        travel += speed * Time.deltaTime;
        float k = Mathf.Clamp01(travel / distance);

        Vector3 aim = lastTargetPos + Vector3.up * 0.4f;
        Vector3 pos = Vector3.Lerp(start, aim, k);
        pos.y += Mathf.Sin(k * Mathf.PI) * Mathf.Min(1.2f, distance * 0.25f);
        transform.position = pos;

        if (k >= 1f)
            Hit();
    }

    private void Hit()
    {
        if (target != null)
        {
            UnitHealth unit = target.GetComponent<UnitHealth>();
            if (unit != null)
                unit.TakeDamage(damage);
            else
            {
                BuildingHealth building = target.GetComponent<BuildingHealth>();
                if (building != null) building.TakeDamage(damage);
            }
        }

        VfxLibrary.HitSpark(transform.position, true);
        GameAudio.Play(GameAudio.Sfx.MagicHit, transform.position);

        // Хвіст лишаємо догоряти.
        if (trail != null)
        {
            trail.transform.SetParent(null, true);
            trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        Destroy(gameObject);
    }
}
