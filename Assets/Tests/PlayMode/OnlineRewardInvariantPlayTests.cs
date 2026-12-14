using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 조작 없이 청소하는 동안 매 프레임 "청소 수 + 남은 잔해 = 스테이지 잔해 수"이고 같은 잔해를 두 번 치우지 않는다.
    /// </summary>
    internal sealed class OnlineRewardInvariantPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            sandbox.Exit();
        }

        [UnityTest]
        public IEnumerator CountsStayConsistentEveryFrame()
        {
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, null);
            yield return null;

            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            Assert.IsNotNull(prototype);
            const BindingFlags field = BindingFlags.NonPublic | BindingFlags.Instance;
            FieldInfo runField = typeof(CleanupPrototype).GetField("run", field);
            FieldInfo gridField = typeof(CleanupPrototype).GetField("grid", field);
            FieldInfo removedField = typeof(CleanupPrototype).GetField("removed", field);

            Time.timeScale = 4f;
            int frames = 0, stages = 0, cleared = 0, lastStage = 1;
            float end = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                var run = (CleanupRun)runField.GetValue(prototype);
                var grid = (CleanupGrid)gridField.GetValue(prototype);
                var removed = (List<Vector2Int>)removedField.GetValue(prototype);
                frames++;
                if (run.Stage != lastStage)
                {
                    stages++;
                    lastStage = run.Stage;
                }
                cleared = System.Math.Max(cleared, run.ClearedDebris);
                Assert.AreEqual(run.TotalDebris, run.ClearedDebris + grid.Remaining,
                    $"{frames}프레임({run.Info.Name}): 청소 수 + 남은 잔해가 스테이지 잔해 수와 다르다.");
                Assert.AreEqual(removed.Count, removed.Distinct().Count(), $"{frames}프레임: 같은 잔해를 두 번 치웠다.");
            }
            TestContext.WriteLine($"frames={frames} stages={stages} stage={lastStage} cleared={cleared}");
            Assert.Greater(cleared, 0, "청소가 진행되지 않았다.");
        }
    }
}
