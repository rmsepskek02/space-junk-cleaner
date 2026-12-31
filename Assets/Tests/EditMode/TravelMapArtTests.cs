using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>여행 지도 아이콘. 지도에 나오는 모든 목적지와 예고하는 다음 목적지에 아이콘이 연결돼 있는지 본다(이름을 바꾸면 여기서 걸린다).</summary>
    internal sealed class TravelMapArtTests
    {
        [Test]
        public void EveryStopHasAnIcon()
        {
            TravelMapArt art = TravelMapArt.Load();
            Assert.IsNotNull(art, "TravelMapArt 에셋이 없다.");
            Assert.IsTrue(art.Here, "도착 표시 그림이 없다.");
            foreach (string stop in CleanupJourney.Stops())
                Assert.IsTrue(art.Icon(stop), $"{stop} 아이콘이 없다.");
            string next = CleanupJourney.NextDestination;
            if (!string.IsNullOrEmpty(next))
                Assert.IsTrue(art.Icon(next), $"{next} 아이콘이 없다.");
        }
    }
}
