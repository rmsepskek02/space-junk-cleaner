using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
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

        /// <summary>
        /// 배치만의 지문(좌표, 종류, 특수 잔해, 보스). 체력·보상은 밸런싱으로 바뀌므로 넣지 않는다.
        /// 의도하지 않은 배치 변경을 잡는다. 배치를 일부러 바꿨다면 새 배치 버전을 만들고 이 표에 줄을 더한다.
        /// </summary>
        private static string Fingerprint(int stage, int layoutVersion)
        {
            CleanupGrid grid = CleanupStage.Build(stage, layoutVersion);
            var text = new StringBuilder($"{grid.Width}x{grid.Height} boss={grid.HasBoss}@{grid.BossCenter}\n");
            foreach (var (cell, debris) in grid.DebrisCells.OrderBy(e => e.Key.y).ThenBy(e => e.Key.x))
                text.Append($"{cell.x},{cell.y} {debris.Kind} {debris.Special} {debris.IsBoss}\n");
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
            return string.Concat(hash.Take(8).Select(b => b.ToString("x2")));
        }

        private static readonly Dictionary<string, string> Pinned = new()
        {
            ["1v0"] = "00210385e545124f",
            ["2v0"] = "0c23c5b72f2e9b73",
            ["3v0"] = "c0781327d48d0156",
            ["4v0"] = "575cbb9d966e78c7",
            ["5v0"] = "f335e16ef4688ab1",
            ["6v0"] = "55439a06cacd887e",
            ["7v0"] = "a798f5af5f12d46c",
            ["8v0"] = "44a3b8b6b07c8def",
            ["9v0"] = "3726ad83ea0f3498",
            ["10v0"] = "2e720691b8b4065d",
            ["11v0"] = "1035aa6341470b51",
            ["12v0"] = "fdad0baed834495e",
            ["13v0"] = "8bd590c0ea39cc2b",
            ["14v0"] = "e04f5659bca84cc3",
            ["15v0"] = "f0152552ee1db3af",
            ["16v0"] = "b6407bacd48160fa",
            ["17v0"] = "189cf6b71817677d",
            ["18v0"] = "cf7605b766dbc21c",
            ["19v0"] = "18dd592346658b80",
            ["20v0"] = "27efbc8e0bece51e",
            ["21v0"] = "2782098d29a18fd1",
            ["22v0"] = "a2510ac7eddd2477",
            ["23v0"] = "4c7766ecbbbf3d5e",
            ["24v0"] = "1c2d3babcf4f750c",
            ["25v0"] = "4c0883e11e7aae21",
            ["16v1"] = "c21744ed3a394f95",
            ["17v1"] = "8dfae08d4aceff7a",
            ["18v1"] = "9a5639e30bf9b135",
            ["19v1"] = "f4b75bd255a75b53",
            ["20v1"] = "5eb75e4468979c34",
            ["21v1"] = "b4f7dfc724128bc3",
            ["22v1"] = "ae4b5d83f38dccd2",
            ["23v1"] = "6df2695998dca804",
            ["24v1"] = "84ec044e302c1adc",
            ["25v1"] = "10db04f3b9dd87a1",
        };

        [Test]
        public void LayoutFingerprintsArePinned()
        {
            var keys = Enumerable.Range(1, 25).Select(stage => (stage, 0))
                .Concat(Enumerable.Range(16, 10).Select(stage => (stage, 1)));
            var actual = new StringBuilder();
            var mismatches = new List<string>();
            foreach ((int stage, int version) in keys)
            {
                string key = $"{stage}v{version}";
                string value = Fingerprint(stage, version);
                actual.Append($"            [\"{key}\"] = \"{value}\",\n");
                if (!Pinned.TryGetValue(key, out string expected) || expected != value)
                    mismatches.Add(key);
            }
            Assert.IsEmpty(mismatches, "배치 지문이 고정값과 다르다. 현재 값:\n" + actual);
        }
    }
}
