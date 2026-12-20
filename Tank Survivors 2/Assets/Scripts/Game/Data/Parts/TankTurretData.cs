using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Parts/Turret", fileName = "TurretData")]
    public sealed class TankTurretData : TankPartData
    {
        [Header("3D Turret Mechanics")]
        public float baseTurnSpeed = 240f;
        public TacticalTurretBehavior tacticalBehavior = TacticalTurretBehavior.None;
        public bool allowTurretSkin3DOverlays = true;

        [Header("TwinSync (Echo Synchronizer)")]
        public float echoDelaySeconds = 0.12f;
        public float echoDamageMultiplier = 0.50f;
        public int mythicOverloadEveryNthEcho = 3;

        [Header("PulseCore (Reactive Circuit)")]
        public float pulseChargePerShot = 5f;
        public float pulseChargePerHit = 20f;
        public float pulseRadius = 5.6f;
        public float pulseDamageMultiplier = 2.6f;
        public float pulseKnockbackDistance = 4.4f;
        public float mythicDefuseFireRateBonus = 0.30f;
        public float mythicDefuseBuffDuration = 2.0f;

        [Header("Orbital (Orbital Beacon)")]
        public float orbitalIntervalSeconds = 6.5f;
        public float orbitalTelegraphDuration = 0.80f;
        public float orbitalRadius = 3.8f;
        public float orbitalDamageMultiplier = 4.5f;
        public float mythicSecondStrikeDelay = 0.55f;
        public float mythicScorchDuration = 3.5f;
        public float mythicScorchTickInterval = 0.45f;
        public float mythicScorchDamageMultiplier = 0.65f;

        public override PartSlotType SlotType => PartSlotType.Turret;
    }
}
