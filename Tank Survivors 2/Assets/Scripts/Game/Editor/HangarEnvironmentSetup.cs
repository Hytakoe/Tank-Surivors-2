using System.IO;
using Game.Meta;
using Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Настраивает импорт FBX закрытого sci-fi ангара (Mat_EnvPalette, без коллайдеров),
    /// собирает префаб Hangar_Environment_Root.prefab и подключает его к HangarBay3D в активной сцене.
    /// </summary>
    public static class HangarEnvironmentSetup
    {
        public const string HangarFbxFolder = "Assets/Models/Environment/Hangar";
        public const string HangarPrefabFolder = "Assets/Prefabs/Environment/Hangar";
        public const string HangarPrefabPath = HangarPrefabFolder + "/Hangar_Environment_Root.prefab";
        public const string EnvPaletteMatPath = "Assets/Materials/Mat_EnvPalette.mat";

        private static readonly string[] FbxNames =
        {
            "Hangar_Shell.fbx",
            "Hangar_Props.fbx",
            "Hangar_VentFan_01.fbx",
            "Hangar_VentFan_02.fbx",
            "Hangar_Beacon_01.fbx",
            "Hangar_Beacon_02.fbx",
            "Hangar_ScannerRing.fbx",
        };

        [MenuItem("TS2/Setup Hangar Environment 3D")]
        public static void SetupHangarEnvironment()
        {
            Material envMat = AssetDatabase.LoadAssetAtPath<Material>(EnvPaletteMatPath);
            if (envMat == null)
            {
                Debug.LogError($"[HangarSetup] Не найден материал: {EnvPaletteMatPath}");
                return;
            }

            ConfigureFbxImporters(envMat);
            GameObject prefab = BuildHangarPrefab(envMat);
            if (prefab == null) return;

            WireIntoActiveScene(prefab, envMat);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HangarSetup] Готово! Префаб собран: {HangarPrefabPath}");
        }

        private static void ConfigureFbxImporters(Material envMat)
        {
            for (int i = 0; i < FbxNames.Length; i++)
            {
                string path = $"{HangarFbxFolder}/{FbxNames[i]}";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogWarning($"[HangarSetup] FBX не найден: {path}");
                    continue;
                }

                bool changed = false;
                if (importer.addCollider) { importer.addCollider = false; changed = true; }
                if (importer.isReadable) { importer.isReadable = false; changed = true; }
                if (importer.importCameras) { importer.importCameras = false; changed = true; }
                if (importer.importLights) { importer.importLights = false; changed = true; }
                if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    changed = true;
                }
                if (importer.meshCompression != ModelImporterMeshCompression.Low)
                {
                    importer.meshCompression = ModelImporterMeshCompression.Low;
                    changed = true;
                }

                var matId = new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvPalette");
                importer.AddRemap(matId, envMat);

                if (changed)
                {
                    importer.SaveAndReimport();
                }
                else
                {
                    importer.SaveAndReimport();
                }
            }
        }

        public static GameObject BuildHangarPrefab(Material envMat)
        {
            if (!AssetDatabase.IsValidFolder(HangarPrefabFolder))
            {
                Directory.CreateDirectory(HangarPrefabFolder);
                AssetDatabase.Refresh();
            }

            var root = new GameObject("Hangar_Environment_Root");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            for (int i = 0; i < FbxNames.Length; i++)
            {
                string path = $"{HangarFbxFolder}/{FbxNames[i]}";
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (fbx == null)
                {
                    Debug.LogWarning($"[HangarSetup] Пропуск отсутствующего FBX: {path}");
                    continue;
                }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
                inst.name = Path.GetFileNameWithoutExtension(FbxNames[i]);
                inst.transform.localPosition = fbx.transform.localPosition;
                inst.transform.localRotation = fbx.transform.localRotation;
                inst.transform.localScale = fbx.transform.localScale;

                StripCollidersAndAssignMaterial(inst, envMat);
            }

            // Лёгкий URP-friendly свет без теней (локальные координаты заданы с учётом поворота корня на 180° по Y):
            // после разворота корня KeyLight оказывается над танком, а Rim/Fill — перед воротами и вентиляторами.
            AddHangarLight(root.transform, "HangarKeyLight", new Vector3(0f, 8.2f, 3.5f), new Color(1.0f, 0.96f, 0.90f), 32f, 26f);
            AddHangarLight(root.transform, "HangarDoorFill", new Vector3(0f, 5.4f, -11.5f), new Color(0.76f, 0.88f, 1.0f), 26f, 24f);
            AddHangarLight(root.transform, "HangarRimCyan", new Vector3(8.5f, 6.8f, -9.5f), new Color(0.32f, 0.82f, 1.0f), 26f, 24f);
            AddHangarLight(root.transform, "HangarRimAmber", new Vector3(-8.5f, 6.8f, -9.5f), new Color(1.0f, 0.72f, 0.36f), 26f, 24f);

            var animator = root.AddComponent<HangarEnvironmentAnimator>();
            animator.CacheTargets();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, HangarPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void AddHangarLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static void StripCollidersAndAssignMaterial(GameObject go, Material envMat)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) Object.DestroyImmediate(cols[i]);
            }

            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                var mats = new Material[Mathf.Max(1, rends[i].sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = envMat;
                rends[i].sharedMaterials = mats;
                rends[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rends[i].receiveShadows = true;
            }
        }

        private static void WireIntoActiveScene(GameObject prefab, Material envMat)
        {
            var podium = Object.FindFirstObjectByType<HangarPodiumController3D>(FindObjectsInactive.Include);
            if (podium == null)
            {
                Debug.LogWarning("[HangarSetup] В открытой сцене не найден HangarPodiumController3D. Откройте MainGame.unity и повторите.");
                return;
            }

            Transform bay = podium.transform;
            // Отключаем старый открытый двор (CourtyardGrid5x5 и уличные пропсы), если они есть
            for (int i = 0; i < bay.childCount; i++)
            {
                Transform child = bay.GetChild(i);
                if (child.name == "CourtyardGrid5x5" ||
                    child.name.StartsWith("Obstacle_", System.StringComparison.Ordinal) ||
                    child.name.StartsWith("Decor_", System.StringComparison.Ordinal))
                {
                    child.gameObject.SetActive(false);
                }
            }

            Transform existing = bay.Find("Hangar_Environment_Root");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, bay);
            inst.name = "Hangar_Environment_Root";

            var so = new SerializedObject(podium);
            var pivotProp = so.FindProperty("turntablePivot");
            Vector3 alignPos = Vector3.zero;
            if (pivotProp != null && pivotProp.objectReferenceValue is Transform pivot)
            {
                alignPos = new Vector3(pivot.localPosition.x, 0f, pivot.localPosition.z);
            }
            inst.transform.localPosition = alignPos;
            // Разворот на 180° по Y, чтобы шлюзовые ворота, вентиляторы и маячки находились перед камерой (+Z)
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var envMatProp = so.FindProperty("envPaletteMaterial");
            if (envMatProp != null) envMatProp.objectReferenceValue = envMat;
            var envPrefabProp = so.FindProperty("hangarEnvironmentPrefab");
            if (envPrefabProp != null) envPrefabProp.objectReferenceValue = prefab;
            var envInstProp = so.FindProperty("hangarEnvironmentRoot");
            if (envInstProp != null) envInstProp.objectReferenceValue = inst;
            so.ApplyModifiedPropertiesWithoutUndo();

            var camRig = Object.FindFirstObjectByType<TopDownCameraRig3D>(FindObjectsInactive.Include);
            if (camRig != null)
            {
                var camSo = new SerializedObject(camRig);
                SetFloatProp(camSo, "landscapeFov", 48f);
                SetVectorProp(camSo, "hangarCamPos", new Vector3(-0.8f, 2.35f, -8.8f));
                SetVectorProp(camSo, "hangarPortraitCamPos", new Vector3(0.0f, 2.75f, -9.8f));
                SetVectorProp(camSo, "hangarLookTarget", new Vector3(0f, 1.55f, 0f));
                SetFloatProp(camSo, "hangarLandscapeLookOffsetX", -2.8f);
                var skyProp = camSo.FindProperty("hangarSkyColor");
                if (skyProp != null) skyProp.colorValue = new Color(0.075f, 0.095f, 0.125f, 1f);
                var ambProp = camSo.FindProperty("hangarAmbientColor");
                if (ambProp != null) ambProp.colorValue = new Color(0.48f, 0.52f, 0.58f, 1f);
                camSo.ApplyModifiedPropertiesWithoutUndo();

                var cam = camRig.GetComponent<Camera>();
                if (cam != null) cam.backgroundColor = new Color(0.075f, 0.095f, 0.125f, 1f);
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid()) EditorSceneManager.MarkSceneDirty(active);
        }

        private static void SetFloatProp(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        private static void SetVectorProp(SerializedObject so, string name, Vector3 value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.vector3Value = value;
        }
    }
}
