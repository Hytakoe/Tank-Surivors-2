using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Parts/Weapon", fileName = "WeaponData")]
    public sealed class TankWeaponData : TankPartData
    {
        [Header("3D Weapon Firing")]
        public WeaponFireMode fireMode = WeaponFireMode.SingleProjectile;
        public float spreadAngleDeg = 14f;
        public float recoilDistance = 0.16f;
        public float rotarySpinSpeed = 720f;
        public float activeCooldown = 10f;
        public float activeDuration = 10f;

        public override PartSlotType SlotType => PartSlotType.Weapon;
    }
}
