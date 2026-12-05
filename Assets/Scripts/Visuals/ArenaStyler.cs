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

        GameObject river = GameObject.Find("River");
        Renderer riverRenderer = river != null ? river.GetComponent<Renderer>() : null;
        Bounds riverBounds = riverRenderer != null ? riverRenderer.bounds : new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(field.size.x, 0.3f, 1.3f));

        HideArenaClutter();
        StyleField(placement.battlefieldCollider.gameObject);
        StyleRoad(GameObject.Find("LeftRoad"), riverBounds);
        StyleRoad(GameObject.Find("RightRoad"), riverBounds);
        BuildBorder();
        BuildRiver(river);
        FitBridges(riverBounds);
        BuildAmbientMagic();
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

    // Дорога розрізається біля річки: бруківка доходить до берега,
    // а через воду веде міст (раніше стежка проходила крізь міст).
    private void StyleRoad(GameObject road, Bounds river)
    {
        if (road == null) return;
        Renderer r = road.GetComponent<Renderer>();
        if (r == null) return;

        Bounds b = r.bounds;
        r.enabled = false;

        float gap = 0.12f;
        MakeRoadSegment(b, b.min.z, river.min.z - gap);
        MakeRoadSegment(b, river.max.z + gap, b.max.z);
    }

    private void MakeRoadSegment(Bounds road, float zMin, float zMax)
    {
        if (zMax - zMin < 0.1f) return;

        GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seg.name = "RoadSegment";
        Destroy(seg.GetComponent<Collider>());
        seg.transform.position = new Vector3(road.center.x, road.center.y, (zMin + zMax) * 0.5f);
        seg.transform.localScale = new Vector3(road.size.x, road.size.y, zMax - zMin);

        Material m = new Material(stoneMaterial);
        Vector2 tiling = new Vector2(Mathf.Max(1f, road.size.x / 1.2f), Mathf.Max(1f, (zMax - zMin) / 1.2f));
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling);
        seg.GetComponent<Renderer>().sharedMaterial = m;

        // Бортики з обох боків доріжки.
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edge.name = "RoadEdge";
            Destroy(edge.GetComponent<Collider>());
            edge.transform.position = new Vector3(road.center.x + side * (road.size.x * 0.5f + 0.04f), road.max.y + 0.02f, (zMin + zMax) * 0.5f);
            edge.transform.localScale = new Vector3(0.1f, 0.1f, zMax - zMin);
            Material em = NewLit();
            em.SetColor("_BaseColor", new Color(0.42f, 0.4f, 0.38f));
            edge.GetComponent<Renderer>().sharedMaterial = em;
        }
    }

    // Мости: замість простого дерев'яного мосту будуємо кам'яний арковий міст
    // у стилі замків — бруківка на настилі, парапети, опори в воді, ліхтарі.
    private void FitBridges(Bounds river)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (!root.name.StartsWith("Bridge")) continue;

            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            float laneX = rs.Length > 0 ? BoundsOf(rs).center.x : root.transform.position.x;

            root.SetActive(false);
            BuildStoneBridge(laneX, river);
        }
    }

    private void BuildStoneBridge(float laneX, Bounds river)
    {
        Transform parent = new GameObject("StoneBridge").transform;

        float waterY = river.max.y - 0.04f;
        float baseY = field.max.y + 0.05f;          // рівень доріжки
        float length = river.size.z + 1.3f;
        float width = 1.75f;
        float archHeight = 0.12f;
        int segments = 12;

        // Настил — теплі дерев'яні дошки (контраст із сірою бруківкою доріг),
        // парапети — світлий тесаний камінь, як у веж.
        Material wood = Resources.Load<Material>("Env/WoodPlanks");
        Material deckMat = wood != null ? new Material(wood) : NewLit();
        if (deckMat.HasProperty("_BaseColor")) deckMat.SetColor("_BaseColor", new Color(0.95f, 0.72f, 0.48f));
        if (deckMat.HasProperty("_BaseMap")) deckMat.SetTextureScale("_BaseMap", new Vector2(1f, 0.5f));

        Material wallMat = NewLit();
        wallMat.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.88f));
        wallMat.SetFloat("_Smoothness", 0.1f);

        Material capMat = NewLit();
        capMat.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.74f));

        Material darkMat = NewLit();
        darkMat.SetColor("_BaseColor", new Color(0.45f, 0.45f, 0.52f));

        float segLen = length / segments;

        for (int i = 0; i < segments; i++)
        {
            float z0 = -length * 0.5f + i * segLen;
            float z1 = z0 + segLen;
            float y0 = ArchY(z0, length, archHeight);
            float y1 = ArchY(z1, length, archHeight);
            float zc = (z0 + z1) * 0.5f;
            float yc = (y0 + y1) * 0.5f;
            float angle = -Mathf.Atan2(y1 - y0, segLen) * Mathf.Rad2Deg;

            Vector3 center = new Vector3(laneX, baseY + yc, river.center.z + zc);
            Quaternion rot = Quaternion.Euler(angle, 0f, 0f);

            // Настил із бруківки.
            Block(parent, center + Vector3.down * 0.04f, rot, new Vector3(width - 0.22f, 0.1f, segLen * 1.04f), deckMat);

            // Парапети з обох боків: світла кам'яна стінка з темнішим "карнизом".
            for (int side = -1; side <= 1; side += 2)
            {
                float h = 0.3f;
                Vector3 wallPos = center + new Vector3(side * (width * 0.5f - 0.1f), h * 0.5f - 0.04f, 0f);
                Block(parent, wallPos, rot, new Vector3(0.2f, h, segLen * 1.02f), wallMat);
                Block(parent, wallPos + new Vector3(0f, h * 0.5f + 0.025f, 0f), rot, new Vector3(0.26f, 0.05f, segLen * 1.04f), capMat);

                // Бокова стінка арки: суцільна біля берегів, відкрита над водою.
                float edge = Mathf.Abs(zc) / (length * 0.5f);
                float depth = edge > 0.62f ? (baseY + yc - waterY) + 0.05f : 0.16f;
                Vector3 facePos = new Vector3(laneX + side * (width * 0.5f - 0.04f), baseY + yc - 0.09f - depth * 0.5f, center.z);
                Block(parent, facePos, Quaternion.identity, new Vector3(0.1f, depth, segLen * 1.02f), darkMat);
            }
        }

        // Опори в воді біля берегів.
        for (int end = -1; end <= 1; end += 2)
        {
            float z = river.center.z + end * (river.size.z * 0.5f - 0.12f);
            Block(parent, new Vector3(laneX, (waterY + baseY) * 0.5f - 0.08f, z), Quaternion.identity,
                new Vector3(width - 0.1f, baseY - waterY + 0.25f, 0.22f), darkMat);
        }

        // Ліхтарі на кінцях мосту.
        for (int end = -1; end <= 1; end += 2)
            for (int side = -1; side <= 1; side += 2)
                Post(parent, new Vector3(laneX + side * (width * 0.5f + 0.02f), field.max.y,
                    river.center.z + end * (length * 0.5f + 0.1f)), true);
    }

    private static float ArchY(float z, float length, float height)
    {
        float t = z / (length * 0.5f);
        return height * (1f - t * t);
    }

    private static void Block(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material m)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "BridgeStone";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static Bounds BoundsOf(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Дерева, кущі й каміння всередині поля закривали юнітів —
    // ховаємо їх (декорації навколо арени розставляє ArenaDecorator).
    private void HideArenaClutter()
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            string n = root.name;
            if (!(n.StartsWith("Tree") || n.StartsWith("Bush") || n.StartsWith("Pebbles") || n.StartsWith("Rock")))
                continue;

            Vector3 p = root.transform.position;
            if (p.x > field.min.x - 0.3f && p.x < field.max.x + 0.3f &&
                p.z > field.min.z - 0.3f && p.z < field.max.z + 0.3f)
                root.SetActive(false);
        }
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
        float[] zs = { field.min.z, field.max.z };
        foreach (float z in zs)
        {
            Post(parent, new Vector3(field.min.x - w * 0.5f, top, z), false);
            Post(parent, new Vector3(field.max.x + w * 0.5f, top, z), false);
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

    // Магічні вогники, що повільно кружляють над полем (атмосфера).
    private void BuildAmbientMagic()
    {
        ParticleSystem ps = VfxLibrary.Emit(field.center + Vector3.up * 0.9f, new VfxLibrary.Burst
        {
            count = 20, rate = 7f, duration = 5f,
            lifetime = new Vector2(4f, 7f), speed = new Vector2(0.02f, 0.12f),
            size = new Vector2(0.04f, 0.09f),
            startColor = new Color(1f, 0.92f, 0.55f, 0.9f), endColor = new Color(0.7f, 0.9f, 1f, 0f),
            shape = ParticleSystemShapeType.Box, noise = 0.35f, gravity = -0.01f
        });
        var main = ps.main;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(field.size.x + 4f, 1.2f, field.size.z + 3f);

        // Плавне "мерехтіння" розміру вогників.
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.4f, 0.6f),
            new Keyframe(0.6f, 1f), new Keyframe(0.85f, 0.7f), new Keyframe(1f, 0f));
        sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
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
