using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 9시간 전에 저장한 진행으로 시작하면 출시 기본 상한(8시간)만큼만 정산하고, 복귀 요약에 상한을 시간 단위로 알린다.
    /// 치운 잔해 수는 같은 저장을 CleanupOffline.Advance로 8시간 정산한 값과 같아야 한다.
    /// </summary>
    internal sealed class OfflineCapPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        private static CleanupSaveData NewSave(long savedAt)
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = true, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var run = new CleanupRun(seed, grid.Remaining);
            return CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, savedAt);
        }

        private static int ExpectedDebris(CleanupSaveData data, double seconds)
        {
            CleanupGrid grid = CleanupStage.Build(data.stage, data.layoutVersion);
            var run = new CleanupRun(data, grid.Remaining);
            Vector2Int cell = data.cell;
            return CleanupOffline.Advance(ref grid, run, new List<Vector2Int>(), ref cell, seconds).Debris;
        }

        [UnityTest]
        public IEnumerator NineHoursAwaySettlesEightHours()
        {
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            CleanupSaveData data = NewSave(now - 9L * 3600L * 1000L);
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data), "저장을 쓰지 못했다.");
            int expected = ExpectedDebris(data, CleanupBalance.OfflineCapSeconds);

            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, null);
            yield return null;

            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            Assert.IsNotNull(prototype, "CleanupPrototype이 만들어지지 않았다.");
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(prototype);
            Assert.IsTrue((bool)typeof(CleanupPrototype).GetField("settleCapped", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(prototype), "9시간 경과가 상한을 넘은 것으로 판정되지 않았다.");

            // 정산은 여러 프레임에 나눠 계산되고, 복귀 요약은 시작 화면이 사라진 뒤 열린다.
            float deadline = Time.realtimeSinceStartup + 120f;
            while (!hud.IsReturnSummaryOpen && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(hud.IsReturnSummaryOpen, "복귀 요약이 열리지 않았다.");

            object label = typeof(CleanupHud).GetField("returnDebris", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
            string text = (string)label.GetType().GetProperty("text").GetValue(label);
            Debug.Log($"[OFFLINE-CAP] summary='{text}' expectedDebris={expected}");
            Assert.AreEqual($"청소한 잔해 {CleanupNumber.Format(expected)}   (최대 8시간 정산)", text);
        }
    }
}
