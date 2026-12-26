using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 매 갱신 화면 반영과 강화 효과 문구 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
        public void Refresh(CleanupRun run, bool stalled = false)
        {
            lastRun = run;
            lastStalled = stalled;
            StageInfo info = run.Info;
            stage.text = string.IsNullOrEmpty(info.ChapterName)
                ? $"<size=16><color=#A8C7DE>챕터 {info.Chapter}</color></size>  {info.Name}"
                : CleanupJourney.IsPatrol(info.Index)
                    ? $"{info.Name} · {info.ChapterName} · <size=18>{CleanupJourney.PatrolLap(info.Index)}바퀴</size>"
                    : $"{info.Name} · {info.ChapterName}";
            if (ChallengeTitle != null)
                stage.text = ChallengeTitle;
            scrap.text = CleanupNumber.Format(System.Math.Max(0d, run.Scrap - rewardInFlight));
            if (scrapIcon)
                scrapIcon.anchoredPosition = new Vector2(-16f - scrap.preferredWidth - 6f, scrapIcon.anchoredPosition.y);
            parts.text = CleanupNumber.Format(run.Parts);
            float partsRight = 16f + scrap.preferredWidth + 6f + (scrapIcon ? IconSize : 0f) + 16f;
            parts.rectTransform.offsetMax = new Vector2(-partsRight, parts.rectTransform.offsetMax.y);
            if (partsIcon)
                partsIcon.anchoredPosition = new Vector2(-partsRight - parts.preferredWidth - 4f, partsIcon.anchoredPosition.y);
            cells.text = CleanupNumber.Format(run.Wallet.Cells);
            cellsDrawn = run.Wallet.Version;
            float cellsRight = partsRight + parts.preferredWidth + 4f + (partsIcon ? partsIcon.sizeDelta.x : 0f) + 14f;
            cells.rectTransform.offsetMax = new Vector2(-cellsRight, cells.rectTransform.offsetMax.y);
            float cellsLeft = cellsRight + cells.preferredWidth + 4f + (cellsIcon ? cellsIcon.sizeDelta.x : 0f);
            if (cellsIcon)
                cellsIcon.anchoredPosition = new Vector2(-cellsRight - cells.preferredWidth - 4f, cellsIcon.anchoredPosition.y);
            stage.rectTransform.offsetMax = new Vector2(-(cellsLeft + 10f), stage.rectTransform.offsetMax.y);
            string count = $"{run.ClearedDebris} / {run.TotalDebris}";
            progress.text = stalled ? $"경로 없음  {count}" :
                run.Farming ? $"<color=#FF8C99>반복 청소</color>  {count}" : $"청소  {count}";
            progressFill.anchorMax = new Vector2(run.TotalDebris > 0 ? (float)run.ClearedDebris / run.TotalDebris : 0f, 1f);
            progressFillImage.color = Mint;
            if (ChallengeTitle != null)
                progress.text = "원래 청소는 잠시 멈췄어요";
            // 보스전 중에는 진행 줄이 타이머다. 파편·드론을 부숴 새로 고쳐도 초록 청소 진행으로 바뀌지 않게 한다.
            if (bossTimerOn)
                PaintBossTimer();

            PaintBuyModes();
            foreach (var row in upgrades)
                RefreshUpgradeRow(run, row, stalled);
            guideRow = GuideRow(run, stalled, BuyCount);
            // 고른 수량으로 살 것이 없으면 ×1로는 살 수 있는지 보고 "×1" 버튼으로 안내한다.
            guideSingle = guideRow < 0 && BuyCount != 1 && GuideRow(run, stalled, 1) >= 0;
            PaintGuide();

            RefreshWeaponSlots(run);
            RefreshMissions(run);
            RefreshWardrobe(run);
            RefreshShop(run);
            RefreshChallenge(run);
            RefreshCollection(run);
            RefreshTitles(run);
            RefreshOdds(run);

            bool canReturn = run.CanReturn;
            returnLabel.text = canReturn ? $"기지 귀환  +{CleanupNumber.Format(run.RunChips)}" :
                $"귀환  {CleanupNumber.Format(run.RunChips)}/{CleanupNumber.Format(CleanupResearch.ReturnThreshold)}";
            returnLabel.color = canReturn ? Ink : Muted;
            returnButton.interactable = canReturn;
            ((Image)returnButton.targetGraphic).color = canReturn ? Violet : Rail;

            if (confirmOverlay.activeSelf)
            {
                confirmChips.text = $"연구 칩 +{CleanupNumber.Format(run.RunChips)}";
                confirmBest.text = ConfirmBestText(run);
                RefreshWarpSelector(run);
            }

            researchChips.text = $"연구 칩 {CleanupNumber.Format(run.Chips)}";
            researchRecord.text = $"귀환 {run.Returns}회 · 최고 {CleanupJourney.RecordName(run.BestStage)}";
            foreach (var row in research)
                RefreshResearchRow(run, row);
            RefreshResearchLayout(run);
        }

        private static void RefreshResearchRow(CleanupRun run,
            (ResearchKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price) row)
        {
            CleanupResearch state = run.Research;
            int level = state.Level(row.Kind);
            string levelText = state.IsMaxed(row.Kind) && row.Kind == ResearchKind.AutoUpgrade ? "보유" : $"Lv {CleanupNumber.Format(level)}";
            row.Title.text = $"{CleanupResearch.Name(row.Kind)}  <size=13><color=#A8C7DE>{levelText}</color></size>";
            row.Effect.text = state.EffectText(row.Kind);

            Color fill;
            Color ink;
            bool interactable;
            if (row.Kind == ResearchKind.AutoUpgrade && state.HasAutoUpgrade)
            {
                row.Price.text = run.AutoUpgradeOn ? "켜짐" : "꺼짐";
                interactable = true;
                fill = run.AutoUpgradeOn ? Mint : Rail;
                ink = run.AutoUpgradeOn ? Ink : Muted;
            }
            else if (!run.ResearchUnlocked(row.Kind))
            {
                // 무기 특성 연구: 그 무기가 Lv.9가 되기 전에는 잠긴 줄(12-15).
                row.Effect.text = $"Lv.9 달성 시 열림 · {state.EffectText(row.Kind)}";
                row.Price.text = "잠김";
                interactable = false;
                fill = Rail;
                ink = Muted;
            }
            else if (state.IsMaxed(row.Kind))
            {
                row.Price.text = "최대";
                interactable = false;
                fill = Rail;
                ink = Muted;
            }
            else
            {
                int cost = state.Cost(row.Kind);
                interactable = run.CanBuyResearch(row.Kind);
                row.Price.text = interactable ? $"<size=17>{UiIcons.Chips(cost)}</size>" : $"{UiIcons.Chips(cost)}\n<color=#FF8C99>부족 {CleanupNumber.Format(cost - run.Chips)}</color>";
                fill = interactable ? Violet : Rail;
                ink = interactable ? Ink : Muted;
            }
            row.Button.interactable = interactable;
            ((Image)row.Button.targetGraphic).color = fill;
            row.Price.color = ink;
        }

        private void RefreshUpgradeRow(CleanupRun run,
            (UpgradeKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price) row, bool stalled)
        {
            CleanupUpgrades upgradesState = run.Upgrades;
            int level = upgradesState.Level(row.Kind);
            int affordable = upgradesState.Affordable(row.Kind, run.Scrap);
            int count = BuyCount > 0 ? BuyCount : Mathf.Max(1, affordable);
            double cost = upgradesState.Cost(row.Kind, count);
            bool canBuy = !stalled && (BuyCount > 0 ? cost <= run.Scrap : affordable > 0);

            row.Title.text = $"{UpgradeName(row.Kind)}  <size=14><color=#A8C7DE>Lv {CleanupNumber.Format(level)}</color></size>";
            row.Effect.text = EffectText(run, row.Kind, count);
            // 다음 레벨 비용이 double 범위를 넘으면 더 살 수 없다. "부족 ∞" 대신 최대로 보인다(AND-T15).
            if (double.IsInfinity(upgradesState.Cost(row.Kind, 1)))
            {
                row.Price.text = "최대";
                row.Button.interactable = false;
                ((Image)row.Button.targetGraphic).color = Rail;
                row.Price.color = Muted;
                return;
            }
            row.Price.text = canBuy
                ? $"+{CleanupNumber.Format(count)} 레벨\n{UiIcons.Scraps(cost)}"
                : $"+{CleanupNumber.Format(count)} 레벨\n<color=#FF8C99>부족 {CleanupNumber.Format(cost - run.Scrap)}</color>";
            row.Button.interactable = canBuy;
            ((Image)row.Button.targetGraphic).color = canBuy ? Mint : Rail;
            row.Price.color = canBuy ? Ink : Muted;
        }

        /// <summary>발사 간격 전후. 줄어든 것이 보이도록 셋째 자리부터 시작해, 같아 보이면 자리를 늘린다.</summary>
        internal static string IntervalText(double now, double next)
        {
            int digits = 3;
            while (digits < 6 && now.ToString("F" + digits) == next.ToString("F" + digits))
                digits++;
            string format = "F" + digits;
            return $"발사 간격 {now.ToString(format)}초 → {next.ToString(format)}초";
        }

        private static string EffectText(CleanupRun run, UpgradeKind kind, int count)
        {
            CleanupUpgrades u = run.Upgrades;
            int level = u.Level(kind);
            return kind switch
            {
                UpgradeKind.Attack =>
                    $"피해 {CleanupNumber.Format(CleanupCombat.BaseDamage(CleanupWeapon.Laser) * (1 + level))} → " +
                    $"{CleanupNumber.Format(CleanupCombat.BaseDamage(CleanupWeapon.Laser) * (1 + level + count))}",
                UpgradeKind.AttackSpeed =>
                    IntervalText(CleanupCombat.ShotInterval(CleanupWeapon.Laser) / (1d + 0.05d * level),
                        CleanupCombat.ShotInterval(CleanupWeapon.Laser) / (1d + 0.05d * (level + count))),
                UpgradeKind.MoveSpeed =>
                    $"이동 속도 {CleanupBalance.FlightSpeed * (1d + 0.06d * level):0.0} → " +
                    $"{CleanupBalance.FlightSpeed * (1d + 0.06d * (level + count)):0.0}",
                _ => $"고철 +{CleanupNumber.Format(level * 10d)}% → +{CleanupNumber.Format((level + (double)count) * 10d)}%"
            };
        }
    }
}
