using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 같은 스테이지 번호와 배치 버전이면 실시간 시작·오프라인 정산·저장 복원이 같은 초기 격자를 쓴다(기술서 10.1).
    /// </summary>
    internal sealed class StageLayoutTests
    {
        private const int MoonChapter = 4;

        /// <summary>격자를 비교할 수 있는 문자열로 만든다. 좌표 순으로 종류·특수 잔해·체력·보상·보스 여부를 적는다.</summary>
        internal static string Describe(CleanupGrid grid)
        {
            var cells = new List<KeyValuePair<UnityEngine.Vector2Int, CleanupGrid.Debris>>(grid.DebrisCells);
            cells.Sort((a, b) => a.Key.y != b.Key.y ? a.Key.y.CompareTo(b.Key.y) : a.Key.x.CompareTo(b.Key.x));
            var text = new StringBuilder();
            text.Append($"{grid.Width}x{grid.Height} remaining={grid.Remaining} boss={grid.HasBoss}@{grid.BossCenter}\n");
            foreach (var (cell, debris) in cells)
                text.Append(string.Format(CultureInfo.InvariantCulture, "{0},{1} {2} {3} hp={4:R} reward={5:R} boss={6} fragment={7} drone={8}\n",
                    cell.x, cell.y, debris.Kind, debris.Special, debris.Health, debris.Reward,
                    debris.IsBoss, debris.IsFragment, debris.IsDrone));
            return text.ToString();
        }

        [Test]
        public void MoonChapterAssetIsLoaded()
        {
            Assert.GreaterOrEqual(CleanupChapter.LatestLayout(MoonChapter), 1,
                "Resources/CleanupChapters에서 달 챕터 에셋을 찾지 못했다.");
        }

        [Test]
        public void SameStageAndLayoutBuildsSameGrid_Earth([Range(1, 15)] int stage)
        {
            Assert.AreEqual(Describe(CleanupStage.Build(stage, 0)), Describe(CleanupStage.Build(stage, 0)));
        }

        [Test]
        public void SameStageAndLayoutBuildsSameGrid_Moon([Range(16, 20)] int stage, [Values(0, 1)] int layoutVersion)
        {
            string first = Describe(CleanupStage.Build(stage, layoutVersion));
            string second = Describe(CleanupStage.Build(stage, layoutVersion));
            Assert.AreEqual(first, second);
        }

        [Test]
        public void MoonLayoutVersionChangesTheGrid()
        {
            // 배치 버전 1(달 챕터 에셋)이 실제로 적용되는지 본다. 다섯 스테이지가 모두 버전 0과 같다면 에셋이 무시된 것이다.
            int changed = 0;
            for (int stage = 16; stage <= 20; stage++)
                if (Describe(CleanupStage.Build(stage, 0)) != Describe(CleanupStage.Build(stage, 1)))
                    changed++;
            Assert.Greater(changed, 0);
        }
    }
}
