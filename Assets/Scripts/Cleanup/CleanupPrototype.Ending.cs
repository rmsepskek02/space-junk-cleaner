using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 여정의 끝(12-29). 마지막 보스를 처음 이기면 여행 지도를 열기 전에 불 켜진 마을에서 이웃들과 친구 로봇을 만난다.
    /// 자리를 비운 사이 이겼으면 복귀 요약을 닫은 뒤에 보인다. 보는 동안 청소는 멈춘다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private const float EndingSeconds = 8f;
        private const float EndingLetterAt = 1.6f;
        private const float NeighborPop = 0.35f;
        // 로봇을 0으로 본 자리, 크기, 좌우 뒤집기, 옅은 색조. 가까운(아래쪽) 이웃일수록 크다.
        private static readonly (Vector2 Place, float Scale, bool Flip, Color Tint)[] Neighbors =
        {
            (new(-1.25f, 0.05f), 0.78f, false, new(1f, 0.93f, 0.84f)),
            (new(2.2f, 0.25f), 0.72f, true, new(0.86f, 0.95f, 1f)),
            (new(-2.25f, 0.4f), 0.7f, false, new(0.93f, 1f, 0.9f)),
            (new(-2f, -1.95f), 1.05f, false, new(0.88f, 0.94f, 1f)),
            (new(-0.7f, -2.3f), 1.15f, true, Color.white),
            (new(0.7f, -2.05f), 0.95f, false, new(1f, 0.9f, 0.93f)),
            (new(1.95f, -2.25f), 1.1f, true, new(1f, 0.96f, 0.82f)),
        };

        private bool endingPending;
        private float endingAge = -1f;
        private bool endingLetterShown;
        private SpriteRenderer[] neighbors;

        /// <summary>새 주소 장면을 보는 중인가.</summary>
        private bool EndingPlaying => endingAge >= 0f;

        private void TickEnding(float delta)
        {
            if (EndingPlaying)
            {
                if (phase == Phase.Warping || challenge != null || settling != null)
                {
                    EndEnding();
                    return;
                }
                // 보스 격파 배너가 떠 있는 동안에는 마을만 비춘다.
                if (celebration && celebration.IsShowing)
                    return;
                endingAge += delta;
                PlaceNeighbors();
                if (!endingLetterShown && endingAge >= EndingLetterAt)
                {
                    endingLetterShown = true;
                    VisitFriend(FriendArt(), EndingSeconds - EndingLetterAt - 0.6f);
                    hud.ShowArrival(CleanupJourney.Letter(CleanupJourney.FinalChapter), LampColor, EndingSeconds - EndingLetterAt);
                    CleanupAudio.Play(Sfx.MissionClaim);
                }
                if (endingAge >= EndingSeconds)
                    EndEnding();
                return;
            }
            if (!endingPending || SplashShowing || pendingSummary != null || settling != null || challenge != null || phase == Phase.Warping || hud.IsWindowOpen)
                return;
            endingPending = false;
            CleanupChapter last = CleanupChapter.Find(CleanupJourney.FinalChapter, CleanupChapter.LatestLayout(CleanupJourney.FinalChapter));
            if (!last || !last.EndingBackdrop)
                return;
            endingAge = 0f;
            endingLetterShown = false;
            ChapterStage home = last.StageAt(CleanupStage.StagesPerChapter);
            if (backdrop)
                backdrop.Show(new ChapterStage { backdrop = last.EndingBackdrop, backdropHeight = home.backdropHeight, backdropOffset = home.backdropOffset });
            ShowDebris(false);
            neighbors = new SpriteRenderer[Neighbors.Length];
            for (int i = 0; i < neighbors.Length; i++)
            {
                SpriteRenderer view = neighbors[i] = new GameObject($"Neighbor {i + 1}").AddComponent<SpriteRenderer>();
                view.transform.SetParent(transform, false);
                view.sprite = last.LetterArt;
                view.flipX = Neighbors[i].Flip;
                view.color = Neighbors[i].Tint;
                // 아래쪽 이웃이 앞에 선다.
                view.sortingOrder = Neighbors[i].Place.y < -1f ? 7 : 3;
            }
            PlaceNeighbors();
        }

        // 하나씩 톡톡 나타나 제자리에서 조금씩 뛴다. 몸은 돌리지 않는다.
        private void PlaceNeighbors()
        {
            for (int i = 0; i < neighbors.Length; i++)
            {
                (Vector2 place, float scale, _, _) = Neighbors[i];
                float age = endingAge - 0.3f - i * 0.22f;
                float grown = Mathf.Clamp01(age / NeighborPop);
                neighbors[i].enabled = age > 0f;
                neighbors[i].transform.position = robot.position + (Vector3)place + Vector3.up * (0.09f * Mathf.Abs(Mathf.Sin(age * 3.2f)));
                neighbors[i].transform.localScale = Vector3.one * (scale * grown * (1f + 0.25f * Mathf.Sin(grown * Mathf.PI)));
            }
        }

        private void EndEnding()
        {
            endingAge = -1f;
            foreach (SpriteRenderer view in neighbors)
                Destroy(view.gameObject);
            neighbors = null;
            if (backdrop)
                backdrop.Show(Battle.Info.Definition);
            ShowDebris(true);
        }

        private void ShowDebris(bool on)
        {
            foreach (SpriteRenderer view in debrisViews.Values)
                view.enabled = on;
        }
    }
}
