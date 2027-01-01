using System;

namespace SpaceJunkCleaner
{
    internal enum StageProgression { Advance, FailBoss, ContinueFarm, RepeatFarm }

    /// <summary>
    /// 온라인과 오프라인에서 선택한 진행에 맞춰 새 격자를 만든 뒤 회차 상태를 전환한다.
    /// 알림, 자동 소비, 누적 기록은 진행 방식을 아는 호출자가 처리한다.
    /// </summary>
    internal static class CleanupStageTransition
    {
        public static int Apply(ref CleanupGrid grid, CleanupRun run, StageProgression progression)
        {
            int destination = progression is StageProgression.FailBoss or StageProgression.RepeatFarm
                ? run.ChapterStart : run.Stage + 1;
            grid = CleanupStage.Build(destination);
            switch (progression)
            {
                case StageProgression.Advance:
                    return run.AdvanceStage(grid.Remaining);
                case StageProgression.FailBoss:
                    run.FailBoss(grid.Remaining);
                    break;
                case StageProgression.ContinueFarm:
                    run.ContinueFarm(grid.Remaining);
                    break;
                case StageProgression.RepeatFarm:
                    run.RepeatFarm(grid.Remaining);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(progression), progression, null);
            }
            return 0;
        }
    }
}
