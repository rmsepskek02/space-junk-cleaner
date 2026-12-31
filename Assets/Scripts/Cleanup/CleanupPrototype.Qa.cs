using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 개발 빌드 QA 패널 동작(12-14). 지금 진행을 저장 데이터로 받아 고친 뒤 다시 읽는다.
    /// 계정 저장 불러오기와 같은 순서로 다시 읽되 클라우드 백업 시각은 건드리지 않는다.
    /// 저장 시각을 돌렸으면 다시 읽을 때 실제 오프라인 정산과 복귀 요약이 열린다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        /// <summary>QA 동작을 적용한다. 정산 중이거나 QA를 쓸 수 없는 빌드면 false.</summary>
        public bool ApplyQa(Action<CleanupSaveData> change) => CleanupQa.Enabled && ReloadWith(change);

        /// <summary>지금 진행을 저장 데이터로 받아 change로 고친 뒤 다시 읽는다. 정산 중이면 false.</summary>
        private bool ReloadWith(Action<CleanupSaveData> change)
        {
            if (run == null || settling != null)
                return false;
            AbortChallenge();
            long now = UtcNow();
            CleanupSaveData data = CleanupSave.Capture(run, grid, new List<UnityEngine.Vector2Int>(removed), cell, now);
            change(data);
            // 저장 시각을 돌리지 않았으면 정산이 없도록 지금보다 뒤로 둔다.
            if (data.savedAtUtcMs >= now)
                data.savedAtUtcMs = now + 1;

            grid = CleanupStage.Build(data.StageIndex, data.layoutVersion);
            run = new CleanupRun(data, grid.Remaining);
            cell = data.cell;
            removed.Clear();
            removed.AddRange(data.removed);
            foreach (UnityEngine.Vector2Int position in removed)
                grid.RemoveRestoredDebris(position);
            ApplyCosmetics();
            recentStages.Clear();
            stalledGlow = false;
            hud.CloseReturnConfirm();
            ApplyOffline(data.savedAtUtcMs, now);
            if (settling == null)
                ResumeAfterOffline();
            return true;
        }

        public void QaJump(int stage) => ApplyQa(data => CleanupQa.JumpTo(data, stage));
        public void QaStrengthen() => ApplyQa(CleanupQa.Strengthen);
        public void QaResources() => ApplyQa(data => CleanupQa.AddResources(data, 10d, 1000, 1000));
        public void QaWeapons() => ApplyQa(CleanupQa.WeaponsBeforeLevelNine);
        public void QaRewind(double hours) => ApplyQa(data => CleanupQa.Rewind(data, UtcNow(), hours));
        public void QaResetHints()
        {
            if (ApplyQa(CleanupQa.ResetHints) && hud.IsHintOpen)
                hud.HideHint();
        }

        /// <summary>검증용. 지금 진행.</summary>
        internal CleanupRun QaRun => run;
    }
}
