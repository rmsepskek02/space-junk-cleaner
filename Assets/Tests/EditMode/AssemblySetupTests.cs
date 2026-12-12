using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>테스트 어셈블리가 게임 어셈블리의 internal 클래스에 접근할 수 있는지 확인한다.</summary>
    internal sealed class AssemblySetupTests
    {
        [Test]
        public void GameInternalsAreVisible()
        {
            Assert.AreEqual("SpaceJunkCleaner", typeof(CleanupStage).Assembly.GetName().Name);
            Assert.Greater(CleanupStage.MapWidth, 0);
        }
    }
}
