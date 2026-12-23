using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 안전 영역과 UI 생성 함수 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
        public void UpdateSafeArea()
        {
            Vector2Int size = new(Screen.width, Screen.height);
            Rect area = Screen.safeArea;
            if (size.x <= 0 || size.y <= 0 || (size == screenSize && area == safeArea))
                return;

            screenSize = size;
            safeArea = area;
            var inverseSize = new Vector2(1f / size.x, 1f / size.y);
            safeAreaRoot.anchorMin = Vector2.Scale(area.min, inverseSize);
            safeAreaRoot.anchorMax = Vector2.Scale(area.max, inverseSize);
            safeAreaRoot.offsetMin = safeAreaRoot.offsetMax = Vector2.zero;
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        // 그림이 있으면 9-slice로 늘려 그리고, 없으면 단색 사각형으로 그린다.
        private static RectTransform AddPanel(string name, Transform parent, Color color, Sprite sprite = null)
        {
            RectTransform rect = MakeRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = UiArt.SliceScale;
            }
            return rect;
        }

        private static (Button, Image) AddButton(Transform parent, string name, Color color, UnityAction onClick)
        {
            RectTransform rect = AddPanel(name, parent, color, UiArt.Button);
            Image image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = new Color(0.92f, 1f, 0.98f);
            colors.pressedColor = new Color(0.75f, 0.9f, 0.86f);
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(onClick);
            // 모든 버튼은 누를 때 짧은 딸깍 소리를 낸다.
            button.onClick.AddListener(() => CleanupAudio.Play(Sfx.Click));
            return (button, image);
        }

        private static RectTransform AddIcon(Transform parent, Sprite sprite, Vector2 anchor, Vector2 position)
        {
            if (!sprite)
                return null;
            RectTransform rect = MakeRect("Icon", parent);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(anchor.x, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return rect;
        }

        // UI 텍스트는 메이플스토리 TextMeshPro 폰트를 쓴다(AGENTS.md 5번). 강조는 Bold, 보조 정보는 Light.
        private static TextMeshProUGUI AddLabel(Transform parent, string content, int size, Color color,
            TextAlignmentOptions alignment, float anchor, float bottom, float top, bool bold = false)
        {
            RectTransform rect = MakeRect(content.Length > 0 ? content : "HUD text", parent);
            StretchRow(rect, anchor, bottom, top, 16f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = bold ? UiFonts.Bold : UiFonts.Light;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            // 재화 아이콘 태그(<sprite name="cell">)를 쓸 수 있게 한다(12-15 지갑·재화 아이콘).
            if (UiIcons.Asset)
                label.spriteAsset = UiIcons.Asset;
            label.text = content;
            label.raycastTarget = false;
            return label;
        }

        private static void StretchRow(RectTransform rect, float y, float bottom, float top, float inset)
        {
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.offsetMin = new Vector2(inset, bottom);
            rect.offsetMax = new Vector2(-inset, top);
        }
    }
}
