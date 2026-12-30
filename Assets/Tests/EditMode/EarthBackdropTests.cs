using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>지구 주변(1~3챕터) 배경. 배경만 더하고 저장에 적는 배치 버전, 배치 규칙, 이름은 그대로 두는지 본다.</summary>
    internal sealed class EarthBackdropTests
    {
        [Test]
        public void EveryHomeStageHasABackdrop([Range(1, 15)] int stage)
        {
            var info = new StageInfo(stage);
            ChapterStage view = CleanupChapter.BackdropFor(info);
            Assert.IsNotNull(view, $"{info.Name} 배경 값이 없다.");
            Assert.IsTrue(view.backdrop, $"{info.Name} 배경 그림이 없다.");
            // 배경은 화면을 따라다니므로 1, 2챕터처럼 땅이 보이는 그림은 화면 아래 끝까지 닿아야 한다.
            if (info.Chapter < 3)
                Assert.LessOrEqual(view.backdropOffset.y - view.backdropHeight * 0.5f, -0.5f, $"{info.Name} 아래쪽이 빈다.");
        }

        [Test]
        public void HomeStagesKeepTheirLayoutAndName([Range(1, 15)] int stage)
        {
            var info = new StageInfo(stage);
            Assert.AreEqual(0, info.LayoutVersion, "저장에 적는 배치 버전이 바뀌면 예전 앱이 저장을 읽지 못한다.");
            Assert.IsNull(info.Definition);
            Assert.IsNull(info.ChapterName);
        }

        [Test]
        public void DestinationsUseTheirOwnBackdrop([Values(16, 20, 65, 66)] int stage)
        {
            var info = new StageInfo(stage);
            Assert.IsNotNull(info.Definition);
            Assert.AreSame(info.Definition, CleanupChapter.BackdropFor(info));
        }

        [Test]
        public void OldMoonLayoutStillHasNoBackdrop()
        {
            Assert.IsNull(CleanupChapter.BackdropFor(new StageInfo(16, 0)));
        }
    }
}
