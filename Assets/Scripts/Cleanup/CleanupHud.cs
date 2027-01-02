using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 청소 화면 HUD(F9). 상단에 챕터·스테이지, 고철, 청소 진행, 하단에 강화·무기·연구 탭 패널을 둔다.
    /// 같은 탭을 다시 누르면 패널이 접힌다. 상단 둘째 줄의 보라색 귀환 버튼은 확인 창을 거쳐 귀환한다(F2).
    /// 화면에 보이는 글자는 메이플스토리 TextMeshPro 폰트를 쓴다(AGENTS.md 5번).
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private enum Tab { Upgrade, Weapon, Research, Wardrobe }

        private static readonly Color Panel = new(0.058f, 0.103f, 0.16f, 0.96f);
        private static readonly Color Rail = new(0.14f, 0.23f, 0.31f);
        private static readonly Color Mint = new(0.43f, 1f, 0.85f);
        private static readonly Color Lilac = new(0.75f, 0.66f, 1f);
        private static readonly Color Amber = new(1f, 0.74f, 0.38f);
        private static readonly Color Muted = new(0.66f, 0.78f, 0.87f);
        private static readonly Color Ink = new(0.035f, 0.12f, 0.14f);
        private static readonly Color Gold = new(1f, 0.84f, 0.42f);
        private static readonly Color Short = new(1f, 0.55f, 0.6f);
        private static readonly Color EquippedTile = new(0.27f, 0.24f, 0.42f);
        private static readonly Color PartsColor = new(1f, 0.72f, 0.36f);
        private static readonly Color CellsColor = new(0.55f, 0.88f, 1f);
        // 레벨 글자 색. 특성 단계(기본, Lv.3, Lv.6, Lv.9)마다 바뀌고 Lv.12부터 금색.
        private static readonly Color[] GradeColors =
        {
            new(0.78f, 0.84f, 0.9f), new(0.43f, 1f, 0.85f), new(0.4f, 0.78f, 1f), new(0.75f, 0.6f, 1f), new(1f, 0.84f, 0.42f)
        };
        private static readonly Color Violet = new(0.66f, 0.55f, 1f);
        private static readonly Color VioletRow = new(0.66f, 0.55f, 1f, 0.13f);
        private const float ChipGainDuration = 1.6f;
        private const float IconSize = 34f;
        private const float ExpandedHeight = 372f;
        private const float ResearchRowHeight = 53f;
        private const float CollapsedHeight = 68f;
        private const float StripDuration = 1.3f;
        // 띠 높이(안전 영역 높이 비율)와 크기. 무기 공개 카드가 떠 있으면 카드 제목 위로 올린다(12-20 AND-T24).
        internal const float StripAnchorY = 0.7f;
        internal const float StripRaisedAnchorY = 0.765f;
        internal const float StripLoweredAnchorY = 0.545f;
        internal const float StripHalfHeight = 34f;
        // 오른쪽 버튼 줄과 띠 사이에 두는 틈.
        internal const float StripRailGap = 6f;
        private const float StripMoveSpeed = 0.5f;
        // 보스 체력 바 아래 끝(화면 위에서 잰 거리). 올린 띠가 이보다 아래에 있어야 한다.
        internal const float BossBarBottom = 170f;
        private static readonly int[] BuyCounts = { 1, 10, 0 };
        private static readonly string[] BuyLabels = { "×1", "×10", "최대" };

        private readonly RectTransform safeAreaRoot;
        private readonly TextMeshProUGUI stage;
        private readonly TextMeshProUGUI scrap;
        private readonly TextMeshProUGUI progress;
        private readonly RectTransform progressFill;
        private readonly RectTransform scrapIcon;
        private readonly RectTransform panel;
        private readonly RectTransform topFrame;
        private readonly (Tab Tab, Button Button, TextMeshProUGUI Label)[] tabs;
        private readonly GameObject[] tabContents = new GameObject[4];
        private readonly (Button Button, TextMeshProUGUI Label)[] buyModes = new (Button, TextMeshProUGUI)[3];
        private readonly (UpgradeKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price)[] upgrades;
        private readonly (Button Button, TextMeshProUGUI Label, Image Icon)[] weaponSlots = new (Button, TextMeshProUGUI, Image)[CleanupCombat.SlotCount];
        // 보유 복제본 격자(아이템 창). 복제본 하나에 한 칸, 무기 순서·높은 레벨 순서. 칸은 만들어 둔 것을 다시 쓴다.
        private readonly System.Collections.Generic.List<(Button Button, TextMeshProUGUI Label, Image Icon)> copyTiles = new();
        private readonly System.Collections.Generic.List<(CleanupWeapon Weapon, int Level)> copyTileInfo = new();
        private RectTransform copyList;
        private ScrollRect copyScroll;
        private TextMeshProUGUI ownedLabel;
        private CleanupWeapon detailWeapon;
        private readonly TextMeshProUGUI weaponHint;
        private readonly (Button Button, TextMeshProUGUI Label, Image Icon) drawButton;
        private readonly (Button Button, TextMeshProUGUI Label, Image Icon) autoButton;
        // 무기 부품과 합성(F7).
        private readonly (Button Button, TextMeshProUGUI Label, Image Icon) mergeToggle;
        private readonly (Button Button, TextMeshProUGUI Label, Image Icon) mergeButton;
        private readonly System.Collections.Generic.Dictionary<Button, TextMeshProUGUI> gradeBadges = new();
        private readonly TextMeshProUGUI parts;
        // 효과음·배경음악 켜기/끄기(상단 둘째 줄, 귀환 버튼 왼쪽).
        private readonly Image soundIcon;
        private readonly Image musicIcon;
        private readonly RectTransform partsIcon;
        // 에너지 셀. 부품 왼쪽에 아이콘과 줄인 숫자로 둔다(12-15 지갑·재화 아이콘).
        private readonly TextMeshProUGUI cells;
        private readonly RectTransform cellsIcon;
        private int cellsDrawn = -1;
        private int awayDraws;
        private int awayMerges;
        private readonly UnityAction<int, CleanupWeapon> equip;
        private int selectedSlot;
        private CleanupWeapon selectedWeapon;
        private readonly CanvasGroup strip;
        private readonly TextMeshProUGUI stripLabel;
        private readonly GameObject returnOverlay;
        private readonly TextMeshProUGUI returnStage;
        private readonly TextMeshProUGUI returnDebris;
        private readonly TextMeshProUGUI returnScrap;
        private readonly TextMeshProUGUI returnUpgrades;
        private readonly TextMeshProUGUI returnBoss;
        private readonly Image progressFillImage;
        private int awayKills;
        private string awayLastBoss;
        private bool returnGlow;
        // 첫 회차 강화 안내(F2). 강조할 업그레이드 줄 번호, 없으면 -1.
        private int guideRow = -1;
        // 고른 수량으로는 살 수 없지만 ×1로는 살 수 있을 때 "×1" 수량 버튼을 빛낸다(AND-001).
        private bool guideSingle;
        private float guideAge;
        private bool guideShown;
        private float glowAge;
        private readonly TextMeshProUGUI returnWeapons;
        private double awayUpgradeScrap;
        private int awayWeapons;
        private readonly Button returnButton;
        private readonly TextMeshProUGUI returnLabel;
        private readonly GameObject confirmOverlay;
        private readonly GameObject settlingOverlay;
        private readonly TextMeshProUGUI confirmChips;
        private readonly TextMeshProUGUI confirmBest;
        private readonly CanvasGroup chipGain;
        private readonly TextMeshProUGUI chipGainLabel;
        private readonly TextMeshProUGUI chipGainTotal;
        private readonly TextMeshProUGUI researchChips;
        private readonly TextMeshProUGUI researchRecord;
        private readonly (ResearchKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price)[] research;
        private int chipGainAmount;
        private int chipGainBalance;
        private float chipGainTime = -1f;
        private int awayDebris;
        private double awayScrap;
        /// <summary>합친 정산 중 한 번이라도 상한에 걸렸는가와 그때의 상한(분). 뒤 정산이 표기를 지우지 않게 한다(AND-T16).</summary>
        private bool awayCapped;
        private int awayCapMinutes;
        private int awayChips;
        // 복귀 요약의 부품 수. 처음 깬 스테이지 부품(적립 칩과 같은 수)과 보급 상자 부품을 더한다.
        private int awayParts;
        private string awayFrom;
        private Tab activeTab = Tab.Upgrade;
        private bool collapsed;
        private ScrollRect researchScroll;
        // 새 무기·레벨 상승 카드가 무기 탭에 닿았을 때의 반짝임과 "!" 표시.
        private bool weaponNew;
        private float tabFlash = -1f;
        private float tilePulse = -1f;
        private CleanupWeapon pulseWeapon;
        private const float TabFlashTime = 0.7f;
        private const float TilePulseTime = 0.6f;
        private int buyMode;
        private float stripTime;
        private float stripAnchorY = StripAnchorY;
        private CleanupRun lastRun;
        private bool lastStalled;
        private Rect safeArea;
        private Vector2Int screenSize;

        public CleanupHud(Transform parent, UnityAction<UpgradeKind> onBuy, UnityAction<int, CleanupWeapon> onEquip,
            UnityAction onDraw, UnityAction onToggleAuto, UnityAction onToggleAutoMerge, UnityAction onMerge,
            UnityAction<ResearchKind> onResearch,
            UnityAction onReturnPressed, UnityAction onReturnConfirmed, UnityAction<bool, int> onClaimMission)
        {
            equip = onEquip;
            var canvasObject = new GameObject("Cleanup HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            hudCanvas = canvasObject.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            // 기준 화면(540×960)이 어떤 화면비에서도 다 들어오게 한다(반응형: 긴 화면은 세로, 넓은 화면은 가로에 여유).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            if (!EventSystem.current)
            {
                var input = new GameObject("Cleanup UI input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                input.transform.SetParent(parent, false);
            }
            // 끌기로 보는 거리(픽셀)를 화면 밀도에 맞춘다. 약 1.5mm. 고밀도 화면에서 탭이 살짝 밀려도 탭으로 받는다.
            if (EventSystem.current)
                EventSystem.current.pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi * 0.06f));

            safeAreaRoot = MakeRect("Safe area", canvasObject.transform);

            // 상단 HUD. 챕터·스테이지, 고철, 청소 진행 문구와 진행 바.
            RectTransform top = AddFrame("Stage HUD", safeAreaRoot);
            topFrame = top;
            StretchRow(top, 1f, -112f, -12f, 14f);
            stage = AddLabel(top, "", 26, Color.white, TextAlignmentOptions.Left, 1f, -44f, -12f, bold: true);
            scrap = AddLabel(top, "", 25, Mint, TextAlignmentOptions.Right, 1f, -44f, -12f, bold: true);
            scrapIcon = AddIcon(top, UiArt.IconScrap, new Vector2(1f, 1f), new Vector2(-16f, -28f));
            // 무기 부품. 고철 왼쪽에 작게 둔다.
            parts = AddLabel(top, "", 20, PartsColor, TextAlignmentOptions.Right, 1f, -44f, -12f, bold: true);
            partsIcon = AddIcon(top, UiArt.IconParts, new Vector2(1f, 1f), new Vector2(-120f, -28f));
            if (partsIcon)
                partsIcon.sizeDelta = new Vector2(26f, 26f);
            cells = AddLabel(top, "", 20, CellsColor, TextAlignmentOptions.Right, 1f, -44f, -12f, bold: true);
            cells.rectTransform.name = "Cells HUD";
            cellsIcon = AddIcon(top, UiArt.IconCell, new Vector2(1f, 1f), new Vector2(-200f, -28f));
            if (cellsIcon)
                cellsIcon.sizeDelta = new Vector2(26f, 26f);
            // 스테이지 글자는 오른쪽 재화와 겹치지 않게 Refresh에서 오른쪽 끝을 맞추고, 길면 글자를 줄인다(AND-T14).
            stage.enableAutoSizing = true;
            stage.fontSizeMin = 14;
            stage.fontSizeMax = 26;
            progress = AddLabel(top, "", 17, Color.white, TextAlignmentOptions.Left, 1f, -72f, -48f);
            RectTransform progressRail = AddPanel("Progress rail", top, UiArt.BarRail ? Color.white : Rail, UiArt.BarRail);
            StretchRow(progressRail, 1f, -93f, -81f, 16f);
            progressFill = AddPanel("Progress fill", progressRail, Mint, UiArt.BarFill);
            progressFillImage = progressFill.GetComponent<Image>();
            progressFill.anchorMin = Vector2.zero;
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;

            // 기지 귀환 버튼. 적립 칩이 기준 미만이면 어둡게 "N/3", 이상이면 보라색 "+N".
            (returnButton, _) = AddButton(top, "Return", Rail, onReturnPressed);
            var returnRect = (RectTransform)returnButton.transform;
            returnRect.anchorMin = returnRect.anchorMax = returnRect.pivot = new Vector2(1f, 1f);
            returnRect.sizeDelta = new Vector2(150f, 30f);
            returnRect.anchoredPosition = new Vector2(-14f, -46f);
            RectTransform returnIcon = AddIcon(returnRect, UiArt.IconChip, new Vector2(0f, 0.5f), new Vector2(8f, 0f));
            if (returnIcon)
                returnIcon.sizeDelta = new Vector2(22f, 22f);
            returnLabel = AddLabel(returnRect, "", 15, Muted, TextAlignmentOptions.Center, 0.5f, -15f, 15f, bold: true);
            returnLabel.rectTransform.offsetMin = new Vector2(returnIcon ? 30f : 8f, -15f);
            returnLabel.rectTransform.offsetMax = new Vector2(-6f, 15f);

            musicIcon = AddAudioToggle(top, "Music toggle", UiArt.IconMusic, -170f, () => CleanupAudio.Instance?.ToggleMusic());
            soundIcon = AddAudioToggle(top, "Sound toggle", UiArt.IconSound, -206f, () => CleanupAudio.Instance?.ToggleSfx());

            BuildMissionButton(onClaimMission);
            // 창(귀환 확인, 복귀 요약 등)보다 먼저 만들어 창이 열리면 가려지게 한다.
            BuildSettingsButton();
            BuildShopButton();
            BuildChallengeButton();
            BuildBossBar();

            // 스테이지 완료 띠. 잠깐 떴다 사라진다.
            RectTransform stripRect = AddFrame("Stage clear strip", safeAreaRoot);
            stripRect.anchorMin = new Vector2(0f, StripAnchorY);
            stripRect.anchorMax = new Vector2(1f, StripAnchorY);
            stripRect.offsetMin = new Vector2(24f, -StripHalfHeight);
            stripRect.offsetMax = new Vector2(-24f, StripHalfHeight);
            strip = stripRect.gameObject.AddComponent<CanvasGroup>();
            strip.blocksRaycasts = false;
            stripLabel = AddLabel(stripRect, "", 26, Gold, TextAlignmentOptions.Center, 0.5f, -26f, 26f, bold: true);
            stripLabel.font = UiFonts.BoldOutline;
            stripLabel.textWrappingMode = TextWrappingModes.Normal;
            stripLabel.enableAutoSizing = true;
            stripLabel.fontSizeMin = 16f;
            stripLabel.fontSizeMax = 26f;
            stripLabel.overflowMode = TextOverflowModes.Ellipsis;
            strip.alpha = 0f;
            BuildBossExplain();
            BuildVisitorCard();

            // 하단 탭 패널.
            panel = AddFrame("Tab panel", safeAreaRoot);
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(1f, 0f);
            panel.offsetMin = new Vector2(14f, 12f);
            panel.offsetMax = new Vector2(-14f, 12f + ExpandedHeight);
            Image panelImage = panel.GetComponent<Image>();
            panelImage.raycastTarget = true;

            tabs = new[]
            {
                AddTab(panel, Tab.Upgrade, "강화", 0),
                AddTab(panel, Tab.Weapon, "무기", 1),
                AddTab(panel, Tab.Research, "연구", 2),
                AddTab(panel, Tab.Wardrobe, "외형", 3)
            };

            tabContents[(int)Tab.Upgrade] = BuildUpgradeTab(onBuy, out upgrades);
            tabContents[(int)Tab.Weapon] = BuildWeaponTab(onDraw, onToggleAuto, onToggleAutoMerge, onMerge,
                out weaponHint, out drawButton, out autoButton, out mergeToggle, out mergeButton);
            tabContents[(int)Tab.Research] = BuildResearchTab(onResearch, out researchChips, out researchRecord, out research);
            tabContents[(int)Tab.Wardrobe] = BuildWardrobeTab();

            // 오프라인 복귀 요약.
            // 뒤에서 청소가 계속되는 것이 보이도록 어둡게 덮는 정도를 낮춘다.
            RectTransform overlay = AddPanel("Offline summary overlay", safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, 0.5f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().raycastTarget = true;
            returnOverlay = overlay.gameObject;

            RectTransform summary = AddFrame("Offline summary", overlay);
            StretchRow(summary, 0.5f, -168f, 168f, 28f);
            AddLabel(summary, "자리를 비운 동안", 23, Color.white, TextAlignmentOptions.Center, 1f, -56f, -15f, bold: true);
            returnStage = AddLabel(summary, "", 19, Color.white, TextAlignmentOptions.Center, 1f, -92f, -62f);
            returnDebris = AddLabel(summary, "", 19, Muted, TextAlignmentOptions.Center, 1f, -122f, -94f);
            returnScrap = AddLabel(summary, "", 24, Mint, TextAlignmentOptions.Center, 1f, -160f, -124f, bold: true);
            returnUpgrades = AddLabel(summary, "", 16, Muted, TextAlignmentOptions.Center, 1f, -188f, -164f);
            returnWeapons = AddLabel(summary, "", 15, Lilac, TextAlignmentOptions.Center, 1f, -212f, -190f);
            returnBoss = AddLabel(summary, "", 17, Gold, TextAlignmentOptions.Center, 1f, -240f, -214f, bold: true);
            returnBoss.rectTransform.name = "Offline boss summary";
            returnBoss.enableAutoSizing = true;
            returnBoss.fontSizeMin = 13f;
            returnBoss.fontSizeMax = 17f;
            (returnContinue, _) = AddButton(summary, "Continue", Mint, () =>
            {
                string lastBoss = awayLastBoss;
                ClearReturnSummary();
                SummaryClosed?.Invoke(lastBoss);
            });
            StretchRow((RectTransform)returnContinue.transform, 0f, 15f, 65f, 20f);
            AddLabel(returnContinue.transform, "계속하기", 22, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
            BuildOfflineBonus(summary);
            returnOverlay.SetActive(false);

            // 귀환 확인 창. 열려 있어도 청소는 계속되고, 받을 칩 수는 Refresh 때마다 갱신한다.
            RectTransform confirmDim = Overlay("Return confirm overlay", 0.5f);
            confirmOverlay = confirmDim.gameObject;
            RectTransform confirm = AddFrame("Return confirm", confirmDim);
            StretchRow(confirm, 0.5f, -180f, 180f, 28f);
            confirmFrame = confirm;
            AddLabel(confirm, "기지 귀환", 23, Color.white, TextAlignmentOptions.Center, 1f, -56f, -15f, bold: true);
            RectTransform confirmIcon = AddIcon(confirm, UiArt.IconChip, new Vector2(0.5f, 1f), new Vector2(-96f, -88f));
            if (confirmIcon)
                confirmIcon.sizeDelta = new Vector2(40f, 40f);
            confirmChips = AddLabel(confirm, "", 30, Violet, TextAlignmentOptions.Center, 1f, -110f, -66f, bold: true);
            confirmChips.font = UiFonts.BoldOutline;
            confirmBest = AddLabel(confirm, "", 15, Muted, TextAlignmentOptions.Center, 1f, -140f, -114f);
            (confirmResetBox, confirmResetBody) = AddInfoBox(confirm, "초기화", "스테이지 1-1부터\n고철 · 강화 레벨", Short, 0);
            (confirmKeepBox, _) = AddInfoBox(confirm, "유지", "연구 · 연구 칩\n무기 · 최고 기록", Mint, 1);
            BuildWarpSelector(confirm);
            (Button cancel, _) = AddButton(confirm, "Cancel", Rail, () => confirmOverlay.SetActive(false));
            PlaceHalf((RectTransform)cancel.transform, 0);
            AddLabel(cancel.transform, "취소", 21, Muted, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
            (Button accept, _) = AddButton(confirm, "Accept", Violet, () =>
            {
                confirmOverlay.SetActive(false);
                onReturnConfirmed();
            });
            PlaceHalf((RectTransform)accept.transform, 1);
            AddLabel(accept.transform, "귀환", 21, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
            confirmOverlay.SetActive(false);

            // 귀환 직후 연구 칩 지급. 화면이 어두워지고 칩 수가 올라간다.
            RectTransform gainDim = Overlay("Chip gain overlay", 0.45f);
            gainDim.GetComponent<Image>().raycastTarget = false;
            chipGain = gainDim.gameObject.AddComponent<CanvasGroup>();
            chipGainLabel = AddLabel(gainDim, "", 40, Violet, TextAlignmentOptions.Center, 0.55f, -30f, 30f, bold: true);
            chipGainLabel.font = UiFonts.BoldOutline;
            chipGainTotal = AddLabel(gainDim, "", 18, Muted, TextAlignmentOptions.Center, 0.55f, -70f, -40f);
            RectTransform gainIcon = AddIcon(gainDim, UiArt.IconChip, new Vector2(0.5f, 0.55f), new Vector2(0f, 64f));
            if (gainIcon)
            {
                gainIcon.pivot = new Vector2(0.5f, 0.5f);
                gainIcon.sizeDelta = new Vector2(64f, 64f);
            }
            gainDim.gameObject.SetActive(false);

            // 오프라인 정산을 여러 프레임에 나눠 계산하는 동안 보여 준다.
            BuildMissionWindow();
            BuildShopWindow();
            BuildChallengeWindow();
            BuildCollectionWindow();
            BuildOddsWindow();
            BuildTitleWindow();
            RectTransform settlingDim = Overlay("Settling overlay", 0.6f);
            RectTransform settlingFrame = AddFrame("Settling", settlingDim);
            StretchRow(settlingFrame, 0.5f, -40f, 40f, 90f);
            AddLabel(settlingFrame, "자리를 비운 동안 정산 중", 18, Color.white, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            settlingOverlay = settlingDim.gameObject;
            settlingOverlay.SetActive(false);

            ShowTab(Tab.Upgrade);
            UpdateSafeArea();
        }

        public bool IsReturnSummaryOpen => returnOverlay.activeSelf;
        /// <summary>복귀 요약을 닫았다. 인자는 비운 동안 마지막으로 격파한 보스 스테이지(없으면 null, F8).</summary>
        public event System.Action<string> SummaryClosed;
        public bool IsReturnConfirmOpen => confirmOverlay.activeSelf;

        /// <summary>화면을 덮는 창이 하나라도 열려 있는가. 보스 격파 배너가 창 위를 가리지 않게 한다(AND-T19).</summary>
        public bool IsWindowOpen => IsTravelMapOpen || IsMissionOpen || IsChallengeOpen || IsCollectionOpen || IsTitleOpen || IsShopOpen || IsOddsOpen || IsQaOpen ||
            IsSettingsOpen || IsReturnSummaryOpen || IsReturnConfirmOpen || (accountOverlay && accountOverlay.activeSelf);
        public bool IsChipGainShowing => chipGainTime >= 0f;

        /// <summary>화면 가운데 위쪽 띠. 스테이지 완료, 보스 시작, 보스 도전 실패에 쓴다.</summary>
        /// <summary>참이면 띠를 띄우지 않는다(시작 화면이 떠 있는 동안, AND-003).</summary>
        private Canvas hudCanvas;
        public bool QuietStrips { get; set; }

        /// <summary>
        /// HUD 전체를 그릴지. 시작 화면이 덮는 동안 끈다. Android 실기기에서 시작 화면 캔버스(정렬 200)보다
        /// HUD(정렬 0)가 위에 그려진 일이 있어, 캔버스 정렬에 기대지 않고 직접 끈다.
        /// </summary>
        public bool Visible
        {
            get => hudCanvas.enabled;
            set { if (hudCanvas.enabled != value) hudCanvas.enabled = value; }
        }

        public void ShowStageClear(string stageName) => ShowStrip($"{stageName} 완료!", Gold);

        /// <summary>매 프레임 호출. 스테이지 완료 띠를 사라지게 한다.</summary>
        public void Tick(float delta)
        {
            AnimateHint(delta);
            AnimateWardrobe(delta);
            TickBooster();
            TickChallenge(delta);
            TickCollection(delta);
            TickVisitor(delta);
            AnimateOfflineReward(Time.unscaledDeltaTime);
            TickResetConfirm(Time.unscaledDeltaTime);
            TickPresetConfirm(Time.unscaledDeltaTime);
            AnimateBossExplain(delta);
            AnimateBossBar(delta);
            AnimateBossTime(delta);
            // 셀이 오르내리면(상점·임무 상자·업적) 위쪽 셀 숫자를 바로 고친다.
            if (lastRun != null && lastRun.Wallet.Version != cellsDrawn)
                Refresh(lastRun, lastStalled);
            if (chipGainTime >= 0f)
            {
                chipGainTime += delta;
                UpdateChipGain();
            }
            AnimateReturnGlow(delta);
            AnimateGuide(delta);
            AnimateWeaponArrival(delta);
            AnimateMissions(delta);
            TickDaily();
            MoveStrip(delta);
            if (stripTime <= 0f)
                return;
            stripTime -= delta;
            strip.alpha = Mathf.Clamp01(stripTime / 0.35f);
        }

        private static string UpgradeName(UpgradeKind kind) => CleanupUpgrades.Name(kind);

        private GameObject BuildUpgradeTab(UnityAction<UpgradeKind> onBuy,
            out (UpgradeKind, TextMeshProUGUI, TextMeshProUGUI, Button, TextMeshProUGUI)[] rows)
        {
            RectTransform content = TabContent("Upgrade tab");
            AddLabel(content, "한 번에 구매", 14, Muted, TextAlignmentOptions.Right, 1f, -34f, -4f).rectTransform.offsetMax =
                new Vector2(-16f - 3 * 64f, -4f);
            for (int i = 0; i < BuyCounts.Length; i++)
            {
                int mode = i;
                (Button button, _) = AddButton(content, BuyLabels[i], Rail, () =>
                {
                    buyMode = mode;
                    if (lastRun != null)
                        Refresh(lastRun, lastStalled);
                });
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.sizeDelta = new Vector2(60f, 30f);
                rect.anchoredPosition = new Vector2(-16f - (BuyCounts.Length - 1 - i) * 64f, -4f);
                TextMeshProUGUI modeLabel = AddLabel(rect, BuyLabels[i], 15, Muted, TextAlignmentOptions.Center, 0.5f, -15f, 15f, bold: true);
                modeLabel.rectTransform.offsetMin = new Vector2(4f, -15f);
                modeLabel.rectTransform.offsetMax = new Vector2(-4f, 15f);
                buyModes[i] = (button, modeLabel);
            }

            rows = new (UpgradeKind, TextMeshProUGUI, TextMeshProUGUI, Button, TextMeshProUGUI)[CleanupUpgrades.Count];
            for (int i = 0; i < CleanupUpgrades.Count; i++)
            {
                UpgradeKind kind = CleanupUpgrades.All[i];
                float top = -42f - i * 64f;
                TextMeshProUGUI title = AddLabel(content, "", 18, Color.white, TextAlignmentOptions.Left, 1f, top - 30f, top, bold: true);
                TextMeshProUGUI effect = AddLabel(content, "", 14, Muted, TextAlignmentOptions.Left, 1f, top - 56f, top - 30f);
                title.rectTransform.offsetMax -= new Vector2(150f, 0f);
                effect.rectTransform.offsetMax -= new Vector2(150f, 0f);
                (Button button, _) = AddButton(content, UpgradeName(kind), Mint, () => onBuy(kind));
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.sizeDelta = new Vector2(138f, 54f);
                rect.anchoredPosition = new Vector2(-16f, top - 2f);
                TextMeshProUGUI price = AddLabel(rect, "", 15, Ink, TextAlignmentOptions.Center, 0.5f, -26f, 26f, bold: true);
                price.textWrappingMode = TextWrappingModes.Normal;
                price.lineSpacing = -12f;
                rows[i] = (kind, title, effect, button, price);
            }
            return content.gameObject;
        }

        // 무기 탭(F1·F7 개정). 장착 칸 셋 아래에 보유 복제본을 한 칸씩 보여 주는 스크롤 격자(두 줄이 보인다).
        private const int CopyColumns = 5;
        private const float CopyRowHeight = 58f;
        private const int MaxCopyTiles = 120;

        private GameObject BuildWeaponTab(UnityAction onDraw, UnityAction onToggle, UnityAction onToggleMerge, UnityAction onMerge,
            out TextMeshProUGUI hint, out (Button, TextMeshProUGUI, Image) draw, out (Button, TextMeshProUGUI, Image) toggle,
            out (Button, TextMeshProUGUI, Image) mergeAuto, out (Button, TextMeshProUGUI, Image) mergeNow)
        {
            RectTransform content = TabContent("Weapon tab");
            AddLabel(content, "장착 중", 14, Color.white, TextAlignmentOptions.Left, 1f, -26f, -8f, bold: true);
            // 오른쪽에 무기 프리셋 줄(12-15).
            BuildWeaponPresetRow(content, WeaponPresetTop);
            for (int i = 0; i < weaponSlots.Length; i++)
            {
                int slot = i;
                weaponSlots[i] = AddWeaponTile(content, $"Slot {i}", i, 3, -92f, -34f, () => TapSlot(slot), 34f);
                gradeBadges[weaponSlots[i].Button] = AddGradeBadge(weaponSlots[i].Button.transform);
            }
            ownedLabel = AddLabel(content, "보유 무기", 14, Color.white, TextAlignmentOptions.Left, 1f, -114f, -96f, bold: true);
            // 뽑기 확률 보기(12-14, 확률 공개).
            (Button oddsButton, _) = AddButton(content, "Draw odds", Rail, OpenOdds);
            var oddsRect = (RectTransform)oddsButton.transform;
            oddsRect.anchorMin = oddsRect.anchorMax = oddsRect.pivot = new Vector2(1f, 1f);
            oddsRect.sizeDelta = new Vector2(84f, 22f);
            oddsRect.anchoredPosition = new Vector2(-16f, -94f);
            RectTransform oddsLabel = AddLabel(oddsRect, "뽑기 확률", 13, Color.white, TextAlignmentOptions.Center, 0.5f, -11f, 11f, bold: true).rectTransform;
            oddsLabel.offsetMin = new Vector2(0f, -11f);
            oddsLabel.offsetMax = new Vector2(0f, 11f);

            // 복제본 격자. 보이는 칸만 그리고(RectMask2D) 위아래로 끌어 넘긴다.
            RectTransform viewport = MakeRect("Copy viewport", content);
            viewport.anchorMin = new Vector2(0f, 1f);
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, -224f);
            viewport.offsetMax = new Vector2(0f, -116f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            copyList = MakeRect("Copy list", viewport);
            copyList.anchorMin = new Vector2(0f, 1f);
            copyList.anchorMax = Vector2.one;
            copyList.pivot = new Vector2(0.5f, 1f);
            copyList.anchoredPosition = Vector2.zero;
            copyScroll = viewport.gameObject.AddComponent<ScrollRect>();
            copyScroll.viewport = viewport;
            copyScroll.content = copyList;
            copyScroll.horizontal = false;
            copyScroll.movementType = ScrollRect.MovementType.Elastic;
            copyScroll.scrollSensitivity = 20f;

            hint = AddLabel(content, "", 13, Muted, TextAlignmentOptions.Left, 1f, -246f, -226f);
            // 자동 합성을 끈 경우에만 보이는 직접 합성 버튼.
            mergeNow = AddWeaponTile(content, "Merge now", 1, 1, -248f, -226f, onMerge, 0f);
            var mergeRect = (RectTransform)mergeNow.Item1.transform;
            mergeRect.anchorMin = mergeRect.anchorMax = new Vector2(1f, 1f);
            mergeRect.pivot = new Vector2(1f, 1f);
            mergeRect.sizeDelta = new Vector2(130f, 24f);
            mergeRect.anchoredPosition = new Vector2(-16f, -225f);
            draw = AddWeaponTile(content, "Draw weapon", 0, 3, -292f, -252f, onDraw, 0f);
            toggle = AddWeaponTile(content, "Toggle automatic draws", 1, 3, -292f, -252f, onToggle, 0f);
            mergeAuto = AddWeaponTile(content, "Toggle automatic merges", 2, 3, -292f, -252f, onToggleMerge, 0f);
            return content.gameObject;
        }

        private GameObject BuildResearchTab(UnityAction<ResearchKind> onResearch, out TextMeshProUGUI chips,
            out TextMeshProUGUI record, out (ResearchKind, TextMeshProUGUI, TextMeshProUGUI, Button, TextMeshProUGUI)[] rows)
        {
            // 보유 칩·최고 기록 줄은 위에 고정하고, 연구 열 줄은 그 아래에서 위아래로 스크롤한다.
            // 공격 확장(관통)을 맨 위에 강조, 그 아래 영구 성장 → 보스 대응 → 편의 순서. 칩 비용 버튼은 보라색.
            RectTransform content = TabContent("Research tab");
            RectTransform chipIcon = AddIcon(content, UiArt.IconChip, new Vector2(0f, 1f), new Vector2(16f, -19f));
            if (chipIcon)
                chipIcon.sizeDelta = new Vector2(26f, 26f);
            chips = AddLabel(content, "", 18, Violet, TextAlignmentOptions.Left, 1f, -34f, -4f, bold: true);
            chips.rectTransform.offsetMin = new Vector2(chipIcon ? 48f : 16f, -34f);
            record = AddLabel(content, "", 14, Muted, TextAlignmentOptions.Right, 1f, -34f, -4f);

            // 스크롤 영역. 보이는 칸만 그리고(RectMask2D), 끌어서 위아래로 넘긴다.
            RectTransform viewport = MakeRect("Research viewport", content);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(0f, -36f);
            viewport.gameObject.AddComponent<RectMask2D>();
            // 빈 곳을 끌어도 스크롤되도록 투명한 배경을 깐다.
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            RectTransform list = MakeRect("Research list", viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = new Vector2(0f, CleanupResearch.Count * ResearchRowHeight + 6f);
            list.anchoredPosition = Vector2.zero;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 20f;
            researchScroll = scroll;

            // 묶음별 접기(12-14 4단계). 묶음 머리줄을 누르면 펼치고 접는다. 줄 위치는 RefreshResearchLayout이 정한다.
            researchList = list;
            for (int g = 0; g < CleanupResearch.Groups.Length; g++)
            {
                int group = g;
                (Button header, _) = AddButton(list, "Research group " + g, VioletRow, () => ToggleResearchGroup(group));
                var headerRect = (RectTransform)header.transform;
                headerRect.anchorMin = new Vector2(0f, 1f);
                headerRect.anchorMax = Vector2.one;
                headerRect.pivot = new Vector2(0.5f, 1f);
                TextMeshProUGUI headerLabel = AddLabel(headerRect, CleanupResearch.Groups[g], 16, Lilac, TextAlignmentOptions.Left, 0.5f, -14f, 14f, bold: true);
                headerLabel.rectTransform.offsetMin = new Vector2(14f, -14f);
                TextMeshProUGUI headerState = AddLabel(headerRect, "", 13, Muted, TextAlignmentOptions.Right, 0.5f, -14f, 14f, bold: true);
                headerState.rectTransform.offsetMax = new Vector2(-14f, 14f);
                researchHeaders[g] = (headerRect, headerLabel, headerState);
            }
            rows = new (ResearchKind, TextMeshProUGUI, TextMeshProUGUI, Button, TextMeshProUGUI)[CleanupResearch.Count];
            for (int i = 0; i < CleanupResearch.Count; i++)
            {
                ResearchKind kind = CleanupResearch.All[i];
                RectTransform root = MakeRect("Research row " + kind, list);
                root.anchorMin = new Vector2(0f, 1f);
                root.anchorMax = Vector2.one;
                root.pivot = new Vector2(0.5f, 1f);
                root.sizeDelta = new Vector2(0f, ResearchRowHeight);
                researchRoots[i] = root;
                const float top = 0f;
                TextMeshProUGUI title = AddLabel(root, "", 17, Color.white, TextAlignmentOptions.Left, 1f, top - 28f, top - 2f, bold: true);
                TextMeshProUGUI effect = AddLabel(root, "", 13, Muted, TextAlignmentOptions.Left, 1f, top - 50f, top - 28f);
                title.rectTransform.offsetMax -= new Vector2(140f, 0f);
                effect.rectTransform.offsetMax -= new Vector2(140f, 0f);
                effect.enableAutoSizing = true;
                effect.fontSizeMin = 10;
                effect.fontSizeMax = 13;
                (Button button, _) = AddButton(root, CleanupResearch.Name(kind), Violet, () => onResearch(kind));
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.sizeDelta = new Vector2(124f, 46f);
                rect.anchoredPosition = new Vector2(-16f, top - 3f);
                TextMeshProUGUI price = AddLabel(rect, "", 14, Ink, TextAlignmentOptions.Center, 0.5f, -23f, 23f, bold: true);
                price.textWrappingMode = TextWrappingModes.Normal;
                price.lineSpacing = -14f;
                rows[i] = (kind, title, effect, button, price);
            }
            return content.gameObject;
        }

        /// <summary>레벨 글자 색(0부터 센 레벨). 공개 카드도 같은 색을 쓴다.</summary>
        public static Color GradeColor(int level) => LevelColor(level);

        private string TabText(Tab tab) => tab switch
        {
            Tab.Upgrade => "강화",
            Tab.Weapon => weaponNew ? "무기 <color=#FFD66B>!</color>" : "무기",
            Tab.Research => "연구",
            _ => wardrobeNew ? "외형 <color=#FFD66B>!</color>" : "외형"
        };

        /// <summary>무기 칸. iconSize가 0보다 크면 위쪽에 무기 그림, 아래에 작은 이름을 둔다.</summary>
        private static (Button Button, TextMeshProUGUI Label, Image Icon) AddWeaponTile(Transform parent, string name,
            int column, int columns, float bottom, float top, UnityAction onTap, float iconSize)
        {
            (Button button, _) = AddButton(parent, name, Rail, onTap);
            var rect = (RectTransform)button.transform;
            PlaceTile(rect, column, columns, bottom, top);
            Image icon = null;
            if (iconSize > 0f)
            {
                RectTransform iconRect = MakeRect("Weapon icon", rect);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 1f);
                iconRect.pivot = new Vector2(0.5f, 1f);
                iconRect.anchoredPosition = new Vector2(0f, -5f);
                iconRect.sizeDelta = new Vector2(iconSize, iconSize);
                icon = iconRect.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            TextMeshProUGUI label = AddLabel(rect, "", 15, Muted, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            label.rectTransform.offsetMin = new Vector2(4f, label.rectTransform.offsetMin.y);
            label.rectTransform.offsetMax = new Vector2(-4f, label.rectTransform.offsetMax.y);
            return (button, label, icon);
        }

        private static RectTransform AddFrame(string name, Transform parent) =>
            AddPanel(name, parent, UiArt.Panel ? Color.white : Panel, UiArt.Panel);

        private Image AddAudioToggle(RectTransform top, string name, Sprite sprite, float x, UnityAction onToggle)
        {
            (Button button, _) = AddButton(top, name, Rail, () =>
            {
                onToggle();
                RefreshAudioToggles();
            });
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(32f, 30f);
            rect.anchoredPosition = new Vector2(x, -46f);
            RectTransform iconRect = MakeRect("Icon", rect);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(22f, 22f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return icon;
        }

        /// <summary>켜져 있으면 아이콘을 또렷하게, 꺼져 있으면 흐리게 보여 준다.</summary>
        public void RefreshAudioToggles()
        {
            CleanupAudio audio = CleanupAudio.Instance;
            if (soundIcon)
                soundIcon.color = new Color(1f, 1f, 1f, audio == null || audio.SfxOn ? 1f : 0.3f);
            if (musicIcon)
                musicIcon.color = new Color(1f, 1f, 1f, audio == null || audio.MusicOn ? 1f : 0.3f);
        }
    }
}
