using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Tank
{
    public struct BuildSynergyBonuses
    {
        public float DamagePct;
        public float HullAbilityCooldownReductionPct;
        public float MoveSpeedPct;
        public float BlastRadiusPct;
        public float BossDamagePct;
        public float FireRatePct;
        public float CritChanceFlat;
        public float CritDamageFlat;
        public float ArmorFlat;
        public float SlowedEnemyDamagePct;
        public float RegenFlat;

        public void Reset()
        {
            this = default;
        }
    }

    public struct BuildSynergyState
    {
        public BuildSynergyId Id;
        public bool HasSlotA;
        public bool HasSlotB;
        public bool HasDrone;
        public int MatchCount;
        public int Tier; // 0 = inactive, 1 = 2/3, 2 = 3/3
    }

    /// <summary>
    /// Чистый Zero-Allocation оценщик 5 системных синергий сборки (пороги 2/3 и 3/3).
    /// Пересчитывается только при старте забега, замене детали из ящика и смене дрона (НЕ каждый кадр).
    /// </summary>
    public sealed class BuildSynergyEvaluator
    {
        public const int SynergyCount = (int)BuildSynergyId.Count;

        private readonly BuildSynergyState[] _states = new BuildSynergyState[SynergyCount];
        private readonly int[] _prevTiers = new int[SynergyCount];
        private BuildSynergyBonuses _bonuses;
        private int _activeCount;

        public BuildSynergyBonuses Bonuses => _bonuses;
        public int ActiveCount => _activeCount;

        public BuildSynergyEvaluator()
        {
            Reset();
        }

        public void Reset()
        {
            _bonuses.Reset();
            _activeCount = 0;
            for (int i = 0; i < SynergyCount; i++)
            {
                _states[i] = new BuildSynergyState { Id = (BuildSynergyId)i };
                _prevTiers[i] = 0;
            }
        }

        public BuildSynergyState GetState(BuildSynergyId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= SynergyCount) return default;
            return _states[idx];
        }

        public BuildSynergyState GetStateByIndex(int index)
        {
            if (index < 0 || index >= SynergyCount) return default;
            return _states[index];
        }

        /// <summary>
        /// Пересчитывает все 5 синергий. Если notifyChanges == true, публикует SynergyTierUpEvent
        /// для каждой вновь активированной или улучшенной до 3/3 синергии.
        /// </summary>
        public void Evaluate(
            TankHullData hull,
            TankTurretData turret,
            TankWeaponData weapon,
            DroneData drone,
            bool notifyChanges = false)
        {
            _bonuses.Reset();
            _activeCount = 0;

            for (int i = 0; i < SynergyCount; i++)
            {
                BuildSynergyId id = (BuildSynergyId)i;
                BuildSynergyState state = EvaluateSingle(id, hull, turret, weapon, drone);
                _states[i] = state;

                if (state.Tier > 0)
                {
                    _activeCount++;
                    AccumulateBonuses(id, state.Tier, ref _bonuses);
                }

                int prevTier = _prevTiers[i];
                _prevTiers[i] = state.Tier;

                if (notifyChanges && state.Tier > prevTier)
                {
                    EventBus.Publish(new SynergyTierUpEvent
                    {
                        SynergyId = (int)id,
                        Tier = state.Tier,
                        MatchCount = state.MatchCount
                    });
                }
            }

            if (notifyChanges)
            {
                EventBus.Publish(new SynergiesChangedEvent { ActiveCount = _activeCount });
            }
        }

        /// <summary>
        /// Проверяет, активирует или усилит ли установка предлагаемой детали хотя бы одну синергию.
        /// Возвращает true и лучший прирост (приоритет у апгрейда до 3/3).
        /// </summary>
        public static bool PreviewPartUpgrade(
            TankHullData curHull,
            TankTurretData curTurret,
            TankWeaponData curWeapon,
            DroneData drone,
            TankPartData candidate,
            out BuildSynergyId bestId,
            out int newTier)
        {
            bestId = BuildSynergyId.EnergyCircuit;
            newTier = 0;
            if (candidate == null) return false;

            TankHullData nextHull = candidate as TankHullData ?? curHull;
            TankTurretData nextTurret = candidate as TankTurretData ?? curTurret;
            TankWeaponData nextWeapon = candidate as TankWeaponData ?? curWeapon;

            bool found = false;
            int bestScore = 0;
            for (int i = 0; i < SynergyCount; i++)
            {
                BuildSynergyId id = (BuildSynergyId)i;
                int beforeTier = EvaluateSingle(id, curHull, curTurret, curWeapon, drone).Tier;
                int afterTier = EvaluateSingle(id, nextHull, nextTurret, nextWeapon, drone).Tier;
                if (afterTier > beforeTier)
                {
                    int score = afterTier * 10 + (afterTier - beforeTier);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestId = id;
                        newTier = afterTier;
                        found = true;
                    }
                }
            }
            return found;
        }

        public static BuildSynergyState EvaluateSingle(
            BuildSynergyId id,
            TankHullData hull,
            TankTurretData turret,
            TankWeaponData weapon,
            DroneData drone)
        {
            bool a = false;
            bool b = false;
            bool d = false;

            switch (id)
            {
                case BuildSynergyId.EnergyCircuit:
                    // Ховер + Лазер + Дрон Нова
                    a = IsHoverHull(hull);
                    b = IsLaserWeapon(weapon);
                    d = drone != null && drone.droneType == DroneType.Shield;
                    break;

                case BuildSynergyId.SiegeBarrage:
                    // Шагоход + Ракеты + Дрон Кира
                    a = IsWalkerHull(hull);
                    b = IsRocketWeapon(weapon);
                    d = drone != null && drone.droneType == DroneType.Flamer;
                    break;

                case BuildSynergyId.StormPulse:
                    // Ховер + Плазма + Дрон Вольта
                    a = IsHoverHull(hull);
                    b = IsPlasmaWeapon(weapon);
                    d = drone != null && drone.droneType == DroneType.Storm;
                    break;

                case BuildSynergyId.CryoBastion:
                    // Гусеничный корпус + Лазер + Дрон Айрис
                    a = IsTrackedHull(hull);
                    b = IsLaserWeapon(weapon);
                    d = drone != null && drone.droneType == DroneType.Cryo;
                    break;

                case BuildSynergyId.Fireline:
                    // Тактическая башня + Кинетика + Дрон Мира
                    a = IsTacticalTurret(turret);
                    b = IsKineticWeapon(weapon);
                    d = drone != null && drone.droneType == DroneType.Healer;
                    break;
            }

            int count = (a ? 1 : 0) + (b ? 1 : 0) + (d ? 1 : 0);
            int tier = count >= 3 ? 2 : (count == 2 ? 1 : 0);
            return new BuildSynergyState
            {
                Id = id,
                HasSlotA = a,
                HasSlotB = b,
                HasDrone = d,
                MatchCount = count,
                Tier = tier
            };
        }

        private static void AccumulateBonuses(BuildSynergyId id, int tier, ref BuildSynergyBonuses acc)
        {
            bool max = tier >= 2;
            switch (id)
            {
                case BuildSynergyId.EnergyCircuit:
                    acc.DamagePct += max ? 0.30f : 0.15f;
                    acc.HullAbilityCooldownReductionPct += max ? 0.25f : 0.15f;
                    if (max) acc.MoveSpeedPct += 0.10f;
                    break;

                case BuildSynergyId.SiegeBarrage:
                    acc.BlastRadiusPct += max ? 0.30f : 0.15f;
                    acc.BossDamagePct += max ? 0.30f : 0.15f;
                    if (max) acc.FireRatePct += 0.12f;
                    break;

                case BuildSynergyId.StormPulse:
                    acc.CritChanceFlat += max ? 0.18f : 0.10f;
                    acc.CritDamageFlat += max ? 0.45f : 0.20f;
                    if (max) acc.FireRatePct += 0.10f;
                    break;

                case BuildSynergyId.CryoBastion:
                    acc.ArmorFlat += max ? 0.15f : 0.08f;
                    acc.SlowedEnemyDamagePct += max ? 0.30f : 0.15f;
                    if (max) acc.RegenFlat += 1.5f;
                    break;

                case BuildSynergyId.Fireline:
                    acc.FireRatePct += max ? 0.22f : 0.12f;
                    acc.RegenFlat += max ? 2.5f : 1.2f;
                    if (max) acc.DamagePct += 0.15f;
                    break;
            }
        }

        private static bool IsTrackedHull(TankHullData hull)
        {
            return hull != null && (hull.locomotionType == HullLocomotionType.Tracked || hull.branch == PartBranch.Tracked);
        }

        private static bool IsWalkerHull(TankHullData hull)
        {
            return hull != null && (hull.locomotionType == HullLocomotionType.Walker || hull.branch == PartBranch.Walker);
        }

        private static bool IsHoverHull(TankHullData hull)
        {
            return hull != null && (hull.locomotionType == HullLocomotionType.Hover || hull.branch == PartBranch.Hover);
        }

        private static bool IsTacticalTurret(TankTurretData turret)
        {
            return turret != null && (turret.branch == PartBranch.TacticalTurret || turret.tacticalBehavior != TacticalTurretBehavior.None);
        }

        private static bool IsKineticWeapon(TankWeaponData weapon)
        {
            if (weapon == null) return false;
            return weapon.branch == PartBranch.Kinetic || weapon.fireArchetype == WeaponFireArchetype.Kinetic;
        }

        private static bool IsPlasmaWeapon(TankWeaponData weapon)
        {
            if (weapon == null) return false;
            return weapon.branch == PartBranch.Plasma
                || weapon.fireArchetype == WeaponFireArchetype.PlasmaPulse
                || weapon.fireArchetype == WeaponFireArchetype.PlasmaMortar
                || weapon.fireArchetype == WeaponFireArchetype.PlasmaArc;
        }

        private static bool IsRocketWeapon(TankWeaponData weapon)
        {
            if (weapon == null) return false;
            return weapon.branch == PartBranch.Rocket
                || weapon.fireArchetype == WeaponFireArchetype.RocketSwarm
                || weapon.fireArchetype == WeaponFireArchetype.RocketHunter
                || weapon.fireArchetype == WeaponFireArchetype.RocketSalvo;
        }

        private static bool IsLaserWeapon(TankWeaponData weapon)
        {
            if (weapon == null) return false;
            return weapon.branch == PartBranch.Laser
                || weapon.fireArchetype == WeaponFireArchetype.LaserBeam
                || weapon.fireArchetype == WeaponFireArchetype.LaserBurst
                || weapon.fireArchetype == WeaponFireArchetype.LaserPrism;
        }

        public static Color GetAccentColor(BuildSynergyId id)
        {
            return id switch
            {
                BuildSynergyId.EnergyCircuit => new Color(0.18f, 0.88f, 1.00f, 1f),
                BuildSynergyId.SiegeBarrage => new Color(1.00f, 0.56f, 0.16f, 1f),
                BuildSynergyId.StormPulse => new Color(0.70f, 0.44f, 1.00f, 1f),
                BuildSynergyId.CryoBastion => new Color(0.40f, 0.84f, 1.00f, 1f),
                BuildSynergyId.Fireline => new Color(0.24f, 0.88f, 0.52f, 1f),
                _ => new Color(0.70f, 0.78f, 0.88f, 1f)
            };
        }

        public static string GetNameLocKey(BuildSynergyId id)
        {
            return id switch
            {
                BuildSynergyId.EnergyCircuit => "syn_energy_circuit_name",
                BuildSynergyId.SiegeBarrage => "syn_siege_barrage_name",
                BuildSynergyId.StormPulse => "syn_storm_pulse_name",
                BuildSynergyId.CryoBastion => "syn_cryo_bastion_name",
                BuildSynergyId.Fireline => "syn_fireline_name",
                _ => "syn_energy_circuit_name"
            };
        }

        public static string GetBonusLocKey(BuildSynergyId id, int tier)
        {
            string suffix = tier >= 2 ? "_t2" : "_t1";
            return id switch
            {
                BuildSynergyId.EnergyCircuit => "syn_energy_circuit" + suffix,
                BuildSynergyId.SiegeBarrage => "syn_siege_barrage" + suffix,
                BuildSynergyId.StormPulse => "syn_storm_pulse" + suffix,
                BuildSynergyId.CryoBastion => "syn_cryo_bastion" + suffix,
                BuildSynergyId.Fireline => "syn_fireline" + suffix,
                _ => "syn_energy_circuit_t1"
            };
        }

        public static void GetComponentLocKeys(BuildSynergyId id, out string keyA, out string keyB, out string keyDrone)
        {
            switch (id)
            {
                case BuildSynergyId.EnergyCircuit:
                    keyA = "syn_comp_hover";
                    keyB = "syn_comp_laser";
                    keyDrone = "syn_comp_drone_nova";
                    break;
                case BuildSynergyId.SiegeBarrage:
                    keyA = "syn_comp_walker";
                    keyB = "syn_comp_rocket";
                    keyDrone = "syn_comp_drone_kira";
                    break;
                case BuildSynergyId.StormPulse:
                    keyA = "syn_comp_hover";
                    keyB = "syn_comp_plasma";
                    keyDrone = "syn_comp_drone_volta";
                    break;
                case BuildSynergyId.CryoBastion:
                    keyA = "syn_comp_tracked";
                    keyB = "syn_comp_laser";
                    keyDrone = "syn_comp_drone_iris";
                    break;
                default:
                    keyA = "syn_comp_tactical_turret";
                    keyB = "syn_comp_kinetic";
                    keyDrone = "syn_comp_drone_mira";
                    break;
            }
        }
    }
}
