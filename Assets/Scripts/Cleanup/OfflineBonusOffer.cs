using System;

namespace SpaceJunkCleaner
{
    internal sealed class OfflineBonusOffer
    {
        public double Scrap { get; }
        public bool Claimed { get; private set; }
        public bool CanClaim => !Claimed && Scrap > 0d && !double.IsInfinity(Scrap);

        public OfflineBonusOffer(double scrap) => Scrap = scrap;

        public bool TryClaim(Func<double, bool> apply)
        {
            if (!CanClaim || !apply(Scrap))
                return false;
            Claimed = true;
            return true;
        }
    }
}
