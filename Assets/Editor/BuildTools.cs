using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Збирання гри в окрему програму (без Unity).
// Меню: Arcane Towers → Build Mac App / Build Windows App.
// Готова гра з'являється в папці Build поруч із проєктом.
public static class BuildTools
{
    [MenuItem("Arcane Towers/Build Mac App")]
    public static void BuildMac()
    {
        Build(BuildTarget.StandaloneOSX, "Build/Mac/Arcane Towers.app");
    }

    [MenuItem("Arcane Towers/Build Windows App")]
    public static void BuildWindows()
    {
        Build(BuildTarget.StandaloneWindows64, "Build/Windows/ArcaneTowers.exe");
    }

    private static void Build(BuildTarget target, string path)
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        EnsureShaderKeepers();

        PlayerSettings.productName = "Arcane Towers";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        Directory.CreateDirectory(Path.GetDirectoryName(path));

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = path,
            target = target,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        string message = "BUILD " + summary.result + " -> " + Path.GetFullPath(path) +
                         " (" + (summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB, " +
                         summary.totalErrors + " errors)";
        Debug.Log(message);
        File.WriteAllText("Temp/arcane_build_result.txt", message);
    }

    // Частина матеріалів (частинки, світіння) створюється з коду, тому Unity при
    // збиранні могла б викинути потрібні шейдери/варіанти — і в зібраній грі ефекти
    // стали б рожевими. Матеріали-«якорі» в Resources гарантують, що вони потраплять у збірку.
    [MenuItem("Arcane Towers/Create Shader Keepers")]
    public static void EnsureShaderKeepers()
    {
        const string dir = "Assets/Resources/ShaderKeep";
        if (!AssetDatabase.IsValidFolder(dir))
            AssetDatabase.CreateFolder("Assets/Resources", "ShaderKeep");

        Shader particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particles != null)
        {
            MakeParticle(dir + "/ParticleAlpha.mat", particles, false);
            MakeParticle(dir + "/ParticleAdditive.mat", particles, true);
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null)
        {
            Save(dir + "/LitPlain.mat", new Material(lit));
            Material e = new Material(lit);
            e.EnableKeyword("_EMISSION");
            e.SetColor("_EmissionColor", Color.white);
            Save(dir + "/LitEmission.mat", e);
        }

        Shader sprites = Shader.Find("Sprites/Default");
        if (sprites != null) Save(dir + "/SpritesDefault.mat", new Material(sprites));

        AssetDatabase.SaveAssets();
    }

    private static void MakeParticle(string path, Shader shader, bool additive)
    {
        Material m = new Material(shader);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", additive
            ? (float)UnityEngine.Rendering.BlendMode.One
            : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        Save(path, m);
    }

    private static void Save(string path, Material m)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        AssetDatabase.CreateAsset(m, path);
    }
}
