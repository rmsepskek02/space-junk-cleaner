using UnityEditor;
using UnityEngine;

namespace SpaceJunkCleaner.Editor
{
    /// <summary>
    /// Assets/Art/Sprites 아래 PNG를 1칸 = 256px, 중앙 피벗 스프라이트로 가져온다.
    /// Assets/Art/UI 아래 PNG는 UI 스프라이트로 가져오고 9-slice 테두리를 지정한다.
    /// ArtSource/render-sprites.js로 다시 렌더링해도 같은 설정이 유지된다.
    /// </summary>
    internal sealed class ArtImportSettings : AssetPostprocessor
    {
        private const string SpriteFolder = "Assets/Art/Sprites/";
        private const float PixelsPerCell = 256f;
        private const string UiFolder = "Assets/Art/UI/";
        private const string IconFolder = "Assets/Art/Icon/";

        // 9-slice 테두리(왼쪽, 아래, 오른쪽, 위, 픽셀). 목록에 없는 UI 그림은 테두리 없이 가져온다.
        private static readonly System.Collections.Generic.Dictionary<string, Vector4> UiBorders = new()
        {
            ["UI_Panel_01"] = new Vector4(28, 28, 28, 28),
            ["UI_Button_01"] = new Vector4(24, 24, 24, 24),
            ["UI_Bar_Rail_01"] = new Vector4(12, 12, 12, 12),
            ["UI_Bar_Fill_01"] = new Vector4(12, 12, 12, 12),
            ["UI_Banner_01"] = new Vector4(56, 40, 56, 40)
        };

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(UiFolder))
            {
                PreprocessUi();
                return;
            }

            if (assetPath.StartsWith(IconFolder))
            {
                // 앱 아이콘은 빌드 때 크기별로 줄여 쓰므로 원본 품질을 유지한다.
                var icon = (TextureImporter)assetImporter;
                icon.textureType = TextureImporterType.Default;
                icon.textureShape = TextureImporterShape.Texture2D;
                icon.alphaIsTransparency = true;
                icon.mipmapEnabled = false;
                icon.npotScale = TextureImporterNPOTScale.None;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                // 알림 아이콘은 알림 패키지가 빌드 때 픽셀을 읽는다.
                icon.isReadable = assetPath.Contains("Notice");
                return;
            }

            if (!assetPath.StartsWith(SpriteFolder))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerCell;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            // 성운은 부드러운 그라데이션이라 압축하면 계단 무늬가 생겨 압축하지 않는다.
            if (System.IO.Path.GetFileName(assetPath).StartsWith("BG_Nebula"))
                importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        private void PreprocessUi()
        {
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.spriteBorder = UiBorders.TryGetValue(System.IO.Path.GetFileNameWithoutExtension(assetPath), out Vector4 border)
                ? border
                : Vector4.zero;
        }
    }
}
