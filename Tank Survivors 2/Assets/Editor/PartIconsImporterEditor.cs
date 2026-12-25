#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Автоматически настраивает импорт всех 3D-иконок деталей танка в Assets/Resources/Icons/Parts/:
    /// Sprite (2D and UI), Single, Mip Maps On (Kaiser), Trilinear + Aniso 2 + MipBias -0.5,
    /// NPOT None, High Quality WebGL compression без Crunch.
    /// </summary>
    public sealed class PartIconsImporterEditor : AssetPostprocessor
    {
        public const string TargetFolder = "Assets/Resources/Icons/Parts/";
        public const int IconMaxSize = 256;

        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(TargetFolder))
            {
                return;
            }

            if (assetImporter is TextureImporter importer)
            {
                UISpritesFilteringEditor.ApplyCrispSpriteSettings(importer, IconMaxSize, hasAlpha: true);
            }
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
                        if (UISpritesFilteringEditor.ApplyCrispSpriteSettings(importer, IconMaxSize, hasAlpha: true))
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
            Debug.Log($"[PartIconsImporterEditor] Processed {files.Length} part icons, updated {updated} -> Sprite (256px, Kaiser mipmaps, Trilinear, WebGL HQ no-crunch).");
        }
    }
}
#endif
