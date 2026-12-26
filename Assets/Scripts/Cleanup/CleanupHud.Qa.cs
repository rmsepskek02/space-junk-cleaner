using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 개발 빌드 QA 창(12-14). 상단 HUD 스테이지 글자를 2초 길게 누르면 열린다. 출시 빌드에서는 만들지 않는다.
    /// 스테이지 이동, 강한 능력치, 오프라인 되감기, 말풍선 초기화. 누르면 창을 닫고 바로 적용한다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float QaButtonHeight = 42f;
        private GameObject qaOverlay;
        private TextMeshProUGUI qaStatus;

        public bool IsQaOpen => qaOverlay && qaOverlay.activeSelf;

        public void ConfigureQa(UnityAction<int> jump, UnityAction strengthen, UnityAction resources, UnityAction weapons,
            UnityAction<double> rewind, UnityAction noticeSoon, UnityAction resetHints, UnityAction visitor)
        {
            if (!CleanupQa.Enabled || qaOverlay)
                return;
            // 길게 누를 자리. 상단 HUD 왼쪽 스테이지 글자 위에 투명한 판을 깐다.
            RectTransform hold = MakeRect("QA hold", topFrame);
            hold.anchorMin = new Vector2(0f, 1f);
            hold.anchorMax = new Vector2(0.5f, 1f);
            hold.offsetMin = new Vector2(0f, -46f);
            hold.offsetMax = new Vector2(0f, 0f);
            hold.gameObject.AddComponent<Image>().color = Color.clear;
            hold.gameObject.AddComponent<CleanupLongPress>().Held = OpenQa;

            RectTransform dim = Overlay("QA overlay", 0.6f);
            qaOverlay = dim.gameObject;
            RectTransform window = AddFrame("QA window", dim);
            StretchRow(window, 0.5f, -320f, 320f, 16f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "QA (개발 빌드)", 22, Gold, TextAlignmentOptions.Left, 1f, -52f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close QA", Rail, CloseQa);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            qaStatus = AddLabel(window, "", 14, Muted, TextAlignmentOptions.Left, 1f, -78f, -56f);

            float y = -84f;
            y = QaSection(window, "스테이지 이동", y);
            int[] stops = CleanupQa.Destinations();
            var jumps = new (string, UnityAction)[stops.Length + 3];
            for (int i = 0; i < stops.Length; i++)
            {
                int stage = stops[i];
                jumps[i] = (CleanupQa.DestinationName(stage), () => jump(stage));
            }
            jumps[stops.Length] = ("-1 스테이지", () => jump(lastRun.Stage - 1));
            jumps[stops.Length + 1] = ("이 챕터 보스", () => jump(CleanupQa.BossOf(lastRun.Stage)));
            jumps[stops.Length + 2] = ("+1 스테이지", () => jump(lastRun.Stage + 1));
            y = QaButtons(window, jumps, 4, y);
            y = QaSection(window, "능력치", y - 4f);
            y = QaButtons(window, new (string, UnityAction)[]
            {
                ("보스 적정 강화", strengthen), ("고철 ×10 · 부품·칩 +1000", resources),
                ("무기 Lv.9 합성 직전", weapons)
            }, 2, y);
            y = QaSection(window, "오프라인 (저장 시각 되감기)", y - 4f);
            y = QaButtons(window, new (string, UnityAction)[]
            {
                ("10분 전", () => rewind(1d / 6d)), ("1시간 전", () => rewind(1d)), ("8시간 전", () => rewind(8d)),
                ("알림 1분 뒤", noticeSoon)
            }, 4, y);
            y = QaSection(window, "튜토리얼 · 손님", y - 4f);
            QaButtons(window, new (string, UnityAction)[] { ("말풍선 처음부터", resetHints), ("손님 부르기", visitor) }, 2, y);
            qaOverlay.SetActive(false);
        }

        private static float QaSection(RectTransform window, string title, float y)
        {
            TextMeshProUGUI label = AddLabel(window, title, 16, Mint, TextAlignmentOptions.Left, 1f, y - 26f, y - 2f, bold: true);
            label.rectTransform.offsetMin = new Vector2(20f, y - 26f);
            return y - 28f;
        }

        private float QaButtons(RectTransform window, (string Label, UnityAction Action)[] buttons, int columns, float y)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                UnityAction action = buttons[i].Action;
                (Button button, _) = AddButton(window, "QA " + buttons[i].Label, Rail, () =>
                {
                    CloseQa();
                    action();
                });
                var rect = (RectTransform)button.transform;
                int column = i % columns;
                int row = i / columns;
                rect.anchorMin = new Vector2((float)column / columns, 1f);
                rect.anchorMax = new Vector2((float)(column + 1) / columns, 1f);
                float top = y - row * (QaButtonHeight + 6f);
                rect.offsetMin = new Vector2(column == 0 ? 16f : 3f, top - QaButtonHeight);
                rect.offsetMax = new Vector2(column == columns - 1 ? -16f : -3f, top);
                TextMeshProUGUI label = AddLabel(rect, buttons[i].Label, 14, Color.white, TextAlignmentOptions.Center, 0.5f, -16f, 16f, bold: true);
                label.rectTransform.offsetMin = new Vector2(2f, -16f);
                label.rectTransform.offsetMax = new Vector2(-2f, 16f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 10;
                label.fontSizeMax = 14;
            }
            int rows = (buttons.Length + columns - 1) / columns;
            return y - rows * (QaButtonHeight + 6f);
        }

        public void OpenQa()
        {
            if (!qaOverlay || lastRun == null)
                return;
            if (IsHintOpen)
                HideHint();
            qaStatus.text = $"지금 {lastRun.Info.Name} · 최고 {CleanupJourney.RecordName(lastRun.BestStage)}";
            qaOverlay.SetActive(true);
        }

        public void CloseQa()
        {
            if (qaOverlay)
                qaOverlay.SetActive(false);
        }
    }
}
