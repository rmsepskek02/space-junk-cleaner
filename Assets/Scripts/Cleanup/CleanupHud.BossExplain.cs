using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>처음 만나는 보스 패턴 설명(12-15). 보스 시작 띠 아래에 몇 초 동안 한 줄(조합 보스는 두 줄)로 보인다.</summary>
    internal sealed partial class CleanupHud
    {
        private const float ExplainDuration = 4.5f;
        private CanvasGroup explain;
        private TextMeshProUGUI explainLabel;
        private float explainTime;

        public string ExplainText => explainTime > 0f ? explainLabel.text : null;

        private void BuildBossExplain()
        {
            RectTransform rect = AddFrame("Boss pattern explain", safeAreaRoot);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.7f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -34f);
            rect.sizeDelta = new Vector2(420f, 64f);
            explain = rect.gameObject.AddComponent<CanvasGroup>();
            explain.blocksRaycasts = false;
            explainLabel = AddLabel(rect, "", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -30f, 30f, bold: true);
            explainLabel.rectTransform.offsetMin = new Vector2(12f, -30f);
            explainLabel.rectTransform.offsetMax = new Vector2(-12f, 30f);
            explainLabel.textWrappingMode = TextWrappingModes.Normal;
            explainLabel.enableAutoSizing = true;
            explainLabel.fontSizeMin = 12;
            explainLabel.fontSizeMax = 16;
            explain.alpha = 0f;
        }

        /// <summary>보스 패턴 설명을 띄운다(text가 비면 아무것도 하지 않는다).</summary>
        public void ShowBossExplain(string text)
        {
            if (string.IsNullOrEmpty(text) || QuietStrips)
                return;
            explainLabel.text = text;
            explainTime = ExplainDuration;
            explain.alpha = 1f;
        }

        private void AnimateBossExplain(float delta)
        {
            if (explainTime <= 0f)
                return;
            explainTime -= delta;
            explain.alpha = Mathf.Clamp01(explainTime / 0.35f);
        }
    }
}
