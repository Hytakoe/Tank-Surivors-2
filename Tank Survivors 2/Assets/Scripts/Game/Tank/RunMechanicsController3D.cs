using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Enemies.Bosses;
using Game.World;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Изолированный боевой контроллер 10 механических карточек левел-апа.
    /// Строгий Zero-Allocation в Update и обработчиках боя, полный сброс при старте/рестарте,
    /// единая точка учёта и нанесения урона от карточек (DealMechanicDamage / RecordExternalMechanicDamage).
    /// </summary>
    public sealed class RunMechanicsController3D : MonoBehaviour
    {
        public static RunMechanicsController3D ActiveInstance { get; private set; }

        public const float RicochetDamageMultiplier = 0.65f;
        public const float RicochetSearchRadius = 8.0f;

        private const int MechanicCount = (int)RunMechanicId.XpSurge + 1;
        private const int MaxPendingCorpseBlasts = 16;
        private const int MaxCorpseBlastsPerFrame = 8;
        private const int OrbitalCdCapacity = 64;
        private const float OrbitalRadius = 3.4f;
        private const float OrbitalHitRadius = 0.65f;
        private const float OrbitalHitCooldown = 0.35f;
        private const float OrbitalAngularSpeedDeg = 195f;
        private const float OrbitalHeightY = 0.85f;

        private const float CritSparkCooldown = 0.20f;
        private const float CritSparkRadius = 6.5f;
        private const float CritHealCooldown = 0.60f;

        private const float CryoSpawnInterval = 0.45f;
        private const float CryoZoneRadius = 2.2f;
        private const float CryoZoneDuration = 2.5f;
        private const float CryoTickInterval = 0.25f;

        private const int AdrenalineMaxStacks = 10;
        private const float AdrenalineDuration = 3.5f;

        private const float EmpRadius = 7.0f;
        private const float EmpBulletClearRadius = 4.5f;
        private const float EmpSlowMultiplier = 0.60f;
        private const float EmpSlowDuration = 2.0f;

        private const float XpSurgeRadius = 6.0f;

        private struct PendingCorpseBlast
        {
            public Vector3 Pos;
            public float Radius;
            public float Damage;
        }

        private struct CryoWakeZoneSlot
        {
            public bool Active;
            public Vector3 Pos;
            public float Radius;
            public float Elapsed;
            public float Duration;
            public float TickTimer;
        }

        private readonly int[] _mechanicStacks = new int[MechanicCount];
        private readonly float[] _mechanicDamageDealt = new float[MechanicCount];

        // Изолированные предвыделенные буферы под каждую механику (0 аллокаций, без взаимного затирания при цепных смертях)
        private readonly PendingCorpseBlast[] _pendingBlasts = new PendingCorpseBlast[MaxPendingCorpseBlasts];
        private readonly int[] _corpseBlastAoeBuffer = new int[64];
        private readonly int[] _empAoeBuffer = new int[64];
        private readonly int[] _xpSurgeAoeBuffer = new int[64];
        private readonly int[] _orbitalQueryBuffer = new int[32];
        private readonly int[] _cryoQueryBuffer = new int[32];
        private readonly int[] _sparkCandIds = new int[16];
        private readonly float[] _sparkCandDistSq = new float[16];
        private readonly ICombatTarget[] _sparkChosenTargets = new ICombatTarget[4];

        private readonly int[] _orbitalCdTargetIds = new int[OrbitalCdCapacity];
        private readonly float[] _orbitalCdTimers = new float[OrbitalCdCapacity];
        private readonly CryoWakeZoneSlot[] _cryoZones = new CryoWakeZoneSlot[RunMechanicsVfxRig.CryoPoolCapacity];
        private readonly RunMechanicsVfxRig _vfx = new RunMechanicsVfxRig();

        private PlayerTankController3D _player;
        private TankMovement3D _movement;
        private RunStatsCalculator _stats;
        private PoolService _pools;
        private SpatialHashGridXZ _enemyGrid;
        private GameObject _explosionPrefab;
        private GameObject _shockwavePrefab;
        private HitSparkPool3D _hitSparks;
        private TopDownCameraRig3D _cameraRig;

        private int _pendingBlastCount;
        private int _corpseBlastsThisFrame;
        private bool _isDrainingBlasts;

        private int _orbitalCdCount;
        private float _orbitalAngleDeg;

        private float _empCooldownTimer;
        private float _critSparkCooldownTimer;
        private float _critHealCooldownTimer;

        private float _cryoSpawnTimer;
        private int _cryoCursor;

        private int _adrenalineBuffStacks;
        private float _adrenalineTimer;
        private bool _adrenalineStatsDirty;

        private int _xpCrystalCounter;
        private bool _isActive;

        public float TotalMechanicDamageDealt { get; private set; }
        public int AdrenalineStacks => _adrenalineBuffStacks;
        public float KillAdrenalineFireRateBonus
        {
            get
            {
                int cardStacks = GetCardStacks(RunMechanicId.KillAdrenaline);
                if (cardStacks <= 0 || _adrenalineBuffStacks <= 0) return 0f;
                return _adrenalineBuffStacks * (cardStacks >= 2 ? 0.06f : 0.04f);
            }
        }

        public event Action<RunMechanicId, float> OnMechanicDamageDealt;

        public void Init(
            PlayerTankController3D player,
            TankMovement3D movement,
            RunStatsCalculator stats,
            PoolService pools,
            SpatialHashGridXZ enemyGrid,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            GameObject telegraphPrefab,
            HitSparkPool3D hitSparks,
            TopDownCameraRig3D cameraRig)
        {
            _player = player;
            _movement = movement;
            _stats = stats;
            _pools = pools;
            _enemyGrid = enemyGrid;
            _explosionPrefab = explosionPrefab;
            _shockwavePrefab = shockwavePrefab;
            _hitSparks = hitSparks;
            _cameraRig = cameraRig;

            Transform poolParent = pools != null ? pools.transform : null;
            _vfx.Initialize(poolParent, projectilePlayerPrefab, explosionPrefab, telegraphPrefab);
        }

        public void ResetForNewRun()
        {
            Array.Clear(_mechanicStacks, 0, MechanicCount);
            Array.Clear(_mechanicDamageDealt, 0, MechanicCount);
            TotalMechanicDamageDealt = 0f;

            _pendingBlastCount = 0;
            _corpseBlastsThisFrame = 0;
            _isDrainingBlasts = false;

            _orbitalCdCount = 0;
            _orbitalAngleDeg = 0f;

            _empCooldownTimer = 0f;
            _critSparkCooldownTimer = 0f;
            _critHealCooldownTimer = 0f;

            _cryoSpawnTimer = 0f;
            _cryoCursor = 0;
            for (int i = 0; i < _cryoZones.Length; i++)
            {
                _cryoZones[i].Active = false;
            }

            _adrenalineBuffStacks = 0;
            _adrenalineTimer = 0f;
            _adrenalineStatsDirty = false;
            _xpCrystalCounter = 0;

            _vfx.HideAll();
            _isActive = true;
            ActiveInstance = this;
        }

        public void Deactivate()
        {
            _isActive = false;
            if (ActiveInstance == this) ActiveInstance = null;

            Array.Clear(_mechanicStacks, 0, MechanicCount);
            _pendingBlastCount = 0;
            _orbitalCdCount = 0;
            _adrenalineBuffStacks = 0;
            _adrenalineTimer = 0f;
            _adrenalineStatsDirty = false;
            _xpCrystalCounter = 0;
            for (int i = 0; i < _cryoZones.Length; i++)
            {
                _cryoZones[i].Active = false;
            }
            _vfx.HideAll();
        }

        public void SyncPickedCards(IReadOnlyList<UpgradeCardData> cards, IReadOnlyList<int> stacks)
        {
            int prevAdrenalineCard = _mechanicStacks[(int)RunMechanicId.KillAdrenaline];
            Array.Clear(_mechanicStacks, 0, MechanicCount);

            if (cards != null && stacks != null)
            {
                int n = Mathf.Min(cards.Count, stacks.Count);
                for (int i = 0; i < n; i++)
                {
                    UpgradeCardData c = cards[i];
                    int st = stacks[i];
                    if (c == null || st <= 0 || c.mechanicId == RunMechanicId.None) continue;
                    int idx = (int)c.mechanicId;
                    if (idx > 0 && idx < MechanicCount)
                    {
                        _mechanicStacks[idx] += st;
                    }
                }
            }

            if (_mechanicStacks[(int)RunMechanicId.OrbitalBlades] <= 0)
            {
                _vfx.HideAllBlades();
            }

            if (prevAdrenalineCard != _mechanicStacks[(int)RunMechanicId.KillAdrenaline] && _adrenalineBuffStacks > 0)
            {
                _adrenalineStatsDirty = true;
            }
        }

        public int GetCardStacks(RunMechanicId mechanicId)
        {
            int idx = (int)mechanicId;
            return (idx > 0 && idx < MechanicCount) ? _mechanicStacks[idx] : 0;
        }

        public int GetRicochetCount()
        {
            return Mathf.Clamp(GetCardStacks(RunMechanicId.Ricochet), 0, 2);
        }

        public float GetMechanicDamageDealt(RunMechanicId mechanicId)
        {
            int idx = (int)mechanicId;
            return (idx > 0 && idx < MechanicCount) ? _mechanicDamageDealt[idx] : 0f;
        }

        public void RecordExternalMechanicDamage(RunMechanicId sourceMechanic, float amount)
        {
            int idx = (int)sourceMechanic;
            if (idx <= 0 || idx >= MechanicCount || amount <= 0f) return;
            _mechanicDamageDealt[idx] += amount;
            TotalMechanicDamageDealt += amount;
            OnMechanicDamageDealt?.Invoke(sourceMechanic, amount);
        }

        /// <summary>
        /// Единая внутренняя точка нанесения урона от механических карточек.
        /// Не вызывает NotifyWeaponDamageDealt, что исключает бесконечную рекурсию с крит-проками.
        /// </summary>
        public void DealMechanicDamage(
            RunMechanicId sourceMechanic,
            ICombatTarget target,
            float recordedDamage,
            bool isCrit = false,
            float overrideAppliedDamage = -1f)
        {
            if (target == null || !target.IsTargetAlive || recordedDamage <= 0f) return;

            RecordExternalMechanicDamage(sourceMechanic, recordedDamage);
            float toApply = overrideAppliedDamage > 0f ? overrideAppliedDamage : recordedDamage;
            DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
            RunSessionController.ActiveDamageSource = DamageSourceCategory.MechanicalCards;
            target.ApplyDamage(toApply, isCrit);
            RunSessionController.ActiveDamageSource = prevSrc;
        }

        public void TickMechanics(float dt, out bool requestStatRebuild)
        {
            requestStatRebuild = false;
            if (!_isActive || dt <= 0f) return;

            _corpseBlastsThisFrame = 0;

            if (_empCooldownTimer > 0f) _empCooldownTimer = Mathf.Max(0f, _empCooldownTimer - dt);
            if (_critSparkCooldownTimer > 0f) _critSparkCooldownTimer = Mathf.Max(0f, _critSparkCooldownTimer - dt);
            if (_critHealCooldownTimer > 0f) _critHealCooldownTimer = Mathf.Max(0f, _critHealCooldownTimer - dt);

            _vfx.TickSparkArcs(dt);

            if (_player == null || _player.IsDead)
            {
                _vfx.HideAllBlades();
                return;
            }

            if (_adrenalineTimer > 0f)
            {
                _adrenalineTimer -= dt;
                if (_adrenalineTimer <= 0f)
                {
                    _adrenalineTimer = 0f;
                    if (_adrenalineBuffStacks > 0)
                    {
                        _adrenalineBuffStacks = 0;
                        _adrenalineStatsDirty = true;
                    }
                }
            }

            if (_adrenalineStatsDirty)
            {
                _adrenalineStatsDirty = false;
                requestStatRebuild = true;
            }

            TickOrbitalBlades(dt);
            TickCryoWake(dt);
            DrainPendingCorpseBlasts();
        }

        public static void NotifyWeaponDamageDealt(ICombatTarget target, float damage, bool isCrit)
        {
            if (ActiveInstance != null && ActiveInstance._isActive)
            {
                ActiveInstance.HandleWeaponHit(target, damage, isCrit);
            }
        }

        private void HandleWeaponHit(ICombatTarget target, float damage, bool isCrit)
        {
            if (!_isActive || target == null || damage <= 0f || _player == null || _player.IsDead) return;

            // 6. Казнь (mech_execute): добивание обычных врагов <15%/22% HP и бонус +20%/35% по боссам/мини-боссам <30% HP
            int execStacks = _mechanicStacks[(int)RunMechanicId.Execute];
            if (execStacks > 0 && target.IsTargetAlive)
            {
                TryApplyExecute(target, damage, isCrit, execStacks);
            }

            if (!isCrit) return;

            // 9. Крит-наниты (mech_crit_heal): 1.5 / 3.0 HP при крите, КД 0.60с
            int healStacks = _mechanicStacks[(int)RunMechanicId.CritHeal];
            if (healStacks > 0 && _critHealCooldownTimer <= 0f && !_player.IsHealingDisabled && _player.Hp < _player.MaxHp - 0.01f)
            {
                _critHealCooldownTimer = CritHealCooldown;
                float healAmt = healStacks >= 2 ? 3.0f : 1.5f;
                float gained = _player.Heal(healAmt);
                if (gained > 0.01f)
                {
                    _hitSparks?.SpawnColoredHit(
                        _player.transform.position + Vector3.up * 0.9f,
                        Vector3.up,
                        new Color(0.18f, 0.96f, 0.52f, 1f),
                        Color.white,
                        3,
                        0.75f);
                }
            }

            // 5. Грозовая дуга (mech_crit_spark): цепная искра в 2/3 ближайших врагов в 6.5м на 45%/65% урона (КД 0.20с)
            int sparkStacks = _mechanicStacks[(int)RunMechanicId.CritSpark];
            if (sparkStacks > 0 && _critSparkCooldownTimer <= 0f && _enemyGrid != null)
            {
                TryTriggerCritSpark(target, sparkStacks);
            }
        }

        private void TryApplyExecute(ICombatTarget target, float hitDamage, bool isCrit, int stacks)
        {
            if (target is HoverEnemyController3D enemy)
            {
                float maxHp = enemy.MaxHp;
                if (maxHp <= 0f) return;
                float hpRatio = enemy.Hp / maxHp;
                bool isMiniBoss = enemy.Data != null && enemy.Data.isMiniBoss;

                if (isMiniBoss)
                {
                    if (hpRatio < 0.30f)
                    {
                        float bonus = hitDamage * (stacks >= 2 ? 0.35f : 0.20f);
                        DealMechanicDamage(RunMechanicId.Execute, enemy, bonus, isCrit);
                    }
                }
                else
                {
                    float threshold = stacks >= 2 ? 0.22f : 0.15f;
                    if (hpRatio < threshold && enemy.Hp > 0f)
                    {
                        float remainingHp = enemy.Hp;
                        Vector3 fxPos = enemy.TargetPosition + Vector3.up * 0.7f;
                        // Гарантированно добивает даже защищённого щитом рядового врага; в статистику идёт фактическое остаточное HP
                        DealMechanicDamage(RunMechanicId.Execute, enemy, remainingHp, true, Mathf.Max(remainingHp + 2f, remainingHp * 12f));
                        _hitSparks?.SpawnColoredHit(fxPos, Vector3.up, new Color(1f, 0.20f, 0.28f, 1f), new Color(1f, 0.88f, 0.32f, 1f), 6, 1.2f);
                    }
                }
            }
            else if (target is BossController3D boss)
            {
                float maxHp = boss.MaxHp;
                if (maxHp > 0f && (boss.Hp / maxHp) < 0.30f)
                {
                    float bonus = hitDamage * (stacks >= 2 ? 0.35f : 0.20f);
                    DealMechanicDamage(RunMechanicId.Execute, boss, bonus, isCrit);
                }
            }
        }

        private void TryTriggerCritSpark(ICombatTarget primary, int stacks)
        {
            Vector3 origin = primary.TargetPosition + Vector3.up * 0.8f;
            int primaryId = primary.CombatTargetId;
            int maxTargets = stacks >= 2 ? 3 : 2;
            int candCount = _enemyGrid.FindNearestCandidatesNonAlloc(origin.x, origin.z, CritSparkRadius, _sparkCandIds, _sparkCandDistSq, _sparkCandIds.Length);

            int chosenCount = 0;
            for (int i = 0; i < candCount && chosenCount < maxTargets; i++)
            {
                int cid = _sparkCandIds[i];
                if (cid == primaryId) continue;
                ICombatTarget cand = CombatTargetRegistry.Get(cid);
                if (cand == null || !cand.IsTargetAlive) continue;
                if (!(cand is HoverEnemyController3D || cand is BossController3D || cand is IStatusEffectTarget)) continue;
                _sparkChosenTargets[chosenCount++] = cand;
            }

            if (chosenCount <= 0) return;

            _critSparkCooldownTimer = CritSparkCooldown;
            float baseDmg = GetWeaponBaseDamage();
            float sparkDmg = baseDmg * (stacks >= 2 ? 0.65f : 0.45f);
            Vector3 prevPos = origin;

            for (int i = 0; i < chosenCount; i++)
            {
                ICombatTarget t = _sparkChosenTargets[i];
                _sparkChosenTargets[i] = null;
                if (t == null || !t.IsTargetAlive) continue;

                Vector3 tPos = t.TargetPosition + Vector3.up * 0.8f;
                _vfx.SpawnSparkArc(prevPos, tPos, 0.13f, 0.16f);
                _hitSparks?.SpawnColoredHit(tPos, Vector3.up, new Color(0.35f, 0.92f, 1f, 1f), Color.white, 3, 0.95f);
                DealMechanicDamage(RunMechanicId.CritSpark, t, sparkDmg, false);
                prevPos = tPos;
            }
        }

        public void NotifyEnemyKilled(Vector3 deathPos)
        {
            if (!_isActive || _player == null || _player.IsDead) return;

            // 8. Боевой разгон (mech_kill_adrenaline): +4%/6% к скорострельности на 3.5с до 10 стаков
            if (_mechanicStacks[(int)RunMechanicId.KillAdrenaline] > 0)
            {
                int prev = _adrenalineBuffStacks;
                if (_adrenalineBuffStacks < AdrenalineMaxStacks) _adrenalineBuffStacks++;
                _adrenalineTimer = AdrenalineDuration;
                if (_adrenalineBuffStacks != prev) _adrenalineStatsDirty = true;
            }

            // 1. Детонация обломков (mech_corpse_blast): взрыв 2.8м/3.6м на 35%/60% базового урона
            int blastStacks = _mechanicStacks[(int)RunMechanicId.CorpseBlast];
            if (blastStacks > 0 && _pendingBlastCount < MaxPendingCorpseBlasts && _corpseBlastsThisFrame < MaxCorpseBlastsPerFrame)
            {
                float radius = blastStacks >= 2 ? 3.6f : 2.8f;
                float dmg = GetWeaponBaseDamage() * (blastStacks >= 2 ? 0.60f : 0.35f);
                _pendingBlasts[_pendingBlastCount++] = new PendingCorpseBlast
                {
                    Pos = deathPos,
                    Radius = radius,
                    Damage = dmg
                };
                if (!_isDrainingBlasts)
                {
                    DrainPendingCorpseBlasts();
                }
            }
        }

        private void DrainPendingCorpseBlasts()
        {
            if (_isDrainingBlasts || _pendingBlastCount <= 0) return;
            _isDrainingBlasts = true;

            int readIdx = 0;
            while (readIdx < _pendingBlastCount && _corpseBlastsThisFrame < MaxCorpseBlastsPerFrame)
            {
                PendingCorpseBlast blast = _pendingBlasts[readIdx++];
                _corpseBlastsThisFrame++;

                if (_enemyGrid != null)
                {
                    int hitCount = _enemyGrid.QueryRadiusNonAlloc(blast.Pos.x, blast.Pos.z, blast.Radius, _corpseBlastAoeBuffer);
                    for (int i = 0; i < hitCount; i++)
                    {
                        ICombatTarget t = CombatTargetRegistry.Get(_corpseBlastAoeBuffer[i]);
                        if (t != null && t.IsTargetAlive)
                        {
                            DealMechanicDamage(RunMechanicId.CorpseBlast, t, blast.Damage, false);
                        }
                    }
                }

                RunMechanicsVfxRig.SpawnShockwaveRing(
                    _pools,
                    _shockwavePrefab,
                    blast.Pos,
                    blast.Radius,
                    new Color(1.0f, 0.50f, 0.16f, 1f),
                    0.24f);
                _hitSparks?.SpawnColoredHit(
                    blast.Pos + Vector3.up * 0.55f,
                    Vector3.up,
                    new Color(1.0f, 0.56f, 0.14f, 1f),
                    new Color(1.0f, 0.88f, 0.38f, 1f),
                    4,
                    0.95f);
            }

            _pendingBlastCount = 0;
            _isDrainingBlasts = false;
        }

        public void NotifyPlayerTookHpDamage()
        {
            if (!_isActive || _player == null || _player.IsDead) return;

            // 3. ЭМИ-реактивная броня (mech_emp_nova): КД 5с/3.5с, волна 7м на 120%/180% урона, -40% скорости на 2с, снос пуль в 4.5м
            int empStacks = _mechanicStacks[(int)RunMechanicId.EmpNova];
            if (empStacks <= 0 || _empCooldownTimer > 0f) return;

            _empCooldownTimer = empStacks >= 2 ? 3.5f : 5.0f;
            Vector3 center = _player.transform.position;
            float dmg = GetWeaponBaseDamage() * (empStacks >= 2 ? 1.80f : 1.20f);

            if (_enemyGrid != null)
            {
                int hitCount = _enemyGrid.QueryRadiusNonAlloc(center.x, center.z, EmpRadius, _empAoeBuffer);
                for (int i = 0; i < hitCount; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_empAoeBuffer[i]);
                    if (t == null || !t.IsTargetAlive) continue;
                    DealMechanicDamage(RunMechanicId.EmpNova, t, dmg, false);
                    if (t.IsTargetAlive && t is IStatusEffectTarget st)
                    {
                        st.ApplySlow(EmpSlowMultiplier, EmpSlowDuration);
                    }
                }
            }

            EnemyProjectile3D.DestroyInRadius(center, EmpBulletClearRadius, _pools, _explosionPrefab);

            RunMechanicsVfxRig.SpawnShockwaveRing(_pools, _shockwavePrefab, center, EmpRadius, new Color(0.22f, 0.88f, 1f, 1f), 0.34f);
            RunMechanicsVfxRig.SpawnShockwaveRing(_pools, _shockwavePrefab, center, EmpBulletClearRadius, new Color(0.75f, 0.96f, 1f, 1f), 0.22f);
            _cameraRig?.AddTrauma(0.22f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        public void NotifyXpCrystalPickedUp()
        {
            if (!_isActive || _player == null || _player.IsDead) return;

            // 10. Магнитный разряд (mech_xp_surge): каждый 12-й / 8-й кристалл -> импульс 6м на 110%/160% урона
            int surgeStacks = _mechanicStacks[(int)RunMechanicId.XpSurge];
            if (surgeStacks <= 0) return;

            _xpCrystalCounter++;
            int threshold = surgeStacks >= 2 ? 8 : 12;
            if (_xpCrystalCounter < threshold) return;

            _xpCrystalCounter = 0;
            Vector3 center = _player.transform.position;
            float dmg = GetWeaponBaseDamage() * (surgeStacks >= 2 ? 1.60f : 1.10f);

            if (_enemyGrid != null)
            {
                int hitCount = _enemyGrid.QueryRadiusNonAlloc(center.x, center.z, XpSurgeRadius, _xpSurgeAoeBuffer);
                for (int i = 0; i < hitCount; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_xpSurgeAoeBuffer[i]);
                    if (t != null && t.IsTargetAlive)
                    {
                        DealMechanicDamage(RunMechanicId.XpSurge, t, dmg, false);
                    }
                }
            }

            RunMechanicsVfxRig.SpawnShockwaveRing(_pools, _shockwavePrefab, center, XpSurgeRadius, new Color(0.56f, 0.38f, 1.0f, 1f), 0.30f);
            _hitSparks?.SpawnColoredHit(center + Vector3.up * 0.7f, Vector3.up, new Color(0.56f, 0.38f, 1.0f, 1f), new Color(0.24f, 0.94f, 1.0f, 1f), 6, 1.1f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        private void TickOrbitalBlades(float dt)
        {
            // Обновляем таймеры КД хита по врагам (0 аллокаций, swap-remove)
            for (int i = _orbitalCdCount - 1; i >= 0; i--)
            {
                _orbitalCdTimers[i] -= dt;
                if (_orbitalCdTimers[i] <= 0f)
                {
                    int last = _orbitalCdCount - 1;
                    _orbitalCdTargetIds[i] = _orbitalCdTargetIds[last];
                    _orbitalCdTimers[i] = _orbitalCdTimers[last];
                    _orbitalCdCount = last;
                }
            }

            int bladeCount = Mathf.Clamp(_mechanicStacks[(int)RunMechanicId.OrbitalBlades], 0, RunMechanicsVfxRig.MaxOrbitalBlades);
            if (bladeCount <= 0)
            {
                _vfx.HideAllBlades();
                return;
            }

            _orbitalAngleDeg = (_orbitalAngleDeg + OrbitalAngularSpeedDeg * dt) % 360f;
            Vector3 center = _player.transform.position;
            float dmg = GetWeaponBaseDamage() * 0.75f;
            float stepDeg = 360f / bladeCount;

            for (int b = 0; b < RunMechanicsVfxRig.MaxOrbitalBlades; b++)
            {
                if (b >= bladeCount)
                {
                    _vfx.SetBladeState(b, false, Vector3.zero, Quaternion.identity);
                    continue;
                }

                float angRad = (_orbitalAngleDeg + b * stepDeg) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(angRad);
                float sin = Mathf.Sin(angRad);
                Vector3 bladePos = new Vector3(center.x + cos * OrbitalRadius, OrbitalHeightY, center.z + sin * OrbitalRadius);
                Vector3 tangent = new Vector3(-sin, 0f, cos);
                Quaternion bladeRot = Quaternion.LookRotation(tangent, Vector3.up);
                _vfx.SetBladeState(b, true, bladePos, bladeRot);

                if (_enemyGrid == null) continue;
                int hits = _enemyGrid.QueryRadiusNonAlloc(bladePos.x, bladePos.z, OrbitalHitRadius, _orbitalQueryBuffer);
                for (int h = 0; h < hits; h++)
                {
                    int targetId = _orbitalQueryBuffer[h];
                    if (IsOrbitalOnCooldown(targetId)) continue;

                    ICombatTarget t = CombatTargetRegistry.Get(targetId);
                    if (t == null || !t.IsTargetAlive) continue;

                    Vector3 tp = t.TargetPosition;
                    float dx = tp.x - bladePos.x;
                    float dz = tp.z - bladePos.z;
                    float span = OrbitalHitRadius + t.TargetHitRadius;
                    if (dx * dx + dz * dz > span * span) continue;

                    MarkOrbitalHit(targetId);
                    DealMechanicDamage(RunMechanicId.OrbitalBlades, t, dmg, false);
                    _hitSparks?.SpawnColoredHit(bladePos, tangent, new Color(0.24f, 0.96f, 1f, 1f), Color.white, 3, 0.9f);
                }
            }
        }

        private bool IsOrbitalOnCooldown(int targetId)
        {
            for (int i = 0; i < _orbitalCdCount; i++)
            {
                if (_orbitalCdTargetIds[i] == targetId) return true;
            }
            return false;
        }

        private void MarkOrbitalHit(int targetId)
        {
            if (_orbitalCdCount < OrbitalCdCapacity)
            {
                _orbitalCdTargetIds[_orbitalCdCount] = targetId;
                _orbitalCdTimers[_orbitalCdCount] = OrbitalHitCooldown;
                _orbitalCdCount++;
                return;
            }

            // Перезаписываем слот с минимальным остатком КД
            int minIdx = 0;
            float minTimer = _orbitalCdTimers[0];
            for (int i = 1; i < OrbitalCdCapacity; i++)
            {
                if (_orbitalCdTimers[i] < minTimer)
                {
                    minTimer = _orbitalCdTimers[i];
                    minIdx = i;
                }
            }
            _orbitalCdTargetIds[minIdx] = targetId;
            _orbitalCdTimers[minIdx] = OrbitalHitCooldown;
        }

        private void TickCryoWake(float dt)
        {
            int cryoStacks = _mechanicStacks[(int)RunMechanicId.CryoWake];
            if (cryoStacks > 0 && _movement != null && _movement.IsMoving)
            {
                _cryoSpawnTimer -= dt;
                if (_cryoSpawnTimer <= 0f)
                {
                    _cryoSpawnTimer = CryoSpawnInterval;
                    Vector3 moveDir = _movement.MoveDirection.sqrMagnitude > 0.01f ? _movement.MoveDirection.normalized : _player.transform.forward;
                    Vector3 spawnPos = _player.transform.position - moveDir * 0.9f;
                    spawnPos.y = 0.045f;

                    int idx = _cryoCursor;
                    _cryoCursor = (_cryoCursor + 1) % _cryoZones.Length;
                    _cryoZones[idx] = new CryoWakeZoneSlot
                    {
                        Active = true,
                        Pos = spawnPos,
                        Radius = CryoZoneRadius,
                        Elapsed = 0f,
                        Duration = CryoZoneDuration,
                        TickTimer = 0.05f
                    };
                }
            }
            else if (_cryoSpawnTimer < 0.1f)
            {
                _cryoSpawnTimer = 0.1f;
            }

            float dpsMult = cryoStacks >= 2 ? 0.35f : 0.20f;
            float tickDmg = GetWeaponBaseDamage() * dpsMult * CryoTickInterval;
            float slowMult = cryoStacks >= 2 ? 0.55f : 0.70f;

            for (int i = 0; i < _cryoZones.Length; i++)
            {
                ref CryoWakeZoneSlot z = ref _cryoZones[i];
                if (!z.Active) continue;

                z.Elapsed += dt;
                if (z.Elapsed >= z.Duration)
                {
                    z.Active = false;
                    _vfx.UpdateCryoZoneVisual(i, false, Vector3.zero, 0f, 1f, 0f);
                    continue;
                }

                float normAge = Mathf.Clamp01(z.Elapsed / z.Duration);
                _vfx.UpdateCryoZoneVisual(i, true, z.Pos, z.Radius, normAge, z.Elapsed);

                z.TickTimer -= dt;
                if (z.TickTimer > 0f || _enemyGrid == null) continue;
                z.TickTimer = CryoTickInterval;

                int hitCount = _enemyGrid.QueryRadiusNonAlloc(z.Pos.x, z.Pos.z, z.Radius, _cryoQueryBuffer);
                for (int h = 0; h < hitCount; h++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_cryoQueryBuffer[h]);
                    if (t == null || !t.IsTargetAlive) continue;
                    if (!(t is HoverEnemyController3D || t is BossController3D || t is IStatusEffectTarget)) continue;

                    DealMechanicDamage(RunMechanicId.CryoWake, t, tickDmg, false);
                    if (t.IsTargetAlive && t is IStatusEffectTarget st)
                    {
                        st.ApplySlow(slowMult, 0.45f);
                    }
                }
            }
        }

        private float GetWeaponBaseDamage()
        {
            return _stats != null ? Mathf.Max(1f, _stats.Get(StatType.Damage)) : 16f;
        }

        private void OnDisable()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            _vfx.HideAll();
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            _vfx.Dispose();
        }
    }
}
