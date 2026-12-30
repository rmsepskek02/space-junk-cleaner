using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>시작 화면 그림. 그림 두 장이 연결돼 있고, 배경이 모든 화면비를 덮는 세로 그림인지 본다.</summary>
    internal sealed class TitleArtTests
    {
        [Test]
        public void TitleArtIsConnected()
        {
            CleanupTitleArt art = CleanupTitleArt.Load();
            Assert.IsNotNull(art, "CleanupTitleArt 에셋이나 그림이 없다.");
            Assert.AreEqual(1024, art.Background.texture.width);
            Assert.AreEqual(2048, art.Background.texture.height);
            Assert.AreEqual(1024, art.Logo.texture.width);
        }
    }
}
