using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupHud
    {
        private GameObject travelMap;

        public bool IsTravelMapOpen => travelMap;

        /// <summary>다른 창이 열려 있지 않아 여행 지도를 띄울 수 있는가.</summary>
        public bool CanShowTravelMap => CanShowUpdateNotice && !IsOfflineRewardDelivering && !IsTravelMapOpen && !IsChallengeOpen && !IsShopOpen && !IsOddsOpen;

        public void ShowTravelMap(IReadOnlyList<string> stops, string next, string note, int beyond = 0)
        {
            if (travelMap)
                CloseTravelMap();
            RectTransform overlay = Overlay("Travel map overlay", 0.75f);
            travelMap = overlay.gameObject;
            TravelMapView.Build(overlay, stops, next, note, beyond, CloseTravelMap);
        }

        private void CloseTravelMap()
        {
            Object.Destroy(travelMap);
            travelMap = null;
        }
    }
}
