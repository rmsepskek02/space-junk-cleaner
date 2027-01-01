using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>보스 도전 버튼과 창(12-26). 첫 보스를 이긴 뒤 상점 아래에 버튼이 생긴다.</summary>
    internal sealed partial class CleanupHud
    {
        private const float ChallengeRowHeight = 58f;

        private Button challengeButton;
        private GameObject challengeBadge;
        private TextMeshProUGUI challengeBadgeLabel;
        private GameObject challengeOverlay;
        private Image challengeArt;
        private TextMeshProUGUI challengeBoss;
        private TextMeshProUGUI challengePattern;
        private TextMeshProUGUI challengeRuleName;
        private TextMeshProUGUI challengeRuleText;
        private TextMeshProUGUI challengeStatus;
        private Button challengeQuit;
        private readonly (Button Button, TextMeshProUGUI Label, TextMeshProUGUI Reward)[] challengeRows =
            new (Button, TextMeshProUGUI, TextMeshProUGUI)[CleanupChallenge.LevelCount];
        private float challengeTick;

        public event Action<ChallengeLevel> ChallengeStarted;
        public event Action ChallengeQuit;
        /// <summary>지금 도전할 수 없는 까닭(할 수 있으면 null).</summary>
        public Func<string> ChallengeBlock;

        /// <summary>도전 중에 스테이지 이름 자리에 보일 글. 도전 중이 아니면 null.</summary>
        public string ChallengeTitle { get; set; }

        public bool IsChallengeOpen => challengeOverlay && challengeOverlay.activeSelf;

        private void BuildChallengeButton()
        {
            (challengeButton, _) = AddButton(safeAreaRoot, "Challenge button", Rail, OpenChallenge);
            var rect = (RectTransform)challengeButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(54f, 54f);
            // 상점 버튼(-232, 높이 54) 바로 아래.
            rect.anchoredPosition = new Vector2(-14f, -292f);
            IconImage(rect, UiArt.IconChallenge, 40f, Vector2.zero);
            if (!UiArt.IconChallenge)
                AddLabel(rect, "보스\n도전", 14, Color.white, TextAlignmentOptions.Center, 0.5f, -25f, 25f, bold: true);

            // 오늘 남은 보상 수(금색 점). 임무의 빨간 점과 같은 자리.
            RectTransform badge = AddPanel("Challenge badge", rect, Gold, UiArt.Button);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 1f);
            badge.sizeDelta = new Vector2(22f, 20f);
            badge.anchoredPosition = new Vector2(6f, 6f);
            challengeBadge = badge.gameObject;
            challengeBadgeLabel = AddLabel(badge, "", 14, Ink, TextAlignmentOptions.Center, 0.5f, -10f, 10f, bold: true);
            challengeBadgeLabel.rectTransform.offsetMin = new Vector2(0f, -10f);
            challengeBadgeLabel.rectTransform.offsetMax = new Vector2(0f, 10f);
            challengeButton.gameObject.SetActive(false);
        }

        private void BuildChallengeWindow()
        {
            RectTransform dim = Overlay("Challenge overlay", 0.55f);
            challengeOverlay = dim.gameObject;
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseChallenge);

            RectTransform window = AddFrame("Challenge window", dim);
            StretchRow(window, 0.5f, -276f, 276f, 20f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "보스 도전", 23, Color.white, TextAlignmentOptions.Left, 1f, -54f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close challenge", Rail, CloseChallenge);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);

            // 오늘의 보스.
            RectTransform art = MakeRect("Challenge boss art", window);
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 1f);
            art.sizeDelta = new Vector2(92f, 92f);
            art.anchoredPosition = new Vector2(20f, -64f);
            challengeArt = art.gameObject.AddComponent<Image>();
            challengeArt.preserveAspect = true;
            challengeArt.raycastTarget = false;
            TextMeshProUGUI today = AddLabel(window, "오늘의 보스", 14, Muted, TextAlignmentOptions.Left, 1f, -88f, -66f);
            challengeBoss = AddLabel(window, "", 21, Color.white, TextAlignmentOptions.Left, 1f, -120f, -90f, bold: true);
            challengeBoss.enableAutoSizing = true;
            challengeBoss.fontSizeMin = 14f;
            challengeBoss.fontSizeMax = 21f;
            challengePattern = AddLabel(window, "", 15, Short, TextAlignmentOptions.Left, 1f, -146f, -122f);
            foreach (TextMeshProUGUI label in new[] { today, challengeBoss, challengePattern })
            {
                label.rectTransform.offsetMin = new Vector2(126f, label.rectTransform.offsetMin.y);
                label.rectTransform.offsetMax = new Vector2(-16f, label.rectTransform.offsetMax.y);
            }

            // 오늘의 조건.
            RectTransform rule = AddPanel("Challenge rule", window, new Color(0.05f, 0.09f, 0.13f, 0.9f), UiArt.Button);
            StretchRow(rule, 1f, -240f, -166f, 16f);
            challengeRuleName = AddLabel(rule, "", 17, Gold, TextAlignmentOptions.Left, 1f, -32f, -8f, bold: true);
            challengeRuleText = AddLabel(rule, "", 14, Color.white, TextAlignmentOptions.TopLeft, 1f, -70f, -34f);
            challengeRuleText.textWrappingMode = TextWrappingModes.Normal;

            for (int i = 0; i < challengeRows.Length; i++)
            {
                var level = (ChallengeLevel)i;
                float top = -250f - i * ChallengeRowHeight;
                RectTransform row = AddPanel("Challenge row", window, Rail, UiArt.Button);
                StretchRow(row, 1f, top - ChallengeRowHeight + 6f, top, 16f);
                AddLabel(row, CleanupChallenge.Name(level), 17, Color.white, TextAlignmentOptions.Left, 0.5f, -14f, 14f, bold: true);
                TextMeshProUGUI reward = AddLabel(row, "", 16, Color.white, TextAlignmentOptions.Left, 0.5f, -14f, 14f, bold: true);
                reward.rectTransform.offsetMin = new Vector2(92f, -14f);
                (Button start, _) = AddButton(row, "Start challenge " + level, Mint, () => ChallengeStarted?.Invoke(level));
                var startRect = (RectTransform)start.transform;
                startRect.anchorMin = startRect.anchorMax = startRect.pivot = new Vector2(1f, 0.5f);
                startRect.sizeDelta = new Vector2(84f, 40f);
                startRect.anchoredPosition = new Vector2(-8f, 0f);
                TextMeshProUGUI label = AddLabel(startRect, "도전", 17, Ink, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
                challengeRows[i] = (start, label, reward);
            }

            float bottom = -250f - challengeRows.Length * ChallengeRowHeight;
            challengeStatus = AddLabel(window, "", 15, Muted, TextAlignmentOptions.Center, 1f, bottom - 28f, bottom - 4f, bold: true);
            challengeStatus.enableAutoSizing = true;
            challengeStatus.fontSizeMin = 11f;
            challengeStatus.fontSizeMax = 15f;
            TextMeshProUGUI note = AddLabel(window,
                "몇 번이든 도전할 수 있어요. 모자란 강화는 빌려줘요.\n도전하는 동안 원래 청소는 멈추고, 져도 잃는 것은 없어요.",
                13, Muted, TextAlignmentOptions.Center, 1f, bottom - 72f, bottom - 32f);
            note.textWrappingMode = TextWrappingModes.Normal;
            (challengeQuit, _) = AddButton(window, "Quit challenge", Rail, () => ChallengeQuit?.Invoke());
            StretchRow((RectTransform)challengeQuit.transform, 1f, bottom - 116f, bottom - 76f, 60f);
            AddLabel(challengeQuit.transform, "도전 그만두기", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            challengeOverlay.SetActive(false);
        }

        public void OpenChallenge()
        {
            if (!challengeOverlay || lastRun == null || lastRun.Daily.ChallengeChapter < 1)
                return;
            challengeOverlay.SetActive(true);
            RefreshChallenge(lastRun);
        }

        public void CloseChallenge()
        {
            if (challengeOverlay)
                challengeOverlay.SetActive(false);
        }

        private void TickChallenge(float delta)
        {
            if (!IsChallengeOpen || lastRun == null || (challengeTick -= delta) > 0f)
                return;
            challengeTick = 0.25f;
            RefreshChallenge(lastRun);
        }

        private void RefreshChallenge(CleanupRun run)
        {
            CleanupDaily daily = run.Daily;
            bool open = daily.ChallengeChapter > 0;
            challengeButton.gameObject.SetActive(open);
            // 부스터 남은 시간은 맨 아래 버튼 밑에 보인다.
            ((RectTransform)boosterTag.transform).anchoredPosition = new Vector2(0f, open ? -64f : -4f);
            if (!open)
                return;
            bool fighting = ChallengeTitle != null;
            // 도전 중이면 버튼을 민트색으로 켜고, 오늘 보상이 남아 있으면 남은 수를 보인다.
            ((Image)challengeButton.targetGraphic).color = fighting ? Mint : Rail;
            challengeBadge.SetActive(daily.ChallengeRewardsLeft > 0);
            challengeBadgeLabel.text = daily.ChallengeRewardsLeft.ToString();
            if (!IsChallengeOpen)
                return;

            var boss = new StageInfo(daily.ChallengeChapter * CleanupStage.StagesPerChapter);
            challengeArt.sprite = CleanupArt.BossArt(boss);
            challengeArt.enabled = challengeArt.sprite;
            challengeBoss.text = CleanupBoss.Name(boss);
            var hints = new System.Collections.Generic.List<string>();
            foreach (BossKind pattern in CleanupBoss.Patterns(boss))
                hints.Add(CleanupBoss.Hint(pattern));
            challengePattern.text = string.Join(" · ", hints);
            challengeRuleName.text = "오늘의 조건 · " + CleanupChallenge.Name(daily.ChallengeRule);
            challengeRuleText.text = CleanupChallenge.Explain(daily.ChallengeRule);

            string block = fighting ? "도전하고 있어요" : ChallengeBlock?.Invoke();
            for (int i = 0; i < challengeRows.Length; i++)
            {
                (Button button, TextMeshProUGUI label, TextMeshProUGUI reward) = challengeRows[i];
                reward.alpha = daily.ChallengeRewardsLeft > 0 ? 1f : 0.35f;
                reward.text = CleanupDaily.Text(run, CleanupChallenge.RewardsFor((ChallengeLevel)i)).Replace("\n", "   ");
                button.interactable = block == null;
                ((Image)button.targetGraphic).color = block == null ? Mint : Rail;
                label.color = block == null ? Ink : Muted;
            }
            string next = "다음 보스까지 " + Remaining(CleanupDaily.SecondsToNextDay(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            bool rewards = daily.ChallengeRewardsLeft > 0;
            challengeStatus.text = block ?? (rewards
                ? $"오늘 남은 보상 {daily.ChallengeRewardsLeft} / {CleanupChallenge.RewardsPerDay} · {next}"
                : $"오늘 보상은 다 받았어요 · {next}");
            challengeStatus.color = block == null ? Muted : Short;
            challengeQuit.gameObject.SetActive(fighting);
        }
    }
}
