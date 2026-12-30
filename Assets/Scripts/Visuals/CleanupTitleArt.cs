using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 시작 화면의 큰 그림(배경, 제목 로고). CleanupArt에 넣으면 게임 내내 메모리에 남으므로 따로 두고 시작 화면이 끝나면 내린다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Cleanup Title Art", fileName = "CleanupTitleArt")]
    internal sealed class CleanupTitleArt : ScriptableObject
    {
        [SerializeField] private Sprite background;
        [SerializeField] private Sprite logo;

        public Sprite Background => background;
        public Sprite Logo => logo;

        /// <summary>그림이 모두 있을 때만 돌려준다.</summary>
        public static CleanupTitleArt Load()
        {
            var art = Resources.Load<CleanupTitleArt>("CleanupTitleArt");
            return art && art.background && art.logo ? art : null;
        }

        public void Unload()
        {
            Resources.UnloadAsset(background.texture);
            Resources.UnloadAsset(logo.texture);
        }
    }
}
