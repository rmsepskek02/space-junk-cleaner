using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// HUD 그림 묶음. 비어 있으면 HUD는 기존 단색 패널로 그린다.
    /// 원본은 ArtSource/UI의 SVG이며 Assets/Art/UI에 화면 2배 해상도 PNG로 렌더링한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/UI Art", fileName = "UiArt")]
    internal sealed class UiArt : ScriptableObject
    {
        // UI 그림은 화면 2배 해상도로 그리므로 9-slice 테두리를 절반 크기로 표시한다.
        public const float SliceScale = 2f;

        [SerializeField] private Sprite panel;
        [SerializeField] private Sprite button;
        [SerializeField] private Sprite barRail;
        [SerializeField] private Sprite barFill;
        [SerializeField] private Sprite iconScrap;
        [SerializeField] private Sprite iconLaser;
        [SerializeField] private Sprite banner;
        [SerializeField] private Sprite iconChip;

        private static UiArt instance;
        private static bool loaded;

        public static Sprite Panel => Instance ? Instance.panel : null;
        public static Sprite Button => Instance ? Instance.button : null;
        public static Sprite BarRail => Instance ? Instance.barRail : null;
        public static Sprite BarFill => Instance ? Instance.barFill : null;
        public static Sprite IconScrap => Instance ? Instance.iconScrap : null;
        public static Sprite IconLaser => Instance ? Instance.iconLaser : null;
        public static Sprite Banner => Instance ? Instance.banner : null;
        public static Sprite IconChip => Instance ? Instance.iconChip : null;

        private static UiArt Instance
        {
            get
            {
                if (!loaded)
                {
                    instance = Resources.Load<UiArt>("UiArt");
                    loaded = true;
                }
                return instance;
            }
        }
    }
}
