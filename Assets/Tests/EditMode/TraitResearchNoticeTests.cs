using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>특성 연구 개방 알림 문구(12-22 AND-T27). 여러 무기가 한 번에 열리면 띠 하나로 묶는다.</summary>
    internal sealed class TraitResearchNoticeTests
    {
        private const int Open = 8; // 화면 Lv.9
        private const int Closed = 7;

        private static int[] Levels(int level)
        {
            var levels = new int[CleanupCombat.AuxiliaryCount];
            for (int i = 0; i < levels.Length; i++)
                levels[i] = level;
            return levels;
        }

        [Test]
        public void LevelsStraddleTheTraitResearchTier()
        {
            Assert.Less(CleanupCombat.TraitTier(Closed), CleanupResearch.TraitResearchFromTier);
            Assert.GreaterOrEqual(CleanupCombat.TraitTier(Open), CleanupResearch.TraitResearchFromTier);
        }

        [Test]
        public void NothingOpenedGivesNoNotice()
        {
            Assert.IsNull(CleanupPrototype.TraitResearchNotice(Levels(Closed), Levels(Closed)));
            Assert.IsNull(CleanupPrototype.TraitResearchNotice(Levels(Open), Levels(Open + 3)), "이미 열린 무기는 다시 알리지 않는다.");
        }

        [Test]
        public void OneOpenedNamesTheWeapon()
        {
            int[] after = Levels(Closed);
            after[2] = Open;
            Assert.AreEqual($"{CleanupCombat.Name((CleanupWeapon)3)} 특성 연구가 열렸어요",
                CleanupPrototype.TraitResearchNotice(Levels(Closed), after));
        }

        [Test]
        public void ManyOpenedAreCombinedIntoOneNotice()
        {
            Assert.AreEqual($"{CleanupCombat.Name((CleanupWeapon)1)} 외 {CleanupCombat.AuxiliaryCount - 1}개 특성 연구가 열렸어요",
                CleanupPrototype.TraitResearchNotice(Levels(Closed), Levels(Open)));
        }
    }
}
