using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 무기·외형 프리셋 칸(12-15). 무기 프리셋은 보조 슬롯 2칸의 무기 종류, 외형 프리셋은 색상·문양·무늬·오라와 칭호다.
    /// 칸은 각각 기본 2칸이고 에너지 셀로 한 칸씩 늘려 최대 5칸이다. 무기 프리셋 한 칸을 보스용으로 지정할 수 있다.
    /// 장착을 바꾸는 일(적용, 보스용 전환)은 CleanupRun이 한다. 여기서는 저장 내용과 칸만 다룬다.
    /// </summary>
    internal sealed class CleanupPresets
    {
        public const int BaseSlots = 2;
        public const int MaxSlots = 5;
        public const int AuxiliarySlots = CleanupCombat.SlotCount - 1;
        /// <summary>외형 프리셋 한 칸의 항목 수(외형 4종 + 칭호).</summary>
        public const int CosmeticFields = CleanupCosmetics.KindCount + 1;

        // 무기 프리셋: 칸마다 보조 슬롯 무기. 저장한 적 없는 칸은 null.
        private readonly CleanupWeapon[][] weapons = new CleanupWeapon[MaxSlots][];
        // 외형 프리셋: 칸마다 외형 4종 id와 칭호(없으면 ""). 저장한 적 없는 칸은 null.
        private readonly string[][] cosmetics = new string[MaxSlots][];

        public int WeaponSlots { get; private set; } = BaseSlots;
        public int CosmeticSlots { get; private set; } = BaseSlots;
        /// <summary>보스용으로 지정한 무기 프리셋 칸(없으면 −1).</summary>
        public int BossPreset { get; private set; } = -1;
        /// <summary>바뀔 때마다 오른다(화면 갱신 판단용).</summary>
        public int Version { get; private set; }

        public CleanupPresets(CleanupSaveData saved)
        {
            if (saved == null)
                return;
            WeaponSlots = Math.Clamp(saved.weaponPresetSlots, BaseSlots, MaxSlots);
            CosmeticSlots = Math.Clamp(saved.cosmeticPresetSlots, BaseSlots, MaxSlots);
            if (saved.weaponPresets != null)
                for (int slot = 0; slot < MaxSlots; slot++)
                {
                    int at = slot * AuxiliarySlots;
                    if (at + AuxiliarySlots > saved.weaponPresets.Length || saved.weaponPresets[at] < 0)
                        continue;
                    var loadout = new CleanupWeapon[AuxiliarySlots];
                    for (int i = 0; i < AuxiliarySlots; i++)
                        loadout[i] = ValidWeapon(saved.weaponPresets[at + i]);
                    weapons[slot] = loadout;
                }
            if (saved.cosmeticPresets != null)
                for (int slot = 0; slot < MaxSlots; slot++)
                {
                    int at = slot * CosmeticFields;
                    if (at + CosmeticFields > saved.cosmeticPresets.Length || string.IsNullOrEmpty(saved.cosmeticPresets[at]))
                        continue;
                    var look = new string[CosmeticFields];
                    for (int i = 0; i < CosmeticFields; i++)
                        look[i] = saved.cosmeticPresets[at + i] ?? "";
                    cosmetics[slot] = look;
                }
            BossPreset = saved.bossPreset >= 1 && saved.bossPreset <= WeaponSlots ? saved.bossPreset - 1 : -1;
        }

        public void Capture(CleanupSaveData data)
        {
            data.weaponPresetSlots = WeaponSlots;
            data.cosmeticPresetSlots = CosmeticSlots;
            data.weaponPresets = new int[MaxSlots * AuxiliarySlots];
            data.cosmeticPresets = new string[MaxSlots * CosmeticFields];
            for (int slot = 0; slot < MaxSlots; slot++)
            {
                for (int i = 0; i < AuxiliarySlots; i++)
                    data.weaponPresets[slot * AuxiliarySlots + i] = weapons[slot] == null ? -1 : (int)weapons[slot][i];
                for (int i = 0; i < CosmeticFields; i++)
                    data.cosmeticPresets[slot * CosmeticFields + i] = cosmetics[slot]?[i] ?? "";
            }
            data.bossPreset = BossPreset + 1;
        }

        private static CleanupWeapon ValidWeapon(int value) =>
            value >= 0 && value <= CleanupCombat.AuxiliaryCount ? (CleanupWeapon)value : CleanupWeapon.Laser;

        // ---------- 무기 ----------

        public bool HasWeaponPreset(int slot) => slot >= 0 && slot < WeaponSlots && weapons[slot] != null;

        /// <summary>프리셋 무기(저장 순서 그대로). 빈 칸이면 null.</summary>
        public CleanupWeapon[] WeaponPreset(int slot) => HasWeaponPreset(slot) ? (CleanupWeapon[])weapons[slot].Clone() : null;

        public bool SaveWeapons(int slot, CleanupWeapon[] loadout)
        {
            if (slot < 0 || slot >= WeaponSlots || loadout == null || loadout.Length != AuxiliarySlots)
                return false;
            weapons[slot] = (CleanupWeapon[])loadout.Clone();
            Version++;
            return true;
        }

        /// <summary>보스용 칸을 정한다. 같은 칸을 다시 고르면 해제한다. 빈 칸은 지정할 수 없다. 바뀌었으면 true.</summary>
        public bool ToggleBoss(int slot)
        {
            if (!HasWeaponPreset(slot))
                return false;
            BossPreset = BossPreset == slot ? -1 : slot;
            Version++;
            return true;
        }

        /// <summary>보스용 무기. 지정이 없거나 빈 칸이면 null.</summary>
        public CleanupWeapon[] BossWeapons => BossPreset >= 0 ? WeaponPreset(BossPreset) : null;

        // ---------- 외형 ----------

        public bool HasCosmeticPreset(int slot) => slot >= 0 && slot < CosmeticSlots && cosmetics[slot] != null;

        /// <summary>외형 프리셋(외형 4종 id + 칭호, 칭호가 없으면 ""). 빈 칸이면 null.</summary>
        public string[] CosmeticPreset(int slot) => HasCosmeticPreset(slot) ? (string[])cosmetics[slot].Clone() : null;

        public bool SaveCosmetics(int slot, string[] itemIds, string title)
        {
            if (slot < 0 || slot >= CosmeticSlots || itemIds == null || itemIds.Length != CleanupCosmetics.KindCount)
                return false;
            var look = new string[CosmeticFields];
            for (int i = 0; i < itemIds.Length; i++)
                look[i] = itemIds[i] ?? "";
            look[CleanupCosmetics.KindCount] = title ?? "";
            cosmetics[slot] = look;
            Version++;
            return true;
        }

        // ---------- 칸 ----------

        public bool CanBuyWeaponSlot => WeaponSlots < MaxSlots;
        public bool CanBuyCosmeticSlot => CosmeticSlots < MaxSlots;

        public bool BuyWeaponSlot(CleanupWallet wallet)
        {
            if (!CanBuyWeaponSlot || !wallet.TrySpendCells(CleanupPrices.PresetSlotCells))
                return false;
            WeaponSlots++;
            Version++;
            return true;
        }

        public bool BuyCosmeticSlot(CleanupWallet wallet)
        {
            if (!CanBuyCosmeticSlot || !wallet.TrySpendCells(CleanupPrices.PresetSlotCells))
                return false;
            CosmeticSlots++;
            Version++;
            return true;
        }
    }
}
