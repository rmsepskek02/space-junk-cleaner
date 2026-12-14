using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 칭호 고르기 창(12-15 5단계). 외형 탭의 "칭호" 버튼으로 연다. 업적으로 연 칭호를 골라 로봇 위에 단다.
    /// 잠긴 칭호는 어떤 업적에서 여는지 보여 준다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float TitleRowHeight = 50f;
        private GameObject titleOverlay;
        private TextMeshProUGUI titleWorn;
        private readonly List<(Achievement Source, Button Button, TextMeshProUGUI Name, TextMeshProUGUI State)> titleRows = new();
        private (Button Button, TextMeshProUGUI State) titleNone;
        private int titleDrawn = -1;

        /// <summary>칭호를 골랐다(null이면 떼기).</summary>
        public event System.Action<string> TitleChosen;

        public bool IsTitleOpen => titleOverlay && titleOverlay.activeSelf;

        private void BuildTitleWindow()
        {
            RectTransform dim = Overlay("Title overlay", 0.6f);
            titleOverlay = dim.gameObject;
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseTitles);

            RectTransform window = AddFrame("Title window", dim);
            StretchRow(window, 0.5f, -290f, 290f, 20f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "칭호", 22, Color.white, TextAlignmentOptions.Left, 1f, -50f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close titles", Rail, CloseTitles);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            titleWorn = AddLabel(window, "", 15, Mint, TextAlignmentOptions.Left, 1f, -76f, -54f, bold: true);

            RectTransform viewport = MakeRect("Title viewport", window);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 14f);
            viewport.offsetMax = new Vector2(0f, -82f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            RectTransform list = MakeRect("Title list", viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;

            var sources = new List<Achievement>();
            foreach (Achievement achievement in CleanupAchievements.All)
                if (achievement.Honor != null)
                    sources.Add(achievement);
            titleNone = TitleRow(list, 0, "칭호 없음", null);
            for (int i = 0; i < sources.Count; i++)
            {
                Achievement source = sources[i];
                (Button button, TextMeshProUGUI state) = TitleRow(list, i + 1, source.Honor, source.Honor);
                titleRows.Add((source, button, button.GetComponentInChildren<TextMeshProUGUI>(), state));
            }
            list.sizeDelta = new Vector2(0f, (sources.Count + 1) * TitleRowHeight + 8f);
            titleOverlay.SetActive(false);
        }

        private (Button Button, TextMeshProUGUI State) TitleRow(RectTransform list, int index, string name, string honor)
        {
            (Button button, _) = AddButton(list, "Title row", Rail, () => TitleChosen?.Invoke(honor));
            var rect = (RectTransform)button.transform;
            float top = -4f - index * TitleRowHeight;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(16f, top - TitleRowHeight + 4f);
            rect.offsetMax = new Vector2(-16f, top);
            TextMeshProUGUI label = AddLabel(rect, name, 17, Color.white, TextAlignmentOptions.Left, 0.5f, -14f, 14f, bold: true);
            label.rectTransform.offsetMin = new Vector2(14f, -14f);
            label.rectTransform.offsetMax = new Vector2(-180f, 14f);
            TextMeshProUGUI state = AddLabel(rect, "", 12, Muted, TextAlignmentOptions.Right, 0.5f, -14f, 14f);
            state.rectTransform.offsetMin = new Vector2(-180f, -14f);
            state.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            state.rectTransform.offsetMax = new Vector2(-12f, 14f);
            state.enableAutoSizing = true;
            state.fontSizeMin = 10;
            state.fontSizeMax = 13;
            return (button, state);
        }

        public void OpenTitles()
        {
            if (!titleOverlay || lastRun == null)
                return;
            titleOverlay.SetActive(true);
            titleDrawn = -1;
            RefreshTitles(lastRun);
        }

        public void CloseTitles()
        {
            if (titleOverlay)
                titleOverlay.SetActive(false);
        }

        private void RefreshTitles(CleanupRun run)
        {
            if (!IsTitleOpen || titleDrawn == run.Achievements.Version)
                return;
            CleanupAchievements achievements = run.Achievements;
            titleDrawn = achievements.Version;
            string worn = achievements.Title;
            titleWorn.text = worn != null ? $"단 칭호: 「{worn}」" : "단 칭호 없음";
            PaintTitle(titleNone.Button, null, titleNone.State, true, worn == null, "");
            foreach (var row in titleRows)
            {
                bool owned = achievements.Claimed(row.Source);
                PaintTitle(row.Button, row.Name, row.State, owned, worn == row.Source.Honor,
                    owned ? "" : $"업적: {row.Source.Title}");
            }
        }

        private static void PaintTitle(Button button, TextMeshProUGUI name, TextMeshProUGUI state, bool owned, bool wearing, string how)
        {
            button.interactable = owned && !wearing;
            ((Image)button.targetGraphic).color = wearing ? new Color(0.2f, 0.42f, 0.4f) : owned ? Rail : LockedTile;
            if (name)
                name.color = owned ? Color.white : Muted;
            state.text = wearing ? "<color=#7FF0C8>착용 중</color>" : how;
        }

        /// <summary>테스트용: 칭호 창 줄 수(칭호 없음 포함).</summary>
        public int TitleRowCount => titleRows.Count + 1;
    }
}
