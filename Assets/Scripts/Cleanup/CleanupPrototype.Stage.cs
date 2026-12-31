using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    // 스테이지 시작·진행, 강화·연구 구매, 귀환·워프 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupPrototype
    {
        /// <summary>새 스테이지를 시작할 때 부른다. 보스전이면 보스 화면과 시간을 준비하고 시작 띠를 보여 준다.</summary>
        private void BeginStage()
        {
            hud.EndBossTimer();
            stageElapsed = 0f;
            bossTime = 0f;
            volley = 1;
            telegraphing = false;
            arcsLaunched = false;
            fragmentsLanded = false;
            bossEngaged = false;
            shieldShown = false;
            tunedShown = -1;
            shellShown = 0;
            lampsShown = 0;
            heatShown = 0;
            dawnShown = 0;
            dotsShown = 0;
            doorShown = false;
            cloudShown = 0;
            glareShown = false;
            reflectShown = false;
            rampageShown = false;
            grid.BossDamageScale = 1d;
            bossKind = CleanupBoss.Kind(Battle.Info);
            bossFight = null;
            if (bossView)
                Destroy(bossView.gameObject);
            bossView = null;
            if (twinView)
                Destroy(twinView.gameObject);
            twinView = null;
            chargeShown = false;
            hud.HideBossBar();
            if (!Battle.InBossFight || !grid.HasBoss)
                return;

            if (grid.IsSplit)
                CreatePartViews(TwinViewScale);
            else
                bossView = CreateBossView(grid.BossCenter, 1f);
            bossFight = new CleanupBossFight(Battle.Info, Battle.Research, grid, Battle.Challenge);
            hud.ShowBossBar(CleanupBoss.Name(Battle.Info));
            SetBossHealth();
            hud.ShowStrip(challenge != null ? $"오늘의 조건 · {CleanupChallenge.Name(challenge.Challenge.Rule)}" : $"{run.Info.Name} 보스", Danger);
            CleanupAudio.Play(Sfx.BossAlarm);
        }

        private void BuyUpgrade(UpgradeKind kind)
        {
            if (phase is Phase.Stalled or Phase.Warping)
                return;
            int bought = run.TryBuyUpgrade(kind, hud.BuyCount);
            if (bought <= 0)
                return;

            SaveProgress(UtcNow());
            hud.Refresh(run);
            effects.PlayUpgrade(robot, run.LaserTier, $"{CleanupUpgrades.Name(kind)} Lv. {CleanupNumber.Format(run.Upgrades.Level(kind))}");
            CleanupAudio.Play(Sfx.Upgrade);
            UpdateLens();
        }

        private void BuyResearch(ResearchKind kind)
        {
            if (phase == Phase.Warping)
                return;
            if (kind == ResearchKind.AutoUpgrade && run.Research.HasAutoUpgrade)
            {
                run.ToggleAutoUpgrade();
            }
            else
            {
                if (!run.TryBuyResearch(kind))
                    return;
                string level = kind == ResearchKind.AutoUpgrade ? "" : $" Lv. {CleanupNumber.Format(run.Research.Level(kind))}";
                effects.PlayUpgrade(robot, run.LaserTier, $"{CleanupResearch.Name(kind)}{level}");
                CleanupAudio.Play(Sfx.Upgrade);
            }

            SpendAndAnnounce();
            SaveProgress(UtcNow());
            hud.Refresh(run, stalled: phase == Phase.Stalled);
            UpdateLens();
        }

        // 귀환 버튼. 스테이지 전환·워프 중에는 열지 않는다(전환 중 칩 적립을 놓치지 않게).
        private void RequestReturn()
        {
            if (challenge != null)
            {
                hud.ShowStrip("도전이 끝난 뒤 귀환할 수 있어요", Danger);
                return;
            }
            if (!run.CanReturn || phase is Phase.Warping or Phase.Stalled)
                return;
            hud.ShowReturnConfirm(run);
        }

        /// <summary>
        /// 귀환 확정. 칩 지급과 초기화를 먼저 한 번에 저장한 뒤 연출을 보여 준다.
        /// 연출 중 앱이 꺼져도 저장은 이미 귀환한 상태라 칩을 두 번 받지 않는다.
        /// </summary>
        private void ConfirmReturn()
        {
            hud.CloseReturnConfirm();
            if (challenge != null)
                return;
            // 확인 창이 떠 있는 사이 스테이지를 깼으면 넘어가던 스테이지를 먼저 마무리해 그 칩도 받는다.
            if (phase == Phase.StageClear)
                NextStage();
            if (!run.CanReturn || phase is Phase.Warping or Phase.Stalled)
                return;

            // 워프 좌표(12-15): 확인 창에서 고른 챕터 1스테이지에서 출발한다.
            int chapter = Mathf.Clamp(hud.SelectedWarpChapter, 1, run.MaxWarpChapter);
            CleanupGrid first = CleanupStage.Build(CleanupWarp.StartStage(chapter));
            warpChips = run.Return(first.Remaining, chapter);
            grid = first;
            removed.Clear();
            cell = run.Info.StartCell;
            SaveProgress(UtcNow());

            beam.enabled = false;
            pulseFlash.enabled = false;
            engine.color = Violet;
            cutterFlash.enabled = false;
            shots.Reset();
            warpOrigin = robot.position;
            Face(Vector3.up);
            effects.PlayWarp(warpOrigin, Violet, 6f, WarpDuration + 0.3f);
            CleanupAudio.Play(Sfx.Warp);
            timer = WarpDuration;
            phase = Phase.Warping;
        }

        private void Warp(float delta)
        {
            timer -= delta;
            float t = Mathf.Clamp01(1f - timer / WarpDuration);
            robot.position = warpOrigin + Vector3.up * (WarpRise * t * t);
            robot.localScale = new Vector3(1f - 0.85f * t, 1f + 0.8f * t, 1f);
            if (timer <= 0f)
                FinishWarp();
        }

        private void FinishWarp()
        {
            robot.localScale = Vector3.one;
            engine.color = mint;
            RebuildStageViews();
            stalledGlow = false;
            recentStages.Clear();
            BeginStage();
            hud.ShowChipGain(warpChips, run.Chips);
            CleanupAudio.Play(Sfx.ChipGain);
            hud.OpenResearchTab();
            hud.Refresh(run);
            UpdateLens();
            phase = Phase.Seeking;
        }

        private void NextStage()
        {
            if (challenge != null)
            {
                FinishChallenge();
                return;
            }
            switch (transition)
            {
                case Transition.Fail:
                    // 보스 실패. 챕터 첫 스테이지부터 보스 앞까지 반복 청소하며 고철을 모은다.
                    grid = CleanupStage.Build(run.ChapterStart);
                    run.FailBoss(grid.Remaining);
                    break;
                case Transition.ContinueFarm:
                    grid = CleanupStage.Build(run.Stage + 1);
                    run.ContinueFarm(grid.Remaining);
                    break;
                case Transition.RepeatFarm:
                    grid = CleanupStage.Build(run.ChapterStart);
                    run.RepeatFarm(grid.Remaining);
                    break;
                default:
                    if (!run.Farming)
                    {
                        recentStages.Enqueue(stageElapsed);
                        while (recentStages.Count > 3)
                            recentStages.Dequeue();
                        stalledGlow = false;
                    }
                    grid = CleanupStage.Build(run.Stage + 1);
                    int bestBefore = run.BestStage;
                    int journeyBefore = run.JourneyBest;
                    run.AdvanceStage(grid.Remaining);
                    NoteJourney(journeyBefore);
                    NoteArrival(journeyBefore, run.Stage);
                    NoteLap(bestBefore);
                    NoteCosmetics(bestBefore);
                    break;
            }
            transition = Transition.Next;
            removed.Clear();
            cell = run.Info.StartCell;
            RebuildStageViews();
            BeginStage();
            SaveProgress(UtcNow());
            hud.Refresh(run);
            phase = Phase.Seeking;
        }

        private void RebuildStageViews()
        {
            foreach (SpriteRenderer view in debrisViews.Values)
                Destroy(view.gameObject);
            debrisViews.Clear();
            ClearBlastShows();
            hitViewColors.Clear();
            bombScales.Clear();
            if (backdrop)
                backdrop.Show(CleanupChapter.BackdropFor(Battle.Info));
            CreateDebrisViews();
            robot.position = ToWorld(cell);
            FollowRobot();
        }
    }
}
