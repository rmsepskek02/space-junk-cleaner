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

        ConfigureGradleProxyFromJavaToolOptions();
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

    // Cloud containers route HTTPS through a proxy described only in JAVA_TOOL_OPTIONS,
    // which Unity's Gradle launch does not pick up. Mirror it into ~/.gradle/gradle.properties.
    // No-op when JAVA_TOOL_OPTIONS has no proxy (e.g. a local PC).
    private static void ConfigureGradleProxyFromJavaToolOptions()
    {
        const string begin = "# >>> AndroidBuild proxy (auto) >>>";
        const string end = "# <<< AndroidBuild proxy (auto) <<<";
        string[] keys = { "https.proxyHost", "https.proxyPort", "javax.net.ssl.trustStore", "javax.net.ssl.trustStoreType" };

        string options = Environment.GetEnvironmentVariable("JAVA_TOOL_OPTIONS") ?? string.Empty;
        var props = options.Split(' ')
            .Where(token => token.StartsWith("-D") && token.Contains("="))
            .Select(token => token.Substring(2).Split(new[] { '=' }, 2))
            .Where(pair => keys.Contains(pair[0]))
            .ToDictionary(pair => pair[0], pair => pair[1]);
        if (!props.ContainsKey("https.proxyHost"))
            return;

        string home = Environment.GetEnvironmentVariable("GRADLE_USER_HOME");
        if (string.IsNullOrWhiteSpace(home))
            home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gradle");
        Directory.CreateDirectory(home);
        string file = Path.Combine(home, "gradle.properties");

        string existing = File.Exists(file) ? File.ReadAllText(file) : string.Empty;
        int start = existing.IndexOf(begin, StringComparison.Ordinal);
        int stop = existing.IndexOf(end, StringComparison.Ordinal);
        if (start >= 0 && stop > start)
            existing = existing.Remove(start, stop + end.Length - start);

        var block = new System.Text.StringBuilder();
        block.AppendLine(begin);
        foreach (var pair in props)
            block.AppendLine($"systemProp.{pair.Key}={pair.Value}");
        block.AppendLine("systemProp.http.nonProxyHosts=localhost|127.0.0.1");
        block.AppendLine("systemProp.jdk.http.auth.tunneling.disabledSchemes=");
        block.AppendLine(end);

        File.WriteAllText(file, existing.TrimEnd() + (existing.Trim().Length > 0 ? "\n" : "") + block);
    }
}
