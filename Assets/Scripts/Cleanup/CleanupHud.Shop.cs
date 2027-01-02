using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 상점 창(12-14 재화 단계에서 4탭으로 개편). 위쪽은 입어 보기 미리보기·고른 상품·구매 버튼, 그 아래 탭(외형 | 조각 교환 | 편의 | 패키지)과
    /// 탭마다 스크롤 목록이 있다. 에너지 셀·외형 조각 잔액은 머리줄에 보여 준다. 상품과 가격 규칙은 CleanupShop에 있다.
    /// 현금 결제 상품은 Codex의 결제 작업이 연결하기 전까지 "준비 중"이고, 개발 빌드는 패키지 탭에서 무료로 충전한다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const int ShopColumns = 6;
        private const float ShopCellHeight = 70f;

        /// <summary>상점에서 구매 버튼을 눌렀다(외형을 이미 가졌으면 대신 CosmeticEquipped가 온다).</summary>
        public event System.Action<ShopOffer> ShopBought;

        private sealed class ShopRow
        {
            public ShopOffer Offer;
            public Image Back;
            public Outline Outline;
            public TextMeshProUGUI Price;
            public CosmeticCell Cell;
        }

        private GameObject shopOverlay;
        private CleanupRobotPreview shopPreview;
        private Image shopPicture;
        private TextMeshProUGUI shopName;
        private TextMeshProUGUI shopDetail;
        private TextMeshProUGUI shopWallet;
        private Button shopBuy;
        private TextMeshProUGUI shopBuyLabel;
        private ScrollRect shopScroll;
        private ShopTab shopTab;
        private ShopOffer shopSelected;
        private readonly RectTransform[] shopLists = new RectTransform[4];
        private readonly (Button Button, TextMeshProUGUI Label)[] shopTabs = new (Button, TextMeshProUGUI)[4];
        private readonly List<ShopRow> shopRows = new();
        private (int Wardrobe, int Wallet, int Best, ShopTab Tab, ShopOffer Selected, int BoostMinutes, int Presets) shopDrawn;

        /// <summary>지갑 줄. 셀·조각 아이콘과 숫자 두 칸(이름 글자는 뺀다, 12-15 지갑·재화 아이콘).</summary>
        internal static string WalletText(CleanupWallet wallet) =>
            $"{UiIcons.Cells(wallet.Cells)}<space=1.2em>{UiIcons.Fragments(wallet.Fragments)}";

        public bool IsShopOpen => shopOverlay && shopOverlay.activeSelf;

        private Button shopButton;

        private void BuildShopButton()
        {
            (Button button, _) = AddButton(safeAreaRoot, "Shop button", Rail, OpenShop);
            shopButton = button;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(54f, 54f);
            // 임무 버튼, 설정 버튼(-182, 높이 44) 바로 아래.
            rect.anchoredPosition = new Vector2(-14f, -232f);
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

            // 출격 부스터가 남아 있으면 상점 버튼 아래에 남은 시간(12-15 다듬기).
            RectTransform boost = AddPanel("Booster tag", rect, new Color(0.35f, 0.27f, 0.06f, 0.92f), UiArt.Button);
            boost.anchorMin = boost.anchorMax = new Vector2(0.5f, 0f);
            boost.pivot = new Vector2(0.5f, 1f);
            boost.sizeDelta = new Vector2(66f, 34f);
            boost.anchoredPosition = new Vector2(0f, -4f);
            boost.GetComponent<Image>().raycastTarget = false;
            boosterTime = AddLabel(boost, "", 12, Gold, TextAlignmentOptions.Center, 0.5f, -16f, 16f, bold: true);
            boosterTime.rectTransform.offsetMin = new Vector2(2f, -16f);
            boosterTime.rectTransform.offsetMax = new Vector2(-2f, 16f);
            boosterTag = boost.gameObject;
            boosterTag.SetActive(false);
        }

        private GameObject boosterTag;
        private TextMeshProUGUI boosterTime;
        private int boosterShown = -1;

        public bool BoosterTagShowing => boosterTag && boosterTag.activeSelf;

        /// <summary>부스터 남은 시간 표시. 초가 바뀔 때만 다시 쓴다.</summary>
        private void TickBooster()
        {
            if (!boosterTag || lastRun == null)
                return;
            int seconds = lastRun.Boosted ? Mathf.CeilToInt((float)lastRun.BoostSeconds) : 0;
            if (seconds == boosterShown)
                return;
            boosterShown = seconds;
            boosterTag.SetActive(seconds > 0);
            if (seconds > 0)
                boosterTime.text = seconds >= 3600
                    ? $"부스터\n{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
                    : $"부스터\n{seconds / 60}:{seconds % 60:00}";
        }

        private void BuildShopWindow()
        {
            RectTransform dim = Overlay("Shop overlay", 0.6f);
            shopOverlay = dim.gameObject;
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseShop);

            RectTransform window = AddFrame("Shop window", dim);
            StretchRow(window, 0.5f, -340f, 330f, 16f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "상점", 23, Color.white, TextAlignmentOptions.Left, 1f, -54f, -14f, bold: true).font = UiFonts.BoldOutline;
            shopWallet = AddLabel(window, "", 15, Gold, TextAlignmentOptions.Left, 1f, -50f, -20f, bold: true);
            shopWallet.rectTransform.offsetMin = new Vector2(84f, -50f);
            (Button close, _) = AddButton(window, "Close shop", Rail, CloseShop);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);

            // 위쪽: 입어 보기 미리보기와 고른 상품 정보, 구매 버튼.
            RectTransform frame = AddPanel("Shop preview frame", window, new Color(0.03f, 0.06f, 0.1f, 0.9f), UiArt.Button);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
            frame.anchoredPosition = new Vector2(18f, -62f);
            frame.sizeDelta = new Vector2(170f, 170f);
            frame.gameObject.AddComponent<RectMask2D>();
            shopPreview = new CleanupRobotPreview(frame, 104f);
            shopPreview.Root.anchorMin = shopPreview.Root.anchorMax = new Vector2(0.5f, 0.5f);
            shopPicture = AddShopPicture(frame, new Vector2(0.5f, 0.5f), Vector2.zero, 132f);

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
            shopBuyLabel.enableAutoSizing = true;
            shopBuyLabel.fontSizeMin = 12;
            shopBuyLabel.fontSizeMax = 18;

            // 탭 줄.
            for (int i = 0; i < shopTabs.Length; i++)
            {
                var tab = (ShopTab)i;
                (Button button, _) = AddButton(window, "Shop tab " + i, Rail, () => SelectShopTab(tab));
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(i / 4f, 1f);
                rect.anchorMax = new Vector2((i + 1) / 4f, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 14f : 3f, -280f);
                rect.offsetMax = new Vector2(i == 3 ? -14f : -3f, -242f);
                TextMeshProUGUI label = AddLabel(rect, CleanupShop.TabNames[i], 16, Muted, TextAlignmentOptions.Center, 0.5f, -14f, 14f, bold: true);
                label.rectTransform.offsetMin = new Vector2(0f, -14f);
                label.rectTransform.offsetMax = new Vector2(0f, 14f);
                shopTabs[i] = (button, label);
            }

            RectTransform viewport = MakeRect("Shop viewport", window);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 14f);
            viewport.offsetMax = new Vector2(0f, -288f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            shopScroll = viewport.gameObject.AddComponent<ScrollRect>();
            shopScroll.viewport = viewport;
            shopScroll.horizontal = false;
            shopScroll.movementType = ScrollRect.MovementType.Elastic;
            shopScroll.scrollSensitivity = 20f;
            for (int i = 0; i < shopLists.Length; i++)
                shopLists[i] = BuildShopList(viewport, (ShopTab)i);
            SelectShopTab(ShopTab.Cosmetics);
            shopOverlay.SetActive(false);
        }

        /// <summary>탭 하나의 목록. 세트·일반 상품은 줄로, 낱개 외형은 6칸 격자로 그린다(종류가 바뀌면 소제목).</summary>
        private RectTransform BuildShopList(RectTransform viewport, ShopTab tab)
        {
            RectTransform list = MakeRect("Shop list " + tab, viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;

            float y = -4f;
            RectTransform grid = null;
            int gridCount = 0;
            CosmeticSource? gridSource = null;
            foreach (ShopOffer offer in CleanupShop.Offers(tab))
            {
                if (offer.Kind == ShopOfferKind.DevCharge && !CleanupShop.DevChargeEnabled)
                    continue;
                ShopOffer captured = offer;
                bool single = offer.Set == null && offer.Items.Length == 1;
                if (!single)
                {
                    if (grid != null)
                    {
                        y -= Mathf.Ceil(gridCount / (float)ShopColumns) * ShopCellHeight + 6f;
                        grid = null;
                    }
                    shopRows.Add(ShopOfferRow(list, offer, y, () => SelectShopOffer(captured)));
                    y -= ShopRowHeight;
                    continue;
                }
                CosmeticItem item = offer.Items[0];
                if (grid == null || gridSource != item.Source)
                {
                    if (grid != null)
                        y -= Mathf.Ceil(gridCount / (float)ShopColumns) * ShopCellHeight + 6f;
                    y = ShopSection(list, item.Source == CosmeticSource.Fragment ? "조각 전용 외형" : "유료 외형", y);
                    grid = MakeRect("Shop items", list);
                    grid.anchorMin = new Vector2(0f, 1f);
                    grid.anchorMax = Vector2.one;
                    grid.pivot = new Vector2(0.5f, 1f);
                    grid.offsetMin = new Vector2(14f, 0f);
                    grid.offsetMax = new Vector2(-14f, 0f);
                    grid.anchoredPosition = new Vector2(0f, y);
                    gridCount = 0;
                    gridSource = item.Source;
                }
                CosmeticCell cell = AddCosmeticCell(grid, item, gridCount % ShopColumns, ShopColumns, gridCount / ShopColumns,
                    ShopCellHeight, () => SelectShopOffer(captured));
                shopRows.Add(new ShopRow { Offer = offer, Back = cell.Back, Outline = cell.Outline, Cell = cell });
                gridCount++;
                grid.sizeDelta = new Vector2(grid.sizeDelta.x, Mathf.Ceil(gridCount / (float)ShopColumns) * ShopCellHeight);
            }
            if (grid != null)
                y -= Mathf.Ceil(gridCount / (float)ShopColumns) * ShopCellHeight + 6f;
            string note = tab switch
            {
                ShopTab.Fragments => "외형 조각은 일일·주간 임무 상자에서 모아요.",
                ShopTab.Packages => "현금 결제는 출시 전에 열려요. 연구 칩·부품은 패키지로만 정해진 양을 팔아요.",
                _ => "가격은 출시 전에 정해요."
            };
            TextMeshProUGUI noteLabel = AddLabel(list, note, 13, Muted, TextAlignmentOptions.Center, 1f, y - 30f, y - 6f);
            noteLabel.textWrappingMode = TextWrappingModes.Normal;
            list.sizeDelta = new Vector2(0f, -y + 40f);
            return list;
        }

        private static float ShopSection(RectTransform list, string title, float y)
        {
            TextMeshProUGUI label = AddLabel(list, title, 17, Gold, TextAlignmentOptions.Left, 1f, y - 30f, y - 4f, bold: true);
            label.rectTransform.offsetMin = new Vector2(20f, y - 30f);
            return y - 34f;
        }

        /// <summary>세트(외형 그림 넷)나 일반 상품(이름·설명) 한 줄. 오른쪽에 가격.</summary>
        private ShopRow ShopOfferRow(RectTransform list, ShopOffer offer, float y, UnityAction onTap)
        {
            (Button button, Image back) = AddButton(list, offer.Name, Rail, onTap);
            var rect = (RectTransform)button.transform;
            StretchRow(rect, 1f, y - ShopRowHeight + 4f, y, 14f);
            Outline outline = back.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.enabled = false;
            if (offer.Set != null)
            {
                TextMeshProUGUI name = AddLabel(rect, offer.Set.Name, 17, Color.white, TextAlignmentOptions.Left, 0.5f, -12f, 12f, bold: true);
                name.rectTransform.offsetMin = new Vector2(14f, -12f);
                for (int i = 0; i < offer.Set.Items.Length; i++)
                {
                    RectTransform slot = MakeRect("Set icon", rect);
                    slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
                    slot.sizeDelta = new Vector2(44f, 44f);
                    slot.anchoredPosition = new Vector2(150f + i * 48f, 0f);
                    slot.gameObject.AddComponent<RectMask2D>();
                    BuildCosmeticIcon(slot, offer.Set.Items[i], 44f);
                }
            }
            else
            {
                // 상품 그림이 있으면 왼쪽에 놓고 글자를 그만큼 민다. 그림이 없으면 글자만 있는 줄 그대로다.
                Sprite picture = ShopArt.Picture(offer.Picture);
                float left = 14f;
                if (picture)
                {
                    ShowShopPicture(AddShopPicture(rect, new Vector2(0f, 0.5f), new Vector2(38f, 0f), 54f), picture);
                    left = 74f;
                }
                TextMeshProUGUI name = AddLabel(rect, offer.Name, 17, Color.white, TextAlignmentOptions.Left, 1f, -32f, -8f, bold: true);
                name.rectTransform.offsetMin = new Vector2(left, -32f);
                TextMeshProUGUI detail = AddLabel(rect, offer.Detail, 12, Muted, TextAlignmentOptions.Left, 1f, -56f, -34f);
                detail.rectTransform.offsetMin = new Vector2(left, -56f);
                detail.rectTransform.offsetMax = new Vector2(-110f, -34f);
                detail.overflowMode = TextOverflowModes.Ellipsis;
            }
            TextMeshProUGUI price = AddLabel(rect, "", 15, Muted, TextAlignmentOptions.Right, 0.5f, -12f, 12f, bold: true);
            price.rectTransform.offsetMax = new Vector2(-14f, 12f);
            return new ShopRow { Offer = offer, Back = back, Outline = outline, Price = price };
        }

        private static Image AddShopPicture(RectTransform parent, Vector2 anchor, Vector2 position, float size)
        {
            RectTransform rect = MakeRect("Shop picture", parent);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;
            Image image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private static void ShowShopPicture(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.enabled = sprite;
        }

        public void OpenShop()
        {
            if (!shopOverlay || lastRun == null)
                return;
            if (IsHintOpen)
                HideHint();
            shopSelected = null;
            shopDrawn = default;
            shopOverlay.SetActive(true);
            SelectShopTab(shopTab);
        }

        /// <summary>상점을 열고 그 탭을 보여 준다(외형 탭의 상점 버튼, 임무 보상 안내 등).</summary>
        public void OpenShop(ShopTab tab)
        {
            shopTab = tab;
            OpenShop();
        }

        public void CloseShop()
        {
            if (shopOverlay)
                shopOverlay.SetActive(false);
        }

        public void SelectShopTab(ShopTab tab)
        {
            shopTab = tab;
            shopSelected = null;
            for (int i = 0; i < shopLists.Length; i++)
                if (shopLists[i])
                    shopLists[i].gameObject.SetActive(i == (int)tab);
            shopScroll.content = shopLists[(int)tab];
            shopScroll.verticalNormalizedPosition = 1f;
            for (int i = 0; i < shopTabs.Length; i++)
            {
                if (shopTabs[i].Button == null)
                    continue;
                bool selected = i == (int)tab;
                ((Image)shopTabs[i].Button.targetGraphic).color = selected ? Lilac : Rail;
                shopTabs[i].Label.color = selected ? Ink : Muted;
            }
            if (lastRun != null)
                RefreshShop(lastRun);
        }

        public void SelectShopOffer(ShopOffer offer)
        {
            shopSelected = offer;
            if (lastRun != null)
                RefreshShop(lastRun);
        }

        /// <summary>검증용. 외형 탭의 n번째 세트를 고른다.</summary>
        public void SelectShopSet(int index)
        {
            SelectShopTab(ShopTab.Cosmetics);
            int seen = 0;
            foreach (ShopOffer offer in CleanupShop.Offers(ShopTab.Cosmetics))
                if (offer.Set != null && seen++ == index)
                {
                    SelectShopOffer(offer);
                    return;
                }
        }

        /// <summary>검증용. 지금 탭(없으면 외형 탭)에서 이 외형 낱개 상품을 고른다.</summary>
        public void SelectShopItem(CosmeticItem item)
        {
            foreach (ShopTab tab in new[] { shopTab, ShopTab.Cosmetics, ShopTab.Fragments })
                foreach (ShopOffer offer in CleanupShop.Offers(tab))
                    if (offer.Set == null && offer.Items.Length == 1 && offer.Items[0] == item)
                    {
                        if (tab != shopTab)
                            SelectShopTab(tab);
                        SelectShopOffer(offer);
                        return;
                    }
        }

        public string ShopBuyText => shopBuyLabel ? shopBuyLabel.text : null;
        public bool ShopBuyEnabled => shopBuy && shopBuy.interactable;

        private void BuyShopSelection()
        {
            if (lastRun == null || shopSelected == null)
                return;
            if (CleanupShop.OwnsAll(shopSelected, lastRun))
            {
                foreach (CosmeticItem item in shopSelected.Items)
                    CosmeticEquipped?.Invoke(item);
            }
            else if (CleanupShop.CanBuy(shopSelected, lastRun))
            {
                ShopBought?.Invoke(shopSelected);
            }
            shopDrawn = default;
            RefreshShop(lastRun);
        }

        private static bool WearsAll(CleanupRun run, CosmeticItem[] items)
        {
            foreach (CosmeticItem item in items)
                if (run.Wardrobe.Worn(item.Kind, run.BestStage) != item)
                    return false;
            return true;
        }

        private void RefreshShop(CleanupRun run)
        {
            if (!IsShopOpen)
                return;
            var drawn = (run.Wardrobe.Version, run.Wallet.Version, run.BestStage, shopTab, shopSelected, (int)(run.BoostSeconds / 60d), run.Presets.Version);
            if (drawn == shopDrawn)
                return;
            shopDrawn = drawn;
            CleanupWardrobe wardrobe = run.Wardrobe;
            int best = run.BestStage;
            shopWallet.text = WalletText(run.Wallet);
            // 입어 보기: 지금 입은 외형 위에 고른 외형만 바꿔 입힌다.
            shopPreview.Dress(wardrobe, best);
            if (shopSelected != null)
                foreach (CosmeticItem item in shopSelected.Items)
                    shopPreview.Wear(item);
            // 외형이 아닌 상품을 고르면 로봇 대신 상품 그림을 크게 보여 준다.
            Sprite picture = shopSelected != null ? ShopArt.Picture(shopSelected.Picture) : null;
            ShowShopPicture(shopPicture, picture);
            shopPreview.Root.gameObject.SetActive(!picture);

            foreach (ShopRow row in shopRows)
            {
                if (row.Offer.Tab != shopTab)
                    continue;
                bool owned = CleanupShop.OwnsAll(row.Offer, run);
                bool selected = row.Offer == shopSelected;
                if (row.Cell != null)
                {
                    string state = owned ? "보유" : CleanupShop.PriceText(row.Offer, run);
                    PaintCell(row.Cell, true, false, selected, state);
                    if (owned)
                        row.Cell.Back.color = new Color(0.2f, 0.42f, 0.4f);
                    continue;
                }
                row.Outline.enabled = selected;
                row.Back.color = owned ? new Color(0.2f, 0.42f, 0.4f) : Rail;
                row.Price.text = CleanupShop.PriceText(row.Offer, run);
                row.Price.color = owned ? Mint : CleanupShop.CanBuy(row.Offer, run) ? Gold : Muted;
            }

            if (shopSelected == null)
            {
                shopName.text = shopTab switch
                {
                    ShopTab.Cosmetics or ShopTab.Fragments => "입어 보기",
                    _ => CleanupShop.TabNames[(int)shopTab]
                };
                shopDetail.text = shopTab switch
                {
                    ShopTab.Cosmetics or ShopTab.Fragments => "상품을 누르면 로봇에 입혀 볼 수 있어요.",
                    ShopTab.Convenience => "에너지 셀로 시간을 아끼는 상품이에요.",
                    _ => "에너지 셀 충전과 패스 상품이에요."
                };
                shopBuy.gameObject.SetActive(false);
                return;
            }

            ShopOffer offer = shopSelected;
            shopName.text = offer.Name;
            shopDetail.text = offer.Kind switch
            {
                ShopOfferKind.Booster when run.Boosted => $"{offer.Detail}\n<color=#6EFFD9>남은 시간 {CleanupResearch.Duration(run.BoostSeconds)}</color>",
                ShopOfferKind.WeaponPresetSlot => $"{offer.Detail}\n<color=#6EFFD9>지금 {run.Presets.WeaponSlots}칸</color>",
                ShopOfferKind.CosmeticPresetSlot => $"{offer.Detail}\n<color=#6EFFD9>지금 {run.Presets.CosmeticSlots}칸</color>",
                ShopOfferKind.InstantScrap => $"{offer.Detail}\n<color=#6EFFD9>지금 받으면 +{CleanupNumber.Format(run.ScrapForMinutes(CleanupPrices.InstantScrapMinutes))}</color>",
                _ => offer.Detail
            };
            if (CleanupShop.OwnsAll(offer, run))
            {
                bool wearing = WearsAll(run, offer.Items);
                SetBuy(wearing ? "착용 중" : "입기", !wearing);
                return;
            }
            bool can = CleanupShop.CanBuy(offer, run);
            switch (offer.Kind)
            {
                case ShopOfferKind.CosmeticCells:
                    SetBuy(can ? $"구매 · {UiIcons.Cells(CleanupShop.CellPrice(offer))}" : "에너지 셀이 모자라요", can);
                    break;
                case ShopOfferKind.CosmeticFragments:
                    SetBuy(can ? $"교환 · {UiIcons.Fragments(CleanupShop.FragmentPrice(offer, run))}" : "외형 조각이 모자라요", can);
                    break;
                case ShopOfferKind.InstantScrap:
                    SetBuy(can ? $"고철 구매 · {UiIcons.Cells(CleanupShop.CellPrice(offer))}" : "에너지 셀이 모자라요", can);
                    break;
                case ShopOfferKind.Booster:
                    SetBuy(can ? $"활성화 · {UiIcons.Cells(CleanupShop.CellPrice(offer))}"
                        : run.Wallet.Cells < CleanupShop.CellPrice(offer) ? "에너지 셀이 모자라요"
                        : $"최대 {CleanupResearch.Duration(CleanupPrices.BoosterMaxSeconds)}까지", can);
                    break;
                case ShopOfferKind.WeaponPresetSlot:
                case ShopOfferKind.CosmeticPresetSlot:
                    SetBuy(CleanupShop.SlotsMaxed(offer, run) ? $"최대 {CleanupPresets.MaxSlots}칸"
                        : can ? $"1칸 추가 · {UiIcons.Cells(CleanupShop.CellPrice(offer))}" : "에너지 셀이 모자라요", can);
                    break;
                case ShopOfferKind.DevCharge:
                    SetBuy("받기 (개발용)", can);
                    break;
                default:
                    SetBuy("준비 중", false);
                    break;
            }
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
