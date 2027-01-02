using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>처음 만나는 보스 패턴 설명(12-15). 보스 시작 띠 아래에 몇 초 동안 한 줄(조합 보스는 두 줄)로 보인다. 글이 길면 상자가 늘어난다.</summary>
    internal sealed partial class CleanupHud
    {
        private const float ExplainDuration = 4.5f;
        private const float ExplainWidth = 420f;
        private const float ExplainMinHeight = 64f;
        private CanvasGroup explain;
        private RectTransform explainRect;
        private TextMeshProUGUI explainLabel;
        private float explainTime;

        public string ExplainText => explainTime > 0f ? explainLabel.text : null;

        private void BuildBossExplain()
        {
            RectTransform rect = AddFrame("Boss pattern explain", safeAreaRoot);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, StripAnchorY);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -34f);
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
        }

        // 띠가 버튼 줄을 피해 내려가면 설명도 그 아래에 붙는다.
        private void PlaceExplain() => explainRect.anchorMin = explainRect.anchorMax = new Vector2(0.5f, NoticeAnchorY);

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
