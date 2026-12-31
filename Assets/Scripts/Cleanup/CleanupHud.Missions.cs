using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 임무 버튼과 임무 창 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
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

            // 출석 | 일일 | 주간 | 성장(안내·반복) 탭(12-14 2단계).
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
            BuildCollectionEntry(window);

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
            // 받을 것이 있는 탭을 먼저(출석 → 일일 → 주간 → 성장), 없으면 일일.
            CleanupRun run = lastRun;
            SelectMissionTab(run.Daily.AttendanceReady ? MissionTab.Attendance
                : run.Daily.ClaimableCount(false) > 0 ? MissionTab.Daily
                : run.Daily.ClaimableCount(true) > 0 ? MissionTab.Weekly
                : run.Missions.ClaimableCount(run) > 0 ? MissionTab.Growth
                : run.Achievements.ClaimableCount(run) > 0 || run.Collection.AnyClaimable ? MissionTab.Achievement : MissionTab.Daily);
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
            int claimable = run.Missions.ClaimableCount(run) + run.Achievements.ClaimableCount(run) + run.Daily.ClaimableCount(false) + run.Daily.ClaimableCount(true) +
                (run.Daily.AttendanceReady ? 1 : 0) + (run.Collection.AnyClaimable ? 1 : 0);
            if (claimable > missionClaimable)
                missionPulse = 0f;
            missionClaimable = claimable;
            missionBadge.SetActive(claimable > 0);
            missionBadgeLabel.text = claimable.ToString();
            if (!IsMissionOpen)
                return;
            if (missionTab is MissionTab.Attendance or MissionTab.Daily or MissionTab.Weekly)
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
    }
}
