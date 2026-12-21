using UnityEditor;
using UnityEngine;

namespace SwitchD.EditorTools
{
    /// <summary>
    /// 2D 도트 이미지 임포트 규칙 자동 적용 (아트 가이드 3.2).
    ///  - Assets/04.Art/2D/Sprites/ : 스프라이트, PPU 16, Point, 압축 없음, 밉맵 없음, Full Rect(타일 반복용)
    ///    피벗: 이름에 "Player"가 있으면 하단 중앙, 나머지는 왼쪽 아래 (블록 모서리에 맞춰 배치)
    ///  - Assets/04.Art/2D/Palettes/ : Point, 압축 없음
    /// 새 이미지를 이 폴더에 넣기만 하면 설정이 맞춰진다.
    /// </summary>
    public class SpriteImportRules : AssetPostprocessor
    {
        const string SpriteFolder = "Assets/04.Art/2D/Sprites/";
        const string PaletteFolder = "Assets/04.Art/2D/Palettes/";

        void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;

            if (assetPath.StartsWith(SpriteFolder))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                bool isCharacter = assetPath.Contains("Player");
                settings.spriteAlignment = (int)(isCharacter ? SpriteAlignment.BottomCenter : SpriteAlignment.BottomLeft);
                importer.SetTextureSettings(settings);
            }
            else if (assetPath.StartsWith(PaletteFolder))
            {
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
            }
        }
    }
}
