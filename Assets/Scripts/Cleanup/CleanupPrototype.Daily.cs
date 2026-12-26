using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 일일·주간 임무(12-14 2단계). 프레임마다 날·주가 바뀌었는지 보고, 앱을 켜 둔 시간을 센다.
    /// 오프라인 정산 중에는 <see cref="CleanupRun.Online"/>을 꺼서 정산의 청소·격파를 세지 않는다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private bool showingDailyAd;

        private void HookDaily()
        {
            hud.DailyChestClaimed += ClaimDailyChest;
            hud.AttendanceClaimed += () => ClaimAttendance();
            hud.DailyRerolled += RerollDaily;
            hud.PremiumUnlocked += UnlockPremium;
            hud.DailyAdClaimed += ClaimDailyAd;
            hud.ClaimAllRequested = ClaimAllInTab;
        }

        /// <summary>임무 창 모두 받기(12-15). 보고 있는 탭의 받을 것을 모두 받고, 종류별로 합친 글을 돌려준다.</summary>
        private string ClaimAllInTab(MissionTab tab)
        {
            var lines = new System.Collections.Generic.List<string>();
            switch (tab)
            {
                case MissionTab.Attendance:
                    DailyReward[] attended = ClaimAttendance();
                    if (attended == null)
                        return null;
                    foreach (DailyReward reward in attended)
                        lines.Add("+" + CleanupDaily.Text(run, reward));
                    break;
                case MissionTab.Daily:
                case MissionTab.Weekly:
                    var granted = run.Daily.ClaimAllChests(run, tab == MissionTab.Weekly);
                    if (granted.Count == 0)
                        return null;
                    foreach (string line in CleanupDaily.SummedText(run, granted))
                        lines.Add("+" + line);
                    CleanupAudio.Play(Sfx.MissionClaim);
                    AfterDailyChange();
                    break;
                case MissionTab.Growth:
                    var (chips, parts, count) = run.Missions.ClaimAll(run);
                    if (count == 0)
                        return null;
                    if (chips > 0)
                        lines.Add(UiIcons.Chips(chips, true));
                    if (parts > 0)
                        lines.Add(UiIcons.Parts(parts, true));
                    CleanupAudio.Play(Sfx.MissionClaim);
                    SpendAndAnnounce();
                    RefreshWeaponProgress();
                    UpdateLens();
                    break;
                default:
                    var claimed = run.Achievements.ClaimAll(run);
                    if (claimed.Count == 0)
                        return null;
                    long cells = 0, fragments = 0;
                    var honors = new System.Collections.Generic.List<string>();
                    foreach (Achievement achievement in claimed)
                    {
                        cells += achievement.Cells;
                        fragments += achievement.Fragments;
                        if (achievement.Honor != null)
                            honors.Add(achievement.Honor);
                    }
                    if (cells > 0)
                        lines.Add($"{UiIcons.Cell}+{CleanupNumber.Format(cells)}");
                    if (fragments > 0)
                        lines.Add($"{UiIcons.Fragment}+{CleanupNumber.Format(fragments)}");
                    if (honors.Count > 0)
                        lines.Add(honors.Count == 1 ? $"칭호 「{honors[0]}」" : $"칭호 {honors.Count}개");
                    CleanupAudio.Play(Sfx.MissionClaim);
                    if (honors.Count > 0)
                        Notify(honors.Count == 1 ? $"새 칭호 「{honors[0]}」 · 외형 탭에서 달기" : $"새 칭호 {honors.Count}개 · 외형 탭에서 달기",
                            AchievementColor);
                    SaveProgress(UtcNow());
                    hud.Refresh(run);
                    break;
            }
            return string.Join("\n", lines);
        }

        private void TickDaily(float delta)
        {
            run.Online = settling == null;
            if (run.Daily.Roll(UtcNow()))
                SaveProgress(UtcNow());
            if (run.Daily.RollChallenge(run))
            {
                SaveProgress(UtcNow());
                hud.Refresh(run);
            }
            if (run.Online)
                run.Daily.AddOnline(delta);
        }

        private void AfterDailyChange()
        {
            SpendAndAnnounce();
            RefreshWeaponProgress();
            UpdateLens();
        }

        private DailyReward[] ClaimAttendance()
        {
            DailyReward[] granted = run.Daily.ClaimAttendance(run);
            if (granted == null)
                return null;
            CleanupAudio.Play(Sfx.MissionClaim);
            AfterDailyChange();
            return granted;
        }

        private void ClaimDailyChest(bool weekly, int chest)
        {
            if (!run.Daily.TryClaimChest(run, weekly, chest))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            AfterDailyChange();
        }

        private void RerollDaily(int slot)
        {
            if (!run.Daily.TryReroll(slot, run.Wallet))
                return;
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        private void UnlockPremium()
        {
            if (!run.Daily.TryUnlockPremium(run.Wallet))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        /// <summary>일일 추가 보상. 광고면 끝까지 본 뒤에만, 패스(개발 빌드는 테스트 패스)면 바로 준다.</summary>
        private async void ClaimDailyAd(bool withAd)
        {
            if (!run.Daily.AdAvailable || showingDailyAd)
                return;
            if (withAd)
            {
                if (!RewardedTestAd.Available)
                    return;
                showingDailyAd = true;
                bool earned;
                try
                {
                    earned = await RewardedTestAd.Show();
                }
                finally
                {
                    showingDailyAd = false;
                }
                if (!this || !earned)
                    return;
            }
            else if (!CleanupDaily.HasAdPass() && !Debug.isDebugBuild && !Application.isEditor)
                return;
            if (!run.Daily.TryClaimAd(run))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            AfterDailyChange();
        }
    }
}
