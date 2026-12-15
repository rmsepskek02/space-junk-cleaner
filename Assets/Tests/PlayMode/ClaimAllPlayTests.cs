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
    /// <summary>임무 창 모두 받기와 잠긴 외형 미리보기(12-15).</summary>
    internal sealed class ClaimAllPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        private static IEnumerator Load(System.Action<CleanupRun, CleanupHud> ready)
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261215 };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, 3);
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            ready(prototype.QaRun, hud);
        }

        [UnityTest]
        public IEnumerator ClaimAllEmptiesGrowthAndAchievementTabs()
        {
            CleanupRun run = null;
            CleanupHud hud = null;
            yield return Load((r, h) => { run = r; hud = h; });
            run.Missions.Add(MissionStat.Debris, 1_000_000);
            typeof(CleanupHud).GetMethod("OpenMissions", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, null);
            hud.SelectMissionTab(MissionTab.Growth);
            yield return null;
            Assert.Greater(run.Missions.ClaimableCount(run), 0);
            Assert.IsTrue(hud.CanClaimAllMissions, "받을 것이 있으면 모두 받기를 누를 수 있다.");
            int chips = run.Chips;
            hud.ClaimAllMissions();
            yield return null;
            Assert.AreEqual(0, run.Missions.ClaimableCount(run));
            Assert.Greater(run.Chips + run.Parts, chips, "보상이 들어온다.");
            Assert.IsFalse(hud.CanClaimAllMissions, "다 받으면 버튼이 꺼진다.");

            hud.SelectMissionTab(MissionTab.Achievement);
            yield return null;
            Assert.Greater(run.Achievements.ClaimableCount(run), 1);
            Assert.IsTrue(hud.CanClaimAllMissions);
            int cells = run.Wallet.Cells;
            hud.ClaimAllMissions();
            yield return null;
            Assert.AreEqual(0, run.Achievements.ClaimableCount(run));
            Assert.Greater(run.Wallet.Cells + run.Wallet.Fragments, cells);
            Assert.IsFalse(hud.CanClaimAllMissions);
        }

        [UnityTest]
        public IEnumerator LockedCosmeticPreviewsWithoutWearing()
        {
            CleanupRun run = null;
            CleanupHud hud = null;
            yield return Load((r, h) => { run = r; hud = h; });
            hud.OpenWardrobeTab();
            yield return null;
            CosmeticItem locked = CleanupCosmetics.Of(CosmeticKind.Color).First(item => !run.Wardrobe.Owns(item, run.BestStage));
            CosmeticItem worn = run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage);
            int version = run.Wardrobe.Version;
            hud.TapWardrobe(locked);
            yield return null;
            Assert.IsTrue(hud.WardrobePreviewing, "잠긴 외형도 미리보기에 입혀 본다.");
            Assert.AreEqual(worn, run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage), "실제 착용은 그대로");
            Assert.AreEqual(version, run.Wardrobe.Version, "저장할 변화가 없다.");

            hud.TapWardrobe(worn);
            yield return null;
            Assert.IsFalse(hud.WardrobePreviewing, "가진 외형을 고르면 미리보기가 끝난다.");
        }
    }
}
