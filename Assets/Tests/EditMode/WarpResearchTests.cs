using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>워프 좌표 연구와 좌표 기록 장치(12-15).</summary>
    internal sealed class WarpResearchTests
    {
        /// <summary>best 스테이지까지 가 본 진행. 지금 회차는 stage, 귀환할 수 있을 만큼 칩을 적립해 둔다.</summary>
        private static CleanupRun Run(int best, int warp, int record = 0, int stage = 3, int runChips = 50)
        {
            int[] research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Warp] = warp;
            research[(int)ResearchKind.WarpRecord] = record;
            CleanupSaveData save = TestRuns.Save(stage, research: research);
            save.BestIndex = best;
            save.runChips = runChips;
            return new CleanupRun(save, 10);
        }

        private const int Moon = 16; // 4-1

        [Test]
        public void WarpUnlocksAtMoonAndRecordAfterFirstWarpLevel()
        {
            Assert.IsFalse(Run(Moon - 1, 0).ResearchUnlocked(ResearchKind.Warp), "달 도착 전에 워프가 열렸다.");
            Assert.IsTrue(Run(Moon, 0).ResearchUnlocked(ResearchKind.Warp));
            Assert.IsFalse(Run(Moon, 0).ResearchUnlocked(ResearchKind.WarpRecord));
            Assert.IsTrue(Run(Moon, 1).ResearchUnlocked(ResearchKind.WarpRecord));
            Assert.AreEqual(CleanupJourney.FinalChapter - 1, CleanupResearch.MaxLevel(ResearchKind.Warp), "마지막 여행 챕터까지.");
            Assert.AreEqual(10, CleanupResearch.MaxLevel(ResearchKind.WarpRecord));
            CollectionAssert.Contains(CleanupResearch.All, ResearchKind.Warp);
            CollectionAssert.Contains(CleanupResearch.All, ResearchKind.WarpRecord);
            Assert.AreEqual("자원", CleanupResearch.Group(ResearchKind.Warp));
        }

        [Test]
        public void MaxChapterIsLimitedByResearchBossRecordAndNeptune()
        {
            Assert.AreEqual(1, Run(Moon, 0).MaxWarpChapter);
            Assert.AreEqual(3, Run(Moon, 2).MaxWarpChapter, "연구 2레벨이면 3챕터까지.");
            // 4-1 도착 = 3챕터 보스까지 깼다 → 최대 4챕터.
            Assert.AreEqual(4, Run(Moon, 12).MaxWarpChapter, "역대 보스 기록 + 1을 넘었다.");
            Assert.AreEqual(4, Run(Moon + 4, 12).MaxWarpChapter, "4챕터 보스 전인데 5챕터가 열렸다.");
            Assert.AreEqual(5, Run(Moon + 5, 12).MaxWarpChapter);
            Assert.AreEqual(CleanupJourney.FinalChapter, Run(CleanupJourney.FinalStage + 30, CleanupJourney.FinalChapter - 1).MaxWarpChapter, "순찰 안으로 건너뛰었다.");
        }

        [Test]
        public void MissedChipsSumSkippedStagesAndRecoveryRounds()
        {
            // 1챕터: 1×4 + 3 = 7, 2챕터: 14 → 3챕터 출발이면 21.
            Assert.AreEqual(0, CleanupWarp.MissedChips(1));
            Assert.AreEqual(7, CleanupWarp.MissedChips(2));
            Assert.AreEqual(21, CleanupWarp.MissedChips(3));
            (int missed, int recovered) = Run(Moon, 3, record: 5).WarpChips(3);
            Assert.AreEqual(21, missed);
            Assert.AreEqual(10, recovered, "50% 회수는 내림.");
            Assert.AreEqual(21, Run(Moon, 3, record: 10).WarpChips(3).Recovered);
            Assert.AreEqual(0, Run(Moon, 3).WarpChips(3).Recovered);
        }

        [Test]
        public void StartScrapIsEightyPercentOfSkippedStageScrap()
        {
            Assert.AreEqual(0d, CleanupWarp.StartScrap(1, 1d));
            double skipped = 0d;
            for (int stage = 1; stage <= 15; stage++)
            {
                double expected = 0d;
                foreach (var entry in CleanupStage.Build(stage).DebrisCells)
                    expected += entry.Value.Reward;
                Assert.AreEqual(expected, CleanupWarp.StageScrap(stage), 1e-6);
                skipped += expected;
            }
            Assert.AreEqual(System.Math.Floor(skipped * 0.8d), CleanupWarp.StartScrap(4, 1d), 1e-6);
            Assert.Greater(CleanupWarp.StartScrap(4, 1.2d), CleanupWarp.StartScrap(4, 1d), "고철 분석 연구가 반영되지 않았다.");
            Assert.Greater(CleanupWarp.StartScrap(13, 1d), CleanupWarp.StartScrap(4, 1d));
            Assert.IsFalse(double.IsInfinity(CleanupWarp.StartScrap(13, 1d)));

            int[] research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Launch] = 2;
            research[(int)ResearchKind.Analysis] = 1;
            CleanupRun run = TestRuns.Run(3, research: research);
            Assert.AreEqual(200d + CleanupWarp.StartScrap(4, 1.2d), run.WarpStartScrap(4), 1e-6, "출격 준비 고철을 더해야 한다.");
        }

        [Test]
        public void ReturnWarpsToChosenChapterWithoutCountingSkippedStages()
        {
            CleanupRun run = Run(Moon + 5, 5, record: 5, stage: Moon + 2, runChips: 40);
            long debris = run.Missions.Stat(MissionStat.Debris);
            long bosses = run.Missions.Stat(MissionStat.BossKills);
            int partsBefore = run.Parts;
            int chipsBefore = run.Chips;
            double expectedScrap = run.WarpStartScrap(3);
            int gained = run.Return(10, 3);

            Assert.AreEqual(40, gained);
            Assert.AreEqual(chipsBefore + 40, run.Chips);
            Assert.AreEqual(11, run.Stage, "3-1에서 출발해야 한다.");
            Assert.AreEqual(10, run.RunCleared, "건너뛴 스테이지에서 칩이 다시 나온다.");
            Assert.AreEqual(expectedScrap, run.Scrap, 1e-6);
            Assert.AreEqual(10, run.RunChips, "돌려받는 칩(21의 50%)이 이번 회차에 들어가야 한다.");
            Assert.AreEqual(partsBefore + 10, run.Parts, "부품도 같은 비율로 돌려받아야 한다.");
            Assert.AreEqual(debris, run.Missions.Stat(MissionStat.Debris));
            Assert.AreEqual(bosses, run.Missions.Stat(MissionStat.BossKills), "건너뛴 보스를 임무에 셌다.");
            Assert.AreEqual(Moon + 5, run.BestStage);
            Assert.AreEqual(3, run.WarpChapter);

            // 3-1을 깨면 처음 깬 스테이지라 칩을 받는다.
            Assert.AreEqual(3, run.AdvanceStage(10));
        }

        [Test]
        public void ReturnClampsChapterAndPlainReturnStartsAtOne()
        {
            CleanupRun run = Run(Moon, 2, stage: 8);
            run.Return(10, 9);
            Assert.AreEqual(CleanupWarp.StartStage(3), run.Stage, "열리지 않은 챕터로 갔다.");

            CleanupRun plain = Run(Moon, 0, stage: 8);
            plain.Return(10);
            Assert.AreEqual(1, plain.Stage);
            Assert.AreEqual(0, plain.RunCleared);
            Assert.AreEqual(plain.Research.StartScrap, plain.Scrap);
            Assert.AreEqual(0, plain.WarpChapter, "워프 연구가 없으면 고른 값을 남기지 않는다.");
        }

        [Test]
        public void DefaultChapterIsLastChoiceOrFarthest()
        {
            CleanupRun run = Run(Moon + 10, 4, stage: 8);
            Assert.AreEqual(5, run.DefaultWarpChapter, "처음에는 가장 먼 곳.");
            run.Return(10, 2);
            Assert.AreEqual(2, run.DefaultWarpChapter, "마지막에 고른 값.");

            CleanupSaveData data = CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1700000000000);
            CleanupSaveData loaded = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(loaded);
            Assert.AreEqual(2, new CleanupRun(loaded, 10).DefaultWarpChapter, "저장에서 고른 값이 사라졌다.");
        }

        [Test]
        public void ConfirmTextsShowLossAndPlace()
        {
            CleanupRun run = Run(Moon, 3, record: 5);
            StringAssert.Contains("21개 중 10개만", CleanupHud.WarpLossText(run, 3));
            StringAssert.Contains("50%", CleanupHud.WarpLossText(run, 3));
            StringAssert.Contains("받지 못해요", CleanupHud.WarpLossText(Run(Moon, 3), 3));
            StringAssert.Contains("모두 받아요", CleanupHud.WarpLossText(Run(Moon, 3, record: 10), 3));
            StringAssert.Contains("4-1", CleanupHud.WarpPlaceText(4));
            Assert.AreEqual("출발  2-1", CleanupHud.WarpPlaceText(2));
        }
    }
}
