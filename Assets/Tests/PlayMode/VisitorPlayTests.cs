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
    /// <summary>떠돌이 손님이 지나가는 화면과 도감 연결(12-26).</summary>
    internal sealed class VisitorPlayTests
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
        private CleanupRun Run => Get<CleanupRun>("run");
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
            CleanupQa.JumpTo(data, 24);
            // 원래 청소의 잔해를 몇 발에 부술 만큼의 공격력.
            data.upgrades = new[] { 100_000, 20, 20, 0 };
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

        private bool Showing => Get<float>("visitorAge") >= 0f;

        [UnityTest]
        public IEnumerator VisitorPassesWhileCleaningContinues()
        {
            yield return Open();
            Assert.IsFalse(Showing);
            Run.Visitors.NoteAway(CleanupVisitors.WaitAfterAway);
            // 창이 열려 있으면 닫힐 때까지 기다린다.
            Click("Mission button");
            yield return null;
            yield return null;
            Assert.IsFalse(Showing);
            Assert.IsTrue(hud.CloseTopWindow());
            yield return Until(() => Showing, 15f);
            Assert.IsTrue(hud.IsVisitorShowing);
            int first = CleanupCollection.IndexOf(CleanupVisitors.All[0].Id);
            int met = Enumerable.Range(0, 6).Single(i => Run.Visitors.Meetings(i) == 1);
            Assert.AreEqual(1, Saved().debrisCounts.Single(line => line.id == CleanupVisitors.All[met].Id).count, "나타나는 순간 저장한다.");
            var view = GameObject.Find("Visitor").GetComponent<SpriteRenderer>();
            Assert.AreEqual(CleanupArt.Visitor(met), view.sprite);
            StringAssert.Contains("이야기 1 / 3", Find("Visitor card").GetComponentsInChildren<TMPro.TextMeshProUGUI>()[0].text);

            // 머무는 동안 화면 안 위쪽에 있고 청소는 이어진다.
            long cleaned = (long)Run.Missions.Stat(MissionStat.Debris);
            yield return Until(() => Get<float>("visitorAge") > 3f, 10f);
            Vector3 spot = Camera.main.WorldToViewportPoint(view.transform.position);
            Assert.That(spot.x, Is.InRange(0.1f, 0.9f));
            Assert.That(spot.y, Is.InRange(0.5f, 0.95f));
            yield return Until(() => !Showing, 15f);
            Assert.Greater((long)Run.Missions.Stat(MissionStat.Debris), cleaned);
            Assert.IsFalse(view.enabled);
            Assert.IsFalse(Run.Visitors.Ready);

            // 끝까지 보면 문양을 얻고 도감에서 이야기를 다시 읽는다.
            while (!Run.Visitors.Finished(met))
                Run.DebrisCounts.Note(CleanupVisitors.All[met].Id);
            hud.OpenCollection();
            Click("Collection cell " + (first + met));
            string stories = Find("Collection detail").GetComponentsInChildren<TMPro.TextMeshProUGUI>()[1].text;
            Assert.AreEqual(3, stories.Split('\n').Length);
            int fragments = Run.Wallet.Fragments;
            Click("Claim collection");
            Assert.AreEqual(fragments + 17, Run.Wallet.Fragments);
            hud.CloseCollection();
        }

        [UnityTest]
        public IEnumerator VisitorLeavesWhenBossFightStarts()
        {
            yield return Open();
            Run.Visitors.NoteAway(CleanupVisitors.WaitAfterAway);
            yield return Until(() => Showing, 15f);
            game.QaJump(25);
            yield return null;
            Assert.IsTrue(Run.InBossFight);
            Assert.IsFalse(Showing, "진행을 새로 읽으면 앞 손님을 치운다.");
            Run.Visitors.NoteAway(CleanupVisitors.WaitAfterAway);
            float limit = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < limit && Run.InBossFight)
            {
                Assert.IsFalse(Showing, "보스전에는 나오지 않는다.");
                yield return null;
            }
        }
    }
}
