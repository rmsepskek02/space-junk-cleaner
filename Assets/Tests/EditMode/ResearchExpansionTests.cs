using System.Linq;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>12-14 4단계 연구(무기 특화, 부품 공방, 칩 증폭기, 특수 잔해, 추진기, 치명타).</summary>
    public sealed class ResearchExpansionTests
    {
        private static int[] With(ResearchKind kind, int level)
        {
            var research = new int[CleanupResearch.Count];
            research[(int)kind] = level;
            return research;
        }

        [Test]
        public void EveryKindIsListedOnceInAGroup()
        {
            Assert.AreEqual(CleanupResearch.Count, CleanupResearch.All.Length);
            Assert.AreEqual(CleanupResearch.Count, CleanupResearch.All.Distinct().Count());
            foreach (ResearchKind kind in CleanupResearch.All)
                CollectionAssert.Contains(CleanupResearch.Groups, CleanupResearch.Group(kind), kind.ToString());
            for (int w = 1; w <= CleanupCombat.AuxiliaryCount; w++)
                Assert.AreEqual((CleanupWeapon)w, CleanupResearch.MasteryWeapon(CleanupResearch.MasteryOf((CleanupWeapon)w)));
        }

        [Test]
        public void MasteryRaisesOnlyThatWeapon()
        {
            CleanupRun plain = TestRuns.Run(3);
            CleanupRun mastered = TestRuns.Run(3, research: With(ResearchKind.MissileMastery, 2));
            Assert.AreEqual(plain.DamageFor(CleanupWeapon.Missile) * 1.44d, mastered.DamageFor(CleanupWeapon.Missile), 1e-6);
            Assert.AreEqual(plain.DamageFor(CleanupWeapon.Pulse), mastered.DamageFor(CleanupWeapon.Pulse), 1e-9);
            Assert.AreEqual(plain.DamageFor(CleanupWeapon.Laser), mastered.DamageFor(CleanupWeapon.Laser), 1e-9);
        }

        [Test]
        public void ResearchOpensWithProgress()
        {
            CleanupRun run = TestRuns.Run(1);
            Assert.IsFalse(run.ResearchUnlocked(ResearchKind.Critical), "달 도착 전");
            Assert.IsFalse(run.ResearchUnlocked(ResearchKind.ChipAmplifier), "첫 귀환 전");
            Assert.IsFalse(run.ResearchUnlocked(ResearchKind.MissileMastery), "미사일이 없다");
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Power));
            Assert.IsFalse(run.CanBuyResearch(ResearchKind.Critical));
            CleanupRun far = TestRuns.Run(CleanupJourney.FirstDestinationChapter * CleanupStage.StagesPerChapter + 1);
            Assert.IsTrue(far.ResearchUnlocked(ResearchKind.Critical));
            Assert.IsTrue(far.ResearchUnlocked(ResearchKind.Thruster));
        }

        [Test]
        public void AmplifierRaisesReturnChips()
        {
            CleanupRun run = TestRuns.Run(3, research: With(ResearchKind.ChipAmplifier, 5));
            run.GrantRunChips(10);
            int before = run.Chips;
            run.Return(10);
            Assert.AreEqual(before + 15, run.Chips);
        }

        [Test]
        public void SpecialDebrisShortensRepeatGauge()
        {
            CleanupRun run = TestRuns.Run(3, research: With(ResearchKind.SpecialDebris, 2), runCleared: 3);
            Assert.AreEqual(2, run.Research.RepeatChargeSteps);
            int parts = run.Parts;
            run.OpenSpecial(DebrisSpecial.Crate);
            Assert.AreEqual(parts, run.Parts);
            run.OpenSpecial(DebrisSpecial.Crate);
            Assert.AreEqual(parts + 1, run.Parts);
            Assert.AreEqual(1.5d, run.Research.FuelBlastMultiplier, 1e-9);
        }

        [Test]
        public void ThrusterRaisesFlightSpeed()
        {
            CleanupRun plain = TestRuns.Run(3);
            CleanupRun fast = TestRuns.Run(3, research: With(ResearchKind.Thruster, 4));
            Assert.AreEqual(plain.FlightSpeed * 1.2f, fast.FlightSpeed, 1e-4f);
        }

        [Test]
        public void CriticalRateFollowsLevelAndRepeats()
        {
            CleanupRun none = TestRuns.Run(3);
            Assert.IsFalse(Enumerable.Range(0, 100).Any(_ => none.RollCritical()), "연구 전에는 없다.");
            int Count(CleanupRun run) => Enumerable.Range(0, 20000).Count(_ => run.RollCritical());
            CleanupRun a = TestRuns.Run(3, research: With(ResearchKind.Critical, 2));
            CleanupRun b = TestRuns.Run(3, research: With(ResearchKind.Critical, 2));
            int hits = Count(a);
            Assert.AreEqual(hits, Count(b), "같은 시드·순서면 같은 결과");
            Assert.AreEqual(0.1d, hits / 20000d, 0.015d);
        }
    }
}
