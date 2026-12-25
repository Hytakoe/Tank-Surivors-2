#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Пакетно настраивает фильтрацию и мипмапы для всех UI-спрайтов проекта
    /// (2D-портреты, арты дронов, боссы, 3D-иконки деталей и системные UI-иконки),
    /// убирая «лесенки» при даунскейле без раздувания WebGL-билда выше 100 МБ.
    /// </summary>
    public sealed class UISpritesFilteringEditor : AssetPostprocessor
    {
        private struct FolderRule
        {
            public string RelativePath;
            public int DefaultMaxSize;
            public bool ForceAlpha;
        }

        private static readonly FolderRule[] TargetRules =
        {
            new FolderRule { RelativePath = "Assets/Resources/Icons/Parts", DefaultMaxSize = 256, ForceAlpha = true },
            new FolderRule { RelativePath = "Assets/Resources/Icons/Upgrades", DefaultMaxSize = 256, ForceAlpha = true },
            new FolderRule { RelativePath = "Assets/Resources/Portraits/Drones", DefaultMaxSize = 512, ForceAlpha = false },
            new FolderRule { RelativePath = "Assets/Resources/Portraits", DefaultMaxSize = 512, ForceAlpha = false },
            new FolderRule { RelativePath = "Assets/UI/Icons", DefaultMaxSize = 512, ForceAlpha = true },
            new FolderRule { RelativePath = "Assets/UI/Sprites", DefaultMaxSize = 512, ForceAlpha = true },
            new FolderRule { RelativePath = "Assets/Sprites/UI", DefaultMaxSize = 512, ForceAlpha = true }
        };

        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".tga", ".webp" };

        private void OnPreprocessTexture()
        {
            string normalized = assetPath.Replace('\\', '/');
            if (!TryMatchRule(normalized, out int maxSize, out bool hasAlpha))
            {
                return;
            }

            if (assetImporter is TextureImporter importer)
            {
                ApplyCrispSpriteSettings(importer, maxSize, hasAlpha);
            }
        }

        private static bool TryMatchRule(string normalizedAssetPath, out int maxSize, out bool hasAlpha)
        {
            maxSize = 512;
            hasAlpha = true;

            for (int i = 0; i < TargetRules.Length; i++)
            {
                string prefix = TargetRules[i].RelativePath + "/";
                if (!normalizedAssetPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Для Assets/Resources/Portraits проверяем вложенную папку Drones отдельно,
                // т.к. Drones идёт раньше в массиве TargetRules.
                maxSize = ResolveMaxSize(normalizedAssetPath, TargetRules[i].DefaultMaxSize);
                string ext = Path.GetExtension(normalizedAssetPath);
                hasAlpha = TargetRules[i].ForceAlpha || string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase);
                return true;
            }

            return false;
        }

        private static int ResolveMaxSize(string assetPath, int defaultMaxSize)
        {
            // Полноростовые арты дронов отображаются крупнее аватаров — держим 1024px для чёткости.
            if (assetPath.IndexOf("/Portraits/Drones/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                assetPath.IndexOf("_Full", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1024;
            }
            return defaultMaxSize;
        }

        public static bool ApplyCrispSpriteSettings(TextureImporter importer, int maxTextureSize, bool hasAlpha)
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
            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                changed = true;
            }
            if (importer.mipmapFilter != TextureImporterMipFilter.KaiserFilter)
            {
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Trilinear)
            {
                importer.filterMode = FilterMode.Trilinear;
                changed = true;
            }
            if (importer.anisoLevel != 2)
            {
                importer.anisoLevel = 2;
                changed = true;
            }
            if (!Mathf.Approximately(importer.mipMapBias, -0.5f))
            {
                importer.mipMapBias = -0.5f;
                changed = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                changed = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }
            if (importer.alphaIsTransparency != hasAlpha)
            {
                importer.alphaIsTransparency = hasAlpha;
                changed = true;
            }
            if (importer.maxTextureSize != maxTextureSize)
            {
                importer.maxTextureSize = maxTextureSize;
                changed = true;
            }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                changed = true;
            }

            TextureImporterPlatformSettings webgl = importer.GetPlatformTextureSettings("WebGL");
            if (!webgl.overridden ||
                webgl.maxTextureSize != maxTextureSize ||
                webgl.textureCompression != TextureImporterCompression.CompressedHQ ||
                webgl.crunchedCompression ||
                webgl.compressionQuality != 100)
            {
                webgl.name = "WebGL";
                webgl.overridden = true;
                webgl.maxTextureSize = maxTextureSize;
                webgl.textureCompression = TextureImporterCompression.CompressedHQ;
                webgl.crunchedCompression = false;
                webgl.compressionQuality = 100;
                importer.SetPlatformTextureSettings(webgl);
                changed = true;
            }

            return changed;
        }

        [MenuItem("Tools/Tank Survivors/Fix UI Sprite Filtering")]
        public static void FixAllUiSpriteFiltering()
        {
            int scanned = 0;
            int updated = 0;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int r = 0; r < TargetRules.Length; r++)
                {
                    string folderAssetPath = TargetRules[r].RelativePath;
                    string fullDir = Path.Combine(projectRoot, folderAssetPath.Replace('/', Path.DirectorySeparatorChar));
                    if (!Directory.Exists(fullDir))
                    {
                        continue;
                    }

                    // Для папки Portraits берём только верхний уровень, чтобы Drones не обработались дважды с разными лимитами
                    SearchOption searchOpt = string.Equals(folderAssetPath, "Assets/Resources/Portraits", StringComparison.OrdinalIgnoreCase)
                        ? SearchOption.TopDirectoryOnly
                        : SearchOption.AllDirectories;

                    string[] files = Directory.GetFiles(fullDir, "*.*", searchOpt);
                    for (int f = 0; f < files.Length; f++)
                    {
                        string file = files[f];
                        if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!IsSupportedExtension(file)) continue;

                        string rel = file.Substring(projectRoot.Length + 1).Replace('\\', '/');
                        int maxSize = ResolveMaxSize(rel, TargetRules[r].DefaultMaxSize);
                        string ext = Path.GetExtension(rel);
                        bool hasAlpha = TargetRules[r].ForceAlpha || string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase);

                        scanned++;
                        if (AssetImporter.GetAtPath(rel) is TextureImporter importer)
                        {
                            if (ApplyCrispSpriteSettings(importer, maxSize, hasAlpha))
                            {
                                importer.SaveAndReimport();
                                updated++;
                            }
                        }
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            Debug.Log($"[UISpritesFilteringEditor] Scanned {scanned} UI sprites, updated {updated} -> Sprite (Kaiser mipmaps, Trilinear, Aniso 2, MipBias -0.5, NPOT None, WebGL CompressedHQ without Crunch).");
        }

        private static bool IsSupportedExtension(string path)
        {
            for (int i = 0; i < Extensions.Length; i++)
            {
                if (path.EndsWith(Extensions[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
#endif
