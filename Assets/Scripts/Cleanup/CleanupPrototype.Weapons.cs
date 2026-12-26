using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    // 무기 장착·뽑기·합성과 알림 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupPrototype
    {
        private void EquipWeapon(int slot, CleanupWeapon weapon)
        {
            if (!run.TryEquip(slot, weapon))
                return;
            challenge?.CopyLoadout(run);
            RefreshWeaponProgress();
        }

        private void DrawWeapon()
        {
            int[] before = CleanupOffline.Levels(run);
            if (run.TryDraw() == CleanupWeapon.Laser)
                return;
            if (run.AutoMerge)
                run.MergeAll();
            AnnounceWeapons(before);
            RefreshWeaponProgress();
        }

        private void ToggleAutoDraw()
        {
            run.ToggleAutoDraw();
            SpendAndAnnounce();
            RefreshWeaponProgress();
            UpdateLens();
        }

        private void ToggleAutoMerge()
        {
            run.ToggleAutoMerge();
            SpendAndAnnounce();
            RefreshWeaponProgress();
        }

        // 자동 합성을 끈 경우 무기 탭의 "합성하기"로 직접 합친다.
        private void MergeNow()
        {
            int[] before = CleanupOffline.Levels(run);
            if (run.MergeAll() == 0)
                return;
            AnnounceWeapons(before);
            RefreshWeaponProgress();
        }

        /// <summary>자동 소비(업그레이드·뽑기·합성)를 하고 새 무기·레벨 상승을 알린다.</summary>
        private void SpendAndAnnounce()
        {
            int[] before = CleanupOffline.Levels(run);
            run.SpendAutomatically();
            AnnounceWeapons(before);
        }

        // 새로 얻은 무기와 오른 레벨을 공개 카드로 차례로 보여 준다(새 무기 먼저). 소리는 카드가 뜰 때 난다.
        private void AnnounceWeapons(int[] before)
        {
            int[] after = CleanupOffline.Levels(run);
            bool changed = false;
            for (int i = 0; i < after.Length; i++)
            {
                if (after[i] <= before[i])
                    continue;
                changed = true;
                reveal?.Enqueue((CleanupWeapon)(i + 1), before[i], after[i]);
            }
            NoteTraitResearch(before, after);
            if (changed)
                UpdateLens();
        }

        /// <summary>
        /// 무기가 처음 Lv.9에 닿으면 특성 연구가 열렸다고 알린다(12-15). 레벨은 귀환해도 줄지 않으므로 한 번만 뜬다.
        /// 온라인 레벨 상승과 오프라인 정산 모두 부른다.
        /// </summary>
        private void NoteTraitResearch(int[] before, int[] after)
        {
            string text = TraitResearchNotice(before, after);
            if (text != null)
                Notify(text, new Color(0.84f, 0.62f, 1f));
        }

        /// <summary>
        /// 새로 열린 특성 연구 알림 문구. 여러 무기가 한 번에 열리면 띠 하나로 묶는다(12-22 AND-T27: 알림 상한 6개에 걸려 일부가 사라짐).
        /// 열린 것이 없으면 null.
        /// </summary>
        internal static string TraitResearchNotice(int[] before, int[] after)
        {
            string first = null;
            int count = 0;
            for (int i = 0; i < after.Length; i++)
                if (CleanupCombat.TraitTier(before[i]) < CleanupResearch.TraitResearchFromTier &&
                    CleanupCombat.TraitTier(after[i]) >= CleanupResearch.TraitResearchFromTier)
                {
                    first ??= CleanupCombat.Name((CleanupWeapon)(i + 1));
                    count++;
                }
            return count == 0 ? null : count == 1 ? $"{first} 특성 연구가 열렸어요" : $"{first} 외 {count - 1}개 특성 연구가 열렸어요";
        }

        // 임무 창에서 보상 받기. 칩·부품을 더하고 저장한다(부품이 생기면 자동 뽑기가 바로 쓸 수 있다).
        private void ClaimMission(bool repeat, int index)
        {
            if (!run.Missions.TryClaim(run, repeat, index, out _, out _))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            SpendAndAnnounce();
            RefreshWeaponProgress();
            UpdateLens();
        }

        private void RefreshWeaponProgress()
        {
            SaveProgress(UtcNow());
            hud.Refresh(run, stalled: phase == Phase.Stalled);
        }
    }
}
