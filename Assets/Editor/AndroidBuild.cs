using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

internal static class AndroidBuild
{
    [MenuItem("Tools/Android/Build Alpha IAP AAB")]
    public static void BuildAlphaIapFromMenu()
    {
        string output = EditorUtility.SaveFilePanel("Build Alpha IAP AAB", "Builds/Android",
            "SpaceJunkCleaner-alpha-iap", "aab");
        if (!string.IsNullOrEmpty(output))
            BuildAlphaIap(output);
    }

    public static void BuildAlphaIapBundle()
    {
        string output = Environment.GetEnvironmentVariable("SPACE_JUNK_ALPHA_AAB_PATH");
        BuildAlphaIap(string.IsNullOrWhiteSpace(output) ? "Builds/Android/SpaceJunkCleaner-alpha-iap.aab" : output);
    }

    private static void BuildAlphaIap(string output)
    {
        if (PlayerSettings.Android.bundleVersionCode < 2)
            throw new BuildFailedException("An Alpha IAP bundle requires Android version code 2 or higher.");

        bool previousBundle = EditorUserBuildSettings.buildAppBundle;
        bool previousExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        try
        {
            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            BuildAndroid(output, new[] { "SPACE_JUNK_IAP_TEST" });
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = previousExport;
        }
    }

    public static void BuildApk()
    {
        string output = Environment.GetEnvironmentVariable("SPACE_JUNK_APK_PATH");
        if (string.IsNullOrWhiteSpace(output))
            output = Path.GetFullPath("Builds/Android/SpaceJunkCleaner.apk");

        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        BuildAndroid(output, Array.Empty<string>());
    }

    private static void BuildAndroid(string output, string[] extraDefines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.Android,
            extraScriptingDefines = extraDefines
        });

        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Android build ended with {report.summary.result}.");
    }
}
