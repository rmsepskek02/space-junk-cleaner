using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>보스 도전 진행: 원래 청소를 세워 두고 싸운 뒤 되돌아온다(12-26).</summary>
    internal sealed class BossChallengePlayTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private SaveSandbox sandbox;
        private CleanupPrototype game;
        private CleanupHud hud;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            sandbox.Exit();
        }

        private T Get<T>(string name) => (T)typeof(CleanupPrototype).GetField(name, Private).GetValue(game);
        private void Set(string name, object value) => typeof(CleanupPrototype).GetField(name, Private).SetValue(game, value);
        private CleanupRun Run => Get<CleanupRun>("run");
        private CleanupRun Challenge => Get<CleanupRun>("challenge");
        private CleanupGrid Grid => Get<CleanupGrid>("grid");

        private static GameObject Find(string name) =>
            Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(rect => rect.name == name).gameObject;

        private static void Click(string name) => Find(name).GetComponent<Button>().onClick.Invoke();

        private static CleanupSaveData Saved() => new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Load();

        private IEnumerator Open()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261226 };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, 22);
            // 원래 청소의 잔해를 몇 발에 부술 만큼의 공격력.
            data.upgrades = new[] { 3000, 0, 0, 0 };
            data.dailyDay = 0;
            data.challengeDay = CleanupDaily.DayOf(System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            data.dailyDay = data.challengeDay;
            data.weeklyWeek = CleanupDaily.WeekOf(data.dailyDay);
            data.challengeChapter = 4;
            data.challengeRule = (int)ChallengeRule.Rampage;
            data.savedAtUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60_000;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            yield return null;
            game = Object.FindFirstObjectByType<CleanupPrototype>();
            hud = Get<CleanupHud>("hud");
            float limit = Time.realtimeSinceStartup + 10f;
            while (Get<CleanupSplash>("splash") && Time.realtimeSinceStartup < limit)
                yield return null;
            hud.HideHint();
        }

        private IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.IsTrue(done(), "시간 안에 끝나지 않았다.");
        }

        [UnityTest]
        public IEnumerator WinPaysOnceAndHomeStageContinues()
        {
            yield return Open();
            yield return new WaitForSeconds(1.5f);
            Click("Challenge button");
            Assert.IsTrue(hud.IsChallengeOpen);
            Assert.IsTrue(hud.IsWindowOpen);
            Canvas.ForceUpdateCanvases();

            Click("Start challenge Hard");
            Assert.IsNotNull(Challenge);
            Assert.IsFalse(hud.IsChallengeOpen);
            // 넘어가던 스테이지는 시작할 때 마무리되므로 시작한 뒤의 값을 기준으로 삼는다.
            int stage = Run.Stage, cleared = Run.ClearedDebris, total = Run.TotalDebris, chips = Run.RunChips;
            double scrap = Run.Scrap;
            int parts = Run.Parts, fragments = Run.Wallet.Fragments, kills = Run.Missions.Stats.Sum(), weekly = Run.Daily.WeeklyStatValue(DailyStat.BossKills);
            Assert.AreEqual(3, Run.Daily.ChallengeRewardsLeft);
            Assert.IsTrue(Grid.HasBoss);
            Click("Return");
            Assert.IsFalse(hud.IsReturnConfirmOpen, "도전 중에는 귀환하지 않는다.");
            yield return Until(() => Get<bool>("bossEngaged"), 15f);
            yield return new WaitForSeconds(0.8f);

            CleanupSaveData saved = Saved();
            Assert.AreEqual(stage, saved.stage, "도전 중에도 원래 스테이지를 저장한다.");
            Assert.AreEqual(cleared, saved.removed.Length);

            // 보스를 거의 다 깎아 마지막 한 발로 이긴다.
            foreach (Vector2Int part in Grid.BossParts.ToArray())
                Grid.TryHit(part, Grid.BossHealth * (1d - 1e-6), out _, out _, out _);
            yield return Until(() => Run.Daily.ChallengeWins == 1, 20f);
            Assert.AreEqual(parts + 3, Run.Parts);
            Assert.AreEqual(fragments + 6, Run.Wallet.Fragments);
            yield return new WaitForSeconds(0.4f);
            yield return Until(() => Challenge == null, 10f);
            Assert.AreEqual(stage, Run.Stage);
            Assert.AreEqual(cleared, Run.ClearedDebris);
            Assert.AreEqual(total, Run.TotalDebris);
            Assert.AreEqual(scrap, Run.Scrap);
            Assert.AreEqual(chips, Run.RunChips);
            Assert.AreEqual(kills, Run.Missions.Stats.Sum(), "임무 기록에 세지 않는다.");
            Assert.AreEqual(weekly, Run.Daily.WeeklyStatValue(DailyStat.BossKills));
            Assert.AreEqual(parts + 3, Run.Parts, "보상은 한 번만 준다.");
            Assert.AreEqual(total - cleared, Grid.Remaining, "치우던 자리에서 이어진다.");
            Assert.IsFalse(hud.BossBarShowing);
            yield return Until(() => Run.ClearedDebris > cleared || Run.Stage != stage, 15f);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LosingQuittingAndLeavingReturnHome()
        {
            yield return Open();
            yield return new WaitForSeconds(1f);

            // 지면 보상 없이 돌아온다. 반복 청소로 떨어지지 않는다.
            Click("Challenge button");
            Click("Start challenge Easy");
            int stage = Run.Stage, parts = Run.Parts;
            yield return Until(() => Get<bool>("bossEngaged"), 15f);
            Set("bossTime", 1000f);
            yield return Until(() => Challenge == null, 10f);
            Assert.AreEqual(stage, Run.Stage);
            Assert.IsFalse(Run.Farming);
            Assert.AreEqual(parts, Run.Parts);
            Assert.AreEqual(3, Run.Daily.ChallengeRewardsLeft, "져도 보상 횟수는 줄지 않는다.");

            // 싸우는 중에는 새로 시작할 수 없고, 뒤로 가기는 창만 닫는다.
            Click("Challenge button");
            Click("Start challenge Easy");
            Click("Challenge button");
            Assert.IsTrue(Find("Quit challenge").activeInHierarchy);
            Assert.IsFalse(Find("Start challenge Easy").GetComponent<Button>().interactable);
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsNotNull(Challenge);
            Click("Quit challenge");
            Assert.IsNull(Challenge);

            // 앱을 나가면 원래 진행을 저장한다.
            Click("Challenge button");
            Click("Start challenge Easy");
            stage = Run.Stage;
            int cleared = Run.ClearedDebris;
            yield return null;
            game.SendMessage("OnApplicationPause", true);
            Assert.IsNull(Challenge);
            CleanupSaveData saved = Saved();
            Assert.AreEqual(stage, saved.stage);
            Assert.AreEqual(cleared, saved.removed.Length);
            Assert.AreEqual(0, saved.challengeWins);
            game.SendMessage("OnApplicationPause", false);
            yield return null;
            hud.CloseTopWindow();

            // 보상을 다 받은 뒤에도 도전할 수 있고, 이겨도 보상은 늘지 않는다.
            while (Run.Daily.TakeChallengeReward()) { }
            Click("Challenge button");
            Assert.IsTrue(Find("Start challenge Easy").GetComponent<Button>().interactable);
            Click("Start challenge Easy");
            Assert.IsNotNull(Challenge);
            parts = Run.Parts;
            int fragments = Run.Wallet.Fragments;
            yield return Until(() => Get<bool>("bossEngaged"), 15f);
            foreach (Vector2Int part in Grid.BossParts.ToArray())
                Grid.TryHit(part, Grid.BossHealth * (1d - 1e-6), out _, out _, out _);
            yield return Until(() => Challenge == null, 20f);
            Assert.AreEqual(parts, Run.Parts);
            Assert.AreEqual(fragments, Run.Wallet.Fragments);
        }
    }
}
