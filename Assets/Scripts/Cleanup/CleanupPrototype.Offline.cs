using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    // 오프라인 정산 시작·마무리 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupPrototype
    {
        /// <summary>정산이 끝난 뒤 화면을 새 격자로 다시 만들고 청소를 이어 간다(보스 파편처럼 배치가 달라졌을 수 있다).</summary>
        private void ResumeAfterOffline()
        {
            RebuildStageViews();

            robot.position = ToWorld(cell);
            beam.enabled = false;
            pulseFlash.enabled = false;
            cutterFlash.enabled = false;
            shots.Reset();
            engine.color = mint;
            phase = Phase.Seeking;
            BeginStage();
            hud.Refresh(run);
            UpdateLens();
            FollowRobot();
        }

        private void ApplyOffline(long since, long now)
        {
            // 기기 시각이 저장 시각보다 이전이면 정산하지 않고 기준 시각만 새로 저장한다.
            double elapsed = (now - since) / 1000d;
            if (elapsed <= 0d)
            {
                SaveProgress(now);
                return;
            }

            run.Visitors.NoteAway(elapsed);
            settleFrom = run.Info.Name;
            settleCredited = run.CreditedScrap;
            settleBest = run.BestStage;
            settleJourney = run.JourneyBest;
            settleLevels = CleanupOffline.Levels(run);
            settleNow = now;
            settleCapped = elapsed > run.Research.OfflineCapSeconds;
            settling = new CleanupOffline.Session(grid, run, removed, cell,
                System.Math.Min(elapsed, run.Research.OfflineCapSeconds));
            // 정산 상한을 넘은 시간도 출격 부스터는 실제 시각대로 줄어든다(정산 끝에 함께 반영).
            settleBoostOverflow = System.Math.Max(0d, elapsed - run.Research.OfflineCapSeconds);
            // 대부분은 첫 프레임 안에 끝난다. 끝나지 않으면 Update에서 프레임마다 이어 계산하고 "정산 중"을 보여 준다.
            if (settling.Step(SettleBudgetMs))
                FinishOffline();
            else
                hud.ShowSettling(true);
        }

        private void FinishOffline()
        {
            grid = settling.Grid;
            cell = settling.Cell;
            CleanupOffline.Result result = settling.Result;
            // 개발 빌드에서만 정산 시간을 남긴다(실기기 Build and Run의 로그로 확인).
            if (Debug.isDebugBuild)
                Debug.Log($"Offline settlement {settling.TotalMs:0.0} ms over {settling.Steps} frames, {result.Debris} debris.");
            settling = null;
            hud.ShowSettling(false);
            // 오프라인이 보스전 도중에 끝났으면 보스전은 처음부터 다시 시작한다.
            if (run.InBossFight && grid.HasBoss && (grid.Remaining != CleanupStage.Build(run.Stage, run.LayoutVersion).Remaining || removed.Count > 0))
                RestartStage();

            run.ConsumeBoost(settleBoostOverflow);
            settleBoostOverflow = 0d;
            SaveProgress(settleNow);
            NoteJourney(settleJourney);
            NoteArrival(settleJourney);
            NoteCosmetics(settleBest);
            bool spent = result.AcquiredWeapons != 0 || result.UpgradeScrap > 0d || result.Draws > 0 || result.Merges > 0;
            if (result.Debris > 0 || result.StagesCleared > 0 || result.BossFails > 0 || spent)
            {
                // 복귀 요약. 시작 화면이 보이는 동안에는 미뤘다가 시작 화면이 완전히 사라진 뒤 연다(AND-003).
                double earned = run.CreditedScrap - settleCredited;
                int[] upgradesAfter = run.Upgrades.Levels;
                int[] levelsAfter = CleanupOffline.Levels(run);
                NoteTraitResearch(settleLevels, levelsAfter);
                string from = settleFrom, to = run.Info.Name;
                bool capped = settleCapped;
                int capMinutes = (int)(run.Research.OfflineCapSeconds / 60d);
                bool farming = run.Farming, canReturn = run.CanReturn;
                pendingSummary = () =>
                {
                    hud.ShowReturnSummary(result, earned, upgradesAfter, levelsAfter, from, to, capped, capMinutes, farming, canReturn);
                    PresentOfflineBonus(System.Math.Max(0d, earned), result.Chips + result.CrateParts, result.Chips + result.CrateChips);
                };
                ShowPendingSummary();
            }
            if (result.BossFails > 0)
            {
                run.Hints.NoteBossFail();
                stalledGlow = true;
            }
        }
    }
}
