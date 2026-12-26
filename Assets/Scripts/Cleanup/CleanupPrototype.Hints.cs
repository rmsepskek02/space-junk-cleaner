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
                // 복귀 요약·여행 지도 같은 창이 열리면 일반 말풍선은 닫는다. 사용자가 닫은 것이 아니므로
                // 본 것에서 빼 창이 닫힌 뒤 다시 띄운다(12-15 AND-T05: 귀환 직후 연구 안내가 칩 지급 화면에 닫혀 사라짐).
                if (hud.CurrentHint is HintKind current && current != HintKind.Offline && !hud.CanShowHint)
                {
                    hud.HideHint();
                    hints.Interrupted(current);
                }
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
            // 귀환 워프 중에는 새 안내를 고르지 않는다. 워프가 끝나면 칩 지급 화면이 열려 바로 닫히기 때문이다.
            if (pendingSummary != null || settling != null || travelMapPending || challenge != null || VisitorShowing || phase == Phase.Warping || !hud.CanShowHint)
                return;
            // 출석과 도감은 첫 실행부터 받을 수 있어, 처음 하는 안내가 밀리지 않게 임무 안내에서는 뺀다.
            HintKind? next = hints.Next(run, hud.MissionBadgeCount - (run.Daily.AttendanceReady ? 1 : 0) - (run.Collection.AnyClaimable ? 1 : 0));
            if (next == null)
                return;
            hints.Shown(next.Value);
            hud.ShowHint(next.Value);
        }
    }
}
