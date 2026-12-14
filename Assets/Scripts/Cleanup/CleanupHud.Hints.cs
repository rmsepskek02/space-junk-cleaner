using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 튜토리얼 말풍선(12-14 결정). 가리킬 버튼 위나 아래에 짧은 안내를 띄운다. 플레이는 멈추지 않는다.
    /// 가리킨 버튼을 누르거나 말풍선을 탭하면 닫힌다. 무기 탭 안의 버튼은 탭이 닫혀 있으면 먼저 무기 탭을 가리킨다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float HintWidth = 300f;
        private RectTransform hintBubble;
        private RectTransform hintArrow;
        private TextMeshProUGUI hintLabel;
        private Button hintFinal;
        private HintKind? hintKind;
        private float hintAge;

        public bool IsHintOpen => hintKind != null;
        public HintKind? CurrentHint => hintKind;

        /// <summary>다른 창이 없어 일반 말풍선을 띄울 수 있는가(복귀 안내는 복귀 요약 위에 따로 띄운다).</summary>
        public bool CanShowHint => CanShowUpdateNotice && !IsTravelMapOpen && !IsMissionOpen && !IsShopOpen && !IsOddsOpen && !IsQaOpen && !IsOfflineRewardDelivering &&
            !IsChipGainShowing;

        public void ShowHint(HintKind kind)
        {
            HideHint();
            if (!hintBubble)
                BuildHint();
            hintKind = kind;
            hintAge = 0f;
            hintLabel.text = CleanupHints.Text(kind);
            hintFinal = FinalHintButton(kind);
            if (hintFinal)
                hintFinal.onClick.AddListener(HideHint);
            hintBubble.gameObject.SetActive(true);
            hintBubble.SetAsLastSibling();
            PlaceHint();
        }

        public void HideHint()
        {
            if (hintFinal)
                hintFinal.onClick.RemoveListener(HideHint);
            hintFinal = null;
            hintKind = null;
            if (hintBubble)
                hintBubble.gameObject.SetActive(false);
        }

        private void BuildHint()
        {
            hintBubble = AddPanel("Hint bubble", safeAreaRoot, new Color(0.07f, 0.13f, 0.2f, 0.97f), UiArt.Panel);
            hintBubble.anchorMin = hintBubble.anchorMax = new Vector2(0.5f, 0.5f);
            hintBubble.pivot = new Vector2(0.5f, 0.5f);
            Image image = hintBubble.GetComponent<Image>();
            image.raycastTarget = true;
            Outline outline = hintBubble.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);
            Button tap = hintBubble.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(HideHint);

            hintArrow = AddPanel("Hint arrow", hintBubble, Gold);
            hintArrow.sizeDelta = new Vector2(16f, 16f);
            hintArrow.localRotation = Quaternion.Euler(0f, 0f, 45f);

            RectTransform labelRect = MakeRect("Hint text", hintBubble);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(14f, 10f);
            labelRect.offsetMax = new Vector2(-14f, -10f);
            hintLabel = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
            hintLabel.font = UiFonts.Light;
            hintLabel.fontSize = 17;
            hintLabel.color = Color.white;
            hintLabel.alignment = TextAlignmentOptions.Center;
            hintLabel.textWrappingMode = TextWrappingModes.Normal;
            hintLabel.raycastTarget = false;
            hintBubble.gameObject.SetActive(false);
        }

        /// <summary>눌렀을 때 말풍선을 닫는 버튼(가리키는 최종 버튼).</summary>
        private Button FinalHintButton(HintKind kind) => kind switch
        {
            HintKind.Upgrade or HintKind.BossFail => tabs[(int)Tab.Upgrade].Button,
            HintKind.Research => tabs[(int)Tab.Research].Button,
            HintKind.Draw => drawButton.Button,
            HintKind.AutoDraw => autoButton.Button,
            HintKind.Merge => mergeButton.Button,
            HintKind.AutoMerge => mergeToggle.Button,
            HintKind.Return => returnButton,
            HintKind.Mission => missionButton,
            HintKind.Offline => returnContinue,
            _ => null
        };

        /// <summary>지금 가리킬 곳. 무기 탭 안의 버튼이 안 보이면 무기 탭을 가리킨다.</summary>
        private RectTransform HintAnchor(HintKind kind)
        {
            switch (kind)
            {
                case HintKind.BossEntry:
                    return bossBar && bossBar.gameObject.activeInHierarchy ? (RectTransform)bossBar.transform : topFrame;
                case HintKind.Offline:
                    return (RectTransform)returnContinue.transform.parent;
                case HintKind.Draw:
                case HintKind.AutoDraw:
                case HintKind.Merge:
                case HintKind.AutoMerge:
                    Button inner = FinalHintButton(kind);
                    bool visible = activeTab == Tab.Weapon && !collapsed && inner && inner.gameObject.activeInHierarchy;
                    return visible ? (RectTransform)inner.transform : (RectTransform)tabs[(int)Tab.Weapon].Button.transform;
                default:
                    Button button = FinalHintButton(kind);
                    return button ? (RectTransform)button.transform : topFrame;
            }
        }

        private void AnimateHint(float delta)
        {
            if (hintKind == null)
                return;
            // 합성할 무기가 사라지는 등 가리킬 버튼이 없어지면 닫는다.
            if (hintFinal && !hintFinal.gameObject.activeInHierarchy && hintKind is HintKind.Merge or HintKind.Offline)
            {
                HideHint();
                return;
            }
            hintAge += delta;
            PlaceHint();
        }

        /// <summary>가리킬 곳의 위(화면 아래쪽 버튼) 또는 아래(화면 위쪽 버튼)에 놓고 화살표를 그쪽으로 둔다.</summary>
        private void PlaceHint()
        {
            if (hintKind == null)
                return;
            RectTransform anchor = HintAnchor(hintKind.Value);
            if (!anchor)
                return;
            Vector2 preferred = hintLabel.GetPreferredValues(hintLabel.text, HintWidth - 28f, 0f);
            float height = Mathf.Max(54f, preferred.y + 24f);
            hintBubble.sizeDelta = new Vector2(HintWidth, height);

            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            Vector2 min = safeAreaRoot.InverseTransformPoint(corners[0]);
            Vector2 max = safeAreaRoot.InverseTransformPoint(corners[2]);
            Rect area = safeAreaRoot.rect;
            float targetX = (min.x + max.x) * 0.5f;
            bool below = (min.y + max.y) * 0.5f > area.center.y;
            float bob = 4f * Mathf.Sin(hintAge * 5f);
            float halfWidth = HintWidth * 0.5f;
            float x = Mathf.Clamp(targetX, area.xMin + halfWidth + 10f, area.xMax - halfWidth - 10f);
            float y = below ? min.y - 14f - height * 0.5f - bob : max.y + 14f + height * 0.5f + bob;
            hintBubble.anchoredPosition = new Vector2(x, y) - area.center;
            hintArrow.anchoredPosition = new Vector2(Mathf.Clamp(targetX - x, -halfWidth + 18f, halfWidth - 18f),
                below ? height * 0.5f : -height * 0.5f);
        }
    }
}
