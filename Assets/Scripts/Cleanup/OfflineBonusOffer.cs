using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 오프라인 추가 보상(광고 2배). 정산에서 얻은 고철·무기 부품·적립 칩을 한 번 더 준다(12-14: 칩·부품도 두 배).
    /// </summary>
    internal sealed class OfflineBonusOffer
    {
        public double Scrap { get; }
        public int Parts { get; }
        public int Chips { get; }
        public bool Claimed { get; private set; }
        public bool CanClaim => !Claimed && !double.IsInfinity(Scrap) && !double.IsNaN(Scrap) && (Scrap > 0d || Parts > 0 || Chips > 0);

        public OfflineBonusOffer(double scrap, int parts = 0, int chips = 0)
        {
            Scrap = Math.Max(0d, scrap);
            Parts = Math.Max(0, parts);
            Chips = Math.Max(0, chips);
        }

        /// <summary>합친다(받지 않은 이전 보상 + 새 정산).</summary>
        public static OfflineBonusOffer Merge(OfflineBonusOffer unclaimed, double scrap, int parts, int chips) =>
            unclaimed?.CanClaim == true
                ? new OfflineBonusOffer(unclaimed.Scrap + scrap, unclaimed.Parts + parts, unclaimed.Chips + chips)
                : new OfflineBonusOffer(scrap, parts, chips);

        public bool TryClaim(Func<OfflineBonusOffer, bool> apply)
        {
            if (!CanClaim || !apply(this))
                return false;
            Claimed = true;
            return true;
        }
    }
}
