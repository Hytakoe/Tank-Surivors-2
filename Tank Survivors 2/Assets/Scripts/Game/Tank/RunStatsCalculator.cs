using System;
using System.Collections.Generic;
using Game.Data;
using Game.Meta;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Безмусорный калькулятор итоговых характеристик танка на забег:
    /// объединяет Базу, Мета-апгрейды Ангара, 3 Модуля, Карты уровня и Мифические пассивки.
    /// </summary>
    public sealed class RunStatsCalculator
    {
        private static readonly int StatCount = Enum.GetValues(typeof(StatType)).Length;

        private readonly float[] _flat = new float[StatCount];
        private readonly float[] _percent = new float[StatCount];
        private readonly float[] _final = new float[StatCount];

        public float Get(StatType type) => _final[(int)type];
        public int GetInt(StatType type) => Mathf.RoundToInt(_final[(int)type]);

        public void Rebuild(
            TankHullData hull,
            TankTurretData turret,
            TankWeaponData weapon,
            IReadOnlyList<UpgradeCardData> runCards,
            IReadOnlyList<int> cardStacks,
            IReadOnlyList<MetaUpgradeData> metaUpgrades,
            IReadOnlyList<int> metaLevels,
            bool hasDoubleScrapIap,
            bool isLightMovingMythicActive,
            bool isBarrelMythicBuffActive,
            MythicAbilityId activeWeaponMythic,
            ChallengePassiveBonuses challengeBonuses = default,
            float challengeMaxHpMult = 1f,
            float challengeDamageMult = 1f,
            bool challengeDisableHealing = false,
            float striderFireRateCharge01 = 0f,
            bool isColossusSiegeActive = false,
            float pulseDefuseFireRateBonus = 0f,
            float mechanicFireRateBonus = 0f,
            float killStreakFireRateBonus = 0f,
            BuildSynergyBonuses synergyBonuses = default,
            float threatScrapMult = 1f)
        {
            Array.Clear(_flat, 0, StatCount);
            Array.Clear(_percent, 0, StatCount);

            // 1. Базовые значения (адаптированы под масштаб 3D-арены 1 unit = 1 m)
            _flat[(int)StatType.MaxHp] = hull != null ? hull.baseMaxHp : 110f;
            _flat[(int)StatType.MoveSpeed] = hull != null ? hull.baseMoveSpeed : 5.4f;
            _flat[(int)StatType.Armor] = 0f;
            _flat[(int)StatType.Regen] = 0.25f;
            _flat[(int)StatType.Damage] = 16f;
            _flat[(int)StatType.FireRate] = 1.6f;
            _flat[(int)StatType.ProjectileSpeed] = 19f;
            _flat[(int)StatType.Projectiles] = 1f;
            _flat[(int)StatType.Pierce] = 0f;
            _flat[(int)StatType.CritChance] = 0.06f;
            _flat[(int)StatType.CritDamage] = 0.55f;
            _flat[(int)StatType.XpGain] = 1f;
            _flat[(int)StatType.MagnetRadius] = 4.2f;
            _flat[(int)StatType.TurnSpeed] = turret != null ? turret.baseTurnSpeed : 240f;
            _flat[(int)StatType.BlastRadius] = 0f;
            _flat[(int)StatType.ScrapGain] = 1f;

            // 2. Мета-улучшения Ангара
            if (metaUpgrades != null && metaLevels != null)
            {
                int n = Mathf.Min(metaUpgrades.Count, metaLevels.Count);
                for (int i = 0; i < n; i++)
                {
                    MetaUpgradeData m = metaUpgrades[i];
                    int lvl = metaLevels[i];
                    if (m == null || lvl <= 0) continue;
                    ApplyScaledMod(m.perLevelBonus, lvl);
                }
            }

            // 3. Модули танка
            ApplyPartMods(hull);
            ApplyPartMods(turret);
            ApplyPartMods(weapon);

            // 4. Карточки повышения уровня в забеге
            if (runCards != null && cardStacks != null)
            {
                int n = Mathf.Min(runCards.Count, cardStacks.Count);
                for (int i = 0; i < n; i++)
                {
                    UpgradeCardData card = runCards[i];
                    int stacks = cardStacks[i];
                    if (card == null || stacks <= 0 || card.mods == null) continue;
                    for (int k = 0; k < card.mods.Count; k++)
                    {
                        ApplyScaledMod(card.mods[k], stacks);
                    }
                }
            }

            // 5. Итог: (Base + Flat) * (1 + Pct)
            for (int i = 0; i < StatCount; i++)
            {
                StatType t = (StatType)i;
                if (t == StatType.Armor || t == StatType.CritChance || t == StatType.CritDamage || t == StatType.XpGain || t == StatType.ScrapGain)
                {
                    _final[i] = _flat[i] + _percent[i];
                }
                else
                {
                    _final[i] = _flat[i] * Mathf.Max(0.15f, 1f + _percent[i]);
                }
            }

            // 6. Мифические модификаторы корпусов и башен
            if (hull != null && hull.mythicAbility == MythicAbilityId.HullStandardOverload)
            {
                for (int i = 0; i < StatCount; i++) _final[i] *= 1.5f;
            }

            if (isLightMovingMythicActive)
            {
                _final[(int)StatType.MoveSpeed] *= 1.25f;
                _final[(int)StatType.FireRate] *= 1.45f;
            }

            // Шагоход Strider («Кинетический шаг»): плавный рост скорострельности до +20% в движении
            if (striderFireRateCharge01 > 0.001f)
            {
                _final[(int)StatType.FireRate] *= 1f + 0.20f * Mathf.Clamp01(striderFireRateCharge01);
            }

            // Шагоход Colossus («Осадная опора»): +25% урона оружия при фиксации опор
            if (isColossusSiegeActive)
            {
                _final[(int)StatType.Damage] *= 1.25f;
            }

            // Башня PulseCore Mythic («Защитный сброс»): временный бонус скорострельности
            if (pulseDefuseFireRateBonus > 0.001f)
            {
                _final[(int)StatType.FireRate] *= 1f + pulseDefuseFireRateBonus;
            }

            // Механическая карточка «Боевой разгон» (KillAdrenaline): стаки скорострельности за убийства
            if (mechanicFireRateBonus > 0.001f)
            {
                _final[(int)StatType.FireRate] *= 1f + mechanicFireRateBonus;
            }

            // Бонус скорострельности от текущей серии убийств (Kill Streak: +5% / +10% / +15% / +20%)
            if (killStreakFireRateBonus > 0.001f)
            {
                _final[(int)StatType.FireRate] *= 1f + killStreakFireRateBonus;
            }

            if (turret != null)
            {
                switch (turret.mythicAbility)
                {
                    case MythicAbilityId.TurretFastGyro:
                        _final[(int)StatType.TurnSpeed] *= 11f;
                        break;
                    case MythicAbilityId.TurretSniperAlwaysCrit:
                        _final[(int)StatType.CritChance] = 1f;
                        _final[(int)StatType.CritDamage] += 2f;
                        break;
                    case MythicAbilityId.TurretCommandXpBoost:
                        _final[(int)StatType.XpGain] *= 2.5f;
                        break;
                    case MythicAbilityId.TurretStormRapid:
                        _final[(int)StatType.FireRate] *= 2.5f;
                        break;
                }
            }

            // 7. Временный активный бафф мифического орудия
            if (isBarrelMythicBuffActive)
            {
                switch (activeWeaponMythic)
                {
                    case MythicAbilityId.WeaponStandardGiant:
                        _final[(int)StatType.Damage] *= 2f;
                        break;
                    case MythicAbilityId.WeaponApHyperPierce:
                        _final[(int)StatType.ProjectileSpeed] *= 4f;
                        _final[(int)StatType.Pierce] += 5f;
                        break;
                    case MythicAbilityId.WeaponDuplexDoubleSalvo:
                        _final[(int)StatType.Projectiles] *= 2f;
                        break;
                    case MythicAbilityId.WeaponMgOverdrive:
                        _final[(int)StatType.FireRate] *= 4f;
                        break;
                }
            }

            if (hasDoubleScrapIap)
            {
                _final[(int)StatType.ScrapGain] *= 2f;
            }
            if (threatScrapMult > 0f && !Mathf.Approximately(threatScrapMult, 1f))
            {
                _final[(int)StatType.ScrapGain] *= threatScrapMult;
            }

            // 7.5 Постоянные пассивные бонусы от пройденных испытаний
            if (challengeBonuses.DamagePct > 0f)
                _final[(int)StatType.Damage] *= 1f + challengeBonuses.DamagePct;
            if (challengeBonuses.MaxHpPct > 0f)
                _final[(int)StatType.MaxHp] *= 1f + challengeBonuses.MaxHpPct;
            if (challengeBonuses.MoveSpeedPct > 0f)
                _final[(int)StatType.MoveSpeed] *= 1f + challengeBonuses.MoveSpeedPct;
            if (challengeBonuses.ScrapGainPct > 0f)
                _final[(int)StatType.ScrapGain] *= 1f + challengeBonuses.ScrapGainPct;
            if (challengeBonuses.MagnetRadiusPct > 0f)
                _final[(int)StatType.MagnetRadius] *= 1f + challengeBonuses.MagnetRadiusPct;

            // 7.6 Модификаторы активного испытания
            if (!Mathf.Approximately(challengeMaxHpMult, 1f))
                _final[(int)StatType.MaxHp] *= Mathf.Max(0.1f, challengeMaxHpMult);
            if (!Mathf.Approximately(challengeDamageMult, 1f))
                _final[(int)StatType.Damage] *= Mathf.Max(0.1f, challengeDamageMult);
            if (challengeDisableHealing)
                _final[(int)StatType.Regen] = 0f;

            // 7.7 Бонусы активных синергий сборки (пересчитываются только при смене деталей/дрона)
            if (synergyBonuses.DamagePct > 0f)
                _final[(int)StatType.Damage] *= 1f + synergyBonuses.DamagePct;
            if (synergyBonuses.MoveSpeedPct > 0f)
                _final[(int)StatType.MoveSpeed] *= 1f + synergyBonuses.MoveSpeedPct;
            if (synergyBonuses.FireRatePct > 0f)
                _final[(int)StatType.FireRate] *= 1f + synergyBonuses.FireRatePct;
            if (synergyBonuses.CritChanceFlat > 0f)
                _final[(int)StatType.CritChance] += synergyBonuses.CritChanceFlat;
            if (synergyBonuses.CritDamageFlat > 0f)
                _final[(int)StatType.CritDamage] += synergyBonuses.CritDamageFlat;
            if (synergyBonuses.ArmorFlat > 0f)
                _final[(int)StatType.Armor] += synergyBonuses.ArmorFlat;
            if (synergyBonuses.RegenFlat > 0f && !challengeDisableHealing)
                _final[(int)StatType.Regen] += synergyBonuses.RegenFlat;
            if (synergyBonuses.BlastRadiusPct > 0f && _final[(int)StatType.BlastRadius] > 0f)
                _final[(int)StatType.BlastRadius] *= 1f + synergyBonuses.BlastRadiusPct;

            // 8. Пределы безопасности
            _final[(int)StatType.MaxHp] = Mathf.Max(20f, _final[(int)StatType.MaxHp]);
            _final[(int)StatType.MoveSpeed] = Mathf.Clamp(_final[(int)StatType.MoveSpeed], 1.5f, 18f);
            _final[(int)StatType.Armor] = Mathf.Clamp(_final[(int)StatType.Armor], 0f, 0.8f);
            _final[(int)StatType.FireRate] = Mathf.Max(0.25f, _final[(int)StatType.FireRate]);
            _final[(int)StatType.ProjectileSpeed] = Mathf.Max(4f, _final[(int)StatType.ProjectileSpeed]);
            _final[(int)StatType.Projectiles] = Mathf.Max(1f, _final[(int)StatType.Projectiles]);
            _final[(int)StatType.Pierce] = Mathf.Max(0f, _final[(int)StatType.Pierce]);
            _final[(int)StatType.CritChance] = Mathf.Clamp01(_final[(int)StatType.CritChance]);
            _final[(int)StatType.CritDamage] = Mathf.Max(0f, _final[(int)StatType.CritDamage]);
            _final[(int)StatType.XpGain] = Mathf.Max(0.1f, _final[(int)StatType.XpGain]);
            _final[(int)StatType.MagnetRadius] = Mathf.Max(1.5f, _final[(int)StatType.MagnetRadius]);
            _final[(int)StatType.TurnSpeed] = Mathf.Max(30f, _final[(int)StatType.TurnSpeed]);
            _final[(int)StatType.BlastRadius] = Mathf.Clamp(_final[(int)StatType.BlastRadius], 0f, 1.8f);
            _final[(int)StatType.ScrapGain] = Mathf.Max(0.5f, _final[(int)StatType.ScrapGain]);
        }

        private void ApplyPartMods(TankPartData part)
        {
            if (part == null || part.mods == null) return;
            for (int i = 0; i < part.mods.Count; i++)
            {
                ApplyScaledMod(part.mods[i], 1);
            }
        }

        private void ApplyScaledMod(StatModifier m, int mult)
        {
            int idx = (int)m.type;
            if (idx < 0 || idx >= StatCount) return;
            float v = m.value * mult;
            if (m.isPercent) _percent[idx] += v;
            else _flat[idx] += v;
        }
    }
}
