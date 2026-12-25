#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Автоматически настраивает импорт всех 3D-иконок деталей танка в Assets/Resources/Icons/Parts/:
    /// Sprite (2D and UI), Single, Mip Maps Off, alphaIsTransparency, Max Size 256 и компактное сжатие для WebGL.
    /// </summary>
    public sealed class PartIconsImporterEditor : AssetPostprocessor
    {
        public const string TargetFolder = "Assets/Resources/Icons/Parts/";
        private const int IconMaxSize = 256;

        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(TargetFolder))
            {
                return;
            }

            if (assetImporter is TextureImporter importer)
            {
                ApplySettings(importer);
            }
        }

        private static bool ApplySettings(TextureImporter importer)
        {
            bool changed = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                changed = true;
            }
            if (importer.maxTextureSize != IconMaxSize)
            {
                importer.maxTextureSize = IconMaxSize;
                changed = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Compressed)
            {
                importer.textureCompression = TextureImporterCompression.Compressed;
                changed = true;
            }

            TextureImporterPlatformSettings webgl = importer.GetPlatformTextureSettings("WebGL");
            if (!webgl.overridden || webgl.maxTextureSize != IconMaxSize || !webgl.crunchedCompression || webgl.compressionQuality != 75)
            {
                webgl.name = "WebGL";
                webgl.overridden = true;
                webgl.maxTextureSize = IconMaxSize;
                webgl.textureCompression = TextureImporterCompression.Compressed;
                webgl.crunchedCompression = true;
                webgl.compressionQuality = 75;
                importer.SetPlatformTextureSettings(webgl);
                changed = true;
            }

            return changed;
        }

        [MenuItem("TS2/Icons/Reimport Part Icons as Sprites")]
        public static void ReimportAllPartIcons()
        {
            string fullDir = Path.Combine(Application.dataPath, "Resources/Icons/Parts");
            if (!Directory.Exists(fullDir))
            {
                Debug.LogWarning($"[PartIconsImporterEditor] Directory not found: {fullDir}");
                return;
            }

            string[] files = Directory.GetFiles(fullDir, "*.png", SearchOption.TopDirectoryOnly);
            int updated = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string assetPath = TargetFolder + Path.GetFileName(files[i]);
                    if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
                    {
                        if (ApplySettings(importer))
                        {
                            importer.SaveAndReimport();
                            updated++;
                        }
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            Debug.Log($"[PartIconsImporterEditor] Processed {files.Length} part icons, updated {updated} -> Sprite (256px, no mipmaps, WebGL crunch).");
        }
    }
}
#endif
