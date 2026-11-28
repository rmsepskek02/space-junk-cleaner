using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 게임 화면에 쓰는 스프라이트 묶음. 비어 있는 항목은 기존 도형으로 그린다.
    /// 스프라이트 원본은 ArtSource/Sprites의 SVG이며 Assets/Art/Sprites에 PNG로 렌더링한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Cleanup Art", fileName = "CleanupArt")]
    internal sealed class CleanupArt : ScriptableObject
    {
        [SerializeField] private Sprite debrisLight;
        [SerializeField] private Sprite debrisMetal;
        [SerializeField] private Sprite debrisHeavy;

        private static CleanupArt instance;
        private static bool loaded;

        public static Sprite Debris(CleanupBalance.DebrisKind kind)
        {
            if (!loaded)
            {
                instance = Resources.Load<CleanupArt>("CleanupArt");
                loaded = true;
            }

            if (!instance)
                return null;
            return kind switch
            {
                CleanupBalance.DebrisKind.Light => instance.debrisLight,
                CleanupBalance.DebrisKind.Metal => instance.debrisMetal,
                _ => instance.debrisHeavy
            };
        }
    }
}
