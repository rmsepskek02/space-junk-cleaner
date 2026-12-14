using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// PlayMode 테스트 동안 사용자 저장을 임시 폴더로 옮겨 두고, 끝나면 테스트가 만든 저장을 지운 뒤 원래대로 되돌린다.
    /// 루트 저장 파일(이전 형식)과 계정별 저장 폴더(accounts/guest, accounts/google-…)를 모두 다룬다.
    /// </summary>
    internal sealed class SaveSandbox
    {
        private static readonly string[] RootFiles =
            { "cleanup-progress.json", "cleanup-progress.json.bak", "cleanup-progress.json.tmp" };
        private const string AccountsFolder = "accounts";

        private readonly string backup;
        private readonly List<string> movedFiles = new();
        private bool movedAccounts;

        private SaveSandbox(string backup) => this.backup = backup;

        private static string Data => Application.persistentDataPath;

        public static SaveSandbox Enter()
        {
            var sandbox = new SaveSandbox(Path.Combine(Path.GetTempPath(), "sjc-test-save-" + System.Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(sandbox.backup);
            foreach (string name in RootFiles)
            {
                string source = Path.Combine(Data, name);
                if (!File.Exists(source))
                    continue;
                File.Move(source, Path.Combine(sandbox.backup, name));
                sandbox.movedFiles.Add(name);
            }
            string accounts = Path.Combine(Data, AccountsFolder);
            if (Directory.Exists(accounts))
            {
                Directory.Move(accounts, Path.Combine(sandbox.backup, AccountsFolder));
                sandbox.movedAccounts = true;
            }
            return sandbox;
        }

        public void Exit()
        {
            // 게임 객체가 남아 있으면 이후에 저장할 수 있으므로 먼저 없앤다.
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            if (prototype)
                Object.DestroyImmediate(prototype.gameObject);
            foreach (string name in RootFiles)
            {
                string path = Path.Combine(Data, name);
                if (File.Exists(path))
                    File.Delete(path);
            }
            string accounts = Path.Combine(Data, AccountsFolder);
            if (Directory.Exists(accounts))
                Directory.Delete(accounts, true);
            foreach (string name in movedFiles)
                File.Move(Path.Combine(backup, name), Path.Combine(Data, name));
            if (movedAccounts)
                Directory.Move(Path.Combine(backup, AccountsFolder), accounts);
            Directory.Delete(backup, true);
        }
    }
}
