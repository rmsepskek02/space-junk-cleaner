using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal enum MissionTab { Attendance, Daily, Weekly, Growth, Achievement }

    /// <summary>
    /// 임무 창의 일일·주간 탭(12-14 2단계). 위쪽에 활동 점수와 단계 상자 5개, 그 아래 일일 추가 보상(광고) 줄 또는 주간 프리미엄 줄,
    /// 그 아래 임무 줄. 임무를 채우면 점수가 자동으로 쌓이고 상자를 눌러 받는다. 성장 탭은 기존 안내·반복 임무다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float DailyHeaderHeight = 132f;
        private const float DailyExtraHeight = 62f;
        private const float DailyRowHeight = 62f;

        /// <summary>상자 받기(주간 여부, 상자 번호).</summary>
        public event System.Action<bool, int> DailyChestClaimed;
        /// <summary>무작위 일일 임무 교체(칸 번호).</summary>
        public event System.Action<int> DailyRerolled;
        /// <summary>주간 프리미엄 줄 열기.</summary>
        public event System.Action PremiumUnlocked;
        /// <summary>일일 추가 보상 받기(true면 광고를 본 뒤, false면 패스로 바로).</summary>
        public event System.Action<bool> DailyAdClaimed;

        private sealed class DailyPage
        {
            public RectTransform List;
            public TextMeshProUGUI Points;
            public TextMeshProUGUI Reset;
            public RectTransform Fill;
            public readonly (Button Button, TextMeshProUGUI Label)[] Chests = new (Button, TextMeshProUGUI)[CleanupDaily.ChestCount];
            public TextMeshProUGUI ExtraText;
            public Button ExtraA;
            public TextMeshProUGUI ExtraALabel;
            public Button ExtraB;
            public TextMeshProUGUI ExtraBLabel;
            public readonly System.Collections.Generic.List<(TextMeshProUGUI Title, TextMeshProUGUI Progress, RectTransform Fill,
                Image Back, Button Action, TextMeshProUGUI ActionLabel)> Rows = new();
        }

        private readonly DailyPage dailyPage = new();
        private readonly DailyPage weeklyPage = new();
        private readonly (Button Button, TextMeshProUGUI Label)[] missionTabs = new (Button, TextMeshProUGUI)[5];
        private static readonly string[] MissionTabNames = { "출석", "일일", "주간", "성장", "업적" };
        private MissionTab missionTab;
        private (int Version, int Wallet, int Minute, MissionTab Tab, int Stage) dailyDrawn;

        public MissionTab CurrentMissionTab => missionTab;
        private int dailyBadgeVersion = -1;

        /// <summary>켜 두기 시간처럼 Refresh 없이 바뀌는 일일 기록을 배지와 열린 창에 반영한다.</summary>
        private void TickDaily()
        {
            if (lastRun == null)
                return;
            if (dailyBadgeVersion != lastRun.Daily.Version)
            {
                dailyBadgeVersion = lastRun.Daily.Version;
                RefreshMissions(lastRun);
            }
            else if (IsMissionOpen && missionTab is MissionTab.Attendance or MissionTab.Daily or MissionTab.Weekly)
                RefreshDaily(lastRun);
        }

        private void BuildMissionTabs(RectTransform window)
        {
            for (int i = 0; i < missionTabs.Length; i++)
            {
                var tab = (MissionTab)i;
                (Button button, _) = AddButton(window, "Mission tab " + i, Rail, () => SelectMissionTab(tab));
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(i / (float)missionTabs.Length, 1f);
                rect.anchorMax = new Vector2((i + 1) / (float)missionTabs.Length, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 16f : 3f, -102f);
                rect.offsetMax = new Vector2(i == missionTabs.Length - 1 ? -16f : -3f, -64f);
                TextMeshProUGUI label = AddLabel(rect, MissionTabNames[i], 17, Muted, TextAlignmentOptions.Center, 0.5f, -15f, 15f, bold: true);
                label.rectTransform.offsetMin = new Vector2(0f, -15f);
                label.rectTransform.offsetMax = new Vector2(0f, 15f);
                missionTabs[i] = (button, label);
            }
        }

        private void BuildDailyPages(RectTransform viewport)
        {
            BuildAttendancePage(viewport);
            BuildDailyPage(dailyPage, viewport, weekly: false);
            BuildDailyPage(weeklyPage, viewport, weekly: true);
        }

        private void BuildDailyPage(DailyPage page, RectTransform viewport, bool weekly)
        {
            RectTransform list = MakeRect(weekly ? "Weekly list" : "Daily list", viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            page.List = list;

            // 점수와 초기화까지 남은 시간.
            page.Points = AddLabel(list, "", 18, Color.white, TextAlignmentOptions.Left, 1f, -32f, -6f, bold: true);
            page.Points.rectTransform.offsetMin = new Vector2(20f, -32f);
            page.Reset = AddLabel(list, "", 13, Muted, TextAlignmentOptions.Right, 1f, -30f, -8f);
            page.Reset.rectTransform.offsetMax = new Vector2(-20f, -8f);
            RectTransform bar = AddPanel("Points bar", list, new Color(0.05f, 0.09f, 0.13f, 0.9f));
            StretchRow(bar, 1f, -46f, -38f, 20f);
            page.Fill = AddPanel("Points fill", bar, Gold);
            page.Fill.anchorMin = Vector2.zero;
            page.Fill.anchorMax = new Vector2(0f, 1f);
            page.Fill.offsetMin = page.Fill.offsetMax = Vector2.zero;
            for (int chest = 0; chest < CleanupDaily.ChestCount; chest++)
            {
                int index = chest;
                (Button button, _) = AddButton(list, "Chest " + chest, Rail, () => ClaimChestButton(weekly, index));
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(chest / 5f, 1f);
                rect.anchorMax = new Vector2((chest + 1) / 5f, 1f);
                rect.offsetMin = new Vector2(chest == 0 ? 16f : 3f, -DailyHeaderHeight + 4f);
                rect.offsetMax = new Vector2(chest == 4 ? -16f : -3f, -54f);
                TextMeshProUGUI label = AddLabel(rect, "", 13, Muted, TextAlignmentOptions.Center, 0.5f, -36f, 36f, bold: true);
                label.rectTransform.offsetMin = new Vector2(2f, -36f);
                label.rectTransform.offsetMax = new Vector2(-2f, 36f);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.enableAutoSizing = true;
                label.fontSizeMin = 9;
                label.fontSizeMax = 13;
                page.Chests[chest] = (button, label);
            }

            // 일일 추가 보상(광고) 또는 주간 프리미엄 줄.
            float top = -DailyHeaderHeight - 4f;
            RectTransform extra = AddPanel(weekly ? "Premium row" : "Ad bonus row", list, VioletRow, UiArt.Button);
            StretchRow(extra, 1f, top - DailyExtraHeight + 6f, top, 14f);
            page.ExtraText = AddLabel(extra, "", 14, Color.white, TextAlignmentOptions.Left, 0.5f, -24f, 24f, bold: true);
            page.ExtraText.textWrappingMode = TextWrappingModes.Normal;
            // 한글은 낱말(띄어쓰기) 단위로 줄을 바꾸고(TMP 설정), 넘치면 글자를 줄인다(AND-T18).
            page.ExtraText.enableAutoSizing = true;
            page.ExtraText.fontSizeMin = 11;
            page.ExtraText.fontSizeMax = 14;
            page.ExtraText.rectTransform.offsetMin = new Vector2(12f, -24f);
            page.ExtraText.rectTransform.offsetMax = new Vector2(weekly ? -136f : -232f, 24f);
            (page.ExtraA, page.ExtraALabel) = ExtraButton(extra, weekly ? "Unlock premium" : "Ad bonus ad", -10f,
                weekly ? () => PremiumUnlocked?.Invoke() : () => DailyAdClaimed?.Invoke(true));
            if (!weekly)
                (page.ExtraB, page.ExtraBLabel) = ExtraButton(extra, "Ad bonus pass", -122f, () => DailyAdClaimed?.Invoke(false));

            top -= DailyExtraHeight;
            int count = weekly ? CleanupDaily.WeeklyTasks.Length : CleanupDaily.DailyTaskCount;
            for (int i = 0; i < count; i++)
            {
                int slot = i - CleanupDaily.FixedTasks.Length;
                RectTransform row = AddPanel("Daily row", list, Rail, UiArt.Button);
                StretchRow(row, 1f, top - DailyRowHeight + 6f, top, 14f);
                TextMeshProUGUI title = AddLabel(row, "", 15, Color.white, TextAlignmentOptions.Left, 1f, -30f, -6f, bold: true);
                title.rectTransform.offsetMin = new Vector2(14f, -30f);
                title.rectTransform.offsetMax = new Vector2(-110f, -6f);
                TextMeshProUGUI progress = AddLabel(row, "", 12, Muted, TextAlignmentOptions.Left, 1f, -46f, -30f);
                progress.rectTransform.offsetMin = new Vector2(14f, -46f);
                progress.rectTransform.offsetMax = new Vector2(-110f, -30f);
                RectTransform rowBar = AddPanel("Daily bar", row, new Color(0.05f, 0.09f, 0.13f, 0.9f));
                rowBar.anchorMin = Vector2.zero;
                rowBar.anchorMax = new Vector2(1f, 0f);
                rowBar.offsetMin = new Vector2(14f, 7f);
                rowBar.offsetMax = new Vector2(-110f, 12f);
                RectTransform fill = AddPanel("Daily fill", rowBar, Mint);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                UnityAction act = !weekly && slot >= 0 ? () => DailyRerolled?.Invoke(slot) : null;
                (Button action, TextMeshProUGUI actionLabel) = ExtraButton(row, "Daily action", -8f, act ?? (() => { }));
                ((RectTransform)action.transform).sizeDelta = new Vector2(92f, 40f);
                page.Rows.Add((title, progress, fill, row.GetComponent<Image>(), action, actionLabel));
                top -= DailyRowHeight;
            }
            TextMeshProUGUI note = AddLabel(list, weekly
                    ? "주간 임무는 월요일 오전 9시에 새로 시작해요."
                    : "일일 임무는 매일 오전 9시에 새로 시작해요. 앱을 켜 둔 동안만 진행돼요.",
                12, Muted, TextAlignmentOptions.Center, 1f, top - 28f, top - 6f);
            note.textWrappingMode = TextWrappingModes.Normal;
            list.sizeDelta = new Vector2(0f, -top + 36f);
            list.gameObject.SetActive(false);
        }

        private static (Button, TextMeshProUGUI) ExtraButton(RectTransform parent, string name, float x, UnityAction onClick)
        {
            (Button button, _) = AddButton(parent, name, Mint, onClick);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(108f, 42f);
            rect.anchoredPosition = new Vector2(x, 0f);
            TextMeshProUGUI label = AddLabel(rect, "", 14, Ink, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            label.rectTransform.offsetMin = new Vector2(2f, -20f);
            label.rectTransform.offsetMax = new Vector2(-2f, 20f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 14;
            return (button, label);
        }

        /// <summary>상자를 받고 상자 위에 받은 보상 글을 띄운다(12-15 다듬기).</summary>
        private void ClaimChestButton(bool weekly, int chest)
        {
            CleanupRun run = lastRun;
            if (run == null)
                return;
            bool ready = run.Daily.ChestReady(weekly, chest);
            bool premium = weekly && run.Daily.PremiumReady(chest);
            if (!ready && !premium)
                return;
            // 받기 전에 글을 만든다(적립 칩 단위는 지금 챕터라 받은 뒤에도 같지만 순서를 고정한다).
            var lines = new System.Collections.Generic.List<string>();
            if (ready)
                foreach (DailyReward reward in (weekly ? CleanupDaily.WeeklyChests : CleanupDaily.DailyChests)[chest])
                    lines.Add("+" + CleanupDaily.Text(run, reward));
            if (premium)
                foreach (DailyReward reward in CleanupDaily.PremiumChests[chest])
                    lines.Add("프리미엄 +" + CleanupDaily.Text(run, reward));
            DailyChestClaimed?.Invoke(weekly, chest);
            DailyPage page = weekly ? weeklyPage : dailyPage;
            ShowMissionFloat(page.Chests[chest].Button.transform.position, string.Join("\n", lines), Gold);
        }

        public void SelectMissionTab(MissionTab tab)
        {
            missionTab = tab;
            dailyDrawn = default;
            missionList.gameObject.SetActive(tab is MissionTab.Growth or MissionTab.Achievement);
            attendanceList.gameObject.SetActive(tab == MissionTab.Attendance);
            ShowCollectionEntry(tab == MissionTab.Achievement);
            dailyPage.List.gameObject.SetActive(tab == MissionTab.Daily);
            weeklyPage.List.gameObject.SetActive(tab == MissionTab.Weekly);
            missionScroll.content = tab switch
            {
                MissionTab.Attendance => attendanceList,
                MissionTab.Daily => dailyPage.List,
                MissionTab.Weekly => weeklyPage.List,
                _ => missionList
            };
            missionScroll.verticalNormalizedPosition = 1f;
            if (lastRun != null)
                RefreshMissions(lastRun);
        }

        /// <summary>탭 이름에 받을 보상 표시("!").</summary>
        private void PaintMissionTabs(CleanupRun run)
        {
            int[] counts =
            {
                run.Daily.AttendanceReady ? 1 : 0,
                run.Daily.ClaimableCount(false),
                run.Daily.ClaimableCount(true),
                run.Missions.ClaimableCount(run),
                run.Achievements.ClaimableCount(run)
            };
            for (int i = 0; i < missionTabs.Length; i++)
            {
                bool selected = i == (int)missionTab;
                ((Image)missionTabs[i].Button.targetGraphic).color = selected ? Lilac : Rail;
                missionTabs[i].Label.color = selected ? Ink : Muted;
                bool mark = counts[i] > 0 || (i == (int)MissionTab.Achievement && run.Collection.AnyClaimable);
                missionTabs[i].Label.text = mark ? $"{MissionTabNames[i]} <color=#FFD66B>!</color>" : MissionTabNames[i];
            }
            if (claimAllButton)
            {
                bool any = counts[(int)missionTab] > 0;
                claimAllButton.interactable = any;
                ((Image)claimAllButton.targetGraphic).color = any ? Mint : Rail;
                claimAllLabel.color = any ? Ink : Muted;
            }
        }

        private static string Remaining(double seconds)
        {
            int minutes = Mathf.Max(0, (int)(seconds / 60d));
            return minutes >= 60 * 24 ? $"{minutes / (60 * 24)}일 {minutes / 60 % 24}시간" :
                minutes >= 60 ? $"{minutes / 60}시간 {minutes % 60}분" : $"{minutes}분";
        }

        private void RefreshDaily(CleanupRun run)
        {
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var drawn = (run.Daily.Version, run.Wallet.Version, (int)(now / 60000L), missionTab, run.Stage);
            if (drawn == dailyDrawn)
                return;
            dailyDrawn = drawn;
            PaintMissionTabs(run);
            if (missionTab == MissionTab.Attendance)
            {
                RefreshAttendance(run, now);
                return;
            }
            bool weekly = missionTab == MissionTab.Weekly;
            DailyPage page = weekly ? weeklyPage : dailyPage;
            CleanupDaily daily = run.Daily;
            int points = weekly ? daily.WeeklyPoints : daily.DailyPoints;
            int max = CleanupDaily.ChestCount * CleanupDaily.ChestStep;
            page.Points.text = $"{(weekly ? "주간 점수" : "활동 점수")} {Mathf.Min(points, max)} / {max}";
            page.Reset.text = "초기화까지 " + Remaining(weekly ? CleanupDaily.SecondsToNextWeek(now) : CleanupDaily.SecondsToNextDay(now));
            page.Fill.anchorMax = new Vector2(Mathf.Clamp01(points / (float)max), 1f);

            for (int chest = 0; chest < CleanupDaily.ChestCount; chest++)
            {
                bool claimed = daily.ChestClaimed(weekly, chest) && (!weekly || !daily.Premium || daily.PremiumClaimed(chest));
                bool ready = daily.ChestReady(weekly, chest) || (weekly && daily.PremiumReady(chest));
                string rewards = CleanupDaily.Text(run, (weekly ? CleanupDaily.WeeklyChests : CleanupDaily.DailyChests)[chest]);
                if (weekly && daily.Premium)
                    rewards += $"\n<color=#C0A8FF>+{CleanupDaily.Text(run, CleanupDaily.PremiumChests[chest]).Replace("\n", " +")}</color>";
                (Button button, TextMeshProUGUI label) = page.Chests[chest];
                button.interactable = ready;
                ((Image)button.targetGraphic).color = ready ? Gold : claimed ? new Color(0.2f, 0.42f, 0.4f) : Rail;
                label.color = ready ? Ink : claimed ? Mint : Muted;
                label.text = $"{CleanupDaily.ChestPoints(chest)}점\n{(claimed ? "받음" : rewards)}";
            }

            if (weekly)
            {
                page.ExtraText.text = daily.Premium
                    ? "프리미엄 보상 줄이 열렸어요. 상자마다 보라색 보상을 더 받아요."
                    : $"프리미엄 보상 줄 · 이번 주 상자마다 고철·조각·적립 칩을 더 받아요.\n<size=12><color=#A8C7DE>보유 {UiIcons.Cells(run.Wallet.Cells)}</color></size>";
                bool can = !daily.Premium && run.Wallet.Cells >= CleanupDaily.PremiumWeeklyCells;
                SetExtra(page.ExtraA, page.ExtraALabel, daily.Premium ? "해금 완료" : $"해금 · {UiIcons.Cells(CleanupDaily.PremiumWeeklyCells)}", can);
            }
            else
            {
                bool available = daily.AdAvailable;
                page.ExtraText.text = available
                    ? $"추가 보상 {daily.AdsToday} / {CleanupDaily.AdsPerDay}\n<size=12><color=#A8C7DE>다음: {CleanupDaily.Text(run, daily.NextAdReward)}</color></size>"
                    : $"추가 보상 {CleanupDaily.AdsPerDay} / {CleanupDaily.AdsPerDay}\n<size=12><color=#A8C7DE>내일 다시 받을 수 있어요.</color></size>";
                bool adShown = RewardedTestAd.Available;
                // 광고 패스(Codex 연결 전에는 개발 빌드 테스트 패스)면 영상 없이 받는다.
                bool pass = CleanupDaily.HasAdPass() || Debug.isDebugBuild || Application.isEditor;
                page.ExtraA.gameObject.SetActive(adShown);
                SetExtra(page.ExtraA, page.ExtraALabel, "광고 보고 받기", available);
                page.ExtraB.gameObject.SetActive(pass);
                SetExtra(page.ExtraB, page.ExtraBLabel, CleanupDaily.HasAdPass() ? "바로 받기" : "테스트 패스", available);
                ((RectTransform)page.ExtraB.transform).anchoredPosition = new Vector2(adShown ? -122f : -10f, 0f);
            }

            for (int i = 0; i < page.Rows.Count; i++)
            {
                var row = page.Rows[i];
                DailyTask task = weekly ? CleanupDaily.WeeklyTasks[i] : daily.DailyTask(i);
                int value = weekly ? daily.WeeklyStatValue(task.Stat) : daily.DailyStatValue(task.Stat);
                bool done = value >= task.Target;
                row.Title.text = $"{task.Title}  <size=12><color=#FFD66B>+{task.Points}점</color></size>";
                row.Title.color = done ? Muted : Color.white;
                row.Progress.text = done ? "완료" : CleanupDaily.Progress(task, value);
                row.Fill.anchorMax = new Vector2(Mathf.Clamp01(value / (float)task.Target), 1f);
                row.Back.color = done ? new Color(0.1f, 0.15f, 0.2f) : Rail;
                int slot = i - CleanupDaily.FixedTasks.Length;
                if (!weekly && slot >= 0 && !done)
                {
                    int cost = daily.RerollCost;
                    bool can = cost == 0 || run.Wallet.Cells >= cost;
                    SetExtra(row.Action, row.ActionLabel, cost == 0 ? "무료 교체" : $"교체 {UiIcons.Cells(cost)}", can);
                }
                else
                {
                    SetExtra(row.Action, row.ActionLabel, done ? "완료" : "진행 중", false);
                    if (done)
                        row.ActionLabel.color = Mint;
                }
            }
        }

        private static void SetExtra(Button button, TextMeshProUGUI label, string text, bool enabled)
        {
            button.interactable = enabled;
            ((Image)button.targetGraphic).color = enabled ? Mint : Rail;
            label.text = text;
            label.color = enabled ? Ink : Muted;
        }
    }
}
