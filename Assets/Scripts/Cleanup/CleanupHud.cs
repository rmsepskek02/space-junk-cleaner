using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed class CleanupHud
    {
        private static readonly Color Panel = new(0.058f, 0.103f, 0.16f, 0.96f);
        private static readonly Color Rail = new(0.14f, 0.23f, 0.31f);
        private static readonly Color Mint = new(0.43f, 1f, 0.85f);
        private static readonly Color Muted = new(0.66f, 0.78f, 0.87f);
        private static readonly Color Ink = new(0.035f, 0.12f, 0.14f);
        private readonly RectTransform safeAreaRoot;
        private readonly Font font;
        private readonly Text scrap;
        private readonly Text progress;
        private readonly RectTransform progressFill;
        private readonly Text level;
        private readonly Text damage;
        private readonly Button upgrade;
        private readonly Text action;
        private readonly GameObject returnOverlay;
        private readonly Text returnDebris;
        private readonly Text returnScrap;
        private readonly Text returnAction;
        private int awayDebris;
        private int awayScrap;
        private Rect safeArea;
        private Vector2Int screenSize;

        public CleanupHud(Transform parent, UnityAction onUpgrade)
        {
            var canvasObject = new GameObject("Cleanup HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.matchWidthOrHeight = 0.3f;

            if (!EventSystem.current)
            {
                var input = new GameObject("Cleanup UI input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                input.transform.SetParent(parent, false);
            }

            safeAreaRoot = MakeRect("Safe area", canvasObject.transform);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            RectTransform top = AddPanel("Sector HUD", safeAreaRoot, Panel);
            StretchRow(top, 1f, -120f, -12f, 14f);
            AddLabel(top, "SECTOR 01", 19, Muted, TextAnchor.MiddleLeft, 1f, -43f, -13f);
            scrap = AddLabel(top, "", 25, Mint, TextAnchor.MiddleRight, 1f, -43f, -13f, bold: true);
            progress = AddLabel(top, "", 18, Color.white, TextAnchor.MiddleLeft, 1f, -77f, -47f);
            RectTransform progressRail = AddPanel("Progress rail", top, Rail);
            StretchRow(progressRail, 1f, -96f, -88f, 16f);
            progressFill = AddPanel("Progress fill", progressRail, Mint);
            progressFill.anchorMin = Vector2.zero;
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;

            RectTransform card = AddPanel("Laser upgrade card", safeAreaRoot, Panel);
            StretchRow(card, 0f, 12f, 165f, 14f);
            level = AddLabel(card, "", 23, Color.white, TextAnchor.MiddleLeft, 1f, -41f, -13f, bold: true);
            damage = AddLabel(card, "", 19, Muted, TextAnchor.MiddleLeft, 1f, -72f, -45f);

            RectTransform buttonRect = AddPanel("Upgrade laser", card, Mint);
            StretchRow(buttonRect, 0f, 12f, 67f, 16f);
            Image buttonImage = buttonRect.GetComponent<Image>();
            buttonImage.raycastTarget = true;
            upgrade = buttonRect.gameObject.AddComponent<Button>();
            upgrade.targetGraphic = buttonImage;
            upgrade.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = new Color(0.87f, 1f, 0.97f);
            colors.pressedColor = new Color(0.72f, 0.91f, 0.87f);
            colors.disabledColor = Color.white;
            upgrade.colors = colors;
            upgrade.onClick.AddListener(onUpgrade);
            action = AddLabel(buttonRect, "", 22, Ink, TextAnchor.MiddleCenter, 0.5f, -24f, 24f, bold: true);

            RectTransform overlay = AddPanel("Offline summary overlay", safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, 0.78f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().raycastTarget = true;
            returnOverlay = overlay.gameObject;

            RectTransform summary = AddPanel("Offline summary", overlay, Panel);
            StretchRow(summary, 0.5f, -114f, 114f, 32f);
            AddLabel(summary, "WHILE YOU WERE AWAY", 23, Color.white, TextAnchor.MiddleCenter, 1f, -56f, -15f, bold: true);
            returnDebris = AddLabel(summary, "", 21, Muted, TextAnchor.MiddleCenter, 1f, -94f, -60f);
            returnScrap = AddLabel(summary, "", 24, Mint, TextAnchor.MiddleCenter, 1f, -135f, -96f, bold: true);
            RectTransform continueRect = AddPanel("Continue", summary, Mint);
            StretchRow(continueRect, 0f, 15f, 71f, 20f);
            Image continueImage = continueRect.GetComponent<Image>();
            continueImage.raycastTarget = true;
            Button continueButton = continueRect.gameObject.AddComponent<Button>();
            continueButton.targetGraphic = continueImage;
            continueButton.navigation = new Navigation { mode = Navigation.Mode.None };
            continueButton.onClick.AddListener(() =>
            {
                awayDebris = 0;
                awayScrap = 0;
                returnOverlay.SetActive(false);
            });
            returnAction = AddLabel(continueRect, "", 22, Ink, TextAnchor.MiddleCenter, 0.5f, -24f, 24f, bold: true);
            returnOverlay.SetActive(false);
            UpdateSafeArea();
        }

        public bool IsReturnSummaryOpen => returnOverlay.activeSelf;

        public void ShowReturnSummary(int debris, int earnedScrap, bool sectorCleared)
        {
            awayDebris += debris;
            awayScrap += earnedScrap;
            returnDebris.text = $"DEBRIS CLEARED  {awayDebris}";
            returnScrap.text = $"+{awayScrap} SCRAP";
            returnAction.text = sectorCleared ? "VIEW SECTOR CLEAR" : "CONTINUE";
            returnOverlay.SetActive(true);
        }

        public void Refresh(CleanupRun run, bool stalled = false)
        {
            scrap.text = $"SCRAP {run.Scrap}";
            string progressText = $"{run.ClearedDebris} / {run.TotalDebris}";
            progress.text = run.IsComplete ? $"SECTOR CLEAR  {progressText}" :
                stalled ? $"ROUTE UNAVAILABLE  {progressText}" : $"CLEARED  {progressText}";
            progressFill.anchorMax = new Vector2(run.TotalDebris > 0 ? (float)run.ClearedDebris / run.TotalDebris : 0f, 1f);
            level.text = $"BASIC LASER   LV. {run.LaserLevel}";
            int? cost = run.NextUpgradeCost;
            damage.text = cost.HasValue && !run.IsComplete
                ? $"DAMAGE   {run.LaserDamage}  >  {run.LaserDamage + 1}"
                : $"DAMAGE   {run.LaserDamage}";
            action.text = run.IsComplete ? "SECTOR CLEAR" : stalled ? "UPGRADE UNAVAILABLE" :
                cost.HasValue ? $"UPGRADE   /   {cost.Value} SCRAP" : "MAX LEVEL";
            upgrade.interactable = !stalled && run.CanUpgrade;
            ((Image)upgrade.targetGraphic).color = upgrade.interactable ? Mint : Rail;
            action.color = upgrade.interactable ? Ink : Muted;
        }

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

        private static RectTransform AddPanel(string name, Transform parent, Color color)
        {
            RectTransform rect = MakeRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private Text AddLabel(Transform parent, string content, int size, Color color, TextAnchor alignment,
            float anchor, float bottom, float top, bool bold = false)
        {
            RectTransform rect = MakeRect(content.Length > 0 ? content : "HUD text", parent);
            StretchRow(rect, anchor, bottom, top, 16f);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = alignment;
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
