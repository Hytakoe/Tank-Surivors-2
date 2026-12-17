using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// Лёгкое отображение состояния повреждений врагов без изменения цветовой подсветки корпуса и без UI-полосок:
    /// - HP &lt; 65%: лёгкий дым и редкие искры
    /// - HP &lt; 30%: густой дым, огонь / интенсивные искры и лёгкий крен/подрагивание корпуса.
    /// Переиспользует существующие материалы из Assets/Materials/Combat/ и работает через Play/Stop без Instantiate/Destroy в бою.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyDamageStateVfx : MonoBehaviour
    {
        private enum DamageTier
        {
            None = 0,
            Damaged = 1,
            Critical = 2
        }

        [Header("Thresholds")]
        [Range(0.1f, 0.95f)]
        [SerializeField] private float damagedHpThreshold = 0.65f;
        [Range(0.05f, 0.6f)]
        [SerializeField] private float criticalHpThreshold = 0.30f;

        [Header("Shared Combat Materials (No New Textures)")]
        [SerializeField] private Material smokeMaterial;
        [SerializeField] private Material sparkFireMaterial;

        [Header("Emitter Layout")]
        [SerializeField] private Vector3 emitterLocalOffset = new Vector3(0f, 0.85f, 0f);
        [SerializeField] private float effectScale = 1f;

        [Header("Critical Hull Shudder / Tilt")]
        [SerializeField] private bool enableCriticalHullTilt = true;
        [SerializeField] private float criticalTiltDeg = 7.5f;
        [SerializeField] private float criticalJitterAmplitude = 0.025f;

        [Header("Optional Pre-Assigned Particle Systems")]
        [SerializeField] private ParticleSystem smokeParticles;
        [SerializeField] private ParticleSystem sparkFireParticles;

        private DamageTier _currentTier = DamageTier.None;
        private bool _initialized;
        private float _jitterPhase;
        private float _tiltSign = 1f;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (smokeParticles == null && smokeMaterial != null)
            {
                smokeParticles = CreateSmokeSystem();
            }
            if (sparkFireParticles == null && sparkFireMaterial != null)
            {
                sparkFireParticles = CreateSparkFireSystem();
            }

            ResetState();
        }

        public void SetHealthRatio(float normalizedHp)
        {
            EnsureInitialized();

            DamageTier nextTier;
            if (normalizedHp < criticalHpThreshold)
            {
                nextTier = DamageTier.Critical;
            }
            else if (normalizedHp < damagedHpThreshold)
            {
                nextTier = DamageTier.Damaged;
            }
            else
            {
                nextTier = DamageTier.None;
            }

            if (nextTier == _currentTier) return;
            _currentTier = nextTier;

            if (_currentTier == DamageTier.Critical)
            {
                _tiltSign = Random.value < 0.5f ? -1f : 1f;
            }

            ApplyTier(_currentTier);
        }

        public void GetCriticalHullOffsets(float dt, out Vector3 localPosOffset, out float rollDegOffset)
        {
            if (_currentTier != DamageTier.Critical || !enableCriticalHullTilt)
            {
                localPosOffset = Vector3.zero;
                rollDegOffset = 0f;
                return;
            }

            _jitterPhase += dt * 28f;
            if (_jitterPhase > 62.83185f) _jitterPhase -= 62.83185f;

            float jx = Mathf.Sin(_jitterPhase) * criticalJitterAmplitude;
            float jy = Mathf.Cos(_jitterPhase * 1.37f) * (criticalJitterAmplitude * 0.6f);
            localPosOffset = new Vector3(jx, jy, 0f);
            rollDegOffset = _tiltSign * criticalTiltDeg + Mathf.Sin(_jitterPhase * 0.5f) * 1.8f;
        }

        public void ResetState()
        {
            _currentTier = DamageTier.None;
            _jitterPhase = 0f;

            if (smokeParticles != null)
            {
                smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                smokeParticles.Clear(true);
            }
            if (sparkFireParticles != null)
            {
                sparkFireParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                sparkFireParticles.Clear(true);
            }
        }

        private void OnDisable()
        {
            ResetState();
        }

        private void ApplyTier(DamageTier tier)
        {
            switch (tier)
            {
                case DamageTier.None:
                    if (smokeParticles != null && smokeParticles.isPlaying)
                    {
                        smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                    if (sparkFireParticles != null && sparkFireParticles.isPlaying)
                    {
                        sparkFireParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                    break;

                case DamageTier.Damaged:
                    ConfigureSmoke(
                        rateOverTime: 4.5f,
                        minSize: 0.32f * effectScale,
                        maxSize: 0.52f * effectScale,
                        color: new Color(0.32f, 0.32f, 0.34f, 0.55f));
                    ConfigureSparks(
                        rateOverTime: 2.5f,
                        minSize: 0.07f * effectScale,
                        maxSize: 0.12f * effectScale,
                        minSpeed: 2.2f,
                        maxSpeed: 4.2f,
                        minColor: new Color(1f, 0.85f, 0.38f, 0.95f),
                        maxColor: new Color(1f, 0.95f, 0.65f, 1f));
                    break;

                case DamageTier.Critical:
                    ConfigureSmoke(
                        rateOverTime: 10f,
                        minSize: 0.48f * effectScale,
                        maxSize: 0.82f * effectScale,
                        color: new Color(0.14f, 0.14f, 0.15f, 0.80f));
                    ConfigureSparks(
                        rateOverTime: 14f,
                        minSize: 0.12f * effectScale,
                        maxSize: 0.26f * effectScale,
                        minSpeed: 2.6f,
                        maxSpeed: 5.5f,
                        minColor: new Color(1f, 0.32f, 0.10f, 1f),
                        maxColor: new Color(1f, 0.84f, 0.25f, 1f));
                    break;
            }
        }

        private void ConfigureSmoke(float rateOverTime, float minSize, float maxSize, Color color)
        {
            if (smokeParticles == null) return;

            var main = smokeParticles.main;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;

            var emission = smokeParticles.emission;
            emission.rateOverTime = rateOverTime;

            if (!smokeParticles.isPlaying)
            {
                smokeParticles.Play(true);
            }
        }

        private void ConfigureSparks(
            float rateOverTime,
            float minSize,
            float maxSize,
            float minSpeed,
            float maxSpeed,
            Color minColor,
            Color maxColor)
        {
            if (sparkFireParticles == null) return;

            var main = sparkFireParticles.main;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startColor = new ParticleSystem.MinMaxGradient(minColor, maxColor);

            var emission = sparkFireParticles.emission;
            emission.rateOverTime = rateOverTime;

            if (!sparkFireParticles.isPlaying)
            {
                sparkFireParticles.Play(true);
            }
        }

        private ParticleSystem CreateSmokeSystem()
        {
            var go = new GameObject("DamageSmokeVfx");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = emitterLocalOffset;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 10;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.gravityModifier = -0.15f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f * effectScale;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(1f, 1.35f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sharedMaterial = smokeMaterial;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            return ps;
        }

        private ParticleSystem CreateSparkFireSystem()
        {
            var go = new GameObject("DamageSparkFireVfx");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = emitterLocalOffset;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 14;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            main.gravityModifier = 0.45f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f * effectScale;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0.15f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 1.6f;
            rend.velocityScale = 0.08f;
            rend.sharedMaterial = sparkFireMaterial;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            return ps;
        }
    }
}
