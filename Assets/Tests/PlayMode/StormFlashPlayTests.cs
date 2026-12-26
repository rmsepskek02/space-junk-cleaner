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
    /// <summary>낙뢰 폭풍은 공격 속도가 높아도 번개 묶음을 0.7초보다 자주 보이지 않는다. 공격은 그 사이에도 이어진다.</summary>
    internal sealed class StormFlashPlayTests
    {
        private const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        [UnityTest]
        public IEnumerator FastStormKeepsBoltsApart()
        {
            const int stage = 22;
            // 잔해가 금방 사라지지 않게 공격력은 낮추고 공격 속도만 높인다.
            var data = new CleanupSaveData
            {
                version = CleanupSave.Version, layoutVersion = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(stage)),
                StageIndex = stage, BestIndex = stage, RunClearedIndex = stage - 1, drawSeed = 7,
                removed = new Vector2Int[0], upgrades = new[] { 0, 200, 0, 0 }, research = new int[CleanupResearch.Count],
                savedAtUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60_000L, hintsSeen = ~0,
                auxiliary = new[] { CleanupWeapon.Storm, CleanupWeapon.Laser }, ownedWeapons = 1 << (int)CleanupWeapon.Storm,
                weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount],
            };
            data.weaponCopies[((int)CleanupWeapon.Storm - 1) * CleanupCombat.LevelCount] = 1;
            data.cell = new StageInfo(stage).StartCell;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data), "저장을 쓰지 못했다.");
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            FieldInfo shotFrame = typeof(CleanupPrototype).GetField("stormFrame", Instance);
            FieldInfo shownAt = typeof(CleanupPrototype).GetField("stormShownAt", Instance);

            var shots = new HashSet<int>();
            var shown = new List<float>();
            bool boltSeen = false;
            float deadline = Time.realtimeSinceStartup + 40f;
            while (shown.Count < 5 && Time.realtimeSinceStartup < deadline)
            {
                shots.Add((int)shotFrame.GetValue(prototype));
                var at = (float)shownAt.GetValue(prototype);
                if (!float.IsInfinity(at) && (shown.Count == 0 || shown[^1] != at))
                    shown.Add(at);
                boltSeen |= Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(view => view.name == "Fx Strike");
                yield return null;
            }

            Assert.AreEqual(5, shown.Count, "번개 묶음이 다섯 번 보이지 않았다.");
            Assert.IsTrue(boltSeen, "번개 그림이 없다.");
            for (int i = 1; i < shown.Count; i++)
                Assert.GreaterOrEqual(shown[i] - shown[i - 1], 0.7f - 0.001f, "번개 묶음이 너무 자주 보인다.");
            Assert.Greater(shots.Count, shown.Count * 2, "번개를 건너뛴 사이에 공격이 이어지지 않았다.");
        }
    }
}
