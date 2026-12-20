using System.Collections.Generic;
using Game.Data;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Собирает 3D-танк из 3 стандартизованных модулей (Hull -> Socket_Turret -> Turret -> Socket_Weapon -> Weapon),
    /// динамически подгоняет 3D-обвесы скина по закэшированным локальным габаритам деталей
    /// (перевод осей Blender [-Y вперёд, +Z вверх, +X вправо] -> Unity [+Z вперёд, +Y вверх, -X вправо])
    /// и применяет перекрас/редкость к базовым деталям СТРОГО через MaterialPropertyBlock без копий материалов.
    /// </summary>
    public sealed class ModularTankAssembler : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SkinBlendId = Shader.PropertyToID("_SkinBlend");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

        private static Material _cachedBaseSkinMaterial;
        private MaterialPropertyBlock _mpb;

        private GameObject _hullInstance;
        private GameObject _turretInstance;
        private GameObject _weaponInstance;
        private GameObject _auxTurretInstance;
        private GameObject _muzzleFlashPrefab;
        private Transform _muzzleFlashMain;
        private Transform _muzzleFlashL;
        private Transform _muzzleFlashR;

        // Контейнеры для 3D-обвесов текущего скина (живут внутри соответствующих узлов Hull/Turret/Weapon)
        private readonly List<GameObject> _hullSkinAttachments = new List<GameObject>(4);
        private readonly List<GameObject> _turretSkinAttachments = new List<GameObject>(4);
        private readonly List<GameObject> _weaponSkinAttachments = new List<GameObject>(2);

        // Кэш рендереров базовых деталей (НЕ включает 3D-обвесы скина и вспышки выстрела)
        private readonly List<Renderer> _hullBaseRenderers = new List<Renderer>(8);
        private readonly List<Renderer> _turretBaseRenderers = new List<Renderer>(8);
        private readonly List<Renderer> _weaponBaseRenderers = new List<Renderer>(8);
        private readonly List<Renderer> _auxBaseRenderers = new List<Renderer>(8);

        // Временный буфер для обхода иерархии без лишних аллокаций при сборке/смене скина
        private readonly List<MeshFilter> _meshFilterScratch = new List<MeshFilter>(16);
        private readonly List<Renderer> _rendererScratch = new List<Renderer>(16);
        private readonly List<Collider> _colliderScratch = new List<Collider>(8);

        // Кэш локальных габаритов базовых деталей (в пространстве соответствующего модуля)
        private Bounds _hullLocalBounds;
        private Bounds _turretLocalBounds;
        private Bounds _weaponLocalBounds;
        private bool _hasHullBounds;
        private bool _hasTurretBounds;
        private bool _hasWeaponBounds;

        private TankSkinData _currentSkin;
        private TankSkinData _attachmentsBuiltForSkin;
        private bool _hasCustomColorOverride;
        private Color _customColorOverride = Color.white;
        private Color _resolvedBaseTint = Color.white;
        private Rarity? _hullRarityOverride;
        private Rarity? _turretRarityOverride;
        private Rarity? _weaponRarityOverride;

        public TankHullData HullData { get; private set; }
        public TankTurretData TurretData { get; private set; }
        public TankWeaponData WeaponData { get; private set; }
        public TankSkinData CurrentSkin => _currentSkin;
        public Color ResolvedBaseTint => _resolvedBaseTint;

        public Transform HullRoot => _hullInstance != null ? _hullInstance.transform : transform;
        public WalkerLegAnimator3D WalkerAnimator { get; private set; }
        public TacticalTurretAnimator3D TacticalTurretAnimator { get; private set; }
        public HullLocomotionType CurrentLocomotionType => HullData != null ? HullData.locomotionType : HullLocomotionType.Tracked;
        public Transform SocketTurret { get; private set; }
        public Transform SocketWeapon { get; private set; }
        public Transform SocketSkinTurretTop { get; private set; }
        public Transform SocketSkinTurretRear { get; private set; }
        public Transform SocketAuxTurret { get; private set; }
        public Transform SocketMineDrop { get; private set; }
        public Transform AuxTurretInstanceTransform => _auxTurretInstance != null ? _auxTurretInstance.transform : null;

        public Transform FirePoint { get; private set; }
        public Transform FirePointL { get; private set; }
        public Transform FirePointR { get; private set; }
        public Transform MuzzleFlashMain => _muzzleFlashMain;
        public Transform MuzzleFlashL => _muzzleFlashL;
        public Transform MuzzleFlashR => _muzzleFlashR;
        public Transform RecoilSlide { get; private set; }
        public Transform RecoilSlideL { get; private set; }
        public Transform RecoilSlideR { get; private set; }
        public Transform RotaryBarrels { get; private set; }

        public void SetMuzzleFlashPrefab(GameObject prefab)
        {
            _muzzleFlashPrefab = prefab;
        }

        public void Assemble(TankHullData hull, TankTurretData turret, TankWeaponData weapon, TankSkinData skin = null)
        {
            Assemble(hull, turret, weapon, skin, null);
        }

        public void Assemble(TankHullData hull, TankTurretData turret, TankWeaponData weapon, TankSkinData skin, Color? customColorOverride)
        {
            EnsureMpb();
            if (skin != null)
            {
                _currentSkin = skin;
                _hasCustomColorOverride = customColorOverride.HasValue;
                if (customColorOverride.HasValue) _customColorOverride = customColorOverride.Value;
            }
            else if (customColorOverride.HasValue)
            {
                _hasCustomColorOverride = true;
                _customColorOverride = customColorOverride.Value;
            }

            bool hullChanged = hull != HullData || _hullInstance == null;
            bool turretChanged = hullChanged || turret != TurretData || _turretInstance == null;
            bool weaponChanged = turretChanged || weapon != WeaponData || _weaponInstance == null;
            bool skinChanged = _attachmentsBuiltForSkin != _currentSkin;

            if (hullChanged)
            {
                ClearSkinList(_hullSkinAttachments);
                if (_hullInstance != null) Destroy(_hullInstance);
                _hullBaseRenderers.Clear();
                _hasHullBounds = false;

                HullData = hull;
                if (hull != null && hull.prefab3D != null)
                {
                    _hullInstance = Instantiate(hull.prefab3D, transform);
                    _hullInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    DisableColliderInVisual(_hullInstance);

                    SocketTurret = FindChildRecursive(_hullInstance.transform, "Socket_Turret");
                    SocketAuxTurret = FindChildRecursive(_hullInstance.transform, "Socket_AuxTurret");
                    SocketMineDrop = FindChildRecursive(_hullInstance.transform, "Socket_MineDrop");

                    if (hull.locomotionType == HullLocomotionType.Walker)
                    {
                        WalkerAnimator = _hullInstance.GetComponent<WalkerLegAnimator3D>();
                        if (WalkerAnimator == null)
                        {
                            WalkerAnimator = _hullInstance.AddComponent<WalkerLegAnimator3D>();
                        }
                        WalkerAnimator.Initialize(_hullInstance.transform);
                    }
                    else
                    {
                        WalkerAnimator = null;
                    }

                    _hasHullBounds = ComputeLocalBounds(_hullInstance, out _hullLocalBounds);
                    CacheBaseRenderers(_hullInstance, _hullBaseRenderers);
                }
                else
                {
                    _hullInstance = null;
                    WalkerAnimator = null;
                    SocketTurret = null;
                    SocketAuxTurret = null;
                    SocketMineDrop = null;
                }
            }

            if (turretChanged)
            {
                ClearSkinList(_turretSkinAttachments);
                if (_turretInstance != null) Destroy(_turretInstance);
                _turretBaseRenderers.Clear();
                _hasTurretBounds = false;

                TurretData = turret;
                Transform turretParent = SocketTurret != null ? SocketTurret : transform;
                if (turret != null && turret.prefab3D != null)
                {
                    _turretInstance = Instantiate(turret.prefab3D, turretParent);
                    _turretInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    DisableColliderInVisual(_turretInstance);

                    SocketWeapon = FindChildByNameOrPrefix(_turretInstance.transform, "Socket_Weapon");
                    SocketSkinTurretTop = FindChildByNameOrPrefix(_turretInstance.transform, "Socket_Skin_TurretTop");
                    SocketSkinTurretRear = FindChildByNameOrPrefix(_turretInstance.transform, "Socket_Skin_TurretRear");

                    _hasTurretBounds = ComputeLocalBounds(_turretInstance, out _turretLocalBounds);
                    CacheBaseRenderers(_turretInstance, _turretBaseRenderers);

                    if (turret.tacticalBehavior != TacticalTurretBehavior.None)
                    {
                        TacticalTurretAnimator = _turretInstance.GetComponent<TacticalTurretAnimator3D>();
                        if (TacticalTurretAnimator == null)
                        {
                            TacticalTurretAnimator = _turretInstance.AddComponent<TacticalTurretAnimator3D>();
                        }
                        TacticalTurretAnimator.Initialize(_turretInstance.transform, turret.tacticalBehavior, _turretBaseRenderers);
                    }
                    else
                    {
                        TacticalTurretAnimator = null;
                    }
                }
                else
                {
                    _turretInstance = null;
                    SocketWeapon = null;
                    SocketSkinTurretTop = null;
                    SocketSkinTurretRear = null;
                    TacticalTurretAnimator = null;
                }
            }

            if (weaponChanged)
            {
                ClearSkinList(_weaponSkinAttachments);
                if (_weaponInstance != null) Destroy(_weaponInstance);
                _weaponBaseRenderers.Clear();
                _hasWeaponBounds = false;

                WeaponData = weapon;
                Transform weaponParent = SocketWeapon != null ? SocketWeapon : (_turretInstance != null ? _turretInstance.transform : transform);
                if (weapon != null && weapon.prefab3D != null)
                {
                    _weaponInstance = Instantiate(weapon.prefab3D, weaponParent);
                    _weaponInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    DisableColliderInVisual(_weaponInstance);

                    FirePoint = FindChildRecursive(_weaponInstance.transform, "FirePoint");
                    FirePointL = FindChildRecursive(_weaponInstance.transform, "FirePoint_L");
                    FirePointR = FindChildRecursive(_weaponInstance.transform, "FirePoint_R");
                    RecoilSlide = FindChildRecursive(_weaponInstance.transform, "Recoil_Slide");
                    RecoilSlideL = FindChildRecursive(_weaponInstance.transform, "Recoil_Slide_L");
                    RecoilSlideR = FindChildRecursive(_weaponInstance.transform, "Recoil_Slide_R");
                    RotaryBarrels = FindChildRecursive(_weaponInstance.transform, "Rotary_Barrels");

                    _muzzleFlashMain = CreateMuzzleFlashChild(FirePoint);
                    _muzzleFlashL = CreateMuzzleFlashChild(FirePointL);
                    _muzzleFlashR = CreateMuzzleFlashChild(FirePointR);

                    _hasWeaponBounds = ComputeLocalBounds(_weaponInstance, out _weaponLocalBounds);
                    CacheBaseRenderers(_weaponInstance, _weaponBaseRenderers);
                }
                else
                {
                    _weaponInstance = null;
                    FirePoint = null;
                    FirePointL = null;
                    FirePointR = null;
                    RecoilSlide = null;
                    RecoilSlideL = null;
                    RecoilSlideR = null;
                    RotaryBarrels = null;
                    _muzzleFlashMain = null;
                    _muzzleFlashL = null;
                    _muzzleFlashR = null;
                }
            }

            if (hullChanged || skinChanged) RebuildHullSkinAttachments();
            if (turretChanged || skinChanged) RebuildTurretSkinAttachments();
            if (weaponChanged || skinChanged) RebuildWeaponSkinAttachments();
            _attachmentsBuiltForSkin = _currentSkin;

            SyncAuxTurretVisual();
            RefreshAllBaseTints(false);
        }

        public void ApplySkin(TankSkinData skin)
        {
            ApplySkin(skin, null);
        }

        public void ApplySkin(TankSkinData skin, Color? customColorOverride)
        {
            EnsureMpb();
            bool skinChanged = _attachmentsBuiltForSkin != skin;
            _currentSkin = skin;
            _hasCustomColorOverride = customColorOverride.HasValue;
            if (customColorOverride.HasValue) _customColorOverride = customColorOverride.Value;

            if (skinChanged)
            {
                RebuildHullSkinAttachments();
                RebuildTurretSkinAttachments();
                RebuildWeaponSkinAttachments();
                _attachmentsBuiltForSkin = skin;
            }

            RefreshAllBaseTints(false);
        }

        public void SetRarityOverrides(Rarity? hullRarity, Rarity? turretRarity, Rarity? weaponRarity)
        {
            _hullRarityOverride = hullRarity;
            _turretRarityOverride = turretRarity;
            _weaponRarityOverride = weaponRarity;
            EnsureMpb();
            RefreshAllBaseTints(false);
        }

        private Rarity GetEffectiveHullRarity() => _hullRarityOverride ?? (HullData != null ? HullData.rarity : Rarity.Common);
        private Rarity GetEffectiveTurretRarity() => _turretRarityOverride ?? (TurretData != null ? TurretData.rarity : Rarity.Common);
        private Rarity GetEffectiveWeaponRarity() => _weaponRarityOverride ?? (WeaponData != null ? WeaponData.rarity : Rarity.Common);

        public void SetHitFlash(bool active)
        {
            EnsureMpb();
            Color col = active ? Color.white : _resolvedBaseTint;
            ApplyTintToRenderers(_hullBaseRenderers, col, GetEffectiveHullRarity(), active);
            ApplyTintToRenderers(_turretBaseRenderers, col, GetEffectiveTurretRarity(), active);
            SyncTacticalTurretSkinState(col, active);
            ApplyTintToRenderers(_weaponBaseRenderers, col, GetEffectiveWeaponRarity(), active);
            if (_auxTurretInstance != null)
            {
                ApplyTintToRenderers(_auxBaseRenderers, col, Rarity.Mythic, active);
            }
        }

        private void EnsureMpb()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
        }

        private void RefreshAllBaseTints(bool flash)
        {
            _resolvedBaseTint = _currentSkin != null
                ? _currentSkin.GetEffectiveBaseTint(_customColorOverride, _hasCustomColorOverride)
                : Color.white;

            Color col = flash ? Color.white : _resolvedBaseTint;
            ApplyTintToRenderers(_hullBaseRenderers, col, GetEffectiveHullRarity(), flash);
            ApplyTintToRenderers(_turretBaseRenderers, col, GetEffectiveTurretRarity(), flash);
            SyncTacticalTurretSkinState(col, flash);
            ApplyTintToRenderers(_weaponBaseRenderers, col, GetEffectiveWeaponRarity(), flash);
            if (_auxTurretInstance != null)
            {
                ApplyTintToRenderers(_auxBaseRenderers, col, Rarity.Mythic, flash);
            }
        }

        private void RebuildHullSkinAttachments()
        {
            ClearSkinList(_hullSkinAttachments);
            if (_currentSkin == null || _hullInstance == null || !_hasHullBounds) return;

            // Вариант А: для шагоходов и ховеров не спавним гусеничные корпусные накладки скинов,
            // чтобы избежать клиппинга с ногами и крыльями ховера (перекрас корпуса и ног сохраняется).
            if (HullData != null && HullData.locomotionType != HullLocomotionType.Tracked) return;

            Transform parent = _hullInstance.transform;
            Vector3 bMin = _hullLocalBounds.min;
            Vector3 bMax = _hullLocalBounds.max;
            float hullWidth = bMax.x - bMin.x;
            float hullLength = bMax.z - bMin.z;
            float hullHalfX = Mathf.Max(Mathf.Abs(bMin.x), Mathf.Abs(bMax.x));
            float hullMidZ = 0.5f * (bMin.z + bMax.z);

            // 1) HullSide (x2 симметрично на оба борта, скейл по длине Z корпуса)
            HullSideFitSettings side = _currentSkin.hullSide;
            if (side.prefab != null)
            {
                float baseLen = side.baseLength > 0.001f ? side.baseLength : 2.90f;
                float lenFactor = side.lengthFactor > 0.001f ? side.lengthFactor : 0.92f;
                float sideScaleZ = (hullLength * lenFactor) / baseLen;
                float sideX = hullHalfX - side.xInset;
                float sideZ = hullMidZ + side.zOffset;
                Vector3 sideScale = new Vector3(1f, 1f, sideScaleZ);

                // В системе координат Unity после импорта FBX (-x_b, z_b, -y_b) обвес борта направлен наружу к -X (левый борт).
                // Правый борт разворачивается на 180° вокруг Y.
                SpawnAttachment(
                    side.prefab,
                    "Skin_HullSide_L",
                    parent,
                    new Vector3(-sideX, side.yHeight, sideZ),
                    Quaternion.identity,
                    sideScale,
                    _hullSkinAttachments);

                SpawnAttachment(
                    side.prefab,
                    "Skin_HullSide_R",
                    parent,
                    new Vector3(sideX, side.yHeight, sideZ),
                    Quaternion.Euler(0f, 180f, 0f),
                    sideScale,
                    _hullSkinAttachments);
            }

            // 2) HullFront (нос +Z в Unity, соответствует min.y в Blender)
            HullFrontFitSettings front = _currentSkin.hullFront;
            if (front.prefab != null)
            {
                float baseW = front.baseWidth > 0.001f ? front.baseWidth : 1.45f;
                float wFactor = front.widthFactor > 0.001f ? front.widthFactor : 0.66f;
                float scaleX = (hullWidth * wFactor) / baseW;
                float frontZ = bMax.z - front.frontInset;

                SpawnAttachment(
                    front.prefab,
                    "Skin_HullFront",
                    parent,
                    new Vector3(0f, front.yHeight, frontZ),
                    Quaternion.identity,
                    new Vector3(scaleX, 1f, 1f),
                    _hullSkinAttachments);
            }

            // 3) HullRear (опциональная корма -Z в Unity, соответствует max.y в Blender)
            HullRearFitSettings rear = _currentSkin.hullRear;
            if (rear.prefab != null)
            {
                float baseW = rear.baseWidth > 0.001f ? rear.baseWidth : 1.68f;
                float wFactor = rear.widthFactor > 0.001f ? rear.widthFactor : 0.88f;
                float scaleX = (hullWidth * wFactor) / baseW;
                float rearZ = bMin.z + rear.rearInset;

                SpawnAttachment(
                    rear.prefab,
                    "Skin_HullRear",
                    parent,
                    new Vector3(0f, rear.yHeight, rearZ),
                    Quaternion.identity,
                    new Vector3(scaleX, 1f, 1f),
                    _hullSkinAttachments);
            }
        }

        private void RebuildTurretSkinAttachments()
        {
            ClearSkinList(_turretSkinAttachments);
            if (_currentSkin == null || _turretInstance == null || !_hasTurretBounds) return;
            if (TurretData != null && !TurretData.allowTurretSkin3DOverlays) return;

            Transform parent = _turretInstance.transform;
            Vector3 bMin = _turretLocalBounds.min;
            Vector3 bMax = _turretLocalBounds.max;
            float turretWidth = bMax.x - bMin.x;
            float turretHalfX = Mathf.Max(Mathf.Abs(bMin.x), Mathf.Abs(bMax.x));

            bool hasTopSocket = SocketSkinTurretTop != null;
            Vector3 topSocketLocal = hasTopSocket ? parent.InverseTransformPoint(SocketSkinTurretTop.position) : Vector3.zero;
            bool hasRearSocket = SocketSkinTurretRear != null;
            Vector3 rearSocketLocal = hasRearSocket ? parent.InverseTransformPoint(SocketSkinTurretRear.position) : Vector3.zero;

            // 4) TurretCrown (крыша башни — дочерний объект Turret, вращается вместе с ней)
            TurretCrownFitSettings crown = _currentSkin.turretCrown;
            if (crown.prefab != null)
            {
                Vector3 crownPos = hasTopSocket
                    ? new Vector3(topSocketLocal.x, topSocketLocal.y + crown.topOffsetY, topSocketLocal.z + crown.forwardOffsetZ)
                    : new Vector3(0f, bMax.y + crown.topOffsetY, crown.forwardOffsetZ);

                SpawnAttachment(
                    crown.prefab,
                    "Skin_TurretCrown",
                    parent,
                    crownPos,
                    Quaternion.identity,
                    Vector3.one,
                    _turretSkinAttachments);
            }

            // 5) TurretSideOrRear (2 режима: парные x2 или монолитная корма x1)
            TurretSideOrRearFitSettings rearOrSide = _currentSkin.turretSideOrRear;
            if (rearOrSide.prefab != null)
            {
                if (rearOrSide.mode == TurretRearAttachmentMode.TwinSide)
                {
                    float tx = Mathf.Max(turretHalfX * rearOrSide.xWidthFactor, rearOrSide.minAbsX);
                    float tz = (hasRearSocket ? rearSocketLocal.z : bMin.z) + rearOrSide.rearInsetZ;
                    float ty = hasRearSocket ? rearSocketLocal.y : (bMax.y + rearOrSide.topOffsetY);

                    // Конверсия Blender Euler((0, sgn*leanOut, -sgn*yaw), 'XYZ') -> Unity Quaternion:
                    // R_y(-blenderRz) * R_z(blenderRy) * R_x(blenderRx)
                    // При sgn = +1: Blender +X (Unity -X, левый борт); при sgn = -1: Blender -X (Unity +X, правый борт).
                    Quaternion rotL = Quaternion.AngleAxis(rearOrSide.yawOutDeg, Vector3.up) *
                                      Quaternion.AngleAxis(rearOrSide.leanOutDeg, Vector3.forward);
                    Quaternion rotR = Quaternion.AngleAxis(-rearOrSide.yawOutDeg, Vector3.up) *
                                      Quaternion.AngleAxis(-rearOrSide.leanOutDeg, Vector3.forward);

                    SpawnAttachment(
                        rearOrSide.prefab,
                        "Skin_TurretSide_L",
                        parent,
                        new Vector3(-tx, ty, tz),
                        rotL,
                        Vector3.one,
                        _turretSkinAttachments);

                    SpawnAttachment(
                        rearOrSide.prefab,
                        "Skin_TurretSide_R",
                        parent,
                        new Vector3(tx, ty, tz),
                        rotR,
                        Vector3.one,
                        _turretSkinAttachments);
                }
                else if (rearOrSide.mode == TurretRearAttachmentMode.SingleRear)
                {
                    float baseW = rearOrSide.baseWidth > 0.001f ? rearOrSide.baseWidth : 1.16f;
                    float wFactor = rearOrSide.widthFactor > 0.001f ? rearOrSide.widthFactor : 0.82f;
                    float minSX = rearOrSide.minScaleX > 0.001f ? rearOrSide.minScaleX : 0.75f;
                    float sx = Mathf.Max(minSX, (turretWidth * wFactor) / baseW);
                    float tz = (hasRearSocket ? rearSocketLocal.z : bMin.z) + rearOrSide.rearInsetZ;
                    float ty = hasRearSocket
                        ? Mathf.Max(rearSocketLocal.y, rearOrSide.minHeightY)
                        : Mathf.Max(bMax.y + rearOrSide.topOffsetY, rearOrSide.minHeightY);

                    SpawnAttachment(
                        rearOrSide.prefab,
                        "Skin_TurretRear",
                        parent,
                        new Vector3(0f, ty, tz),
                        Quaternion.identity,
                        new Vector3(sx, 1f, 1f),
                        _turretSkinAttachments);
                }
            }
        }

        private void RebuildWeaponSkinAttachments()
        {
            ClearSkinList(_weaponSkinAttachments);
            if (_currentSkin == null || _weaponInstance == null || !_hasWeaponBounds) return;
            if (WeaponData != null && !WeaponData.allowBarrelSkin3DOverlays) return;

            // 6) BarrelShroud (дочерний объект Weapon — вращается и двигается вместе с узлом ствола)
            BarrelShroudFitSettings shroud = _currentSkin.barrelShroud;
            if (shroud.prefab == null) return;

            float baseW = shroud.innerBaseWidth > 0.001f ? shroud.innerBaseWidth : 0.50f;
            float baseH = shroud.innerBaseHeight > 0.001f ? shroud.innerBaseHeight : 0.16f;
            float minSY = shroud.minScaleY > 0.001f ? shroud.minScaleY : 1.0f;

            float barrelW = Mathf.Max(Mathf.Abs(_weaponLocalBounds.min.x), Mathf.Abs(_weaponLocalBounds.max.x)) * 2f;
            float barrelMaxY = _weaponLocalBounds.max.y;

            float overlayMult = WeaponData != null && WeaponData.barrelSkinOverlayScale > 0.05f ? WeaponData.barrelSkinOverlayScale : 1f;
            float scaleX = Mathf.Clamp((barrelW + shroud.widthPadding) / baseW, 0.7f, 2.2f) * overlayMult;
            float scaleY = Mathf.Clamp(Mathf.Max(minSY, (barrelMaxY + shroud.heightPadding) / baseH), 0.7f, 2.0f) * overlayMult;

            SpawnAttachment(
                shroud.prefab,
                "Skin_BarrelShroud",
                _weaponInstance.transform,
                new Vector3(0f, 0f, shroud.forwardOffsetZ),
                Quaternion.identity,
                new Vector3(scaleX, scaleY, overlayMult),
                _weaponSkinAttachments);
        }

        private GameObject SpawnAttachment(
            GameObject prefab,
            string wrapperName,
            Transform parent,
            Vector3 localPosition,
            Quaternion localRotation,
            Vector3 localScale,
            List<GameObject> trackingList)
        {
            // Оборачиваем FBX в чистый pivot-объект, чтобы сохранить исходный localRotation импорта (например, 270° по X)
            // и гарантировать единое преобразование осей для любых FBX (с Bake Axis Conversion и без него).
            GameObject wrapper = new GameObject(wrapperName);
            Transform wt = wrapper.transform;
            wt.SetParent(parent, false);
            wt.localPosition = localPosition;
            wt.localRotation = localRotation;
            wt.localScale = localScale;

            GameObject model = Instantiate(prefab, wt, false);
            model.name = prefab.name;
            DisableColliderInVisual(model);

            trackingList.Add(wrapper);
            return wrapper;
        }

        private static void ClearSkinList(List<GameObject> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) Destroy(list[i]);
            }
            list.Clear();
        }

        private bool ComputeLocalBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            if (root == null) return false;

            _meshFilterScratch.Clear();
            root.GetComponentsInChildren(true, _meshFilterScratch);

            Matrix4x4 rootWorldToLocal = root.transform.worldToLocalMatrix;
            bool initialized = false;

            for (int i = 0; i < _meshFilterScratch.Count; i++)
            {
                MeshFilter mf = _meshFilterScratch[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Transform mt = mf.transform;
                if (mt == _muzzleFlashMain || mt == _muzzleFlashL || mt == _muzzleFlashR) continue;

                Bounds meshBounds = mf.sharedMesh.bounds;
                Vector3 c = meshBounds.center;
                Vector3 e = meshBounds.extents;
                Matrix4x4 mat = rootWorldToLocal * mt.localToWorldMatrix;

                for (int xi = -1; xi <= 1; xi += 2)
                {
                    for (int yi = -1; yi <= 1; yi += 2)
                    {
                        for (int zi = -1; zi <= 1; zi += 2)
                        {
                            Vector3 corner = new Vector3(c.x + e.x * xi, c.y + e.y * yi, c.z + e.z * zi);
                            Vector3 pt = mat.MultiplyPoint3x4(corner);
                            if (!initialized)
                            {
                                bounds = new Bounds(pt, Vector3.zero);
                                initialized = true;
                            }
                            else
                            {
                                bounds.Encapsulate(pt);
                            }
                        }
                    }
                }
            }

            _meshFilterScratch.Clear();
            return initialized;
        }

        private void CacheBaseRenderers(GameObject root, List<Renderer> output)
        {
            output.Clear();
            if (root == null) return;

            Material baseSkinMat = GetBaseSkinSharedMaterial();
            _rendererScratch.Clear();
            root.GetComponentsInChildren(true, _rendererScratch);

            for (int i = 0; i < _rendererScratch.Count; i++)
            {
                Renderer r = _rendererScratch[i];
                if (r == null) continue;
                Transform rt = r.transform;
                if (rt == _muzzleFlashMain || rt == _muzzleFlashL || rt == _muzzleFlashR) continue;
                if (baseSkinMat != null && r.sharedMaterial != baseSkinMat)
                {
                    r.sharedMaterial = baseSkinMat;
                }
                output.Add(r);
            }

            _rendererScratch.Clear();
        }

        private static Material GetBaseSkinSharedMaterial()
        {
            if (_cachedBaseSkinMaterial == null)
            {
                _cachedBaseSkinMaterial = Resources.Load<Material>("Materials/Mat_TankBaseSkin");
            }
            return _cachedBaseSkinMaterial;
        }

        private void SyncAuxTurretVisual()
        {
            bool needAux = HullData != null && HullData.mythicAbility == MythicAbilityId.HullScoutAuxTurret && SocketAuxTurret != null;
            if (needAux && _auxTurretInstance == null && TurretData != null && TurretData.prefab3D != null)
            {
                _auxTurretInstance = Instantiate(TurretData.prefab3D, SocketAuxTurret);
                _auxTurretInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                _auxTurretInstance.transform.localScale = Vector3.one * 0.45f;
                DisableColliderInVisual(_auxTurretInstance);
                CacheBaseRenderers(_auxTurretInstance, _auxBaseRenderers);
                ApplyTintToRenderers(_auxBaseRenderers, _resolvedBaseTint, Rarity.Mythic, false);
            }
            else if (!needAux && _auxTurretInstance != null)
            {
                Destroy(_auxTurretInstance);
                _auxTurretInstance = null;
                _auxBaseRenderers.Clear();
            }
        }

        private Transform CreateMuzzleFlashChild(Transform firePoint)
        {
            if (firePoint == null || _muzzleFlashPrefab == null) return null;
            GameObject flash = Instantiate(_muzzleFlashPrefab, firePoint);
            flash.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            flash.transform.localScale = Vector3.one;
            flash.SetActive(false);
            return flash.transform;
        }

        private void SyncTacticalTurretSkinState(Color baseTint, bool flash)
        {
            if (TacticalTurretAnimator == null) return;
            Rarity rarity = GetEffectiveTurretRarity();
            Color emission = flash ? Color.white * 2.2f : RarityStyles.GetEmissionHdrColor(rarity);
            float skinBlend = ComputeSkinBlend(baseTint, flash);
            TacticalTurretAnimator.SyncSkinState(baseTint, emission, skinBlend, flash);
        }

        private float ComputeSkinBlend(Color baseTint, bool flash)
        {
            if (flash || _currentSkin == null) return 0f;
            bool isDefaultWhite = _currentSkin.unlockType == SkinUnlockType.DefaultFree &&
                                  !_currentSkin.isCustomColor &&
                                  !_currentSkin.Has3DAttachments &&
                                  Mathf.Abs(baseTint.r - 1f) < 0.01f &&
                                  Mathf.Abs(baseTint.g - 1f) < 0.01f &&
                                  Mathf.Abs(baseTint.b - 1f) < 0.01f;
            return isDefaultWhite ? 0f : 1f;
        }

        private void ApplyTintToRenderers(List<Renderer> renderers, Color baseTint, Rarity rarity, bool flash)
        {
            Color emission = flash ? Color.white * 2.2f : RarityStyles.GetEmissionHdrColor(rarity);
            float skinBlend = ComputeSkinBlend(baseTint, flash);

            float hitFlash = flash ? 1f : 0f;
            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, baseTint);
                _mpb.SetColor(EmissionColorId, emission);
                _mpb.SetFloat(SkinBlendId, skinBlend);
                _mpb.SetFloat(HitFlashId, hitFlash);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void DisableColliderInVisual(GameObject root)
        {
            if (root == null) return;
            _colliderScratch.Clear();
            root.GetComponentsInChildren(true, _colliderScratch);
            for (int i = 0; i < _colliderScratch.Count; i++)
            {
                Collider col = _colliderScratch[i];
                if (col == null) continue;
                col.enabled = false;
                if (col is MeshCollider)
                {
                    Destroy(col);
                }
            }
            _colliderScratch.Clear();
        }

        private static Transform FindChildByNameOrPrefix(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                string n = c.name;
                if (n == targetName || (n.StartsWith(targetName, System.StringComparison.Ordinal) && n.Length > targetName.Length && n[targetName.Length] == '.'))
                    return c;
                Transform nested = FindChildByNameOrPrefix(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform nested = FindChildRecursive(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
