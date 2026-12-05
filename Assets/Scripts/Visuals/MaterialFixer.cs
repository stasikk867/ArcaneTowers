using System.Collections.Generic;
using UnityEngine;

// Деякі безкоштовні ассети (рослинність Holotna) мають шейдери лише для
// Built-in Render Pipeline і в URP відображаються рожевими.
// Цей скрипт при старті сцени замінює такі матеріали на URP/Lit,
// зберігаючи текстуру, колір і прозорість листя.
public static class MaterialFixer
{
    private static readonly Dictionary<Material, Material> cache = new Dictionary<Material, Material>();
    private static Shader foliage;

    // Domain Reload вимкнено — скидаємо кеш на початку кожного запуску.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cache.Clear();
        foliage = null;
    }

    internal static void FixScene()
    {
        foreach (Renderer r in Object.FindObjectsByType<Renderer>())
            Fix(r);
    }

    public static void Fix(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            Fix(r);
    }

    public static void Fix(Renderer r)
    {
        if (r == null || r is ParticleSystemRenderer || r.GetType().Name.Contains("VFX"))
            return;

        Material[] mats = r.sharedMaterials;
        bool changed = false;

        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null || !IsBroken(m)) continue;

            mats[i] = Convert(m);
            changed = true;
        }

        if (changed)
            r.sharedMaterials = mats;
    }

    private static bool IsBroken(Material m)
    {
        if (m.shader == null) return true;
        string n = m.shader.name;
        if (!m.shader.isSupported || n == "Hidden/InternalErrorShader") return true;

        // Шейдери Holotna (Shader Graph лише для Built-in) мають властивість _Albedo.
        bool urp = n.StartsWith("Universal Render Pipeline") || n.StartsWith("Sprites") ||
                   n.StartsWith("UI") || n.StartsWith("TextMeshPro") || n.StartsWith("Skybox") ||
                   n.StartsWith("ArcaneTowers");
        return !urp && (m.HasProperty("_Albedo") || m.HasProperty("_Primary_Color"));
    }

    private static Material Convert(Material src)
    {
        if (cache.TryGetValue(src, out Material done) && done != null) return done;

        if (foliage == null)
            foliage = Resources.Load<Shader>("Shaders/SimpleFoliage");
        if (foliage == null)
            foliage = Shader.Find("ArcaneTowers/SimpleFoliage");
        if (foliage == null)
            return src;

        Material m = new Material(foliage) { name = src.name + " (fixed)" };

        Color color = new Color(0.4f, 0.6f, 0.3f);
        if (src.HasProperty("_Primary_Color")) color = src.GetColor("_Primary_Color");
        else if (src.HasProperty("_Color")) color = src.GetColor("_Color");
        m.SetColor("_Color", color);

        Texture tex = null;
        foreach (string p in new[] { "_Albedo", "_BaseMap", "_MainTex" })
            if (src.HasProperty(p) && src.GetTexture(p) != null) { tex = src.GetTexture(p); break; }

        // Листя, трава й квіти — вирізаємо по альфі текстури.
        string name = src.name;
        bool cutout = name.Contains("Leaf") || name.Contains("Grass") || name.Contains("Flower") || name.Contains("Bush");
        if (tex != null && cutout)
        {
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_UseAlpha", 1f);
        }

        cache[src] = m;
        return m;
    }
}
