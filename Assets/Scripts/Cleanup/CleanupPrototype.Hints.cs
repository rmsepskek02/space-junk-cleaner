using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>튜토리얼 말풍선을 고르고 띄운다(12-14 결정). 다른 창이 모두 닫혀 있을 때 하나씩, 잠깐 쉬었다가 띄운다.</summary>
    internal sealed partial class CleanupPrototype
    {
        private const float HintGap = 1.5f;
        private float hintCooldown;

        private void TickHints()
        {
            if (SplashShowing || run == null)
                return;
            CleanupHints hints = run.Hints;
            if (hud.IsHintOpen)
            {
                // 복귀 요약·여행 지도 같은 창이 열리면 일반 말풍선은 닫는다(이미 본 것으로 남는다).
                if (hud.CurrentHint != HintKind.Offline && !hud.CanShowHint)
                    hud.HideHint();
                hintCooldown = HintGap;
                return;
            }
            if (hud.IsReturnSummaryOpen)
            {
                if (!hints.IsSeen(HintKind.Offline))
                {
                    hints.Shown(HintKind.Offline);
                    hud.ShowHint(HintKind.Offline);
                }
                return;
            }
            if (hintCooldown > 0f)
            {
                hintCooldown -= Time.unscaledDeltaTime;
                return;
            }
            if (pendingSummary != null || settling != null || travelMapPending || !hud.CanShowHint)
                return;
            HintKind? next = hints.Next(run, hud.MissionBadgeCount);
            if (next == null)
                return;
            hints.Shown(next.Value);
            hud.ShowHint(next.Value);
        }
    }
}
