using UnityEngine;

// Оформлення самого поля бою в стилі решти гри:
//  • поле — стилізована трава "в шашку" (як газон стадіону);
//  • дороги — бруківка з того ж набору текстур, що й замки;
//  • кам'яний бордюр по периметру з факелами на кутах;
//  • анімована річка: хвилі, течія, піна біля берегів, відблиски,
//    кам'яні береги та частинки піни, що пливуть за течією.
public class ArenaStyler : MonoBehaviour
{
    private Bounds field;
    private Material stoneMaterial;

    internal static void Bootstrap()
    {
        if (FindAnyObjectByType<UnitPlacementController>() == null)
            return;

        new GameObject("ArenaStyler").AddComponent<ArenaStyler>();
    }

    private void Start()
    {
        UnitPlacementController placement = FindAnyObjectByType<UnitPlacementController>();
        if (placement == null || placement.battlefieldCollider == null) return;

        field = placement.battlefieldCollider.bounds;

        stoneMaterial = CreateStoneMaterial();

        StyleField(placement.battlefieldCollider.gameObject);
        StyleRoad(GameObject.Find("LeftRoad"));
        StyleRoad(GameObject.Find("RightRoad"));
        BuildBorder();
        BuildRiver(GameObject.Find("River"));
    }

    // ===================================================
    // ПОЛЕ
    // ===================================================

    private void StyleField(GameObject battlefield)
    {
        Renderer r = battlefield.GetComponent<Renderer>();
        if (r == null) return;

        Material m = NewLit();
        Texture2D tex = MakeCheckerGrass();
        m.SetTexture("_BaseMap", tex);

        // Одна клітинка "шашки" ≈ 1.2 одиниці світу (у текстурі 2×2 клітинки).
        m.SetTextureScale("_BaseMap", new Vector2(field.size.x / 2.4f, field.size.z / 2.4f));
        m.SetFloat("_Smoothness", 0.05f);
        r.sharedMaterial = m;
    }

    private static Texture2D MakeCheckerGrass()
    {
        const int s = 256;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;

        Color light = new Color(0.47f, 0.69f, 0.27f);
        Color dark = new Color(0.40f, 0.62f, 0.23f);
        Color[] px = new Color[s * s];
        System.Random rng = new System.Random(7);

        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool checker = ((x / (s / 2)) + (y / (s / 2))) % 2 == 0;
                Color c = checker ? light : dark;

                // Плавний шум і дрібні "травинки".
                float n = TileNoise(x / (float)s, y / (float)s, 3) * 0.08f;
                float blade = rng.NextDouble() > 0.93 ? (float)rng.NextDouble() * 0.08f : 0f;
                c = new Color(c.r + n + blade * 0.5f, c.g + n + blade, c.b + n * 0.5f);

                px[y * s + x] = c;
            }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // ===================================================
    // ДОРОГИ ТА БОРДЮР
    // ===================================================

    private Material CreateStoneMaterial()
    {
        Material src = Resources.Load<Material>("Env/Cobblestone");
        Material m = src != null ? new Material(src) : NewLit();
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.86f));
        return m;
    }

    private void StyleRoad(GameObject road)
    {
        if (road == null) return;
        Renderer r = road.GetComponent<Renderer>();
        if (r == null) return;

        Material m = new Material(stoneMaterial);
        Vector3 size = r.bounds.size;
        Vector2 tiling = new Vector2(Mathf.Max(1f, size.x / 1.2f), Mathf.Max(1f, size.z / 1.2f));
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling);
        if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling);
        r.sharedMaterial = m;
    }

    private void BuildBorder()
    {
        Transform parent = new GameObject("ArenaBorder").transform;
        float h = 0.28f, w = 0.3f;
        float top = field.max.y;
        Vector3 c = field.center;
        Vector3 e = field.extents;

        // Чотири стіни бордюру.
        Curb(parent, new Vector3(c.x, top + h * 0.5f - 0.05f, field.min.z - w * 0.5f), new Vector3(field.size.x + w * 2f, h, w));
        Curb(parent, new Vector3(c.x, top + h * 0.5f - 0.05f, field.max.z + w * 0.5f), new Vector3(field.size.x + w * 2f, h, w));
        Curb(parent, new Vector3(field.min.x - w * 0.5f, top + h * 0.5f - 0.05f, c.z), new Vector3(w, h, field.size.z));
        Curb(parent, new Vector3(field.max.x + w * 0.5f, top + h * 0.5f - 0.05f, c.z), new Vector3(w, h, field.size.z));

        // Стовпчики з факелами: кути та біля річки.
        float[] zs = { field.min.z, field.max.z, -0.9f, 0.9f };
        foreach (float z in zs)
        {
            Post(parent, new Vector3(field.min.x - w * 0.5f, top, z), z == zs[2] || z == zs[3]);
            Post(parent, new Vector3(field.max.x + w * 0.5f, top, z), z == zs[2] || z == zs[3]);
        }
    }

    private void Curb(Transform parent, Vector3 pos, Vector3 size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Curb";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = size;

        Material m = new Material(stoneMaterial);
        float len = Mathf.Max(size.x, size.z);
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(len / 0.8f, 1f));
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    private void Post(Transform parent, Vector3 basePos, bool small)
    {
        float height = small ? 0.55f : 0.8f;

        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = "Post";
        Destroy(post.GetComponent<Collider>());
        post.transform.SetParent(parent, false);
        post.transform.position = basePos + Vector3.up * (height * 0.5f - 0.05f);
        post.transform.localScale = new Vector3(0.42f, height, 0.42f);
        post.GetComponent<Renderer>().sharedMaterial = stoneMaterial;

        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Cap";
        Destroy(cap.GetComponent<Collider>());
        cap.transform.SetParent(parent, false);
        cap.transform.position = basePos + Vector3.up * (height - 0.02f);
        cap.transform.localScale = new Vector3(0.52f, 0.08f, 0.52f);
        cap.GetComponent<Renderer>().sharedMaterial = stoneMaterial;

        // Факел: вогник, іскри та тепле світло.
        Vector3 flamePos = basePos + Vector3.up * (height + 0.12f);

        VfxLibrary.Burst flame = new VfxLibrary.Burst
        {
            count = 0, rate = 22f, duration = 5f,
            lifetime = new Vector2(0.3f, 0.55f),
            speed = new Vector2(0.2f, 0.5f),
            size = new Vector2(0.14f, 0.24f),
            startColor = new Color(1f, 0.75f, 0.3f),
            endColor = new Color(0.9f, 0.2f, 0.05f, 0f),
            radius = 0.05f,
            sizeEnd = 0.2f,
            gravity = -0.3f
        };
        ParticleSystem ps = VfxLibrary.Emit(flamePos, flame, parent);
        var main = ps.main;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;

        Light l = ps.gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.6f, 0.25f);
        l.range = 2.2f;
        l.intensity = 1.6f;
        l.shadows = LightShadows.None;
        ps.gameObject.AddComponent<Flicker>();
    }

    // ===================================================
    // РІЧКА
    // ===================================================

    private void BuildRiver(GameObject river)
    {
        if (river == null) return;
        Renderer old = river.GetComponent<Renderer>();
        if (old == null) return;

        Bounds b = old.bounds;
        old.enabled = false; // старий куб ховаємо (колайдер, якщо є, лишається)

        Shader shader = Resources.Load<Shader>("Shaders/StylizedWater");
        if (shader == null) shader = Shader.Find("ArcaneTowers/StylizedWater");
        if (shader == null) { old.enabled = true; return; }

        // Розбита на сегменти площина — для хвиль.
        float surfaceY = b.max.y - 0.04f;
        GameObject water = new GameObject("AnimatedRiver");
        water.transform.position = new Vector3(b.center.x, surfaceY, b.center.z);
        water.AddComponent<MeshFilter>().sharedMesh = MakeGrid(b.size.x + 0.6f, b.size.z, 96, 10);

        Material m = new Material(shader);
        m.SetTexture("_NoiseTex", MakeNoiseTexture());
        m.SetFloat("_Length", b.size.x);
        m.SetFloat("_Width", b.size.z);
        MeshRenderer mr = water.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Темне "дно" під водою, щоб краї не просвічувались.
        GameObject bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bed.name = "RiverBed";
        Destroy(bed.GetComponent<Collider>());
        bed.transform.position = new Vector3(b.center.x, surfaceY - 0.12f, b.center.z);
        bed.transform.localScale = new Vector3(b.size.x + 0.6f, 0.2f, b.size.z);
        Material bedMat = NewLit();
        bedMat.SetColor("_BaseColor", new Color(0.06f, 0.2f, 0.28f));
        bed.GetComponent<Renderer>().sharedMaterial = bedMat;

        // Кам'яні береги вздовж річки.
        Transform banks = new GameObject("RiverBanks").transform;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject bank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bank.name = "Bank";
            Destroy(bank.GetComponent<Collider>());
            bank.transform.SetParent(banks, false);
            bank.transform.position = new Vector3(b.center.x, surfaceY + 0.02f, b.center.z + side * (b.size.z * 0.5f + 0.06f));
            bank.transform.localScale = new Vector3(b.size.x + 0.6f, 0.14f, 0.16f);

            Material bm = new Material(stoneMaterial);
            if (bm.HasProperty("_BaseMap")) bm.SetTextureScale("_BaseMap", new Vector2(b.size.x / 0.6f, 1f));
            bank.GetComponent<Renderer>().sharedMaterial = bm;
        }

        // Піна та бульбашки, що пливуть за течією.
        VfxLibrary.Burst foam = new VfxLibrary.Burst
        {
            count = 0, rate = 14f, duration = 5f,
            lifetime = new Vector2(2.5f, 4f),
            speed = new Vector2(0f, 0f),
            size = new Vector2(0.05f, 0.12f),
            startColor = new Color(1f, 1f, 1f, 0.8f),
            endColor = new Color(1f, 1f, 1f, 0f),
            additive = false,
            shape = ParticleSystemShapeType.Box,
            radius = 0.1f
        };
        ParticleSystem ps = VfxLibrary.Emit(new Vector3(b.center.x, surfaceY + 0.03f, b.center.z), foam, water.transform);
        var main = ps.main;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(b.size.x, 0.01f, b.size.z * 0.8f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }

    private static Mesh MakeGrid(float sizeX, float sizeZ, int segX, int segZ)
    {
        Mesh mesh = new Mesh { name = "RiverGrid" };
        Vector3[] v = new Vector3[(segX + 1) * (segZ + 1)];
        Vector2[] uv = new Vector2[v.Length];
        int[] tris = new int[segX * segZ * 6];

        for (int z = 0; z <= segZ; z++)
            for (int x = 0; x <= segX; x++)
            {
                int i = z * (segX + 1) + x;
                float u = x / (float)segX, w = z / (float)segZ;
                v[i] = new Vector3((u - 0.5f) * sizeX, 0f, (w - 0.5f) * sizeZ);
                uv[i] = new Vector2(u, w);
            }

        int t = 0;
        for (int z = 0; z < segZ; z++)
            for (int x = 0; x < segX; x++)
            {
                int i = z * (segX + 1) + x;
                tris[t++] = i; tris[t++] = i + segX + 1; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + segX + 1; tris[t++] = i + segX + 2;
            }

        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(sizeX, 1f, sizeZ)); // запас для хвиль
        return mesh;
    }

    private static Texture2D MakeNoiseTexture()
    {
        const int s = 128;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        Color[] px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = TileNoise(x / (float)s, y / (float)s, 6) * 0.5f + 0.5f;
                px[y * s + x] = new Color(n, n, n, 1f);
            }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // Безшовний шум: сума синусоїд з цілими частотами (повторюється без швів).
    private static float TileNoise(float u, float v, int octaves)
    {
        float sum = 0f, amp = 1f, norm = 0f;
        System.Random rng = new System.Random(42);
        for (int o = 0; o < octaves; o++)
        {
            int f = 1 << o;
            for (int k = 0; k < 3; k++)
            {
                int fx = rng.Next(-f - 1, f + 2);
                int fy = rng.Next(-f - 1, f + 2);
                float phase = (float)rng.NextDouble() * 6.283f;
                sum += Mathf.Sin(6.283f * (fx * u + fy * v) + phase) * amp;
                norm += amp;
            }
            amp *= 0.55f;
        }
        return sum / norm;
    }

    private static Material NewLit()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        return new Material(lit != null ? lit : Shader.Find("Standard"));
    }
}

// Мерехтіння світла факела.
public class Flicker : MonoBehaviour
{
    private Light l;
    private float baseIntensity;
    private float seed;

    private void Start()
    {
        l = GetComponent<Light>();
        baseIntensity = l != null ? l.intensity : 1f;
        seed = Random.Range(0f, 100f);
    }

    private void Update()
    {
        if (l == null) return;
        float n = Mathf.PerlinNoise(seed, Time.time * 6f);
        l.intensity = baseIntensity * (0.75f + n * 0.5f);
    }
}
