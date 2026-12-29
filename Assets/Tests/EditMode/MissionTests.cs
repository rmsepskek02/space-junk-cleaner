using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>목적지 보스 안내 임무(달~해왕성)와 순찰 보스 반복 임무.</summary>
    internal sealed class MissionTests
    {
        private static MissionView[] Views(CleanupRun run) => run.Missions.Build(run).ToArray();

        private static MissionView[] Destination(CleanupRun run) =>
            Views(run).Where(v => !v.Repeat && v.Index >= CleanupMissions.FirstDestinationGuide).ToArray();

        [Test]
        public void DestinationGuidesCoverTheWholeJourney()
        {
            Assert.AreEqual(CleanupMissions.FirstDestinationGuide + 22, CleanupMissions.GuideCount);
            Assert.LessOrEqual(CleanupMissions.GuideCount, 62, "받은 안내 임무 비트는 long에 들어가야 한다.");
            CleanupRun run = TestRuns.Run(CleanupJourney.FinalStage + 1);
            MissionView[] views = Destination(run);
            Assert.AreEqual(22, views.Length);
            Assert.IsTrue(views.All(v => v.State == MissionState.Claimable));
            MissionView moon = views.Single(v => v.Index == CleanupMissions.FirstDestinationGuide);
            Assert.AreEqual("고장 난 달 채굴기 격파 (4-5)", moon.Title);
            Assert.AreEqual(MissionReward.Chips, moon.Reward);
            Assert.AreEqual(8, moon.Amount);
            MissionView neptune = views.Single(v => v.Index == CleanupMissions.FirstDestinationGuide + 9);
            Assert.AreEqual("외곽 관측 기지 코어 격파 (13-5)", neptune.Title);
            Assert.AreEqual(26, neptune.Amount);
            Assert.AreEqual("빙결 시추기 격파 (14-5)", views.Single(v => v.Index == CleanupMissions.FirstDestinationGuide + 10).Title);
            Assert.AreEqual("쌍둥이 중계핵 격파 (15-5)", views.Single(v => v.Index == CleanupMissions.FirstDestinationGuide + 11).Title);
            Assert.AreEqual("떠도는 신호탑 격파 (16-5)", views.Single(v => v.Index == CleanupMissions.FirstDestinationGuide + 12).Title);
        }

        [Test]
        public void OnlyNextDestinationGuideIsShown()
        {
            Assert.AreEqual(0, Destination(TestRuns.Run(15)).Length, "지구 주변에서는 목적지 임무가 없다.");
            MissionView[] atMoon = Destination(TestRuns.Run(18));
            Assert.AreEqual(1, atMoon.Length);
            Assert.AreEqual(MissionState.InProgress, atMoon[0].State);
            MissionView[] atVenus = Destination(TestRuns.Run(22));
            Assert.AreEqual(2, atVenus.Length);
            Assert.AreEqual(1, atVenus.Count(v => v.State == MissionState.Claimable));
        }

        [Test]
        public void DestinationGuidePaysChipsOnce()
        {
            CleanupRun run = TestRuns.Run(21);
            int index = CleanupMissions.FirstDestinationGuide;
            int before = run.Chips;
            Assert.IsTrue(run.Missions.TryClaim(run, false, index, out MissionReward reward, out int amount));
            Assert.AreEqual(MissionReward.Chips, reward);
            Assert.AreEqual(8, amount);
            Assert.AreEqual(before + 8, run.Chips);
            Assert.IsFalse(run.Missions.TryClaim(run, false, index, out _, out _));
            Assert.AreEqual(MissionState.Done, Destination(run).Single(v => v.Index == index).State);
        }

        [Test]
        public void PatrolRepeatIsHiddenBeforeNeptune()
        {
            CleanupRun run = TestRuns.Run(CleanupJourney.FinalStage);
            Assert.IsFalse(Views(run).Any(v => v.Repeat && v.Index == CleanupMissions.PatrolRepeat));
            Assert.IsFalse(run.Missions.TryClaim(run, true, CleanupMissions.PatrolRepeat, out _, out _));
            run = TestRuns.Run(CleanupJourney.FinalStage + 1);
            MissionView patrol = Views(run).Single(v => v.Repeat && v.Index == CleanupMissions.PatrolRepeat);
            Assert.AreEqual("순찰 보스 5회 격파", patrol.Title);
            Assert.AreEqual(MissionReward.Parts, patrol.Reward);
            Assert.AreEqual(MissionState.InProgress, patrol.State);
        }

        [Test]
        public void PatrolBossKillsCountOnlyInPatrol()
        {
            CleanupRun run = TestRuns.Run(CleanupJourney.FinalStage);
            run.AdvanceStage(10);
            Assert.AreEqual(0, run.Missions.Stat(MissionStat.PatrolBossKills), "13-5는 순찰 보스가 아니다.");
            for (int boss = 1; boss <= 5; boss++)
            {
                run = new CleanupRun(WithStats(TestRuns.Save(CleanupJourney.FinalStage + boss * 5), run), 10);
                run.AdvanceStage(10);
            }
            Assert.AreEqual(5, run.Missions.Stat(MissionStat.PatrolBossKills));
            Assert.IsTrue(run.Missions.TryClaim(run, true, CleanupMissions.PatrolRepeat, out MissionReward reward, out int amount));
            Assert.AreEqual(MissionReward.Parts, reward);
            Assert.AreEqual(7, amount);
            Assert.AreEqual("순찰 보스 10회 격파",
                Views(run).Single(v => v.Repeat && v.Index == CleanupMissions.PatrolRepeat).Title);
        }

        private static CleanupSaveData WithStats(CleanupSaveData data, CleanupRun from)
        {
            data.missionStats = from.Missions.Stats;
            data.missionTiers = from.Missions.Tiers;
            data.missionClaimed = from.Missions.ClaimedGuides;
            return data;
        }

        [Test]
        public void EveryGuideIsClaimedOnceAndSurvivesTheSave()
        {
            // 임무가 32개를 넘으면 앞 임무의 표시와 겹치지 않고 저장에도 남아야 한다(12-29).
            CleanupSaveData data = TestRuns.Save(CleanupJourney.FinalStage + 1);
            data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            var run = new CleanupRun(data, 10);
            for (int i = CleanupMissions.FirstDestinationGuide; i < CleanupMissions.GuideCount; i++)
            {
                Assert.IsTrue(run.Missions.TryClaim(run, false, i, out _, out _), i.ToString());
                Assert.IsFalse(run.Missions.TryClaim(run, false, i, out _, out _), i.ToString());
            }
            CleanupSaveData copy = JsonUtility.FromJson<CleanupSaveData>(JsonUtility.ToJson(WithStats(data, run)));
            var back = new CleanupRun(copy, 10);
            Assert.AreEqual(run.Missions.ClaimedGuides, back.Missions.ClaimedGuides);
            Assert.IsTrue(Destination(back).All(v => v.State == MissionState.Done));
        }

        [Test]
        public void OldSaveMissionArraysRestore()
        {
            // 반복 임무 5종류·기록 9칸 시절 저장. 새 칸은 0이고 받은 안내 임무는 그대로다.
            CleanupSaveData data = TestRuns.Save(30);
            data.missionStats = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            data.missionTiers = new[] { 1, 1, 1, 1, 1 };
            data.missionClaimed = (1 << 12) - 1;
            data.savedAtUtcMs = 1_700_000_000_000L;
            data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(data));
            var run = new CleanupRun(restored, 10);
            Assert.AreEqual(0, run.Missions.Stat(MissionStat.PatrolBossKills));
            Assert.AreEqual(0, run.Missions.Tiers[CleanupMissions.PatrolRepeat]);
            Assert.AreEqual((1 << 12) - 1, run.Missions.ClaimedGuides);
            Assert.AreEqual(9, run.Missions.Stat(MissionStat.Crates));
        }
    }
}
