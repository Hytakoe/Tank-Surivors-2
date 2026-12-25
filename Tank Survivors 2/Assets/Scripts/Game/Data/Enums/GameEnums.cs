using UnityEngine;

namespace Game.Data
{
    public enum Rarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4,
        Mythic = 5
    }

    public enum PartSlotType
    {
        Hull = 0,
        Turret = 1,
        Weapon = 2
    }

    public enum PartBranch
    {
        Tracked = 0,
        Walker = 1,
        Hover = 2,
        StandardTurret = 3,
        TacticalTurret = 4,
        Kinetic = 5,
        Plasma = 6,
        Rocket = 7,
        Laser = 8
    }

    public enum HullLocomotionType
    {
        Tracked = 0,
        Walker = 1,
        Hover = 2
    }

    public enum StatType
    {
        MaxHp = 0,
        MoveSpeed = 1,
        Armor = 2,
        Regen = 3,
        Damage = 4,
        FireRate = 5,
        ProjectileSpeed = 6,
        Projectiles = 7,
        Pierce = 8,
        CritChance = 9,
        CritDamage = 10,
        XpGain = 11,
        MagnetRadius = 12,
        TurnSpeed = 13,
        BlastRadius = 14,
        ScrapGain = 15
    }

    public enum WeaponFireMode
    {
        SingleProjectile = 0,
        AlternatingDuplex = 1,
        RotaryGatling = 2,
        BuckshotSpread = 3,
        HitscanRailBeam = 4
    }

    public enum WeaponFireArchetype
    {
        Kinetic = 0,
        PlasmaPulse = 1,
        PlasmaMortar = 2,
        PlasmaArc = 3,
        RocketSwarm = 4,
        RocketHunter = 5,
        RocketSalvo = 6,
        LaserBeam = 7,
        LaserBurst = 8,
        LaserPrism = 9
    }

    public enum TacticalTurretBehavior
    {
        None = 0,
        TwinSync = 1,
        PulseCore = 2,
        Orbital = 3
    }

    public enum MythicAbilityId
    {
        None = 0,
        HullStandardOverload,
        HullLightMomentum,
        HullScoutAuxTurret,
        HullHeavyMineDropper,
        HullFortressThorns,
        TurretStandardBackfire,
        TurretFastGyro,
        TurretSniperAlwaysCrit,
        TurretCommandXpBoost,
        TurretStormRapid,
        WeaponStandardGiant,
        WeaponApHyperPierce,
        WeaponCannonOrbitalStrike,
        WeaponDuplexDoubleSalvo,
        WeaponMgOverdrive,
        WeaponRailLaserBeam,
        WeaponShotgunNova,
        HullWalkerStriderStride,
        HullWalkerArachnidSeismic,
        HullWalkerColossusSiege,
        HullHoverDartIonTrail,
        HullHoverMantaRepulsor,
        HullHoverAegisKineticShield,
        TurretTwinSyncOverload,
        TurretPulseCoreDefuse,
        TurretOrbitalDoubleStrike,
        WeaponPlasmaPulseOverload,
        WeaponPlasmaMortarMoltenZone,
        WeaponPlasmaArcArmorBreak,
        WeaponRocketSwarmCascade,
        WeaponRocketHunterCluster,
        WeaponRocketSalvoScorchedEarth,
        WeaponLaserBeamMeltThrough,
        WeaponLaserBurstMirrorRicochet,
        WeaponLaserPrismPhotonFlash
    }

    public enum SkinUnlockType
    {
        DefaultFree = 0,
        Currency = 1,
        LevelCompletion = 2,
        YanIAP = 3,
        SecretCode = 4,
        DailyReward = 5,

        // Алиасы совместимости для существующих ассетов/UI до Шага 7
        ScrapCurrency = Currency,
        YandexIAP = YanIAP
    }

    public enum TurretRearAttachmentMode
    {
        None = 0,
        TwinSide = 1,
        SingleRear = 2
    }

    public enum ShopProductCategory
    {
        ScrapPack = 0,
        SkinUnlock = 1,
        PermanentBooster = 2,
        StarterBundle = 3,
        ShardPack = 4
    }

    public enum BossAttackPattern
    {
        PlasmaVolleyFan = 0,
        TelegraphedBarrage = 1,
        RotatingBeamSweep = 2,
        FrostPulseRing = 3,
        SwarmMinionCall = 4
    }

    public enum DroneType
    {
        Healer = 0,
        Flamer = 1,
        Cryo = 2,
        Shield = 3,
        Storm = 4
    }

    public enum DroneUnlockType
    {
        Starter = 0,
        Shards = 1,
        DailyReward = 2
    }

    public enum RunMechanicId
    {
        None = 0,
        CorpseBlast = 1,
        Ricochet = 2,
        EmpNova = 3,
        OrbitalBlades = 4,
        CritSpark = 5,
        Execute = 6,
        CryoWake = 7,
        KillAdrenaline = 8,
        CritHeal = 9,
        XpSurge = 10
    }

    public enum DamageSourceCategory
    {
        MainWeapon = 0,
        TacticalTurret = 1,
        Drone = 2,
        MechanicalCards = 3,
        AbilitiesAndMythic = 4,
        Count = 5
    }

    public enum BuildSynergyId
    {
        EnergyCircuit = 0,
        SiegeBarrage = 1,
        StormPulse = 2,
        CryoBastion = 3,
        Fireline = 4,
        Count = 5
    }

    public static class RarityStyles
    {
        // Цвета редкости для светлого дружелюбного интерфейса (высокий контраст на светлых карточках)
        public static Color GetUiColor(Rarity r) => r switch
        {
            Rarity.Common => new Color(0.62f, 0.69f, 0.78f, 1f),    // #9EB0C7
            Rarity.Uncommon => new Color(0.20f, 0.83f, 0.45f, 1f),  // #33D473
            Rarity.Rare => new Color(0.22f, 0.66f, 1.00f, 1f),      // #38A8FF
            Rarity.Epic => new Color(0.70f, 0.42f, 1.00f, 1f),      // #B36BFF
            Rarity.Legendary => new Color(1.00f, 0.66f, 0.12f, 1f), // #FFA81F
            Rarity.Mythic => new Color(1.00f, 0.29f, 0.36f, 1f),    // #FF4A5C
            _ => new Color(0.62f, 0.69f, 0.78f, 1f)
        };

        public static Color GetEmissionHdrColor(Rarity r) => r switch
        {
            Rarity.Common => new Color(0.22f, 0.24f, 0.28f, 1f) * 0.8f,
            Rarity.Uncommon => new Color(0.18f, 0.95f, 0.32f, 1f) * 1.4f,
            Rarity.Rare => new Color(0.15f, 0.62f, 1.00f, 1f) * 1.7f,
            Rarity.Epic => new Color(0.70f, 0.25f, 1.00f, 1f) * 2.0f,
            Rarity.Legendary => new Color(1.00f, 0.62f, 0.10f, 1f) * 2.2f,
            Rarity.Mythic => new Color(1.00f, 0.15f, 0.22f, 1f) * 2.6f,
            _ => Color.white
        };
    }
}
