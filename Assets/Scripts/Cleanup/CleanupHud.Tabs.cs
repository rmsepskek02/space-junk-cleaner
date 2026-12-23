using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 탭 전환과 공용 창 틀 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
        private RectTransform Overlay(string name, float dim)
        {
            RectTransform overlay = AddPanel(name, safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, dim));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().raycastTarget = true;
            return overlay;
        }

        private static (RectTransform, TextMeshProUGUI) AddInfoBox(Transform parent, string title, string body, Color accent, int column)
        {
            RectTransform box = AddPanel(title, parent, Rail, UiArt.Button);
            box.anchorMin = new Vector2(column * 0.5f, 1f);
            box.anchorMax = new Vector2((column + 1) * 0.5f, 1f);
            box.offsetMin = new Vector2(column == 0 ? 20f : 6f, -258f);
            box.offsetMax = new Vector2(column == 0 ? -6f : -20f, -152f);
            AddLabel(box, title, 18, accent, TextAlignmentOptions.Center, 1f, -38f, -10f, bold: true);
            TextMeshProUGUI text = AddLabel(box, body, 15, Color.white, TextAlignmentOptions.Center, 1f, -96f, -40f);
            text.textWrappingMode = TextWrappingModes.Normal;
            return (box, text);
        }

        private static void PlaceHalf(RectTransform rect, int column)
        {
            rect.anchorMin = new Vector2(column * 0.5f, 0f);
            rect.anchorMax = new Vector2((column + 1) * 0.5f, 0f);
            rect.offsetMin = new Vector2(column == 0 ? 20f : 6f, 16f);
            rect.offsetMax = new Vector2(column == 0 ? -6f : -20f, 72f);
        }

        private RectTransform TabContent(string name)
        {
            RectTransform content = MakeRect(name, panel);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = new Vector2(0f, 8f);
            content.offsetMax = new Vector2(0f, -60f);
            return content;
        }

        private (Tab, Button, TextMeshProUGUI) AddTab(RectTransform parent, Tab tab, string text, int column)
        {
            (Button button, _) = AddButton(parent, text, Rail, () => OnTab(tab));
            var rect = (RectTransform)button.transform;
            const int columns = 4;
            rect.anchorMin = new Vector2(column / (float)columns, 1f);
            rect.anchorMax = new Vector2((column + 1) / (float)columns, 1f);
            rect.offsetMin = new Vector2(column == 0 ? 12f : 4f, -54f);
            rect.offsetMax = new Vector2(column == columns - 1 ? -12f : -4f, -10f);
            TextMeshProUGUI label = AddLabel(rect, text, 18, Muted, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            return (tab, button, label);
        }

        private void OnTab(Tab tab)
        {
            if (tab == activeTab)
                collapsed = !collapsed;
            else
                collapsed = false;
            ShowTab(tab);
        }

        private void ShowTab(Tab tab)
        {
            activeTab = tab;
            if (tab == Tab.Weapon && !collapsed)
                weaponNew = false;
            if (tab == Tab.Wardrobe && !collapsed)
                OpenedWardrobe();
            panel.offsetMax = new Vector2(-14f, 12f + (collapsed ? CollapsedHeight : ExpandedHeight));
            for (int i = 0; i < tabContents.Length; i++)
                tabContents[i].SetActive(!collapsed && i == (int)tab);
            PaintTabs();
        }

        private void PaintTabs()
        {
            foreach (var entry in tabs)
            {
                bool selected = entry.Tab == activeTab && !collapsed;
                Color color = selected ? Mint : Rail;
                // 카드가 닿으면 무기 탭이 금색으로 번쩍였다가 돌아온다.
                if (entry.Tab == Tab.Weapon && tabFlash >= 0f)
                    color = Color.Lerp(Gold, color, tabFlash / TabFlashTime);
                ((Image)entry.Button.targetGraphic).color = color;
                entry.Label.color = selected ? Ink : Muted;
                entry.Label.text = TabText(entry.Tab);
            }
        }
    }
}
