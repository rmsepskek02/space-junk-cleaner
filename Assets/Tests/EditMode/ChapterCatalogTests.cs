using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 챕터 데이터(Resources/CleanupChapters)가 있는 모든 목적지를 같은 기준으로 본다.
    /// 새 목적지를 더하면 Destinations에 한 줄을 추가한다.
    /// </summary>
    internal sealed class ChapterCatalogTests
    {
        private static readonly (int Chapter, string Name, BossKind Kind, string Boss)[] Destinations =
        {
            (4, "달", BossKind.Barrier, "고장 난 달 채굴기"),
            (5, "금성", BossKind.Reflect, "금성 관측소 모듈"),
            (6, "수성", BossKind.Rampage, "폭주 관측 위성"),
            (7, "화성", BossKind.TimeBomb, "화성 수송선 잔해"),
            (8, "소행성대", BossKind.Gravity, "폐선별기 모듈"),
            (9, "목성", BossKind.Sway, "목성 관측선"),
            (10, "토성 고리", BossKind.Split, "폐채굴선"),
            (11, "토성 관측 구역", BossKind.Charge, "폐관측소 모듈"),
            (12, "천왕성", BossKind.Station, "천왕성 중계 모듈"),
            (13, "해왕성", BossKind.Charge, "외곽 관측 기지 코어"),
            (14, "명왕성", BossKind.Freeze, "빙결 시추기"),
            (15, "아로코트", BossKind.Twin, "쌍둥이 중계핵"),
            (16, "태양권 경계", BossKind.Resonance, "떠도는 신호탑"),
            (17, "오르트 구름", BossKind.IceShell, "잠든 혜성 핵"),
            (18, "떠돌이 행성", BossKind.Darkness, "꺼진 등대"),
            (19, "프록시마", BossKind.Flare, "과열된 답신기"),
            (20, "프록시마 b", BossKind.Dawn, "돌고 도는 답장 탑"),
            (21, "알파 센타우리", BossKind.ThreeDots, "꽉 찬 수거기"),
            (22, "바너드별", BossKind.ThickDoor, "문 닫은 여관"),
            (23, "루만 16", BossKind.CloudCoat, "날씨 기계"),
            (24, "시리우스", BossKind.Glare, "빛에 취한 집열기"),
            (25, "에리다누스자리 엡실론", BossKind.DustBelt, "새집 짓는 기계"),
        };

        private static IEnumerable<int> Chapters => Destinations.Select(d => d.Chapter);
        private static int FirstStage(int chapter) => (chapter - 1) * CleanupStage.StagesPerChapter + 1;
        private static int BossStage(int chapter) => chapter * CleanupStage.StagesPerChapter;

        [Test]
        public void EveryDestinationHasChapterData([ValueSource(nameof(Chapters))] int chapter)
        {
            var destination = Destinations.Single(d => d.Chapter == chapter);
            Assert.AreEqual(1, CleanupChapter.LatestLayout(chapter), $"{destination.Name} 챕터 에셋이 없다.");
            for (int stage = FirstStage(chapter); stage <= BossStage(chapter); stage++)
            {
                var info = new StageInfo(stage);
                Assert.AreEqual(destination.Name, info.ChapterName, info.Name);
                Assert.IsNotNull(info.Definition?.backdrop, $"{info.Name} 배경이 없다.");
                Assert.IsNotNull(info.Definition?.debris, $"{info.Name} 배치 규칙이 없다.");
            }
            var boss = new StageInfo(BossStage(chapter));
            Assert.AreEqual(destination.Boss, CleanupBoss.Name(boss));
            Assert.AreEqual(destination.Kind, CleanupBoss.Kind(boss));
            Assert.IsNotNull(boss.Boss.body, "보스 외형이 없다.");
            if (destination.Kind == BossKind.Satellite)
            {
                Assert.IsNotNull(boss.Boss.fragment, "파편 외형이 없다.");
                Assert.GreaterOrEqual(boss.Boss.maximumFragments, boss.Boss.minimumFragments);
                Assert.Greater(boss.Boss.minimumFragments, 0);
            }
        }

        [Test]
        public void BackgroundsDoNotRepeatTheBossBody([ValueSource(nameof(Chapters))] int chapter)
        {
            var boss = new StageInfo(BossStage(chapter)).Boss;
            for (int stage = FirstStage(chapter); stage <= BossStage(chapter); stage++)
                Assert.AreNotEqual(boss.body, new StageInfo(stage).Definition.backdrop);
        }

        [Test]
        public void LayoutIsReproducibleAndDiffersFromCommon([ValueSource(nameof(Chapters))] int chapter)
        {
            int changed = 0;
            for (int stage = FirstStage(chapter); stage <= BossStage(chapter); stage++)
            {
                string latest = StageLayoutTests.Describe(CleanupStage.Build(stage, 1));
                Assert.AreEqual(latest, StageLayoutTests.Describe(CleanupStage.Build(stage, 1)));
                if (latest != StageLayoutTests.Describe(CleanupStage.Build(stage, 0)))
                    changed++;
            }
            Assert.Greater(changed, 0, "챕터 데이터가 배치에 반영되지 않았다.");
        }

        [Test]
        public void PreviousBossClearEntersNewLayout([ValueSource(nameof(Chapters))] int chapter)
        {
            int previousBoss = FirstStage(chapter) - 1;
            CleanupRun run = TestRuns.Run(previousBoss);
            run.AdvanceStage(CleanupStage.Build(previousBoss + 1).Remaining);
            Assert.AreEqual(FirstStage(chapter), run.Stage);
            Assert.AreEqual(1, run.LayoutVersion);
            Assert.AreEqual(Destinations.Single(d => d.Chapter == chapter).Name, run.Info.ChapterName);
        }

        [Test]
        public void SavesFromBothLayoutsAreReadable([ValueSource(nameof(Chapters))] int chapter, [Values(0, 1)] int layout)
        {
            int stage = FirstStage(chapter) + 2;
            CleanupGrid grid = CleanupStage.Build(stage, layout);
            CleanupSaveData data = TestRuns.Save(stage, layoutVersion: layout);
            data.cell = new StageInfo(stage, layout).StartCell;
            data.removed = grid.DebrisCells.Where(e => e.Key == e.Value.Origin).Select(e => e.Key).Take(3).ToArray();
            data.savedAtUtcMs = 1_700_000_000_000L;
            data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(restored);
            Assert.AreEqual(layout, new CleanupRun(restored, grid.Remaining).LayoutVersion);
        }

        [Test]
        public void StrongSaveClearsBossOffline([ValueSource(nameof(Chapters))] int chapter)
        {
            int start = BossStage(chapter) - 1;
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(BossStage(chapter)).HealthMultiplier * 3d);
            CleanupGrid grid = CleanupStage.Build(start);
            var run = new CleanupRun(TestRuns.Save(start, upgrades: new[] { attack, 20, 10, 5 }, research: research), grid.Remaining);
            var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, 30d * 60d);
            for (int guard = 0; guard < 50_000_000 && run.Stage <= BossStage(chapter); guard++)
                if (session.Step(0.02d))
                    break;
            Assert.AreEqual(BossStage(chapter) + 1, run.Stage, "보스 스테이지를 넘지 못했다.");
            Assert.AreEqual(0, session.Result.BossFails);
            Assert.AreEqual(1, session.Result.BossKills);
        }

        // ---- 목적지별 특징 ----

        [TestCase(31)]
        [TestCase(32)]
        [TestCase(34)]
        [TestCase(54)]
        [TestCase(64)]
        public void StagesStartWithSupplyCrates(int stage)
        {
            CleanupGrid grid = CleanupStage.Build(stage);
            Assert.IsTrue(grid.DebrisCells.Any(e => grid.SpecialAt(e.Key) == DebrisSpecial.Crate), $"{new StageInfo(stage).Name}에 보급 상자가 없다.");
        }

        [TestCase(38)]
        [TestCase(39)]
        [TestCase(40)]
        [TestCase(48)]
        [TestCase(49)]
        [TestCase(50)]
        public void StagesHaveAdjacentFuel(int stage)
        {
            CleanupGrid grid = CleanupStage.Build(stage);
            var fuel = grid.DebrisCells.Where(e => grid.SpecialAt(e.Key) == DebrisSpecial.Fuel).Select(e => e.Key).ToList();
            Assert.IsTrue(fuel.Any(a => fuel.Contains(a + Vector2Int.right) || fuel.Contains(a + Vector2Int.up)),
                $"{new StageInfo(stage).Name}에 맞닿은 연료통이 없다.");
        }

        /// <summary>천왕성 12-2~12-5는 행 간격 4로 무리 줄이 맞닿아 가로로 긴 띠가 층층이 쌓인다.</summary>
        [TestCase(57)]
        [TestCase(58)]
        [TestCase(59)]
        [TestCase(60)]
        public void UranusDebrisFormsLongBands(int stage)
        {
            CleanupGrid grid = CleanupStage.Build(stage);
            var rows = grid.DebrisCells.Where(e => !e.Value.IsBoss).GroupBy(e => e.Key.y)
                .ToDictionary(g => g.Key, g => g.Max(e => e.Key.x) - g.Min(e => e.Key.x));
            var ys = rows.Keys.OrderBy(y => y).ToList();
            for (int i = 1; i < ys.Count; i++)
                Assert.LessOrEqual(ys[i] - ys[i - 1] - 1, 2, $"{new StageInfo(stage).Name}: 띠 사이가 {ys[i] - ys[i - 1] - 1}줄 비었다.");
            Assert.GreaterOrEqual(rows.Values.Count(width => width >= 10), 3, $"{new StageInfo(stage).Name}: 가로로 긴 띠가 없다.");
        }
    }
}
