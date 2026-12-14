using System.Collections;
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
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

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
