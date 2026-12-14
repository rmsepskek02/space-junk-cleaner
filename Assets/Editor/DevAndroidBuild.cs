using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

/// <summary>
/// 실기기 QA용 개발 빌드 APK(12-14). Development Build라 QA 패널과 개발용 외형 받기가 켜진다.
/// 명령줄: Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod DevAndroidBuild.BuildDevApk
/// 출력 경로는 SPACE_JUNK_DEV_APK_PATH(없으면 Builds/Android/SpaceJunkCleaner-dev.apk). 설치는 adb install -r 경로.
/// 출시용 빌드는 AndroidBuild.BuildApk를 쓴다.
/// </summary>
internal static class DevAndroidBuild
{
    [MenuItem("Space Junk Cleaner/개발용 APK 빌드", priority = 20)]
    public static void BuildDevApk()
    {
        string output = Environment.GetEnvironmentVariable("SPACE_JUNK_DEV_APK_PATH");
        if (string.IsNullOrWhiteSpace(output))
            output = Path.GetFullPath("Builds/Android/SpaceJunkCleaner-dev.apk");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.Development
        });

        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Development Android build ended with {report.summary.result}.");
    }
}
