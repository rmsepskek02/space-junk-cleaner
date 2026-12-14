using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>튜토리얼 말풍선 규칙과 저장 형식 11(본 안내 비트, 이전 저장 이행).</summary>
    internal sealed class HintTests
    {
        private static int Bit(HintKind kind) => 1 << (int)kind;

        private static CleanupSaveData Complete(CleanupSaveData data)
        {
            data.savedAtUtcMs = 1_700_000_000_000L;
            data.auxiliary ??= new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            data.weaponCopies ??= new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.cell = new StageInfo(data.stage, data.layoutVersion).StartCell;
            return data;
        }

        [Test]
        public void NewRunStartsWithManualWeapons()
        {
            var run = new CleanupRun(null, 10);
            Assert.IsFalse(run.AutoDraw, "새 진행은 직접 뽑아 본다.");
            Assert.IsFalse(run.AutoMerge, "새 진행은 직접 합성해 본다.");
            Assert.AreEqual(0, run.Hints.Seen);
        }

        [Test]
        public void FirstScrapShowsUpgradeOnce()
        {
            var run = new CleanupRun(null, 10);
            Assert.IsNull(run.Hints.Next(run, 0));
            while (run.Hints.Next(run, 0) == null)
                run.CreditCleanup(1d);
            Assert.AreEqual(HintKind.Upgrade, run.Hints.Next(run, 0));
            run.Hints.Shown(HintKind.Upgrade);
            Assert.IsNull(run.Hints.Next(run, 0), "본 안내는 다시 뜨지 않는다.");
        }

        [Test]
        public void BossHintsComeFirst()
        {
            CleanupRun run = TestRuns.Run(5);
            Assert.AreEqual(HintKind.BossEntry, run.Hints.Next(run, 3));
            run.Hints.Shown(HintKind.BossEntry);
            run.Hints.NoteBossFail();
            Assert.AreEqual(HintKind.BossFail, run.Hints.Next(run, 3));
            run.Hints.Shown(HintKind.BossFail);
            Assert.AreEqual(HintKind.Mission, run.Hints.Next(run, 3));
            run.Hints.Shown(HintKind.Mission);
            run.Hints.NoteBossFail();
            Assert.IsNull(run.Hints.Next(run, 3), "실패 안내는 한 번만.");
        }

        [Test]
        public void InterruptedHintShowsAgain()
        {
            CleanupRun run = TestRuns.Run(5);
            run.Hints.Shown(HintKind.BossEntry);
            run.Hints.NoteBossFail();
            Assert.AreEqual(HintKind.BossFail, run.Hints.Next(run, 0));
            run.Hints.Shown(HintKind.BossFail);
            run.Hints.Interrupted(HintKind.BossFail);
            Assert.AreEqual(HintKind.BossFail, run.Hints.Next(run, 0), "다른 창에 밀려 닫힌 안내는 다시 띄운다(AND-T05).");
            run.Hints.Shown(HintKind.BossFail);
            Assert.AreNotEqual(HintKind.BossFail, run.Hints.Next(run, 0));
        }

        [Test]
        public void RunReachedKeepsBossStageWhileFarming()
        {
            CleanupRun run = TestRuns.Run(5);
            Assert.AreEqual(5, run.RunReached);
            run.FailBoss(10);
            Assert.AreEqual(1, run.Stage);
            Assert.AreEqual(5, run.RunReached, "보스 실패 뒤 반복 청소 중에도 이번 회차 최고는 1-5다(AND-T06).");
            run.ContinueFarm(10);
            Assert.AreEqual(5, run.RunReached);
        }

        [Test]
        public void HintLinesFitBubble()
        {
            foreach (HintKind kind in System.Enum.GetValues(typeof(HintKind)))
                foreach (string line in CleanupHints.Text(kind).Split('\n'))
                    Assert.LessOrEqual(line.Replace(" ", "").Length, CleanupHints.MaxLineGlyphs, $"{kind} 줄이 길어 낱말 중간에서 잘린다(AND-T11): {line}");
        }

        [Test]
        public void KoreanRoParticleFollowsFinalConsonant()
        {
            Assert.AreEqual("레일건으로", CleanupKorean.WithRo("레일건"));
            Assert.AreEqual("드론으로", CleanupKorean.WithRo("드론"));
            Assert.AreEqual("회전 커터로", CleanupKorean.WithRo("회전 커터"));
            Assert.AreEqual("드릴로", CleanupKorean.WithRo("드릴"), "ㄹ 받침은 '로'");
            Assert.AreEqual("Laser로", CleanupKorean.WithRo("Laser"));
            foreach (Achievement a in CleanupAchievements.All)
                StringAssert.DoesNotContain("건로", a.Title, "AND-T08");
        }

        [Test]
        public void ManualDrawThenAutoDraw()
        {
            CleanupSaveData data = TestRuns.Save(3);
            data.autoDraw = false;
            data.autoMerge = false;
            data.parts = 20;
            data.hintsSeen = Bit(HintKind.Upgrade);
            var run = new CleanupRun(Complete(data), 10);
            Assert.AreEqual(HintKind.Draw, run.Hints.Next(run, 0));
            run.Hints.Shown(HintKind.Draw);
            run.TryDraw();
            Assert.AreNotEqual(HintKind.AutoDraw, run.Hints.Next(run, 0), "한 번 뽑고는 아직 자동 안내를 하지 않는다.");
            run.TryDraw();
            Assert.AreEqual(HintKind.AutoDraw, run.Hints.Next(run, 0));
            run.ToggleAutoDraw();
            Assert.AreNotEqual(HintKind.AutoDraw, run.Hints.Next(run, 0), "이미 켰으면 알리지 않는다.");
        }

        [Test]
        public void ReturnAndResearchHints()
        {
            CleanupSaveData data = TestRuns.Save(12);
            data.runChips = CleanupResearch.ReturnThreshold;
            data.hintsSeen = Bit(HintKind.Upgrade) | Bit(HintKind.BossEntry);
            var run = new CleanupRun(Complete(data), 10);
            Assert.AreEqual(HintKind.Return, run.Hints.Next(run, 0));
            run.Hints.Shown(HintKind.Return);
            run.Return(10);
            Assert.AreEqual(HintKind.Research, run.Hints.Next(run, 0));
        }

        [Test]
        public void NewSaveFromVersionTenSeesNothing()
        {
            CleanupSaveData data = Complete(TestRuns.Save(1));
            data.version = 10;
            data.hintsSeen = 0;
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(restored);
            Assert.AreEqual(CleanupSave.Version, restored.version);
            Assert.AreEqual(0, restored.hintsSeen);
            Assert.AreEqual(data.layoutVersion, restored.layoutVersion, "형식 10 → 11은 배치 버전을 건드리지 않는다.");
        }

        [Test]
        public void ProgressedVersionTenSaveMarksPassedHints()
        {
            CleanupSaveData data = TestRuns.Save(30, upgrades: new[] { 12, 3, 2, 1 });
            data.version = 10;
            data.returns = 2;
            data.drawCount = 4;
            data.autoDraw = true;
            data.autoMerge = true;
            data.missionClaimed = 1;
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(Complete(data)));
            Assert.IsNotNull(restored);
            var hints = new CleanupHints(restored.hintsSeen);
            foreach (HintKind kind in System.Enum.GetValues(typeof(HintKind)))
                Assert.IsTrue(hints.IsSeen(kind), $"{kind}는 이미 지난 안내다.");
            Assert.IsTrue(restored.autoDraw, "이전 저장의 자동 설정은 그대로다.");
        }

        [Test]
        public void EarlyVersionTenSaveKeepsLaterHints()
        {
            CleanupSaveData data = TestRuns.Save(4, upgrades: new[] { 3, 0, 0, 0 });
            data.version = 10;
            int seen = CleanupSave.Decode(JsonUtility.ToJson(Complete(data))).hintsSeen;
            var hints = new CleanupHints(seen);
            Assert.IsTrue(hints.IsSeen(HintKind.Upgrade));
            Assert.IsFalse(hints.IsSeen(HintKind.BossEntry));
            Assert.IsFalse(hints.IsSeen(HintKind.Return));
            Assert.IsFalse(hints.IsSeen(HintKind.Offline));
        }

        [Test]
        public void HintsSurviveSaveRoundTrip()
        {
            CleanupRun run = TestRuns.Run(3);
            run.Hints.Shown(HintKind.Upgrade);
            run.Hints.Shown(HintKind.Mission);
            CleanupGrid grid = CleanupStage.Build(3);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new System.Collections.Generic.List<Vector2Int>(),
                run.Info.StartCell, 1_700_000_000_000L);
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(saved));
            var again = new CleanupRun(restored, grid.Remaining);
            Assert.AreEqual(run.Hints.Seen, again.Hints.Seen);
        }
    }
}
