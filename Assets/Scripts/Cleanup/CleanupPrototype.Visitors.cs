using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 떠돌이 손님 연출(12-26). 화면 위쪽을 왼쪽에서 오른쪽으로 지나가며 잠깐 머문다. 청소는 멈추지 않고 누를 것도 없다.
    /// 만난 기록은 나타나는 순간 저장하므로, 도중에 앱을 나가도 놓치지 않는다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private const float VisitorEnter = 1.8f;
        private const float VisitorStay = 5.5f;
        private const float VisitorLeave = 1.8f;
        private SpriteRenderer visitorView;
        // 지금 손님이 나타난 뒤 지난 시간. 없으면 음수.
        private float visitorAge = -1f;
        private bool visitorGreeted;
        private CleanupRun visitorRun;

        private bool VisitorShowing => visitorAge >= 0f;

        private void TickVisitors(float delta)
        {
            // 진행을 새로 읽었으면(계정 전환·초기화) 앞 진행의 손님을 치운다.
            if (visitorRun != run)
            {
                visitorRun = run;
                HideVisitor();
            }
            if (VisitorShowing)
            {
                visitorAge += delta;
                // 보스전이나 귀환이 시작되면 머물지 않고 떠난다.
                if (visitorAge < VisitorEnter + VisitorStay && (Battle.InBossFight || phase == Phase.Warping))
                {
                    visitorAge = VisitorEnter + VisitorStay;
                    hud.HideVisitor();
                }
                if (!visitorGreeted && visitorAge >= VisitorEnter)
                {
                    visitorGreeted = true;
                    effects.PlayLabel(robot.position + Vector3.up * 0.9f, "안녕!", mint);
                }
                if (visitorAge >= VisitorEnter + VisitorStay + VisitorLeave)
                    HideVisitor();
                return;
            }
            if (settling != null || challenge != null || pausedAt.HasValue || cloudSyncInProgress || hud.IsAccountChoicePending ||
                SplashShowing || phase == Phase.Warping)
                return;
            run.Visitors.AddOnline(delta);
            if (run.Visitors.Ready && CanGreetVisitor())
                GreetVisitor();
        }

        /// <summary>보스전이 아니고 창·말풍선·배너·무기 카드가 없을 때만 나온다. 그때까지 손님은 기다린다.</summary>
        private bool CanGreetVisitor() => !run.InBossFight && phase is Phase.Seeking or Phase.Flying or Phase.Cleaning or Phase.Departing &&
            pendingSummary == null && !travelMapPending && !EndingPlaying && !ArrivalShowing && notices.Count == 0 && !hud.StripShowing && !hud.IsHintOpen && hud.CanShowHint &&
            !(celebration && celebration.IsShowing) &&
            !(reveal && CleanupNoticeRules.WeaponCardBlocksStrip(reveal.IsShowing, reveal.Pending));

        private void GreetVisitor()
        {
            int index = run.Visitors.Meet(UnityEngine.Random.value, out string story, out CosmeticItem earned);
            int met = Mathf.Min(run.Visitors.Meetings(index), CleanupVisitors.All[index].Stories.Length);
            SaveProgress(UtcNow());
            if (!visitorView)
            {
                visitorView = new GameObject("Visitor").AddComponent<SpriteRenderer>();
                visitorView.transform.SetParent(transform, false);
                // 잔해(2)보다 앞, 로봇(6)보다 뒤.
                visitorView.sortingOrder = 5;
            }
            visitorView.sprite = CleanupArt.Visitor(index);
            visitorView.enabled = true;
            visitorAge = 0f;
            visitorGreeted = false;
            PlaceVisitor();
            hud.ShowVisitor(index, story, met, VisitorEnter + VisitorStay);
            CleanupAudio.Play(Sfx.MissionClaim);
            if (earned != null)
            {
                Notify($"새 외형 · {earned.Name} 문양", AchievementColor);
                hud.MarkWardrobeNew();
            }
            hud.Refresh(run);
        }

        private void HideVisitor()
        {
            visitorAge = -1f;
            if (visitorView)
                visitorView.enabled = false;
            hud.HideVisitor();
        }

        /// <summary>카메라가 로봇을 따라가므로 화면 기준 자리에 매 프레임 다시 놓는다.</summary>
        private void PlaceVisitor()
        {
            if (!VisitorShowing || !visitorView)
                return;
            float halfHeight = worldCamera.orthographicSize;
            float outside = halfHeight * worldCamera.aspect + 1.2f;
            float x;
            if (visitorAge < VisitorEnter)
                x = Mathf.Lerp(-outside, -0.5f, 1f - Mathf.Pow(1f - visitorAge / VisitorEnter, 2f));
            else if (visitorAge < VisitorEnter + VisitorStay)
                x = Mathf.Lerp(-0.5f, 0.5f, (visitorAge - VisitorEnter) / VisitorStay);
            else
                x = Mathf.Lerp(0.5f, outside, Mathf.Pow((visitorAge - VisitorEnter - VisitorStay) / VisitorLeave, 2f));
            (_, float top) = hud.ObscuredFractions();
            float y = halfHeight * (1f - 2f * top) - 1.15f + 0.12f * Mathf.Sin(visitorAge * 2.4f);
            Vector3 eye = worldCamera.transform.position;
            visitorView.transform.position = new Vector3(eye.x + x, eye.y + y, 0f);
            visitorView.transform.rotation = Quaternion.Euler(0f, 0f, 3f * Mathf.Sin(visitorAge * 1.7f));
        }

        /// <summary>검증용. 손님을 바로 부른다(다른 연출이 끝나는 대로 나온다).</summary>
        public void QaVisitor()
        {
            if (CleanupQa.Enabled)
                run.Visitors.NoteAway(CleanupVisitors.WaitAfterAway);
        }
    }
}
