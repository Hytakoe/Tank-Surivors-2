using System.Collections.Generic;
using Game.Data;
using Game.Platform;
using Game.Tank;
using UnityEngine;

namespace Game.Meta
{
    /// <summary>
    /// Изолированный offscreen-стенд 3D-превью танка и дрона для окна Лидерборд 2.0.
    /// - Расположен вне арены и ангарного подиума: (0, -250, 0).
    /// - Рендерит в ЕДИНЫЙ переиспользуемый RenderTexture 512x512 (WebGL-safe).
    /// - Полностью отключает стенд и камеру при закрытии окна лидерборда (0 нагрузки в бою и ангаре).
    /// - Корректно освобождает RenderTexture в OnDestroy (Release + Destroy).
    /// - Zero-Allocation в Update.
    /// </summary>
    public sealed class LeaderboardTankPreview3D : MonoBehaviour
    {
        private static readonly Vector3 StageWorldPosition = new Vector3(0f, -250f, 0f);
        private static readonly Vector3 DefaultDroneLocalOffset = new Vector3(1.55f, 1.52f, -0.75f);
        private static readonly Color StageBackgroundColor = new Color(0.055f, 0.082f, 0.130f, 1f);
        private static readonly Quaternion InitialTurntableRotation = Quaternion.Euler(0f, 212f, 0f);

        private const int TextureWidth = 512;
        private const int TextureHeight = 512;
        private const float AutoSpinDegPerSec = 20f;
        private const float DragSensitivity = 0.48f;
        private const float AutoSpinResumeDelay = 1.15f;
        private const float DroneScale = 0.90f;
        private const float DroneBobAmplitude = 0.11f;
        private const float DroneBobSpeed = 2.4f;

        private static Material _cachedMasterPalette;

        private readonly List<Renderer> _rendererScratch = new List<Renderer>(8);
        private readonly List<Collider> _colliderScratch = new List<Collider>(4);

        private RenderTexture _renderTexture;
        private GameObject _stageRoot;
        private Camera _previewCamera;
        private Transform _turntablePivot;
        private ModularTankAssembler _assembler;
        private Transform _droneAnchor;
        private GameObject _droneInstance;
        private string _displayedDroneId = string.Empty;

        private bool _isInitialized;
        private bool _isActive;
        private bool _hasModelToShow;
        private float _droneBobPhase;
        private float _hullIdlePhase;
        private float _resumeAutoSpinTimer;

        public RenderTexture PreviewTexture
        {
            get
            {
                EnsureInitialized();
                return _renderTexture;
            }
        }

        public bool IsPreviewActive => _isActive;
        public bool HasModelVisible => _hasModelToShow;

        /// <summary>
        /// Синхронизирует aspect камеры с реальным соотношением сторон RawImage,
        /// чтобы 3D-окно заполняло всю рамку без растяжения модели и без пересоздания RenderTexture.
        /// </summary>
        public void SetViewportAspect(float widthOverHeight)
        {
            if (_previewCamera == null || widthOverHeight <= 0.05f) return;
            float clamped = Mathf.Clamp(widthOverHeight, 0.5f, 3.2f);
            if (!Mathf.Approximately(_previewCamera.aspect, clamped))
            {
                _previewCamera.aspect = clamped;
            }
        }

        public void SetPreviewActive(bool active)
        {
            if (active)
            {
                EnsureInitialized();
            }

            _isActive = active;
            if (_stageRoot != null) _stageRoot.SetActive(active);
            if (_previewCamera != null) _previewCamera.enabled = active;
        }

        /// <summary>
        /// Собирает точную 3D-модель танка и дрона из записи лидерборда.
        /// Возвращает false, если это старая v1-запись без сборки (модель скрывается).
        /// </summary>
        public bool ShowBuild(in LeaderboardBuildData build, GameCatalogDatabase catalog, bool resetRotation = true)
        {
            EnsureInitialized();

            if (!build.HasBuild || catalog == null)
            {
                _hasModelToShow = false;
                if (_turntablePivot != null) _turntablePivot.gameObject.SetActive(false);
                ClearDroneInstance();
                return false;
            }

            _hasModelToShow = true;
            if (_turntablePivot != null)
            {
                _turntablePivot.gameObject.SetActive(true);
                if (resetRotation)
                {
                    _turntablePivot.localRotation = InitialTurntableRotation;
                    _resumeAutoSpinTimer = 0f;
                }
            }

            TankHullData hull = !string.IsNullOrEmpty(build.HullId)
                ? catalog.FindHullByIdOrArchetype(build.HullId)
                : null;
            if (hull == null) hull = catalog.defaultHull;

            TankTurretData turret = !string.IsNullOrEmpty(build.TurretId)
                ? catalog.FindTurretByIdOrArchetype(build.TurretId)
                : null;
            if (turret == null) turret = catalog.defaultTurret;

            TankWeaponData weapon = !string.IsNullOrEmpty(build.WeaponId)
                ? catalog.FindWeaponByIdOrArchetype(build.WeaponId)
                : null;
            if (weapon == null) weapon = catalog.defaultWeapon;

            TankSkinData skin = !string.IsNullOrEmpty(build.SkinId)
                ? catalog.FindSkinExact(build.SkinId)
                : null;
            if (skin == null) skin = catalog.FindSkin(null);

            Color? customColorOverride = null;
            if (skin != null && skin.isCustomColor && !string.IsNullOrEmpty(build.CustomColorHex))
            {
                if (LeaderboardExtraDataHelper.TryParseHexColor(build.CustomColorHex, out Color parsedCol))
                {
                    customColorOverride = parsedCol;
                }
            }

            if (_assembler != null)
            {
                _assembler.Assemble(hull, turret, weapon, skin, customColorOverride);
                Rarity? hullRarity = !string.IsNullOrEmpty(build.HullId) ? (Rarity?)ClampRarityEnum(build.HullRarity) : null;
                Rarity? turretRarity = !string.IsNullOrEmpty(build.TurretId) ? (Rarity?)ClampRarityEnum(build.TurretRarity) : null;
                Rarity? weaponRarity = !string.IsNullOrEmpty(build.WeaponId) ? (Rarity?)ClampRarityEnum(build.WeaponRarity) : null;
                _assembler.SetRarityOverrides(hullRarity, turretRarity, weaponRarity);

                // Сбрасываем локальную позицию/крен корпуса перед показом новой модели
                if (_assembler.HullRoot != null && _assembler.HullRoot != _assembler.transform)
                {
                    _assembler.HullRoot.localPosition = Vector3.zero;
                    _assembler.HullRoot.localRotation = Quaternion.identity;
                }
                _hullIdlePhase = 0f;
            }

            DroneData drone = !string.IsNullOrEmpty(build.DroneId)
                ? catalog.FindDroneById(build.DroneId)
                : null;
            ApplyDroneModel(drone, catalog);
            return true;
        }

        public void RotateByDragDelta(float deltaX)
        {
            if (!_isActive || !_hasModelToShow || _turntablePivot == null) return;
            _turntablePivot.Rotate(0f, -deltaX * DragSensitivity, 0f, Space.World);
            _resumeAutoSpinTimer = AutoSpinResumeDelay;
        }

        private void Update()
        {
            if (!_isActive || !_hasModelToShow) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (_turntablePivot != null)
            {
                if (_resumeAutoSpinTimer > 0f)
                {
                    _resumeAutoSpinTimer -= dt;
                }
                else
                {
                    _turntablePivot.Rotate(0f, AutoSpinDegPerSec * dt, 0f, Space.World);
                }
            }

            if (_droneAnchor != null && _droneInstance != null)
            {
                _droneBobPhase += dt * DroneBobSpeed;
                if (_droneBobPhase > 62.83185f) _droneBobPhase -= 62.83185f;
                Vector3 pos = DefaultDroneLocalOffset;
                pos.y += Mathf.Sin(_droneBobPhase) * DroneBobAmplitude;
                _droneAnchor.localPosition = pos;
            }

            if (_assembler != null)
            {
                HullLocomotionType loco = _assembler.CurrentLocomotionType;
                if (loco == HullLocomotionType.Walker && _assembler.WalkerAnimator != null)
                {
                    _assembler.WalkerAnimator.TickHangarIdle(dt);
                }
                else if (loco == HullLocomotionType.Hover && _assembler.HullRoot != null && _assembler.HullRoot != _assembler.transform)
                {
                    _hullIdlePhase += dt * 2.4f;
                    if (_hullIdlePhase > 62.83185f) _hullIdlePhase -= 62.83185f;
                    float hoverY = Mathf.Sin(_hullIdlePhase) * 0.08f;
                    float swayRoll = Mathf.Sin(_hullIdlePhase * 0.45f) * 1.4f;
                    _assembler.HullRoot.localPosition = new Vector3(0f, hoverY, 0f);
                    _assembler.HullRoot.localRotation = Quaternion.Euler(0f, 0f, swayRoll);
                }

                _assembler.TacticalTurretAnimator?.TickHangarIdle(dt);
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            _renderTexture = new RenderTexture(TextureWidth, TextureHeight, 16, RenderTextureFormat.Default)
            {
                name = "RT_LeaderboardTankPreview",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            _renderTexture.Create();

            _stageRoot = new GameObject("LeaderboardPreviewStage_Isolated");
            _stageRoot.transform.position = StageWorldPosition;
            _stageRoot.transform.rotation = Quaternion.identity;

            var pivotGo = new GameObject("TurntablePivot");
            _turntablePivot = pivotGo.transform;
            _turntablePivot.SetParent(_stageRoot.transform, false);
            _turntablePivot.localPosition = Vector3.zero;
            _turntablePivot.localRotation = InitialTurntableRotation;

            var tankGo = new GameObject("PreviewTankAssembler");
            tankGo.transform.SetParent(_turntablePivot, false);
            tankGo.transform.localPosition = Vector3.zero;
            tankGo.transform.localRotation = Quaternion.identity;
            _assembler = tankGo.AddComponent<ModularTankAssembler>();

            var droneAnchorGo = new GameObject("PreviewDroneAnchor");
            _droneAnchor = droneAnchorGo.transform;
            _droneAnchor.SetParent(_turntablePivot, false);
            _droneAnchor.localPosition = DefaultDroneLocalOffset;
            _droneAnchor.localRotation = Quaternion.identity;

            // Локальный мягкий студийный свет (без теней и с ограниченным радиусом, чтобы не влиять на арену/ангар)
            CreateLocalLight("KeyLight", new Vector3(-3.2f, 4.4f, -3.5f), new Color(1f, 0.96f, 0.90f), 36f, 16f);
            CreateLocalLight("RimLight", new Vector3(3.6f, 2.8f, 3.2f), new Color(0.30f, 0.78f, 1f), 24f, 16f);
            CreateLocalLight("FillLight", new Vector3(0.8f, 1.6f, -4.8f), new Color(0.80f, 0.88f, 1f), 14f, 16f);

            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0.25f, 3.1f, -6.5f);
            camGo.transform.LookAt(_stageRoot.transform.position + new Vector3(0.15f, 0.82f, 0f));

            _previewCamera = camGo.AddComponent<Camera>();
            _previewCamera.clearFlags = CameraClearFlags.SolidColor;
            _previewCamera.backgroundColor = StageBackgroundColor;
            _previewCamera.fieldOfView = 34f;
            _previewCamera.nearClipPlane = 0.3f;
            _previewCamera.farClipPlane = 30f;
            _previewCamera.depth = -10f;
            _previewCamera.allowHDR = false;
            _previewCamera.allowMSAA = false;
            _previewCamera.useOcclusionCulling = false;
            _previewCamera.targetTexture = _renderTexture;
            _previewCamera.enabled = false;

            _stageRoot.SetActive(false);
        }

        private void CreateLocalLight(string lightName, Vector3 localPos, Color color, float intensity, float range)
        {
            var lightGo = new GameObject(lightName);
            lightGo.transform.SetParent(_stageRoot.transform, false);
            lightGo.transform.localPosition = localPos;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private void ApplyDroneModel(DroneData data, GameCatalogDatabase catalog)
        {
            if (data == null || data.modelPrefab == null)
            {
                ClearDroneInstance();
                return;
            }

            if (_droneInstance != null && string.Equals(_displayedDroneId, data.id, System.StringComparison.Ordinal))
            {
                return;
            }

            ClearDroneInstance();
            if (_droneAnchor == null) return;

            _droneInstance = Instantiate(data.modelPrefab, _droneAnchor, false);
            _droneInstance.name = "LbPreviewDrone_" + data.modelPrefab.name;
            _droneInstance.transform.localPosition = Vector3.zero;
            _droneInstance.transform.localRotation = data.modelPrefab.transform.localRotation;
            _droneInstance.transform.localScale = data.modelPrefab.transform.localScale * DroneScale;
            _displayedDroneId = data.id;

            _colliderScratch.Clear();
            _droneInstance.GetComponentsInChildren(true, _colliderScratch);
            for (int i = 0; i < _colliderScratch.Count; i++)
            {
                if (_colliderScratch[i] != null) _colliderScratch[i].enabled = false;
            }
            _colliderScratch.Clear();

            Material mat = ResolveMasterPaletteMaterial(catalog);
            if (mat != null)
            {
                _rendererScratch.Clear();
                _droneInstance.GetComponentsInChildren(true, _rendererScratch);
                for (int i = 0; i < _rendererScratch.Count; i++)
                {
                    Renderer r = _rendererScratch[i];
                    if (r != null) r.sharedMaterial = mat;
                }
                _rendererScratch.Clear();
            }
        }

        private void ClearDroneInstance()
        {
            if (_droneInstance != null)
            {
                Destroy(_droneInstance);
                _droneInstance = null;
            }
            _displayedDroneId = string.Empty;
        }

        private Material ResolveMasterPaletteMaterial(GameCatalogDatabase catalog)
        {
            if (_cachedMasterPalette != null) return _cachedMasterPalette;

            if (catalog != null && catalog.enemies != null)
            {
                for (int i = 0; i < catalog.enemies.Count; i++)
                {
                    EnemyArchetypeData arch = catalog.enemies[i];
                    if (arch == null || arch.prefab3D == null) continue;
                    _rendererScratch.Clear();
                    arch.prefab3D.GetComponentsInChildren(true, _rendererScratch);
                    for (int r = 0; r < _rendererScratch.Count; r++)
                    {
                        Material m = _rendererScratch[r] != null ? _rendererScratch[r].sharedMaterial : null;
                        if (m != null && m.name.Contains("Mat_MasterPalette"))
                        {
                            _cachedMasterPalette = m;
                            _rendererScratch.Clear();
                            return _cachedMasterPalette;
                        }
                    }
                }
                _rendererScratch.Clear();
            }

#if UNITY_EDITOR
            _cachedMasterPalette = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_MasterPalette.mat");
#endif
            return _cachedMasterPalette;
        }

        private static Rarity ClampRarityEnum(int value)
        {
            if (value < 0) return Rarity.Common;
            if (value > (int)Rarity.Mythic) return Rarity.Mythic;
            return (Rarity)value;
        }

        private void OnDestroy()
        {
            _isActive = false;
            ClearDroneInstance();

            if (_previewCamera != null)
            {
                _previewCamera.enabled = false;
                _previewCamera.targetTexture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }

            if (_stageRoot != null)
            {
                Destroy(_stageRoot);
                _stageRoot = null;
            }
        }
    }
}
