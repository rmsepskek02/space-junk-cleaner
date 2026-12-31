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
        /// <summary>말풍선을 패널 위로 올렸을 때 가리킬 버튼을 감싸는 금색 테(AND-T02).</summary>
        private RectTransform hintRing;
        private Image hintRingImage;
        private TextMeshProUGUI hintLabel;
        private Button hintFinal;
        private HintKind? hintKind;
        private float hintAge;
        /// <summary>말풍선이 저절로 닫히기까지의 시간(초). 본 것으로 남는다.</summary>
        internal const float HintAutoCloseSeconds = 10f;

        public bool IsHintOpen => hintKind != null;
        public HintKind? CurrentHint => hintKind;

        /// <summary>다른 창이 없어 일반 말풍선을 띄울 수 있는가(복귀 안내는 복귀 요약 위에 따로 띄운다).</summary>
        public bool CanShowHint => CanShowUpdateNotice && !IsTravelMapOpen && !IsMissionOpen && !IsChallengeOpen && !IsShopOpen && !IsOddsOpen && !IsQaOpen && !IsSettingsOpen && !IsOfflineRewardDelivering &&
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
            hintRing.SetAsLastSibling();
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
            if (hintRing)
                hintRing.gameObject.SetActive(false);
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

            hintRing = AddPanel("Hint ring", safeAreaRoot, new Color(Gold.r, Gold.g, Gold.b, 0.15f), UiArt.Button);
            hintRing.anchorMin = hintRing.anchorMax = hintRing.pivot = new Vector2(0.5f, 0.5f);
            hintRingImage = hintRing.GetComponent<Image>();
            hintRingImage.raycastTarget = false;
            Outline ringLine = hintRing.gameObject.AddComponent<Outline>();
            ringLine.effectColor = Gold;
            ringLine.effectDistance = new Vector2(3f, -3f);
            hintRing.gameObject.SetActive(false);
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
            // 합성할 무기가 사라지는 등 가리킬 버튼이 없어지면 닫는다. 합성 버튼은 무기 탭이 닫혀 있거나 패널이 접혀도
            // 비활성이므로, 그때는 닫지 않고 무기 탭을 가리킨다(12-15 AND-T07: 띄우자마자 닫혀 본 것으로 남음).
            bool weaponTabShown = activeTab == Tab.Weapon && !collapsed;
            bool gone = hintFinal && !hintFinal.gameObject.activeInHierarchy &&
                (hintKind == HintKind.Offline || (hintKind == HintKind.Merge && weaponTabShown));
            if (gone)
            {
                HideHint();
                return;
            }
            hintAge += delta;
            // 누르지 않아도 잠시 뒤 닫아 다음 안내가 막히지 않게 한다(12-22 F4: 강화 안내가 오래 남아 뽑기·임무 안내가 늦었다).
            // 복귀 안내는 복귀 요약과 함께 닫힌다.
            if (hintKind != HintKind.Offline && hintAge >= HintAutoCloseSeconds)
            {
                HideHint();
                return;
            }
            PlaceHint();
        }

        /// <summary>
        /// 가리킬 곳의 위(화면 아래쪽 버튼) 또는 아래(화면 위쪽 버튼)에 놓고 화살표를 그쪽으로 둔다.
        /// 아래 패널 안의 버튼(뽑기·합성 등)은 바로 위에 두면 안내 문구와 보유 무기를 가리므로 패널 위 빈 공간에 띄우고
        /// 버튼은 금색 테로 표시한다. 화면 위쪽 버튼은 오른쪽 임무·계정 버튼 줄을 피한다(AND-T02).
        /// </summary>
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
            float xMax = area.xMax - halfWidth - 10f;
            if (below && anchor != (RectTransform)missionButton.transform)
            {
                // 오른쪽 위 임무 버튼 줄(계정 버튼도 같은 줄)을 가리지 않게 그 왼쪽까지만 둔다.
                var side = (RectTransform)missionButton.transform;
                side.GetWorldCorners(corners);
                xMax = Mathf.Min(xMax, safeAreaRoot.InverseTransformPoint(corners[0]).x - 8f - halfWidth);
            }
            float x = Mathf.Clamp(targetX, area.xMin + halfWidth + 10f, Mathf.Max(area.xMin + halfWidth + 10f, xMax));
            bool inPanel = !below && InsidePanel(anchor);
            float baseY = max.y;
            if (inPanel)
            {
                panel.GetWorldCorners(corners);
                baseY = safeAreaRoot.InverseTransformPoint(corners[1]).y;
            }
            float y = below ? min.y - 14f - height * 0.5f - bob : baseY + 14f + height * 0.5f + bob;
            hintBubble.anchoredPosition = new Vector2(x, y) - area.center;
            hintArrow.anchoredPosition = new Vector2(Mathf.Clamp(targetX - x, -halfWidth + 18f, halfWidth - 18f),
                below ? height * 0.5f : -height * 0.5f);

            hintRing.gameObject.SetActive(inPanel);
            if (inPanel)
            {
                hintRing.sizeDelta = max - min + new Vector2(10f, 10f);
                hintRing.anchoredPosition = (min + max) * 0.5f - area.center;
                float pulse = 0.5f + 0.5f * Mathf.Sin(hintAge * 6f);
                hintRingImage.color = new Color(Gold.r, Gold.g, Gold.b, 0.08f + 0.17f * pulse);
            }
        }

        /// <summary>아래 패널의 탭 내용 안에 있는 버튼인가(탭 버튼 자체는 패널 맨 위라 바로 위에 둬도 된다).</summary>
        private bool InsidePanel(RectTransform anchor)
        {
            if (!panel || !anchor.IsChildOf(panel))
                return false;
            foreach (var tab in tabs)
                if (tab.Button && anchor == (RectTransform)tab.Button.transform)
                    return false;
            return true;
        }
    }
}
