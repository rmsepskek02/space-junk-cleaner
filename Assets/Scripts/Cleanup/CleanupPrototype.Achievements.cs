using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 업적과 칭호(12-15 5단계). 업적 탭에서 받은 보상을 저장하고, 외형 탭에서 고른 칭호를 로봇 위에 띄운다.
    /// 로봇은 이동 방향으로 돌기 때문에 칭호 글자는 로봇 자식이 아니라 따로 두고 위치만 따라간다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private const float TitleLift = 0.62f;
        private const float AchievementCheckSeconds = 1f;
        private static readonly Color AchievementColor = new(1f, 0.84f, 0.42f);
        private static readonly Color DailyDoneColor = new(0.43f, 1f, 0.85f);
        /// <summary>띠 알림 차례에 쌓아 둘 최대 수. 넘으면 오래된 것보다 새 것을 버린다.</summary>
        private const int MaxNotices = 6;
        private TextMeshPro robotTitle;
        private string robotTitleShown;
        // 이미 알린(또는 앱을 켤 때 이미 달성해 있던) 업적. 저장하지 않는다.
        private HashSet<string> achievementsSeen;
        private float achievementCheck;
        // 클라우드 저장·QA 불러오기는 회차 객체를 바꾸므로 바뀌면 다시 연결한다.
        private CleanupRun newsRun;

        private void HookAchievements()
        {
            hud.AchievementClaimed += ClaimAchievement;
            hud.TitleChosen += ChooseTitle;
        }

        private void Notify(string text, Color color)
        {
            if (notices.Count < MaxNotices)
                notices.Enqueue((text, color));
        }

        /// <summary>새로 달성한 업적을 띠로 알린다. 1초마다 본다. 처음 보는 프레임에는 지금 달성분을 본 것으로만 적는다.</summary>
        private void TickAchievementNews(float delta)
        {
            if (newsRun != run)
            {
                newsRun = run;
                achievementsSeen = null;
                run.Daily.TaskCompleted = (weekly, title) =>
                    Notify($"{(weekly ? "주간" : "일일")} 임무 완료 · {title}", DailyDoneColor);
                run.DebrisCounts.FirstSeen = NoteCollection;
            }
            achievementCheck -= delta;
            if (achievementCheck > 0f && achievementsSeen != null)
                return;
            achievementCheck = AchievementCheckSeconds;
            bool first = achievementsSeen == null;
            achievementsSeen ??= new HashSet<string>();
            Achievement fresh = null;
            int count = 0;
            foreach (Achievement achievement in CleanupAchievements.All)
            {
                if (run.Achievements.State(run, achievement) != MissionState.Claimable || !achievementsSeen.Add(achievement.Id))
                    continue;
                fresh ??= achievement;
                count++;
            }
            if (first || count == 0)
                return;
            Notify(count == 1 ? $"업적 달성 · {fresh.Title}" : $"업적 {count}개 달성", AchievementColor);
        }

        private void ClaimAchievement(string id)
        {
            if (!run.Achievements.TryClaim(run, CleanupAchievements.Find(id)))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            Achievement claimed = CleanupAchievements.Find(id);
            if (claimed.Honor != null)
                Notify($"새 칭호 「{claimed.Honor}」 · 외형 탭에서 달기", AchievementColor);
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        private void ChooseTitle(string honor)
        {
            if (!run.Achievements.SetTitle(honor))
                return;
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        private void TickTitle(float delta)
        {
            TickAchievementNews(delta);
            string title = run.Achievements.Title;
            if (title != robotTitleShown)
            {
                robotTitleShown = title;
                if (!robotTitle && title != null && robot)
                {
                    robotTitle = new GameObject("Robot title").AddComponent<TextMeshPro>();
                    robotTitle.font = UiFonts.BoldOutline;
                    robotTitle.fontSize = 2.6f;
                    robotTitle.alignment = TextAlignmentOptions.Center;
                    robotTitle.textWrappingMode = TextWrappingModes.NoWrap;
                    robotTitle.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
                    robotTitle.color = new Color(1f, 0.84f, 0.42f);
                    robotTitle.sortingOrder = 8;
                }
                if (robotTitle)
                {
                    robotTitle.text = title ?? "";
                    robotTitle.gameObject.SetActive(title != null);
                }
            }
            if (robotTitle && robotTitle.gameObject.activeSelf && robot)
                robotTitle.transform.position = robot.position + new Vector3(0f, TitleLift * robot.localScale.y, 0f);
        }
    }
}
