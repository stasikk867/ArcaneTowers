using System;
using System.Collections;
using UnityEngine;

// Бібліотека процедурних візуальних ефектів.
// Усі ефекти створюються з коду через ParticleSystem, тому не потребують
// ручного налаштування префабів в Inspector і працюють одразу.
public static class VfxLibrary
{
    // ---------------------------------------------------
    // Опис одного вибуху частинок
    // ---------------------------------------------------
    public class Burst
    {
        public int count = 20;
        public float rate = 0f;              // частинок за секунду (для тривалих ефектів)
        public float duration = 0.2f;        // скільки триває емісія
        public Vector2 lifetime = new Vector2(0.4f, 0.8f);
        public Vector2 speed = new Vector2(1f, 3f);
        public Vector2 size = new Vector2(0.1f, 0.25f);
        public Color startColor = Color.white;
        public Color endColor = new Color(1f, 1f, 1f, 0f);
        public float gravity = 0f;
        public float radius = 0.1f;
        public ParticleSystemShapeType shape = ParticleSystemShapeType.Sphere;
        public bool additive = true;
        public bool stretch = false;         // витягнуті іскри
        public float sizeEnd = 0f;           // множник розміру в кінці життя
        public float drag = 0f;
        public float noise = 0f;
        public Texture2D texture;            // null = м'яке коло
        public Vector3 rotation = Vector3.zero;
        public bool worldSpace = true;
        public bool unscaledTime = false;   // працює навіть коли гра на паузі (екран результату)
    }

    private static Material additiveMat;
    private static Material alphaMat;
    private static Texture2D softCircle;
    private static Texture2D ringTex;
    private static Texture2D runeCircleTex;
    private static Texture2D scorchTex;
    private static Texture2D smokeTex;

    // ===================================================
    // ТЕКСТУРИ (генеруються один раз)
    // ===================================================

    public static Texture2D SoftCircle
    {
        get
        {
            if (softCircle == null)
                softCircle = MakeRadial(64, (r) => Mathf.Pow(Mathf.Clamp01(1f - r), 2f));
            return softCircle;
        }
    }

    private static Sprite softCircleSprite;

    public static Sprite SoftCircleSprite
    {
        get
        {
            if (softCircleSprite == null)
                softCircleSprite = Sprite.Create(SoftCircle, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            return softCircleSprite;
        }
    }

    public static Texture2D Smoke
    {
        get
        {
            if (smokeTex == null)
            {
                smokeTex = MakeRadial(64, (r) => Mathf.Clamp01(1f - r));
                // Додаємо "клаптики" шуму, щоб дим не був ідеальним колом.
                Color[] px = smokeTex.GetPixels();
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.12f, y * 0.12f);
                        int i = y * 64 + x;
                        px[i].a *= Mathf.Lerp(0.4f, 1f, n);
                    }
                smokeTex.SetPixels(px);
                smokeTex.Apply();
            }
            return smokeTex;
        }
    }

    public static Texture2D Ring
    {
        get
        {
            if (ringTex == null)
                ringTex = MakeRadial(128, (r) =>
                {
                    float d = Mathf.Abs(r - 0.9f);
                    return Mathf.Clamp01(1f - d / 0.08f) + Mathf.Clamp01(0.9f - r) * 0.18f;
                });
            return ringTex;
        }
    }

    // Магічне коло з "рунами" для Healing і зони ураження.
    public static Texture2D RuneCircle
    {
        get
        {
            if (runeCircleTex == null)
            {
                const int s = 256;
                runeCircleTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                runeCircleTex.wrapMode = TextureWrapMode.Clamp;
                Color[] px = new Color[s * s];

                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f) / s * 2f - 1f;
                        float dy = (y + 0.5f) / s * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Atan2(dy, dx);

                        float v = 0f;
                        v += Line(r, 0.95f, 0.025f);
                        v += Line(r, 0.86f, 0.015f);
                        v += Line(r, 0.55f, 0.015f);

                        // "Руни" між двома зовнішніми колами.
                        if (r > 0.87f && r < 0.94f)
                        {
                            float seg = Mathf.Repeat(a * 24f / (2f * Mathf.PI), 1f);
                            if (seg > 0.2f && seg < 0.55f) v += 0.8f;
                        }

                        // Зірка всередині.
                        for (int k = 0; k < 6; k++)
                        {
                            float ang = k * Mathf.PI / 3f;
                            Vector2 p1 = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.86f;
                            Vector2 p2 = new Vector2(Mathf.Cos(ang + Mathf.PI * 2f / 3f), Mathf.Sin(ang + Mathf.PI * 2f / 3f)) * 0.86f;
                            v += Line(DistToSegment(new Vector2(dx, dy), p1, p2), 0f, 0.012f) * 0.8f;
                        }

                        v += Mathf.Clamp01(0.95f - r) * 0.12f;
                        px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(v) * (r < 1f ? 1f : 0f));
                    }

                runeCircleTex.SetPixels(px);
                runeCircleTex.Apply();
            }
            return runeCircleTex;
        }
    }

    public static Texture2D Scorch
    {
        get
        {
            if (scorchTex == null)
            {
                const int s = 128;
                scorchTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                scorchTex.wrapMode = TextureWrapMode.Clamp;
                Color[] px = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x + 0.5f) / s * 2f - 1f;
                        float dy = (y + 0.5f) / s * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float n = Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f + 7f);
                        float a = Mathf.Clamp01((1f - r) * 1.6f - (1f - n) * 0.6f);
                        px[y * s + x] = new Color(0.08f, 0.05f, 0.03f, a * 0.85f);
                    }
                scorchTex.SetPixels(px);
                scorchTex.Apply();
            }
            return scorchTex;
        }
    }

    private static float Line(float value, float center, float width)
    {
        return Mathf.Clamp01(1f - Mathf.Abs(value - center) / width);
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    private static Texture2D MakeRadial(int size, Func<float, float> alpha)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * size + x] = new Color(1f, 1f, 1f, r >= 1f ? 0f : alpha(r));
            }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ===================================================
    // МАТЕРІАЛИ
    // ===================================================

    public static Material GetMaterial(bool additive, Texture2D texture)
    {
        Material baseMat = additive ? AdditiveMaterial : AlphaMaterial;

        if (texture == null || texture == SoftCircle)
            return baseMat;

        Material m = new Material(baseMat);
        SetTexture(m, texture);
        return m;
    }

    private static Material AdditiveMaterial
    {
        get
        {
            if (additiveMat == null)
                additiveMat = CreateMaterial(true, SoftCircle);
            return additiveMat;
        }
    }

    private static Material AlphaMaterial
    {
        get
        {
            if (alphaMat == null)
                alphaMat = CreateMaterial(false, SoftCircle);
            return alphaMat;
        }
    }

    public static Material CreateMaterial(bool additive, Texture2D texture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        Material m;

        if (shader != null)
        {
            m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive
                ? (float)UnityEngine.Rendering.BlendMode.One
                : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            // Запасний варіант, якщо URP-шейдер недоступний.
            m = new Material(Shader.Find("Sprites/Default"));
        }

        SetTexture(m, texture);
        return m;
    }

    private static void SetTexture(Material m, Texture2D texture)
    {
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", texture);
    }

    // ===================================================
    // ПОБУДОВА СИСТЕМИ ЧАСТИНОК
    // ===================================================

    public static ParticleSystem Emit(Vector3 position, Burst b, Transform parent = null)
    {
        GameObject go = new GameObject("VFX");
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(b.rotation);

        if (parent != null)
            go.transform.SetParent(parent, true);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = Mathf.Max(0.05f, b.duration);
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(b.lifetime.x, b.lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(b.speed.x, b.speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(b.size.x, b.size.y);
        main.startColor = b.startColor;
        main.gravityModifier = b.gravity;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = b.worldSpace
            ? ParticleSystemSimulationSpace.World
            : ParticleSystemSimulationSpace.Local;
        main.maxParticles = Mathf.Max(b.count, 10) + Mathf.CeilToInt(b.rate * b.duration) + 10;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.useUnscaledTime = b.unscaledTime;

        var emission = ps.emission;
        emission.rateOverTime = b.rate;
        emission.SetBursts(b.count > 0
            ? new[] { new ParticleSystem.Burst(0f, (short)b.count) }
            : new ParticleSystem.Burst[0]);

        var shape = ps.shape;
        shape.shapeType = b.shape;
        shape.radius = Mathf.Max(0.01f, b.radius);
        if (b.shape == ParticleSystemShapeType.Circle)
            shape.rotation = new Vector3(90f, 0f, 0f) - b.rotation;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(b.startColor, 0f), new GradientColorKey(b.endColor, 1f) },
            new[]
            {
                new GradientAlphaKey(b.startColor.a, 0f),
                new GradientAlphaKey(b.startColor.a, 0.6f),
                new GradientAlphaKey(b.endColor.a, 1f)
            });
        col.color = g;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, b.sizeEnd));

        if (b.drag > 0f)
        {
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = b.drag;
        }

        if (b.noise > 0f)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = b.noise;
            noise.frequency = 1.5f;
        }

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.material = GetMaterial(b.additive, b.texture);

        if (b.stretch)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.08f;
            renderer.lengthScale = 1.5f;
        }

        ps.Play();
        return ps;
    }

    // ===================================================
    // КОРОТКІ ЕФЕКТИ
    // ===================================================

    // Іскри від влучання меча або стріли.
    public static void HitSpark(Vector3 position, bool magic)
    {
        Color c = magic ? new Color(0.6f, 0.8f, 1f) : new Color(1f, 0.85f, 0.45f);

        Emit(position, new Burst
        {
            count = 10,
            lifetime = new Vector2(0.15f, 0.35f),
            speed = new Vector2(2f, 4.5f),
            size = new Vector2(0.03f, 0.07f),
            startColor = c,
            endColor = new Color(c.r, c.g * 0.5f, 0f, 0f),
            gravity = 0.6f,
            stretch = true,
            radius = 0.05f
        });

        Emit(position, new Burst
        {
            count = 1,
            lifetime = new Vector2(0.12f, 0.12f),
            speed = Vector2.zero,
            size = new Vector2(0.5f, 0.5f),
            startColor = new Color(c.r, c.g, c.b, 0.8f),
            endColor = new Color(c.r, c.g, c.b, 0f),
            sizeEnd = 1.4f
        });
    }

    private static Texture2D slashTex;

    // Дуга удару мечем: півмісяць, що швидко "розкривається" і зникає.
    public static void Slash(Vector3 position, Vector3 direction, bool enemy)
    {
        if (slashTex == null)
            slashTex = MakeRadial(128, r =>
            {
                float d = Mathf.Abs(r - 0.78f);
                return Mathf.Clamp01(1f - d / 0.12f);
            });

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Slash";
        UnityEngine.Object.Destroy(go.GetComponent<Collider>());

        MeshFilter mf = go.GetComponent<MeshFilter>();
        Mesh mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
        // Лише передня половина кола (дуга), з прозорістю до країв.
        Color[] colors = new Color[mesh.vertexCount];
        Vector3[] v = mesh.vertices;
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1f, 1f, 1f, v[i].y > 0f ? 1f : 0f);
        mesh.colors = colors;
        mf.sharedMesh = mesh;

        Material m = CreateMaterial(true, slashTex);
        Color c = enemy ? new Color(1f, 0.7f, 0.6f) : new Color(0.8f, 0.92f, 1f);
        SetColor(m, c);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Quaternion look = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction.normalized) : Quaternion.identity;
        go.transform.position = position;
        go.transform.rotation = look * Quaternion.Euler(90f, 0f, UnityEngine.Random.Range(-25f, 25f));

        Runner.StartCoroutine(AnimateSlash(go, m, c));
    }

    private static IEnumerator AnimateSlash(GameObject go, Material m, Color c)
    {
        float t = 0f;
        while (t < 0.22f && go != null)
        {
            t += Time.deltaTime;
            float k = t / 0.22f;
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.9f, Mathf.Sqrt(k));
            SetColor(m, new Color(c.r, c.g, c.b, 1f - k));
            yield return null;
        }
        if (go != null) UnityEngine.Object.Destroy(go);
    }

    // Магічний спалах при появі юніта.
    public static void SpawnBurst(Vector3 position, bool isPlayer)
    {
        Color c = TeamColor(isPlayer);
        Vector3 ground = new Vector3(position.x, GroundY(position), position.z);

        GroundDecal(ground, 0.9f, Ring, new Color(c.r, c.g, c.b, 0.9f), 0.6f, 1.8f, true);

        Emit(ground + Vector3.up * 0.05f, new Burst
        {
            count = 24,
            lifetime = new Vector2(0.4f, 0.8f),
            speed = new Vector2(0.3f, 1.2f),
            size = new Vector2(0.05f, 0.14f),
            startColor = Color.Lerp(c, Color.white, 0.4f),
            endColor = new Color(c.r, c.g, c.b, 0f),
            shape = ParticleSystemShapeType.Circle,
            radius = 0.45f,
            gravity = -0.6f
        });

        Emit(ground + Vector3.up * 0.4f, new Burst
        {
            count = 1,
            lifetime = new Vector2(0.25f, 0.25f),
            speed = Vector2.zero,
            size = new Vector2(1.6f, 1.6f),
            startColor = new Color(c.r, c.g, c.b, 0.6f),
            endColor = new Color(c.r, c.g, c.b, 0f),
            sizeEnd = 0.2f
        });
    }

    // Клуб диму та "душа", що відлітає, коли юніт гине.
    public static void DeathPuff(Vector3 position, bool isPlayer)
    {
        Color c = TeamColor(isPlayer);

        Emit(position, new Burst
        {
            count = 12,
            lifetime = new Vector2(0.6f, 1.1f),
            speed = new Vector2(0.3f, 0.9f),
            size = new Vector2(0.3f, 0.6f),
            startColor = new Color(0.75f, 0.72f, 0.68f, 0.55f),
            endColor = new Color(0.5f, 0.5f, 0.5f, 0f),
            additive = false,
            texture = Smoke,
            sizeEnd = 1.8f,
            radius = 0.25f,
            drag = 2f
        });

        Emit(position + Vector3.up * 0.3f, new Burst
        {
            count = 8,
            lifetime = new Vector2(0.8f, 1.2f),
            speed = new Vector2(0.4f, 1f),
            size = new Vector2(0.06f, 0.12f),
            startColor = Color.Lerp(c, Color.white, 0.5f),
            endColor = new Color(c.r, c.g, c.b, 0f),
            gravity = -0.5f,
            radius = 0.2f
        });
    }

    // Зелені "плюсики" при лікуванні юніта.
    public static void HealSparkles(Transform unit)
    {
        if (unit == null) return;

        Emit(unit.position, new Burst
        {
            count = 14,
            lifetime = new Vector2(0.6f, 1.1f),
            speed = new Vector2(0.2f, 0.6f),
            size = new Vector2(0.06f, 0.14f),
            startColor = new Color(0.55f, 1f, 0.45f),
            endColor = new Color(1f, 0.9f, 0.3f, 0f),
            gravity = -0.9f,
            radius = 0.3f,
            shape = ParticleSystemShapeType.Circle
        }, unit);
    }

    // ===================================================
    // ДЕКАЛІ НА ЗЕМЛІ (кола, сліди вибухів)
    // ===================================================

    public static GameObject GroundDecal(Vector3 position, float radius, Texture2D texture,
        Color color, float lifetime, float growTo = 1f, bool additive = false, float spin = 0f)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Decal";
        UnityEngine.Object.Destroy(go.GetComponent<Collider>());

        go.transform.position = position + Vector3.up * 0.07f;
        go.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
        go.transform.localScale = Vector3.one * radius * 2f;

        // Частинковий шейдер множить колір на колір вершин,
        // тому задаємо вершинам білий колір явно.
        MeshFilter mf = go.GetComponent<MeshFilter>();
        Mesh mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
        Color[] colors = new Color[mesh.vertexCount];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        mesh.colors = colors;
        mf.sharedMesh = mesh;

        Material m = CreateMaterial(additive, texture);
        SetColor(m, color);

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Runner.StartCoroutine(AnimateDecal(go, m, color, radius, lifetime, growTo, spin));
        return go;
    }

    private static IEnumerator AnimateDecal(GameObject go, Material m, Color color,
        float radius, float lifetime, float growTo, float spin)
    {
        float t = 0f;
        float start = growTo > 1f ? 0.3f : 1f;

        while (t < lifetime && go != null)
        {
            t += Time.deltaTime;
            float k = t / lifetime;

            float scale = Mathf.Lerp(start, Mathf.Max(1f, growTo), 1f - Mathf.Pow(1f - Mathf.Clamp01(k * 2.5f), 3f));
            go.transform.localScale = Vector3.one * radius * 2f * scale;

            if (spin != 0f)
                go.transform.Rotate(0f, 0f, spin * Time.deltaTime, Space.Self);

            float fadeIn = Mathf.Clamp01(t / 0.15f);
            float fadeOut = Mathf.Clamp01((lifetime - t) / (lifetime * 0.4f));
            SetColor(m, new Color(color.r, color.g, color.b, color.a * fadeIn * fadeOut));

            yield return null;
        }

        if (go != null)
            UnityEngine.Object.Destroy(go);
    }

    public static void SetColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    // ===================================================
    // СВІТЛО
    // ===================================================

    public static void FlashLight(Vector3 position, Color color, float intensity, float range, float duration)
    {
        GameObject go = new GameObject("FlashLight");
        go.transform.position = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;

        Runner.StartCoroutine(FadeLight(light, intensity, duration));
    }

    private static IEnumerator FadeLight(Light light, float intensity, float duration)
    {
        float t = 0f;
        while (t < duration && light != null)
        {
            t += Time.deltaTime;
            light.intensity = Mathf.Lerp(intensity, 0f, t / duration);
            yield return null;
        }

        if (light != null)
            UnityEngine.Object.Destroy(light.gameObject);
    }

    // ===================================================
    // ДОПОМІЖНЕ
    // ===================================================

    public static Color TeamColor(bool isPlayer)
    {
        return isPlayer ? new Color(0.25f, 0.6f, 1f) : new Color(1f, 0.3f, 0.25f);
    }

    public static float GroundY(Vector3 position)
    {
        if (Physics.Raycast(position + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f,
            ~0, QueryTriggerInteraction.Ignore))
        {
            // Не "падаємо" на юнітів і будівлі — шукаємо землю.
            if (hit.collider.GetComponentInParent<UnitTeam>() == null &&
                hit.collider.GetComponentInParent<BuildingTeam>() == null)
                return hit.point.y;
        }

        return 0.1f;
    }

    private static VfxRunner runner;

    // Domain Reload вимкнено — скидаємо статичні посилання на кожному запуску.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        additiveMat = null; alphaMat = null;
        softCircle = null; ringTex = null; runeCircleTex = null; scorchTex = null; smokeTex = null;
        runner = null;
        softCircleSprite = null;
        slashTex = null;
    }

    public static VfxRunner Runner
    {
        get
        {
            if (runner == null)
            {
                GameObject go = new GameObject("VfxRunner");
                runner = go.AddComponent<VfxRunner>();
            }
            return runner;
        }
    }
}

// Невидимий об'єкт, що запускає корутини ефектів.
public class VfxRunner : MonoBehaviour
{
}
