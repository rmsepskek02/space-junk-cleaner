using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// Main 씬이 새 게임으로 시작해 조작 없이 청소를 진행하는지 본다. 오류 로그가 찍히면 테스트 프레임워크가 실패로 처리한다.
    /// 실행 전 저장 파일을 옮겨 두고 끝나면 되돌려 사용자 저장을 건드리지 않는다.
    /// </summary>
    internal sealed class MainSceneSmokeTests
    {
        private static readonly string[] SaveFiles =
            { "cleanup-progress.json", "cleanup-progress.json.bak", "cleanup-progress.json.tmp" };

        private string backupDirectory;
        private readonly List<string> movedFiles = new();

        [SetUp]
        public void MoveSaveAside()
        {
            backupDirectory = Path.Combine(Path.GetTempPath(), "sjc-test-save-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(backupDirectory);
            movedFiles.Clear();
            foreach (string name in SaveFiles)
            {
                string source = Path.Combine(Application.persistentDataPath, name);
                if (!File.Exists(source))
                    continue;
                File.Move(source, Path.Combine(backupDirectory, name));
                movedFiles.Add(name);
            }
        }

        [TearDown]
        public void RestoreSave()
        {
            // 게임 객체가 남아 있으면 이후에 저장할 수 있으므로 먼저 없앤다.
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            if (prototype)
                Object.DestroyImmediate(prototype.gameObject);
            foreach (string name in SaveFiles)
            {
                string path = Path.Combine(Application.persistentDataPath, name);
                if (File.Exists(path))
                    File.Delete(path);
            }
            foreach (string name in movedFiles)
                File.Move(Path.Combine(backupDirectory, name), Path.Combine(Application.persistentDataPath, name));
            Directory.Delete(backupDirectory, true);
        }

        [UnityTest]
        public IEnumerator NewGameCleansWithoutInput()
        {
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            // 실제 앱은 첫 씬을 연 뒤 RuntimeInitializeOnLoadMethod가 게임 객체를 만든다.
            // 테스트 실행기는 첫 씬이 테스트 씬이라 같은 초기화 함수를 직접 부른다.
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, null);
            yield return null;
            yield return null;

            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            Assert.IsNotNull(prototype, "CleanupPrototype이 만들어지지 않았다.");
            FieldInfo runField = typeof(CleanupPrototype).GetField("run", BindingFlags.NonPublic | BindingFlags.Instance);
            var run = (CleanupRun)runField.GetValue(prototype);
            Assert.AreEqual(1, run.Stage, "새 게임이 1-1에서 시작하지 않았다.");
            int clearedAtStart = run.ClearedDebris;
            double scrapAtStart = run.Scrap;

            yield return new WaitForSeconds(10f);

            run = (CleanupRun)runField.GetValue(prototype);
            Assert.Greater(run.ClearedDebris, clearedAtStart, "10초 동안 잔해를 치우지 않았다.");
            Assert.Greater(run.Scrap, scrapAtStart, "10초 동안 고철이 늘지 않았다.");
        }
    }
}
