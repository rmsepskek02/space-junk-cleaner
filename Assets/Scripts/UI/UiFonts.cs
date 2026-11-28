using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// UI 텍스트에 쓰는 메이플스토리 TextMeshPro 폰트 에셋 묶음(AGENTS.md 5번 규칙).
    /// 코드로 만드는 UI도 여기서 폰트를 가져온다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/UI Fonts", fileName = "UiFonts")]
    internal sealed class UiFonts : ScriptableObject
    {
        [SerializeField] private TMP_FontAsset bold;
        [SerializeField] private TMP_FontAsset boldOutline;
        [SerializeField] private TMP_FontAsset light;

        private static UiFonts instance;

        public static TMP_FontAsset Bold => Instance.bold;
        public static TMP_FontAsset BoldOutline => Instance.boldOutline;
        public static TMP_FontAsset Light => Instance.light;

        private static UiFonts Instance
        {
            get
            {
                if (!instance)
                    instance = Resources.Load<UiFonts>("UiFonts");
                if (!instance)
                    Debug.LogError("UiFonts asset is missing from Assets/Art/Fonts/Resources.");
                return instance;
            }
        }
    }
}
