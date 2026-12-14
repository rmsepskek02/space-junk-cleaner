using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 외형 탭과 상점 창(12-14). 외형 탭은 큰 미리보기, 종류(색상·문양·무늬·오라) 버튼, 칸 목록으로 가진 외형을 고른다.
    /// 상점은 임무 버튼 아래 버튼(또는 외형 탭의 "상점")으로 열고, 테마 세트 · 낱개 외형 · 혜택 상품 자리를 보여 준다.
    /// 상점에서는 잠긴 상품도 입어 볼 수 있다. 결제 연결 전에는 출시 빌드에서 "준비 중", 개발 빌드에서는 바로 받는다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const int WardrobeColumns = 5;
        private const float WardrobeCell = 62f;
        private const float ShopRowHeight = 66f;
        private static readonly Color LockedTile = new(0.08f, 0.13f, 0.19f);

        /// <summary>외형 탭에서 가진 외형을 골랐다.</summary>
        public event System.Action<CosmeticItem> CosmeticEquipped;
        /// <summary>상점에서 받기를 눌렀다(낱개는 1개, 세트는 4개).</summary>
        public event System.Action<CosmeticItem[]> CosmeticsBought;

        private sealed class CosmeticCell
        {
            public CosmeticItem Item;
            public Button Button;
            public Image Back;
            public Outline Outline;
            public RectTransform Icon;
            public TextMeshProUGUI State;
        }

        // ---------- 외형 탭 ----------
        private bool wardrobeNew;
        private CosmeticKind wardrobeKind;
        private CosmeticItem wardrobeSelected;
        private CleanupRobotPreview wardrobePreview;
        private TextMeshProUGUI wardrobeName;
        private TextMeshProUGUI wardrobeHow;
        private ScrollRect wardrobeScroll;
        private readonly RectTransform[] wardrobeGrids = new RectTransform[CleanupCosmetics.KindCount];
        private readonly (Button Button, TextMeshProUGUI Label)[] wardrobeKinds = new (Button, TextMeshProUGUI)[CleanupCosmetics.KindCount];
        private readonly List<CosmeticCell> wardrobeCells = new();
        private float wardrobeAge;
        private (int Version, int Best, CosmeticKind Kind, CosmeticItem Selected) wardrobeDrawn = (-1, 0, 0, null);

        public bool WardrobeTabMarked => wardrobeNew;
        public bool IsWardrobeOpen => activeTab == Tab.Wardrobe && !collapsed;

        /// <summary>새 여정 외형을 얻었다. 외형 탭을 열 때까지 "!"를 단다.</summary>
        public void MarkWardrobeNew()
        {
            wardrobeNew = true;
            PaintTabs();
        }

        public void OpenWardrobeTab()
        {
            collapsed = false;
            ShowTab(Tab.Wardrobe);
        }

        private void OpenedWardrobe()
        {
            wardrobeNew = false;
            wardrobeDrawn = (-1, 0, 0, null);
            if (lastRun != null)
                RefreshWardrobe(lastRun);
        }

        public bool StripShowing => stripTime > 0f;

        private GameObject BuildWardrobeTab()
        {
            RectTransform content = TabContent("Wardrobe tab");

            // 왼쪽: 큰 미리보기, 이름, 얻는 방법, 상점 바로가기.
            RectTransform frame = AddPanel("Wardrobe preview frame", content, new Color(0.03f, 0.06f, 0.1f, 0.9f), UiArt.Button);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
            frame.anchoredPosition = new Vector2(16f, -2f);
            frame.sizeDelta = new Vector2(156f, 150f);
            frame.gameObject.AddComponent<RectMask2D>();
            wardrobePreview = new CleanupRobotPreview(frame, 96f);
            wardrobePreview.Root.anchorMin = wardrobePreview.Root.anchorMax = new Vector2(0.5f, 0.5f);

            wardrobeName = AddLabel(content, "", 17, Color.white, TextAlignmentOptions.Center, 1f, -178f, -156f, bold: true);
            LeftColumn(wardrobeName.rectTransform);
            wardrobeHow = AddLabel(content, "", 14, Muted, TextAlignmentOptions.Top, 1f, -228f, -180f);
            wardrobeHow.textWrappingMode = TextWrappingModes.Normal;
            LeftColumn(wardrobeHow.rectTransform);

            (Button shop, _) = AddButton(content, "Wardrobe shop", Violet, OpenShop);
            var shopRect = (RectTransform)shop.transform;
            shopRect.anchorMin = shopRect.anchorMax = shopRect.pivot = new Vector2(0f, 0f);
            shopRect.anchoredPosition = new Vector2(16f, 4f);
            shopRect.sizeDelta = new Vector2(156f, 46f);
            RectTransform shopIcon = AddIcon(shopRect, UiArt.IconShop, new Vector2(0f, 0.5f), new Vector2(14f, 0f));
            if (shopIcon)
                shopIcon.sizeDelta = new Vector2(28f, 28f);
            TextMeshProUGUI shopLabel = AddLabel(shopRect, "상점", 19, Ink, TextAlignmentOptions.Center, 0.5f, -23f, 23f, bold: true);
            shopLabel.rectTransform.offsetMin = new Vector2(shopIcon ? 34f : 0f, -23f);

            // 오른쪽: 종류 버튼과 칸 목록.
            RectTransform right = MakeRect("Wardrobe list", content);
            right.anchorMin = Vector2.zero;
            right.anchorMax = Vector2.one;
            right.offsetMin = new Vector2(184f, 0f);
            right.offsetMax = new Vector2(-12f, 0f);
            for (int kind = 0; kind < CleanupCosmetics.KindCount; kind++)
            {
                var captured = (CosmeticKind)kind;
                (Button button, _) = AddButton(right, "Wardrobe kind", Rail, () => SelectWardrobeKind(captured));
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(kind / 4f, 1f);
                rect.anchorMax = new Vector2((kind + 1) / 4f, 1f);
                rect.offsetMin = new Vector2(kind == 0 ? 0f : 3f, -40f);
                rect.offsetMax = new Vector2(kind == 3 ? 0f : -3f, -2f);
                TextMeshProUGUI label = AddLabel(rect, CleanupCosmetics.KindNames[kind], 15, Muted, TextAlignmentOptions.Center, 0.5f, -19f, 19f, bold: true);
                label.rectTransform.offsetMin = new Vector2(0f, -19f);
                label.rectTransform.offsetMax = new Vector2(0f, 19f);
                wardrobeKinds[kind] = (button, label);
            }

            RectTransform viewport = MakeRect("Wardrobe viewport", right);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 0f);
            viewport.offsetMax = new Vector2(0f, -48f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            wardrobeScroll = viewport.gameObject.AddComponent<ScrollRect>();
            wardrobeScroll.viewport = viewport;
            wardrobeScroll.horizontal = false;
            wardrobeScroll.movementType = ScrollRect.MovementType.Clamped;
            wardrobeScroll.scrollSensitivity = 20f;
            for (int kind = 0; kind < CleanupCosmetics.KindCount; kind++)
            {
                RectTransform grid = MakeRect("Wardrobe grid", viewport);
                grid.anchorMin = new Vector2(0f, 1f);
                grid.anchorMax = Vector2.one;
                grid.pivot = new Vector2(0.5f, 1f);
                grid.anchoredPosition = Vector2.zero;
                IReadOnlyList<CosmeticItem> items = CleanupCosmetics.Of((CosmeticKind)kind);
                int rows = (items.Count + WardrobeColumns - 1) / WardrobeColumns;
                grid.sizeDelta = new Vector2(0f, rows * WardrobeCell);
                for (int i = 0; i < items.Count; i++)
                {
                    CosmeticItem item = items[i];
                    CosmeticCell cell = AddCosmeticCell(grid, item, i % WardrobeColumns, WardrobeColumns, i / WardrobeColumns,
                        WardrobeCell, () => TapWardrobe(item));
                    wardrobeCells.Add(cell);
                }
                wardrobeGrids[kind] = grid;
            }
            SelectWardrobeKind(CosmeticKind.Color);
            return content.gameObject;
        }

        private static void LeftColumn(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
            rect.anchorMax = new Vector2(0f, rect.anchorMax.y);
            rect.offsetMin = new Vector2(10f, rect.offsetMin.y);
            rect.offsetMax = new Vector2(178f, rect.offsetMax.y);
        }

        /// <summary>외형 한 칸. 위쪽에 외형 그림, 아래쪽에 상태 글자(착용·잠김·보유).</summary>
        private static CosmeticCell AddCosmeticCell(RectTransform parent, CosmeticItem item, int column, int columns, int row,
            float height, UnityAction onTap)
        {
            (Button button, Image back) = AddButton(parent, item.Id, Rail, onTap);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2((float)column / columns, 1f);
            rect.anchorMax = new Vector2((float)(column + 1) / columns, 1f);
            rect.offsetMin = new Vector2(3f, -(row + 1) * height + 3f);
            rect.offsetMax = new Vector2(-3f, -row * height - 3f);
            Outline outline = back.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.enabled = false;

            RectTransform mask = MakeRect("Icon mask", rect);
            mask.anchorMin = Vector2.zero;
            mask.anchorMax = Vector2.one;
            mask.offsetMin = new Vector2(4f, 4f);
            mask.offsetMax = new Vector2(-4f, -4f);
            mask.gameObject.AddComponent<RectMask2D>();
            BuildCosmeticIcon(mask, item, height - 8f);

            TextMeshProUGUI state = AddLabel(rect, "", 11, Color.white, TextAlignmentOptions.Bottom, 0f, 2f, 18f, bold: true);
            state.rectTransform.offsetMin = new Vector2(0f, 2f);
            state.rectTransform.offsetMax = new Vector2(0f, 18f);
            state.font = UiFonts.BoldOutline;
            return new CosmeticCell { Item = item, Button = button, Back = back, Outline = outline, Icon = mask, State = state };
        }

        /// <summary>
        /// 칸 그림. 색상은 몸체, 문양은 배지를 확대해 가운데로, 무늬는 흰 몸체 위에, 오라는 작은 몸체 뒤에 그린다.
        /// 문양·무늬·오라의 "없음"은 글자로 보여 준다.
        /// </summary>
        private static void BuildCosmeticIcon(RectTransform parent, CosmeticItem item, float size)
        {
            Sprite sprite = CleanupArt.Cosmetic(item);
            if (item.Kind != CosmeticKind.Color && !sprite)
            {
                TextMeshProUGUI none = AddLabel(parent, "없음", 14, Muted, TextAlignmentOptions.Center, 0.5f, -12f, 12f, bold: true);
                none.rectTransform.offsetMin = new Vector2(0f, -12f);
                none.rectTransform.offsetMax = new Vector2(0f, 12f);
                return;
            }
            switch (item.Kind)
            {
                case CosmeticKind.Color:
                    IconImage(parent, sprite, size, Vector2.zero);
                    break;
                case CosmeticKind.Emblem:
                    // 배지는 그림 중심에서 아래로 48/256 자리에 있다. 3.4배로 키워 가운데로 올린다.
                    const float zoom = 3.4f;
                    IconImage(parent, sprite, size * zoom, new Vector2(0f, size * zoom * 48f / 256f));
                    break;
                case CosmeticKind.Pattern:
                    IconImage(parent, CleanupArt.RobotBody, size, Vector2.zero);
                    IconImage(parent, sprite, size, Vector2.zero);
                    break;
                default:
                    IconImage(parent, sprite, size * 1.05f, Vector2.zero);
                    IconImage(parent, CleanupArt.RobotBody, size * 0.42f, Vector2.zero);
                    break;
            }
        }

        private static void IconImage(RectTransform parent, Sprite sprite, float size, Vector2 position)
        {
            if (!sprite)
                return;
            RectTransform rect = MakeRect("Icon", parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        public void SelectWardrobeKind(CosmeticKind kind)
        {
            wardrobeKind = kind;
            wardrobeSelected = null;
            for (int i = 0; i < wardrobeGrids.Length; i++)
                if (wardrobeGrids[i])
                    wardrobeGrids[i].gameObject.SetActive(i == (int)kind);
            wardrobeScroll.content = wardrobeGrids[(int)kind];
            wardrobeScroll.verticalNormalizedPosition = 1f;
            for (int i = 0; i < wardrobeKinds.Length; i++)
            {
                if (wardrobeKinds[i].Button == null)
                    continue;
                bool selected = i == (int)kind;
                ((Image)wardrobeKinds[i].Button.targetGraphic).color = selected ? Lilac : Rail;
                wardrobeKinds[i].Label.color = selected ? Ink : Muted;
            }
            if (lastRun != null)
                RefreshWardrobe(lastRun);
        }

        /// <summary>칸을 눌렀다. 가진 외형이면 바로 입고, 잠긴 외형이면 얻는 방법을 보여 준다.</summary>
        public void TapWardrobe(CosmeticItem item)
        {
            wardrobeSelected = item;
            if (lastRun != null && lastRun.Wardrobe.Owns(item, lastRun.BestStage))
                CosmeticEquipped?.Invoke(item);
            if (lastRun != null)
                RefreshWardrobe(lastRun);
        }

        private void RefreshWardrobe(CleanupRun run)
        {
            if (wardrobePreview == null || !IsWardrobeOpen)
                return;
            CleanupWardrobe wardrobe = run.Wardrobe;
            int best = run.BestStage;
            var drawn = (wardrobe.Version, best, wardrobeKind, wardrobeSelected);
            if (drawn == wardrobeDrawn)
                return;
            wardrobeDrawn = drawn;
            wardrobePreview.Dress(wardrobe, best);
            CosmeticItem worn = wardrobe.Worn(wardrobeKind, best);
            CosmeticItem shown = wardrobeSelected ?? worn;
            bool owned = wardrobe.Owns(shown, best);
            wardrobeName.text = shown.Name;
            wardrobeHow.text = owned ? (shown == worn ? "착용 중" : "보유") : $"<color=#FFD66B>잠김</color>\n{CleanupCosmetics.HowToGet(shown)}";
            foreach (CosmeticCell cell in wardrobeCells)
            {
                if (cell.Item.Kind != wardrobeKind)
                    continue;
                bool has = wardrobe.Owns(cell.Item, best);
                bool wearing = cell.Item == wardrobe.Worn(cell.Item.Kind, best);
                PaintCell(cell, has, wearing, cell.Item == wardrobeSelected, has ? (wearing ? "착용" : "") : "잠김");
            }
        }

        private static void PaintCell(CosmeticCell cell, bool owned, bool wearing, bool selected, string state)
        {
            cell.Back.color = wearing ? new Color(0.2f, 0.42f, 0.4f) : owned ? Rail : LockedTile;
            cell.Outline.enabled = selected || wearing;
            cell.Outline.effectColor = selected ? Gold : Mint;
            foreach (Graphic graphic in cell.Icon.GetComponentsInChildren<Graphic>())
                graphic.color = new Color(1f, 1f, 1f, owned ? 1f : 0.4f);
            cell.State.text = state;
            cell.State.color = wearing ? Mint : owned ? Muted : Gold;
        }

        private void AnimateWardrobe(float delta)
        {
            wardrobeAge += delta;
            if (IsWardrobeOpen)
                wardrobePreview?.Animate(wardrobeAge);
            if (IsShopOpen)
                shopPreview?.Animate(wardrobeAge);
        }

        // ---------- 상점 ----------
        private enum ShopEntry { None, Set, Item, Benefit }

        private GameObject shopOverlay;
        private CleanupRobotPreview shopPreview;
        private TextMeshProUGUI shopName;
        private TextMeshProUGUI shopDetail;
        private Button shopBuy;
        private TextMeshProUGUI shopBuyLabel;
        private ScrollRect shopScroll;
        private ShopEntry shopEntry;
        private int shopIndex;
        private readonly List<CosmeticCell> shopCells = new();
        private readonly List<(Image Back, Outline Outline, TextMeshProUGUI Price)> shopSetRows = new();
        private readonly List<(Image Back, Outline Outline)> shopBenefitRows = new();
        private static readonly List<CosmeticItem> PaidItems = new();

        public bool IsShopOpen => shopOverlay && shopOverlay.activeSelf;

        private void BuildShopButton()
        {
            (Button button, _) = AddButton(safeAreaRoot, "Shop button", Rail, OpenShop);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(54f, 54f);
            // 임무 버튼(-120) 바로 아래.
            rect.anchoredPosition = new Vector2(-14f, -180f);
            RectTransform icon = MakeRect("Shop icon", rect);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(40f, 40f);
            Image iconImage = icon.gameObject.AddComponent<Image>();
            iconImage.sprite = UiArt.IconShop;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.enabled = UiArt.IconShop;
            if (!UiArt.IconShop)
                AddLabel(rect, "상점", 15, Color.white, TextAlignmentOptions.Center, 0.5f, -12f, 12f, bold: true);
        }

        private void BuildShopWindow()
        {
            if (PaidItems.Count == 0)
                foreach (CosmeticItem item in CleanupCosmetics.All)
                    if (item.Source == CosmeticSource.Paid)
                        PaidItems.Add(item);

            RectTransform dim = Overlay("Shop overlay", 0.6f);
            shopOverlay = dim.gameObject;
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseShop);

            RectTransform window = AddFrame("Shop window", dim);
            StretchRow(window, 0.5f, -330f, 320f, 16f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "상점", 23, Color.white, TextAlignmentOptions.Left, 1f, -54f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close shop", Rail, CloseShop);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);

            // 위쪽: 입어 보기 미리보기와 고른 상품 정보, 받기 버튼.
            RectTransform frame = AddPanel("Shop preview frame", window, new Color(0.03f, 0.06f, 0.1f, 0.9f), UiArt.Button);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
            frame.anchoredPosition = new Vector2(18f, -62f);
            frame.sizeDelta = new Vector2(170f, 170f);
            frame.gameObject.AddComponent<RectMask2D>();
            shopPreview = new CleanupRobotPreview(frame, 104f);
            shopPreview.Root.anchorMin = shopPreview.Root.anchorMax = new Vector2(0.5f, 0.5f);

            shopName = AddLabel(window, "", 20, Color.white, TextAlignmentOptions.Left, 1f, -96f, -66f, bold: true);
            shopName.rectTransform.offsetMin = new Vector2(202f, shopName.rectTransform.offsetMin.y);
            shopDetail = AddLabel(window, "", 15, Muted, TextAlignmentOptions.TopLeft, 1f, -168f, -100f);
            shopDetail.textWrappingMode = TextWrappingModes.Normal;
            shopDetail.rectTransform.offsetMin = new Vector2(202f, shopDetail.rectTransform.offsetMin.y);
            (shopBuy, _) = AddButton(window, "Shop buy", Mint, BuyShopSelection);
            var buyRect = (RectTransform)shopBuy.transform;
            buyRect.anchorMin = new Vector2(0f, 1f);
            buyRect.anchorMax = Vector2.one;
            buyRect.offsetMin = new Vector2(202f, -230f);
            buyRect.offsetMax = new Vector2(-18f, -180f);
            shopBuyLabel = AddLabel(buyRect, "", 18, Ink, TextAlignmentOptions.Center, 0.5f, -25f, 25f, bold: true);
            shopBuyLabel.rectTransform.offsetMin = new Vector2(0f, -25f);
            shopBuyLabel.rectTransform.offsetMax = new Vector2(0f, 25f);

            // 아래쪽: 테마 세트, 낱개 외형, 혜택 상품 목록.
            RectTransform viewport = MakeRect("Shop viewport", window);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 14f);
            viewport.offsetMax = new Vector2(0f, -244f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            RectTransform list = MakeRect("Shop list", viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            shopScroll = viewport.gameObject.AddComponent<ScrollRect>();
            shopScroll.viewport = viewport;
            shopScroll.content = list;
            shopScroll.horizontal = false;
            shopScroll.movementType = ScrollRect.MovementType.Elastic;
            shopScroll.scrollSensitivity = 20f;

            float y = 0f;
            y = ShopSection(list, "테마 세트", y);
            for (int i = 0; i < CleanupCosmetics.Sets.Count; i++)
            {
                int index = i;
                shopSetRows.Add(ShopSetRow(list, CleanupCosmetics.Sets[i], y, () => SelectShop(ShopEntry.Set, index)));
                y -= ShopRowHeight;
            }
            y = ShopSection(list, "외형", y - 6f);
            RectTransform grid = MakeRect("Shop items", list);
            grid.anchorMin = new Vector2(0f, 1f);
            grid.anchorMax = Vector2.one;
            grid.pivot = new Vector2(0.5f, 1f);
            grid.offsetMin = new Vector2(14f, 0f);
            grid.offsetMax = new Vector2(-14f, 0f);
            grid.anchoredPosition = new Vector2(0f, y);
            const int columns = 6;
            int rows = (PaidItems.Count + columns - 1) / columns;
            grid.sizeDelta = new Vector2(grid.sizeDelta.x, rows * 70f);
            for (int i = 0; i < PaidItems.Count; i++)
            {
                int index = i;
                shopCells.Add(AddCosmeticCell(grid, PaidItems[i], i % columns, columns, i / columns, 70f,
                    () => SelectShop(ShopEntry.Item, index)));
            }
            y -= rows * 70f + 6f;
            y = ShopSection(list, "혜택", y);
            for (int i = 0; i < CleanupCosmetics.Benefits.Length; i++)
            {
                int index = i;
                shopBenefitRows.Add(ShopBenefitRow(list, CleanupCosmetics.Benefits[i], y, () => SelectShop(ShopEntry.Benefit, index)));
                y -= ShopRowHeight;
            }
            AddLabel(list, "가격과 결제는 출시 전에 열려요.", 13, Muted, TextAlignmentOptions.Center, 1f, y - 30f, y - 6f);
            list.sizeDelta = new Vector2(0f, -y + 40f);
            shopOverlay.SetActive(false);
        }

        private static float ShopSection(RectTransform list, string title, float y)
        {
            TextMeshProUGUI label = AddLabel(list, title, 17, Gold, TextAlignmentOptions.Left, 1f, y - 30f, y - 4f, bold: true);
            label.rectTransform.offsetMin = new Vector2(20f, y - 30f);
            return y - 34f;
        }

        private (Image, Outline, TextMeshProUGUI) ShopSetRow(RectTransform list, CosmeticSet set, float y, UnityAction onTap)
        {
            (Button button, Image back) = AddButton(list, set.Id, Rail, onTap);
            var rect = (RectTransform)button.transform;
            StretchRow(rect, 1f, y - ShopRowHeight + 4f, y, 14f);
            Outline outline = back.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.enabled = false;
            TextMeshProUGUI name = AddLabel(rect, set.Name, 17, Color.white, TextAlignmentOptions.Left, 0.5f, -12f, 12f, bold: true);
            name.rectTransform.offsetMin = new Vector2(14f, -12f);
            for (int i = 0; i < set.Items.Length; i++)
            {
                RectTransform slot = MakeRect("Set icon", rect);
                slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
                slot.sizeDelta = new Vector2(48f, 48f);
                slot.anchoredPosition = new Vector2(150f + i * 52f, 0f);
                slot.gameObject.AddComponent<RectMask2D>();
                BuildCosmeticIcon(slot, set.Items[i], 48f);
            }
            TextMeshProUGUI price = AddLabel(rect, "", 15, Muted, TextAlignmentOptions.Right, 0.5f, -12f, 12f, bold: true);
            price.rectTransform.offsetMax = new Vector2(-14f, 12f);
            return (back, outline, price);
        }

        private (Image, Outline) ShopBenefitRow(RectTransform list, ShopBenefit benefit, float y, UnityAction onTap)
        {
            (Button button, Image back) = AddButton(list, benefit.Name, Rail, onTap);
            var rect = (RectTransform)button.transform;
            StretchRow(rect, 1f, y - ShopRowHeight + 4f, y, 14f);
            Outline outline = back.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.enabled = false;
            TextMeshProUGUI name = AddLabel(rect, benefit.Name, 17, Color.white, TextAlignmentOptions.Left, 1f, -32f, -8f, bold: true);
            name.rectTransform.offsetMin = new Vector2(14f, -32f);
            TextMeshProUGUI detail = AddLabel(rect, benefit.Detail, 13, Muted, TextAlignmentOptions.Left, 1f, -54f, -34f);
            detail.rectTransform.offsetMin = new Vector2(14f, -54f);
            detail.rectTransform.offsetMax = new Vector2(-96f, -34f);
            TextMeshProUGUI price = AddLabel(rect, "준비 중", 15, Muted, TextAlignmentOptions.Right, 0.5f, -12f, 12f, bold: true);
            price.rectTransform.offsetMax = new Vector2(-14f, 12f);
            return (back, outline);
        }

        public void OpenShop()
        {
            if (!shopOverlay || lastRun == null)
                return;
            if (IsHintOpen)
                HideHint();
            shopEntry = ShopEntry.None;
            shopDrawn = (-1, 0, ShopEntry.None, 0);
            shopOverlay.SetActive(true);
            shopScroll.verticalNormalizedPosition = 1f;
            RefreshShop(lastRun);
        }

        public void CloseShop()
        {
            if (shopOverlay)
                shopOverlay.SetActive(false);
        }

        /// <summary>검증용. 상점에서 n번째 세트를 고른다.</summary>
        public void SelectShopSet(int index) => SelectShop(ShopEntry.Set, index);

        /// <summary>검증용. 상점 낱개 외형 중 이 외형을 고른다.</summary>
        public void SelectShopItem(CosmeticItem item) => SelectShop(ShopEntry.Item, PaidItems.IndexOf(item));

        public string ShopBuyText => shopBuyLabel ? shopBuyLabel.text : null;
        public bool ShopBuyEnabled => shopBuy && shopBuy.interactable;

        private void SelectShop(ShopEntry entry, int index)
        {
            shopEntry = index < 0 ? ShopEntry.None : entry;
            shopIndex = index;
            if (lastRun != null)
                RefreshShop(lastRun);
        }

        private CosmeticItem[] ShopItems() => shopEntry switch
        {
            ShopEntry.Set => CleanupCosmetics.Sets[shopIndex].Items,
            ShopEntry.Item => new[] { PaidItems[shopIndex] },
            _ => System.Array.Empty<CosmeticItem>()
        };

        private void BuyShopSelection()
        {
            if (lastRun == null || shopEntry is ShopEntry.None or ShopEntry.Benefit)
                return;
            CosmeticItem[] items = ShopItems();
            if (OwnsAll(lastRun, items))
            {
                foreach (CosmeticItem item in items)
                    CosmeticEquipped?.Invoke(item);
            }
            else if (CleanupCosmetics.DevPurchase)
            {
                CosmeticsBought?.Invoke(items);
            }
            RefreshShop(lastRun);
        }

        private static bool OwnsAll(CleanupRun run, CosmeticItem[] items)
        {
            foreach (CosmeticItem item in items)
                if (!run.Wardrobe.Owns(item, run.BestStage))
                    return false;
            return true;
        }

        private static bool WearsAll(CleanupRun run, CosmeticItem[] items)
        {
            foreach (CosmeticItem item in items)
                if (run.Wardrobe.Worn(item.Kind, run.BestStage) != item)
                    return false;
            return true;
        }

        private (int Version, int Best, ShopEntry Entry, int Index) shopDrawn = (-1, 0, ShopEntry.None, 0);

        private void RefreshShop(CleanupRun run)
        {
            if (!IsShopOpen)
                return;
            var drawn = (run.Wardrobe.Version, run.BestStage, shopEntry, shopIndex);
            if (drawn == shopDrawn)
                return;
            shopDrawn = drawn;
            CleanupWardrobe wardrobe = run.Wardrobe;
            int best = run.BestStage;
            // 입어 보기: 지금 입은 외형 위에 고른 상품만 바꿔 입힌다.
            shopPreview.Dress(wardrobe, best);
            CosmeticItem[] items = ShopItems();
            foreach (CosmeticItem item in items)
                shopPreview.Wear(item);

            for (int i = 0; i < shopSetRows.Count; i++)
            {
                bool owned = OwnsAll(run, CleanupCosmetics.Sets[i].Items);
                var row = shopSetRows[i];
                row.Outline.enabled = shopEntry == ShopEntry.Set && shopIndex == i;
                row.Back.color = owned ? new Color(0.2f, 0.42f, 0.4f) : Rail;
                row.Price.text = owned ? "보유" : "준비 중";
                row.Price.color = owned ? Mint : Muted;
            }
            for (int i = 0; i < shopCells.Count; i++)
            {
                CosmeticCell cell = shopCells[i];
                bool owned = wardrobe.Owns(cell.Item, best);
                PaintCell(cell, true, false, shopEntry == ShopEntry.Item && shopIndex == i, owned ? "보유" : "");
                if (owned)
                    cell.Back.color = new Color(0.2f, 0.42f, 0.4f);
            }
            for (int i = 0; i < shopBenefitRows.Count; i++)
                shopBenefitRows[i].Outline.enabled = shopEntry == ShopEntry.Benefit && shopIndex == i;

            switch (shopEntry)
            {
                case ShopEntry.None:
                    shopName.text = "입어 보기";
                    shopDetail.text = "상품을 누르면 로봇에 입혀 볼 수 있어요.";
                    shopBuy.gameObject.SetActive(false);
                    return;
                case ShopEntry.Benefit:
                    shopName.text = CleanupCosmetics.Benefits[shopIndex].Name;
                    shopDetail.text = CleanupCosmetics.Benefits[shopIndex].Detail;
                    SetBuy("준비 중", false);
                    return;
            }
            CosmeticSet set = shopEntry == ShopEntry.Set ? CleanupCosmetics.Sets[shopIndex] : null;
            CosmeticItem single = set == null ? items[0] : null;
            shopName.text = set != null ? $"{set.Name} 세트" : single.Name;
            shopDetail.text = set != null
                ? "색상 · 문양 · 무늬 · 오라 한 벌"
                : single.Set >= 0
                    ? $"{CleanupCosmetics.KindNames[(int)single.Kind]} · {CleanupCosmetics.Sets[single.Set].Name}"
                    : $"{CleanupCosmetics.KindNames[(int)single.Kind]} · 낱개 상품";
            if (OwnsAll(run, items))
                SetBuy(WearsAll(run, items) ? "착용 중" : "입기", !WearsAll(run, items));
            else if (CleanupCosmetics.DevPurchase)
                SetBuy("받기 (개발용)", true);
            else
                SetBuy("준비 중", false);
        }

        private void SetBuy(string text, bool enabled)
        {
            shopBuy.gameObject.SetActive(true);
            shopBuy.interactable = enabled;
            ((Image)shopBuy.targetGraphic).color = enabled ? Mint : Rail;
            shopBuyLabel.text = text;
            shopBuyLabel.color = enabled ? Ink : Muted;
        }
    }
}
