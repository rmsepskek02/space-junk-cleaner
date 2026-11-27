using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

internal static class AndroidBuild
{
    public static void BuildApk()
    {
        string output = Environment.GetEnvironmentVariable("SPACE_JUNK_APK_PATH");
        if (string.IsNullOrWhiteSpace(output))
            output = Path.GetFullPath("Builds/Android/SpaceJunkCleaner.apk");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.Android
        });

        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Android build ended with {report.summary.result}.");
    }
}
