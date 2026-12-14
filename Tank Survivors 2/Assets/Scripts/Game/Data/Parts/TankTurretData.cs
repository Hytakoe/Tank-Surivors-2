using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Parts/Turret", fileName = "TurretData")]
    public sealed class TankTurretData : TankPartData
    {
        [Header("3D Turret Mechanics")]
        public float baseTurnSpeed = 240f;

        public override PartSlotType SlotType => PartSlotType.Turret;
    }
}
