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
        private TextMeshPro robotTitle;
        private string robotTitleShown;

        private void HookAchievements()
        {
            hud.AchievementClaimed += ClaimAchievement;
            hud.TitleChosen += ChooseTitle;
        }

        private void ClaimAchievement(string id)
        {
            if (!run.Achievements.TryClaim(run, CleanupAchievements.Find(id)))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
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

        private void TickTitle()
        {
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
