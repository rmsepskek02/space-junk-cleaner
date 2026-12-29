using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>알파 센타우리(21챕터)와 세 점 보스(12-29).</summary>
    internal sealed class AlphaCentauriTests
    {
        private const int Boss = 105;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight) Open(int teamwork = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.Teamwork] = teamwork;
            CleanupGrid grid = CleanupStage.Build(Boss);
            foreach (Vector2Int cell in grid.DebrisCells.Where(e => !e.Value.IsBoss).Select(e => e.Key).ToArray())
                grid.RemoveRestoredDebris(cell);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid));
        }

        private static void Wound(CleanupGrid grid, double ratio) =>
            grid.TryHit(grid.BossCenter, grid.BossMaxHealth * ratio, out _, out _, out _);

        [Test]
        public void EachThirdPutsOutADotAndChangesTheRule()
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open();
            var cleared = new List<Vector2Int>();
            Assert.AreEqual(2d, fight.NextEvent, 1e-9, "첫 어둠은 2초");
            CleanupBossFight.Changes dusk = fight.Advance(grid, 2d, None);
            Assert.IsTrue(dusk.Darkened);
            Assert.AreEqual(0.3d, fight.DamageScale(2d), 1e-9);
            Assert.IsFalse(fight.DotHit(grid, 5d, cleared));

            Wound(grid, 0.34d);
            Assert.IsTrue(fight.DotHit(grid, 10d, cleared));
            CollectionAssert.AreEquivalent(dusk.Added, cleared, "남은 등불은 치운다.");
            Assert.IsFalse(cleared.Any(cell => grid.SpecialAt(cell) == DebrisSpecial.Lamp));
            Assert.IsFalse(fight.Dark);
            Assert.AreEqual(1.5d, fight.DamageScale(12.9d), 1e-9, "친구가 돕는 3초");
            Assert.AreEqual(1d, fight.DamageScale(13d), 1e-9);
            Assert.AreEqual(17d, fight.NextEvent, 1e-9, "첫 폭발은 규칙이 시작되고 4초 뒤");
            Assert.IsFalse(fight.WantsMove(grid, grid.BossCenter + Vector2Int.up * 2, 14d));

            for (int i = 0; i < 5; i++)
                Assert.IsTrue(fight.Advance(grid, 17d + 10d * i, None).Flared || 17d + 10d * i >= fight.TimeLimit);
            Assert.AreEqual(3, fight.Heat, "열은 3단계까지");
            Assert.AreEqual(0.7d, fight.DamageScale(55d), 1e-9);

            Wound(grid, 0.34d);
            cleared.Clear();
            Assert.IsTrue(fight.DotHit(grid, 50d, cleared));
            Assert.AreEqual(0, cleared.Count);
            Assert.AreEqual(0, fight.Heat);
            Assert.IsTrue(fight.Moves);
            Vector2Int above = grid.BossCenter + Vector2Int.up * 2;
            Assert.IsFalse(fight.WantsMove(grid, above, 52d), "돕는 동안은 규칙이 멈춘다.");
            Assert.IsTrue(fight.WantsMove(grid, above, 53d));
            Assert.AreEqual(55.5d, fight.NextEvent, 1e-9);
            fight.NoteRobot(grid, grid.BossCenter + Vector2Int.down * 2);
            Assert.AreEqual(1.5d, fight.DamageScale(52.9d), 1e-9);
            Assert.AreEqual(2d, fight.DamageScale(53.1d), 1e-9);
            Wound(grid, 0.2d);
            Assert.IsFalse(fight.DotHit(grid, 54d, cleared), "셋째 점은 보스와 함께 꺼진다.");
        }

        [TestCase(0, 3d, 1.5d)]
        [TestCase(1, 4d, 2d)]
        [TestCase(2, 5d, 2.5d)]
        public void TeamworkKeepsTheFriendLonger(int teamwork, double seconds, double damage)
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open(teamwork);
            Wound(grid, 0.7d);
            Assert.IsTrue(fight.DotHit(grid, 1d, new List<Vector2Int>()));
            Assert.AreEqual(2, fight.Dot, "한 번에 크게 맞으면 두 점이 함께 꺼지고 친구는 한 번 온다.");
            Assert.IsTrue(fight.Helping(1d + seconds - 0.01d));
            Assert.AreEqual(damage, fight.DamageScale(1d), 1e-9);
            Assert.IsFalse(fight.Helping(1d + seconds));
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * strength);
            (int, double, long, int, int, int) Settle(double budget)
            {
                CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                data.autoDraw = data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Boss);
                var run = new CleanupRun(data, grid.Remaining);
                var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, wins ? 90d : 300d);
                while (!session.Step(budget)) { }
                return (run.Stage, run.CreditedScrap, session.Result.Debris, session.Result.BossKills, session.Result.BossFails, run.TotalDebris);
            }
            var first = Settle(double.PositiveInfinity);
            Assert.AreEqual(first, Settle(double.PositiveInfinity));
            Assert.AreEqual(first, Settle(0.05d), "잘게 나눠 계산해도 같다.");
            if (wins)
                Assert.IsTrue(first.Item4 >= 1 && first.Item5 == 0, first.ToString());
            else
                Assert.GreaterOrEqual(first.Item5, 1);
        }

        [Test]
        public void TeamworkOpensHereAndTheFriendLeavesALetter()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.Teamwork));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Teamwork));
            Assert.AreEqual(BossKind.ThreeDots, CleanupResearch.WeaknessPattern(ResearchKind.Teamwork));
            Assert.AreEqual("친구 도움 3 → 4초, 피해 1.5 → 2배", new CleanupResearch().EffectText(ResearchKind.Teamwork));
            StringAssert.StartsWith("세 점:", run.MeetBossPatterns());
            Assert.AreEqual("답장, 잘 받았어요!", CleanupJourney.Letter(21));
            CleanupChapter chapter = CleanupChapter.Find(21, CleanupChapter.LatestLayout(21));
            Assert.IsNotNull(chapter.LetterArt);
            Assert.AreEqual(3, new StageInfo(Boss).Boss.overlays.Length);
            Achievement last = CleanupAchievements.All.Single(a => a.Honor == "답장을 받은 로봇");
            Assert.AreEqual(21, last.Target);
        }
    }
}
