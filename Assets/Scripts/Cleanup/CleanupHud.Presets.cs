using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 무기·외형 프리셋 줄(12-15). 무기 탭 "장착 중" 줄 오른쪽과 외형 탭 미리보기 위에 번호 버튼을 둔다.
    /// 번호를 누르면 적용하고 그 칸을 고른다(빈 칸은 고르기만). [저장]은 두 번 눌러 고른 칸에 덮어쓴다.
    /// 무기는 [보스용]으로 고른 칸을 보스용으로 지정·해제한다. [+]는 상점 편의 탭을 연다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float SaveConfirmSeconds = 3f;
        private const float WeaponPresetTop = -2f;
        private static readonly Color BossMark = new(1f, 0.45f, 0.5f);

        public event System.Action<int> WeaponPresetApplied;
        public event System.Action<int> WeaponPresetSaved;
        public event System.Action<int> BossPresetToggled;
        public event System.Action<int> CosmeticPresetApplied;
        public event System.Action<int> CosmeticPresetSaved;

        private sealed class PresetButton
        {
            public Button Button;
            public Outline Outline;
            public TextMeshProUGUI Number;
            public Image[] Icons;
        }

        private sealed class PresetRow
        {
            public readonly List<PresetButton> Slots = new();
            public Button Plus;
            public Button Save;
            public TextMeshProUGUI SaveLabel;
            public Button Boss;
            public TextMeshProUGUI BossLabel;
            public int Selected;
            public float ConfirmLeft;
            public string Note;
        }

        private PresetRow weaponPresets;
        private PresetRow cosmeticPresets;
        private (int Presets, int Wardrobe, int Selected, bool Confirm, int Titles) cosmeticPresetsDrawn = (-1, 0, 0, false, 0);

        /// <summary>무기 탭에서 고른 프리셋 칸(0부터). 테스트와 화면 확인용.</summary>
        public int SelectedWeaponPreset => weaponPresets?.Selected ?? 0;

        // ---------- 만들기 ----------

        /// <summary>무기 탭 "장착 중" 줄 오른쪽. top은 줄 위쪽 y(음수), 높이 30.</summary>
        private void BuildWeaponPresetRow(RectTransform content, float top)
        {
            weaponPresets = new PresetRow();
            for (int i = 0; i < CleanupPresets.MaxSlots; i++)
            {
                int slot = i;
                weaponPresets.Slots.Add(PresetSlotButton(content, $"Weapon preset {i + 1}", new Vector2(40f, 30f), top,
                    () => TapWeaponPreset(slot), CleanupPresets.AuxiliarySlots, 13f));
            }
            weaponPresets.Plus = PresetSmallButton(content, "Weapon preset plus", "+", new Vector2(28f, 30f), top,
                () => OpenShop(ShopTab.Convenience), out _);
            weaponPresets.Save = PresetSmallButton(content, "Weapon preset save", "저장", new Vector2(56f, 30f), top,
                () => TapPresetSave(weaponPresets, true), out weaponPresets.SaveLabel);
            weaponPresets.Boss = PresetSmallButton(content, "Weapon preset boss", "보스용", new Vector2(56f, 30f), top,
                () => TapBossPreset(), out weaponPresets.BossLabel);
            Place(weaponPresets.Boss, -16f, top);
            Place(weaponPresets.Save, -76f, top);
        }

        /// <summary>외형 탭 미리보기 틀 위쪽. 번호 버튼(그 칸 색상 외형 그림)과 [저장].</summary>
        private void BuildCosmeticPresetRow(RectTransform frame)
        {
            cosmeticPresets = new PresetRow();
            for (int i = 0; i < CleanupPresets.MaxSlots; i++)
            {
                int slot = i;
                cosmeticPresets.Slots.Add(PresetSlotButton(frame, $"Cosmetic preset {i + 1}", new Vector2(20f, 22f), -2f,
                    () => TapCosmeticPreset(slot), 1, 0f));
            }
            cosmeticPresets.Plus = PresetSmallButton(frame, "Cosmetic preset plus", "+", new Vector2(20f, 22f), -2f,
                () => OpenShop(ShopTab.Convenience), out _);
            cosmeticPresets.Save = PresetSmallButton(frame, "Cosmetic preset save", "저장", new Vector2(32f, 22f), -2f,
                () => TapPresetSave(cosmeticPresets, false), out cosmeticPresets.SaveLabel);
            Place(cosmeticPresets.Save, -2f, -2f);
        }

        private static PresetButton PresetSlotButton(RectTransform parent, string name, Vector2 size, float top,
            UnityEngine.Events.UnityAction onTap, int icons, float iconSize)
        {
            (Button button, Image image) = AddButton(parent, name, Rail, onTap);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(0f, top);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(2f, -2f);
            outline.enabled = false;
            bool small = iconSize <= 0f;
            TextMeshProUGUI number = AddLabel(rect, "", small ? 12 : 11, Color.white,
                small ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft, 1f, small ? -size.y : -16f, 0f, bold: true);
            number.rectTransform.offsetMin = new Vector2(small ? 0f : 4f, number.rectTransform.offsetMin.y);
            number.rectTransform.offsetMax = new Vector2(small ? 0f : -2f, small ? 0f : -1f);
            var iconImages = new Image[icons];
            for (int i = 0; i < icons; i++)
            {
                RectTransform iconRect = MakeRect("Preset icon", rect);
                float edge = small ? 2f : 3f;
                iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = small ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0f);
                iconRect.sizeDelta = small ? new Vector2(size.x - 6f, size.y - 6f) : new Vector2(iconSize, iconSize);
                iconRect.anchoredPosition = small ? Vector2.zero : new Vector2(edge + i * (iconSize + 3f), 3f);
                Image icon = iconRect.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                iconImages[i] = icon;
            }
            // 번호는 그림 위에 그린다.
            number.transform.SetAsLastSibling();
            return new PresetButton { Button = button, Outline = outline, Number = number, Icons = iconImages };
        }

        private static Button PresetSmallButton(RectTransform parent, string name, string text, Vector2 size, float top,
            UnityEngine.Events.UnityAction onTap, out TextMeshProUGUI label)
        {
            (Button button, _) = AddButton(parent, name, Rail, onTap);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(0f, top);
            label = AddLabel(rect, text, 13, Color.white, TextAlignmentOptions.Center, 0.5f, -size.y / 2f, size.y / 2f, bold: true);
            label.rectTransform.offsetMin = new Vector2(1f, -size.y / 2f);
            label.rectTransform.offsetMax = new Vector2(-1f, size.y / 2f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 9;
            label.fontSizeMax = 13;
            return button;
        }

        private static void Place(Component button, float right, float top) =>
            ((RectTransform)button.transform).anchoredPosition = new Vector2(right, top);

        // ---------- 누르기 ----------

        private void TapWeaponPreset(int slot)
        {
            weaponPresets.Selected = slot;
            weaponPresets.ConfirmLeft = 0f;
            bool filled = lastRun != null && lastRun.Presets.HasWeaponPreset(slot);
            weaponPresets.Note = filled ? null : $"프리셋 {slot + 1}번은 비어 있어요. [저장]을 두 번 눌러 지금 장착을 저장해요.";
            if (filled)
                WeaponPresetApplied?.Invoke(slot);
            if (lastRun != null)
                RefreshWeaponSlots(lastRun);
        }

        private void TapCosmeticPreset(int slot)
        {
            cosmeticPresets.Selected = slot;
            cosmeticPresets.ConfirmLeft = 0f;
            if (lastRun != null && lastRun.Presets.HasCosmeticPreset(slot))
                CosmeticPresetApplied?.Invoke(slot);
            if (lastRun != null)
                RefreshCosmeticPresets(lastRun);
        }

        private void TapPresetSave(PresetRow row, bool weapon)
        {
            if (lastRun == null)
                return;
            if (row.ConfirmLeft <= 0f)
            {
                // 첫 번째: "덮어쓰기?"로 바꾸고 3초 안에 다시 누르면 저장(확인 한 번).
                row.ConfirmLeft = SaveConfirmSeconds;
            }
            else
            {
                row.ConfirmLeft = 0f;
                row.Note = null;
                (weapon ? WeaponPresetSaved : CosmeticPresetSaved)?.Invoke(row.Selected);
            }
            if (weapon)
                RefreshWeaponSlots(lastRun);
            else
                RefreshCosmeticPresets(lastRun);
        }

        private void TapBossPreset()
        {
            weaponPresets.ConfirmLeft = 0f;
            BossPresetToggled?.Invoke(weaponPresets.Selected);
            if (lastRun != null)
                RefreshWeaponSlots(lastRun);
        }

        /// <summary>[저장] 확인 대기 시간을 줄인다(Tick).</summary>
        private void TickPresetConfirm(float delta)
        {
            foreach (PresetRow row in new[] { weaponPresets, cosmeticPresets })
            {
                if (row == null || row.ConfirmLeft <= 0f)
                    continue;
                row.ConfirmLeft -= delta;
                if (row.ConfirmLeft > 0f || lastRun == null)
                    continue;
                row.ConfirmLeft = 0f;
                if (row == weaponPresets)
                    RefreshWeaponSlots(lastRun);
                else
                    RefreshCosmeticPresets(lastRun);
            }
        }

        // ---------- 그리기 ----------

        /// <summary>번호 버튼과 [+]를 오른쪽 끝 right에서 왼쪽으로 늘어놓는다(칸 수만 보이고, 5칸 미만이면 [+]).</summary>
        private static void LayoutPresetButtons(PresetRow row, int slots, float right, float top, float step)
        {
            bool plus = slots < CleanupPresets.MaxSlots;
            int count = slots + (plus ? 1 : 0);
            for (int i = 0; i < row.Slots.Count; i++)
            {
                bool shown = i < slots;
                row.Slots[i].Button.gameObject.SetActive(shown);
                if (shown)
                    Place(row.Slots[i].Button, right - (count - 1 - i) * step, top);
            }
            row.Plus.gameObject.SetActive(plus);
            if (plus)
                Place(row.Plus, right, top);
        }

        private void RefreshWeaponPresets(CleanupRun run)
        {
            if (weaponPresets == null)
                return;
            CleanupPresets presets = run.Presets;
            weaponPresets.Selected = Mathf.Clamp(weaponPresets.Selected, 0, presets.WeaponSlots - 1);
            LayoutPresetButtons(weaponPresets, presets.WeaponSlots, -136f, WeaponPresetTop, 44f);
            for (int slot = 0; slot < presets.WeaponSlots; slot++)
            {
                PresetButton button = weaponPresets.Slots[slot];
                CleanupWeapon[] loadout = presets.WeaponPreset(slot);
                bool boss = presets.BossPreset == slot;
                button.Number.text = boss ? $"{slot + 1} 보스" : $"{slot + 1}";
                button.Number.color = boss ? BossMark : loadout == null ? Muted : Color.white;
                button.Outline.enabled = slot == weaponPresets.Selected || boss;
                button.Outline.effectColor = slot == weaponPresets.Selected ? Mint : BossMark;
                for (int i = 0; i < button.Icons.Length; i++)
                {
                    CleanupWeapon weapon = loadout != null && i < loadout.Length ? loadout[i] : CleanupWeapon.Laser;
                    Sprite sprite = weapon == CleanupWeapon.Laser ? null : UiArt.WeaponIcon(weapon);
                    button.Icons[i].sprite = sprite;
                    button.Icons[i].enabled = sprite;
                }
            }
            bool confirm = weaponPresets.ConfirmLeft > 0f;
            weaponPresets.SaveLabel.text = confirm ? "덮어쓰기?" : "저장";
            ((Image)weaponPresets.Save.targetGraphic).color = confirm ? Gold : Rail;
            weaponPresets.SaveLabel.color = confirm ? Ink : Color.white;
            bool filled = presets.HasWeaponPreset(weaponPresets.Selected);
            weaponPresets.Boss.interactable = filled;
            weaponPresets.BossLabel.text = presets.BossPreset == weaponPresets.Selected ? "보스 해제" : "보스용";
            weaponPresets.BossLabel.color = filled ? BossMark : Muted;
        }

        /// <summary>무기 탭 안내 줄에 먼저 보일 프리셋 안내(없으면 null).</summary>
        private string WeaponPresetHint(CleanupRun run)
        {
            if (weaponPresets == null)
                return null;
            if (weaponPresets.ConfirmLeft > 0f)
                return $"한 번 더 누르면 지금 장착을 프리셋 {weaponPresets.Selected + 1}에 덮어써요";
            if (run.BossLoadoutActive)
                return "보스전 중이라 보스용 무기를 장착했어요. 끝나면 원래 무기로 돌아와요";
            return weaponPresets.Note;
        }

        private void RefreshCosmeticPresets(CleanupRun run)
        {
            if (cosmeticPresets == null)
                return;
            CleanupPresets presets = run.Presets;
            cosmeticPresets.Selected = Mathf.Clamp(cosmeticPresets.Selected, 0, presets.CosmeticSlots - 1);
            bool confirm = cosmeticPresets.ConfirmLeft > 0f;
            var drawn = (presets.Version, run.Wardrobe.Version, cosmeticPresets.Selected, confirm, run.Achievements.Version);
            if (drawn == cosmeticPresetsDrawn)
                return;
            cosmeticPresetsDrawn = drawn;
            // 오른쪽 끝은 [저장], 그 왼쪽에 번호 버튼과 [+].
            LayoutPresetButtons(cosmeticPresets, presets.CosmeticSlots, -36f, -2f, 22f);
            for (int slot = 0; slot < presets.CosmeticSlots; slot++)
            {
                PresetButton button = cosmeticPresets.Slots[slot];
                string[] look = presets.CosmeticPreset(slot);
                CosmeticItem color = look == null ? null : CleanupCosmetics.Find(look[(int)CosmeticKind.Color]);
                Sprite sprite = color == null ? null : CleanupArt.Cosmetic(color);
                button.Icons[0].sprite = sprite;
                button.Icons[0].enabled = sprite;
                // 빈 칸은 가운데 번호, 저장한 칸은 그림 오른쪽 아래에 작은 번호.
                button.Number.text = $"{slot + 1}";
                button.Number.color = look == null ? Muted : Color.white;
                button.Number.fontSize = look == null ? 12 : 10;
                button.Number.alignment = look == null ? TextAlignmentOptions.Center : TextAlignmentOptions.BottomRight;
                button.Number.font = look == null ? UiFonts.Bold : UiFonts.BoldOutline;
                button.Outline.enabled = slot == cosmeticPresets.Selected;
                button.Outline.effectColor = Mint;
            }
            cosmeticPresets.SaveLabel.text = confirm ? "덮어\n쓰기?" : "저장";
            ((Image)cosmeticPresets.Save.targetGraphic).color = confirm ? Gold : Rail;
            cosmeticPresets.SaveLabel.color = confirm ? Ink : Color.white;
        }
    }
}
