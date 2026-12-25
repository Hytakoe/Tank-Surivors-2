using System.Collections.Generic;
using Game.Core;
using Game.Cosmetics;
using Game.Data;
using Game.Tank;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Meta
{
    /// <summary>
    /// 3D-подиум Ангара: демонстрирует собранный модульный танк игрока с активным скином
    /// и парящего рядом экипированного/просматриваемого 3D-дрона.
    /// Поддерживает вращение свайпом/мышью и плавное автоматическое кружение.
    /// </summary>
    public sealed class HangarPodiumController3D : MonoBehaviour
    {
        [SerializeField] private Transform turntablePivot;
        [SerializeField] private ModularTankAssembler previewAssembler;
        [SerializeField] private float idleSpinDegPerSec = 18f;

        [Header("Hangar Environment")]
        [SerializeField] private Material envPaletteMaterial;
        [SerializeField] private GameObject hangarEnvironmentPrefab;
        [SerializeField] private GameObject hangarEnvironmentRoot;

        [Header("Drone Preview")]
        [SerializeField] private Material masterPaletteMaterial;
        [SerializeField] private Vector3 droneLocalOffset = new Vector3(1.55f, 1.52f, -1.05f);
        [SerializeField] private float droneScale = 0.92f;
        [SerializeField] private float droneBobAmplitude = 0.11f;
        [SerializeField] private float droneBobSpeed = 2.4f;

        private static Material _cachedMasterPalette;

        private readonly List<Renderer> _rendererScratch = new List<Renderer>(8);
        private readonly List<Collider> _colliderScratch = new List<Collider>(4);

        private GameCatalogDatabase _catalog;
        private Transform _droneAnchor;
        private GameObject _droneInstance;
        private string _displayedDroneId = string.Empty;
        private DroneData _previewDrone;
        private float _droneBobPhase;
        private float _hullIdlePhase;
        private bool _eventsSubscribed;

        private bool _isVisible = true;
        private bool _dragging;
        private float _lastPointerX;

        public void Setup(GameCatalogDatabase catalog, SkinLoadoutService skins)
        {
            _catalog = catalog;

            if (previewAssembler == null)
            {
                var go = new GameObject("HangarPreviewTank");
                go.transform.SetParent(turntablePivot != null ? turntablePivot : transform, false);
                previewAssembler = go.AddComponent<ModularTankAssembler>();
            }

            if (catalog != null)
            {
                TankHullData startHull = ResolveStartHull(catalog);
                previewAssembler.Assemble(
                    startHull,
                    catalog.defaultTurret,
                    catalog.defaultWeapon,
                    skins != null ? skins.DisplayedSkin : null,
                    skins != null ? (Color?)skins.DisplayedCustomColor : null);
            }

            EnsureHangarEnvironment();
            EnsureDroneAnchor();
            SubscribeEvents();
            RefreshDroneFromEquipped();
        }

        private void EnsureHangarEnvironment()
        {
            if (hangarEnvironmentRoot == null)
            {
                Transform existing = transform.Find("Hangar_Environment_Root");
                if (existing != null)
                {
                    hangarEnvironmentRoot = existing.gameObject;
                }
                else if (hangarEnvironmentPrefab != null)
                {
                    hangarEnvironmentRoot = Instantiate(hangarEnvironmentPrefab, transform, false);
                    hangarEnvironmentRoot.name = "Hangar_Environment_Root";
                }
            }

            if (hangarEnvironmentRoot == null) return;

            // Точно выравниваем центр площадки ангара под пивот танка (Y = 0.0 для гусениц/шагоходов/ховеров)
            if (turntablePivot != null)
            {
                hangarEnvironmentRoot.transform.localPosition = new Vector3(
                    turntablePivot.localPosition.x,
                    0f,
                    turntablePivot.localPosition.z);
            }
            // Поворачиваем ангар на 180° по Y, чтобы шлюзовые ворота, вентиляторы и маячки находились за танком (+Z)
            hangarEnvironmentRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            _colliderScratch.Clear();
            hangarEnvironmentRoot.GetComponentsInChildren(true, _colliderScratch);
            for (int i = 0; i < _colliderScratch.Count; i++)
            {
                if (_colliderScratch[i] != null) _colliderScratch[i].enabled = false;
            }
            _colliderScratch.Clear();

            Material envMat = envPaletteMaterial;
#if UNITY_EDITOR
            if (envMat == null)
            {
                envMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_EnvPalette.mat");
            }
#endif
            if (envMat != null)
            {
                _rendererScratch.Clear();
                hangarEnvironmentRoot.GetComponentsInChildren(true, _rendererScratch);
                for (int i = 0; i < _rendererScratch.Count; i++)
                {
                    Renderer r = _rendererScratch[i];
                    if (r != null && (r.sharedMaterial == null || r.sharedMaterial.name.Contains("Default")))
                    {
                        r.sharedMaterial = envMat;
                    }
                }
                _rendererScratch.Clear();
            }

            hangarEnvironmentRoot.SetActive(_isVisible);
        }

        private void OnEnable()
        {
            if (_catalog != null)
            {
                SubscribeEvents();
                RefreshDroneDisplay();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            ClearDroneInstance();
        }

        private void SubscribeEvents()
        {
            if (_eventsSubscribed) return;
            EventBus.Subscribe<DroneEquippedChangedEvent>(OnDroneEquippedChanged);
            EventBus.Subscribe<DroneStateChangedEvent>(OnDroneStateChanged);
            EventBus.Subscribe<FeatureUnlockedEvent>(OnFeatureUnlocked);
            _eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_eventsSubscribed) return;
            EventBus.Unsubscribe<DroneEquippedChangedEvent>(OnDroneEquippedChanged);
            EventBus.Unsubscribe<DroneStateChangedEvent>(OnDroneStateChanged);
            EventBus.Unsubscribe<FeatureUnlockedEvent>(OnFeatureUnlocked);
            _eventsSubscribed = false;
        }

        private void OnDroneEquippedChanged(DroneEquippedChangedEvent evt)
        {
            if (_previewDrone == null) RefreshDroneFromEquipped();
        }

        private void OnDroneStateChanged(DroneStateChangedEvent evt)
        {
            if (_previewDrone == null) RefreshDroneFromEquipped();
        }

        private void OnFeatureUnlocked(FeatureUnlockedEvent evt)
        {
            if (evt.Feature == GameFeatureId.Drones && _previewDrone == null)
            {
                RefreshDroneFromEquipped();
            }
        }

        public void SetPreviewDrone(DroneData drone)
        {
            _previewDrone = drone;
            RefreshDroneDisplay();
        }

        public void ClearPreviewDrone()
        {
            if (_previewDrone == null) return;
            _previewDrone = null;
            RefreshDroneFromEquipped();
        }

        public void RefreshDroneFromEquipped()
        {
            if (_previewDrone != null)
            {
                ApplyDroneModel(_previewDrone);
                return;
            }

            var run = RunSessionController.Instance;
            bool dronesUnlocked = run != null && run.FeatureUnlocks != null
                ? run.FeatureUnlocks.AreDronesUnlocked
                : (YG.YG2.saves != null && YG.YG2.saves.dronesUnlocked);

            if (!dronesUnlocked)
            {
                ClearDroneInstance();
                return;
            }

            DroneData equipped = run != null && run.Drones != null
                ? run.Drones.GetEquippedDrone()
                : (GameBootstrapper.Instance != null && GameBootstrapper.Instance.Drones != null
                    ? GameBootstrapper.Instance.Drones.GetEquippedDrone()
                    : null);

            ApplyDroneModel(equipped);
        }

        private void RefreshDroneDisplay()
        {
            if (_previewDrone != null) ApplyDroneModel(_previewDrone);
            else RefreshDroneFromEquipped();
        }

        private void EnsureDroneAnchor()
        {
            if (_droneAnchor != null) return;
            Transform parent = turntablePivot != null ? turntablePivot : transform;
            var go = new GameObject("HangarDroneAnchor");
            _droneAnchor = go.transform;
            _droneAnchor.SetParent(parent, false);
            _droneAnchor.localPosition = droneLocalOffset;
            _droneAnchor.localRotation = Quaternion.identity;
        }

        private void ApplyDroneModel(DroneData data)
        {
            if (data == null || data.modelPrefab == null)
            {
                ClearDroneInstance();
                return;
            }

            if (_droneInstance != null && _displayedDroneId == data.id)
            {
                return;
            }

            ClearDroneInstance();
            EnsureDroneAnchor();

            _droneInstance = Instantiate(data.modelPrefab, _droneAnchor, false);
            _droneInstance.name = "Preview_" + data.modelPrefab.name;
            _droneInstance.transform.localPosition = Vector3.zero;
            _droneInstance.transform.localRotation = data.modelPrefab.transform.localRotation;
            _droneInstance.transform.localScale = data.modelPrefab.transform.localScale * droneScale;
            _displayedDroneId = data.id;

            _colliderScratch.Clear();
            _droneInstance.GetComponentsInChildren(true, _colliderScratch);
            for (int i = 0; i < _colliderScratch.Count; i++)
            {
                if (_colliderScratch[i] != null) _colliderScratch[i].enabled = false;
            }
            _colliderScratch.Clear();

            Material mat = ResolveMasterPaletteMaterial(_catalog);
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
            if (masterPaletteMaterial != null) return masterPaletteMaterial;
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

        public void RefreshSkin(TankSkinData skin, Color? customColorOverride = null)
        {
            if (previewAssembler != null) previewAssembler.ApplySkin(skin, customColorOverride);
        }

        public void RefreshFromLoadout(SkinLoadoutService skins)
        {
            if (previewAssembler == null || skins == null) return;
            previewAssembler.ApplySkin(skins.DisplayedSkin, skins.DisplayedCustomColor);
        }

        public void RefreshEquippedHullFromSaves(SkinLoadoutService skins)
        {
            if (previewAssembler == null || _catalog == null) return;
            TankHullData hull = ResolveStartHull(_catalog);
            TankTurretData turret = ResolveStartTurret(_catalog);
            previewAssembler.Assemble(
                hull,
                turret,
                _catalog.defaultWeapon,
                skins != null ? skins.DisplayedSkin : null,
                skins != null ? (Color?)skins.DisplayedCustomColor : null);
        }

        public void PreviewEquippedTurret(TankTurretData turret, SkinLoadoutService skins)
        {
            if (previewAssembler == null || _catalog == null) return;
            TankHullData hull = ResolveStartHull(_catalog);
            previewAssembler.Assemble(
                hull,
                turret != null ? turret : _catalog.defaultTurret,
                _catalog.defaultWeapon,
                skins != null ? skins.DisplayedSkin : null,
                skins != null ? (Color?)skins.DisplayedCustomColor : null);
        }

        private static TankTurretData ResolveStartTurret(GameCatalogDatabase catalog)
        {
            if (catalog == null) return null;
            return catalog.defaultTurret;
        }

        private static TankHullData ResolveStartHull(GameCatalogDatabase catalog)
        {
            if (catalog == null) return null;
            string savedHullId = YG.YG2.saves != null ? YG.YG2.saves.equippedHullId : null;
            if (!string.IsNullOrEmpty(savedHullId))
            {
                TankHullData found = catalog.FindHullByIdOrArchetype(savedHullId);
                if (found != null) return found;
            }
            return catalog.defaultHull;
        }

        public void SetHangarVisible(bool visible)
        {
            _isVisible = visible;
            if (hangarEnvironmentRoot != null) hangarEnvironmentRoot.SetActive(visible);
            gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (!_isVisible) return;
            float dt = Time.unscaledDeltaTime;

            if (_droneAnchor != null && _droneInstance != null)
            {
                _droneBobPhase += dt * droneBobSpeed;
                if (_droneBobPhase > 62.83185f) _droneBobPhase -= 62.83185f;
                Vector3 pos = droneLocalOffset;
                pos.y += Mathf.Sin(_droneBobPhase) * droneBobAmplitude;
                _droneAnchor.localPosition = pos;
            }

            if (previewAssembler != null)
            {
                HullLocomotionType loco = previewAssembler.CurrentLocomotionType;
                if (loco == HullLocomotionType.Walker && previewAssembler.WalkerAnimator != null)
                {
                    previewAssembler.WalkerAnimator.TickHangarIdle(dt);
                }
                else if (loco == HullLocomotionType.Hover && previewAssembler.HullRoot != null && previewAssembler.HullRoot != previewAssembler.transform)
                {
                    _hullIdlePhase += dt * 2.4f;
                    if (_hullIdlePhase > 62.83185f) _hullIdlePhase -= 62.83185f;
                    float hoverY = Mathf.Sin(_hullIdlePhase) * 0.08f;
                    float swayRoll = Mathf.Sin(_hullIdlePhase * 0.45f) * 1.4f;
                    previewAssembler.HullRoot.localPosition = new Vector3(0f, hoverY, 0f);
                    previewAssembler.HullRoot.localRotation = Quaternion.Euler(0f, 0f, swayRoll);
                }

                previewAssembler.TacticalTurretAnimator?.TickHangarIdle(dt);
            }

            Transform pivot = turntablePivot != null ? turntablePivot : (previewAssembler != null ? previewAssembler.transform : transform);

            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            bool pointerOverUi = eventSystem != null && eventSystem.IsPointerOverGameObject();

            bool pointerDown = false;
            float pointerX = 0f;

            if (!pointerOverUi && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                pointerDown = true;
                pointerX = Mouse.current.position.ReadValue().x;
            }
            else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
                bool touchOverUi = pointerOverUi || (eventSystem != null && eventSystem.IsPointerOverGameObject(touchId));
                if (!touchOverUi)
                {
                    pointerDown = true;
                    pointerX = Touchscreen.current.primaryTouch.position.ReadValue().x;
                }
            }

            if (pointerDown)
            {
                if (!_dragging)
                {
                    _dragging = true;
                    _lastPointerX = pointerX;
                }
                else
                {
                    float dx = pointerX - _lastPointerX;
                    _lastPointerX = pointerX;
                    pivot.Rotate(0f, -dx * 0.4f, 0f, Space.World);
                }
            }
            else
            {
                _dragging = false;
                pivot.Rotate(0f, idleSpinDegPerSec * dt, 0f, Space.World);
            }
        }
    }
}
