using System;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 여행 지도의 장소 아이콘. 지도를 열 때만 읽는다. 이름은 CleanupJourney의 목적지 이름(챕터 데이터의 displayName)과 같아야 하고,
    /// 이름이 없으면 지도는 기존 점으로 그린다. 원본은 ArtSource/UI의 Icon_Map_*.svg.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Travel Map Art", fileName = "TravelMapArt")]
    internal sealed class TravelMapArt : ScriptableObject
    {
        [Serializable]
        private struct Place
        {
            public string name;
            public Sprite icon;
        }

        /// <summary>막 도착한 곳의 아이콘 뒤에 까는 둥근 테.</summary>
        [SerializeField] private Sprite here;
        [SerializeField] private Place[] places;

        public Sprite Here => here;

        public Sprite Icon(string place)
        {
            if (places != null)
                foreach (Place entry in places)
                    if (entry.name == place)
                        return entry.icon;
            return null;
        }

        public static TravelMapArt Load() => Resources.Load<TravelMapArt>("TravelMapArt");
    }
}
