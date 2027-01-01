using System;

namespace SpaceJunkCleaner
{
    /// <summary>무기 보유, 장착, 뽑기, 합성 상태와 규칙을 관리한다.</summary>
    internal sealed class CleanupWeaponInventory
    {
        private readonly CleanupWeapon[] auxiliary;
        private readonly int[] copies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];

        public CleanupWeaponInventory(CleanupSaveData saved, CleanupWeapon[] auxiliary)
        {
            this.auxiliary = auxiliary;

            OwnedWeapons = saved?.ownedWeapons ?? 0;
            if (saved?.auxiliary != null)
                Array.Copy(saved.auxiliary, auxiliary, auxiliary.Length);
            // 새 진행은 자동 뽑기·합성을 끈 채 시작해 직접 해 본 뒤 말풍선으로 자동 기능을 알린다(12-14 결정).
            AutoDraw = saved?.autoDraw ?? false;
            AutoMerge = saved?.autoMerge ?? false;
            DrawCount = Math.Max(0, saved?.drawCount ?? 0);
            // 무기가 늘기 전 배열(무기 수 × 30)은 앞쪽에 그대로 옮기고 새 무기 칸은 0으로 둔다.
            if (saved?.weaponCopies != null && saved.weaponCopies.Length > 0 && saved.weaponCopies.Length <= copies.Length &&
                saved.weaponCopies.Length % CleanupCombat.LevelCount == 0)
                Array.Copy(saved.weaponCopies, copies, saved.weaponCopies.Length);
            else
                for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    if ((OwnedWeapons & (1 << weapon)) != 0)
                        copies[CopyIndex((CleanupWeapon)weapon, 0)] = 1;
            SyncOwned();
            DrawSeed = saved?.drawSeed ?? new Random().Next(1, int.MaxValue);
        }

        public int OwnedWeapons { get; private set; }
        public bool AutoDraw { get; private set; }
        public bool AutoMerge { get; private set; }
        public int DrawSeed { get; }
        public int DrawCount { get; private set; }
        public int DrawCost => CleanupCombat.DrawCost(UnlockedCount);
        public CleanupWeapon[] Loadout => (CleanupWeapon[])auxiliary.Clone();
        public int[] WeaponCopies => (int[])copies.Clone();

        /// <summary>아직 없는 무기와 중복 무기는 빈 슬롯으로 바꿔 장착한다.</summary>
        public void SetLoadout(CleanupWeapon[] loadout)
        {
            for (int i = 0; i < auxiliary.Length; i++)
            {
                CleanupWeapon weapon = loadout != null && i < loadout.Length ? loadout[i] : CleanupWeapon.Laser;
                if (weapon != CleanupWeapon.Laser && (!IsUnlocked(weapon) || Array.IndexOf(loadout, weapon) < i))
                    weapon = CleanupWeapon.Laser;
                auxiliary[i] = weapon;
            }
        }

        private static int CopyIndex(CleanupWeapon weapon, int level) =>
            ((int)weapon - 1) * CleanupCombat.LevelCount + level;

        public int Copies(CleanupWeapon weapon, int level) =>
            weapon == CleanupWeapon.Laser ? 0 : copies[CopyIndex(weapon, level)];

        /// <summary>그 무기의 가장 높은 레벨(0 = Lv.1). 기본 레이저와 미보유 무기는 0.</summary>
        public int LevelOf(CleanupWeapon weapon)
        {
            if (weapon == CleanupWeapon.Laser)
                return 0;
            for (int level = CleanupCombat.LevelCount - 1; level > 0; level--)
                if (copies[CopyIndex(weapon, level)] > 0)
                    return level;
            return 0;
        }

        /// <summary>지금 합칠 수 있는 쌍의 수.</summary>
        public int MergeableCount
        {
            get
            {
                int count = 0;
                for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    for (int level = 0; level < CleanupCombat.LevelCount - 1; level++)
                        count += copies[CopyIndex((CleanupWeapon)weapon, level)] / 2;
                return count;
            }
        }

        private void SyncOwned()
        {
            for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
            {
                bool owned = false;
                for (int level = 0; level < CleanupCombat.LevelCount; level++)
                    owned |= copies[CopyIndex((CleanupWeapon)weapon, level)] > 0;
                if (owned)
                    OwnedWeapons |= 1 << weapon;
            }
        }

        public void ToggleAutoMerge() => AutoMerge = !AutoMerge;

        /// <summary>같은 무기·같은 레벨 두 개를 다음 레벨 하나로 합친다. 낮은 레벨부터 되는 만큼. 합친 횟수를 돌려준다.</summary>
        public int MergeAll(Action onMerge)
        {
            int merged = 0;
            for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
            {
                for (int level = 0; level < CleanupCombat.LevelCount - 1; level++)
                {
                    int index = CopyIndex((CleanupWeapon)weapon, level);
                    while (copies[index] >= 2)
                    {
                        copies[index] -= 2;
                        copies[index + 1]++;
                        merged++;
                        onMerge();
                    }
                }
            }
            return merged;
        }
        public CleanupWeapon WeaponAt(int slot) => slot == 0 ? CleanupWeapon.Laser : auxiliary[slot - 1];
        public int UnlockedCount
        {
            get
            {
                int count = 0;
                for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    if (IsUnlocked((CleanupWeapon)weapon))
                        count++;
                return count;
            }
        }

        public bool IsUnlocked(CleanupWeapon weapon) =>
            weapon == CleanupWeapon.Laser || (OwnedWeapons & (1 << (int)weapon)) != 0;

        public bool IsEquipped(CleanupWeapon weapon) => weapon == CleanupWeapon.Laser ||
            auxiliary[0] == weapon || auxiliary[1] == weapon;

        public bool TryEquip(int slot, CleanupWeapon weapon)
        {
            if (slot < 1 || slot >= CleanupCombat.SlotCount || !IsUnlocked(weapon) || IsEquipped(weapon))
                return false;
            auxiliary[slot - 1] = weapon;
            return true;
        }

        public void ToggleAutoDraw() => AutoDraw = !AutoDraw;

        /// <summary>
        /// 진행 상태가 부품을 확인한 뒤 후보를 뽑는다. 가진 무기가 3종이 될 때까지는 반드시 새 무기를,
        /// 그 뒤로는 25% 확률로 아직 없는 무기, 75% 확률로 가진 무기의 Lv.1 복제를 얻는다(각각 같은 확률).
        /// 새 무기는 빈 보조 슬롯이 있으면 바로 장착한다. 결과는 뽑기 시드와 뽑은 횟수로 정해져 저장을 다시 읽어도 같다.
        /// 뽑은 무기를 돌려주며, 뽑지 못했으면 기본 레이저.
        /// </summary>
        public CleanupWeapon Draw()
        {
            int count = UnlockedCount;
            var random = new Random(DrawSeed ^ (DrawCount * 104729 + 31));
            bool fresh = random.NextDouble() < CleanupCombat.NewWeaponOdds(count);
            int pick = random.Next(fresh ? CleanupCombat.AuxiliaryCount - count : count);
            CleanupWeapon drawn = CleanupWeapon.Laser;
            for (int value = 1; value <= CleanupCombat.AuxiliaryCount; value++)
            {
                var weapon = (CleanupWeapon)value;
                if (IsUnlocked(weapon) == fresh || pick-- != 0)
                    continue;
                drawn = weapon;
                break;
            }
            if (drawn == CleanupWeapon.Laser)
                return drawn;

            if (fresh)
            {
                OwnedWeapons |= 1 << (int)drawn;
                for (int slot = 0; slot < auxiliary.Length; slot++)
                {
                    if (auxiliary[slot] != CleanupWeapon.Laser)
                        continue;
                    auxiliary[slot] = drawn;
                    break;
                }
            }
            DrawCount++;
            copies[CopyIndex(drawn, 0)]++;
            return drawn;
        }

        /// <summary>지금 뽑기에서 그 무기가 나올 확률(0~1). 무기 탭 확률 표시에 쓴다.</summary>
        public double DrawOdds(CleanupWeapon weapon) =>
            weapon == CleanupWeapon.Laser ? 0d : CleanupCombat.DrawOdds(UnlockedCount, IsUnlocked(weapon));

    }
}
