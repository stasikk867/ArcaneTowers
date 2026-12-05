using System.Collections;
using UnityEngine;

// Візуальна реакція будівель: тремтіння і пил від влучань,
// вибух з уламками й димом при руйнуванні, руїни на місці башти.
public class BuildingVisuals : MonoBehaviour
{
    private BuildingHealth health;
    private BuildingTeam team;
    private Vector3 basePosition;
    private float shake;
    private float nextDust;

    private void Start()
    {
        health = GetComponent<BuildingHealth>();
        team = GetComponent<BuildingTeam>();
        basePosition = transform.position;

        if (health != null)
            health.OnDamaged += HandleDamaged;

        bool isPlayer = team == null || team.isPlayerBuilding;
        Bounds b = GetBounds(gameObject);
        bool castle = health != null && health.isMainCastle;

        // Магічний кристал над будівлею — з нього вилітають снаряди.
        ArcaneCrystal.Create(transform, new Vector3(b.center.x, b.max.y + (castle ? 0.55f : 0.45f), b.center.z),
            VfxLibrary.TeamColor(isPlayer), castle ? 1.3f : 1f);

        // Прапор на задньому зовнішньому куті даху (не закриває башту й кристал).
        float side = Mathf.Abs(b.center.x) < 0.5f ? 1f : Mathf.Sign(b.center.x);
        float back = isPlayer ? -1f : 1f; // далі від центру поля
        if (!castle) // на головних фортецях прапорів немає — там кристал
            WavingFlag.Create(transform,
                new Vector3(b.center.x + side * b.extents.x * 0.62f, b.max.y - 0.04f, b.center.z + back * b.extents.z * 0.55f),
                VfxLibrary.TeamColor(isPlayer), 0.9f);
    }

    private void OnDestroy()
    {
        if (health != null)
            health.OnDamaged -= HandleDamaged;
    }

    private void HandleDamaged(int amount)
    {
        shake = Mathf.Min(1f, shake + amount / 250f);

        DamageNumbers.Show(GetTop() + Vector3.up * 0.2f, "-" + amount, new Color(1f, 0.6f, 0.3f), 1.2f);
        GameAudio.Play(GameAudio.Sfx.BuildingHit, transform.position);

        if (Time.time >= nextDust)
        {
            nextDust = Time.time + 0.25f;

            VfxLibrary.Emit(GetTop() - Vector3.up * 0.3f, new VfxLibrary.Burst
            {
                count = 6,
                lifetime = new Vector2(0.5f, 0.9f),
                speed = new Vector2(0.3f, 0.9f),
                size = new Vector2(0.2f, 0.4f),
                startColor = new Color(0.7f, 0.65f, 0.55f, 0.5f),
                endColor = new Color(0.6f, 0.6f, 0.6f, 0f),
                additive = false,
                texture = VfxLibrary.Smoke,
                sizeEnd = 1.6f,
                radius = 0.4f,
                gravity = 0.1f
            });
        }
    }

    private void LateUpdate()
    {
        if (shake <= 0f)
            return;

        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 3f);
        float s = shake * 0.05f;
        transform.position = basePosition + new Vector3(Random.Range(-s, s), 0f, Random.Range(-s, s));

        if (shake <= 0f)
            transform.position = basePosition;
    }

    private Vector3 GetTop()
    {
        Bounds b = GetBounds(gameObject);
        return new Vector3(transform.position.x, b.max.y, transform.position.z);
    }

    private static Bounds GetBounds(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.one);
        bool first = true;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }

        return b;
    }

    // ===================================================
    // РУЙНУВАННЯ
    // ===================================================

    public static void Collapse(BuildingHealth building)
    {
        if (building == null) return;

        Bounds b = GetBounds(building.gameObject);
        Vector3 center = b.center;
        Vector3 ground = new Vector3(center.x, b.min.y, center.z);
        float size = Mathf.Max(b.size.x, b.size.z);
        bool big = building.isMainCastle;

        // Колір каменю беремо з матеріалу будівлі.
        Color stone = new Color(0.55f, 0.52f, 0.5f);
        Renderer anyRenderer = building.GetComponentInChildren<Renderer>();
        if (anyRenderer != null && anyRenderer.sharedMaterial != null)
        {
            Material m = anyRenderer.sharedMaterial;
            if (m.HasProperty("_BaseColor")) stone = m.GetColor("_BaseColor") * 0.8f;
            else if (m.HasProperty("_Color")) stone = m.GetColor("_Color") * 0.8f;
            stone.a = 1f;
        }

        // Спалах і вогняна куля вибуху.
        VfxLibrary.FlashLight(center, new Color(1f, 0.6f, 0.3f), 8f, size * 4f, 0.6f);

        VfxLibrary.Emit(center, new VfxLibrary.Burst
        {
            count = big ? 45 : 30,
            lifetime = new Vector2(0.4f, 0.8f),
            speed = new Vector2(1.5f, 4f),
            size = new Vector2(0.4f, 0.9f),
            startColor = new Color(1f, 0.75f, 0.35f),
            endColor = new Color(0.8f, 0.2f, 0.05f, 0f),
            radius = size * 0.3f,
            sizeEnd = 1.5f,
            drag = 3f
        });

        // Стовп пилу та диму.
        VfxLibrary.Emit(ground + Vector3.up * 0.2f, new VfxLibrary.Burst
        {
            count = big ? 40 : 28,
            rate = 25f,
            duration = 1.2f,
            lifetime = new Vector2(1.5f, 2.8f),
            speed = new Vector2(0.4f, 1.6f),
            size = new Vector2(0.6f, 1.3f),
            startColor = new Color(0.55f, 0.5f, 0.45f, 0.7f),
            endColor = new Color(0.35f, 0.35f, 0.35f, 0f),
            additive = false,
            texture = VfxLibrary.Smoke,
            radius = size * 0.45f,
            sizeEnd = 2.2f,
            gravity = -0.05f,
            drag = 1f,
            shape = ParticleSystemShapeType.Hemisphere
        });

        // Іскри.
        VfxLibrary.Emit(center, new VfxLibrary.Burst
        {
            count = 30,
            lifetime = new Vector2(0.4f, 1f),
            speed = new Vector2(3f, 7f),
            size = new Vector2(0.04f, 0.08f),
            startColor = new Color(1f, 0.8f, 0.4f),
            endColor = new Color(1f, 0.3f, 0f, 0f),
            gravity = 1f,
            stretch = true,
            radius = size * 0.2f
        });

        // Фізичні уламки.
        int pieces = big ? 22 : 14;
        for (int i = 0; i < pieces; i++)
            SpawnDebris(center + Random.insideUnitSphere * size * 0.3f, stone, size, center);

        // Руїни: темна пляма та кілька каменів, що лишаються на полі.
        VfxLibrary.GroundDecal(ground, size * 0.9f, VfxLibrary.Scorch, new Color(1f, 1f, 1f, 1f), 9999f);
        for (int i = 0; i < (big ? 9 : 6); i++)
            SpawnRubble(ground, stone, size);

        CameraShake.Shake(big ? 0.35f : 0.22f, big ? 0.7f : 0.45f);
        GameAudio.Play(GameAudio.Sfx.TowerDestroyed, center);
    }

    private static void SpawnDebris(Vector3 position, Color color, float size, Vector3 center)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = "Debris";
        piece.transform.position = position;
        piece.transform.rotation = Random.rotation;
        piece.transform.localScale = Vector3.one * Random.Range(0.08f, 0.22f) * Mathf.Max(1f, size * 0.6f);

        SetColor(piece, color * Random.Range(0.8f, 1.1f));

        Rigidbody rb = piece.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        Vector3 dir = (position - center).normalized + Vector3.up * 1.2f;
        rb.linearVelocity = dir * Random.Range(2f, 5f);
        rb.angularVelocity = Random.insideUnitSphere * 10f;

        // Уламки не мають заважати рейкастам гравця й юнітам.
        piece.layer = 2; // Ignore Raycast

        VfxLibrary.Runner.StartCoroutine(SinkAndDestroy(piece, Random.Range(2.5f, 3.5f)));
    }

    private static void SpawnRubble(Vector3 ground, Color color, float size)
    {
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rubble";
        Object.Destroy(rock.GetComponent<Collider>());

        Vector2 offset = Random.insideUnitCircle * size * 0.45f;
        float s = Random.Range(0.12f, 0.3f) * Mathf.Max(1f, size * 0.5f);

        rock.transform.position = ground + new Vector3(offset.x, s * 0.3f, offset.y);
        rock.transform.rotation = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f));
        rock.transform.localScale = new Vector3(s, s * 0.6f, s * Random.Range(0.8f, 1.3f));

        SetColor(rock, color * Random.Range(0.6f, 0.9f));
    }

    private static void SetColor(GameObject go, Color color)
    {
        Renderer r = go.GetComponent<Renderer>();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Material m = lit != null ? new Material(lit) : new Material(r.sharedMaterial);
        VfxLibrary.SetColor(m, color);
        r.sharedMaterial = m;
    }

    private static IEnumerator SinkAndDestroy(GameObject go, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (go == null) yield break;

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb != null) Object.Destroy(rb);
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);

        float t = 0f;
        Vector3 start = go.transform.localScale;
        while (t < 0.6f && go != null)
        {
            t += Time.deltaTime;
            go.transform.localScale = Vector3.Lerp(start, Vector3.zero, t / 0.6f);
            yield return null;
        }

        if (go != null) Object.Destroy(go);
    }
}

// Тремтіння камери під час вибухів.
public class CameraShake : MonoBehaviour
{
    private float strength;
    private float timeLeft;
    private float duration;
    private Vector3 offset;

    public static void Shake(float amount, float time)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        CameraShake s = cam.GetComponent<CameraShake>();
        if (s == null) s = cam.gameObject.AddComponent<CameraShake>();

        s.strength = Mathf.Max(s.strength, amount);
        s.duration = Mathf.Max(s.timeLeft, time);
        s.timeLeft = s.duration;
    }

    private void LateUpdate()
    {
        // Знімаємо зсув попереднього кадру, щоб камера не "відпливала".
        transform.position -= offset;
        offset = Vector3.zero;

        if (timeLeft <= 0f)
        {
            strength = 0f;
            return;
        }

        timeLeft -= Time.unscaledDeltaTime;
        float k = duration > 0f ? timeLeft / duration : 0f;
        offset = Random.insideUnitSphere * strength * k;
        transform.position += offset;
    }
}

// Прапор, що майорить на вітрі (анімація вершин сітки).
public class WavingFlag : MonoBehaviour
{
    private Mesh mesh;
    private Vector3[] baseVerts;
    private Vector3[] verts;
    private float seed;

    public static void Create(Transform parent, Vector3 basePos, Color color, float scale)
    {
        GameObject root = new GameObject("Flag");
        root.transform.position = basePos;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");

        // Флагшток.
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(pole.GetComponent<Collider>());
        pole.transform.SetParent(root.transform, false);
        pole.transform.localScale = new Vector3(0.05f, 0.5f * scale, 0.05f);
        pole.transform.position = basePos + Vector3.up * 0.5f * scale;
        Material poleMat = new Material(lit);
        poleMat.SetColor("_BaseColor", new Color(0.35f, 0.25f, 0.15f));
        pole.GetComponent<Renderer>().sharedMaterial = poleMat;

        GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(knob.GetComponent<Collider>());
        knob.transform.SetParent(root.transform, false);
        knob.transform.localScale = Vector3.one * 0.07f;
        knob.transform.position = basePos + Vector3.up * 1.0f * scale;
        Material gold = new Material(lit);
        gold.SetColor("_BaseColor", new Color(1f, 0.8f, 0.3f));
        gold.SetFloat("_Metallic", 0.6f);
        knob.GetComponent<Renderer>().sharedMaterial = gold;

        // Полотнище.
        GameObject cloth = new GameObject("Cloth");
        cloth.transform.SetParent(root.transform, false);
        cloth.transform.position = basePos + Vector3.up * 0.96f * scale;
        cloth.transform.localScale = Vector3.one * scale;
        cloth.transform.rotation = Quaternion.identity; // полотнище обернене до камери

        WavingFlag flag = cloth.AddComponent<WavingFlag>();
        flag.Build(color);

        // Прикріплюємо до будівлі вже зібраний прапор (зберігаючи світовий розмір).
        root.transform.SetParent(parent, true);
    }

    private void Build(Color color)
    {
        const int sx = 8, sy = 4;
        const float w = 0.55f, h = 0.34f;

        mesh = new Mesh { name = "Flag" };
        baseVerts = new Vector3[(sx + 1) * (sy + 1)];
        Vector2[] uv = new Vector2[baseVerts.Length];
        int[] tris = new int[sx * sy * 6];

        for (int y = 0; y <= sy; y++)
            for (int x = 0; x <= sx; x++)
            {
                int i = y * (sx + 1) + x;
                baseVerts[i] = new Vector3(x / (float)sx * w, -y / (float)sy * h, 0f);
                uv[i] = new Vector2(x / (float)sx, 1f - y / (float)sy);
            }

        int t = 0;
        for (int y = 0; y < sy; y++)
            for (int x = 0; x < sx; x++)
            {
                int i = y * (sx + 1) + x;
                tris[t++] = i; tris[t++] = i + 1; tris[t++] = i + sx + 1;
                tris[t++] = i + 1; tris[t++] = i + sx + 2; tris[t++] = i + sx + 1;
            }

        verts = (Vector3[])baseVerts.Clone();
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.RecalculateNormals();

        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Cull", 0f);
        m.SetFloat("_Smoothness", 0.2f);
        mr.sharedMaterial = m;

        seed = Random.Range(0f, 10f);
    }

    private void Update()
    {
        if (mesh == null) return;
        float time = Time.time * 4f + seed;

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 v = baseVerts[i];
            float k = v.x / 0.55f; // біля флагштока не рухається
            v.z = Mathf.Sin(time - v.x * 14f) * 0.05f * k;
            v.y += Mathf.Sin(time * 0.7f - v.x * 9f) * 0.012f * k;
            verts[i] = v;
        }

        mesh.vertices = verts;
        mesh.RecalculateNormals();
    }
}

// Кристал-джерело магії башти: обертається, похитується, світиться кольором
// команди і спалахує при пострілі.
public class ArcaneCrystal : MonoBehaviour
{
    private Material material;
    private Light glow;
    private Color color;
    private Vector3 basePos;
    private float pulse;
    private float seed;
    private Vector3 baseScale = Vector3.one;

    private void Start() => baseScale = transform.localScale;

    public static ArcaneCrystal Create(Transform parent, Vector3 position, Color color, float scale)
    {
        GameObject go = new GameObject("ArcaneCrystal");
        go.transform.position = position;

        ArcaneCrystal c = go.AddComponent<ArcaneCrystal>();
        c.color = color;
        c.basePos = position;
        c.seed = Random.Range(0f, 10f);

        go.AddComponent<MeshFilter>().sharedMesh = Octahedron(0.16f * scale, 0.3f * scale);
        c.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        c.material.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.1f));
        c.material.SetFloat("_Smoothness", 0.9f);
        c.material.EnableKeyword("_EMISSION");
        c.material.SetColor("_EmissionColor", color * 2f);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = c.material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        c.glow = go.AddComponent<Light>();
        c.glow.type = LightType.Point;
        c.glow.color = color;
        c.glow.range = 1.6f * scale;
        c.glow.intensity = 1.2f;
        c.glow.shadows = LightShadows.None;

        // Іскри магії навколо кристала.
        ParticleSystem ps = VfxLibrary.Emit(position, new VfxLibrary.Burst
        {
            count = 0, rate = 6f, duration = 5f,
            lifetime = new Vector2(0.8f, 1.4f), speed = new Vector2(0.05f, 0.2f),
            size = new Vector2(0.03f, 0.07f),
            startColor = Color.Lerp(color, Color.white, 0.5f), endColor = new Color(color.r, color.g, color.b, 0f),
            radius = 0.18f * scale, gravity = -0.15f
        }, go.transform);
        var main = ps.main; main.loop = true; main.stopAction = ParticleSystemStopAction.None;

        go.transform.SetParent(parent, true);
        return c;
    }

    public void Pulse() => pulse = 1f;

    private void Update()
    {
        float t = Time.time + seed;
        transform.position = basePos + Vector3.up * Mathf.Sin(t * 2f) * 0.05f;
        transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);

        pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 3f);
        float k = 1f + pulse * 2.5f + Mathf.Sin(t * 3f) * 0.15f;
        material.SetColor("_EmissionColor", color * 1.5f * k);
        glow.intensity = 1.2f * k;
        transform.localScale = baseScale * (1f + pulse * 0.25f);
    }

    private static Mesh Octahedron(float r, float h)
    {
        Vector3[] pts =
        {
            new Vector3(0, h, 0), new Vector3(0, -h, 0),
            new Vector3(r, 0, 0), new Vector3(0, 0, r), new Vector3(-r, 0, 0), new Vector3(0, 0, -r)
        };
        int[,] faces = { {0,3,2},{0,4,3},{0,5,4},{0,2,5},{1,2,3},{1,3,4},{1,4,5},{1,5,2} };

        // Окремі вершини для кожної грані — гострі грані кристала.
        Vector3[] v = new Vector3[24];
        int[] tris = new int[24];
        for (int f = 0; f < 8; f++)
            for (int k = 0; k < 3; k++)
            {
                v[f * 3 + k] = pts[faces[f, k]];
                tris[f * 3 + k] = f * 3 + k;
            }

        Mesh m = new Mesh { name = "Crystal", vertices = v, triangles = tris };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
