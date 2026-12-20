namespace SpaceJunkCleaner
{
    /// <summary>
    /// 알림 띠를 언제 꺼낼지 정하는 규칙(12-20, AND-T24). 화면 코드와 떼어 EditMode에서 확인한다.
    /// </summary>
    internal static class CleanupNoticeRules
    {
        /// <summary>
        /// 무기 공개 카드가 떠 있거나 기다리면 띠를 꺼내지 않는다. 카드 제목과 띠가 같은 높이에 겹친다(AND-T24).
        /// 기다리는 카드도 막아야 창·요약이 닫히는 같은 프레임에 띠가 먼저 뜨지 않는다.
        /// </summary>
        public static bool WeaponCardBlocksStrip(bool cardShowing, int cardsPending) => cardShowing || cardsPending > 0;
    }

    /// <summary>
    /// 보스용 프리셋 전환 띠를 언제 띄울지 정한다(12-20, AND-T23).
    /// 같은 진행 안에서 장착이 바뀌면 바뀐 쪽을 알린다. 진행을 새로 읽었거나(앱 시작·QA 이동·클라우드 불러오기)
    /// 정산 중이었으면 "아직 알리지 않음"으로 두어, 다음 보통 프레임에 보스용 장착이면 한 번 알린다.
    /// 정산 중에는 알리지 않는다(복귀 요약이 결과를 보여 준다).
    /// </summary>
    internal sealed class BossLoadoutNotice
    {
        public const string Swapped = "보스용 무기로 바꿨어요";
        public const string Restored = "원래 무기로 돌아왔어요";

        private object lastRun;
        private bool shown;

        /// <summary>프레임마다 부른다. 띄울 문구를 돌려주고, 없으면 null.</summary>
        public string Tick(object run, bool bossLoadoutActive, bool settling)
        {
            if (settling || !ReferenceEquals(lastRun, run))
            {
                lastRun = run;
                shown = false;
                if (settling)
                    return null;
            }
            if (bossLoadoutActive == shown)
                return null;
            shown = bossLoadoutActive;
            return bossLoadoutActive ? Swapped : Restored;
        }
    }
}
