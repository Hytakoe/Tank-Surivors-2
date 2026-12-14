using Game.Cosmetics;
using Game.Data;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Собирает 3D-танк из 3 стандартизованных модулей (Hull -> Socket_Turret -> Turret -> Socket_Weapon -> Weapon)
    /// и применяет свечение редкости и окраску скина через MaterialPropertyBlock без дублирования материалов.
    /// </summary>
    public sealed class ModularTankAssembler : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock _mpb;

        private GameObject _hullInstance;
        private GameObject _turretInstance;
        private GameObject _weaponInstance;
        private GameObject _auxTurretInstance;
        private GameObject _muzzleFlashPrefab;
        private Transform _muzzleFlashMain;
        private Transform _muzzleFlashL;
        private Transform _muzzleFlashR;

        public TankHullData HullData { get; private set; }
        public TankTurretData TurretData { get; private set; }
        public TankWeaponData WeaponData { get; private set; }

        public Transform HullRoot => _hullInstance != null ? _hullInstance.transform : transform;
        public Transform SocketTurret { get; private set; }
        public Transform SocketWeapon { get; private set; }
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

        private TankSkinData _currentSkin;

        public void SetMuzzleFlashPrefab(GameObject prefab)
        {
            _muzzleFlashPrefab = prefab;
        }

        public void Assemble(TankHullData hull, TankTurretData turret, TankWeaponData weapon, TankSkinData skin = null)
        {
            _mpb ??= new MaterialPropertyBlock();
            if (skin != null) _currentSkin = skin;

            bool hullChanged = hull != HullData || _hullInstance == null;
            bool turretChanged = hullChanged || turret != TurretData || _turretInstance == null;
            bool weaponChanged = turretChanged || weapon != WeaponData || _weaponInstance == null;

            if (hullChanged)
            {
                if (_hullInstance != null) Destroy(_hullInstance);
                HullData = hull;
                if (hull != null && hull.prefab3D != null)
                {
                    _hullInstance = Instantiate(hull.prefab3D, transform);
                    _hullInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    DisableColliderInVisual(_hullInstance);

                    SocketTurret = FindChildRecursive(_hullInstance.transform, "Socket_Turret");
                    SocketAuxTurret = FindChildRecursive(_hullInstance.transform, "Socket_AuxTurret");
                    SocketMineDrop = FindChildRecursive(_hullInstance.transform, "Socket_MineDrop");
                }
                ApplyVisualBlock(_hullInstance, hull != null ? hull.rarity : Rarity.Common);
            }

            if (turretChanged)
            {
                if (_turretInstance != null) Destroy(_turretInstance);
                TurretData = turret;
                Transform turretParent = SocketTurret != null ? SocketTurret : transform;
                if (turret != null && turret.prefab3D != null)
                {
                    _turretInstance = Instantiate(turret.prefab3D, turretParent);
                    _turretInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    DisableColliderInVisual(_turretInstance);
                    SocketWeapon = FindChildRecursive(_turretInstance.transform, "Socket_Weapon");
                }
                ApplyVisualBlock(_turretInstance, turret != null ? turret.rarity : Rarity.Common);
            }

            if (weaponChanged)
            {
                if (_weaponInstance != null) Destroy(_weaponInstance);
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
                }
                ApplyVisualBlock(_weaponInstance, weapon != null ? weapon.rarity : Rarity.Common);
            }

            SyncAuxTurretVisual();
        }

        public void ApplySkin(TankSkinData skin)
        {
            _currentSkin = skin;
            _mpb ??= new MaterialPropertyBlock();
            if (_hullInstance != null && HullData != null) ApplyVisualBlock(_hullInstance, HullData.rarity);
            if (_turretInstance != null && TurretData != null) ApplyVisualBlock(_turretInstance, TurretData.rarity);
            if (_weaponInstance != null && WeaponData != null) ApplyVisualBlock(_weaponInstance, WeaponData.rarity);
        }

        public void SetHitFlash(bool active)
        {
            _mpb ??= new MaterialPropertyBlock();
            Color col = active ? Color.white : (_currentSkin != null ? _currentSkin.primaryArmorTint : Color.white);
            ApplyTintToHierarchy(_hullInstance, col, HullData != null ? HullData.rarity : Rarity.Common, active);
            ApplyTintToHierarchy(_turretInstance, col, TurretData != null ? TurretData.rarity : Rarity.Common, active);
            ApplyTintToHierarchy(_weaponInstance, col, WeaponData != null ? WeaponData.rarity : Rarity.Common, active);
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
                ApplyVisualBlock(_auxTurretInstance, Rarity.Mythic);
            }
            else if (!needAux && _auxTurretInstance != null)
            {
                Destroy(_auxTurretInstance);
                _auxTurretInstance = null;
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

        private void ApplyVisualBlock(GameObject root, Rarity rarity)
        {
            if (root == null) return;
            Color armorTint = _currentSkin != null ? _currentSkin.primaryArmorTint : Color.white;
            ApplyTintToHierarchy(root, armorTint, rarity, false);
        }

        private void ApplyTintToHierarchy(GameObject root, Color baseTint, Rarity rarity, bool flash)
        {
            if (root == null) return;
            Color emission = flash ? Color.white * 2.2f : RarityStyles.GetEmissionHdrColor(rarity);
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Transform rt = renderers[i].transform;
                if (rt == _muzzleFlashMain || rt == _muzzleFlashL || rt == _muzzleFlashR) continue;
                renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, baseTint);
                _mpb.SetColor(EmissionColorId, emission);
                renderers[i].SetPropertyBlock(_mpb);
            }
        }

        private static void DisableColliderInVisual(GameObject root)
        {
            if (root == null) return;
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                cols[i].enabled = false;
            }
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
