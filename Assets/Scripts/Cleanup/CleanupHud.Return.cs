using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 귀환 확인·칩 지급·복귀 요약 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
        /// <summary>귀환 확인 창을 연다. 받을 칩과 이번 회차 최고 스테이지를 보여 준다.</summary>
        public void ShowReturnConfirm(CleanupRun run)
        {
            confirmChips.text = $"연구 칩 +{CleanupNumber.Format(run.RunChips)}";
            confirmBest.text = ConfirmBestText(run);
            OpenWarpSelector(run);
            confirmOverlay.SetActive(true);
        }

        /// <summary>귀환 확인 창 기록 줄. 순찰에 들어선 적이 있으면 같은 줄에 역대 최고 순찰을 더한다.</summary>
        private static string ConfirmBestText(CleanupRun run)
        {
            string reached = new StageInfo(run.RunReached).Name;
            return CleanupJourney.IsPatrol(run.BestStage)
                ? $"이번 회차 최고 {reached} · 역대 최고 {CleanupJourney.RecordName(run.BestStage)}"
                : $"이번 회차 최고 스테이지  {reached}";
        }

        public void CloseReturnConfirm() => confirmOverlay.SetActive(false);

        public void ShowSettling(bool show) => settlingOverlay.SetActive(show);

        /// <summary>귀환 직후 칩 지급 연출. gained개를 받아 보유 칩이 total개가 됐다.</summary>
        public void ShowChipGain(int gained, int total)
        {
            chipGainAmount = gained;
            chipGainBalance = total;
            chipGainTime = 0f;
            chipGain.alpha = 1f;
            chipGain.gameObject.SetActive(true);
            UpdateChipGain();
        }

        /// <summary>펼친 연구 탭을 연다. 귀환 직후 연구를 권할 때 쓴다.</summary>
        public void OpenResearchTab()
        {
            collapsed = false;
            ShowTab(Tab.Research);
            // 귀환 직후에는 목록 맨 위(관통·영구 성장)부터 보여 준다.
            if (researchScroll)
                researchScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>상단 HUD와 하단 패널이 가리는 화면 비율(아래, 위). 카메라가 보이는 영역 가운데에 로봇을 둘 때 쓴다.</summary>
        public (float Bottom, float Top) ObscuredFractions()
        {
            // 캔버스가 화면 오버레이가 아니어도(카메라 캔버스) 화면 픽셀로 바꿔 잰다.
            Canvas canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
            Camera eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float height = eye ? eye.pixelHeight : Screen.height;
            if (height <= 0f)
                return (0f, 0f);
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float bottom = Mathf.Clamp01(RectTransformUtility.WorldToScreenPoint(eye, corners[1]).y / height);
            // 보스 체력 바가 떠 있으면 그 아래까지 가린 것으로 본다.
            (BossBarShowing ? bossBar : topFrame).GetWorldCorners(corners);
            float top = Mathf.Clamp01((height - RectTransformUtility.WorldToScreenPoint(eye, corners[0]).y) / height);
            return (bottom, top);
        }

        /// <summary>선택한 한 번에 구매할 레벨 수. 0이면 최대.</summary>
        public int BuyCount => BuyCounts[buyMode];

        public void ShowReturnSummary(CleanupOffline.Result result, double earnedScrap, int[] upgradesAfter,
            int[] gradesAfter, string fromStage, string toStage, bool capped, int capMinutes,
            bool farming, bool canReturn)
        {
            awayDebris += result.Debris;
            awayScrap += earnedScrap;
            awayDraws += result.Draws;
            awayMerges += result.Merges;
            awayUpgradeScrap += result.UpgradeScrap;
            awayChips += result.Chips + result.CrateChips;
            awayParts += result.Chips + result.CrateParts;
            awayWeapons |= result.AcquiredWeapons;
            awayKills += result.BossKills;
            awayLastBoss = result.LastBoss ?? awayLastBoss;
            awayFrom ??= fromStage;
            returnStage.text = awayFrom == toStage ? $"스테이지 {toStage}" : $"스테이지 {awayFrom} → {toStage}";
            if (capped)
            {
                awayCapped = true;
                awayCapMinutes = System.Math.Max(awayCapMinutes, capMinutes);
            }
            returnDebris.text = awayCapped ? $"청소한 잔해 {CleanupNumber.Format(awayDebris)}   (최대 {CleanupResearch.Duration(awayCapMinutes * 60d)} 정산)" : $"청소한 잔해 {CleanupNumber.Format(awayDebris)}";
            returnScrap.text = awayChips > 0
                ? $"{UiIcons.Scraps(awayScrap, true)}   <color=#A88CFF>{UiIcons.RunChips(awayChips, true)}</color>"
                : UiIcons.Scraps(awayScrap, true);
            int newWeapons = 0;
            for (int i = 1; i <= CleanupCombat.AuxiliaryCount; i++)
                if ((awayWeapons & (1 << i)) != 0)
                    newWeapons++;
            // 무기 줄. 적립한 부품(연구 칩과 같은 수), 뽑기·합성 횟수, 새 무기, 가장 높이 오른 레벨(F7).
            var weaponLine = new System.Collections.Generic.List<string>();
            if (awayParts > 0)
                weaponLine.Add(UiIcons.Parts(awayParts, true));
            if (awayDraws > 0)
                weaponLine.Add($"뽑기 {CleanupNumber.Format(awayDraws)}회");
            if (newWeapons > 0)
                weaponLine.Add($"새 무기 {newWeapons}종");
            if (awayMerges > 0)
                weaponLine.Add($"합성 {CleanupNumber.Format(awayMerges)}회");
            string gradeUp = GradeChange(result.LevelsBefore, gradesAfter);
            if (gradeUp.Length > 0)
                weaponLine.Add(gradeUp);
            returnWeapons.text = string.Join(" · ", weaponLine);
            // 자동 강화. 가장 많이 오른 업그레이드(예: 공격력 Lv 12 → 18).
            string upgrades = UpgradeChange(result.UpgradesBefore, upgradesAfter);
            if (upgrades.Length == 0 && awayUpgradeScrap > 0d)
                upgrades = $"자동 강화 {UiIcons.Scraps(awayUpgradeScrap)}";
            returnUpgrades.text = upgrades;
            string bossSummary = awayKills > 0 ? $"보스 격파 {awayKills}" : "";
            if (farming)
            {
                string guidance = canReturn ? "반복 청소 중 · 귀환해 영구 연구를 해요" : "반복 청소 중 · 공격력을 강화해요";
                bossSummary = bossSummary.Length == 0 ? guidance : $"{bossSummary}   |   {guidance}";
            }
            returnBoss.text = bossSummary;
            returnOverlay.SetActive(true);
        }

        /// <summary>가장 높은 레벨이 된 무기 하나(예: "펄스 발사기 Lv.3"). 오른 무기가 없으면 빈 글자.</summary>
        private static string GradeChange(int[] before, int[] after)
        {
            if (before == null || after == null)
                return "";
            int best = -1;
            for (int i = 0; i < after.Length && i < before.Length; i++)
                if (after[i] > before[i] && after[i] > 0 && (best < 0 || after[i] > after[best]))
                    best = i;
            return best < 0 ? "" : $"{CleanupCombat.Name((CleanupWeapon)(best + 1))} {CleanupCombat.LevelName(after[best])}";
        }

        /// <summary>자동 구매한 업그레이드. 가장 많이 오른 하나를 "공격력 Lv 12 → 18"처럼 보여 준다.</summary>
        private static string UpgradeChange(int[] before, int[] after)
        {
            if (before == null || after == null)
                return "";
            int best = -1;
            int others = 0;
            for (int i = 0; i < after.Length && i < before.Length; i++)
            {
                if (after[i] <= before[i])
                    continue;
                if (best >= 0)
                    others++;
                if (best < 0 || after[i] - before[i] > after[best] - before[best])
                    best = i;
            }
            if (best < 0)
                return "";
            string line = $"자동 강화 {CleanupUpgrades.Name((UpgradeKind)best)} Lv {CleanupNumber.Format(before[best])} → {CleanupNumber.Format(after[best])}";
            return others > 0 ? $"{line} 외 {others}종" : line;
        }
    }
}
