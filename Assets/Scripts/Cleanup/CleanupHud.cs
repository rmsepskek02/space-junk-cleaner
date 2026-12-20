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
        internal const float StripHalfHeight = 34f;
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
            BuildShopButton();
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
            BuildSettingsButton();
            BuildMissionWindow();
            BuildShopWindow();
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
        public bool IsWindowOpen => IsTravelMapOpen || IsMissionOpen || IsTitleOpen || IsShopOpen || IsOddsOpen || IsQaOpen ||
            IsSettingsOpen || IsReturnSummaryOpen || IsReturnConfirmOpen || (accountOverlay && accountOverlay.activeSelf);
        public bool IsChipGainShowing => chipGainTime >= 0f;

        /// <summary>귀환 확인 창을 연다. 받을 칩과 이번 회차 최고 스테이지를 보여 준다.</summary>
        public void ShowReturnConfirm(CleanupRun run)
        {
            confirmChips.text = $"연구 칩 +{CleanupNumber.Format(run.RunChips)}";
            confirmBest.text = ConfirmBestText(run);
            OpenWarpSelector(run);
            confirmOverlay.SetActive(true);
        }

        /// <summary>귀환 확인 창 기록 줄. 순찰에 들어선 적이 있으면 같은 줄에 역대 최고 순찰을 더한다.</summary>
        private static string ConfirmBestText(CleanupRun run)
        {
            string reached = new StageInfo(run.RunReached).Name;
            return CleanupJourney.IsPatrol(run.BestStage)
                ? $"이번 회차 최고 {reached} · 역대 최고 {CleanupJourney.RecordName(run.BestStage)}"
                : $"이번 회차 최고 스테이지  {reached}";
        }

        public void CloseReturnConfirm() => confirmOverlay.SetActive(false);

        public void ShowSettling(bool show) => settlingOverlay.SetActive(show);

        /// <summary>귀환 직후 칩 지급 연출. gained개를 받아 보유 칩이 total개가 됐다.</summary>
        public void ShowChipGain(int gained, int total)
        {
            chipGainAmount = gained;
            chipGainBalance = total;
            chipGainTime = 0f;
            chipGain.alpha = 1f;
            chipGain.gameObject.SetActive(true);
            UpdateChipGain();
        }

        /// <summary>펼친 연구 탭을 연다. 귀환 직후 연구를 권할 때 쓴다.</summary>
        public void OpenResearchTab()
        {
            collapsed = false;
            ShowTab(Tab.Research);
            // 귀환 직후에는 목록 맨 위(관통·영구 성장)부터 보여 준다.
            if (researchScroll)
                researchScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>상단 HUD와 하단 패널이 가리는 화면 비율(아래, 위). 카메라가 보이는 영역 가운데에 로봇을 둘 때 쓴다.</summary>
        public (float Bottom, float Top) ObscuredFractions()
        {
            // 캔버스가 화면 오버레이가 아니어도(카메라 캔버스) 화면 픽셀로 바꿔 잰다.
            Canvas canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
            Camera eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float height = eye ? eye.pixelHeight : Screen.height;
            if (height <= 0f)
                return (0f, 0f);
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float bottom = Mathf.Clamp01(RectTransformUtility.WorldToScreenPoint(eye, corners[1]).y / height);
            // 보스 체력 바가 떠 있으면 그 아래까지 가린 것으로 본다.
            (BossBarShowing ? bossBar : topFrame).GetWorldCorners(corners);
            float top = Mathf.Clamp01((height - RectTransformUtility.WorldToScreenPoint(eye, corners[0]).y) / height);
            return (bottom, top);
        }

        /// <summary>선택한 한 번에 구매할 레벨 수. 0이면 최대.</summary>
        public int BuyCount => BuyCounts[buyMode];

        public void ShowReturnSummary(CleanupOffline.Result result, double earnedScrap, int[] upgradesAfter,
            int[] gradesAfter, string fromStage, string toStage, bool capped, int capMinutes,
            bool farming, bool canReturn)
        {
            awayDebris += result.Debris;
            awayScrap += earnedScrap;
            awayDraws += result.Draws;
            awayMerges += result.Merges;
            awayUpgradeScrap += result.UpgradeScrap;
            awayChips += result.Chips + result.CrateChips;
            awayParts += result.Chips + result.CrateParts;
            awayWeapons |= result.AcquiredWeapons;
            awayKills += result.BossKills;
            awayLastBoss = result.LastBoss ?? awayLastBoss;
            awayFrom ??= fromStage;
            returnStage.text = awayFrom == toStage ? $"스테이지 {toStage}" : $"스테이지 {awayFrom} → {toStage}";
            if (capped)
            {
                awayCapped = true;
                awayCapMinutes = System.Math.Max(awayCapMinutes, capMinutes);
            }
            returnDebris.text = awayCapped ? $"청소한 잔해 {CleanupNumber.Format(awayDebris)}   (최대 {CleanupResearch.Duration(awayCapMinutes * 60d)} 정산)" : $"청소한 잔해 {CleanupNumber.Format(awayDebris)}";
            returnScrap.text = awayChips > 0
                ? $"{UiIcons.Scraps(awayScrap, true)}   <color=#A88CFF>{UiIcons.RunChips(awayChips, true)}</color>"
                : UiIcons.Scraps(awayScrap, true);
            int newWeapons = 0;
            for (int i = 1; i <= CleanupCombat.AuxiliaryCount; i++)
                if ((awayWeapons & (1 << i)) != 0)
                    newWeapons++;
            // 무기 줄. 적립한 부품(연구 칩과 같은 수), 뽑기·합성 횟수, 새 무기, 가장 높이 오른 레벨(F7).
            var weaponLine = new System.Collections.Generic.List<string>();
            if (awayParts > 0)
                weaponLine.Add(UiIcons.Parts(awayParts, true));
            if (awayDraws > 0)
                weaponLine.Add($"뽑기 {CleanupNumber.Format(awayDraws)}회");
            if (newWeapons > 0)
                weaponLine.Add($"새 무기 {newWeapons}종");
            if (awayMerges > 0)
                weaponLine.Add($"합성 {CleanupNumber.Format(awayMerges)}회");
            string gradeUp = GradeChange(result.LevelsBefore, gradesAfter);
            if (gradeUp.Length > 0)
                weaponLine.Add(gradeUp);
            returnWeapons.text = string.Join(" · ", weaponLine);
            // 자동 강화. 가장 많이 오른 업그레이드(예: 공격력 Lv 12 → 18).
            string upgrades = UpgradeChange(result.UpgradesBefore, upgradesAfter);
            if (upgrades.Length == 0 && awayUpgradeScrap > 0d)
                upgrades = $"자동 강화 {UiIcons.Scraps(awayUpgradeScrap)}";
            returnUpgrades.text = upgrades;
            string bossSummary = awayKills > 0 ? $"보스 격파 {awayKills}" : "";
            if (farming)
            {
                string guidance = canReturn ? "반복 청소 중 · 귀환해 영구 연구를 해요" : "반복 청소 중 · 공격력을 강화해요";
                bossSummary = bossSummary.Length == 0 ? guidance : $"{bossSummary}   |   {guidance}";
            }
            returnBoss.text = bossSummary;
            returnOverlay.SetActive(true);
        }

        /// <summary>가장 높은 레벨이 된 무기 하나(예: "펄스 발사기 Lv.3"). 오른 무기가 없으면 빈 글자.</summary>
        private static string GradeChange(int[] before, int[] after)
        {
            if (before == null || after == null)
                return "";
            int best = -1;
            for (int i = 0; i < after.Length && i < before.Length; i++)
                if (after[i] > before[i] && after[i] > 0 && (best < 0 || after[i] > after[best]))
                    best = i;
            return best < 0 ? "" : $"{CleanupCombat.Name((CleanupWeapon)(best + 1))} {CleanupCombat.LevelName(after[best])}";
        }

        /// <summary>자동 구매한 업그레이드. 가장 많이 오른 하나를 "공격력 Lv 12 → 18"처럼 보여 준다.</summary>
        private static string UpgradeChange(int[] before, int[] after)
        {
            if (before == null || after == null)
                return "";
            int best = -1;
            int others = 0;
            for (int i = 0; i < after.Length && i < before.Length; i++)
            {
                if (after[i] <= before[i])
                    continue;
                if (best >= 0)
                    others++;
                if (best < 0 || after[i] - before[i] > after[best] - before[best])
                    best = i;
            }
            if (best < 0)
                return "";
            string line = $"자동 강화 {CleanupUpgrades.Name((UpgradeKind)best)} Lv {CleanupNumber.Format(before[best])} → {CleanupNumber.Format(after[best])}";
            return others > 0 ? $"{line} 외 {others}종" : line;
        }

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

        public void ShowStrip(string text, Color color)
        {
            if (QuietStrips)
                return;
            // 숨어 있던 띠는 지금 높이(카드가 있으면 올린 높이)에서 바로 뜬다.
            if (!StripShowing)
                PlaceStrip(StripRaised ? StripRaisedAnchorY : StripAnchorY);
            stripLabel.text = text;
            stripLabel.color = color;
            stripTime = StripDuration;
            strip.alpha = 1f;
        }

        // 보스전 타이머가 진행 줄을 쓰는 중인가. 그동안 Refresh가 진행 줄을 청소 진행으로 덮지 않는다.
        private bool bossTimerOn;
        private float bossTimerLeft;
        private float bossTimerLimit;

        /// <summary>보스전 남은 시간. 진행 줄을 시간 바로 바꾼다. 매 프레임 호출한다.</summary>
        public void SetBossTimer(float left, float limit)
        {
            bossTimerOn = true;
            bossTimerLeft = left;
            bossTimerLimit = limit;
            PaintBossTimer();
        }

        /// <summary>보스전이 끝나면(격파, 실패, 스테이지 전환) 진행 줄을 청소 진행으로 돌린다.</summary>
        public void EndBossTimer() => bossTimerOn = false;

        private void PaintBossTimer()
        {
            float left = bossTimerLeft, limit = bossTimerLimit;
            progress.text = $"보스  <color=#FF8C99>{Mathf.CeilToInt(Mathf.Max(0f, left))}초</color>";
            progressFill.anchorMax = new Vector2(Mathf.Clamp01(left / limit), 1f);
            progressFillImage.color = Short;
        }

        /// <summary>정체 시 귀환 버튼 강조(F2·F6). 귀환할 수 있을 때만 빛나며 맥동한다.</summary>
        public void SetReturnGlow(bool glow)
        {
            if (glow && !returnGlow)
                glowAge = 0f;
            returnGlow = glow;
        }

        /// <summary>
        /// 무기 공개 카드("새 무기 획득!"·"레벨 상승!")가 떠 있는가. 참이면 띠를 카드 제목 위로 올린다(12-20 AND-T24).
        /// "보스 도전!"처럼 바로 뜨는 띠도 카드와 겹치지 않는다. 프레임마다 게임이 정한다.
        /// </summary>
        public bool StripRaised { get; set; }

        // 떠 있는 띠는 짧게 미끄러져 올라가고 내려온다. 숨은 띠는 바로 옮긴다.
        private void MoveStrip(float delta)
        {
            float target = StripRaised ? StripRaisedAnchorY : StripAnchorY;
            if (stripAnchorY != target)
                PlaceStrip(StripShowing ? Mathf.MoveTowards(stripAnchorY, target, delta * StripMoveSpeed) : target);
        }

        private void PlaceStrip(float anchorY)
        {
            stripAnchorY = anchorY;
            var rect = (RectTransform)strip.transform;
            rect.anchorMin = new Vector2(0f, anchorY);
            rect.anchorMax = new Vector2(1f, anchorY);
        }

        public void ShowStageClear(string stageName) => ShowStrip($"{stageName} 완료!", Gold);

        /// <summary>매 프레임 호출. 스테이지 완료 띠를 사라지게 한다.</summary>
        public void Tick(float delta)
        {
            AnimateHint(delta);
            AnimateWardrobe(delta);
            TickBooster();
            AnimateOfflineReward(Time.unscaledDeltaTime);
            TickResetConfirm(Time.unscaledDeltaTime);
            TickPresetConfirm(Time.unscaledDeltaTime);
            AnimateBossExplain(delta);
            AnimateBossBar(delta);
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

        /// <summary>
        /// 강조할 업그레이드. 첫 회차(귀환 0회)이거나 보스 실패 뒤 반복 청소 중이고, 자동 강화 장치가 꺼져 있을 때
        /// ×1로 살 수 있는 업그레이드 가운데 가장 싼 것. 없으면 -1.
        /// </summary>
        private void PaintBuyModes()
        {
            for (int i = 0; i < buyModes.Length; i++)
            {
                ((Image)buyModes[i].Button.targetGraphic).color = i == buyMode ? Mint : Rail;
                buyModes[i].Label.color = i == buyMode ? Ink : Muted;
            }
        }

        /// <summary>
        /// 강조할 강화 줄. count(1, 10, 0 = 최대)로 지금 살 수 있는 줄 가운데 다음 한 레벨이 가장 싼 줄.
        /// 최대는 한 레벨이라도 살 수 있으면 살 수 있다고 본다.
        /// </summary>
        private int GuideRow(CleanupRun run, bool stalled, int count)
        {
            if (stalled || run.AutoUpgrades || (run.Returns > 0 && !run.Farming))
                return -1;
            int best = -1;
            double bestCost = double.MaxValue;
            for (int i = 0; i < upgrades.Length; i++)
            {
                UpgradeKind kind = upgrades[i].Kind;
                double cost = CleanupUpgrades.LevelCost(kind, run.Upgrades.Level(kind));
                bool canBuy = count > 0 ? run.Upgrades.Cost(kind, count) <= run.Scrap : cost <= run.Scrap;
                if (canBuy && cost < bestCost)
                {
                    best = i;
                    bestCost = cost;
                }
            }
            return best;
        }

        /// <summary>강화 탭이 보이면 가장 싼 구매 버튼이, 안 보이면 강화 탭 버튼이 빛나며 맥동한다.</summary>
        private void AnimateGuide(float delta)
        {
            var tab = tabs[(int)Tab.Upgrade];
            bool tabVisible = activeTab == Tab.Upgrade && !collapsed;
            for (int i = 0; i < upgrades.Length; i++)
                upgrades[i].Button.transform.localScale = Vector3.one;
            tab.Button.transform.localScale = Vector3.one;
            buyModes[0].Button.transform.localScale = Vector3.one;
            if (guideRow < 0 && !guideSingle)
            {
                if (guideShown)
                {
                    // 강조를 끝내며 원래 색으로 돌린다.
                    guideShown = false;
                    ShowTab(activeTab);
                    PaintBuyModes();
                    if (lastRun != null)
                        foreach (var row in upgrades)
                            RefreshUpgradeRow(lastRun, row, lastStalled);
                }
                return;
            }

            if (!guideShown)
                guideAge = 0f;
            guideShown = true;
            guideAge += delta;
            PaintGuide();
        }

        /// <summary>
        /// 지금 맥동 값으로 강조를 칠한다. Refresh가 같은 프레임에 행을 기본 색으로 다시 칠한 뒤에도 불러
        /// 금색 깜빡임 사이에 청록 프레임이 끼지 않게 한다(12-15 AND-T04).
        /// </summary>
        private void PaintGuide()
        {
            if (!guideShown || (guideRow < 0 && !guideSingle))
                return;
            var tab = tabs[(int)Tab.Upgrade];
            bool tabVisible = activeTab == Tab.Upgrade && !collapsed;
            float pulse = 0.5f + 0.5f * Mathf.Sin(guideAge * 6f);
            // 선택한 탭(민트)과 헷갈리지 않게 추천은 금색으로 빛낸다.
            Color glow = Color.Lerp(Gold, Color.white, 0.4f * pulse);
            if (tabVisible && guideRow < 0)
            {
                // 고른 수량으로는 살 수 없다. "×1" 수량 버튼을 빛내 바꾸면 살 수 있음을 알린다.
                Button single = buyModes[0].Button;
                single.transform.localScale = Vector3.one * (1f + 0.1f * pulse);
                ((Image)single.targetGraphic).color = glow;
                buyModes[0].Label.color = Ink;
                ((Image)tab.Button.targetGraphic).color = Mint;
            }
            else if (tabVisible)
            {
                Button button = upgrades[guideRow].Button;
                button.transform.localScale = Vector3.one * (1f + 0.06f * pulse);
                ((Image)button.targetGraphic).color = glow;
                ((Image)tab.Button.targetGraphic).color = Mint;
            }
            else
            {
                tab.Button.transform.localScale = Vector3.one * (1f + 0.08f * pulse);
                ((Image)tab.Button.targetGraphic).color = glow;
                tab.Label.color = Ink;
            }
        }

        private void AnimateReturnGlow(float delta)
        {
            var rect = (RectTransform)returnButton.transform;
            if (!returnGlow || !returnButton.interactable)
            {
                rect.localScale = Vector3.one;
                returnLabel.transform.localScale = Vector3.one;
                return;
            }
            glowAge += delta;
            float pulse = 0.5f + 0.5f * Mathf.Sin(glowAge * 6f);
            rect.localScale = Vector3.one * (1f + 0.07f * pulse);
            ((Image)returnButton.targetGraphic).color = Color.Lerp(Violet, Color.white, 0.45f * pulse);
            // 칩 수가 1.2초마다 한 번 튄다.
            float bounce = Mathf.Repeat(glowAge, 1.2f);
            returnLabel.transform.localScale = Vector3.one * (bounce < 0.2f ? 1f + 0.25f * Mathf.Sin(bounce / 0.2f * Mathf.PI) : 1f);
        }

        private void UpdateChipGain()
        {
            if (chipGainTime >= ChipGainDuration)
            {
                chipGainTime = -1f;
                chipGain.gameObject.SetActive(false);
                return;
            }
            float count = Mathf.Clamp01(chipGainTime / 0.8f);
            int shown = Mathf.RoundToInt(chipGainAmount * (1f - (1f - count) * (1f - count)));
            chipGainLabel.text = $"연구 칩 +{CleanupNumber.Format(shown)}";
            chipGainTotal.text = $"보유 연구 칩 {chipGainBalance - chipGainAmount + shown}";
            chipGain.alpha = Mathf.Clamp01((ChipGainDuration - chipGainTime) / 0.3f);
        }

        public void Refresh(CleanupRun run, bool stalled = false)
        {
            lastRun = run;
            lastStalled = stalled;
            StageInfo info = run.Info;
            stage.text = string.IsNullOrEmpty(info.ChapterName)
                ? $"<size=16><color=#A8C7DE>챕터 {info.Chapter}</color></size>  {info.Name}"
                : CleanupJourney.IsPatrol(info.Index)
                    ? $"{info.Name} · {info.ChapterName} · <size=18>{CleanupJourney.PatrolLap(info.Index)}바퀴</size>"
                    : $"{info.Name} · {info.ChapterName}";
            scrap.text = CleanupNumber.Format(System.Math.Max(0d, run.Scrap - rewardInFlight));
            if (scrapIcon)
                scrapIcon.anchoredPosition = new Vector2(-16f - scrap.preferredWidth - 6f, scrapIcon.anchoredPosition.y);
            parts.text = CleanupNumber.Format(run.Parts);
            float partsRight = 16f + scrap.preferredWidth + 6f + (scrapIcon ? IconSize : 0f) + 16f;
            parts.rectTransform.offsetMax = new Vector2(-partsRight, parts.rectTransform.offsetMax.y);
            if (partsIcon)
                partsIcon.anchoredPosition = new Vector2(-partsRight - parts.preferredWidth - 4f, partsIcon.anchoredPosition.y);
            cells.text = CleanupNumber.Format(run.Wallet.Cells);
            cellsDrawn = run.Wallet.Version;
            float cellsRight = partsRight + parts.preferredWidth + 4f + (partsIcon ? partsIcon.sizeDelta.x : 0f) + 14f;
            cells.rectTransform.offsetMax = new Vector2(-cellsRight, cells.rectTransform.offsetMax.y);
            float cellsLeft = cellsRight + cells.preferredWidth + 4f + (cellsIcon ? cellsIcon.sizeDelta.x : 0f);
            if (cellsIcon)
                cellsIcon.anchoredPosition = new Vector2(-cellsRight - cells.preferredWidth - 4f, cellsIcon.anchoredPosition.y);
            stage.rectTransform.offsetMax = new Vector2(-(cellsLeft + 10f), stage.rectTransform.offsetMax.y);
            string count = $"{run.ClearedDebris} / {run.TotalDebris}";
            progress.text = stalled ? $"경로 없음  {count}" :
                run.Farming ? $"<color=#FF8C99>반복 청소</color>  {count}" : $"청소  {count}";
            progressFill.anchorMax = new Vector2(run.TotalDebris > 0 ? (float)run.ClearedDebris / run.TotalDebris : 0f, 1f);
            progressFillImage.color = Mint;
            // 보스전 중에는 진행 줄이 타이머다. 파편·드론을 부숴 새로 고쳐도 초록 청소 진행으로 바뀌지 않게 한다.
            if (bossTimerOn)
                PaintBossTimer();

            PaintBuyModes();
            foreach (var row in upgrades)
                RefreshUpgradeRow(run, row, stalled);
            guideRow = GuideRow(run, stalled, BuyCount);
            // 고른 수량으로 살 것이 없으면 ×1로는 살 수 있는지 보고 "×1" 버튼으로 안내한다.
            guideSingle = guideRow < 0 && BuyCount != 1 && GuideRow(run, stalled, 1) >= 0;
            PaintGuide();

            RefreshWeaponSlots(run);
            RefreshMissions(run);
            RefreshWardrobe(run);
            RefreshShop(run);
            RefreshTitles(run);
            RefreshOdds(run);

            bool canReturn = run.CanReturn;
            returnLabel.text = canReturn ? $"기지 귀환  +{CleanupNumber.Format(run.RunChips)}" :
                $"귀환  {CleanupNumber.Format(run.RunChips)}/{CleanupNumber.Format(CleanupResearch.ReturnThreshold)}";
            returnLabel.color = canReturn ? Ink : Muted;
            returnButton.interactable = canReturn;
            ((Image)returnButton.targetGraphic).color = canReturn ? Violet : Rail;

            if (confirmOverlay.activeSelf)
            {
                confirmChips.text = $"연구 칩 +{CleanupNumber.Format(run.RunChips)}";
                confirmBest.text = ConfirmBestText(run);
                RefreshWarpSelector(run);
            }

            researchChips.text = $"연구 칩 {CleanupNumber.Format(run.Chips)}";
            researchRecord.text = $"귀환 {run.Returns}회 · 최고 {CleanupJourney.RecordName(run.BestStage)}";
            foreach (var row in research)
                RefreshResearchRow(run, row);
            RefreshResearchLayout(run);
        }

        private static void RefreshResearchRow(CleanupRun run,
            (ResearchKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price) row)
        {
            CleanupResearch state = run.Research;
            int level = state.Level(row.Kind);
            string levelText = state.IsMaxed(row.Kind) && row.Kind == ResearchKind.AutoUpgrade ? "보유" : $"Lv {CleanupNumber.Format(level)}";
            row.Title.text = $"{CleanupResearch.Name(row.Kind)}  <size=13><color=#A8C7DE>{levelText}</color></size>";
            row.Effect.text = state.EffectText(row.Kind);

            Color fill;
            Color ink;
            bool interactable;
            if (row.Kind == ResearchKind.AutoUpgrade && state.HasAutoUpgrade)
            {
                row.Price.text = run.AutoUpgradeOn ? "켜짐" : "꺼짐";
                interactable = true;
                fill = run.AutoUpgradeOn ? Mint : Rail;
                ink = run.AutoUpgradeOn ? Ink : Muted;
            }
            else if (!run.ResearchUnlocked(row.Kind))
            {
                // 무기 특성 연구: 그 무기가 Lv.9가 되기 전에는 잠긴 줄(12-15).
                row.Effect.text = $"Lv.9 달성 시 열림 · {state.EffectText(row.Kind)}";
                row.Price.text = "잠김";
                interactable = false;
                fill = Rail;
                ink = Muted;
            }
            else if (state.IsMaxed(row.Kind))
            {
                row.Price.text = "최대";
                interactable = false;
                fill = Rail;
                ink = Muted;
            }
            else
            {
                int cost = state.Cost(row.Kind);
                interactable = run.CanBuyResearch(row.Kind);
                row.Price.text = interactable ? $"<size=17>{UiIcons.Chips(cost)}</size>" : $"{UiIcons.Chips(cost)}\n<color=#FF8C99>부족 {CleanupNumber.Format(cost - run.Chips)}</color>";
                fill = interactable ? Violet : Rail;
                ink = interactable ? Ink : Muted;
            }
            row.Button.interactable = interactable;
            ((Image)row.Button.targetGraphic).color = fill;
            row.Price.color = ink;
        }

        private void RefreshUpgradeRow(CleanupRun run,
            (UpgradeKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price) row, bool stalled)
        {
            CleanupUpgrades upgradesState = run.Upgrades;
            int level = upgradesState.Level(row.Kind);
            int affordable = upgradesState.Affordable(row.Kind, run.Scrap);
            int count = BuyCount > 0 ? BuyCount : Mathf.Max(1, affordable);
            double cost = upgradesState.Cost(row.Kind, count);
            bool canBuy = !stalled && (BuyCount > 0 ? cost <= run.Scrap : affordable > 0);

            row.Title.text = $"{UpgradeName(row.Kind)}  <size=14><color=#A8C7DE>Lv {CleanupNumber.Format(level)}</color></size>";
            row.Effect.text = EffectText(run, row.Kind, count);
            // 다음 레벨 비용이 double 범위를 넘으면 더 살 수 없다. "부족 ∞" 대신 최대로 보인다(AND-T15).
            if (double.IsInfinity(upgradesState.Cost(row.Kind, 1)))
            {
                row.Price.text = "최대";
                row.Button.interactable = false;
                ((Image)row.Button.targetGraphic).color = Rail;
                row.Price.color = Muted;
                return;
            }
            row.Price.text = canBuy
                ? $"+{CleanupNumber.Format(count)} 레벨\n{UiIcons.Scraps(cost)}"
                : $"+{CleanupNumber.Format(count)} 레벨\n<color=#FF8C99>부족 {CleanupNumber.Format(cost - run.Scrap)}</color>";
            row.Button.interactable = canBuy;
            ((Image)row.Button.targetGraphic).color = canBuy ? Mint : Rail;
            row.Price.color = canBuy ? Ink : Muted;
        }

        private static string EffectText(CleanupRun run, UpgradeKind kind, int count)
        {
            CleanupUpgrades u = run.Upgrades;
            int level = u.Level(kind);
            return kind switch
            {
                UpgradeKind.Attack =>
                    $"피해 {CleanupNumber.Format(CleanupCombat.BaseDamage(CleanupWeapon.Laser) * (1 + level))} → " +
                    $"{CleanupNumber.Format(CleanupCombat.BaseDamage(CleanupWeapon.Laser) * (1 + level + count))}",
                UpgradeKind.AttackSpeed =>
                    $"발사 간격 {CleanupCombat.ShotInterval(CleanupWeapon.Laser) / (1d + 0.05d * level):0.00}초 → " +
                    $"{CleanupCombat.ShotInterval(CleanupWeapon.Laser) / (1d + 0.05d * (level + count)):0.00}초",
                UpgradeKind.MoveSpeed =>
                    $"이동 속도 {CleanupBalance.FlightSpeed * (1d + 0.06d * level):0.0} → " +
                    $"{CleanupBalance.FlightSpeed * (1d + 0.06d * (level + count)):0.0}",
                _ => $"고철 +{CleanupNumber.Format(level * 10d)}% → +{CleanupNumber.Format((level + (double)count) * 10d)}%"
            };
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

        /// <summary>격자 칸 index번을 가져온다. 모자라면 새로 만든다.</summary>
        private (Button Button, TextMeshProUGUI Label, Image Icon) CopyTile(int index)
        {
            while (copyTiles.Count <= index)
            {
                int tileIndex = copyTiles.Count;
                var tile = AddWeaponTile(copyList, "Copy", 0, 1, -1f, 0f, () => TapCopy(tileIndex), 30f);
                var rect = (RectTransform)tile.Button.transform;
                int column = tileIndex % CopyColumns;
                int row = tileIndex / CopyColumns;
                float top = -2f - row * CopyRowHeight;
                rect.anchorMin = new Vector2((float)column / CopyColumns, 1f);
                rect.anchorMax = new Vector2((float)(column + 1) / CopyColumns, 1f);
                rect.offsetMin = new Vector2(column == 0 ? 16f : 3f, top - CopyRowHeight + 4f);
                rect.offsetMax = new Vector2(column == CopyColumns - 1 ? -16f : -3f, top);
                copyTiles.Add(tile);
            }
            return copyTiles[index];
        }

        private void TapCopy(int index)
        {
            if (index >= copyTileInfo.Count)
                return;
            CleanupWeapon weapon = copyTileInfo[index].Weapon;
            detailWeapon = weapon;
            TapInventory(weapon);
        }

        /// <summary>레벨 글자 색(0부터 센 레벨).</summary>
        private static Color LevelColor(int level) =>
            GradeColors[level >= 11 ? GradeColors.Length - 1 : Mathf.Min(CleanupCombat.TraitTier(level), GradeColors.Length - 2)];

        /// <summary>
        /// 무기 상세 한 줄. 예: "연쇄 방전기 Lv.4 · 피해 ×1.73 · Lv.6 방전이 또 한 번 더 튐".
        /// Lv.9 이상이면 특성 연구 4·5단계 중 다음 단계(연구 탭에서 산다)나 완료를 보여 준다(12-15).
        /// </summary>
        private static string WeaponDetail(CleanupRun run, CleanupWeapon weapon)
        {
            int level = run.LevelOf(weapon);
            string text = $"{CleanupCombat.Name(weapon)} {CleanupCombat.LevelName(level)} · 피해 ×{CleanupCombat.LevelMultiplier(level):0.##}";
            int next = CleanupCombat.NextTraitLevel(level);
            if (next >= 0)
                return text + $" · {CleanupCombat.LevelName(next)} {CleanupCombat.TraitText(weapon, CleanupCombat.TraitTier(next))}";
            int researched = run.Research.TraitResearch(weapon);
            ResearchKind kind = CleanupResearch.TraitOf(weapon);
            return researched >= CleanupResearch.MaxLevel(kind) ? text + " · 특성 연구 완료"
                : text + $" · 연구 {researched + 4}단계 {CleanupCombat.TraitText(weapon, researched + 4)}";
        }

        // 무기 칸 왼쪽 위의 레벨 글자(Lv.N).
        private static TextMeshProUGUI AddGradeBadge(Transform tile)
        {
            RectTransform rect = MakeRect("Grade", tile);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(6f, -2f);
            rect.sizeDelta = new Vector2(60f, 22f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = UiFonts.BoldOutline;
            label.fontSize = 15;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private void PaintGrade(Button tile, CleanupRun run, CleanupWeapon weapon, bool show)
        {
            if (!gradeBadges.TryGetValue(tile, out TextMeshProUGUI badge))
                return;
            badge.gameObject.SetActive(show && weapon != CleanupWeapon.Laser);
            if (!badge.gameObject.activeSelf)
                return;
            int level = run.LevelOf(weapon);
            badge.text = CleanupCombat.LevelName(level);
            badge.color = LevelColor(level);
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

        /// <summary>레벨 글자 색(0부터 센 레벨). 공개 카드도 같은 색을 쓴다.</summary>
        public static Color GradeColor(int level) => LevelColor(level);

        /// <summary>무기 탭 버튼 가운데의 화면 좌표. 공개 카드가 이곳으로 날아간다.</summary>
        public Vector2 WeaponTabScreenPoint()
        {
            foreach (var entry in tabs)
            {
                if (entry.Tab != Tab.Weapon)
                    continue;
                var rect = (RectTransform)entry.Button.transform;
                return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            }
            return new Vector2(Screen.width * 0.5f, 0f);
        }

        /// <summary>
        /// 공개 카드가 무기 탭에 닿았다. 탭 버튼을 반짝이고, 무기 탭이 열려 있으면 그 무기 칸을 키웠다 돌리며,
        /// 닫혀 있으면 무기 탭을 열 때까지 "!"를 단다.
        /// </summary>
        public void WeaponArrived(CleanupWeapon weapon)
        {
            tabFlash = 0f;
            if (activeTab == Tab.Weapon && !collapsed)
            {
                tilePulse = 0f;
                pulseWeapon = weapon;
            }
            else
            {
                weaponNew = true;
            }
            PaintTabs();
        }

        /// <summary>검증용. 무기 탭의 "!" 표시가 켜져 있는가.</summary>
        public bool WeaponTabMarked => weaponNew;

        private void AnimateWeaponArrival(float delta)
        {
            if (tabFlash >= 0f)
            {
                tabFlash += delta;
                if (tabFlash >= TabFlashTime)
                    tabFlash = -1f;
                PaintTabs();
            }
            if (tilePulse < 0f)
                return;
            tilePulse += delta;
            int index = copyTileInfo.FindIndex(info => info.Weapon == pulseWeapon);
            if (index < 0 || index >= copyTiles.Count)
            {
                tilePulse = -1f;
                return;
            }
            Transform tile = copyTiles[index].Button.transform;
            if (tilePulse >= TilePulseTime)
            {
                tilePulse = -1f;
                tile.localScale = Vector3.one;
                return;
            }
            tile.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(tilePulse / TilePulseTime * Mathf.PI));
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

        private static void PlaceTile(RectTransform rect, int column, int columns, float bottom, float top)
        {
            rect.anchorMin = new Vector2((float)column / columns, 1f);
            rect.anchorMax = new Vector2((float)(column + 1) / columns, 1f);
            rect.offsetMin = new Vector2(column == 0 ? 16f : 4f, bottom);
            rect.offsetMax = new Vector2(column == columns - 1 ? -16f : -4f, top);
        }

        private void TapSlot(int slot)
        {
            if (slot == 0)
                return;
            if (selectedWeapon != CleanupWeapon.Laser)
            {
                SwapWeapon(slot, selectedWeapon);
                return;
            }
            selectedSlot = selectedSlot == slot ? 0 : slot;
            RefreshWeaponSlots(lastRun);
        }

        private void TapInventory(CleanupWeapon weapon)
        {
            if (selectedSlot != 0)
            {
                SwapWeapon(selectedSlot, weapon);
                return;
            }
            selectedWeapon = selectedWeapon == weapon ? CleanupWeapon.Laser : weapon;
            RefreshWeaponSlots(lastRun);
        }

        private void SwapWeapon(int slot, CleanupWeapon weapon)
        {
            selectedSlot = 0;
            selectedWeapon = CleanupWeapon.Laser;
            equip(slot, weapon);
            RefreshWeaponSlots(lastRun);
        }

        private void RefreshWeaponSlots(CleanupRun run)
        {
            RefreshWeaponPresets(run);
            for (int slot = 0; slot < weaponSlots.Length; slot++)
            {
                CleanupWeapon weapon = run.WeaponAt(slot);
                bool empty = slot != 0 && weapon == CleanupWeapon.Laser;
                string text = slot == 0 ? "기본 레이저 · 고정" : empty ? $"보조 {slot}\n빈 슬롯" : CleanupCombat.Name(weapon);
                var tile = weaponSlots[slot];
                tile.Button.interactable = slot != 0;
                PaintWeaponTile(tile, text, slot == 0 ? Lilac : slot == selectedSlot ? Mint : Rail,
                    empty ? null : UiArt.WeaponIcon(weapon));
                PaintGrade(tile.Button, run, weapon, !empty);
            }

            // 보유 복제본 격자. 무기 순서, 같은 무기는 높은 레벨부터. 장착한 무기 칸은 보라빛, 고른 무기는 민트.
            copyTileInfo.Clear();
            int total = 0;
            for (int w = 1; w <= CleanupCombat.AuxiliaryCount; w++)
            {
                var weapon = (CleanupWeapon)w;
                for (int level = CleanupCombat.LevelCount - 1; level >= 0; level--)
                {
                    int count = run.Copies(weapon, level);
                    total += count;
                    for (int c = 0; c < count && copyTileInfo.Count < MaxCopyTiles; c++)
                        copyTileInfo.Add((weapon, level));
                }
            }
            for (int i = 0; i < copyTileInfo.Count; i++)
            {
                (CleanupWeapon weapon, int level) = copyTileInfo[i];
                var tile = CopyTile(i);
                tile.Button.gameObject.SetActive(true);
                Color color = weapon == selectedWeapon ? Mint : run.IsEquipped(weapon) ? EquippedTile : Rail;
                PaintWeaponTile(tile, CleanupCombat.LevelName(level), color, UiArt.WeaponIcon(weapon));
                if (color != Mint)
                    tile.Label.color = LevelColor(level);
                tile.Label.fontSize = 13;
            }
            for (int i = copyTileInfo.Count; i < copyTiles.Count; i++)
                copyTiles[i].Button.gameObject.SetActive(false);
            int rows = (copyTileInfo.Count + CopyColumns - 1) / CopyColumns;
            copyList.sizeDelta = new Vector2(0f, rows * CopyRowHeight + 4f);
            ownedLabel.text = total > copyTileInfo.Count ? $"보유 무기  {total}개 (앞 {MaxCopyTiles}개 표시)" : $"보유 무기  {total}개";

            weaponHint.text = WeaponPresetHint(run) ?? (selectedSlot != 0 ? $"보조 {selectedSlot}에 넣을 무기를 골라주세요"
                : selectedWeapon != CleanupWeapon.Laser ? WeaponDetail(run, selectedWeapon)
                : detailWeapon != CleanupWeapon.Laser && run.IsUnlocked(detailWeapon) ? WeaponDetail(run, detailWeapon)
                : copyTileInfo.Count == 0 ? "아직 보조 무기가 없습니다" : "무기를 누르면 레벨과 다음 특성, 슬롯을 누르면 교체");
            // 뽑기는 무기 부품으로 한다(F7, 12-14 개정). 모든 무기를 가진 뒤에는 합성 재료가 되는 복제 뽑기다.
            drawButton.Button.interactable = run.CanDraw;
            string drawText = run.UnlockedCount < CleanupCombat.AuxiliaryCount
                ? $"뽑기  {UiIcons.Parts(run.DrawCost)}" : $"복제 뽑기  {UiIcons.Parts(run.DrawCost)}";
            PaintWeaponTile(drawButton, drawText, run.CanDraw ? Mint : Rail, null);
            PaintWeaponTile(autoButton, $"자동 뽑기 {(run.AutoDraw ? "켜짐" : "꺼짐")}", run.AutoDraw ? Lilac : Rail, null);
            PaintWeaponTile(mergeToggle, $"자동 합성 {(run.AutoMerge ? "켜짐" : "꺼짐")}", run.AutoMerge ? Lilac : Rail, null);
            int mergeable = run.MergeableCount;
            mergeButton.Button.gameObject.SetActive(!run.AutoMerge && mergeable > 0);
            // 직접 합성 버튼이 보이면 상세 줄을 그만큼 줄인다.
            weaponHint.rectTransform.offsetMax = new Vector2(mergeButton.Button.gameObject.activeSelf ? -150f : -16f,
                weaponHint.rectTransform.offsetMax.y);
            PaintWeaponTile(mergeButton, $"합성하기 ({mergeable})", Mint, null);
            mergeButton.Label.fontSize = 14;
        }

        /// <summary>
        /// 칸 색·이름·그림을 바꾼다. 그림이 있으면 그림 아래에 작은 이름을, 없으면(빈 슬롯, 뽑기 버튼) 이름을 가운데에 크게 쓴다.
        /// </summary>
        private static void PaintWeaponTile((Button Button, TextMeshProUGUI Label, Image Icon) tile, string text, Color color, Sprite icon)
        {
            ((Image)tile.Button.targetGraphic).color = color;
            tile.Label.text = text;
            tile.Label.color = color == Rail ? Color.white : Ink;
            bool showIcon = tile.Icon && icon;
            if (tile.Icon)
            {
                tile.Icon.enabled = showIcon;
                tile.Icon.sprite = icon;
            }
            RectTransform label = tile.Label.rectTransform;
            if (showIcon)
            {
                tile.Label.fontSize = 12;
                label.anchorMin = new Vector2(0f, 0f);
                label.anchorMax = new Vector2(1f, 0f);
                label.offsetMin = new Vector2(2f, 3f);
                label.offsetMax = new Vector2(-2f, 19f);
            }
            else
            {
                tile.Label.fontSize = 15;
                label.anchorMin = new Vector2(0f, 0.5f);
                label.anchorMax = new Vector2(1f, 0.5f);
                label.offsetMin = new Vector2(4f, -20f);
                label.offsetMax = new Vector2(-4f, 20f);
            }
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

        // ---------- 임무(11-29) ----------
        // 화면 오른쪽 위 임무 버튼(받을 보상 수 표시)과 스크롤 목록 창. 창이 열려 있어도 게임은 진행된다.
        private const float MissionRowHeight = 74f;
        private Button missionButton;
        private GameObject missionBadge;
        private TextMeshProUGUI missionBadgeLabel;
        private GameObject missionOverlay;
        private RectTransform missionList;
        private ScrollRect missionScroll;
        private UnityAction<bool, int> claimMission;
        private Button claimAllButton;
        private TextMeshProUGUI claimAllLabel;

        /// <summary>모두 받기(탭). 받은 보상을 합친 글을 돌려준다. 받은 것이 없으면 null.</summary>
        public System.Func<MissionTab, string> ClaimAllRequested;
        private int missionClaimable;
        private float missionPulse = -1f;
        private RectTransform missionFloat;
        private TextMeshProUGUI missionFloatLabel;
        private float missionFloatAge = -1f;
        private readonly System.Collections.Generic.List<(RectTransform Row, TextMeshProUGUI Title, TextMeshProUGUI Progress,
            RectTransform Fill, Image RewardIcon, TextMeshProUGUI Reward, Button Claim, TextMeshProUGUI ClaimLabel)> missionRows = new();
        private readonly System.Collections.Generic.List<MissionView> missionViews = new();

        public bool IsMissionOpen => missionOverlay && missionOverlay.activeSelf;
        /// <summary>검증용. 아이콘에 표시한 받을 수 있는 임무 수.</summary>
        public int MissionBadgeCount => missionClaimable;

        // ---------- 보스 체력 바(11-30) ----------
        // 카메라가 로봇만 따라가 보스가 화면 끝이나 상단 HUD 뒤에 걸려도 읽히도록, 보스 이름·체력을 HUD에 고정한다
        // (AND-002·AND-005). 상단 HUD 바로 아래, 오른쪽 임무 버튼을 피한 폭에 둔다.
        private static readonly Color BossFill = new(1f, 0.4f, 0.38f);
        private static readonly Color BossShield = new(0.45f, 0.85f, 1f);
        private static readonly Color BossHeal = new(0.34f, 0.95f, 0.55f);
        private RectTransform bossBar;
        private RectTransform bossFill;
        private Image bossFillImage;
        private TextMeshProUGUI bossName;
        private TextMeshProUGUI bossPercent;
        private bool bossShield;
        private bool bossHealing;
        private float bossAge;

        private void BuildBossBar()
        {
            bossBar = AddFrame("Boss bar", safeAreaRoot);
            StretchRow(bossBar, 1f, -BossBarBottom, -118f, 14f);
            bossBar.offsetMax = new Vector2(-76f, -118f);
            bossName = AddLabel(bossBar, "", 18, Color.white, TextAlignmentOptions.Left, 1f, -28f, -4f, bold: true);
            bossName.font = UiFonts.BoldOutline;
            bossPercent = AddLabel(bossBar, "", 16, Short, TextAlignmentOptions.Right, 1f, -28f, -4f, bold: true);
            RectTransform rail = AddPanel("Boss rail", bossBar, UiArt.BarRail ? Color.white : Rail, UiArt.BarRail);
            StretchRow(rail, 1f, -44f, -32f, 16f);
            bossFill = AddPanel("Boss fill", rail, BossFill, UiArt.BarFill);
            bossFillImage = bossFill.GetComponent<Image>();
            bossFill.anchorMin = Vector2.zero;
            bossFill.anchorMax = Vector2.one;
            bossFill.offsetMin = bossFill.offsetMax = Vector2.zero;
            bossBar.gameObject.SetActive(false);
        }

        /// <summary>보스 스테이지에 들어설 때 이름과 함께 보스 체력 바를 켠다.</summary>
        public void ShowBossBar(string name)
        {
            bossName.text = name;
            bossShield = bossHealing = false;
            bossBar.gameObject.SetActive(true);
            SetBossHealth(1d);
        }

        /// <summary>보스가 사라지면(격파, 스테이지 전환) 끈다.</summary>
        public void HideBossBar() => bossBar.gameObject.SetActive(false);

        public bool BossBarShowing => bossBar && bossBar.gameObject.activeSelf;

        /// <summary>남은 체력 비율(0~1).</summary>
        public void SetBossHealth(double ratio)
        {
            float value = Mathf.Clamp01((float)ratio);
            bossFill.anchorMax = new Vector2(value, 1f);
            // 0%로 보이지만 살아 있을 때는 1%로 올려 적는다.
            int percent = value <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(value * 100f), 1, 100);
            bossPercent.text = $"{percent}%";
        }

        /// <summary>보호막(정거장)·회복(화물선) 상태. 체력 바 색으로 보여 준다.</summary>
        public void SetBossState(bool shield, bool healing)
        {
            bossShield = shield;
            bossHealing = healing;
        }

        private void AnimateBossBar(float delta)
        {
            if (!BossBarShowing)
                return;
            bossAge += delta;
            Color color = bossShield ? BossShield
                : bossHealing ? Color.Lerp(BossFill, BossHeal, 0.5f + 0.5f * Mathf.Sin(bossAge * 9f))
                : BossFill;
            bossFillImage.color = color;
            bossPercent.color = bossShield ? BossShield : Short;
        }

        private void BuildMissionButton(UnityAction<bool, int> onClaim)
        {
            claimMission = onClaim;
            (Button button, _) = AddButton(safeAreaRoot, "Mission button", Rail, OpenMissions);
            missionButton = button;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(54f, 54f);
            rect.anchoredPosition = new Vector2(-14f, -120f);
            RectTransform icon = MakeRect("Mission icon", rect);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(40f, 40f);
            Image iconImage = icon.gameObject.AddComponent<Image>();
            iconImage.sprite = UiArt.IconMission;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            if (!UiArt.IconMission)
                AddLabel(rect, "임무", 15, Color.white, TextAlignmentOptions.Center, 0.5f, -12f, 12f, bold: true);

            // 받을 보상 수(빨간 점).
            RectTransform badge = AddPanel("Mission badge", rect, Short, UiArt.Button);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 1f);
            badge.sizeDelta = new Vector2(24f, 22f);
            badge.anchoredPosition = new Vector2(6f, 6f);
            missionBadge = badge.gameObject;
            missionBadgeLabel = AddLabel(badge, "", 14, Color.white, TextAlignmentOptions.Center, 0.5f, -11f, 11f, bold: true);
            missionBadgeLabel.rectTransform.offsetMin = new Vector2(0f, -11f);
            missionBadgeLabel.rectTransform.offsetMax = new Vector2(0f, 11f);
            missionBadge.SetActive(false);
        }

        private void BuildMissionWindow()
        {
            RectTransform dim = Overlay("Mission overlay", 0.55f);
            missionOverlay = dim.gameObject;
            // 바깥(어두운 곳)을 눌러도 닫힌다.
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseMissions);

            RectTransform window = AddFrame("Mission window", dim);
            StretchRow(window, 0.5f, -310f, 300f, 20f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "임무", 23, Color.white, TextAlignmentOptions.Left, 1f, -54f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close missions", Rail, CloseMissions);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            // 보고 있는 탭의 받을 것을 한 번에 받는다(12-15).
            (claimAllButton, _) = AddButton(window, "Claim all missions", Mint, ClaimAllInTab);
            var claimAllRect = (RectTransform)claimAllButton.transform;
            claimAllRect.anchorMin = claimAllRect.anchorMax = claimAllRect.pivot = new Vector2(1f, 1f);
            claimAllRect.sizeDelta = new Vector2(104f, 36f);
            claimAllRect.anchoredPosition = new Vector2(-92f, -14f);
            claimAllLabel = AddLabel(claimAllRect, "모두 받기", 16, Ink, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);

            // 일일 | 주간 | 성장(안내·반복) 탭(12-14 2단계).
            BuildMissionTabs(window);
            RectTransform viewport = MakeRect("Mission viewport", window);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 14f);
            viewport.offsetMax = new Vector2(0f, -108f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            missionList = MakeRect("Mission list", viewport);
            missionList.anchorMin = new Vector2(0f, 1f);
            missionList.anchorMax = Vector2.one;
            missionList.pivot = new Vector2(0.5f, 1f);
            missionList.anchoredPosition = Vector2.zero;
            missionScroll = viewport.gameObject.AddComponent<ScrollRect>();
            missionScroll.viewport = viewport;
            missionScroll.content = missionList;
            missionScroll.horizontal = false;
            missionScroll.movementType = ScrollRect.MovementType.Elastic;
            missionScroll.scrollSensitivity = 20f;
            BuildDailyPages(viewport);

            // 받기 때 떠오르는 "+N 칩/부품".
            missionFloat = MakeRect("Mission reward float", window);
            missionFloat.anchorMin = missionFloat.anchorMax = new Vector2(0.5f, 0.5f);
            missionFloat.sizeDelta = new Vector2(260f, 40f);
            missionFloatLabel = missionFloat.gameObject.AddComponent<TextMeshProUGUI>();
            missionFloatLabel.font = UiFonts.BoldOutline;
            missionFloatLabel.fontSize = 26;
            if (UiIcons.Asset)
                missionFloatLabel.spriteAsset = UiIcons.Asset;
            missionFloatLabel.alignment = TextAlignmentOptions.Center;
            missionFloatLabel.textWrappingMode = TextWrappingModes.NoWrap;
            missionFloatLabel.raycastTarget = false;
            missionFloat.gameObject.SetActive(false);
            missionOverlay.SetActive(false);
        }

        private (RectTransform Row, TextMeshProUGUI Title, TextMeshProUGUI Progress, RectTransform Fill, Image RewardIcon,
            TextMeshProUGUI Reward, Button Claim, TextMeshProUGUI ClaimLabel) MissionRow(int index)
        {
            while (missionRows.Count <= index)
            {
                int rowIndex = missionRows.Count;
                RectTransform row = AddPanel("Mission row", missionList, Rail, UiArt.Button);
                float top = -4f - rowIndex * MissionRowHeight;
                StretchRow(row, 1f, top - MissionRowHeight + 6f, top, 14f);
                TextMeshProUGUI title = AddLabel(row, "", 16, Color.white, TextAlignmentOptions.Left, 1f, -32f, -8f, bold: true);
                title.rectTransform.offsetMax = new Vector2(-170f, title.rectTransform.offsetMax.y);
                title.rectTransform.offsetMin = new Vector2(14f, title.rectTransform.offsetMin.y);
                TextMeshProUGUI progress = AddLabel(row, "", 13, Muted, TextAlignmentOptions.Left, 1f, -50f, -32f);
                progress.rectTransform.offsetMax = new Vector2(-170f, progress.rectTransform.offsetMax.y);
                progress.rectTransform.offsetMin = new Vector2(14f, progress.rectTransform.offsetMin.y);
                // 진행 바.
                RectTransform bar = AddPanel("Mission bar", row, new Color(0.05f, 0.09f, 0.13f, 0.9f));
                bar.anchorMin = new Vector2(0f, 0f);
                bar.anchorMax = new Vector2(1f, 0f);
                bar.offsetMin = new Vector2(14f, 9f);
                bar.offsetMax = new Vector2(-170f, 15f);
                RectTransform fill = AddPanel("Mission bar fill", bar, Mint);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                // 보상(아이콘과 수).
                RectTransform rewardIcon = MakeRect("Mission reward icon", row);
                rewardIcon.anchorMin = rewardIcon.anchorMax = new Vector2(1f, 0.5f);
                rewardIcon.pivot = new Vector2(1f, 0.5f);
                rewardIcon.sizeDelta = new Vector2(26f, 26f);
                rewardIcon.anchoredPosition = new Vector2(-132f, 0f);
                Image icon = rewardIcon.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                TextMeshProUGUI reward = AddLabel(row, "", 16, Color.white, TextAlignmentOptions.Left, 0.5f, -12f, 12f, bold: true);
                reward.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                reward.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                reward.rectTransform.offsetMin = new Vector2(-128f, -12f);
                reward.rectTransform.offsetMax = new Vector2(-96f, 12f);
                // 받기 버튼.
                (Button claim, _) = AddButton(row, "Mission claim", Mint, () => ClaimMissionRow(rowIndex));
                var claimRect = (RectTransform)claim.transform;
                claimRect.anchorMin = claimRect.anchorMax = claimRect.pivot = new Vector2(1f, 0.5f);
                claimRect.sizeDelta = new Vector2(84f, 42f);
                claimRect.anchoredPosition = new Vector2(-10f, 0f);
                TextMeshProUGUI claimLabel = AddLabel(claimRect, "", 16, Ink, TextAlignmentOptions.Center, 0.5f, -21f, 21f, bold: true);
                claimLabel.rectTransform.offsetMin = new Vector2(2f, -21f);
                claimLabel.rectTransform.offsetMax = new Vector2(-2f, 21f);
                missionRows.Add((row, title, progress, fill, icon, reward, claim, claimLabel));
            }
            return missionRows[index];
        }

        private void OpenMissions()
        {
            if (!missionOverlay || lastRun == null)
                return;
            missionOverlay.SetActive(true);
            // 받을 것이 있는 탭을 먼저(일일 → 주간 → 성장), 없으면 일일.
            CleanupRun run = lastRun;
            SelectMissionTab(run.Daily.ClaimableCount(false) > 0 ? MissionTab.Daily
                : run.Daily.ClaimableCount(true) > 0 ? MissionTab.Weekly
                : run.Missions.ClaimableCount(run) > 0 ? MissionTab.Growth
                : run.Achievements.ClaimableCount(run) > 0 ? MissionTab.Achievement : MissionTab.Daily);
        }

        public void CloseMissions()
        {
            if (missionOverlay)
                missionOverlay.SetActive(false);
        }

        /// <summary>모두 받기. 받은 보상을 합친 글을 버튼 아래에 띄운다.</summary>
        private void ClaimAllInTab()
        {
            string text = ClaimAllRequested?.Invoke(missionTab);
            if (!string.IsNullOrEmpty(text))
                ShowMissionFloat(claimAllButton.transform.position + new Vector3(0f, -110f * claimAllButton.transform.lossyScale.y, 0f), text, Gold);
        }

        /// <summary>테스트용: 모두 받기 버튼을 누른다.</summary>
        public void ClaimAllMissions() => ClaimAllInTab();

        /// <summary>테스트용: 모두 받기 버튼을 누를 수 있는가.</summary>
        public bool CanClaimAllMissions => claimAllButton && claimAllButton.interactable;

        private void ClaimMissionRow(int index)
        {
            if (missionTab == MissionTab.Achievement)
            {
                ClaimAchievementRow(index);
                return;
            }
            if (index >= missionViews.Count || missionViews[index].State != MissionState.Claimable)
                return;
            MissionView view = missionViews[index];
            claimMission?.Invoke(view.Repeat, view.Index);
            // 받은 줄 위에서 "+N 칩/부품"이 떠오른다.
            ShowMissionFloat(missionRows[index].Claim.transform.position,
                view.Reward == MissionReward.Chips ? UiIcons.Chips(view.Amount, true) : UiIcons.Parts(view.Amount, true),
                view.Reward == MissionReward.Chips ? Violet : PartsColor);
        }

        /// <summary>임무 창에서 받은 보상 글을 받은 자리 위에 띄운다(여러 줄 가능).</summary>
        private void ShowMissionFloat(Vector3 world, string text, Color color)
        {
            missionFloat.position = world;
            missionFloatLabel.text = text;
            missionFloatLabel.color = color;
            missionFloatAge = 0f;
            missionFloat.gameObject.SetActive(true);
        }

        /// <summary>아이콘의 받을 수 있는 임무 수를 바꾸고, 창이 열려 있으면 목록을 다시 그린다.</summary>
        private void RefreshMissions(CleanupRun run)
        {
            int claimable = run.Missions.ClaimableCount(run) + run.Achievements.ClaimableCount(run) + run.Daily.ClaimableCount(false) + run.Daily.ClaimableCount(true);
            if (claimable > missionClaimable)
                missionPulse = 0f;
            missionClaimable = claimable;
            missionBadge.SetActive(claimable > 0);
            missionBadgeLabel.text = claimable.ToString();
            if (!IsMissionOpen)
                return;
            if (missionTab is MissionTab.Daily or MissionTab.Weekly)
            {
                RefreshDaily(run);
                return;
            }
            if (missionTab == MissionTab.Achievement)
            {
                RefreshAchievements(run);
                return;
            }
            PaintMissionTabs(run);

            missionViews.Clear();
            missionViews.AddRange(run.Missions.Build(run));
            for (int i = 0; i < missionViews.Count; i++)
            {
                MissionView view = missionViews[i];
                var row = MissionRow(i);
                row.Row.gameObject.SetActive(true);
                bool done = view.State == MissionState.Done;
                bool ready = view.State == MissionState.Claimable;
                ((Image)row.Row.GetComponent<Image>()).color = ready ? new Color(0.17f, 0.32f, 0.33f) : done ? new Color(0.1f, 0.15f, 0.2f) : Rail;
                row.Title.text = view.Repeat ? $"{view.Title}  <size=12><color=#A8C7DE>반복</color></size>" : view.Title;
                row.Title.color = done ? Muted : Color.white;
                row.Progress.text = done ? "완료" : view.ProgressText;
                row.Fill.anchorMax = new Vector2(Mathf.Clamp01((float)view.Ratio), 1f);
                ((Image)row.Fill.GetComponent<Image>()).color = ready ? Gold : Mint;
                row.RewardIcon.sprite = view.Reward == MissionReward.Chips ? UiArt.IconChip : UiArt.IconParts;
                row.RewardIcon.enabled = row.RewardIcon.sprite;
                row.Reward.text = CleanupNumber.Format(view.Amount);
                row.Reward.color = view.Reward == MissionReward.Chips ? Violet : PartsColor;
                row.Claim.interactable = ready;
                ((Image)row.Claim.targetGraphic).color = ready ? Mint : Rail;
                row.ClaimLabel.text = ready ? "받기" : done ? "완료" : "진행 중";
                row.ClaimLabel.color = ready ? Ink : Muted;
                row.ClaimLabel.fontSize = ready ? 17 : 14;
            }
            for (int i = missionViews.Count; i < missionRows.Count; i++)
                missionRows[i].Row.gameObject.SetActive(false);
            missionList.sizeDelta = new Vector2(0f, missionViews.Count * MissionRowHeight + 8f);
        }

        private void AnimateMissions(float delta)
        {
            if (missionButton)
            {
                Transform button = missionButton.transform;
                if (missionPulse >= 0f)
                {
                    missionPulse += delta;
                    if (missionPulse > 1.2f)
                        missionPulse = -1f;
                }
                // 받을 보상이 있으면 아이콘이 천천히 숨쉬고, 새로 생기면 크게 한 번 튄다.
                float breathe = missionClaimable > 0 ? 0.04f * Mathf.Sin(Time.unscaledTime * 4f) : 0f;
                float pop = missionPulse >= 0f ? 0.25f * Mathf.Sin(Mathf.Clamp01(missionPulse / 0.4f) * Mathf.PI) : 0f;
                button.localScale = Vector3.one * (1f + breathe + pop);
            }
            if (missionFloatAge < 0f)
                return;
            missionFloatAge += delta;
            const float life = 0.9f;
            if (missionFloatAge >= life)
            {
                missionFloatAge = -1f;
                missionFloat.gameObject.SetActive(false);
                return;
            }
            float t = missionFloatAge / life;
            missionFloat.anchoredPosition += new Vector2(0f, 60f * delta / life);
            Color color = missionFloatLabel.color;
            color.a = 1f - t * t;
            missionFloatLabel.color = color;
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
