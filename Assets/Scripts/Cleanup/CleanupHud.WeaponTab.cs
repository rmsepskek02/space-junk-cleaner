using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 무기 탭 격자·슬롯·등급 표시 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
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
    }
}
