using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 임무 창의 업적 탭(12-15 5단계). 성장 탭과 같은 줄 모양을 쓰고, 보상(셀·조각·칭호)은 진행 줄에 적는다.
    /// 같은 묶음의 다음 단계는 앞 단계를 받아야 보인다(진행 중인 줄은 묶음마다 하나).
    /// </summary>
    internal sealed partial class CleanupHud
    {
        /// <summary>업적 받기(업적 Id).</summary>
        public event System.Action<string> AchievementClaimed;

        private readonly List<Achievement> achievementViews = new();

        /// <summary>테스트용: 업적 탭에 지금 보이는 업적 Id.</summary>
        public IReadOnlyList<string> AchievementRowIds
        {
            get
            {
                var ids = new List<string>();
                foreach (Achievement achievement in achievementViews)
                    ids.Add(achievement.Id);
                return ids;
            }
        }

        private void RefreshAchievements(CleanupRun run)
        {
            PaintMissionTabs(run);
            CleanupAchievements achievements = run.Achievements;
            achievementViews.Clear();
            achievementViews.AddRange(achievements.Ordered(run));
            for (int i = 0; i < achievementViews.Count; i++)
            {
                Achievement achievement = achievementViews[i];
                MissionState state = achievements.State(run, achievement);
                var row = MissionRow(i);
                row.Row.gameObject.SetActive(true);
                bool done = state == MissionState.Done;
                bool ready = state == MissionState.Claimable;
                row.Row.GetComponent<Image>().color = ready ? new Color(0.17f, 0.32f, 0.33f) : done ? new Color(0.1f, 0.15f, 0.2f) : Rail;
                row.Title.text = $"<size=12><color=#A8C7DE>{achievement.Group}</color></size>  {achievement.Title}";
                row.Title.color = done ? Muted : Color.white;
                long progress = System.Math.Min(achievement.Progress(run), achievement.Target);
                string reward = CleanupAchievements.RewardText(achievement);
                row.Progress.text = done ? $"완료 · {reward}"
                    : $"{CleanupNumber.Format(progress)} / {CleanupNumber.Format(achievement.Target)} · <color=#FFD66B>{reward}</color>";
                row.Fill.anchorMax = new Vector2(Mathf.Clamp01(progress / (float)achievement.Target), 1f);
                row.Fill.GetComponent<Image>().color = ready ? Gold : Mint;
                row.RewardIcon.enabled = false;
                row.Reward.text = "";
                row.Claim.interactable = ready;
                ((Image)row.Claim.targetGraphic).color = ready ? Mint : Rail;
                row.ClaimLabel.text = ready ? "받기" : done ? "완료" : "진행 중";
                row.ClaimLabel.color = ready ? Ink : Muted;
                row.ClaimLabel.fontSize = ready ? 17 : 14;
            }
            for (int i = achievementViews.Count; i < missionRows.Count; i++)
                missionRows[i].Row.gameObject.SetActive(false);
            missionList.sizeDelta = new Vector2(0f, achievementViews.Count * MissionRowHeight + 8f);
        }

        private void ClaimAchievementRow(int index)
        {
            if (lastRun == null || index >= achievementViews.Count)
                return;
            Achievement achievement = achievementViews[index];
            if (lastRun.Achievements.State(lastRun, achievement) != MissionState.Claimable)
                return;
            AchievementClaimed?.Invoke(achievement.Id);
            Vector3 world = missionRows[index].Claim.transform.position;
            missionFloat.position = world;
            missionFloatLabel.text = achievement.Honor != null ? $"칭호 「{achievement.Honor}」"
                : achievement.Cells > 0 ? $"+{achievement.Cells} 셀" : $"+{achievement.Fragments} 조각";
            missionFloatLabel.color = Gold;
            missionFloatAge = 0f;
            missionFloat.gameObject.SetActive(true);
        }

        /// <summary>테스트용: 업적 탭 줄의 받기 버튼을 누른다.</summary>
        public void ClaimAchievementAt(int index) => ClaimAchievementRow(index);
    }
}
