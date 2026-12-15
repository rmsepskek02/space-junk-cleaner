using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>목적지 보스 전용 패턴 1단계(12-15)를 화면 진행으로 확인한다: 첫 만남 설명, 장벽, 반사 파편, 폭주.</summary>
    internal sealed class BossPatternPlayTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            sandbox.Exit();
        }

        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);

        /// <summary>stage(보스 스테이지)에서 시작한다. 보스를 레이저 약 20발에 잡을 공격력의 1/divide로 싸운다.</summary>
        private static IEnumerator Start(int stage, int divide)
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = false, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, stage);
            CleanupQa.Strengthen(data);
            data.upgrades[(int)UpgradeKind.Attack] = Mathf.Max(1, data.upgrades[(int)UpgradeKind.Attack] / divide);
            data.hintsSeen = ~0;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            foreach (CleanupSplash splash in Object.FindObjectsByType<CleanupSplash>(FindObjectsSortMode.None))
                splash.Skip();
            yield return null;
            Time.timeScale = 8f;
        }

        /// <summary>보스전 경과 시간이 seconds가 될 때까지(최대 realSeconds 실제 초) 기다린다.</summary>
        private static IEnumerator WaitBossTime(CleanupPrototype prototype, float seconds, float realSeconds = 40f)
        {
            float until = Time.realtimeSinceStartup + realSeconds;
            while (Time.realtimeSinceStartup < until &&
                   !(Field<bool>(prototype, "bossEngaged") && Field<float>(prototype, "bossTime") >= seconds))
                yield return null;
            Assert.IsTrue(Field<bool>(prototype, "bossEngaged"), "보스 도전이 시작되지 않았다.");
            Assert.GreaterOrEqual(Field<float>(prototype, "bossTime"), seconds, "보스전 시간이 흐르지 않았다.");
        }

        [UnityTest]
        public IEnumerator MoonMinerRaisesBarriers()
        {
            yield return Start(20, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("암석 장벽:", hud.ExplainText, "처음 만나면 설명이 뜬다.");
            yield return WaitBossTime(prototype, CleanupBoss.LandingTime(BossKind.Barrier, 1) + 0.2f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.Greater(grid.BarrierCount, 0, "첫 장벽이 서지 않았다.");
        }

        [UnityTest]
        public IEnumerator VenusModuleReflectsFragments()
        {
            yield return Start(25, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("반사막:", hud.ExplainText);
            yield return WaitBossTime(prototype, CleanupBoss.ReflectPeriod - 0.1f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.Greater(grid.FragmentCount, 0, "반사막 동안 맞혔는데 파편이 생기지 않았다.");
        }

        [UnityTest]
        public IEnumerator MercurySatelliteRampagesInLastTwentySeconds()
        {
            yield return Start(30, 12);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            yield return WaitBossTime(prototype, CleanupBoss.TimeLimit - CleanupBoss.RampageSeconds - 1f, 60f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.IsFalse(Field<bool>(prototype, "rampageShown"));
            yield return WaitBossTime(prototype, CleanupBoss.TimeLimit - CleanupBoss.RampageSeconds + 0.5f);
            Assert.IsTrue(Field<bool>(prototype, "rampageShown"), "남은 20초에 폭주하지 않았다.");
        }
    }
}
