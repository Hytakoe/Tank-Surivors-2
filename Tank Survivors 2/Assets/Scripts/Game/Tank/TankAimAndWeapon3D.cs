using Game.Core;
using Game.Data;
using Game.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using YG;

namespace Game.Tank
{
    /// <summary>
    /// 360-градусное наведение 3D-башни (мышь на ПК / автоприцел на мобильных или по тумблеру),
    /// автоматическая стрельба по выбранному архетипу ствола и процедурная анимация отката/раскрутки.
    /// </summary>
    public sealed class TankAimAndWeapon3D : MonoBehaviour
    {
        [SerializeField] private Camera gameplayCamera;

        private ModularTankAssembler _assembler;
        private PlayerTankController3D _playerTank;
        private TopDownCameraRig3D _cameraRig;
        private Quaternion _turretWorldRot = Quaternion.identity;
        private float _turretYawDeg;
        private float _turretYawVelocity;
        private Vector2 _rightStickInput;

        private const float MuzzleFlashDuration = 0.04f;
        private const float RightStickDeadzoneSqr = 0.02f;
        private const float AutoAimRange = 36f;
        private const float LosScanInterval = 0.08f;
        private const float LosCastHeightY = 0.8f;
        private const int MaxLosCandidates = 16;
        private const int EchoQueueCapacity = 8;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color EchoFlashColor = new Color(0.32f, 0.92f, 1.0f, 1f);
        private static readonly Color EchoOverloadFlashColor = new Color(1.0f, 0.82f, 0.25f, 1f);

        private struct PendingEchoShot
        {
            public float Timer;
        }

        private readonly int[] _losCandidateIds = new int[MaxLosCandidates];
        private readonly float[] _losCandidateDistSq = new float[MaxLosCandidates];
        private readonly RaycastHit[] _losHits = new RaycastHit[8];
        private readonly PendingEchoShot[] _echoQueue = new PendingEchoShot[EchoQueueCapacity];
        private int _echoQueueCount;
        private int _echoShotCounter;

        private MaterialPropertyBlock _flashMpb;
        private Transform _cachedFlashMainTr;
        private Transform _cachedFlashLTr;
        private Transform _cachedFlashRTr;
        private Renderer _cachedFlashMainRenderer;
        private Renderer _cachedFlashLRenderer;
        private Renderer _cachedFlashRRenderer;

        private int _obstacleMask;
        private int _cachedTargetId = -1;
        private float _losScanTimer;
        private bool _hasValidAutoTarget;

        private float _fireCooldown;
        private float _recoilOffset;
        private float _recoilOffsetL;
        private float _recoilOffsetR;
        private float _rotaryAngle;
        private bool _duplexLeftNext;
        private float _muzzleFlashTimerMain;
        private float _muzzleFlashTimerL;
        private float _muzzleFlashTimerR;
        private System.Action<WeaponFireArchetype, Vector3, Vector3, int, float, float, bool, float, float, bool, float, bool, bool> _onArchetypeShot;

        public Vector3 AimForward { get; private set; } = Vector3.forward;
        public bool IsFiringActive { get; private set; }
        public Vector3 LastMuzzleWorldPos { get; private set; }

        public void SetArchetypeShotHandler(
            System.Action<WeaponFireArchetype, Vector3, Vector3, int, float, float, bool, float, float, bool, float, bool, bool> handler)
        {
            _onArchetypeShot = handler;
        }

        public void Init(ModularTankAssembler assembler, Camera cam, PlayerTankController3D playerTank = null, TopDownCameraRig3D cameraRig = null)
        {
            _assembler = assembler;
            if (cam != null) gameplayCamera = cam;
            if (playerTank != null) _playerTank = playerTank;
            if (cameraRig != null) _cameraRig = cameraRig;
            ResetTurretInertia(transform.eulerAngles.y);
        }

        public void ResetTurretInertia(float initialYawDeg)
        {
            _turretYawDeg = initialYawDeg;
            _turretYawVelocity = 0f;
            _rightStickInput = Vector2.zero;
            _turretWorldRot = Quaternion.Euler(0f, _turretYawDeg, 0f);
            AimForward = _turretWorldRot * Vector3.forward;
            _cachedTargetId = -1;
            _losScanTimer = 0f;
            _hasValidAutoTarget = false;
            _fireCooldown = 0f;
            _echoQueueCount = 0;
            _echoShotCounter = 0;
            IsFiringActive = false;
        }

        public void SetObstacleLayerMask(int mask)
        {
            _obstacleMask = mask;
        }

        public void SetRightStickInput(Vector2 input)
        {
            _rightStickInput = input;
        }

        public void SetCamera(Camera cam)
        {
            gameplayCamera = cam;
        }

        public void TickAimAndFire(
            RunStatsCalculator stats,
            MythicAbilityController3D mythic,
            SpatialHashGridXZ enemyGrid,
            bool isMobile,
            System.Action<Vector3, Vector3, float, bool, int, float, float, Vector3> onSpawnProjectile,
            System.Action<Vector3, Vector3, float, bool> onFireRailBeam,
            float dt)
        {
            if (_assembler == null) return;
            Transform turret = _assembler.SocketTurret;

            bool isTwinStick = YG2.saves != null && YG2.saves.twinStickMode;
            Vector3 desiredDir = DetermineDesiredAimDirection(enemyGrid, isMobile, isTwinStick, dt);
            if (desiredDir.sqrMagnitude > 0.001f)
            {
                float targetYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
                float turnSpeed = Mathf.Max(30f, stats.Get(StatType.TurnSpeed));
                float smoothTime = Mathf.Clamp(22f / turnSpeed, 0.06f, 0.14f);
                _turretYawDeg = Mathf.SmoothDampAngle(_turretYawDeg, targetYaw, ref _turretYawVelocity, smoothTime, turnSpeed, dt);
                _turretWorldRot = Quaternion.Euler(0f, _turretYawDeg, 0f);
            }

            if (turret != null)
            {
                turret.rotation = _turretWorldRot;
            }
            AimForward = _turretWorldRot * Vector3.forward;

            AnimateWeaponParts(dt);
            _assembler.TacticalTurretAnimator?.TickBattleAnimation(dt, mythic != null ? mythic.PulseCharge01 : 0f);

            // Очередь отложенных эхо-выстрелов TwinSync (Zero-Allocation, не сбрасывает основной _fireCooldown)
            TickEchoQueue(stats, mythic, onSpawnProjectile, onFireRailBeam, dt);

            bool shouldFire;
            if (!isTwinStick)
            {
                shouldFire = _hasValidAutoTarget;
            }
            else if (isMobile)
            {
                shouldFire = _rightStickInput.sqrMagnitude > RightStickDeadzoneSqr;
            }
            else
            {
                bool autoFire = YG2.saves != null && YG2.saves.twinStickAutoFire;
                bool mousePressed = Mouse.current != null && Mouse.current.leftButton.isPressed;
                bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                shouldFire = autoFire || (mousePressed && !pointerOverUi);
            }

            if (_fireCooldown > 0f) _fireCooldown -= dt;
            IsFiringActive = shouldFire;
            LastMuzzleWorldPos = _assembler.FirePoint != null
                ? _assembler.FirePoint.position
                : (transform.position + AimForward * 1.4f + Vector3.up * 0.85f);

            if (_fireCooldown <= 0f && shouldFire)
            {
                float rate = Mathf.Max(0.25f, stats.Get(StatType.FireRate));
                _fireCooldown = 1f / rate;
                ExecuteWeaponShot(stats, mythic, false, 1f, false, onSpawnProjectile, onFireRailBeam);
            }
        }

        private void TickEchoQueue(
            RunStatsCalculator stats,
            MythicAbilityController3D mythic,
            System.Action<Vector3, Vector3, float, bool, int, float, float, Vector3> onSpawnProjectile,
            System.Action<Vector3, Vector3, float, bool> onFireRailBeam,
            float dt)
        {
            if (_echoQueueCount <= 0) return;

            TankTurretData turret = _assembler != null ? _assembler.TurretData : null;
            if (turret == null || turret.tacticalBehavior != TacticalTurretBehavior.TwinSync)
            {
                _echoQueueCount = 0;
                return;
            }

            for (int i = 0; i < _echoQueueCount; )
            {
                _echoQueue[i].Timer -= dt;
                if (_echoQueue[i].Timer <= 0f)
                {
                    int last = _echoQueueCount - 1;
                    for (int j = i; j < last; j++) _echoQueue[j] = _echoQueue[j + 1];
                    _echoQueueCount = last;

                    _echoShotCounter++;
                    bool isMythicOverload = turret.mythicAbility == MythicAbilityId.TurretTwinSyncOverload;
                    int nth = Mathf.Max(1, turret.mythicOverloadEveryNthEcho);
                    bool forceCrit = isMythicOverload && (_echoShotCounter % nth == 0);
                    float dmgMult = forceCrit ? 1.0f : Mathf.Max(0.1f, turret.echoDamageMultiplier);

                    ExecuteWeaponShot(stats, mythic, true, dmgMult, forceCrit, onSpawnProjectile, onFireRailBeam);
                }
                else
                {
                    i++;
                }
            }
        }

        private void EnqueueEchoShot(float delaySeconds)
        {
            if (_echoQueueCount >= EchoQueueCapacity) return;
            _echoQueue[_echoQueueCount++].Timer = Mathf.Max(0.05f, delaySeconds);
        }

        private Vector3 DetermineDesiredAimDirection(SpatialHashGridXZ enemyGrid, bool isMobile, bool isTwinStick, float dt)
        {
            Vector3 origin = _assembler.SocketTurret != null ? _assembler.SocketTurret.position : transform.position;

            if (!isTwinStick)
            {
                return ResolveAutoAimDirection(origin, enemyGrid, dt);
            }

            _hasValidAutoTarget = false;

            if (isMobile)
            {
                if (_rightStickInput.sqrMagnitude > RightStickDeadzoneSqr)
                {
                    return new Vector3(_rightStickInput.x, 0f, _rightStickInput.y).normalized;
                }
                return AimForward;
            }

            if (Mouse.current != null && gameplayCamera != null)
            {
                Vector2 screenPos = Mouse.current.position.ReadValue();
                Ray ray = gameplayCamera.ScreenPointToRay(screenPos);
                Plane aimPlane = new Plane(Vector3.up, origin);
                if (aimPlane.Raycast(ray, out float enter))
                {
                    Vector3 hit = ray.GetPoint(enter);
                    Vector3 dir = hit - origin;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.05f) return dir.normalized;
                }
            }

            return AimForward;
        }

        private Vector3 ResolveAutoAimDirection(Vector3 origin, SpatialHashGridXZ enemyGrid, float dt)
        {
            if (enemyGrid == null || enemyGrid.Count == 0)
            {
                _cachedTargetId = -1;
                _hasValidAutoTarget = false;
                return AimForward;
            }

            _losScanTimer -= dt;

            ICombatTarget cachedTarget = _cachedTargetId >= 0 ? CombatTargetRegistry.Get(_cachedTargetId) : null;
            if (cachedTarget == null || !cachedTarget.IsTargetAlive)
            {
                _cachedTargetId = -1;
                _hasValidAutoTarget = false;
                _losScanTimer = 0f;
            }
            else
            {
                Vector3 toCached = cachedTarget.TargetPosition - origin;
                toCached.y = 0f;
                if (toCached.sqrMagnitude > AutoAimRange * AutoAimRange)
                {
                    _cachedTargetId = -1;
                    _hasValidAutoTarget = false;
                    _losScanTimer = 0f;
                }
                else if (_losScanTimer > 0f)
                {
                    _hasValidAutoTarget = true;
                    return toCached.sqrMagnitude > 0.01f ? toCached.normalized : AimForward;
                }
            }

            if (_losScanTimer <= 0f)
            {
                _losScanTimer = LosScanInterval;
                int candCount = enemyGrid.FindNearestCandidatesNonAlloc(
                    origin.x,
                    origin.z,
                    AutoAimRange,
                    _losCandidateIds,
                    _losCandidateDistSq,
                    MaxLosCandidates);

                for (int i = 0; i < candCount; i++)
                {
                    int candId = _losCandidateIds[i];
                    ICombatTarget target = CombatTargetRegistry.Get(candId);
                    if (target == null || !target.IsTargetAlive) continue;

                    Vector3 targetPos = target.TargetPosition;
                    if (!HasLineOfSight(origin, targetPos)) continue;

                    _cachedTargetId = candId;
                    _hasValidAutoTarget = true;
                    Vector3 toTarget = targetPos - origin;
                    toTarget.y = 0f;
                    return toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : AimForward;
                }

                _cachedTargetId = -1;
                _hasValidAutoTarget = false;
            }

            return AimForward;
        }

        private bool HasLineOfSight(Vector3 turretPos, Vector3 targetPos)
        {
            if (_obstacleMask == 0) return true;

            Vector3 start = new Vector3(turretPos.x, LosCastHeightY, turretPos.z);
            Vector3 end = new Vector3(targetPos.x, LosCastHeightY, targetPos.z);
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist <= 0.05f) return true;

            int hitCount = Physics.RaycastNonAlloc(start, delta / dist, _losHits, dist, _obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _losHits[i].collider;
                if (col == null) continue;
                if (col.GetComponentInParent<ExplosiveObstacle3D>() != null) continue;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Единая точка выстрела любого типа оружия (включая будущее оружие 5.8: плазма, ракеты, лазеры).
        /// Эхо-выстрел (isEcho = true) не вызывает рекурсию, не сбрасывает основной таймер перезарядки
        /// и использует damageMultiplier / forceCrit (в т.ч. для мифика TwinSync «Перегрузка эха»).
        /// </summary>
        private void ExecuteWeaponShot(
            RunStatsCalculator stats,
            MythicAbilityController3D mythic,
            bool isEcho,
            float damageMultiplier,
            bool forceCrit,
            System.Action<Vector3, Vector3, float, bool, int, float, float, Vector3> onSpawnProjectile,
            System.Action<Vector3, Vector3, float, bool> onFireRailBeam)
        {
            TankWeaponData weapon = _assembler.WeaponData;
            TankTurretData turret = _assembler.TurretData;
            WeaponFireMode mode = weapon != null ? weapon.fireMode : WeaponFireMode.SingleProjectile;
            WeaponFireArchetype arch = weapon != null ? weapon.fireArchetype : WeaponFireArchetype.Kinetic;

            // Непрерывные лазеры обрабатываются в NewWeaponsLaserRig (включая эхо-импульс TwinSync каждые 0.6с)
            if (arch == WeaponFireArchetype.LaserBeam || arch == WeaponFireArchetype.LaserPrism)
            {
                return;
            }

            float recoilDist = (weapon != null ? weapon.recoilDistance : 0.16f) * (isEcho ? 0.55f : 1f);

            float critChance = stats.Get(StatType.CritChance);
            float critDmgBonus = stats.Get(StatType.CritDamage);
            float baseDmg = stats.Get(StatType.Damage) * damageMultiplier;
            bool isCrit = forceCrit || (Random.value < critChance);
            float finalDmg = isCrit ? baseDmg * (1f + critDmgBonus) : baseDmg;
            int count = Mathf.Max(1, stats.GetInt(StatType.Projectiles));
            int pierce = Mathf.Max(0, stats.GetInt(StatType.Pierce));
            float projSpeed = stats.Get(StatType.ProjectileSpeed);
            float blast = stats.Get(StatType.BlastRadius);
            float scaleMult = mythic != null && mythic.IsStandardBarrelBuffActive ? 1.8f : 1f;
            if (isEcho)
            {
                scaleMult *= forceCrit ? 1.12f : 0.88f;
            }

            Vector3 turretCenter = _assembler.SocketTurret != null ? _assembler.SocketTurret.position : transform.position;
            bool useDualAlternate = (mode == WeaponFireMode.AlternatingDuplex || arch == WeaponFireArchetype.PlasmaPulse || arch == WeaponFireArchetype.RocketSwarm);
            Vector3 muzzlePos = ResolveMuzzlePosition(useDualAlternate, out bool isLeft);
            Vector3 baseDir = AimForward;

            if (!isEcho)
            {
                mythic?.NotifyPrimaryShotFired();
                if (turret != null && turret.tacticalBehavior == TacticalTurretBehavior.TwinSync)
                {
                    EnqueueEchoShot(turret.echoDelaySeconds);
                }
            }

            if (arch != WeaponFireArchetype.Kinetic && _onArchetypeShot != null)
            {
                bool hasMythic = weapon != null && weapon.rarity == Rarity.Mythic && weapon.mythicAbility != MythicAbilityId.None;
                TriggerRecoil(recoilDist, isLeft, useDualAlternate);
                TriggerMuzzleFlash(isLeft, useDualAlternate, isEcho, forceCrit);
                TriggerShotFeel(weapon, mode, baseDir, isEcho);
                float passDmg = arch == WeaponFireArchetype.LaserBurst ? baseDmg : finalDmg;
                _onArchetypeShot.Invoke(arch, muzzlePos, baseDir, count, projSpeed, passDmg, isCrit, critChance, critDmgBonus, forceCrit, blast, hasMythic, isEcho);
                GameBootstrapper.Instance?.Audio?.PlayShoot(mode, arch, isEcho);
                return;
            }

            if (mode == WeaponFireMode.HitscanRailBeam)
            {
                TriggerRecoil(recoilDist, isLeft, false);
                TriggerMuzzleFlash(isLeft, false, isEcho, forceCrit);
                TriggerShotFeel(weapon, mode, baseDir, isEcho);
                onFireRailBeam?.Invoke(muzzlePos, baseDir, finalDmg * 1.15f, isCrit);
                GameBootstrapper.Instance?.Audio?.PlayShoot(mode, isEcho);
                return;
            }

            bool isDuplex = mode == WeaponFireMode.AlternatingDuplex;
            bool hasDualBarrels = isDuplex && _assembler.FirePointL != null && _assembler.FirePointR != null;
            bool duplexSimultaneousTwin = hasDualBarrels && count >= 2;

            if (duplexSimultaneousTwin)
            {
                TriggerRecoil(recoilDist, true, true);
                TriggerRecoil(recoilDist, false, true);
                TriggerMuzzleFlash(true, true, isEcho, forceCrit);
                TriggerMuzzleFlash(false, true, isEcho, forceCrit);
            }
            else
            {
                TriggerRecoil(recoilDist, isLeft, isDuplex);
                TriggerMuzzleFlash(isLeft, isDuplex, isEcho, forceCrit);
            }
            TriggerShotFeel(weapon, mode, baseDir, isEcho);

            float spreadStep;
            if (mode == WeaponFireMode.BuckshotSpread)
            {
                if (count < 3) count = 3;
                spreadStep = (weapon != null ? weapon.spreadAngleDeg : 24f) / Mathf.Max(1, count);
            }
            else if (hasDualBarrels && count == 2)
            {
                // Два ствола Duplex уже разнесены по X (±0.145 м): стреляем строго параллельно,
                // чтобы оба снаряда стабильно попадали даже в узкий коллайдер врага на любой дистанции.
                spreadStep = 0f;
            }
            else if (count == 2)
            {
                spreadStep = 3.5f;
            }
            else
            {
                spreadStep = isDuplex ? 4.0f : 7.5f;
            }

            for (int i = 0; i < count; i++)
            {
                float offsetAngle = (i - (count - 1) * 0.5f) * spreadStep;
                if (mode == WeaponFireMode.RotaryGatling)
                {
                    offsetAngle += Random.Range(-3.5f, 3.5f);
                }

                Vector3 spawnPos = muzzlePos;
                if (duplexSimultaneousTwin)
                {
                    spawnPos = (i & 1) == 0 ? _assembler.FirePointL.position : _assembler.FirePointR.position;
                }

                Vector3 shotDir = Quaternion.AngleAxis(offsetAngle, Vector3.up) * baseDir;
                onSpawnProjectile?.Invoke(spawnPos, shotDir * projSpeed, finalDmg, isCrit, pierce, blast, scaleMult, turretCenter);
            }

            // Мифическая башня «Стандарт»: дублирующий выстрел назад
            if (mythic != null && mythic.ShouldFireBackward)
            {
                onSpawnProjectile?.Invoke(muzzlePos - baseDir * 1.1f, -baseDir * projSpeed, finalDmg, isCrit, pierce, blast, scaleMult, turretCenter);
            }

            GameBootstrapper.Instance?.Audio?.PlayShoot(mode, isEcho);
        }

        private Vector3 ResolveMuzzlePosition(bool useDualAlternate, out bool isLeft)
        {
            isLeft = false;
            if (useDualAlternate && _assembler.FirePointL != null && _assembler.FirePointR != null)
            {
                isLeft = _duplexLeftNext;
                _duplexLeftNext = !_duplexLeftNext;
                return isLeft ? _assembler.FirePointL.position : _assembler.FirePointR.position;
            }
            if (_assembler.FirePoint != null) return _assembler.FirePoint.position;
            return transform.position + AimForward * 1.4f + Vector3.up * 0.85f;
        }

        private void TriggerShotFeel(TankWeaponData weapon, WeaponFireMode mode, Vector3 shotDir, bool isEcho)
        {
            int rarityIndex = weapon != null ? (int)weapon.rarity : 0;
            float basePitch;
            float baseImpulse;
            switch (mode)
            {
                case WeaponFireMode.RotaryGatling:
                    basePitch = 1.5f;
                    baseImpulse = 0.045f;
                    break;
                case WeaponFireMode.AlternatingDuplex:
                    basePitch = 2.0f;
                    baseImpulse = 0.06f;
                    break;
                case WeaponFireMode.BuckshotSpread:
                    basePitch = 3.0f;
                    baseImpulse = 0.095f;
                    break;
                case WeaponFireMode.HitscanRailBeam:
                    basePitch = 3.4f;
                    baseImpulse = 0.11f;
                    break;
                default:
                    basePitch = 2.4f;
                    baseImpulse = 0.075f;
                    break;
            }

            float pitchDeg = Mathf.Clamp(basePitch + rarityIndex * 0.15f, 1.5f, 4f);
            float impulseDist = Mathf.Clamp(baseImpulse + rarityIndex * 0.006f, 0.04f, 0.12f);

            if (isEcho)
            {
                _cameraRig?.AddShotImpulse(shotDir, impulseDist * 0.45f, 0.05f);
                return;
            }

            _playerTank?.TriggerHullPitchRecoil(pitchDeg);
            _cameraRig?.AddShotImpulse(shotDir, impulseDist, 0.07f);
        }

        private void TriggerMuzzleFlash(bool isLeft, bool isDuplex, bool isEcho, bool isOverloadCrit)
        {
            if (_assembler == null) return;
            Transform target = null;
            Renderer flashRenderer = null;
            if (isDuplex)
            {
                if (isLeft && _assembler.MuzzleFlashL != null)
                {
                    target = _assembler.MuzzleFlashL;
                    flashRenderer = GetCachedFlashRenderer(target, ref _cachedFlashLTr, ref _cachedFlashLRenderer);
                    _muzzleFlashTimerL = MuzzleFlashDuration;
                }
                else if (!isLeft && _assembler.MuzzleFlashR != null)
                {
                    target = _assembler.MuzzleFlashR;
                    flashRenderer = GetCachedFlashRenderer(target, ref _cachedFlashRTr, ref _cachedFlashRRenderer);
                    _muzzleFlashTimerR = MuzzleFlashDuration;
                }
            }

            if (target == null && _assembler.MuzzleFlashMain != null)
            {
                target = _assembler.MuzzleFlashMain;
                flashRenderer = GetCachedFlashRenderer(target, ref _cachedFlashMainTr, ref _cachedFlashMainRenderer);
                _muzzleFlashTimerMain = MuzzleFlashDuration;
            }

            if (target == null) return;

            if (flashRenderer != null)
            {
                if (isEcho)
                {
                    if (_flashMpb == null) _flashMpb = new MaterialPropertyBlock();
                    Color tint = isOverloadCrit ? EchoOverloadFlashColor : EchoFlashColor;
                    _flashMpb.Clear();
                    _flashMpb.SetColor(BaseColorId, tint);
                    _flashMpb.SetColor(EmissionColorId, tint * (isOverloadCrit ? 2.6f : 2.0f));
                    flashRenderer.SetPropertyBlock(_flashMpb);
                }
                else
                {
                    flashRenderer.SetPropertyBlock(null);
                }
            }

            float rotZ = Random.Range(0f, 360f);
            float scale = isEcho
                ? (isOverloadCrit ? Random.Range(1.05f, 1.32f) : Random.Range(0.72f, 0.96f))
                : Random.Range(0.85f, 1.25f);
            target.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            target.localScale = Vector3.one * scale;
            if (!target.gameObject.activeSelf)
            {
                target.gameObject.SetActive(true);
            }
        }

        private static Renderer GetCachedFlashRenderer(Transform target, ref Transform cachedTr, ref Renderer cachedRenderer)
        {
            if (target != cachedTr)
            {
                cachedTr = target;
                cachedRenderer = target != null ? target.GetComponentInChildren<Renderer>(true) : null;
            }
            return cachedRenderer;
        }

        private void TriggerRecoil(float dist, bool isLeft, bool isDuplex)
        {
            if (isDuplex)
            {
                if (isLeft) _recoilOffsetL = -dist;
                else _recoilOffsetR = -dist;
            }
            else
            {
                _recoilOffset = -dist;
            }
        }

        private void AnimateWeaponParts(float dt)
        {
            _recoilOffset = Mathf.MoveTowards(_recoilOffset, 0f, dt * 1.4f);
            _recoilOffsetL = Mathf.MoveTowards(_recoilOffsetL, 0f, dt * 1.4f);
            _recoilOffsetR = Mathf.MoveTowards(_recoilOffsetR, 0f, dt * 1.4f);

            if (_assembler.RecoilSlide != null)
            {
                Vector3 p = _assembler.RecoilSlide.localPosition;
                p.z = _recoilOffset;
                _assembler.RecoilSlide.localPosition = p;
            }
            if (_assembler.RecoilSlideL != null)
            {
                Vector3 p = _assembler.RecoilSlideL.localPosition;
                p.z = _recoilOffsetL;
                _assembler.RecoilSlideL.localPosition = p;
            }
            if (_assembler.RecoilSlideR != null)
            {
                Vector3 p = _assembler.RecoilSlideR.localPosition;
                p.z = _recoilOffsetR;
                _assembler.RecoilSlideR.localPosition = p;
            }
            if (_assembler.RotaryBarrels != null && _assembler.WeaponData != null && _assembler.WeaponData.fireMode == WeaponFireMode.RotaryGatling)
            {
                _rotaryAngle = (_rotaryAngle + _assembler.WeaponData.rotarySpinSpeed * dt) % 360f;
                _assembler.RotaryBarrels.localRotation = Quaternion.Euler(0f, 0f, _rotaryAngle);
            }

            TickMuzzleFlashTimer(ref _muzzleFlashTimerMain, _assembler.MuzzleFlashMain, dt);
            TickMuzzleFlashTimer(ref _muzzleFlashTimerL, _assembler.MuzzleFlashL, dt);
            TickMuzzleFlashTimer(ref _muzzleFlashTimerR, _assembler.MuzzleFlashR, dt);
        }

        private static void TickMuzzleFlashTimer(ref float timer, Transform flash, float dt)
        {
            if (timer <= 0f) return;
            timer -= dt;
            if (timer <= 0f)
            {
                timer = 0f;
                if (flash != null && flash.gameObject.activeSelf)
                {
                    flash.gameObject.SetActive(false);
                }
            }
        }
    }
}
