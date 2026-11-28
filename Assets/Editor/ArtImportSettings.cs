using UnityEditor;
using UnityEngine;

namespace SpaceJunkCleaner.Editor
{
    /// <summary>
    /// Assets/Art/Sprites 아래 PNG를 1칸 = 256px, 중앙 피벗 스프라이트로 가져온다.
    /// ArtSource/render-sprites.js로 다시 렌더링해도 같은 설정이 유지된다.
    /// </summary>
    internal sealed class ArtImportSettings : AssetPostprocessor
    {
        private const string SpriteFolder = "Assets/Art/Sprites/";
        private const float PixelsPerCell = 256f;

        private void OnPreprocessTexture()
        {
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

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }
    }
}
