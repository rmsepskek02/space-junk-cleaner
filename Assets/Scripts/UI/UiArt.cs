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
        [SerializeField] private Sprite iconParts;
        [SerializeField] private Sprite iconSound;
        [SerializeField] private Sprite iconMusic;
        [SerializeField] private Sprite iconMission;
        [SerializeField] private Sprite iconSettings;
        [SerializeField] private Sprite iconShop;
        // 에너지 셀·외형 조각(12-15 다듬기).
        [SerializeField] private Sprite iconCell;
        [SerializeField] private Sprite iconFragment;
        [SerializeField] private Sprite iconChallenge;
        // 보조 무기 아이콘. CleanupWeapon 순서(펄스, 집중, 연쇄, 쌍발, 커터, 미사일, 레일건, 드론, 플라스마)이며 기본 레이저는 iconLaser를 쓴다.
        [SerializeField] private Sprite[] weaponIcons;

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
        public static Sprite IconParts => Instance ? Instance.iconParts : null;
        public static Sprite IconSound => Instance ? Instance.iconSound : null;
        public static Sprite IconMusic => Instance ? Instance.iconMusic : null;
        public static Sprite IconMission => Instance ? Instance.iconMission : null;
        public static Sprite IconSettings => Instance ? Instance.iconSettings : null;
        public static Sprite IconShop => Instance ? Instance.iconShop : null;
        public static Sprite IconCell => Instance ? Instance.iconCell : null;
        public static Sprite IconFragment => Instance ? Instance.iconFragment : null;
        public static Sprite IconChallenge => Instance ? Instance.iconChallenge : null;

        public static Sprite WeaponIcon(CleanupWeapon weapon)
        {
            if (weapon == CleanupWeapon.Laser)
                return IconLaser;
            Sprite[] icons = Instance ? Instance.weaponIcons : null;
            int index = (int)weapon - 1;
            return icons != null && index >= 0 && index < icons.Length ? icons[index] : null;
        }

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
