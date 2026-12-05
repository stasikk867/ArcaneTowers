using UnityEngine;

// Шкода по області (для Мага, Вогняного духа).
public static class SplashDamage
{
    public static int Apply(Vector3 center, float radius, int damage, bool attackerIsPlayer,
        bool ground, bool air, bool buildings)
    {
        int hits = 0;

        foreach (UnitTeam unit in Object.FindObjectsByType<UnitTeam>())
        {
            if (unit == null || unit.isPlayerUnit == attackerIsPlayer) continue;
            if (unit.isFlying && !air) continue;
            if (!unit.isFlying && !ground) continue;
            if (Flat(unit.transform.position, center) > radius) continue;

            UnitHealth h = unit.GetComponent<UnitHealth>();
            if (h == null || h.IsDestroyed) continue;
            h.TakeDamage(damage);
            hits++;
        }

        if (buildings)
        {
            foreach (BuildingHealth b in Object.FindObjectsByType<BuildingHealth>())
            {
                if (b == null || b.IsDestroyed) continue;
                BuildingTeam t = b.GetComponent<BuildingTeam>();
                if (t == null || t.isPlayerBuilding == attackerIsPlayer) continue;

                // Для будівель рахуємо відстань до краю колайдера.
                Collider c = b.GetComponentInChildren<Collider>();
                Vector3 p = c != null ? c.ClosestPoint(center) : b.transform.position;
                if (Flat(p, center) > radius) continue;

                b.TakeDamage(damage);
                hits++;
            }
        }

        return hits;
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}

// Магічна куля Мага: летить до цілі й вибухає фіолетовою хвилею.
public class ArcaneOrb : MonoBehaviour
{
    private Transform target;
    private Vector3 lastPos;
    private Vector3 start;
    private float travel, distance;
    private int damage;
    private float radius;
    private bool isPlayer, ground, air, buildings;

    private static readonly Color OrbColor = new Color(0.75f, 0.45f, 1f);

    public static void Launch(Vector3 from, Transform target, int damage, float radius,
        bool isPlayer, bool ground, bool air, bool buildings)
    {
        GameObject go = new GameObject("ArcaneOrb");
        go.transform.position = from;
        ArcaneOrb o = go.AddComponent<ArcaneOrb>();
        o.target = target;
        o.lastPos = target.position;
        o.start = from;
        o.distance = Mathf.Max(0.5f, Vector3.Distance(from, target.position));
        o.damage = damage;
        o.radius = radius;
        o.isPlayer = isPlayer;
        o.ground = ground; o.air = air; o.buildings = buildings;

        VfxLibrary.Emit(from, new VfxLibrary.Burst
        {
            count = 0, rate = 50f, duration = 5f,
            lifetime = new Vector2(0.08f, 0.12f), speed = Vector2.zero,
            size = new Vector2(0.4f, 0.45f),
            startColor = new Color(0.95f, 0.8f, 1f), endColor = new Color(OrbColor.r, OrbColor.g, OrbColor.b, 0f),
            worldSpace = false
        }, go.transform);

        VfxLibrary.Emit(from, new VfxLibrary.Burst
        {
            count = 0, rate = 60f, duration = 5f,
            lifetime = new Vector2(0.25f, 0.4f), speed = new Vector2(0f, 0.3f),
            size = new Vector2(0.08f, 0.16f),
            startColor = OrbColor, endColor = new Color(0.3f, 0.1f, 0.6f, 0f),
            radius = 0.06f, noise = 0.5f
        }, go.transform);

        Light l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = OrbColor; l.range = 2f; l.intensity = 2.5f;

        GameAudio.Play(GameAudio.Sfx.TowerShot, from, 0.8f);
    }

    private void Update()
    {
        if (target != null) lastPos = target.position;

        travel += 6f * Time.deltaTime;
        float k = Mathf.Clamp01(travel / distance);
        Vector3 pos = Vector3.Lerp(start, lastPos + Vector3.up * 0.3f, k);
        pos.y += Mathf.Sin(k * Mathf.PI) * 0.6f;
        transform.position = pos;

        if (k >= 1f) Hit();
    }

    private void Hit()
    {
        Vector3 p = transform.position;
        SplashDamage.Apply(p, radius, damage, isPlayer, ground, air, buildings);

        Vector3 ground0 = new Vector3(p.x, VfxLibrary.GroundY(p), p.z);
        VfxLibrary.GroundDecal(ground0, radius, VfxLibrary.Ring, new Color(OrbColor.r, OrbColor.g, OrbColor.b, 1f), 0.45f, 1.3f, true);
        VfxLibrary.Emit(p, new VfxLibrary.Burst
        {
            count = 24, lifetime = new Vector2(0.3f, 0.6f), speed = new Vector2(1f, 3f),
            size = new Vector2(0.06f, 0.14f), startColor = new Color(0.9f, 0.7f, 1f),
            endColor = new Color(0.5f, 0.2f, 1f, 0f), radius = 0.1f, stretch = true
        });
        VfxLibrary.FlashLight(p, OrbColor, 4f, radius * 3f, 0.3f);
        GameAudio.Play(GameAudio.Sfx.MagicHit, p);

        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.transform.SetParent(null, true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        Destroy(gameObject);
    }
}
