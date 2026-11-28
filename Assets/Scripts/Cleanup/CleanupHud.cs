using TMPro;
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
        private static readonly Color Lilac = new(0.75f, 0.66f, 1f);
        private static readonly Color Amber = new(1f, 0.74f, 0.38f);
        private static readonly Color Muted = new(0.66f, 0.78f, 0.87f);
        private static readonly Color Ink = new(0.035f, 0.12f, 0.14f);
        private readonly RectTransform safeAreaRoot;
        private readonly TextMeshProUGUI scrap;
        private readonly TextMeshProUGUI progress;
        private readonly RectTransform progressFill;
        private readonly TextMeshProUGUI level;
        private readonly TextMeshProUGUI damage;
        private readonly Button upgrade;
        private readonly TextMeshProUGUI action;
        private readonly (CleanupWeapon Weapon, Button Button, TextMeshProUGUI Label)[] weapons;
        private readonly GameObject returnOverlay;
        private readonly TextMeshProUGUI returnDebris;
        private readonly TextMeshProUGUI returnScrap;
        private readonly TextMeshProUGUI returnAction;
        private int awayDebris;
        private int awayScrap;
        private Rect safeArea;
        private Vector2Int screenSize;

        public CleanupHud(Transform parent, UnityAction onUpgrade, UnityAction<CleanupWeapon> onWeapon)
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

            RectTransform top = AddPanel("Sector HUD", safeAreaRoot, Panel);
            StretchRow(top, 1f, -120f, -12f, 14f);
            AddLabel(top, "섹터 01", 19, Muted, TextAlignmentOptions.Left, 1f, -43f, -13f);
            scrap = AddLabel(top, "", 25, Mint, TextAlignmentOptions.Right, 1f, -43f, -13f, bold: true);
            progress = AddLabel(top, "", 18, Color.white, TextAlignmentOptions.Left, 1f, -77f, -47f);
            RectTransform progressRail = AddPanel("Progress rail", top, Rail);
            StretchRow(progressRail, 1f, -96f, -88f, 16f);
            progressFill = AddPanel("Progress fill", progressRail, Mint);
            progressFill.anchorMin = Vector2.zero;
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;

            RectTransform card = AddPanel("Weapon card", safeAreaRoot, Panel);
            StretchRow(card, 0f, 12f, 228f, 14f);
            level = AddLabel(card, "", 23, Color.white, TextAlignmentOptions.Left, 1f, -41f, -13f, bold: true);
            damage = AddLabel(card, "", 19, Muted, TextAlignmentOptions.Left, 1f, -72f, -45f);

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
            action = AddLabel(buttonRect, "", 22, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
            weapons = new[]
            {
                AddWeaponSlot(card, CleanupWeapon.Laser, 0, onWeapon),
                AddWeaponSlot(card, CleanupWeapon.Pulse, 1, onWeapon),
                AddWeaponSlot(card, CleanupWeapon.Focused, 2, onWeapon)
            };

            RectTransform overlay = AddPanel("Offline summary overlay", safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, 0.78f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().raycastTarget = true;
            returnOverlay = overlay.gameObject;

            RectTransform summary = AddPanel("Offline summary", overlay, Panel);
            StretchRow(summary, 0.5f, -114f, 114f, 32f);
            AddLabel(summary, "자리를 비운 동안", 23, Color.white, TextAlignmentOptions.Center, 1f, -56f, -15f, bold: true);
            returnDebris = AddLabel(summary, "", 21, Muted, TextAlignmentOptions.Center, 1f, -94f, -60f);
            returnScrap = AddLabel(summary, "", 24, Mint, TextAlignmentOptions.Center, 1f, -135f, -96f, bold: true);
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
            returnAction = AddLabel(continueRect, "", 22, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
            returnOverlay.SetActive(false);
            UpdateSafeArea();
        }

        public bool IsReturnSummaryOpen => returnOverlay.activeSelf;

        public void ShowReturnSummary(int debris, int earnedScrap, bool sectorCleared)
        {
            awayDebris += debris;
            awayScrap += earnedScrap;
            returnDebris.text = $"청소한 잔해  {awayDebris}";
            returnScrap.text = $"+{awayScrap} 고철";
            returnAction.text = sectorCleared ? "구역 청소 완료 보기" : "계속하기";
            returnOverlay.SetActive(true);
        }

        public void Refresh(CleanupRun run, bool stalled = false)
        {
            scrap.text = $"고철 {run.Scrap}";
            string progressText = $"{run.ClearedDebris} / {run.TotalDebris}";
            progress.text = run.IsComplete ? $"구역 청소 완료  {progressText}" :
                stalled ? $"경로 없음  {progressText}" : $"청소  {progressText}";
            progressFill.anchorMax = new Vector2(run.TotalDebris > 0 ? (float)run.ClearedDebris / run.TotalDebris : 0f, 1f);
            level.text = $"{WeaponName(run.Weapon)}   레벨 {run.LaserLevel}";
            int? cost = run.NextUpgradeCost;
            string direct = cost.HasValue && !run.IsComplete
                ? $"피해량 {run.WeaponDamage} > {run.WeaponDamage + 1}"
                : $"피해량 {run.WeaponDamage}";
            damage.text = run.Weapon == CleanupWeapon.Pulse
                ? $"{direct}   /   범위 피해 {CleanupCombat.SplashDamage(run.LaserDamage)}"
                : direct;
            RefreshWeaponSlots(run);
            action.text = run.IsComplete ? "구역 청소 완료" : stalled ? "강화 불가" :
                cost.HasValue ? $"강화   /   {cost.Value} 고철" : "최대 레벨";
            upgrade.interactable = !stalled && run.CanUpgrade;
            ((Image)upgrade.targetGraphic).color = upgrade.interactable ? Mint : Rail;
            action.color = upgrade.interactable ? Ink : Muted;
        }

        private static (CleanupWeapon Weapon, Button Button, TextMeshProUGUI Label) AddWeaponSlot(
            Transform parent, CleanupWeapon weapon, int column, UnityAction<CleanupWeapon> onWeapon)
        {
            RectTransform rect = AddPanel(WeaponName(weapon), parent, Rail);
            rect.anchorMin = new Vector2(column / 3f, 0f);
            rect.anchorMax = new Vector2((column + 1) / 3f, 0f);
            rect.offsetMin = new Vector2(column == 0 ? 16f : 4f, 75f);
            rect.offsetMax = new Vector2(column == 2 ? -16f : -4f, 133f);
            Image background = rect.GetComponent<Image>();
            background.raycastTarget = true;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => onWeapon(weapon));
            TextMeshProUGUI label = AddLabel(rect, "", 15, Muted, TextAlignmentOptions.Center, 0.5f, -27f, 27f, bold: true);
            return (weapon, button, label);
        }

        private void RefreshWeaponSlots(CleanupRun run)
        {
            foreach (var slot in weapons)
            {
                bool equipped = run.Weapon == slot.Weapon;
                bool available = run.CanSelectWeapon(slot.Weapon);
                string status = equipped ? "장착 중" : run.IsUnlocked(slot.Weapon) ? "장착" :
                    $"고철 {CleanupCombat.UnlockCost(slot.Weapon)}";
                slot.Label.text = $"{WeaponName(slot.Weapon)}\n{status}";
                slot.Button.interactable = available;
                ((Image)slot.Button.targetGraphic).color = equipped ? WeaponColor(slot.Weapon) : Rail;
                slot.Label.color = equipped ? Ink : available ? Color.white : Muted;
            }
        }

        private static string WeaponName(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => "펄스 발사기",
            CleanupWeapon.Focused => "집중 레이저",
            _ => "기본 레이저"
        };

        private static Color WeaponColor(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => Lilac,
            CleanupWeapon.Focused => Amber,
            _ => Mint
        };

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
