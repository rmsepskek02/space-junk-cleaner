using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>금성 5챕터(5-1~5-5). 챕터 데이터, 배치, 관측소 모듈 보스, 이전 배치 저장과 진입 흐름.</summary>
    internal sealed class VenusChapterTests
    {
        private const int Chapter = 5;
        private const int First = 21;  // 5-1
        private const int Boss = 25;   // 5-5

        [Test]
        public void VenusAssetIsLoaded()
        {
            Assert.AreEqual(1, CleanupChapter.LatestLayout(Chapter), "Resources/CleanupChapters에서 금성 에셋을 찾지 못했다.");
            for (int stage = First; stage <= Boss; stage++)
            {
                var info = new StageInfo(stage);
                Assert.AreEqual("금성", info.ChapterName, info.Name);
                Assert.IsNotNull(info.Definition?.backdrop, $"{info.Name} 배경이 없다.");
                Assert.IsNull(new StageInfo(stage, 0).ChapterName, "배치 버전 0은 공통 생성기다.");
            }
        }

        [Test]
        public void LaterStagesUseVenusEquipmentArt()
        {
            Assert.IsNull(new StageInfo(21).Definition.heavyDebris);
            Assert.IsNull(new StageInfo(22).Definition.heavyDebris);
            Sprite sensor = new StageInfo(23).Definition.heavyDebris;
            Sprite panel = new StageInfo(24).Definition.heavyDebris;
            Assert.IsNotNull(sensor);
            Assert.IsNotNull(panel);
            Assert.AreNotEqual(sensor, panel);
            Assert.AreEqual(panel, new StageInfo(25).Definition.heavyDebris);
        }

        private static double HeavyShare(int stage)
        {
            CleanupGrid grid = CleanupStage.Build(stage);
            var debris = grid.DebrisCells.Where(e => e.Key == e.Value.Origin && !e.Value.IsBoss).Select(e => e.Value).ToList();
            return debris.Count(d => d.Kind == CleanupBalance.DebrisKind.Heavy) / (double)debris.Count;
        }

        [Test]
        public void LaterStagesAreDenserWithHeavyEquipment()
        {
            Assert.Greater(HeavyShare(24), HeavyShare(21));
            Assert.Greater(HeavyShare(25), HeavyShare(21));
            Assert.AreEqual(4, new StageInfo(24).RowSpacing);
            Assert.AreEqual(4, new StageInfo(25).RowSpacing);
            Assert.Greater(new StageInfo(21).RowSpacing, new StageInfo(24).RowSpacing);
        }

        [Test]
        public void ObservatoryApproachStartsWithCrate()
        {
            CleanupGrid grid = CleanupStage.Build(24);
            Assert.IsTrue(grid.DebrisCells.Any(e => grid.SpecialAt(e.Key) == DebrisSpecial.Crate), "5-4에 보급 상자가 없다.");
        }

        [Test]
        public void SameStageBuildsSameGridAndDiffersFromCommonLayout([NUnit.Framework.Range(First, Boss)] int stage)
        {
            Assert.AreEqual(StageLayoutTests.Describe(CleanupStage.Build(stage, 1)), StageLayoutTests.Describe(CleanupStage.Build(stage, 1)));
            Assert.AreEqual(StageLayoutTests.Describe(CleanupStage.Build(stage, 0)), StageLayoutTests.Describe(CleanupStage.Build(stage, 0)));
        }

        [Test]
        public void VenusLayoutChangesTheGrid()
        {
            int changed = Enumerable.Range(First, 5).Count(stage =>
                StageLayoutTests.Describe(CleanupStage.Build(stage, 0)) != StageLayoutTests.Describe(CleanupStage.Build(stage, 1)));
            Assert.Greater(changed, 0);
        }

        [Test]
        public void ObservatoryModuleUsesReflectPattern()
        {
            // 12-15 목적지 보스 전용 패턴: 금성 관측소 모듈은 반사막.
            var info = new StageInfo(Boss);
            Assert.IsTrue(info.IsBossStage);
            Assert.AreEqual("금성 관측소 모듈", CleanupBoss.Name(info));
            Assert.AreEqual(BossKind.Reflect, CleanupBoss.Kind(info));
            Assert.AreEqual("반사막 동안 파편", CleanupBoss.Hint(CleanupBoss.Kind(info)));
            Assert.IsNotNull(info.Boss.body);
            Assert.AreEqual(20d * CleanupBoss.HealthScale(info), CleanupStage.BossStats(info).Health / CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, info).Health, 0.01d);
            Assert.IsFalse(CleanupBoss.HasVolleys(CleanupBoss.Kind(info)));
            CleanupGrid grid = CleanupStage.Build(Boss);
            Assert.IsTrue(grid.HasBoss);
            Assert.IsEmpty(CleanupBoss.PickVolley(info, grid, new HashSet<Vector2Int>(), new System.Random(1)));
            var fight = new CleanupBossFight(info, new CleanupResearch(), grid);
            Assert.IsFalse(fight.ReflectUp(5.9d));
            Assert.IsTrue(fight.ReflectUp(6d));
            Assert.IsTrue(fight.ReflectUp(8.9d));
            Assert.IsFalse(fight.ReflectUp(9.1d));
            Assert.IsFalse(fight.ShieldUp(6d), "반사막 보스는 보호막을 쓰지 않는다.");
            Assert.AreEqual(1d, fight.DamageScale(7d), "반사막은 피해를 줄이지 않는다.");
        }

        [Test]
        public void MoonBossClearEntersVenusLayout()
        {
            CleanupRun run = TestRuns.Run(20, debris: 10);
            run.AdvanceStage(CleanupStage.Build(21).Remaining);
            Assert.AreEqual(21, run.Stage);
            Assert.AreEqual(1, run.LayoutVersion);
            Assert.AreEqual("금성", run.Info.ChapterName);
        }

        [Test]
        public void OldLayoutSaveInVenusContinues()
        {
            foreach (int layout in new[] { 0, 1 })
            {
                CleanupGrid grid = CleanupStage.Build(23, layout);
                CleanupSaveData data = TestRuns.Save(23, layoutVersion: layout);
                data.cell = new StageInfo(23, layout).StartCell;
                data.removed = grid.DebrisCells.Where(e => e.Key == e.Value.Origin).Select(e => e.Key).Take(4).ToArray();
                data.savedAtUtcMs = 1_700_000_000_000L;
                data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
                data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
                CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(data));
                Assert.IsNotNull(restored, $"배치 버전 {layout}의 5-3 저장을 읽지 못했다.");
                Assert.AreEqual(layout, restored.layoutVersion);
                Assert.AreEqual(layout, new CleanupRun(restored, grid.Remaining).LayoutVersion);
            }
        }

        [Test]
        public void OfflineSettlementClearsObservatoryModule()
        {
            // 충분히 강한 저장으로 5-4에서 정산하면 관측소 모듈을 격파하고 6챕터로 넘어간다.
            int attack = (int)System.Math.Round(new StageInfo(Boss).HealthMultiplier * 3d);
            CleanupGrid grid = CleanupStage.Build(24);
            var run = new CleanupRun(TestRuns.Save(24, upgrades: new[] { attack, 20, 10, 5 }), grid.Remaining);
            var removed = new List<Vector2Int>();
            var session = new CleanupOffline.Session(grid, run, removed, run.Info.StartCell, 30d * 60d);
            for (int guard = 0; guard < 50_000_000 && run.Stage <= Boss; guard++)
                if (session.Step(0.02d))
                    break;
            Assert.AreEqual(Boss + 1, run.Stage, "5-5를 넘어가지 못했다.");
            Assert.AreEqual(0, session.Result.BossFails, "강한 저장인데 실패했다.");
            Assert.AreEqual(1, session.Result.BossKills);
            Assert.AreEqual("5-5", session.Result.LastBoss);
            Assert.AreEqual(CleanupChapter.LatestLayout(6), run.LayoutVersion, "6챕터는 최신 배치로 들어간다.");
        }
    }
}
