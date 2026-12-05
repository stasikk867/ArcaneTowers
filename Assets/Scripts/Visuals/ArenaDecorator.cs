using System.Collections.Generic;
using UnityEngine;

// Оформлення навколо арени: небо, текстура трави, гори на горизонті,
// дерева, кущі й каміння, туман. Розставляється з коду при старті сцени
// (з фіксованим seed — щоразу однаково), тож сцену не треба редагувати вручну.
// Ресурси лежать у Assets/Resources/Env (скопійовані з пакетів Holotna і Game Buffs).
public class ArenaDecorator : MonoBehaviour
{
    public int seed = 1234;

    private Bounds arena;
    private System.Random rng;
    private Transform container;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<UnitPlacementController>() == null)
            return;

        new GameObject("ArenaDecorator").AddComponent<ArenaDecorator>();
    }

    private void Start()
    {
        UnitPlacementController placement = FindAnyObjectByType<UnitPlacementController>();
        if (placement == null || placement.battlefieldCollider == null)
            return;

        arena = placement.battlefieldCollider.bounds;
        rng = new System.Random(seed);
        container = new GameObject("Environment").transform;

        SetupSkyAndFog();
        SetupGround();
        PlaceMountains();
        PlaceVegetation();
        SetupLight();
    }

    // ---------------------------------------------------

    private void SetupSkyAndFog()
    {
        Material sky = Resources.Load<Material>("Env/Skybox");
        if (sky != null)
        {
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();

            Camera cam = Camera.main;
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.62f, 0.74f, 0.82f);
        RenderSettings.fogStartDistance = 22f;
        RenderSettings.fogEndDistance = 75f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.5f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.22f);

        // Параметри для шейдера рослинності (ArcaneTowers/SimpleFoliage).
        Shader.SetGlobalVector("_ATAmbient", RenderSettings.ambientSkyColor);
        Shader.SetGlobalVector("_ATFogColor", RenderSettings.fogColor);
        Shader.SetGlobalFloat("_ATFogStart", RenderSettings.fogStartDistance);
        Shader.SetGlobalFloat("_ATFogEnd", RenderSettings.fogEndDistance);
        Shader.SetGlobalVector("_ATLightDir", new Vector4(0.4f, 0.8f, -0.4f, 0f));
    }

    private void SetupGround()
    {
        Material grass = Resources.Load<Material>("Env/GroundGrass");
        if (grass == null) return;

        // Велика площина "Arena" під полем бою — замінюємо суцільний
        // зелений колір на текстуру трави.
        GameObject ground = GameObject.Find("Arena");
        if (ground == null) return;

        Renderer r = ground.GetComponent<Renderer>();
        if (r == null) return;

        Material m = new Material(grass);
        Vector3 size = r.bounds.size;
        Vector2 tiling = new Vector2(Mathf.Max(1f, size.x / 4f), Mathf.Max(1f, size.z / 4f));
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling);
        if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.85f, 0.95f, 0.8f));
        r.sharedMaterial = m;
    }

    private void PlaceMountains()
    {
        GameObject prefab = Resources.Load<GameObject>("Env/Mountain01");
        if (prefab == null) return;

        // Півколо гір позаду поля противника та по боках.
        int count = 9;
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Lerp(-110f, 110f, i / (float)(count - 1)) + Range(-8f, 8f);
            float dist = Range(30f, 38f);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 pos = arena.center + dir * dist;
            pos.y = arena.min.y - 0.5f;

            Spawn(prefab, pos, Range(10f, 16f), Range(0f, 360f));
        }
    }

    private void PlaceVegetation()
    {
        var items = new List<(GameObject prefab, float minH, float maxH, int count, float near, float far)>
        {
            (Resources.Load<GameObject>("Env/Tree01A"), 2.2f, 3.4f, 34, 1.2f, 14f),
            (Resources.Load<GameObject>("Env/Tree01B"), 2.0f, 3.2f, 30, 1.2f, 14f),
            (Resources.Load<GameObject>("Env/Bush01"), 0.5f, 0.9f, 30, 0.4f, 9f),
            (Resources.Load<GameObject>("Env/Rock01"), 0.4f, 1.1f, 16, 0.4f, 12f),
            (Resources.Load<GameObject>("Env/Rock02"), 0.4f, 1.0f, 14, 0.4f, 12f),
            (Resources.Load<GameObject>("Env/Grass01A"), 0.25f, 0.4f, 40, 0.2f, 8f),
            (Resources.Load<GameObject>("Env/Grass01B"), 0.25f, 0.4f, 40, 0.2f, 8f),
            (Resources.Load<GameObject>("Env/Flowers01A"), 0.2f, 0.35f, 24, 0.2f, 8f),
            (Resources.Load<GameObject>("Env/Flowers01B"), 0.2f, 0.35f, 24, 0.2f, 8f),
            (Resources.Load<GameObject>("Env/Pebbles01"), 0.1f, 0.2f, 16, 0.2f, 7f),
        };

        foreach (var item in items)
        {
            if (item.prefab == null) continue;

            for (int i = 0; i < item.count; i++)
            {
                Vector3 pos = RandomPointAroundArena(item.near, item.far);
                Spawn(item.prefab, pos, Range(item.minH, item.maxH), Range(0f, 360f));
            }
        }
    }

    // Точка поза ареною: по боках і позаду, на відстані near..far від краю.
    private Vector3 RandomPointAroundArena(float near, float far)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            float x = Range(arena.min.x - far, arena.max.x + far);
            float z = Range(arena.min.z - far * 0.6f, arena.max.z + far);

            float dx = Mathf.Max(arena.min.x - x, 0f, x - arena.max.x);
            float dz = Mathf.Max(arena.min.z - z, 0f, z - arena.max.z);
            float edge = Mathf.Sqrt(dx * dx + dz * dz);

            if (edge >= near && edge <= far)
                return new Vector3(x, arena.min.y, z);
        }

        return new Vector3(arena.max.x + near + 1f, arena.min.y, arena.center.z);
    }

    private void Spawn(GameObject prefab, Vector3 position, float targetHeight, float yaw)
    {
        GameObject go = Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f), container);
        MaterialFixer.Fix(go);

        // Знімаємо колайдери, щоб декорації не заважали кліканню по полю.
        foreach (Collider c in go.GetComponentsInChildren<Collider>())
            Destroy(c);

        // Нормалізуємо висоту моделі.
        Bounds b = new Bounds(position, Vector3.zero);
        bool first = true;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }

        if (!first && b.size.y > 0.01f)
        {
            float k = targetHeight / b.size.y;
            go.transform.localScale *= k;

            // Після масштабування ставимо основу моделі рівно на землю.
            float scaledBottom = position.y + (b.min.y - position.y) * k;
            go.transform.position += Vector3.up * (position.y - scaledBottom);
        }

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = targetHeight > 1f
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void SetupLight()
    {
        foreach (Light l in FindObjectsByType<Light>())
        {
            if (l.type != LightType.Directional) continue;

            l.color = new Color(1f, 0.95f, 0.85f);
            l.intensity = Mathf.Max(l.intensity, 1.2f);
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.75f;
            Shader.SetGlobalVector("_ATLightDir", -l.transform.forward);
            break;
        }
    }

    private float Range(float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }
}
