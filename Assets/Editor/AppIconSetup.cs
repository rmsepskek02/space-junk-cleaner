using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SpaceJunkCleaner.Editor
{
    /// <summary>
    /// Assets/Art/Icon의 그림을 Player Settings 아이콘에 넣는다.
    /// 기본 아이콘과 Android 적응형(배경·전경), 원형, 사각 아이콘을 채운다.
    /// 그림 원본은 ArtSource/Icon/build-icons.js로 만든다.
    /// </summary>
    internal static class AppIconSetup
    {
        private const string Folder = "Assets/Art/Icon/";

        [MenuItem("Space Junk Cleaner/앱 아이콘 적용", priority = 40)]
        private static void ApplyFromMenu()
        {
            string result = Apply();
            EditorUtility.DisplayDialog("앱 아이콘 적용", result, "확인");
        }

        /// <summary>batchmode에서도 호출한다. 적용 결과를 문자열로 돌려준다.</summary>
        public static string Apply()
        {
            Texture2D background = Load("Icon_Background");
            Texture2D foreground = Load("Icon_Foreground");
            Texture2D round = Load("Icon_Round");
            Texture2D legacy = Load("Icon_Legacy");
            if (!background || !foreground || !round || !legacy)
                return "Assets/Art/Icon에 아이콘 그림 4장이 모두 있어야 합니다.";

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { legacy }, IconKind.Any);

            var applied = new System.Collections.Generic.List<string>();
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                string name = kind.ToString();
                foreach (PlatformIcon icon in icons)
                {
                    if (name.Contains("Adaptive"))
                        icon.SetTextures(background, foreground);
                    else if (name.Contains("Round"))
                        icon.SetTexture(round);
                    else
                        icon.SetTexture(legacy);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                applied.Add($"{name} {icons.Length}개");
            }

            AssetDatabase.SaveAssets();
            string message = $"앱 아이콘을 적용했습니다. 기본 아이콘, Android {string.Join(", ", applied)}";
            Debug.Log($"[AppIcon] {message}");
            return message;
        }

        private static Texture2D Load(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");

        /// <summary>적용 상태 확인용. 각 Android 아이콘 칸에 들어간 텍스처 이름을 돌려준다.</summary>
        public static string Describe() => string.Join("; ",
            PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android).Select(kind =>
                $"{kind}: " + string.Join(",", PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind)
                    .Select(i => $"{i.width}=" + string.Join("+", i.GetTextures().Select(t => t ? t.name : "없음"))))));
    }
}
