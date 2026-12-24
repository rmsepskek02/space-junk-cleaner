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

        private static string HudText(CleanupHud hud, string field) =>
            ((TMPro.TextMeshProUGUI)typeof(CleanupHud).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud)).text;

        private static void Call(object target, string method, params object[] arguments) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, arguments);

        [UnityTest]
        public IEnumerator CosmeticPresetShowsTheWornNameAgain()
        {
            CleanupRun run = null;
            CleanupHud hud = null;
            yield return Load((r, h) => { run = r; hud = h; });
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            hud.OpenWardrobeTab();
            yield return null;
            CosmeticItem worn = run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage);
            CosmeticItem locked = CleanupCosmetics.Of(CosmeticKind.Color).First(item => !run.Wardrobe.Owns(item, run.BestStage));

            hud.TapWardrobe(locked);
            Call(prototype, "ApplyCosmeticPreset", 0);
            yield return null;
            Assert.AreEqual(locked.Name, HudText(hud, "wardrobeName"), "빈 프리셋이면 고른 칸을 그대로 둔다.");

            Assert.IsTrue(run.SaveCosmeticPreset(0));
            Call(prototype, "ApplyCosmeticPreset", 0);
            yield return null;
            Assert.AreEqual(worn.Name, HudText(hud, "wardrobeName"));
            Assert.AreEqual("착용 중", HudText(hud, "wardrobeHow"));
            Assert.IsFalse(hud.WardrobePreviewing);
        }

        [UnityTest]
        public IEnumerator LoadingAnotherProgressRedrawsTheOpenWardrobe()
        {
            CleanupRun run = null;
            CleanupHud hud = null;
            yield return Load((r, h) => { run = r; hud = h; });
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            hud.OpenWardrobeTab();
            yield return null;
            string empty = HudText(hud, "wardrobeWallet");
            var rich = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 1, energyCells = 30, cosmeticFragments = 80 };
            rich.savedAtUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var richRun = new CleanupRun(rich, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(richRun, grid, new List<Vector2Int>(), richRun.Info.StartCell, rich.savedAtUtcMs);
            Call(prototype, "LoadAccountProgress", data);
            yield return null;
            yield return null;
            Assert.AreEqual(30, prototype.QaRun.Wallet.Cells);
            StringAssert.Contains("30", HudText(hud, "wardrobeWallet"));
            Assert.AreNotEqual(empty, HudText(hud, "wardrobeWallet"));
        }

        [UnityTest]
        public IEnumerator FullCutterSweepsBehindTheRobot()
        {
            yield return Load((_, _) => { });
            var effects = Object.FindFirstObjectByType<CleanupEffects>();
            Vector3 center = new(50f, 50f, 0f);
            foreach (bool full in new[] { false, true })
            {
                effects.PlayCutter(center, Vector3.up, Color.white, 0.4f, full);
                bool behind = false;
                for (float time = 0f; time < 0.35f; time += Time.deltaTime)
                {
                    yield return null;
                    behind |= effects.GetComponentsInChildren<SpriteRenderer>()
                        .Any(view => view.name == "Fx Saw" && (view.transform.position - center).magnitude < 3f && view.transform.position.y < center.y - 0.5f);
                }
                Assert.AreEqual(full, behind, full ? "둘레 베기는 로봇 뒤까지 돈다." : "기본 베기는 앞쪽만 지난다.");
                yield return new WaitForSeconds(0.3f);
            }
        }
    }
}
