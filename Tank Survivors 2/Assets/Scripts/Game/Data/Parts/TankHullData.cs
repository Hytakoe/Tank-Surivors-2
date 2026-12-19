using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Parts/Hull", fileName = "HullData")]
    public sealed class TankHullData : TankPartData
    {
        [Header("3D Hull Mechanics")]
        public HullLocomotionType locomotionType = HullLocomotionType.Tracked;
        public float colliderHalfExtent = 1.15f;
        public float turnSpeedDegPerSec = 420f;
        public float baseMoveSpeed = 5.4f;
        public float baseMaxHp = 110f;

        public override PartSlotType SlotType => PartSlotType.Hull;
    }
}
