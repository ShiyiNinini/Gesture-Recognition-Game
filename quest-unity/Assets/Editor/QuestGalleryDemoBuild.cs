using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class QuestGalleryDemoBuild
{
    [InitializeOnLoadMethod]
    private static void WatchBuildRequest()
    {
        EditorApplication.update -= CheckBuildRequest;
        EditorApplication.update += CheckBuildRequest;
    }

    private static void CheckBuildRequest()
    {
        const string request = "Builds/gesture-fix-build.request";
        if (!File.Exists(request) || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
        File.Delete(request);
        try { Build(); }
        catch (System.Exception error)
        {
            File.WriteAllText("Builds/gallery-build-result.txt", "Failed: " + error);
            Debug.LogException(error);
        }
    }
    [MenuItem("FYP/Build Gallery Interaction Demo APK")]
    public static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new System.InvalidOperationException("Select the Android build profile first.");
        Directory.CreateDirectory("Builds");
        string localApk = Path.Combine(Path.GetTempPath(), "QuestGalleryDemo.apk");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/GestureDemo/QuestGalleryDemo.unity" },
            locationPathName = localApk,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        File.WriteAllText("Builds/gallery-build-result.txt", report.summary.result +
            " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.InvalidOperationException("Gallery APK build failed; inspect the Console.");
        using (var source = File.OpenRead(localApk))
        using (var destination = File.Create("Builds/QuestGalleryDemo.apk"))
            source.CopyTo(destination);
        Debug.Log("U21_DEMO_BUILD: " + Path.GetFullPath("Builds/QuestGalleryDemo.apk"));
    }
}
