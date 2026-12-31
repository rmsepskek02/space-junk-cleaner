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
        internal static string Fingerprint(int stage, int layoutVersion)
        {
            CleanupGrid grid = CleanupStage.Build(stage, layoutVersion);
            var text = new StringBuilder($"{grid.Width}x{grid.Height} boss={grid.HasBoss}@{grid.BossCenter}\n");
            // 데이터 칩 보관함(12-14)은 보급 상자 칸을 바꾼 것이라 칸·체력·저장 좌표가 같다. 지문에는 상자로 적어 배치 고정을 유지한다.
            foreach (var (cell, debris) in grid.DebrisCells.OrderBy(e => e.Key.y).ThenBy(e => e.Key.x))
            {
                DebrisSpecial special = debris.Special == DebrisSpecial.DataChip ? DebrisSpecial.Crate : debris.Special;
                text.Append($"{cell.x},{cell.y} {debris.Kind} {special} {debris.IsBoss}\n");
            }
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
            ["26v0"] = "fea8e2ce3db23e6c",
            ["27v0"] = "0fa45dd04e8cb561",
            ["28v0"] = "8c190972325c0322",
            ["29v0"] = "31fe5e8b5596506a",
            ["30v0"] = "85fe417ddc88e542",
            ["31v0"] = "61414767cc534e13",
            ["32v0"] = "ed5e765038c0bd4b",
            ["33v0"] = "344c90ede67f86ab",
            ["34v0"] = "6df4f6bbc9e25008",
            ["35v0"] = "7b8fb601cfa12cd5",
            ["36v0"] = "d3c25645f55ef08b",
            ["37v0"] = "38dc79d160917f68",
            ["38v0"] = "09b341131990fad3",
            ["39v0"] = "38b95810df8491bf",
            ["40v0"] = "6d82287b789dfe03",
            ["41v0"] = "465b1ccc74fc0735",
            ["42v0"] = "f1938c7186a344f1",
            ["43v0"] = "7c3f108d0d8cbe76",
            ["44v0"] = "6be8b54f33715809",
            ["45v0"] = "b30554cf247f0e4f",
            ["46v0"] = "938f3df28994ed44",
            ["47v0"] = "0e2ad8b5b73c51ff",
            ["48v0"] = "e2a3996d1309e26c",
            ["49v0"] = "07f41fa0f2548460",
            ["50v0"] = "14679088ecdebb41",
            ["51v0"] = "c88e978718db1ffe",
            ["52v0"] = "5d9bb2faa4b661ce",
            ["53v0"] = "2b8369adf1f03feb",
            ["54v0"] = "27cd1ec2b3aa8ae3",
            ["55v0"] = "133c0aaff79fc66b",
            ["56v0"] = "c3b7ed20c88acfd5",
            ["57v0"] = "b7dd96df77887ee2",
            ["58v0"] = "70eb181a0b129c73",
            ["59v0"] = "0ef9555564429048",
            ["60v0"] = "3b880bdd1c5d293f",
            ["61v0"] = "3ed86fac25902c5b",
            ["62v0"] = "d3b1984c8e2ce785",
            ["63v0"] = "7f6ef188a1feaaf0",
            ["64v0"] = "621e743932229f76",
            ["65v0"] = "063d8049a525ebeb",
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
            ["26v1"] = "7039f27359e78fcf",
            ["27v1"] = "3d42afaa6bf822af",
            ["28v1"] = "6da0593677c4f5d5",
            ["29v1"] = "7fe99d764556943d",
            ["30v1"] = "ffecfd7fd307a335",
            ["31v1"] = "0467bbe8fdd5879e",
            ["32v1"] = "9cb681f3993ec97e",
            ["33v1"] = "2366cb0765b2d39b",
            ["34v1"] = "8ae4da79bd7f8e17",
            ["35v1"] = "0f95adeefd2b7f95",
            ["36v1"] = "576a66b347e20c77",
            ["37v1"] = "d62cf62b6a776e56",
            ["38v1"] = "a11d4c8234a65f73",
            ["39v1"] = "1be2e26fcf612f33",
            ["40v1"] = "10de87b52dcc4e97",
            ["41v1"] = "bcbcf004648b3bac",
            ["42v1"] = "47161f7605c053e0",
            ["43v1"] = "3dc6a6c2bc4e841a",
            ["44v1"] = "070c4dc95b6daa4d",
            ["45v1"] = "84123c727aa99849",
            ["46v1"] = "9c426e55cd586ce9",
            ["47v1"] = "9067d52a0059feb0",
            ["48v1"] = "6ba21f8f22f1278b",
            ["49v1"] = "ea5f3e2f21fa18e5",
            ["50v1"] = "a8a07d482fe1b5b7",
            ["51v1"] = "f8979d0744c5a688",
            ["52v1"] = "b1014b7478c96358",
            ["53v1"] = "3a844fa6c36bd8ce",
            ["54v1"] = "ff1ba460c50ada33",
            ["55v1"] = "03db4748e1a7e5c4",
            ["56v1"] = "7636cf9bee840efb",
            ["57v1"] = "04fe0cdeb3c9dc38",
            ["58v1"] = "e11c276e89f66f76",
            ["59v1"] = "5f0a71d6a15e0c0e",
            ["60v1"] = "417289d421ee103e",
            ["61v1"] = "a35f9459550e2c56",
            ["62v1"] = "99b999d3b3277162",
            ["63v1"] = "1b0c46f043c1d849",
            ["64v1"] = "447255d6ef95181a",
            ["65v1"] = "cc75f68be1753bba",
        };

        [Test]
        public void LayoutFingerprintsArePinned()
        {
            var keys = Enumerable.Range(1, 65).Select(stage => (stage, 0))
                .Concat(Enumerable.Range(16, 50).Select(stage => (stage, 1)));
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
