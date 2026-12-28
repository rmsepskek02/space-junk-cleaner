using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 태양계 밖 목적지에 처음 닿을 때 한 번 보이는 장면(12-27). 로봇 뒤에 빛의 돛이 펼쳐졌다가 접히고 한 줄을 띄운다.
    /// 청소는 멈추지 않는다. 자리를 비운 동안 닿았으면 복귀 요약과 여행 지도를 닫은 뒤에 보인다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private const float ArrivalSeconds = 3f;
        private const float ArrivalFold = 0.45f;
        private int arrivalPending;
        private float arrivalAge = -1f;
        private SpriteRenderer arrivalView;
        private CleanupChapter arrivalChapter;

        /// <summary>도착 장면이 나오거나 기다리는 중. 그동안 다른 알림 띠는 기다린다.</summary>
        private bool ArrivalShowing => arrivalAge >= 0f || arrivalPending > 0;

        /// <summary>entered는 방금 들어간 스테이지(오프라인 정산 뒤에는 0).</summary>
        private void NoteArrival(int journeyBefore, int entered = 0)
        {
            int chapter = CleanupJourney.Arrived(journeyBefore, run.JourneyBest, entered);
            if (chapter > 0)
                arrivalPending = chapter;
        }

        private void TickArrival(float delta)
        {
            if (arrivalAge >= 0f)
            {
                arrivalAge += delta;
                if (arrivalAge >= ArrivalSeconds || phase == Phase.Warping || challenge != null)
                {
                    arrivalAge = -1f;
                    arrivalView.enabled = false;
                    return;
                }
                float open = Mathf.Clamp01(Mathf.Min(arrivalAge, ArrivalSeconds - arrivalAge) / ArrivalFold);
                float eased = 1f - (1f - open) * (1f - open);
                arrivalView.transform.position = robot.position + Vector3.up * (0.12f + 0.05f * Mathf.Sin(arrivalAge * 3f));
                arrivalView.transform.localScale = new Vector3(eased, 0.5f + 0.5f * eased, 1f) *
                    (arrivalChapter.ArrivalBrake ? Mathf.Lerp(0.8f, 1.15f, Mathf.SmoothStep(0f, 1f, arrivalAge / 1.6f)) : 0.9f);
                arrivalView.transform.rotation = Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(arrivalAge * 2.2f));
                Color sail = arrivalChapter.ArrivalTint;
                sail.a = eased;
                arrivalView.color = sail;
                return;
            }
            if (arrivalPending == 0 || SplashShowing || pendingSummary != null || settling != null || challenge != null || travelMapPending ||
                phase == Phase.Warping || Battle.InBossFight || hud.IsWindowOpen || (celebration && celebration.IsShowing))
                return;
            int chapter = arrivalPending;
            arrivalPending = 0;
            // 이미 그곳을 떠났으면(귀환·순찰) 보여 주지 않는다.
            if (run.Info.Chapter != chapter)
                return;
            CleanupChapter data = arrivalChapter = CleanupChapter.Find(chapter, CleanupChapter.LatestLayout(chapter));
            if (!arrivalView)
            {
                arrivalView = new GameObject("Arrival").AddComponent<SpriteRenderer>();
                arrivalView.transform.SetParent(transform, false);
                // 잔해(2)보다 앞, 로봇(6)보다 뒤.
                arrivalView.sortingOrder = 4;
            }
            arrivalView.sprite = data.ArrivalArt;
            arrivalView.color = Color.clear;
            arrivalView.enabled = true;
            arrivalAge = 0f;
            hud.ShowArrival(data.ArrivalText, mint, ArrivalSeconds);
            CleanupAudio.Play(Sfx.MissionClaim);
        }
    }
}
