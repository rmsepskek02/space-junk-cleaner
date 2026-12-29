using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 저장 형식 읽기(형식은 바꾸지 않는다). 이전 형식 JSON은 git 기록의 각 형식 필드 구성으로 만든 고정본이다.
    /// 파일은 임시 폴더에서만 읽고 쓴다.
    /// </summary>
    internal sealed class SaveFormatTests
    {
        private const string Saved = "\"savedAtUtcMs\":1700000000000";
        private static readonly int Copies = CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount;

        private static CleanupSaveData Decode(string json)
        {
            CleanupSaveData data = CleanupSave.Decode(json);
            Assert.IsNotNull(data, "저장을 읽지 못했다: " + json);
            Assert.AreEqual(CleanupSave.Version, data.version);
            Assert.AreEqual(0, data.layoutVersion, "이전 형식은 배치 버전 0이어야 한다.");
            Assert.AreEqual(CleanupResearch.Count, data.research.Length);
            Assert.AreEqual(Copies, data.weaponCopies.Length);
            Assert.Greater(data.drawSeed, 0);
            return data;
        }

        private static int CopyIndex(CleanupWeapon weapon, int level) => ((int)weapon - 1) * CleanupCombat.LevelCount + level;

        [Test]
        public void Version1SectorSaveStartsAtFirstStage()
        {
            CleanupSaveData data = Decode("{\"version\":1,\"sector\":37,\"scrap\":512,\"laserLevel\":3," + Saved +
                ",\"cell\":{\"x\":3,\"y\":4},\"removed\":[{\"x\":1,\"y\":1}]}");
            Assert.AreEqual(1, data.stage);
            Assert.AreEqual(512d, data.scrapValue);
            CollectionAssert.AreEqual(new[] { 2, 0, 0, 0 }, data.upgrades, "레이저 레벨 L은 공격력 L-1이다.");
            Assert.IsEmpty(data.removed);
            Assert.AreEqual(new StageInfo(1).StartCell, data.cell);
            Assert.AreEqual(0, data.ownedWeapons);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Laser, CleanupWeapon.Laser }, data.auxiliary);
            CollectionAssert.AreEqual(new int[CleanupResearch.Count], data.research);
            Assert.AreEqual(1, data.bestStage);
        }

        [Test]
        public void Version3WeaponUnlocksBecomeLevelOneCopies()
        {
            CleanupSaveData data = Decode("{\"version\":3,\"sector\":120,\"scrap\":90,\"laserLevel\":9," + Saved +
                ",\"cell\":{\"x\":0,\"y\":0},\"removed\":[],\"weapon\":1,\"pulseUnlocked\":true,\"focusedUnlocked\":true}");
            CollectionAssert.AreEqual(new[] { 3, 0, 0, 0 }, data.upgrades, "공격력 이행은 최대 3이다.");
            Assert.AreEqual((1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Focused), data.ownedWeapons);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Laser }, data.auxiliary);
            Assert.AreEqual(1, data.weaponCopies[CopyIndex(CleanupWeapon.Pulse, 0)]);
            Assert.AreEqual(1, data.weaponCopies[CopyIndex(CleanupWeapon.Focused, 0)]);
            Assert.AreEqual(2, System.Linq.Enumerable.Sum(data.weaponCopies));
        }

        [Test]
        public void Version4StageSaveKeepsProgressAndAddsResearch()
        {
            Vector2Int start = new StageInfo(7).StartCell;
            CleanupSaveData data = Decode("{\"version\":4," + Saved + $",\"cell\":{{\"x\":{start.x},\"y\":{start.y}}}" +
                ",\"removed\":[],\"weapon\":0,\"pulseUnlocked\":false,\"focusedUnlocked\":false,\"stage\":7,\"scrapValue\":1234.5," +
                "\"upgrades\":[3,2,1,0],\"sector\":0,\"scrap\":0,\"laserLevel\":0}");
            Assert.AreEqual(7, data.stage);
            Assert.AreEqual(1234.5d, data.scrapValue);
            CollectionAssert.AreEqual(new[] { 3, 2, 1, 0 }, data.upgrades);
            Assert.AreEqual(7, data.bestStage);
            CollectionAssert.AreEqual(new int[CleanupResearch.Count], data.research);
        }

        [Test]
        public void Version5ShortResearchIsPadded()
        {
            Vector2Int start = new StageInfo(7).StartCell;
            CleanupSaveData data = Decode("{\"version\":5," + Saved + $",\"cell\":{{\"x\":{start.x},\"y\":{start.y}}}" +
                ",\"removed\":[],\"weapon\":0,\"stage\":7,\"scrapValue\":10,\"upgrades\":[1,1,1,1],\"runChips\":2,\"chips\":4," +
                "\"research\":[1,2,0,0,0],\"autoUpgradeOn\":false,\"bestStage\":9,\"returns\":1}");
            var expected = new int[CleanupResearch.Count];
            expected[0] = 1;
            expected[1] = 2;
            CollectionAssert.AreEqual(expected, data.research);
            Assert.AreEqual(4, data.chips);
            Assert.AreEqual(2, data.runChips);
            Assert.AreEqual(9, data.bestStage);
            Assert.AreEqual(1, data.returns);
        }

        [Test]
        public void Version8GradesBecomeLevelsAndBossFightRestarts()
        {
            var grades = new int[5 * 5]; // 형식 8: 옛 보조 무기 5종 × D~S
            grades[((int)CleanupWeapon.Chain - 1) * 5 + 0] = 3; // D 3개
            grades[((int)CleanupWeapon.Chain - 1) * 5 + 2] = 1; // B 1개
            CleanupGrid boss = CleanupStage.Build(5, 0);
            Vector2Int someDebris = default;
            foreach (var entry in boss.DebrisCells)
                if (!entry.Value.IsBoss && entry.Key == entry.Value.Origin) { someDebris = entry.Key; break; }
            CleanupSaveData data = Decode("{\"version\":8," + Saved + ",\"cell\":{\"x\":4,\"y\":9}" +
                $",\"removed\":[{{\"x\":{someDebris.x},\"y\":{someDebris.y}}}],\"weapon\":0,\"ownedWeapons\":{1 << (int)CleanupWeapon.Chain}," +
                "\"auxiliary\":[3,0],\"autoDraw\":true,\"drawSeed\":77,\"parts\":3,\"weaponCopies\":[" + string.Join(",", grades) + "]," +
                "\"autoMerge\":false,\"drawCount\":4,\"stage\":5,\"scrapValue\":50,\"upgrades\":[4,3,2,1],\"runChips\":0,\"chips\":0," +
                "\"research\":[0,0,0,0,0,0,0,0,0,0],\"autoUpgradeOn\":false,\"bestStage\":5,\"returns\":0,\"farming\":false," +
                "\"upgradedSinceFail\":false,\"runCleared\":4}");
            Assert.AreEqual(3, data.weaponCopies[CopyIndex(CleanupWeapon.Chain, 0)]);
            Assert.AreEqual(1, data.weaponCopies[CopyIndex(CleanupWeapon.Chain, 2)]);
            Assert.AreEqual(4, System.Linq.Enumerable.Sum(data.weaponCopies));
            Assert.AreEqual(77, data.drawSeed);
            Assert.AreEqual(3, data.parts);
            Assert.IsFalse(data.autoMerge, "이미 있던 무기 설정을 덮어썼다.");
            Assert.IsEmpty(data.removed, "보스전 도중 저장은 보스 스테이지를 처음부터 시작한다.");
            Assert.AreEqual(new StageInfo(5).StartCell, data.cell);
        }

        [TestCase(-1)]
        [TestCase(7)]
        public void UnknownLayoutVersionIsRejected(int layoutVersion)
        {
            CleanupSaveData data = Capture(18);
            data.layoutVersion = layoutVersion;
            Assert.IsNull(CleanupSave.Decode(JsonUtility.ToJson(data)));
        }

        [Test]
        public void EarthStageWithMoonLayoutVersionIsRejected()
        {
            CleanupSaveData data = Capture(3);
            data.layoutVersion = 1;
            Assert.IsNull(CleanupSave.Decode(JsonUtility.ToJson(data)), "지구 챕터에는 배치 버전 1 데이터가 없다.");
        }

        [Test]
        public void CurrentFormatRoundTrips()
        {
            CleanupSaveData data = Capture(18);
            string json = JsonUtility.ToJson(data);
            Assert.AreEqual(json, JsonUtility.ToJson(CleanupSave.Decode(json)));
        }

        /// <summary>형식 13. 카이퍼대를 해왕성 뒤에 넣어도 밀리지 않도록 순찰 단계를 여행 스테이지와 따로 적는다.</summary>
        [Test]
        public void PatrolIsSavedApartFromJourney()
        {
            CleanupSaveData data = Capture(CleanupJourney.FinalStage + 37);
            int final = CleanupJourney.FinalStage;
            Assert.AreEqual((final, 37), (data.stage, data.patrolStage));
            Assert.AreEqual((final + 1, 37), (data.bestStage, data.bestPatrolStage), "여정을 마친 기록은 마지막 스테이지 + 1이다.");
            Assert.AreEqual((final, 36), (data.runCleared, data.runPatrolCleared));
            string json = JsonUtility.ToJson(data);
            CleanupSaveData restored = CleanupSave.Decode(json);
            Assert.AreEqual(json, JsonUtility.ToJson(restored));
            var run = new CleanupRun(restored, 10);
            Assert.AreEqual("순찰 37", run.Info.Name);
            Assert.AreEqual(CleanupJourney.FinalStage + 37, run.BestStage);
            Assert.AreEqual(CleanupJourney.FinalStage + 36, run.RunCleared);
        }

        [TestCase(1, 1, 0)]
        [TestCase(120, 120, 0)]
        [TestCase(121, 120, 1)]
        [TestCase(157, 120, 37)]
        public void SplitStagesJoinBack(int index, int journey, int patrol)
        {
            Assert.AreEqual((journey, patrol), CleanupJourney.Split(index));
            Assert.AreEqual(index, CleanupJourney.Join(journey, patrol));
        }

        [TestCase(18, 40, 17)]
        [TestCase(65, 65, 64)]
        [TestCase(66, 66, 65)]
        [TestCase(102, 130, 101)]
        [TestCase(8, 102, 7)]
        public void VersionTwelveStagesAreSplitWithoutLosingProgress(int stage, int best, int runCleared)
        {
            // 형식 12의 66부터는 순찰이다. 여정이 길어져도 순찰 단계는 그대로여야 한다.
            static int Now(int old) => old > 65 ? CleanupJourney.FinalStage + old - 65 : old;
            CleanupSaveData old = Capture(Now(stage));
            // 형식 12는 순찰도 이어진 번호 하나로 적었다.
            (old.version, old.stage, old.bestStage, old.runCleared) = (12, stage, best, runCleared);
            (old.patrolStage, old.bestPatrolStage, old.runPatrolCleared) = (0, 0, 0);
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(old));
            Assert.IsNotNull(restored);
            Assert.AreEqual(CleanupSave.Version, restored.version);
            Assert.AreEqual((Now(stage), Now(best), Now(runCleared)),
                (restored.StageIndex, restored.BestIndex, restored.RunClearedIndex));
            Assert.LessOrEqual(restored.bestStage, CleanupJourney.FinalStage);
            Assert.AreEqual(old.chips, restored.chips);
            Assert.AreEqual(old.scrapValue, restored.scrapValue);
        }

        [Test]
        public void PatrolWithoutFinishedJourneyIsRejected()
        {
            CleanupSaveData early = Capture(18);
            early.bestPatrolStage = 3;
            Assert.IsNull(CleanupSave.Decode(JsonUtility.ToJson(early)));
            CleanupSaveData negative = Capture(18);
            negative.patrolStage = -1;
            Assert.IsNull(CleanupSave.Decode(JsonUtility.ToJson(negative)));
        }

        [Test]
        public void CloudComparesJourneyThenPatrolThenTime()
        {
            int final = CleanupJourney.FinalStage;
            CleanupSaveData neptune = Capture(final), patrol3 = Capture(final + 3), patrol4 = Capture(final + 4);
            (neptune.savedAtUtcMs, patrol3.savedAtUtcMs, patrol4.savedAtUtcMs) = (30L, 20L, 10L);
            Assert.IsTrue(CleanupCloudSave.PreferRemote(neptune, patrol3));
            Assert.IsTrue(CleanupCloudSave.PreferRemote(patrol3, patrol4), "순찰 기록이 저장 시각보다 먼저다.");
            Assert.IsFalse(CleanupCloudSave.PreferRemote(patrol4, patrol3));
            CleanupSaveData newer = Capture(final + 3);
            newer.savedAtUtcMs = 40L;
            Assert.IsTrue(CleanupCloudSave.PreferRemote(patrol3, newer));
        }

        [Test]
        public void BrokenMainFileFallsBackToBackup()
        {
            string directory = Path.Combine(Path.GetTempPath(), "sjc-save-test-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                CleanupSaveData first = Capture(2);
                CleanupSaveData second = Capture(3);
                CleanupSaveData third = Capture(4);
                var save = new CleanupSave(directory);
                Assert.IsTrue(save.Write(first));
                Assert.IsTrue(save.Write(second));
                string main = Path.Combine(directory, "cleanup-progress.json");
                Assert.AreEqual(3, new CleanupSave(directory).Load().stage);

                File.WriteAllText(main, "{ broken");
                var reopened = new CleanupSave(directory);
                Assert.AreEqual(2, reopened.Load().stage, "깨진 본 파일 대신 백업을 읽지 않았다.");
                // 백업을 읽은 뒤의 첫 저장은 백업을 덮어쓰지 않는다.
                Assert.IsTrue(reopened.Write(third));
                Assert.AreEqual(4, new CleanupSave(directory).Load().stage);
                Assert.AreEqual(2, CleanupSave.Decode(File.ReadAllText(main + ".bak")).stage);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static CleanupSaveData Capture(int stage)
        {
            CleanupGrid grid = CleanupStage.Build(stage);
            var run = new CleanupRun(TestRuns.Save(stage, upgrades: new[] { 3, 2, 1, 0 }), grid.Remaining);
            var removed = new List<Vector2Int>();
            foreach (var entry in grid.DebrisCells)
                if (!entry.Value.IsBoss && entry.Key == entry.Value.Origin)
                {
                    removed.Add(entry.Key);
                    if (removed.Count == 3)
                        break;
                }
            foreach (Vector2Int cell in removed)
                grid.RemoveRestoredDebris(cell);
            return CleanupSave.Capture(run, grid, removed, run.Info.StartCell, 1_700_000_000_000L);
        }
    }
}
