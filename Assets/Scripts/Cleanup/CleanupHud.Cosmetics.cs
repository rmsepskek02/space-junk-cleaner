using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 외형 탭과 상점 창(12-14). 외형 탭은 큰 미리보기, 종류(색상·문양·무늬·오라) 버튼, 칸 목록으로 가진 외형을 고른다.
    /// 상점 창은 CleanupHud.Shop.cs에 있다(12-14 재화 단계에서 4탭으로 나눔).
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const int WardrobeColumns = 5;
        private const float WardrobeCell = 62f;
        private const float ShopRowHeight = 66f;
        private static readonly Color LockedTile = new(0.08f, 0.13f, 0.19f);

        /// <summary>외형 탭에서 가진 외형을 골랐다.</summary>
        public event System.Action<CosmeticItem> CosmeticEquipped;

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
        private TextMeshProUGUI wardrobeWallet;
        private int wardrobeWalletDrawn = -1;
        private ScrollRect wardrobeScroll;
        private readonly RectTransform[] wardrobeGrids = new RectTransform[CleanupCosmetics.KindCount];
        private readonly (Button Button, TextMeshProUGUI Label)[] wardrobeKinds = new (Button, TextMeshProUGUI)[CleanupCosmetics.KindCount];
        private readonly List<CosmeticCell> wardrobeCells = new();
        private float wardrobeAge;
        private (int Version, int Best, CosmeticKind Kind, CosmeticItem Selected) wardrobeDrawn = (-1, 0, 0, null);

        public bool WardrobeTabMarked => wardrobeNew;

        /// <summary>테스트용: 외형 탭 미리보기가 잠긴 외형을 입혀 보이는 중인가.</summary>
        public bool WardrobePreviewing { get; private set; }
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

        /// <summary>고른 칸을 비운다. 프리셋을 입으면 이름·상태 글이 실제 착용 외형을 따른다(AND-T34).</summary>
        public void ClearWardrobeSelection() => wardrobeSelected = null;

        /// <summary>다른 진행을 불러왔다(초기화·계정 전환). 변경 번호가 우연히 같아도 다음 갱신에서 외형 탭을 다시 그린다.</summary>
        public void ForgetWardrobeDrawn()
        {
            wardrobeSelected = null;
            wardrobeDrawn = (-1, 0, 0, null);
            cosmeticPresetsDrawn = (-1, 0, 0, false, 0);
            wardrobeWalletDrawn = -1;
        }

        private void OpenedWardrobe()
        {
            wardrobeNew = false;
            wardrobeDrawn = (-1, 0, 0, null);
            cosmeticPresetsDrawn = (-1, 0, 0, false, 0);
            wardrobeWalletDrawn = -1;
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
            // 틀 위쪽에 외형 프리셋 줄(12-15).
            BuildCosmeticPresetRow(frame);

            wardrobeName = AddLabel(content, "", 17, Color.white, TextAlignmentOptions.Center, 1f, -178f, -156f, bold: true);
            LeftColumn(wardrobeName.rectTransform);
            wardrobeHow = AddLabel(content, "", 14, Muted, TextAlignmentOptions.Top, 1f, -228f, -180f);
            wardrobeHow.textWrappingMode = TextWrappingModes.Normal;
            LeftColumn(wardrobeHow.rectTransform);

            // 재화는 상점·외형 탭에서만 보여 준다(12-14 재화 단계 합의).
            wardrobeWallet = AddLabel(content, "", 13, Gold, TextAlignmentOptions.Center, 0f, 52f, 72f, bold: true);
            LeftColumn(wardrobeWallet.rectTransform);
            wardrobeWallet.enableAutoSizing = true;
            wardrobeWallet.fontSizeMin = 10;
            wardrobeWallet.fontSizeMax = 13;
            // 고른 외형이 조각 전용이면 조각 교환 탭을 연다.
            (Button shop, _) = AddButton(content, "Wardrobe shop", Violet,
                () => OpenShop(wardrobeSelected?.Source == CosmeticSource.Fragment ? ShopTab.Fragments : ShopTab.Cosmetics));
            var shopRect = (RectTransform)shop.transform;
            shopRect.anchorMin = shopRect.anchorMax = shopRect.pivot = new Vector2(0f, 0f);
            shopRect.anchoredPosition = new Vector2(16f, 4f);
            shopRect.sizeDelta = new Vector2(90f, 46f);
            // 업적으로 연 칭호를 고른다(12-15 5단계).
            (Button title, _) = AddButton(content, "Wardrobe title", Gold, OpenTitles);
            var titleRect = (RectTransform)title.transform;
            titleRect.anchorMin = titleRect.anchorMax = titleRect.pivot = new Vector2(0f, 0f);
            titleRect.anchoredPosition = new Vector2(110f, 4f);
            titleRect.sizeDelta = new Vector2(62f, 46f);
            AddLabel(titleRect, "칭호", 17, Ink, TextAlignmentOptions.Center, 0.5f, -23f, 23f, bold: true);
            RectTransform shopIcon = AddIcon(shopRect, UiArt.IconShop, new Vector2(0f, 0.5f), new Vector2(14f, 0f));
            if (shopIcon)
                shopIcon.sizeDelta = new Vector2(24f, 24f);
            TextMeshProUGUI shopLabel = AddLabel(shopRect, "상점", 19, Ink, TextAlignmentOptions.Center, 0.5f, -23f, 23f, bold: true);
            shopLabel.rectTransform.offsetMin = new Vector2(shopIcon ? 30f : 0f, -23f);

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

        /// <summary>
        /// 칸을 눌렀다. 가진 외형이면 바로 입는다.
        /// 잠긴 외형이면 미리보기 로봇에만 입혀 보이고 얻는 방법을 보여 준다. 실제 착용·저장은 바뀌지 않는다(12-15).
        /// </summary>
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
            if (wardrobeWalletDrawn != run.Wallet.Version)
            {
                wardrobeWalletDrawn = run.Wallet.Version;
                wardrobeWallet.text = WalletText(run.Wallet);
            }
            RefreshCosmeticPresets(run);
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
            // 잠긴 외형은 미리보기에만 입혀 본다(실제 로봇과 저장은 그대로).
            WardrobePreviewing = !owned;
            if (!owned)
                wardrobePreview.Wear(shown);
            wardrobeName.text = shown.Name;
            wardrobeHow.text = owned ? (shown == worn ? "착용 중" : "보유") : $"<color=#FFD66B>잠김 · 미리보기</color>\n{CleanupCosmetics.HowToGet(shown)}";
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
    }
}
