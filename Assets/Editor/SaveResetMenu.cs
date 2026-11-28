using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SpaceJunkCleaner.Editor
{
    /// <summary>
    /// 테스트용 저장 초기화 메뉴. Editor 전용이라 게임 빌드에는 들어가지 않는다.
    /// CleanupSave는 본 파일이 없으면 .bak에서 복원하므로 관련 파일을 모두 지운다.
    /// </summary>
    internal static class SaveResetMenu
    {
        private const string Menu = "Space Junk Cleaner/";
        private const string SaveFile = "cleanup-progress.json";
        private static readonly string[] Suffixes = { "", ".bak", ".tmp" };

        [MenuItem(Menu + "저장 초기화 (Editor)", priority = 1)]
        private static void ResetEditorSave()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("저장 초기화", "Play 모드를 끈 뒤 실행하세요.\nPlay 모드를 끝낼 때 진행 상황이 다시 저장됩니다.", "확인");
                return;
            }

            if (!EditorUtility.DisplayDialog("저장 초기화", "Editor의 진행 상황(고철, 레이저 레벨, 청소한 잔해)을 모두 지웁니다.", "지우기", "취소"))
                return;

            int deleted = DeleteEditorSave(Application.persistentDataPath);
            string message = deleted > 0
                ? $"저장 파일 {deleted}개를 지웠습니다. 다음 Play부터 처음 상태로 시작합니다."
                : "지울 저장 파일이 없습니다. 이미 처음 상태입니다.";
            Debug.Log($"[SaveReset] {message} ({Application.persistentDataPath})");
            EditorUtility.DisplayDialog("저장 초기화", message, "확인");
        }

        /// <summary>지정한 폴더의 저장 파일과 백업, 임시 파일을 지우고 지운 개수를 돌려준다.</summary>
        internal static int DeleteEditorSave(string directory)
        {
            int deleted = 0;
            foreach (string suffix in Suffixes)
            {
                string file = Path.Combine(directory, SaveFile + suffix);
                if (!File.Exists(file))
                    continue;
                File.Delete(file);
                deleted++;
            }
            return deleted;
        }

        [MenuItem(Menu + "저장 초기화 (연결된 Android 기기)", priority = 2)]
        private static void ResetAndroidSave()
        {
            string package = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            string adb = FindAdb();
            if (adb == null)
            {
                EditorUtility.DisplayDialog("저장 초기화", "adb를 찾지 못했습니다.\nEdit > Preferences > External Tools에서 Android SDK 경로를 확인하세요.", "확인");
                return;
            }

            if (!EditorUtility.DisplayDialog("저장 초기화", $"연결된 Android 기기에서 {package}의 앱 데이터를 모두 지웁니다.", "지우기", "취소"))
                return;

            (int exitCode, string output) = RunAdb(adb, $"shell pm clear {package}");
            bool success = exitCode == 0 && output.Contains("Success");
            string message = success
                ? "기기의 앱 데이터를 지웠습니다. 앱을 다시 실행하면 처음 상태로 시작합니다."
                : $"초기화하지 못했습니다. 기기 연결과 USB 디버깅 허용을 확인하세요.\n\n{output}";
            Debug.Log($"[SaveReset] adb pm clear {package}: {output}");
            EditorUtility.DisplayDialog("저장 초기화", message, "확인");
        }

        [MenuItem(Menu + "저장 폴더 열기", priority = 20)]
        private static void OpenSaveFolder()
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }

        private static string FindAdb()
        {
            string executable = Application.platform == RuntimePlatform.WindowsEditor ? "adb.exe" : "adb";
            string sdk = null;
#if UNITY_ANDROID
            sdk = UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath;
#endif
            if (string.IsNullOrEmpty(sdk))
                sdk = System.Environment.GetEnvironmentVariable("ANDROID_HOME");
            if (string.IsNullOrEmpty(sdk))
                return null;
            string adb = Path.Combine(sdk, "platform-tools", executable);
            return File.Exists(adb) ? adb : null;
        }

        private static (int, string) RunAdb(string adb, string arguments)
        {
            var info = new ProcessStartInfo(adb, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using Process process = Process.Start(info);
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            if (!process.WaitForExit(15000))
            {
                process.Kill();
                return (-1, "adb가 15초 안에 응답하지 않았습니다.");
            }
            return (process.ExitCode, output.Trim());
        }
    }
}
