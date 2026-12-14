using Game.Combat;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    public static class TS2CombatPrefabsBuilder
    {
        private const string PrefabDir = "Assets/Prefabs/Combat";
        private const string MatDir = "Assets/Materials/Combat";

        public static string BuildAllCombatPrefabs()
        {
            EnsureDir("Assets/Materials");
            EnsureDir(MatDir);
            EnsureDir("Assets/Prefabs");
            EnsureDir(PrefabDir);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            Shader litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (unlitShader == null) unlitShader = litShader;

            Material opaqueGlowMat = CreateOrLoadMat($"{MatDir}/Mat_CombatGlowOpaque.mat", unlitShader, new Color(0.3f, 0.9f, 1f, 1f), false);
            Material enemyProjMat = CreateOrLoadMat($"{MatDir}/Mat_EnemyPlasma.mat", unlitShader, new Color(1f, 0.28f, 0.18f, 1f), false);
            Material transparentFxMat = CreateOrLoadMat($"{MatDir}/Mat_CombatFxTransparent.mat", unlitShader, new Color(1f, 0.55f, 0.15f, 0.65f), true);
            Material pickupXpMat = CreateOrLoadMat($"{MatDir}/Mat_PickupXp.mat", litShader, new Color(0.18f, 0.95f, 0.85f, 1f), false, true);
            Material pickupMedMat = CreateOrLoadMat($"{MatDir}/Mat_PickupMedkit.mat", litShader, new Color(0.22f, 0.92f, 0.35f, 1f), false, true);
            Material pickupScrapMat = CreateOrLoadMat($"{MatDir}/Mat_PickupScrap.mat", litShader, new Color(1f, 0.78f, 0.2f, 1f), false, true);
            Material mineMat = CreateOrLoadMat($"{MatDir}/Mat_Mine3D.mat", litShader, new Color(0.95f, 0.22f, 0.18f, 1f), false, true);

            BuildPrefab("Projectile_Player", PrimitiveType.Cube, new Vector3(0.18f, 0.14f, 0.75f), opaqueGlowMat, go => go.AddComponent<Projectile3D>());
            BuildPrefab("Projectile_Enemy", PrimitiveType.Sphere, new Vector3(0.42f, 0.42f, 0.42f), enemyProjMat, go => go.AddComponent<EnemyProjectile3D>());
            BuildPrefab("VFX_Explosion3D", PrimitiveType.Sphere, Vector3.one, transparentFxMat, go => go.AddComponent<Explosion3D>());
            BuildPrefab("RailBeam3D", PrimitiveType.Cube, new Vector3(0.25f, 0.25f, 1f), opaqueGlowMat, go => go.AddComponent<RailBeam3D>());
            BuildPrefab("Mine3D", PrimitiveType.Cylinder, new Vector3(0.65f, 0.14f, 0.65f), mineMat, go => go.AddComponent<Mine3D>());
            BuildPrefab("TelegraphZone3D", PrimitiveType.Cylinder, new Vector3(1f, 0.02f, 1f), transparentFxMat, go => go.AddComponent<TelegraphZone3D>());

            BuildPrefab("XpCrystal3D", PrimitiveType.Cube, new Vector3(0.32f, 0.46f, 0.32f), pickupXpMat, go =>
            {
                go.transform.rotation = Quaternion.Euler(35f, 45f, 0f);
            });
            BuildPrefab("Medkit3D", PrimitiveType.Cube, new Vector3(0.62f, 0.36f, 0.52f), pickupMedMat, null);
            BuildPrefab("ScrapPickup3D", PrimitiveType.Cylinder, new Vector3(0.46f, 0.14f, 0.46f), pickupScrapMat, null);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return "Built 9 lightweight URP WebGL combat/pickup prefabs.";
        }

        private static void BuildPrefab(string name, PrimitiveType primitive, Vector3 scale, Material mat, System.Action<GameObject> setup)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            var root = new GameObject(name);
            var meshGo = GameObject.CreatePrimitive(primitive);
            meshGo.name = "Visual";
            meshGo.transform.SetParent(root.transform, false);
            meshGo.transform.localScale = scale;

            Collider col = meshGo.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            var rend = meshGo.GetComponent<MeshRenderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            setup?.Invoke(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static Material CreateOrLoadMat(string path, Shader shader, Color color, bool transparent, bool emission = false)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3000;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 1.4f);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDir(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            int idx = dir.LastIndexOf('/');
            if (idx > 0) AssetDatabase.CreateFolder(dir.Substring(0, idx), dir.Substring(idx + 1));
        }
    }
}
