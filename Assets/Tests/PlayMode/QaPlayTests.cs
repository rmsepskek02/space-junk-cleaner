using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>개발 빌드 QA 패널(12-14). Main 씬에서 스테이지 이동과 저장 시각 되감기가 실제 진행에 적용된다.</summary>
    internal sealed class QaPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        [UnityTest]
        public IEnumerator JumpAndRewindApplyToTheRunningGame()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = true, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));

            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            Assert.IsTrue(CleanupQa.Enabled, "에디터는 개발 빌드로 본다.");
            Assert.IsNotNull(GameObject.Find("QA hold"), "개발 빌드에는 길게 누를 자리가 있다.");
            hud.OpenQa();
            Assert.IsTrue(hud.IsQaOpen);
            hud.CloseQa();

            prototype.QaJump(61);
            yield return null;
            Assert.AreEqual(61, prototype.QaRun.Stage);
            Assert.AreEqual("해왕성", prototype.QaRun.Info.ChapterName);

            prototype.QaStrengthen();
            yield return null;
            Assert.AreEqual(61, prototype.QaRun.Stage, "강화는 스테이지를 바꾸지 않는다.");
            Assert.Greater(prototype.QaRun.Upgrades.Level(UpgradeKind.Attack), 0);

            prototype.QaRewind(1d);
            float until = Time.realtimeSinceStartup + 20f;
            while (!hud.IsReturnSummaryOpen && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsTrue(hud.IsReturnSummaryOpen, "1시간 되감기 뒤 복귀 요약이 열린다.");
        }
    }
}
