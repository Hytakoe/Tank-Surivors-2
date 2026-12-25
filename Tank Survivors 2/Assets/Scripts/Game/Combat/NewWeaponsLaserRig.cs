using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Enemies.Bosses;
using Game.Tank;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Combat
{
    /// <summary>
    /// Пулированный Zero-Allocation модуль ветки «Лазеры» на переиспользуемых LineRenderer:
    /// - LaserBeam: непрерывный термический луч (тики 0.15с), разогрев 1.0x->2.2x за 3с; мифик «Прожиг» (на макс. разогреве пробивает насквозь).
    /// - LaserBurst: мгновенные очереди из 3 маджента-импульсов (0.07с); мифик «Зеркальный рикошет» (крит-импульсы рикошетят в 1-2 врагов).
    /// - LaserPrism: циан/белый луч + расщепление на 2 вторичных луча; мифик «Фотонная вспышка» (убийство вызывает AoE-вспышку).
    /// </summary>
    public sealed class NewWeaponsLaserRig
    {
        private const float MaxRange = 28f;
        private const float ContinuousTickInterval = 0.15f;
        private const float HeatRampDuration = 3.0f;
        private const float HeatMaxDamageMult = 2.2f;
        private const float BurstPulseInterval = 0.07f;
        private const float ContinuousEchoInterval = 0.60f;
        private const int MaxFlashBeams = 16;
        private const int QueryCap = 64;
        private const int CandCap = 12;

        private struct FlashBeamSlot
        {
            public LineRenderer Lr;
            public GameObject Go;
            public float Elapsed;
            public float Duration;
            public float BaseWidth;
            public Color Color;
            public bool Active;
        }

        private readonly FlashBeamSlot[] _flashBeams = new FlashBeamSlot[MaxFlashBeams];
        private readonly int[] _queryBuf = new int[QueryCap];
        private readonly int[] _candIds = new int[CandCap];
        private readonly float[] _candDistSq = new float[CandCap];

        private Transform _root;
        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
        private GameObject _shockwavePrefab;
        private HitSparkPool3D _hitSparks;
        private Material _lineMat;

        private LineRenderer _mainBeamLr;
        private LineRenderer _splitBeamA;
        private LineRenderer _splitBeamB;
        private int _flashCursor;
        private bool _initialized;

        // LaserBeam state
        private int _beamTargetId = -1;
        private float _heat01;
        private float _continuousTickTimer;
        private float _continuousEchoTimer;
        private int _continuousEchoCount;
        private float _echoFlashTimer;
        private bool _wasContinuousFiring;

        // LaserBurst queue state
        private int _burstRemaining;
        private float _burstTimer;
        private float _burstDamage;
        private float _burstCritChance;
        private float _burstCritDmgBonus;
        private bool _burstForceCrit;
        private bool _burstMythicRicochet;

        private static readonly Color BeamBaseCol = new Color(1.0f, 0.04f, 0.03f, 0.96f);
        private static readonly Color BeamHotCol = new Color(1.0f, 0.20f, 0.03f, 1.0f);
        private static readonly Color BeamEchoCol = new Color(1.0f, 0.45f, 0.25f, 1.0f);
        private static readonly Color BurstCol = new Color(1.0f, 0.16f, 0.82f, 0.98f);
        private static readonly Color PrismMainCol = new Color(0.72f, 0.98f, 1.0f, 0.98f);
        private static readonly Color PrismSplitCol = new Color(0.28f, 0.86f, 1.0f, 0.92f);
        private static readonly Color EchoFlashCol = new Color(1.0f, 0.92f, 0.45f, 1.0f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _sharedMpb;

        public void Initialize(
            Transform parent,
            PoolService pools,
            SpatialHashGridXZ grid,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            HitSparkPool3D hitSparks)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _shockwavePrefab = shockwavePrefab;
            _hitSparks = hitSparks;

            if (_initialized) return;
            _initialized = true;

            _root = new GameObject("LaserWeaponsPool").transform;
            _root.SetParent(parent, false);

            if (projectilePlayerPrefab != null)
            {
                TrailRenderer tr = projectilePlayerPrefab.GetComponentInChildren<TrailRenderer>(true);
                if (tr != null) _lineMat = tr.sharedMaterial;
            }
            if (_lineMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null) _lineMat = new Material(sh);
            }

            _mainBeamLr = CreateBeam("MainContinuousBeam");
            _splitBeamA = CreateBeam("PrismSplitA");
            _splitBeamB = CreateBeam("PrismSplitB");

            for (int i = 0; i < MaxFlashBeams; i++)
            {
                LineRenderer lr = CreateBeam($"LaserFlash_{i}");
                _flashBeams[i] = new FlashBeamSlot { Lr = lr, Go = lr.gameObject };
            }
        }

        private LineRenderer CreateBeam(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _lineMat;
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.numCapVertices = 3;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.View;
            go.SetActive(false);
            return lr;
        }

        public void HideAllBeamsAndReset()
        {
            _beamTargetId = -1;
            _heat01 = 0f;
            _continuousTickTimer = 0f;
            _continuousEchoTimer = 0f;
            _continuousEchoCount = 0;
            _echoFlashTimer = 0f;
            _wasContinuousFiring = false;
            _burstRemaining = 0;
            _burstTimer = 0f;

            if (_mainBeamLr != null) _mainBeamLr.gameObject.SetActive(false);
            if (_splitBeamA != null) _splitBeamA.gameObject.SetActive(false);
            if (_splitBeamB != null) _splitBeamB.gameObject.SetActive(false);

            for (int i = 0; i < MaxFlashBeams; i++)
            {
                if (_flashBeams[i].Active)
                {
                    _flashBeams[i].Active = false;
                    if (_flashBeams[i].Lr != null) _flashBeams[i].Lr.widthMultiplier = 1f;
                    if (_flashBeams[i].Go != null) _flashBeams[i].Go.SetActive(false);
                }
            }
        }

        public void QueueLaserBurst(float baseDmg, float critChance, float critDmgBonus, bool forceCrit, bool mythicRicochet)
        {
            _burstRemaining = 3;
            _burstTimer = 0f;
            _burstDamage = baseDmg;
            _burstCritChance = Mathf.Clamp01(critChance + 0.18f);
            _burstCritDmgBonus = critDmgBonus;
            _burstForceCrit = forceCrit;
            _burstMythicRicochet = mythicRicochet;
        }

        public void Tick(
            WeaponFireArchetype activeArch,
            bool isFiring,
            Vector3 muzzlePos,
            Vector3 aimDir,
            float baseDmg,
            float critChance,
            float critDmgBonus,
            bool mythicEnabled,
            TankTurretData turretData,
            float dt)
        {
            if (!_initialized || dt <= 0f) return;

            TickFlashBeams(dt);
            if (_echoFlashTimer > 0f) _echoFlashTimer -= dt;

            if (_burstRemaining > 0)
            {
                _burstTimer -= dt;
                if (_burstTimer <= 0f)
                {
                    _burstTimer = BurstPulseInterval;
                    _burstRemaining--;
                    FireSingleBurstPulse(muzzlePos, aimDir);
                }
            }

            bool isContinuous = activeArch == WeaponFireArchetype.LaserBeam || activeArch == WeaponFireArchetype.LaserPrism;
            if (!isContinuous || !isFiring)
            {
                if (_wasContinuousFiring)
                {
                    _wasContinuousFiring = false;
                    _continuousEchoTimer = 0f;
                }
                if (_mainBeamLr != null && _mainBeamLr.gameObject.activeSelf) _mainBeamLr.gameObject.SetActive(false);
                if (_splitBeamA != null && _splitBeamA.gameObject.activeSelf) _splitBeamA.gameObject.SetActive(false);
                if (_splitBeamB != null && _splitBeamB.gameObject.activeSelf) _splitBeamB.gameObject.SetActive(false);
                _heat01 = Mathf.MoveTowards(_heat01, 0f, dt * 0.65f);
                return;
            }

            _wasContinuousFiring = true;
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.0001f) aimDir = Vector3.forward;
            aimDir.Normalize();

            if (activeArch == WeaponFireArchetype.LaserBeam)
            {
                TickContinuousLaserBeam(muzzlePos, aimDir, baseDmg, critChance, critDmgBonus, mythicEnabled, turretData, dt);
            }
            else
            {
                TickContinuousLaserPrism(muzzlePos, aimDir, baseDmg, critChance, critDmgBonus, mythicEnabled, turretData, dt);
            }
        }

        private void TickContinuousLaserBeam(
            Vector3 muzzlePos, Vector3 aimDir, float baseDmg, float critChance, float critDmgBonus,
            bool mythicMeltThrough, TankTurretData turretData, float dt)
        {
            if (_splitBeamA != null && _splitBeamA.gameObject.activeSelf) _splitBeamA.gameObject.SetActive(false);
            if (_splitBeamB != null && _splitBeamB.gameObject.activeSelf) _splitBeamB.gameObject.SetActive(false);

            int hitId = FindClosestTargetOnRay(muzzlePos, aimDir, MaxRange, 0.95f, out Vector3 hitPoint);
            bool piercing = mythicMeltThrough && _heat01 >= 0.99f;

            if (hitId >= 0)
            {
                if (hitId == _beamTargetId)
                    _heat01 = Mathf.MoveTowards(_heat01, 1f, dt / HeatRampDuration);
                else
                {
                    _beamTargetId = hitId;
                    _heat01 = Mathf.MoveTowards(_heat01, 0f, dt * 1.4f);
                }
            }
            else
            {
                _beamTargetId = -1;
                _heat01 = Mathf.MoveTowards(_heat01, 0f, dt * 0.7f);
            }

            Vector3 beamEnd = (hitId >= 0 && !piercing) ? hitPoint : muzzlePos + aimDir * MaxRange;
            Color beamCol = Color.Lerp(BeamBaseCol, BeamHotCol, _heat01);
            if (_echoFlashTimer > 0f) beamCol = Color.Lerp(beamCol, BeamEchoCol, 0.55f);
            float width = Mathf.Lerp(0.16f, 0.34f, _heat01) + (_echoFlashTimer > 0f ? 0.14f : 0f);
            DrawBeam(_mainBeamLr, muzzlePos, beamEnd, beamCol, width, width * 0.85f);

            float heatMult = Mathf.Lerp(1.0f, HeatMaxDamageMult, _heat01);

            _continuousTickTimer -= dt;
            if (_continuousTickTimer <= 0f)
            {
                _continuousTickTimer = ContinuousTickInterval;
                bool isCrit = Random.value < critChance;
                float tickDmg = baseDmg * 0.38f * heatMult * (isCrit ? (1f + critDmgBonus) : 1f);
                ApplyBeamDamage(muzzlePos, aimDir, hitId, piercing, tickDmg, isCrit, beamCol, false);
            }

            TickContinuousTwinSyncEcho(muzzlePos, aimDir, hitId, piercing, baseDmg * 0.38f * heatMult, critDmgBonus, turretData, false, dt);
        }

        private void TickContinuousLaserPrism(
            Vector3 muzzlePos, Vector3 aimDir, float baseDmg, float critChance, float critDmgBonus,
            bool mythicPhotonFlash, TankTurretData turretData, float dt)
        {
            int primaryId = FindClosestTargetOnRay(muzzlePos, aimDir, MaxRange, 1.0f, out Vector3 hitPoint);
            Vector3 primaryPos = primaryId >= 0 ? hitPoint : muzzlePos + aimDir * MaxRange;
            Color mainCol = _echoFlashTimer > 0f ? EchoFlashCol : PrismMainCol;
            DrawBeam(_mainBeamLr, muzzlePos, primaryPos, mainCol, _echoFlashTimer > 0f ? 0.34f : 0.22f, 0.16f);

            int splitIdA = -1;
            int splitIdB = -1;
            if (primaryId >= 0 && _grid != null)
            {
                int candCount = _grid.FindNearestCandidatesNonAlloc(primaryPos.x, primaryPos.z, 9.5f, _candIds, _candDistSq, CandCap);
                for (int i = 0; i < candCount; i++)
                {
                    int cid = _candIds[i];
                    if (cid == primaryId) continue;
                    ICombatTarget ct = CombatTargetRegistry.Get(cid);
                    if (ct == null || !ct.IsTargetAlive || !(ct is HoverEnemyController3D || ct is BossController3D || ct is IStatusEffectTarget)) continue;
                    if (splitIdA < 0) splitIdA = cid;
                    else if (splitIdB < 0) { splitIdB = cid; break; }
                }
            }

            if (splitIdA >= 0)
            {
                ICombatTarget ta = CombatTargetRegistry.Get(splitIdA);
                if (ta != null) DrawBeam(_splitBeamA, primaryPos, ta.TargetPosition + Vector3.up * 0.7f, PrismSplitCol, 0.11f, 0.08f);
                else _splitBeamA.gameObject.SetActive(false);
            }
            else _splitBeamA.gameObject.SetActive(false);

            if (splitIdB >= 0)
            {
                ICombatTarget tb = CombatTargetRegistry.Get(splitIdB);
                if (tb != null) DrawBeam(_splitBeamB, primaryPos, tb.TargetPosition + Vector3.up * 0.7f, PrismSplitCol, 0.11f, 0.08f);
                else _splitBeamB.gameObject.SetActive(false);
            }
            else _splitBeamB.gameObject.SetActive(false);

            _continuousTickTimer -= dt;
            if (_continuousTickTimer <= 0f)
            {
                _continuousTickTimer = ContinuousTickInterval;
                bool isCrit = Random.value < critChance;
                float tickDmg = baseDmg * 0.36f * (isCrit ? (1f + critDmgBonus) : 1f);
                if (primaryId >= 0) ApplyPrismHit(primaryId, tickDmg, isCrit, mythicPhotonFlash, baseDmg);
                if (splitIdA >= 0) ApplyPrismHit(splitIdA, tickDmg * 0.65f, isCrit, mythicPhotonFlash, baseDmg);
                if (splitIdB >= 0) ApplyPrismHit(splitIdB, tickDmg * 0.65f, isCrit, mythicPhotonFlash, baseDmg);
            }

            TickContinuousTwinSyncEcho(muzzlePos, aimDir, primaryId, false, baseDmg * 0.36f, critDmgBonus, turretData, mythicPhotonFlash, dt);
        }

        private void TickContinuousTwinSyncEcho(
            Vector3 muzzlePos, Vector3 aimDir, int targetId, bool piercing,
            float baseTickDmg, float critDmgBonus, TankTurretData turretData, bool prismFlash, float dt)
        {
            if (turretData == null || turretData.tacticalBehavior != TacticalTurretBehavior.TwinSync) return;

            _continuousEchoTimer -= dt;
            if (_continuousEchoTimer > 0f) return;

            _continuousEchoTimer = ContinuousEchoInterval;
            _continuousEchoCount++;
            _echoFlashTimer = 0.11f;

            bool isOverload = turretData.mythicAbility == MythicAbilityId.TurretTwinSyncOverload;
            int nth = Mathf.Max(1, turretData.mythicOverloadEveryNthEcho);
            bool forceCrit = isOverload && (_continuousEchoCount % nth == 0);
            float mult = forceCrit ? 1.0f : Mathf.Max(0.1f, turretData.echoDamageMultiplier);
            float echoDmg = baseTickDmg * mult * (forceCrit ? (1f + critDmgBonus) : 1f);

            if (prismFlash && targetId >= 0) ApplyPrismHit(targetId, echoDmg, forceCrit, true, baseTickDmg * 2.5f);
            else ApplyBeamDamage(muzzlePos, aimDir, targetId, piercing, echoDmg, forceCrit, EchoFlashCol, prismFlash);

            GameBootstrapper.Instance?.Audio?.PlayShoot(WeaponFireMode.HitscanRailBeam, true);
        }

        private void FireSingleBurstPulse(Vector3 muzzlePos, Vector3 aimDir)
        {
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.0001f) aimDir = Vector3.forward;
            aimDir.Normalize();

            bool isCrit = _burstForceCrit || (Random.value < _burstCritChance);
            float dmg = isCrit ? _burstDamage * (1f + _burstCritDmgBonus) : _burstDamage;
            int hitId = FindClosestTargetOnRay(muzzlePos, aimDir, MaxRange, 0.9f, out Vector3 endPos);

            SpawnFlashBeam(muzzlePos, hitId >= 0 ? endPos : muzzlePos + aimDir * MaxRange, isCrit ? Color.white : BurstCol, isCrit ? 0.24f : 0.16f, 0.09f);
            GameBootstrapper.Instance?.Audio?.PlayShoot(WeaponFireMode.HitscanRailBeam, WeaponFireArchetype.LaserBurst, false);

            if (hitId < 0) return;
            ICombatTarget primary = CombatTargetRegistry.Get(hitId);
            if (primary == null || !primary.IsTargetAlive) return;

            primary.ApplyDamage(dmg, isCrit);
            PlayerDroneController3D.NotifyWeaponDamageDealt(primary, dmg, isCrit);
            _hitSparks?.SpawnColoredHit(endPos, aimDir, BurstCol, Color.white, isCrit ? 5 : 3, 1.05f);

            if (_burstMythicRicochet && isCrit && _grid != null)
            {
                int bounced = 0;
                int candCount = _grid.FindNearestCandidatesNonAlloc(endPos.x, endPos.z, 9.0f, _candIds, _candDistSq, CandCap);
                for (int i = 0; i < candCount && bounced < 2; i++)
                {
                    int cid = _candIds[i];
                    if (cid == hitId) continue;
                    ICombatTarget ct = CombatTargetRegistry.Get(cid);
                    if (ct == null || !ct.IsTargetAlive || !(ct is HoverEnemyController3D || ct is BossController3D || ct is IStatusEffectTarget)) continue;

                    Vector3 targetPos = ct.TargetPosition + Vector3.up * 0.7f;
                    float ricDmg = dmg * 0.65f;
                    ct.ApplyDamage(ricDmg, true);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(ct, ricDmg, true);
                    SpawnFlashBeam(endPos, targetPos, new Color(1f, 0.55f, 1f, 0.95f), 0.10f, 0.11f);
                    bounced++;
                }
            }
        }

        private void ApplyBeamDamage(Vector3 origin, Vector3 dir, int hitId, bool piercing, float dmg, bool isCrit, Color sparkCol, bool photonFlash)
        {
            if (piercing && _grid != null)
            {
                Vector3 mid = origin + dir * (MaxRange * 0.5f);
                int c = _grid.QueryRadiusNonAlloc(mid.x, mid.z, MaxRange * 0.55f, _queryBuf);
                for (int i = 0; i < c; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_queryBuf[i]);
                    if (t == null || !t.IsTargetAlive) continue;
                    Vector3 to = t.TargetPosition - origin;
                    to.y = 0f;
                    float proj = Vector3.Dot(to, dir);
                    if (proj < 0f || proj > MaxRange) continue;
                    Vector3 perp = to - dir * proj;
                    float w = 0.95f + t.TargetHitRadius;
                    if (perp.sqrMagnitude <= w * w)
                    {
                        t.ApplyDamage(dmg, isCrit);
                        PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, isCrit);
                        _hitSparks?.SpawnColoredHit(t.TargetPosition + Vector3.up * 0.7f, dir, sparkCol, Color.white, 2, 0.85f);
                    }
                }
                return;
            }

            if (hitId < 0) return;
            if (photonFlash)
            {
                ApplyPrismHit(hitId, dmg, isCrit, true, dmg * 2.5f);
                return;
            }
            ICombatTarget target = CombatTargetRegistry.Get(hitId);
            if (target == null || !target.IsTargetAlive) return;
            target.ApplyDamage(dmg, isCrit);
            PlayerDroneController3D.NotifyWeaponDamageDealt(target, dmg, isCrit);
            _hitSparks?.SpawnColoredHit(target.TargetPosition + Vector3.up * 0.7f, dir, sparkCol, Color.white, 2, 0.85f);
        }

        private void ApplyPrismHit(int targetId, float dmg, bool isCrit, bool mythicPhotonFlash, float flashRefDmg)
        {
            ICombatTarget t = CombatTargetRegistry.Get(targetId);
            if (t == null || !t.IsTargetAlive) return;
            Vector3 deathPos = t.TargetPosition;
            t.ApplyDamage(dmg, isCrit);
            PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, isCrit);
            _hitSparks?.SpawnColoredHit(deathPos + Vector3.up * 0.7f, Vector3.up, PrismMainCol, Color.white, 2, 0.85f);

            if (mythicPhotonFlash && !t.IsTargetAlive)
            {
                TriggerPhotonFlash(deathPos, flashRefDmg * 1.4f, 3.8f);
            }
        }

        private void TriggerPhotonFlash(Vector3 pos, float aoeDmg, float radius)
        {
            if (_grid != null)
            {
                int c = _grid.QueryRadiusNonAlloc(pos.x, pos.z, radius, _queryBuf);
                for (int i = 0; i < c; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_queryBuf[i]);
                    if (t == null || !t.IsTargetAlive) continue;
                    t.ApplyDamage(aoeDmg, true);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, aoeDmg, true);
                }
            }
            if (_pools != null && _shockwavePrefab != null)
            {
                ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwavePrefab, new Vector3(pos.x, 0.14f, pos.z), Quaternion.Euler(90f, 0f, 0f));
                if (ring != null) ring.Play(_pools, 0.5f, radius * 2.1f, PrismMainCol, 0.25f);
            }
            if (_pools != null && _explosionPrefab != null)
            {
                Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, pos + Vector3.up * 0.4f, Quaternion.identity);
                if (fx != null) fx.Play(_pools, radius * 0.7f, Color.white, 0.18f);
            }
        }

        private int FindClosestTargetOnRay(Vector3 origin, Vector3 dir, float maxLen, float halfWidth, out Vector3 hitPoint)
        {
            hitPoint = origin + dir * maxLen;
            if (_grid == null) return -1;

            Vector3 mid = origin + dir * (maxLen * 0.5f);
            int c = _grid.QueryRadiusNonAlloc(mid.x, mid.z, maxLen * 0.55f, _queryBuf);
            int bestId = -1;
            float bestProj = float.MaxValue;

            for (int i = 0; i < c; i++)
            {
                int id = _queryBuf[i];
                ICombatTarget t = CombatTargetRegistry.Get(id);
                if (t == null || !t.IsTargetAlive) continue;
                Vector3 to = t.TargetPosition - origin;
                to.y = 0f;
                float proj = Vector3.Dot(to, dir);
                if (proj < 0f || proj > maxLen || proj >= bestProj) continue;
                Vector3 perp = to - dir * proj;
                float w = halfWidth + t.TargetHitRadius;
                if (perp.sqrMagnitude <= w * w)
                {
                    bestProj = proj;
                    bestId = id;
                    hitPoint = new Vector3(origin.x + dir.x * proj, Mathf.Max(0.7f, t.TargetPosition.y + 0.6f), origin.z + dir.z * proj);
                }
            }
            return bestId;
        }

        private void SpawnFlashBeam(Vector3 start, Vector3 end, Color color, float width, float duration)
        {
            int idx = _flashCursor;
            _flashCursor = (_flashCursor + 1) % MaxFlashBeams;
            FlashBeamSlot s = _flashBeams[idx];
            s.Elapsed = 0f;
            s.Duration = Mathf.Max(0.05f, duration);
            s.BaseWidth = width;
            s.Color = color;
            s.Active = true;
            DrawBeam(s.Lr, start, end, color, width, width * 0.7f);
            _flashBeams[idx] = s;
        }

        private void TickFlashBeams(float dt)
        {
            for (int i = 0; i < MaxFlashBeams; i++)
            {
                if (!_flashBeams[i].Active) continue;
                FlashBeamSlot s = _flashBeams[i];
                s.Elapsed += dt;
                float k = 1f - Mathf.Clamp01(s.Elapsed / s.Duration);
                if (k <= 0.01f)
                {
                    s.Active = false;
                    s.Lr.widthMultiplier = 1f;
                    s.Go.SetActive(false);
                }
                else
                {
                    s.Lr.widthMultiplier = k;
                    Color c = s.Color; c.a *= k;
                    s.Lr.startColor = c;
                    s.Lr.endColor = c;
                    ApplyLineColorMpb(s.Lr, c);
                }
                _flashBeams[i] = s;
            }
        }

        private static void DrawBeam(LineRenderer lr, Vector3 start, Vector3 end, Color col, float startW, float endW)
        {
            if (lr == null) return;
            // КРИТИЧНО: в Unity startWidth/endWidth делят значение на текущий widthMultiplier!
            // Всегда сбрасываем widthMultiplier = 1f ДО назначения startWidth/endWidth.
            lr.widthMultiplier = 1f;
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startColor = col;
            lr.endColor = col;
            ApplyLineColorMpb(lr, col);
            if (!lr.gameObject.activeSelf) lr.gameObject.SetActive(true);
        }

        private static void ApplyLineColorMpb(LineRenderer lr, Color col)
        {
            if (_sharedMpb == null) _sharedMpb = new MaterialPropertyBlock();
            _sharedMpb.Clear();
            _sharedMpb.SetColor(BaseColorId, col);
            _sharedMpb.SetColor(ColorId, col);
            lr.SetPropertyBlock(_sharedMpb);
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            _initialized = false;
        }
    }
}
