using System;
using System.Collections;
using UnityEngine;

// Візуальні ефекти заклинань.
public static class SpellVfx
{
    public const float FireballFallTime = 0.55f;

    // Вогняна куля падає з неба; onImpact викликається в момент вибуху
    // (саме тоді SpellController завдає шкоди).
    public static void Fireball(Vector3 target, float radius, bool casterIsPlayer, Action onImpact)
    {
        VfxLibrary.Runner.StartCoroutine(FireballRoutine(target, radius, casterIsPlayer, onImpact));
    }

    private static IEnumerator FireballRoutine(Vector3 target, float radius, bool casterIsPlayer, Action onImpact)
    {
        float groundY = VfxLibrary.GroundY(target);
        Vector3 impact = new Vector3(target.x, groundY, target.z);

        // Попередження: червоне коло зони ураження, поки куля летить.
        VfxLibrary.GroundDecal(impact, radius, VfxLibrary.RuneCircle,
            new Color(1f, 0.35f, 0.1f, 0.85f), FireballFallTime + 0.25f, 1f, true, 120f);

        GameAudio.Play(GameAudio.Sfx.FireballCast, impact);

        // Метеор.
        Vector3 skyStart = impact + new Vector3(casterIsPlayer ? -2.5f : 2.5f, 7f, casterIsPlayer ? -3f : 3f);

        GameObject meteor = new GameObject("Meteor");
        meteor.transform.position = skyStart;

        VfxLibrary.Emit(skyStart, new VfxLibrary.Burst
        {
            count = 0, rate = 60f, duration = 2f,
            lifetime = new Vector2(0.08f, 0.12f),
            speed = Vector2.zero,
            size = new Vector2(0.9f, 1.1f),
            startColor = new Color(1f, 0.9f, 0.6f),
            endColor = new Color(1f, 0.4f, 0.1f, 0f),
            worldSpace = false
        }, meteor.transform);

        VfxLibrary.Emit(skyStart, new VfxLibrary.Burst
        {
            count = 0, rate = 120f, duration = 2f,
            lifetime = new Vector2(0.25f, 0.5f),
            speed = new Vector2(0.1f, 0.5f),
            size = new Vector2(0.3f, 0.6f),
            startColor = new Color(1f, 0.6f, 0.15f),
            endColor = new Color(0.5f, 0.1f, 0.02f, 0f),
            radius = 0.2f,
            sizeEnd = 0.2f
        }, meteor.transform);

        ParticleSystem smoke = VfxLibrary.Emit(skyStart, new VfxLibrary.Burst
        {
            count = 0, rate = 40f, duration = 2f,
            lifetime = new Vector2(0.6f, 1f),
            speed = new Vector2(0.1f, 0.3f),
            size = new Vector2(0.3f, 0.5f),
            startColor = new Color(0.25f, 0.22f, 0.2f, 0.5f),
            endColor = new Color(0.2f, 0.2f, 0.2f, 0f),
            additive = false,
            texture = VfxLibrary.Smoke,
            sizeEnd = 2f,
            radius = 0.15f
        }, meteor.transform);

        Light light = meteor.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.55f, 0.2f);
        light.range = 4f;
        light.intensity = 4f;
        light.shadows = LightShadows.None;

        float t = 0f;
        while (t < FireballFallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / FireballFallTime);
            meteor.transform.position = Vector3.Lerp(skyStart, impact + Vector3.up * 0.2f, k * k);
            yield return null;
        }

        // Хвости лишаємо догоряти, а сам метеор прибираємо.
        foreach (ParticleSystem ps in meteor.GetComponentsInChildren<ParticleSystem>())
        {
            ps.transform.SetParent(null, true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        UnityEngine.Object.Destroy(meteor);

        onImpact?.Invoke();
        Explosion(impact, radius);
    }

    public static void Explosion(Vector3 impact, float radius)
    {
        VfxLibrary.FlashLight(impact + Vector3.up * 0.8f, new Color(1f, 0.6f, 0.25f), 10f, radius * 4f, 0.5f);

        // Вогняна куля вибуху.
        VfxLibrary.Emit(impact + Vector3.up * 0.3f, new VfxLibrary.Burst
        {
            count = 70,
            lifetime = new Vector2(0.45f, 0.9f),
            speed = new Vector2(1.5f, radius * 2.2f),
            size = new Vector2(0.9f, 1.8f),
            startColor = new Color(1f, 0.85f, 0.45f),
            endColor = new Color(0.9f, 0.2f, 0.03f, 0f),
            radius = 0.3f,
            sizeEnd = 1.6f,
            drag = 4f,
            shape = ParticleSystemShapeType.Hemisphere
        });

        // Яскравий спалах у центрі.
        VfxLibrary.Emit(impact + Vector3.up * 0.6f, new VfxLibrary.Burst
        {
            count = 1,
            lifetime = new Vector2(0.25f, 0.25f),
            speed = Vector2.zero,
            size = new Vector2(radius * 3f, radius * 3f),
            startColor = new Color(1f, 0.9f, 0.6f, 0.9f),
            endColor = new Color(1f, 0.5f, 0.1f, 0f),
            sizeEnd = 1.3f
        });

        // Ударна хвиля по землі.
        VfxLibrary.GroundDecal(impact, radius, VfxLibrary.Ring, new Color(1f, 0.6f, 0.2f, 1f), 0.45f, 1.3f, true);

        // Іскри та жар.
        VfxLibrary.Emit(impact + Vector3.up * 0.2f, new VfxLibrary.Burst
        {
            count = 50,
            lifetime = new Vector2(0.5f, 1.2f),
            speed = new Vector2(3f, 8f),
            size = new Vector2(0.04f, 0.1f),
            startColor = new Color(1f, 0.85f, 0.4f),
            endColor = new Color(1f, 0.3f, 0f, 0f),
            gravity = 1.2f,
            stretch = true,
            radius = 0.3f,
            shape = ParticleSystemShapeType.Hemisphere
        });

        // Чорний дим.
        VfxLibrary.Emit(impact + Vector3.up * 0.4f, new VfxLibrary.Burst
        {
            count = 26,
            lifetime = new Vector2(1.4f, 2.4f),
            speed = new Vector2(0.5f, 1.6f),
            size = new Vector2(0.9f, 1.6f),
            startColor = new Color(0.15f, 0.13f, 0.12f, 0.8f),
            endColor = new Color(0.3f, 0.3f, 0.3f, 0f),
            additive = false,
            texture = VfxLibrary.Smoke,
            radius = radius * 0.4f,
            sizeEnd = 2.2f,
            gravity = -0.1f,
            drag = 1.5f,
            shape = ParticleSystemShapeType.Hemisphere
        });

        // Вогники, що догоряють на землі.
        VfxLibrary.Emit(impact + Vector3.up * 0.05f, new VfxLibrary.Burst
        {
            count = 0, rate = 30f, duration = 1.5f,
            lifetime = new Vector2(0.3f, 0.6f),
            speed = new Vector2(0.2f, 0.6f),
            size = new Vector2(0.15f, 0.3f),
            startColor = new Color(1f, 0.6f, 0.15f),
            endColor = new Color(0.8f, 0.15f, 0f, 0f),
            radius = radius * 0.7f,
            shape = ParticleSystemShapeType.Circle,
            gravity = -0.4f,
            sizeEnd = 0.2f
        });

        // Випалена земля.
        VfxLibrary.GroundDecal(impact, radius * 0.85f, VfxLibrary.Scorch, Color.white, 6f);

        CameraShake.Shake(0.25f, 0.4f);
        GameAudio.Play(GameAudio.Sfx.Fireball, impact);
    }

    // Крижана буря: блакитне коло, сніжний вихор, крижані уламки, холодне світло.
    public static void Frost(Vector3 center, float radius)
    {
        float groundY = VfxLibrary.GroundY(center);
        Vector3 ground = new Vector3(center.x, groundY, center.z);
        Color ice = new Color(0.55f, 0.88f, 1f);

        VfxLibrary.GroundDecal(ground, radius, VfxLibrary.RuneCircle, new Color(ice.r, ice.g, ice.b, 0.95f), 1.8f, 1f, true, -90f);
        VfxLibrary.GroundDecal(ground, radius, VfxLibrary.Ring, new Color(0.85f, 0.97f, 1f, 1f), 0.5f, 1.3f, true);
        VfxLibrary.FlashLight(ground + Vector3.up, ice, 6f, radius * 3f, 0.8f);

        // Сніжний вихор.
        VfxLibrary.Emit(ground + Vector3.up * 0.8f, new VfxLibrary.Burst
        {
            count = 60, rate = 40f, duration = 0.8f,
            lifetime = new Vector2(0.8f, 1.4f),
            speed = new Vector2(0.3f, 1.2f),
            size = new Vector2(0.05f, 0.12f),
            startColor = new Color(0.95f, 0.99f, 1f),
            endColor = new Color(0.6f, 0.85f, 1f, 0f),
            radius = radius * 0.9f,
            shape = ParticleSystemShapeType.Circle,
            gravity = 0.25f,
            noise = 1.2f
        });

        // Крижаний туман.
        VfxLibrary.Emit(ground + Vector3.up * 0.2f, new VfxLibrary.Burst
        {
            count = 16, lifetime = new Vector2(1.2f, 1.8f), speed = new Vector2(0.2f, 0.6f),
            size = new Vector2(0.7f, 1.2f),
            startColor = new Color(0.8f, 0.93f, 1f, 0.5f), endColor = new Color(0.8f, 0.93f, 1f, 0f),
            additive = false, texture = VfxLibrary.Smoke, radius = radius * 0.6f,
            shape = ParticleSystemShapeType.Circle, sizeEnd = 1.8f
        });

        // Крижані уламки, що вилітають з землі.
        VfxLibrary.Emit(ground + Vector3.up * 0.1f, new VfxLibrary.Burst
        {
            count = 30, lifetime = new Vector2(0.4f, 0.8f), speed = new Vector2(2f, 4f),
            size = new Vector2(0.05f, 0.1f),
            startColor = new Color(0.8f, 0.95f, 1f), endColor = new Color(0.5f, 0.8f, 1f, 0f),
            gravity = 1.2f, stretch = true, radius = radius * 0.5f,
            shape = ParticleSystemShapeType.Hemisphere
        });

        CameraShake.Shake(0.12f, 0.3f);
        GameAudio.Play(GameAudio.Sfx.Frost, ground);
    }

    // Магічне коло лікування з частинками, що здіймаються вгору.
    public static void Healing(Vector3 center, float radius)
    {
        float groundY = VfxLibrary.GroundY(center);
        Vector3 ground = new Vector3(center.x, groundY, center.z);

        VfxLibrary.GroundDecal(ground, radius, VfxLibrary.RuneCircle,
            new Color(0.45f, 1f, 0.4f, 0.95f), 1.6f, 1f, true, 60f);
        VfxLibrary.GroundDecal(ground, radius, VfxLibrary.Ring,
            new Color(1f, 0.9f, 0.4f, 0.9f), 0.7f, 1.25f, true);

        VfxLibrary.FlashLight(ground + Vector3.up * 0.6f, new Color(0.5f, 1f, 0.5f), 5f, radius * 3f, 1f);

        // Зелені та золоті іскри.
        VfxLibrary.Emit(ground + Vector3.up * 0.05f, new VfxLibrary.Burst
        {
            count = 30, rate = 40f, duration = 1f,
            lifetime = new Vector2(0.8f, 1.4f),
            speed = new Vector2(0.1f, 0.4f),
            size = new Vector2(0.06f, 0.16f),
            startColor = new Color(0.5f, 1f, 0.45f),
            endColor = new Color(1f, 0.9f, 0.3f, 0f),
            radius = radius * 0.9f,
            shape = ParticleSystemShapeType.Circle,
            gravity = -0.8f,
            noise = 0.3f
        });

        // Світлий стовп.
        VfxLibrary.Emit(ground + Vector3.up * 0.6f, new VfxLibrary.Burst
        {
            count = 1,
            lifetime = new Vector2(0.6f, 0.6f),
            speed = Vector2.zero,
            size = new Vector2(radius * 2.2f, radius * 2.2f),
            startColor = new Color(0.6f, 1f, 0.5f, 0.35f),
            endColor = new Color(0.6f, 1f, 0.5f, 0f),
            sizeEnd = 1.2f
        });

        GameAudio.Play(GameAudio.Sfx.Healing, ground);
    }
}

// Індикатор цілі під курсором (зона заклинання або точка появи юніта).
public class TargetIndicator
{
    private GameObject go;
    private Material material;
    private float radius = 1f;

    public void Show(Vector3 position, float r, Color color, Texture2D texture)
    {
        if (go == null)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "TargetIndicator";
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());

            MeshFilter mf = go.GetComponent<MeshFilter>();
            Mesh mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
            Color[] colors = new Color[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.colors = colors;
            mf.sharedMesh = mesh;

            material = VfxLibrary.CreateMaterial(true, texture);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = 2;
        }

        go.SetActive(true);
        radius = r;

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.03f;
        go.transform.position = new Vector3(position.x, VfxLibrary.GroundY(position) + 0.05f, position.z);
        go.transform.rotation = Quaternion.Euler(90f, Time.unscaledTime * 40f, 0f);
        go.transform.localScale = Vector3.one * radius * 2f * pulse;

        VfxLibrary.SetColor(material, color);
    }

    public void Hide()
    {
        if (go != null)
            go.SetActive(false);
    }
}
