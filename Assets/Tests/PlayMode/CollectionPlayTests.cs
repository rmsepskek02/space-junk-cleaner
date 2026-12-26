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
    /// <summary>잔해 도감 창과 화면 그림 일치(12-26).</summary>
    internal sealed class CollectionPlayTests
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

        [UnityTest]
        public IEnumerator CountsWhatIsShownAndPaysFromWindow()
        {
            yield return Open();
            // 화면에 보인 그림과 도감이 세는 칸이 같다(5-4: 금성 태양전지판이 나오는 곳).
            var views = Get<Dictionary<Vector2Int, SpriteRenderer>>("debrisViews");
            var probe = new CleanupCollection();
            var probeCounts = new CleanupDebrisCounts();
            probe.Restore(null, probeCounts, 1);
            foreach (KeyValuePair<Vector2Int, SpriteRenderer> view in views)
            {
                Assert.IsTrue(Grid.TryGetDebris(view.Key, out CleanupGrid.Debris debris));
                int[] before = Enumerable.Range(0, CleanupCollection.All.Count).Select(probe.Count).ToArray();
                probeCounts.NoteCleared(Run, debris);
                int index = Enumerable.Range(0, CleanupCollection.All.Count).Single(i => probe.Count(i) != before[i]);
                Assert.AreEqual(view.Value.sprite, CleanupCollection.All[index].Art(), CleanupCollection.All[index].Id);
            }
            Assert.IsTrue(probe.IsRegistered(CleanupCollection.IndexOf("place.Debris_VenusPanel_01")));

            // 직접 치운 잔해가 세어진다.
            yield return Until(() => Run.Collection.RegisteredCount(CollectionGroup.Common) > 1, 20f);

            Assert.AreEqual(4, Run.Collection.RegisteredCount(CollectionGroup.Boss), "이긴 보스는 등록돼 있다.");
            Click("Mission button");
            hud.SelectMissionTab(MissionTab.Daily);
            Assert.IsFalse(Find("Collection button").activeInHierarchy, "업적 탭에만 보인다.");
            hud.SelectMissionTab(MissionTab.Achievement);
            Assert.IsTrue(Find("Collection button").activeInHierarchy);
            StringAssert.Contains("잔해 도감", Find("Collection button").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            Click("Collection button");
            Assert.IsTrue(hud.IsCollectionOpen);
            int boss = CleanupCollection.IndexOf("boss.4");
            Click("Collection cell " + boss);
            int fragments = Run.Wallet.Fragments;
            Click("Claim collection");
            Assert.AreEqual(fragments + 2, Run.Wallet.Fragments);
            Click("Claim collection");
            Assert.AreEqual(fragments + 2, Run.Wallet.Fragments, "한 번만 받는다.");
            Assert.AreEqual(1, Saved().collection.Single(line => line.id == "boss.4").claimed, "받으면 저장한다.");
            Click("Collection cell " + CleanupCollection.IndexOf("boss.9"));
            Click("Claim all collection");
            Assert.Greater(Run.Wallet.Fragments, fragments + 2);
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsFalse(hud.IsCollectionOpen);
            Assert.IsTrue(hud.IsMissionOpen, "뒤로 가면 임무 창이 남는다.");
            Assert.IsTrue(hud.CloseTopWindow());
        }
    }
}
