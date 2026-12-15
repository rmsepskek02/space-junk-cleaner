using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 무기 뽑기 확률 창(12-14). 무기 탭의 "확률" 버튼으로 열고, 지금 뽑기 비용과 무기마다 나올 확률을 보여 준다.
    /// 확률은 규칙(CleanupCombat.DrawOdds)에서 바로 계산하므로 무기를 더해도 따로 고칠 곳이 없다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float OddsRowHeight = 46f;
        private GameObject oddsOverlay;
        private TextMeshProUGUI oddsSummary;
        private TextMeshProUGUI oddsRule;
        private readonly (TextMeshProUGUI Name, TextMeshProUGUI Odds, TextMeshProUGUI State)[] oddsRows =
            new (TextMeshProUGUI, TextMeshProUGUI, TextMeshProUGUI)[CleanupCombat.AuxiliaryCount];

        public bool IsOddsOpen => oddsOverlay && oddsOverlay.activeSelf;

        private void BuildOddsWindow()
        {
            RectTransform dim = Overlay("Odds overlay", 0.6f);
            oddsOverlay = dim.gameObject;
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseOdds);

            float half = (96f + CleanupCombat.AuxiliaryCount * OddsRowHeight + 16f) * 0.5f;
            RectTransform window = AddFrame("Odds window", dim);
            StretchRow(window, 0.5f, -half, half, 16f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "뽑기 확률", 22, Color.white, TextAlignmentOptions.Left, 1f, -50f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close odds", Rail, CloseOdds);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            oddsSummary = AddLabel(window, "", 16, Mint, TextAlignmentOptions.Left, 1f, -74f, -52f, bold: true);
            oddsRule = AddLabel(window, "", 13, Muted, TextAlignmentOptions.Left, 1f, -94f, -74f);

            for (int i = 0; i < CleanupCombat.AuxiliaryCount; i++)
            {
                var weapon = (CleanupWeapon)(i + 1);
                float top = -98f - i * OddsRowHeight;
                RectTransform row = AddPanel("Odds row", window, new Color(0.03f, 0.06f, 0.1f, 0.75f), UiArt.Button);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = Vector2.one;
                row.offsetMin = new Vector2(16f, top - OddsRowHeight + 4f);
                row.offsetMax = new Vector2(-16f, top);
                RectTransform icon = AddIcon(row, UiArt.WeaponIcon(weapon), new Vector2(0f, 0.5f), new Vector2(8f, 0f));
                if (icon)
                    icon.sizeDelta = new Vector2(34f, 34f);
                TextMeshProUGUI name = AddLabel(row, CleanupCombat.Name(weapon), 16, Color.white, TextAlignmentOptions.Left, 0.5f, -2f, 20f, bold: true);
                name.rectTransform.offsetMin = new Vector2(50f, name.rectTransform.offsetMin.y);
                TextMeshProUGUI summary = AddLabel(row, CleanupCombat.Summary(weapon), 12, Muted, TextAlignmentOptions.Left, 0.5f, -20f, -2f);
                summary.rectTransform.offsetMin = new Vector2(50f, summary.rectTransform.offsetMin.y);
                TextMeshProUGUI odds = AddLabel(row, "", 18, Gold, TextAlignmentOptions.Right, 0.5f, -2f, 20f, bold: true);
                odds.rectTransform.offsetMax = new Vector2(-12f, odds.rectTransform.offsetMax.y);
                TextMeshProUGUI state = AddLabel(row, "", 12, Muted, TextAlignmentOptions.Right, 0.5f, -20f, -2f);
                state.rectTransform.offsetMax = new Vector2(-12f, state.rectTransform.offsetMax.y);
                oddsRows[i] = (name, odds, state);
            }
            oddsOverlay.SetActive(false);
        }

        public void OpenOdds()
        {
            if (!oddsOverlay || lastRun == null)
                return;
            if (IsHintOpen)
                HideHint();
            oddsOverlay.SetActive(true);
            RefreshOdds(lastRun);
        }

        public void CloseOdds()
        {
            if (oddsOverlay)
                oddsOverlay.SetActive(false);
        }

        private void RefreshOdds(CleanupRun run)
        {
            if (!IsOddsOpen)
                return;
            int owned = run.UnlockedCount;
            double fresh = CleanupCombat.NewWeaponOdds(owned);
            oddsSummary.text = owned >= CleanupCombat.AuxiliaryCount
                ? $"부품 {CleanupNumber.Format(run.DrawCost)}개 · 모든 무기 보유 · 복제 100%"
                : fresh >= 1d
                    ? $"부품 {CleanupNumber.Format(run.DrawCost)}개 · 반드시 새 무기"
                    : $"부품 {CleanupNumber.Format(run.DrawCost)}개 · 새 무기 {Percent(fresh)} · 가진 무기 복제 {Percent(1d - fresh)}";
            oddsRule.text = $"무기 {CleanupCombat.GuaranteedWeapons}종까지 부품 {CleanupCombat.StarterDrawCost}개로 새 무기, " +
                $"그 뒤 부품 {CleanupCombat.RegularDrawCost}개 · 같은 줄끼리 같은 확률";
            for (int i = 0; i < oddsRows.Length; i++)
            {
                var weapon = (CleanupWeapon)(i + 1);
                bool has = run.IsUnlocked(weapon);
                (TextMeshProUGUI name, TextMeshProUGUI odds, TextMeshProUGUI state) = oddsRows[i];
                double chance = run.DrawOdds(weapon);
                odds.text = Percent(chance);
                odds.color = chance <= 0d ? Muted : has ? Color.white : Gold;
                state.text = has ? $"보유 {CleanupCombat.LevelName(run.LevelOf(weapon))} · 복제" : "미보유 · 새 무기";
                name.color = has ? Color.white : Muted;
            }
        }

        /// <summary>확률 글자. 소수 둘째 자리까지, 끝의 0은 뺀다(25%, 4.17%).</summary>
        private static string Percent(double chance) => $"{chance * 100d:0.##}%";
    }
}
