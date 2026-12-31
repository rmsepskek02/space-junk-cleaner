using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 답장을 쓴 친구 로봇(12-29, 21챕터). 보스의 점이 꺼지면 날아와 함께 쏘고, 보스를 이긴 뒤에는 편지와 함께 로봇 곁에 잠시 선다.
    /// 화면에만 나온다. 돕는 동안의 피해 배율은 CleanupBossFight가 정한다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private enum FriendMode { Away, Help, Visit, Leave }

        private const float FriendScale = 0.85f;
        private const float FriendShotInterval = 0.28f;
        private static readonly Color FriendBeam = new(1f, 0.78f, 0.42f);
        private static readonly Vector3 FriendDoor = new(4.5f, 5f, 0f);
        private SpriteRenderer friend;
        private FriendMode friendMode;
        private float friendAge;
        private float friendShot;
        private float friendVisit;
        private Vector3 friendSpeed;

        /// <summary>보스전에 도우러 온다. 돕는 시간이 끝나면(CleanupBossFight.Helping) 돌아간다.</summary>
        private void CallFriend() => Invite(FriendMode.Help, FriendArt());

        /// <summary>편지와 함께 로봇 곁에 온다.</summary>
        private void VisitFriend(Sprite art, float seconds)
        {
            Invite(FriendMode.Visit, art);
            friendVisit = seconds;
        }

        private static Sprite FriendArt() =>
            CleanupChapter.Find(CleanupJourney.FriendChapter, CleanupChapter.LatestLayout(CleanupJourney.FriendChapter))?.LetterArt;

        private void Invite(FriendMode mode, Sprite art)
        {
            if (!art)
                return;
            if (!friend)
            {
                friend = new GameObject("Friend").AddComponent<SpriteRenderer>();
                friend.transform.SetParent(transform, false);
                friend.transform.localScale = Vector3.one * FriendScale;
                friend.sortingOrder = 6;
            }
            if (friendMode == FriendMode.Away)
                friend.transform.position = robot.position + FriendDoor;
            friend.sprite = art;
            friend.enabled = true;
            friendMode = mode;
            friendAge = friendShot = 0f;
            friendSpeed = Vector3.zero;
        }

        private void TickFriend(float delta)
        {
            if (friendMode == FriendMode.Away)
                return;
            friendAge += delta;
            Vector3 place = friend.transform.position;
            Vector3 goal = robot.position + FriendDoor;
            if (friendMode == FriendMode.Help)
            {
                if (bossView && bossFight != null && bossFight.Helping(bossTime))
                {
                    // 로봇 옆에 나란히 서서 함께 쏜다. 좌우로 마주 섰으면 아래쪽, 위아래로 마주 섰으면 화면 가운데 쪽.
                    Vector3 center = ToWorld(grid.BossCenter);
                    Vector3 toBoss = center - robot.position;
                    goal = robot.position + (Mathf.Abs(toBoss.x) > Mathf.Abs(toBoss.y)
                        ? new Vector3(0f, -1.15f, 0f)
                        : new Vector3(toBoss.x < -0.5f ? -1.15f : 1.15f, 0f, 0f));
                    if ((place - goal).sqrMagnitude < 0.5f && (friendShot -= delta) <= 0f)
                    {
                        friendShot = FriendShotInterval;
                        effects.PlayLaser(place + (center - place).normalized * 0.45f, center, BeamDuration, 3, FriendBeam);
                    }
                }
                else
                {
                    friendMode = FriendMode.Leave;
                    friendAge = 0f;
                }
            }
            else if (friendMode == FriendMode.Visit)
            {
                goal = robot.position + new Vector3(1.05f, 0.1f + 0.06f * Mathf.Sin(friendAge * 4f), 0f);
                if (friendAge >= friendVisit || phase == Phase.Warping)
                {
                    friendMode = FriendMode.Leave;
                    friendAge = 0f;
                }
            }
            else if (friendAge > 1.2f)
            {
                friendMode = FriendMode.Away;
                friend.enabled = false;
                return;
            }
            friend.transform.position = Vector3.SmoothDamp(place, goal, ref friendSpeed, 0.22f, 40f, delta);
            // 얼굴이 뒤집히지 않게 몸은 세워 두고 가는 쪽으로 조금만 기운다.
            friend.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(-friendSpeed.x * 2.5f, -18f, 18f));
        }
    }
}
