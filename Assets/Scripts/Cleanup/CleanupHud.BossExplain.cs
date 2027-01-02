using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>처음 만나는 보스 패턴 설명(12-15). 몇 초 동안 한 줄(조합 보스는 두 줄)로 보인다. 글이 길면 상자가 늘어난다.
    /// 보스전 안내(설명과 그동안 뜨는 띠)는 보스를 가리지 않게 하단 패널 바로 위에 둔다(01-02).</summary>
    internal sealed partial class CleanupHud
    {
        private const float ExplainDuration = 4.5f;
        private const float ExplainWidth = 420f;
        private const float ExplainMinHeight = 64f;
        // 하단 패널과 보스전 안내 사이의 틈.
        internal const float PanelNoticeGap = 8f;
        private CanvasGroup explain;
        private RectTransform explainRect;
        private TextMeshProUGUI explainLabel;
        private float explainTime;

        public string ExplainText => explainTime > 0f ? explainLabel.text : null;

        private void BuildBossExplain()
        {
            RectTransform rect = AddFrame("Boss pattern explain", safeAreaRoot);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(ExplainWidth, ExplainMinHeight);
            explainRect = rect;
            explain = rect.gameObject.AddComponent<CanvasGroup>();
            explain.blocksRaycasts = false;
            explainLabel = AddLabel(rect, "", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -30f, 30f, bold: true);
            // 상자가 글 높이에 맞춰 늘어난다(12-22: 조합 보스 두 줄 설명이 줄바꿈되면 마지막 줄이 테두리에 잘렸다).
            explainLabel.rectTransform.anchorMin = Vector2.zero;
            explainLabel.rectTransform.anchorMax = Vector2.one;
            explainLabel.rectTransform.offsetMin = new Vector2(12f, 8f);
            explainLabel.rectTransform.offsetMax = new Vector2(-12f, -8f);
            explainLabel.textWrappingMode = TextWrappingModes.Normal;
            explainLabel.enableAutoSizing = false;
            explain.alpha = 0f;
        }

        /// <summary>보스 패턴 설명을 띄운다(text가 비면 아무것도 하지 않는다).</summary>
        public void ShowBossExplain(string text)
        {
            if (string.IsNullOrEmpty(text) || QuietStrips)
                return;
            explainLabel.text = text;
            float height = explainLabel.GetPreferredValues(text, ExplainWidth - 24f, 0f).y + 16f;
            explainRect.sizeDelta = new Vector2(ExplainWidth, Mathf.Max(ExplainMinHeight, Mathf.Ceil(height)));
            explainTime = ExplainDuration;
            explain.alpha = 1f;
            PlaceExplain();
            // 먼저 떠 있던 띠는 바로 설명 위로 옮긴다.
            if (StripShowing && StripAbovePanel)
                PlaceStrip(StripTargetY);
        }

        /// <summary>보스가 끝나면 남은 설명을 바로 걷는다. 다음 스테이지까지 남지 않는다.</summary>
        private void HideBossExplain() => explainTime = Mathf.Min(explainTime, 0.35f);

        // 하단 패널을 접거나 펴도 바로 위에 붙는다.
        private void PlaceExplain() => explainRect.anchoredPosition = new Vector2(0f, panel.offsetMax.y + PanelNoticeGap);

        /// <summary>하단 패널 위에 둔 띠의 가운데 높이(안전 영역 높이 비율). 설명이 떠 있으면 그 위에 얹는다.</summary>
        internal static float PanelStripAnchor(float areaHeight, float panelTop, float explainHeight) => areaHeight <= 0f ? StripAnchorY
            : (panelTop + PanelNoticeGap + explainHeight + StripHalfHeight) / areaHeight;

        /// <summary>하단 패널 위에 둔 띠가 무기 공개 카드의 글자보다 아래에 있는가. 아니면 띠를 카드 위로 올린다(짧은 화면).</summary>
        internal static bool PanelStripClearsCard(float areaHeight, float anchor) =>
            areaHeight * anchor + StripHalfHeight <= areaHeight * CleanupWeaponReveal.CardAnchorY + CleanupWeaponReveal.DetailOffsetY -
            CleanupWeaponReveal.TextHeight / 2f;

        private float PanelStripY(bool overExplain) =>
            PanelStripAnchor(safeAreaRoot.rect.height, panel.offsetMax.y, overExplain && explainTime > 0f ? explainRect.sizeDelta.y : 0f);

        private void AnimateBossExplain(float delta)
        {
            if (explainTime <= 0f)
                return;
            explainTime -= delta;
            PlaceExplain();
            explain.alpha = Mathf.Clamp01(explainTime / 0.35f);
        }
    }
}
