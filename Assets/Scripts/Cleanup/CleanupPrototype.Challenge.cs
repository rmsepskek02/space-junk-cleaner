using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스 도전 진행(12-26). 원래 청소의 맵을 옆에 세워 두고, 복사한 진행(challenge)으로 보스만 있는 맵에서 싸운 뒤 되돌린다.
    /// run은 도전 중에도 원래 진행이다. 싸움에 쓰는 값은 Battle에서 읽고, 저장은 CaptureProgress로 원래 맵을 적는다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private const float ChallengeEndPause = 1.6f;

        private sealed class ParkedStage
        {
            public CleanupGrid Grid;
            public List<Vector2Int> Removed;
            public Vector2Int Cell;
            public float Elapsed;
        }

        private CleanupRun challenge;
        private ParkedStage parked;
        // 이기거나 져서 결과가 정해졌다. 그 뒤에 끊겨도 횟수를 돌려주지 않는다.
        private bool challengeSettled;

        /// <summary>지금 화면에서 싸우는 진행. 도전 중이면 도전용 복사본, 아니면 원래 진행.</summary>
        private CleanupRun Battle => challenge ?? run;

        private void HookChallenge()
        {
            hud.ChallengeStarted += StartChallenge;
            hud.ChallengeQuit += QuitChallenge;
            hud.ChallengeBlock = ChallengeBlock;
        }

        /// <summary>원래 진행의 저장 데이터. 도전 중이면 옆에 세워 둔 맵으로 적는다.</summary>
        private CleanupSaveData CaptureProgress(long at) => parked == null
            ? CleanupSave.Capture(run, grid, removed, cell, at)
            : CleanupSave.Capture(run, parked.Grid, parked.Removed, parked.Cell, at);

        /// <summary>지금 도전할 수 없는 까닭. 할 수 있으면 null.</summary>
        private string ChallengeBlock()
        {
            if (run.Daily.ChallengeLeft <= 0)
                return "오늘 도전을 모두 했어요";
            if (settling != null || pausedAt.HasValue || cloudSyncInProgress || phase is Phase.Warping or Phase.Stalled)
                return "지금 하던 일이 끝난 뒤 도전할 수 있어요";
            if (run.InBossFight && grid.HasBoss && bossEngaged)
                return "지금 싸우는 보스전이 끝난 뒤 도전할 수 있어요";
            if (run.Daily.ChallengeRule == ChallengeRule.LaserOff && run.WeaponAt(1) == CleanupWeapon.Laser && run.WeaponAt(2) == CleanupWeapon.Laser)
                return "보조 무기를 장착해 주세요";
            return null;
        }

        private void StartChallenge(ChallengeLevel level)
        {
            if (challenge != null || ChallengeBlock() != null)
                return;
            // 다음 스테이지로 넘어가던 중이면 먼저 넘어간다.
            if (phase == Phase.StageClear)
                NextStage();
            if (!run.Daily.UseChallengeTry())
                return;
            SaveProgress(UtcNow());

            var fight = new ChallengeFight(run.Daily.ChallengeChapter, run.Daily.ChallengeRule, level, CleanupChallenge.HardestBoss(run));
            CleanupGrid map = CleanupChallenge.Build(fight);
            challenge = CleanupChallenge.StartRun(CaptureProgress(UtcNow()), run, fight, map);
            challengeSettled = false;
            parked = new ParkedStage { Grid = grid, Removed = new List<Vector2Int>(removed), Cell = cell, Elapsed = stageElapsed };
            grid = map;
            removed.Clear();
            cell = fight.Stage.StartCell;
            hud.CloseChallenge();
            hud.ChallengeTitle = $"보스 도전 · {CleanupChallenge.Name(level)}";
            ShowStageFromStart();
        }

        /// <summary>맵을 바꾼 뒤 화면을 새로 만들고 처음부터 움직인다.</summary>
        private void ShowStageFromStart()
        {
            beam.enabled = false;
            pulseFlash.enabled = false;
            cutterFlash.enabled = false;
            engine.color = mint;
            path.Clear();
            shots.Reset();
            RebuildStageViews();
            BeginStage();
            phase = Phase.Seeking;
            hud.Refresh(run);
        }

        private void WinChallenge()
        {
            DailyReward[] rewards = CleanupChallenge.RewardsFor(challenge.Challenge.Level);
            challengeSettled = true;
            CleanupDaily.Grant(run, rewards);
            Notify("도전 성공!  +" + CleanupDaily.Text(run, rewards).Replace("\n", "  +"), Gold);
            AfterDailyChange();
            EndChallengeSoon();
        }

        private void FailChallenge()
        {
            challengeSettled = true;
            hud.ShowStrip("도전 실패 · 원래 청소로 돌아가요", Danger);
            CleanupAudio.Play(Sfx.BossFail);
            EndChallengeSoon();
        }

        private void EndChallengeSoon()
        {
            hud.EndBossTimer();
            engine.color = mint;
            phase = Phase.StageClear;
            timer = ChallengeEndPause;
        }

        private void QuitChallenge()
        {
            if (challenge == null)
                return;
            hud.CloseChallenge();
            FinishChallenge();
        }

        /// <summary>원래 청소로 돌아가 멈췄던 자리에서 이어 간다.</summary>
        private void FinishChallenge()
        {
            float elapsed = parked.Elapsed;
            RestoreParked();
            ShowStageFromStart();
            stageElapsed = elapsed;
        }

        /// <summary>
        /// 앱을 나가거나 진행을 새로 읽을 때 도전을 그만둔다. 결과가 나기 전이면 횟수를 돌려준다.
        /// 화면은 부르는 쪽이 새로 만든다.
        /// </summary>
        private void AbortChallenge()
        {
            if (challenge == null)
                return;
            if (!challengeSettled)
                run.Daily.ReturnChallengeTry();
            RestoreParked();
            shots.Reset();
            path.Clear();
            phase = Phase.Seeking;
        }

        private void RestoreParked()
        {
            grid = parked.Grid;
            cell = parked.Cell;
            removed.Clear();
            removed.AddRange(parked.Removed);
            parked = null;
            challenge = null;
            bossEngaged = false;
            bossFight = null;
            hud.ChallengeTitle = null;
        }
    }
}
