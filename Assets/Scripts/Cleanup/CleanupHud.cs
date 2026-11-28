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
    /// 같은 탭을 다시 누르면 패널이 접힌다. 화면에 보이는 글자는 메이플스토리 TextMeshPro 폰트를 쓴다(AGENTS.md 5번).
    /// </summary>
    internal sealed class CleanupHud
    {
        private enum Tab { Upgrade, Weapon, Research }

        private static readonly Color Panel = new(0.058f, 0.103f, 0.16f, 0.96f);
        private static readonly Color Rail = new(0.14f, 0.23f, 0.31f);
        private static readonly Color Mint = new(0.43f, 1f, 0.85f);
        private static readonly Color Lilac = new(0.75f, 0.66f, 1f);
        private static readonly Color Amber = new(1f, 0.74f, 0.38f);
        private static readonly Color Muted = new(0.66f, 0.78f, 0.87f);
        private static readonly Color Ink = new(0.035f, 0.12f, 0.14f);
        private static readonly Color Gold = new(1f, 0.84f, 0.42f);
        private static readonly Color Short = new(1f, 0.55f, 0.6f);
        private const float IconSize = 34f;
        private const float ExpandedHeight = 372f;
        private const float CollapsedHeight = 68f;
        private const float StripDuration = 1.3f;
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
        private readonly GameObject[] tabContents = new GameObject[3];
        private readonly (Button Button, TextMeshProUGUI Label)[] buyModes = new (Button, TextMeshProUGUI)[3];
        private readonly (UpgradeKind Kind, TextMeshProUGUI Title, TextMeshProUGUI Effect, Button Button, TextMeshProUGUI Price)[] upgrades;
        private readonly (Button Button, TextMeshProUGUI Label)[] weaponSlots = new (Button, TextMeshProUGUI)[CleanupCombat.SlotCount];
        private readonly (Button Button, TextMeshProUGUI Label)[] inventory = new (Button, TextMeshProUGUI)[CleanupCombat.AuxiliaryCount];
        private readonly TextMeshProUGUI weaponHint;
        private readonly (Button Button, TextMeshProUGUI Label) drawButton;
        private readonly (Button Button, TextMeshProUGUI Label) autoButton;
        private readonly UnityAction<int, CleanupWeapon> equip;
        private int selectedSlot;
        private CleanupWeapon selectedWeapon;
        private readonly CanvasGroup strip;
        private readonly TextMeshProUGUI stripLabel;
        private readonly GameObject returnOverlay;
        private readonly TextMeshProUGUI returnStage;
        private readonly TextMeshProUGUI returnDebris;
        private readonly TextMeshProUGUI returnScrap;
        private readonly TextMeshProUGUI returnWeapons;
        private double awayDrawScrap;
        private int awayWeapons;
        private int awayDebris;
        private double awayScrap;
        private string awayFrom;
        private Tab activeTab = Tab.Upgrade;
        private bool collapsed;
        private int buyMode;
        private float stripTime;
        private CleanupRun lastRun;
        private bool lastStalled;
        private Rect safeArea;
        private Vector2Int screenSize;

        public CleanupHud(Transform parent, UnityAction<UpgradeKind> onBuy, UnityAction<int, CleanupWeapon> onEquip,
            UnityAction onDraw, UnityAction onToggleAuto)
        {
            equip = onEquip;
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

            // 상단 HUD. 챕터·스테이지, 고철, 청소 진행 문구와 진행 바.
            RectTransform top = AddFrame("Stage HUD", safeAreaRoot);
            topFrame = top;
            StretchRow(top, 1f, -112f, -12f, 14f);
            stage = AddLabel(top, "", 26, Color.white, TextAlignmentOptions.Left, 1f, -44f, -12f, bold: true);
            scrap = AddLabel(top, "", 25, Mint, TextAlignmentOptions.Right, 1f, -44f, -12f, bold: true);
            scrapIcon = AddIcon(top, UiArt.IconScrap, new Vector2(1f, 1f), new Vector2(-16f, -28f));
            progress = AddLabel(top, "", 17, Color.white, TextAlignmentOptions.Left, 1f, -72f, -48f);
            RectTransform progressRail = AddPanel("Progress rail", top, UiArt.BarRail ? Color.white : Rail, UiArt.BarRail);
            StretchRow(progressRail, 1f, -93f, -81f, 16f);
            progressFill = AddPanel("Progress fill", progressRail, Mint, UiArt.BarFill);
            progressFill.anchorMin = Vector2.zero;
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;

            // 스테이지 완료 띠. 잠깐 떴다 사라진다.
            RectTransform stripRect = AddFrame("Stage clear strip", safeAreaRoot);
            stripRect.anchorMin = stripRect.anchorMax = new Vector2(0.5f, 0.7f);
            stripRect.sizeDelta = new Vector2(300f, 58f);
            strip = stripRect.gameObject.AddComponent<CanvasGroup>();
            strip.blocksRaycasts = false;
            stripLabel = AddLabel(stripRect, "", 26, Gold, TextAlignmentOptions.Center, 0.5f, -26f, 26f, bold: true);
            stripLabel.font = UiFonts.BoldOutline;
            strip.alpha = 0f;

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
                AddTab(panel, Tab.Research, "연구", 2)
            };

            tabContents[(int)Tab.Upgrade] = BuildUpgradeTab(onBuy, out upgrades);
            tabContents[(int)Tab.Weapon] = BuildWeaponTab(onDraw, onToggleAuto, out weaponHint, out drawButton, out autoButton);
            tabContents[(int)Tab.Research] = BuildResearchTab();

            // 오프라인 복귀 요약.
            RectTransform overlay = AddPanel("Offline summary overlay", safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, 0.78f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().raycastTarget = true;
            returnOverlay = overlay.gameObject;

            RectTransform summary = AddFrame("Offline summary", overlay);
            StretchRow(summary, 0.5f, -168f, 168f, 32f);
            AddLabel(summary, "자리를 비운 동안", 23, Color.white, TextAlignmentOptions.Center, 1f, -56f, -15f, bold: true);
            returnStage = AddLabel(summary, "", 19, Color.white, TextAlignmentOptions.Center, 1f, -92f, -62f);
            returnDebris = AddLabel(summary, "", 19, Muted, TextAlignmentOptions.Center, 1f, -122f, -94f);
            returnScrap = AddLabel(summary, "", 24, Mint, TextAlignmentOptions.Center, 1f, -160f, -124f, bold: true);
            returnWeapons = AddLabel(summary, "", 15, Lilac, TextAlignmentOptions.Center, 1f, -248f, -163f);
            returnWeapons.textWrappingMode = TextWrappingModes.Normal;
            (Button continueButton, _) = AddButton(summary, "Continue", Mint, () =>
            {
                awayDebris = 0;
                awayScrap = 0d;
                awayDrawScrap = 0d;
                awayWeapons = 0;
                awayFrom = null;
                returnOverlay.SetActive(false);
            });
            StretchRow((RectTransform)continueButton.transform, 0f, 15f, 71f, 20f);
            AddLabel(continueButton.transform, "계속하기", 22, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
            returnOverlay.SetActive(false);

            ShowTab(Tab.Upgrade);
            UpdateSafeArea();
        }

        public bool IsReturnSummaryOpen => returnOverlay.activeSelf;

        /// <summary>상단 HUD와 하단 패널이 가리는 화면 비율(아래, 위). 카메라가 보이는 영역 가운데에 로봇을 둘 때 쓴다.</summary>
        public (float Bottom, float Top) ObscuredFractions()
        {
            float height = Screen.height;
            if (height <= 0f)
                return (0f, 0f);
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float bottom = Mathf.Clamp01(corners[1].y / height);
            topFrame.GetWorldCorners(corners);
            float top = Mathf.Clamp01((height - corners[0].y) / height);
            return (bottom, top);
        }

        /// <summary>선택한 한 번에 구매할 레벨 수. 0이면 최대.</summary>
        public int BuyCount => BuyCounts[buyMode];

        public void ShowReturnSummary(int debris, double earnedScrap, double spentScrap, int acquiredWeapons,
            string fromStage, string toStage, bool capped)
        {
            awayDebris += debris;
            awayScrap += earnedScrap;
            awayDrawScrap += spentScrap;
            awayWeapons |= acquiredWeapons;
            awayFrom ??= fromStage;
            returnStage.text = awayFrom == toStage ? $"스테이지 {toStage}" : $"스테이지 {awayFrom} → {toStage}";
            returnDebris.text = capped ? $"청소한 잔해 {awayDebris}   (최대 30분 정산)" : $"청소한 잔해 {awayDebris}";
            returnScrap.text = $"+{CleanupNumber.Format(awayScrap)} 고철";
            string acquired = "";
            for (int i = 1; i <= CleanupCombat.AuxiliaryCount; i++)
            {
                if ((awayWeapons & (1 << i)) == 0)
                    continue;
                if (acquired.Length > 0)
                    acquired += " · ";
                acquired += CleanupCombat.Name((CleanupWeapon)i);
            }
            returnWeapons.text = awayWeapons == 0 ? "" : $"뽑기에 쓴 고철 {CleanupNumber.Format(awayDrawScrap)}\n{acquired}";
            returnOverlay.SetActive(true);
        }

        public void ShowStageClear(string stageName)
        {
            stripLabel.text = $"{stageName} 완료!";
            stripTime = StripDuration;
            strip.alpha = 1f;
        }

        /// <summary>매 프레임 호출. 스테이지 완료 띠를 사라지게 한다.</summary>
        public void Tick(float delta)
        {
            if (stripTime <= 0f)
                return;
            stripTime -= delta;
            strip.alpha = Mathf.Clamp01(stripTime / 0.35f);
        }

        public void Refresh(CleanupRun run, bool stalled = false)
        {
            lastRun = run;
            lastStalled = stalled;
            StageInfo info = run.Info;
            stage.text = $"<size=16><color=#A8C7DE>챕터 {info.Chapter}</color></size>  {info.Name}";
            scrap.text = CleanupNumber.Format(run.Scrap);
            if (scrapIcon)
                scrapIcon.anchoredPosition = new Vector2(-16f - scrap.preferredWidth - 6f, scrapIcon.anchoredPosition.y);
            string count = $"{run.ClearedDebris} / {run.TotalDebris}";
            progress.text = stalled ? $"경로 없음  {count}" : $"청소  {count}";
            progressFill.anchorMax = new Vector2(run.TotalDebris > 0 ? (float)run.ClearedDebris / run.TotalDebris : 0f, 1f);

            for (int i = 0; i < buyModes.Length; i++)
            {
                ((Image)buyModes[i].Button.targetGraphic).color = i == buyMode ? Mint : Rail;
                buyModes[i].Label.color = i == buyMode ? Ink : Muted;
            }
            foreach (var row in upgrades)
                RefreshUpgradeRow(run, row, stalled);

            RefreshWeaponSlots(run);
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

            row.Title.text = $"{UpgradeName(row.Kind)}  <size=14><color=#A8C7DE>Lv {level}</color></size>";
            row.Effect.text = EffectText(run, row.Kind, count);
            row.Price.text = canBuy
                ? $"+{count} 레벨\n고철 {CleanupNumber.Format(cost)}"
                : $"+{count} 레벨\n<color=#FF8C99>부족 {CleanupNumber.Format(cost - run.Scrap)}</color>";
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
                _ => $"고철 +{level * 10}% → +{(level + count) * 10}%"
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
                buyModes[i] = (button, AddLabel(rect, BuyLabels[i], 15, Muted, TextAlignmentOptions.Center, 0.5f, -15f, 15f, bold: true));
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

        private GameObject BuildWeaponTab(UnityAction onDraw, UnityAction onToggle,
            out TextMeshProUGUI hint, out (Button, TextMeshProUGUI) draw, out (Button, TextMeshProUGUI) toggle)
        {
            RectTransform content = TabContent("Weapon tab");
            AddLabel(content, "장착 중", 17, Color.white, TextAlignmentOptions.Left, 1f, -27f, -2f, bold: true);
            for (int i = 0; i < weaponSlots.Length; i++)
            {
                int slot = i;
                weaponSlots[i] = AddWeaponTile(content, $"Slot {i}", i, 3, -79f, -32f, () => TapSlot(slot));
            }
            AddLabel(content, "미장착 무기", 17, Color.white, TextAlignmentOptions.Left, 1f, -112f, -85f, bold: true);
            for (int i = 0; i < inventory.Length; i++)
            {
                var weapon = (CleanupWeapon)(i + 1);
                inventory[i] = AddWeaponTile(content, CleanupCombat.Name(weapon), i % 3, 3,
                    -157f - i / 3 * 44f, -118f - i / 3 * 44f, () => TapInventory(weapon));
            }
            hint = AddLabel(content, "", 14, Muted, TextAlignmentOptions.Left, 1f, -234f, -205f);
            draw = AddWeaponTile(content, "Draw weapon", 0, 2, -288f, -240f, onDraw);
            toggle = AddWeaponTile(content, "Toggle automatic draws", 1, 2, -288f, -240f, onToggle);
            return content.gameObject;
        }

        private GameObject BuildResearchTab()
        {
            RectTransform content = TabContent("Research tab");
            AddLabel(content, "연구는 기지 귀환과 함께 열립니다", 18, Muted, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            return content.gameObject;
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
            rect.anchorMin = new Vector2(column / 3f, 1f);
            rect.anchorMax = new Vector2((column + 1) / 3f, 1f);
            rect.offsetMin = new Vector2(column == 0 ? 12f : 4f, -54f);
            rect.offsetMax = new Vector2(column == 2 ? -12f : -4f, -10f);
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
            panel.offsetMax = new Vector2(-14f, 12f + (collapsed ? CollapsedHeight : ExpandedHeight));
            for (int i = 0; i < tabContents.Length; i++)
                tabContents[i].SetActive(!collapsed && i == (int)tab);
            foreach (var entry in tabs)
            {
                bool selected = entry.Tab == tab && !collapsed;
                ((Image)entry.Button.targetGraphic).color = selected ? Mint : Rail;
                entry.Label.color = selected ? Ink : Muted;
                entry.Label.text = TabText(entry.Tab);
            }
        }

        private static string TabText(Tab tab) => tab switch
        {
            Tab.Upgrade => "강화",
            Tab.Weapon => "무기",
            _ => "연구"
        };

        private static (Button Button, TextMeshProUGUI Label) AddWeaponTile(
            Transform parent, string name, int column, int columns, float bottom, float top, UnityAction onTap)
        {
            (Button button, _) = AddButton(parent, name, Rail, onTap);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2((float)column / columns, 1f);
            rect.anchorMax = new Vector2((float)(column + 1) / columns, 1f);
            rect.offsetMin = new Vector2(column == 0 ? 16f : 4f, bottom);
            rect.offsetMax = new Vector2(column == columns - 1 ? -16f : -4f, top);
            TextMeshProUGUI label = AddLabel(rect, "", 15, Muted, TextAlignmentOptions.Center, 0.5f,
                -20f, 20f, bold: true);
            label.rectTransform.offsetMin = new Vector2(4f, label.rectTransform.offsetMin.y);
            label.rectTransform.offsetMax = new Vector2(-4f, label.rectTransform.offsetMax.y);
            return (button, label);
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
            for (int slot = 0; slot < weaponSlots.Length; slot++)
            {
                CleanupWeapon weapon = run.WeaponAt(slot);
                string text = slot == 0 ? "기본 레이저\n고정" : weapon == CleanupWeapon.Laser
                    ? $"보조 {slot}\n빈 슬롯" : CleanupCombat.Name(weapon);
                var tile = weaponSlots[slot];
                tile.Button.interactable = slot != 0;
                PaintWeaponTile(tile, text, slot == 0 ? Lilac : slot == selectedSlot ? Mint : Rail);
            }

            int slotIndex = 0;
            for (int i = 0; i < inventory.Length; i++)
            {
                CleanupWeapon weapon = (CleanupWeapon)(i + 1);
                var tile = inventory[i];
                bool visible = run.IsUnlocked(weapon) && !run.IsEquipped(weapon);
                tile.Button.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                var rect = (RectTransform)tile.Button.transform;
                int column = slotIndex % 3;
                int row = slotIndex / 3;
                rect.anchorMin = new Vector2(column / 3f, 1f);
                rect.anchorMax = new Vector2((column + 1) / 3f, 1f);
                rect.offsetMin = new Vector2(column == 0 ? 16f : 4f, -157f - row * 44f);
                rect.offsetMax = new Vector2(column == 2 ? -16f : -4f, -118f - row * 44f);
                slotIndex++;
                PaintWeaponTile(tile, CleanupCombat.Name(weapon), weapon == selectedWeapon ? Mint : Rail);
            }

            weaponHint.text = selectedSlot != 0 ? $"보조 {selectedSlot}에 넣을 무기를 골라주세요"
                : selectedWeapon != CleanupWeapon.Laser ? "바꿀 보조 슬롯을 골라주세요"
                : slotIndex == 0 ? "미장착 무기가 없습니다" : "슬롯과 무기를 차례로 누르면 교체됩니다";
            drawButton.Button.interactable = run.CanDraw;
            string drawText = run.DrawCost == 0 ? "모든 무기 해금 완료"
                : $"무기 뽑기   {CleanupNumber.Format(run.DrawCost)} 고철";
            PaintWeaponTile(drawButton, drawText, run.CanDraw ? Mint : Rail);
            autoButton.Button.interactable = run.DrawCost > 0;
            PaintWeaponTile(autoButton, $"자동 뽑기  {(run.AutoDraw && run.DrawCost > 0 ? "켜짐" : "꺼짐")}",
                run.AutoDraw && run.DrawCost > 0 ? Lilac : Rail);
        }

        private static void PaintWeaponTile((Button Button, TextMeshProUGUI Label) tile, string text, Color color)
        {
            ((Image)tile.Button.targetGraphic).color = color;
            tile.Label.text = text;
            tile.Label.color = color == Rail ? Color.white : Ink;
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

        private static RectTransform AddFrame(string name, Transform parent) =>
            AddPanel(name, parent, UiArt.Panel ? Color.white : Panel, UiArt.Panel);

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
