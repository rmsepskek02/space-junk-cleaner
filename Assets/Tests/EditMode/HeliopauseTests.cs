using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>태양권 경계(16챕터)와 공명 보스(12-27).</summary>
    internal sealed class HeliopauseTests
    {
        private const int Boss = 80;

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupRun Run) Open(int tuner = 0, params CleanupWeapon[] auxiliary)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            Equip(data, auxiliary);
            data.research[(int)ResearchKind.Tuner] = tuner;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid), run);
        }

        private static void Equip(CleanupSaveData data, IReadOnlyList<CleanupWeapon> weapons)
        {
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            for (int i = 0; i < weapons.Count; i++)
            {
                data.weaponCopies[CleanupCombat.LevelCount * ((int)weapons[i] - 1)] = 1;
                data.auxiliary[i] = weapons[i];
            }
        }

        [Test]
        public void TurnsGoRoundEvenlyIncludingEmptySlots()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open();
            var seen = new List<int>();
            for (int turn = 0; turn < 6; turn++)
            {
                double start = turn * CleanupBoss.ResonancePeriod;
                seen.Add(fight.TunedSlot(start));
                Assert.AreEqual(fight.TunedSlot(start), fight.TunedSlot(start + CleanupBoss.ResonancePeriod - 0.01d));
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 1, 2 }, seen, "빈 칸도 차례를 갖는다.");
            Assert.AreEqual(1d, (CleanupBoss.ResonanceDamage + 2d * CleanupBoss.DetunedDamage) / CleanupCombat.SlotCount, 1e-9, "한 바퀴 평균은 1배다.");
            Assert.AreEqual(1d, fight.DamageScale(3d));
            Assert.IsTrue(double.IsPositiveInfinity(fight.NextEvent));
            var arrokoth = new StageInfo(75);
            Assert.AreEqual(-1, new CleanupBossFight(arrokoth, new CleanupResearch(), grid).TunedSlot(3d), "다른 보스에는 없다.");
        }

        [TestCase(0, 0.5d)]
        [TestCase(1, 0.65d)]
        [TestCase(2, 0.8d)]
        public void OnlyTheTunedWeaponHitsHarder(int tuner, double detuned)
        {
            // 같은 자리에서 기본 레이저만 쏘아, 차례일 때와 아닐 때 보스가 받은 피해를 견준다.
            double Taken(double time)
            {
                (CleanupGrid grid, CleanupBossFight fight, CleanupRun run) = Open(tuner);
                foreach (Vector2Int cell in CleanupBoss.AttackRing(grid))
                    grid.RemoveRestoredDebris(cell);
                var shots = new CleanupShots();
                shots.Begin(0d, 0d);
                if (time >= 0d)
                    fight.Tune(shots, time);
                shots.FireDue(0d, grid, run, new List<Vector2Int>(), grid.BossCenter + Vector2Int.down * 2, grid.BossCenter + Vector2Int.down);
                Assert.AreEqual(1d, grid.BossDamageScale, "사격 뒤 배율이 남았다.");
                return grid.BossDamageTaken;
            }
            double plain = Taken(-1d);
            Assert.Greater(plain, 0d);
            Assert.AreEqual(plain * 2d, Taken(1d), plain * 1e-9);
            Assert.AreEqual(plain * detuned, Taken(7d), plain * 1e-9);
            Assert.AreEqual(plain * detuned, Taken(13d), plain * 1e-9);
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * strength);
            (int, double, long, int, int) Settle()
            {
                CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                Equip(data, new[] { CleanupWeapon.Focused });
                data.autoDraw = data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Boss);
                var run = new CleanupRun(data, grid.Remaining);
                Vector2Int cell = run.Info.StartCell;
                CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, new List<Vector2Int>(), ref cell, 300d);
                return (run.Stage, run.CreditedScrap, result.Debris, result.BossKills, result.BossFails);
            }
            var first = Settle();
            Assert.AreEqual(first, Settle());
            if (wins)
                Assert.IsTrue(first.Item4 >= 1 && first.Item5 == 0);
            else
                Assert.GreaterOrEqual(first.Item5, 1);
        }

        [Test]
        public void TunerOpensHereAndFirstMeetingExplains()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.Tuner));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Tuner));
            Assert.AreEqual(BossKind.Resonance, CleanupResearch.WeaknessPattern(ResearchKind.Tuner));
            Assert.AreEqual(48, new CleanupResearch().Cost(ResearchKind.Tuner));
            Assert.AreEqual("신호탑 차례 아닌 무기 피해 50% → 65%", new CleanupResearch().EffectText(ResearchKind.Tuner));
            StringAssert.StartsWith("공명:", run.MeetBossPatterns());
            Assert.IsNull(run.MeetBossPatterns(), "설명은 한 번만.");
        }

        [Test]
        public void KuiperPatrolSaveKeepsPatrolAndComesHereAfterReturn()
        {
            // 카이퍼대가 끝이던 버전에서 순찰 37까지 간 저장: 여행 기록 76(15-5를 깸), 지금은 순찰 37.
            CleanupSaveData data = TestRuns.Save(CleanupJourney.FinalStage + 37);
            CleanupRun source = new(data, 10);
            CleanupSaveData saved = CleanupSave.Capture(source, CleanupStage.Build(source.Stage), new List<Vector2Int>(), source.Info.StartCell, 1_700_000_000_000L);
            Assert.AreEqual(37, saved.patrolStage);
            saved.stage = 75;
            saved.bestStage = 76;
            var run = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), 10);
            Assert.AreEqual("순찰 37", run.Info.Name);
            Assert.AreEqual(76, run.JourneyBest, "16-1에 이른 것으로 읽는다.");
            Assert.AreEqual(CleanupJourney.LaunchFinalStage + 37, run.Info.Level, "순찰 난이도는 그대로다.");
            Assert.AreEqual("16-1", new StageInfo(76).Name);
        }
    }
}
