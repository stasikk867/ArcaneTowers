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
}
