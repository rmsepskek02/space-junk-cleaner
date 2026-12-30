using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>상점 상품 그림. 순서는 ShopArt.asset의 pictures 순서와 같다(None은 그림 없음).</summary>
    internal enum ShopPicture
    {
        None, CellSmall, CellMedium, CellLarge, AdPass, OfflinePass, ChapterPass, GrowthPack,
        InstantScrap, Booster, WeaponSlot, CosmeticSlot
    }

    /// <summary>
    /// 상점의 외형이 아닌 상품(편의·패키지 탭) 그림 묶음. 비어 있으면 상점은 글자만 있는 줄로 그린다.
    /// 원본은 ArtSource/UI의 Shop_*.svg이다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Shop Art", fileName = "ShopArt")]
    internal sealed class ShopArt : ScriptableObject
    {
        [SerializeField] private Sprite[] pictures;

        private static ShopArt instance;
        private static bool loaded;

        /// <summary>상품 그림. 그림이 없으면 null.</summary>
        public static Sprite Picture(ShopPicture picture)
        {
            if (!loaded)
            {
                instance = Resources.Load<ShopArt>("ShopArt");
                loaded = true;
            }
            Sprite[] all = instance ? instance.pictures : null;
            int index = (int)picture - 1;
            return all != null && index >= 0 && index < all.Length ? all[index] : null;
        }
    }
}
