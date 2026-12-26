using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    internal sealed class IntervalTextTests
    {
        /// <summary>한 레벨만 올려도 발사 간격이 줄어든 것이 보인다(12-26 초반 점검).</summary>
        [Test]
        public void EveryLevelShowsAShorterInterval()
        {
            double shot = CleanupCombat.ShotInterval(CleanupWeapon.Laser);
            for (int level = 0; level <= 500; level++)
            {
                string text = CleanupHud.IntervalText(shot / (1d + 0.05d * level), shot / (1d + 0.05d * (level + 1)));
                string[] sides = text.Replace("발사 간격 ", "").Split(new[] { " → " }, System.StringSplitOptions.None);
                Assert.AreNotEqual(sides[0], sides[1], $"Lv {level}");
            }
        }
    }
}
