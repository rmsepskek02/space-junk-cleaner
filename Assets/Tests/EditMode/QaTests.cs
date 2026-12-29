using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>개발 빌드 QA 패널의 저장 데이터 고치기(12-14).</summary>
    internal sealed class QaTests
    {
        [Test]
        public void DestinationsCoverJourneyAndTwoPatrolLaps()
        {
            int[] stops = CleanupQa.Destinations();
            Assert.AreEqual(25, stops.Length);
            Assert.AreEqual(1, stops[0]);
            Assert.AreEqual(16, stops[1], "달 4-1");
            Assert.AreEqual(61, stops[10], "해왕성 13-1");
            Assert.AreEqual(66, stops[11], "명왕성 14-1");
            Assert.AreEqual(71, stops[12], "아로코트 15-1");
            Assert.AreEqual(76, stops[13], "태양권 경계 16-1");
            Assert.AreEqual(81, stops[14], "오르트 구름 17-1");
            Assert.AreEqual(86, stops[15], "떠돌이 행성 18-1");
            Assert.AreEqual(91, stops[16], "프록시마 19-1");
            Assert.AreEqual(96, stops[17], "프록시마 b 20-1");
            Assert.AreEqual(101, stops[18], "알파 센타우리 21-1");
            Assert.AreEqual(106, stops[19], "바너드별 22-1");
            Assert.AreEqual(111, stops[20], "루만 16 23-1");
            Assert.AreEqual(116, stops[21], "시리우스 24-1");
            Assert.AreEqual(121, stops[22], "에리다누스자리 엡실론 25-1");
            Assert.AreEqual(CleanupJourney.FinalStage + 1, stops[23]);
            Assert.AreEqual(CleanupJourney.FinalStage + 51, stops[24]);
            Assert.AreEqual("지구 주변", CleanupQa.DestinationName(1));
            Assert.AreEqual("달", CleanupQa.DestinationName(16));
            Assert.AreEqual("해왕성", CleanupQa.DestinationName(61));
            Assert.AreEqual("순찰 2바퀴", CleanupQa.DestinationName(CleanupJourney.FinalStage + 51));
            Assert.AreEqual(20, CleanupQa.BossOf(17));
        }

        [Test]
        public void JumpStartsStageFreshAndKeepsBest()
        {
            CleanupSaveData data = TestRuns.Save(30);
            data.farming = true;
            CleanupQa.JumpTo(data, 61);
            var run = new CleanupRun(data, 10);
            Assert.AreEqual(61, run.Stage);
            Assert.AreEqual(61, run.BestStage);
            Assert.IsFalse(run.Farming);
            Assert.AreEqual(new StageInfo(61, data.layoutVersion).StartCell, data.cell);

            CleanupQa.JumpTo(data, 5);
            Assert.AreEqual(5, new CleanupRun(data, 10).Stage);
            Assert.AreEqual(61, data.bestStage, "뒤로 가도 최고 기록은 남는다.");
            CleanupQa.JumpTo(data, 0);
            Assert.AreEqual(1, data.stage);
        }

        [Test]
        public void StrengthenKillsChapterBossInAboutTwentyLaserShots()
        {
            foreach (int stage in new[] { 3, 33, 63, 120 })
            {
                CleanupSaveData data = TestRuns.Save(stage);
                CleanupQa.Strengthen(data);
                var run = new CleanupRun(data, 10);
                double health = CleanupStage.BossStats(new StageInfo(CleanupQa.BossOf(stage))).Health;
                double shots = health / run.DamageFor(CleanupWeapon.Laser);
                Assert.LessOrEqual(shots, 20.5d, $"스테이지 {stage}");
                Assert.GreaterOrEqual(run.Upgrades.Level(UpgradeKind.AttackSpeed), 30);
                CleanupQa.Strengthen(data);
                Assert.AreEqual(run.Upgrades.Level(UpgradeKind.Attack), new CleanupRun(data, 10).Upgrades.Level(UpgradeKind.Attack),
                    "두 번 눌러도 더 오르지 않는다.");
            }
        }

        [Test]
        public void WeaponsBeforeLevelNineMergeIntoTraitResearch()
        {
            CleanupSaveData data = TestRuns.Save(3);
            CleanupQa.WeaponsBeforeLevelNine(data);
            var run = new CleanupRun(data, 10);
            for (int value = 1; value <= CleanupCombat.AuxiliaryCount; value++)
            {
                var weapon = (CleanupWeapon)value;
                Assert.IsTrue(run.IsUnlocked(weapon), $"{weapon}을 갖지 않았다.");
                Assert.IsFalse(run.TraitResearchReady(weapon));
            }
            Assert.AreEqual(CleanupCombat.AuxiliaryCount, run.MergeAll());
            for (int value = 1; value <= CleanupCombat.AuxiliaryCount; value++)
                Assert.IsTrue(run.TraitResearchReady((CleanupWeapon)value), $"{(CleanupWeapon)value} 합성 뒤 특성 연구가 열리지 않았다.");
        }

        [Test]
        public void ResourcesRewindAndHints()
        {
            CleanupSaveData data = TestRuns.Save(3);
            data.hintsSeen = 7;
            CleanupQa.AddResources(data, 10d, 1000, 1000);
            Assert.AreEqual(10000d, data.scrapValue);
            Assert.AreEqual(1000, data.parts);
            Assert.AreEqual(1000, data.chips);
            CleanupQa.Rewind(data, 10_000_000_000L, 8d);
            Assert.AreEqual(10_000_000_000L - 8L * 3_600_000L, data.savedAtUtcMs);
            CleanupQa.ResetHints(data);
            Assert.AreEqual(0, new CleanupRun(data, 10).Hints.Seen);
        }
    }
}
