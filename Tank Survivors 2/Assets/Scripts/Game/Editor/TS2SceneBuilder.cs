using Game.Core;
using Game.Data;
using Game.Meta;
using Game.Platform;
using Game.UI.Common;
using Game.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Собирает сцену Assets/Scenes/MainGame.unity со всеми подключенными сервисами,
    /// солнечным двором 3D-Ангара, камерой, URP-светом, EventSystem и модульным uGUI+TMP интерфейсом
    /// (Bulatov + AtariFont + 9-slice спрайты и векторные иконки).
    /// </summary>
    public static class TS2SceneBuilder
    {
        private const string MainScenePath = "Assets/Scenes/MainGame.unity";

        [MenuItem("TS2/Build Production MainGame Scene")]
        public static string BuildMainScene()
        {
            EnsureLayer(8, "EnvironmentObstacle");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Базовая настройка игрока и WebGL под Яндекс Игры (пп. 1.22, 1.1)
            PlayerSettings.productName = "TankSurvivors2";
            PlayerSettings.companyName = "TankFrontierStudio";
            PlayerSettings.WebGL.template = "PROJECT:YandexGames";

            // 2. Свет (1 теплый солнечный Directional Light без теневых каскадов на мобильных)
            var lightGo = new GameObject("Directional Light", typeof(Light));
            var dirLight = lightGo.GetComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.965f, 0.918f, 1f); // #FFF6EA
            dirLight.intensity = 1.35f;
            dirLight.shadows = LightShadows.Hard;
            dirLight.shadowStrength = 0.52f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -34f, 0f);

            Color hangarSky = new Color(0.075f, 0.095f, 0.125f, 1f); // Тёмно-серый тон ангара (запасной фон)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.48f, 0.52f, 0.58f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = hangarSky;
            RenderSettings.fogDensity = 0.008f;

            // 3. Камера с TopDownCameraRig3D
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(TopDownCameraRig3D));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = hangarSky;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 140f;
            var camRig = camGo.GetComponent<TopDownCameraRig3D>();
            SetPrivateField(camRig, "directionalLight", dirLight);

            // 4. Группа основных сервисов (GameBootstrapper)
            var bootGo = new GameObject("GameBootstrapper");
            var boot = bootGo.AddComponent<GameBootstrapper>();
            var yps = bootGo.AddComponent<YandexPlatformService>();
            var pools = bootGo.AddComponent<PoolService>();
            var audioGo = new GameObject("AudioService");
            audioGo.transform.SetParent(bootGo.transform, false);
            var audio = audioGo.AddComponent<AudioService>();

            var musicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/NeonRoadTrip.wav");
            SetPrivateField(audio, "musicClip", musicClip);
            SetPrivateField(boot, "platformService", yps);
            SetPrivateField(boot, "poolService", pools);
            SetPrivateField(boot, "audioService", audio);

            // 5. Закрытый 3D-Ангар (Hangar_Environment_Root) вместо открытого бетонного двора
            var hangarGo = new GameObject("HangarBay3D", typeof(HangarPodiumController3D));
            hangarGo.transform.position = Vector3.zero;
            var podium = hangarGo.GetComponent<HangarPodiumController3D>();

            var pivotGo = new GameObject("TurntablePivot");
            pivotGo.transform.SetParent(hangarGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0.4f, 0f, 0f);
            SetPrivateField(podium, "turntablePivot", pivotGo.transform);

            var envMat = AssetDatabase.LoadAssetAtPath<Material>(HangarEnvironmentSetup.EnvPaletteMatPath);
            var hangarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HangarEnvironmentSetup.HangarPrefabPath);
            if (hangarPrefab == null && envMat != null)
            {
                hangarPrefab = HangarEnvironmentSetup.BuildHangarPrefab(envMat);
            }
            if (hangarPrefab != null)
            {
                var hangarEnv = (GameObject)PrefabUtility.InstantiatePrefab(hangarPrefab, hangarGo.transform);
                hangarEnv.name = "Hangar_Environment_Root";
                hangarEnv.transform.localPosition = new Vector3(pivotGo.transform.localPosition.x, 0f, pivotGo.transform.localPosition.z);
                hangarEnv.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                SetPrivateField(podium, "envPaletteMaterial", envMat);
                SetPrivateField(podium, "hangarEnvironmentPrefab", hangarPrefab);
                SetPrivateField(podium, "hangarEnvironmentRoot", hangarEnv);
            }

            // 6. Игровой мир и Танк игрока
            var worldGo = new GameObject("RunWorldRoot", typeof(InfiniteBiomeChunkStreamer));
            var streamer = worldGo.GetComponent<InfiniteBiomeChunkStreamer>();
            SetPrivateField(streamer, "directionalLight", dirLight);

            var playerGo = new GameObject("PlayerTank3D");

            // 7. RunSessionController
            var sessionGo = new GameObject("RunSessionController", typeof(RunSessionController));
            var session = sessionGo.GetComponent<RunSessionController>();
            var catalog = Resources.Load<GameCatalogDatabase>("Configs/GameCatalogDatabase");

            SetPrivateField(session, "catalog", catalog);
            SetPrivateField(session, "projectilePlayerPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/Projectile_Player.prefab"));
            SetPrivateField(session, "projectileEnemyPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/Projectile_Enemy.prefab"));
            SetPrivateField(session, "explosionPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/VFX_Explosion3D.prefab"));
            SetPrivateField(session, "railBeamPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/RailBeam3D.prefab"));
            SetPrivateField(session, "minePrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/Mine3D.prefab"));
            SetPrivateField(session, "telegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/TelegraphZone3D.prefab"));
            SetPrivateField(session, "lootCratePrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/Loot_PartCrate.prefab"));
            SetPrivateField(session, "xpCrystalPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/XpCrystal3D.prefab"));
            SetPrivateField(session, "medkitPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/Medkit3D.prefab"));
            SetPrivateField(session, "scrapPickupPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Combat/ScrapPickup3D.prefab"));
            SetPrivateField(session, "cameraRig", camRig);
            SetPrivateField(session, "biomeStreamer", streamer);
            SetPrivateField(session, "hangarPodium", podium);
            SetPrivateField(session, "playerTankRoot", playerGo.transform);

            // 8. EventSystem (строго с InputSystemUIInputModule!)
            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // 9. UIRootCanvas (uGUI + TextMeshPro, Scale With Screen Size 1920x1080 Match=0.5 + SafeAreaFitter)
            var canvasGo = new GameObject("UIRootCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UIRootController));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeFitter = safeGo.GetComponent<SafeAreaFitter>();

            var uiRoot = canvasGo.GetComponent<UIRootController>();
            SetPrivateField(uiRoot, "bulatovFontAsset", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/TMP_MainFont.asset"));
            SetPrivateField(uiRoot, "atariFontAsset", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts & Materials/TMP_AtariFont.asset"));
            SetPrivateField(uiRoot, "fallbackSansFontAsset", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/TMP_SansFont.asset"));

            SetPrivateField(uiRoot, "roundedPanelSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/ui_rounded_panel.png"));
            SetPrivateField(uiRoot, "roundedButtonSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/ui_rounded_button.png"));
            SetPrivateField(uiRoot, "roundedPillSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/ui_rounded_pill.png"));
            SetPrivateField(uiRoot, "circleSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/ui_circle.png"));

            SetPrivateField(uiRoot, "worldIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/icon_world.png"));
            SetPrivateField(uiRoot, "settingsIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/icon_settings.png"));
            SetPrivateField(uiRoot, "checkIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/icon_check.png"));
            SetPrivateField(uiRoot, "lockIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/icon_lock.png"));
            SetPrivateField(uiRoot, "arrowUpIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/icon_arrow_up.png"));
            SetPrivateField(uiRoot, "arrowDownIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/icon_arrow_down.png"));
            SetPrivateField(uiRoot, "starBadgeIconSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/icon_star_badge.png"));

            SetPrivateField(uiRoot, "soundOffSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/icon_sound_off.png"));
            SetPrivateField(uiRoot, "soundLowSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/icon_sound_low.png"));
            SetPrivateField(uiRoot, "soundMidSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/icon_sound_mid.png"));
            SetPrivateField(uiRoot, "soundHighSprite", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/icon_sound_high.png"));

            const string sciFi = "Assets/Sprites/UI/StylizedSciFi/";
            SetPrivateField(uiRoot, "bevelPanelSprite", AssetDatabase.LoadAssetAtPath<Sprite>(sciFi + "UI_Panel_Beveled.png"));
            SetPrivateField(uiRoot, "bevelBorderSprite", AssetDatabase.LoadAssetAtPath<Sprite>(sciFi + "UI_Panel_Beveled_Border.png"));
            SetPrivateField(uiRoot, "bevelButtonSprite", AssetDatabase.LoadAssetAtPath<Sprite>(sciFi + "UI_Button_Beveled.png"));
            SetPrivateField(uiRoot, "buttonInnerHighlightSprite", AssetDatabase.LoadAssetAtPath<Sprite>(sciFi + "UI_Button_InnerHighlight.png"));
            SetPrivateField(uiRoot, "barFrameSprite", AssetDatabase.LoadAssetAtPath<Sprite>(sciFi + "UI_Bar_Frame.png"));
            SetPrivateField(uiRoot, "sliderHandleHexSprite", AssetDatabase.LoadAssetAtPath<Sprite>(sciFi + "UI_Slider_Handle_Hex.png"));

            SetPrivateField(uiRoot, "safeAreaFitter", safeFitter);

            // 10. Сохраняем сцену и прописываем её первой в Build Settings
            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };
            AssetDatabase.SaveAssets();

            return $"Built MainGame scene at {MainScenePath}, BuildSettings updated, ProductName={PlayerSettings.productName}";
        }

        private static void SpawnHangarProp(Transform parent, string prefabPath, Vector3 localPos, float yawDegrees)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
        }

        private static void EnsureLayer(int layerIndex, string layerName)
        {
            var tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets == null || tagManagerAssets.Length == 0) return;
            var so = new SerializedObject(tagManagerAssets[0]);
            var layersProp = so.FindProperty("layers");
            if (layersProp != null && layerIndex < layersProp.arraySize)
            {
                var sp = layersProp.GetArrayElementAtIndex(layerIndex);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = layerName;
                    so.ApplyModifiedProperties();
                }
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            if (target == null) return;
            var f = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f != null)
            {
                if (value == null) Debug.LogWarning($"TS2SceneBuilder: Null asset assigned to '{fieldName}' on {target.GetType().Name}");
                f.SetValue(target, value);
            }
            else
            {
                Debug.LogWarning($"TS2SceneBuilder: Field '{fieldName}' not found on {target.GetType().Name}");
            }
        }
    }
}
