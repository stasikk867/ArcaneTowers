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
        if (!urp && (m.HasProperty("_Albedo") || m.HasProperty("_Primary_Color")))
            return true;

        // Листя й стовбури Holotna на URP/Lit виглядають майже чорними —
        // теж переводимо на наш стилізований шейдер.
        string mn = m.name;
        return !n.StartsWith("ArcaneTowers") && (mn.StartsWith("Leaf01") || mn.StartsWith("Trunk01"));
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

        // Приємніша стилізована палітра для рослин.
        string sn = src.name;
        if (sn.StartsWith("Leaf01A")) color = new Color(0.22f, 0.5f, 0.24f);
        else if (sn.StartsWith("Leaf01B")) color = new Color(0.3f, 0.58f, 0.22f);
        else if (sn.StartsWith("Bush")) color = new Color(0.28f, 0.55f, 0.2f);
        else if (sn.StartsWith("Trunk")) color = new Color(0.42f, 0.3f, 0.18f);
        else if (sn.StartsWith("Grass")) color = new Color(0.36f, 0.62f, 0.22f);
        m.SetColor("_Color", color);

        // Вітер для листя, кущів і трави.
        bool windy = sn.StartsWith("Leaf") || sn.StartsWith("Bush") || sn.StartsWith("Grass") || sn.StartsWith("Flower");
        m.SetFloat("_Wind", windy ? 1f : 0f);

        Texture tex = null;
        foreach (string p in new[] { "_Albedo", "_BaseMap", "_MainTex" })
            if (src.HasProperty(p) && src.GetTexture(p) != null) { tex = src.GetTexture(p); break; }

        // Листя, трава й квіти — вирізаємо по альфі текстури.
        string name = src.name;
        // Вирізання по альфі — лише там, де воно було в оригінальному матеріалі.
        bool cutout = src.IsKeywordEnabled("_BUILTIN_ALPHATEST_ON") || src.IsKeywordEnabled("_BUILTIN_AlphaClip") ||
                      src.IsKeywordEnabled("_ALPHATEST_ON") ||
                      ((name.Contains("Leaf") && !name.StartsWith("Leaf01A")) ||
                       name.Contains("Grass") || name.Contains("Flower") || name.Contains("Bush"));
        if (name.StartsWith("Leaf01A")) cutout = false; // ялинки — суцільні конуси
        if (tex != null && cutout)
        {
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_UseAlpha", 1f);
        }

        cache[src] = m;
        return m;
    }
}
