using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 에너지 셀(유료 재화)과 외형 조각(12-14). 둘 다 귀환해도 남고 능력치에는 직접 영향이 없다.
    /// 에너지 셀은 결제(Codex 담당 패키지)와 임무·상자의 소량 무료 지급으로 얻고, 외형·시간 가속·편의에만 쓴다.
    /// 연구 칩·무기 부품 같은 영구 재화는 셀로 직접 사지 못한다(콘텐츠 소모 속도와 밸런스 보호, 12-14 결정).
    /// </summary>
    internal sealed class CleanupWallet
    {
        public CleanupWallet(int cells, int fragments)
        {
            Cells = Math.Max(0, cells);
            Fragments = Math.Max(0, fragments);
        }

        public int Cells { get; private set; }
        public int Fragments { get; private set; }

        /// <summary>잔액이 바뀔 때마다 오른다. 화면이 다시 그릴지 고를 때 쓴다.</summary>
        public int Version { get; private set; }

        public void AddCells(int amount)
        {
            if (amount <= 0)
                return;
            Cells = (int)Math.Min(int.MaxValue, (long)Cells + amount);
            Version++;
        }

        public void AddFragments(int amount)
        {
            if (amount <= 0)
                return;
            Fragments = (int)Math.Min(int.MaxValue, (long)Fragments + amount);
            Version++;
        }

        public bool TrySpendCells(int amount)
        {
            if (amount < 0 || Cells < amount)
                return false;
            Cells -= amount;
            Version++;
            return true;
        }

        public bool TrySpendFragments(int amount)
        {
            if (amount < 0 || Fragments < amount)
                return false;
            Fragments -= amount;
            Version++;
            return true;
        }
    }

    /// <summary>
    /// 상점 가격표(12-14 임시 값). 숫자는 모두 여기에 모아 두고 밸런싱에서 한 번에 바꾼다.
    /// </summary>
    internal static class CleanupPrices
    {
        // 외형(에너지 셀).
        public const int PaidItemCells = 300;
        public const int PaidSetCells = 1000;
        // 외형 조각 교환. 조각 전용 외형은 적게, 유료 외형은 많이.
        public const int FragmentItemFragments = 30;
        public const int PaidItemFragments = 300;

        // 편의(에너지 셀).
        /// <summary>고철 즉시 받기: 지금 스테이지 속도로 이만큼(분) 번 고철.</summary>
        public const int InstantScrapMinutes = 120;
        public const int InstantScrapCells = 50;
        /// <summary>출격 부스터: 이 시간(초) 동안 고철 ×BoosterScrap. 겹쳐 사면 시간이 더해지고 상한까지 쌓인다.</summary>
        public const double BoosterSeconds = 30d * 60d;
        public const double BoosterMaxSeconds = 4d * 60d * 60d;
        public const double BoosterScrap = 2d;
        public const int BoosterCells = 80;
        /// <summary>일일 임무 하나 바꾸기. 하루 한 번은 무료, 그 뒤 셀.</summary>
        public const int MissionRerollCells = 20;
        /// <summary>무기·외형 프리셋 칸 하나(각각 기본 2칸에서 최대 5칸까지, 12-15).</summary>
        public const int PresetSlotCells = 100;

        // 개발 빌드 무료 충전(결제 연결 전 확인용).
        public const int DevCharge = 1000;

        /// <summary>
        /// "고철 N분치"의 기준. 한 스테이지를 깨는 데 걸리는 대략의 시간(초). 지금 스테이지 잔해를 모두 치운 고철 ×
        /// (분 × 60 / 이 값)으로 계산한다. 진행 속도는 사람마다 달라 밸런싱에서 시뮬레이터 결과로 맞춘다.
        /// </summary>
        public const double StageSecondsEstimate = 90d;
    }
}
