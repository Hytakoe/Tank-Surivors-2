using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Core
{
    /// <summary>
    /// Управление музыкой и процедурными/семплированными SFX без внешнего аудио-спама.
    /// Учитывает AudioFocusGuard и громкость из SavesYG (пп. 1.3, 4.7, 6.2).
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const float MinShootSfxInterval = 0.065f;
        private const float MinEchoShootSfxInterval = 0.045f;
        private const float MinHitSfxInterval = 0.05f;
        private const float MinHitMarkerSfxInterval = 0.06f;
        private const float MinExplosionSfxInterval = 0.06f;
        private const float MinEnemyKillSfxInterval = 0.08f;
        private const float MinPropBreakSfxInterval = 0.095f;

        [SerializeField] private AudioClip musicClip;
        [SerializeField] private AudioClip shootMgClip;
        [SerializeField] private AudioClip shootCannonClip;
        [SerializeField] private AudioClip shootPlasmaClip;
        [SerializeField] private AudioClip hitMarkerClip;
        [SerializeField] private AudioClip enemyKillClip;
        [SerializeField] private AudioClip propBreakClip;

        private AudioSource _musicSource;
        private AudioSource[] _sfxPool;
        private int _sfxCursor;
        private YandexPlatformService _platform;

        private AudioClip _shootClip;
        private AudioClip _hitClip;
        private AudioClip _explosionClip;
        private AudioClip _pickupClip;
        private AudioClip _uiClickClip;
        private AudioClip _propBreakClip;
        private AudioClip _dashTrackedClip;
        private AudioClip _dashWalkerClip;
        private AudioClip _dashHoverClip;
        private float _lastShootSoundTime;
        private float _lastEchoShootSoundTime;
        private float _lastHitSoundTime;
        private float _lastHitMarkerSoundTime;
        private float _lastExplosionSoundTime;
        private float _lastEnemyKillSoundTime;
        private float _lastPropBreakSoundTime;

        public void Initialize(YandexPlatformService platform)
        {
            _platform = platform;
            if (YG2.saves != null && !YG2.saves.volumeDefault15Initialized)
            {
                YG2.saves.musicVolume = 0.15f;
                YG2.saves.sfxVolume = 0.15f;
                YG2.saves.isMuted = false;
                YG2.saves.volumeDefault15Initialized = true;
                platform?.SaveProgress(false);
            }

            if (musicClip == null)
            {
                musicClip = Resources.Load<AudioClip>("Audio/NeonRoadTrip");
            }

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.spatialBlend = 0f;

            _sfxPool = new AudioSource[10];
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sfxPool[i] = src;
            }

            GenerateProceduralSfxClips();
            ApplyVolumes();

            if (musicClip != null)
            {
                _musicSource.clip = musicClip;
                _musicSource.Play();
            }

            if (_platform != null)
            {
                _platform.OnAudioOrPauseStateChanged += ApplyVolumes;
            }
        }

        private void OnDestroy()
        {
            if (_platform != null)
            {
                _platform.OnAudioOrPauseStateChanged -= ApplyVolumes;
            }
        }

        public void ApplyVolumes()
        {
            if (YG2.saves == null) return;
            float master = YG2.saves.isMuted ? 0f : Mathf.Clamp01(YG2.saves.masterVolume);
            if (_musicSource != null)
            {
                _musicSource.volume = master * Mathf.Clamp01(YG2.saves.musicVolume);
            }
        }

        public void PlayShoot()
        {
            PlayShoot(WeaponFireMode.SingleProjectile);
        }

        public void PlayShoot(WeaponFireMode fireMode)
        {
            PlayShoot(fireMode, false);
        }

        public void PlayShoot(WeaponFireMode fireMode, bool isEcho)
        {
            PlayShoot(fireMode, WeaponFireArchetype.Kinetic, isEcho);
        }

        public void PlayShoot(WeaponFireMode fireMode, WeaponFireArchetype archetype, bool isEcho = false)
        {
            float now = Time.unscaledTime;
            if (isEcho)
            {
                if (now - _lastEchoShootSoundTime < MinEchoShootSfxInterval) return;
                _lastEchoShootSoundTime = now;
            }
            else
            {
                if (now - _lastShootSoundTime < MinShootSfxInterval) return;
                _lastShootSoundTime = now;
            }

            AudioClip clip = ResolveShootClip(fireMode, archetype);
            float baseVol = fireMode == WeaponFireMode.RotaryGatling || archetype == WeaponFireArchetype.PlasmaPulse ? 0.24f : 0.32f;
            float volRand = Random.Range(0.95f, 1.0f);
            float pitchRand = ResolveArchetypePitch(archetype);
            if (isEcho)
            {
                baseVol *= 0.56f;
                pitchRand *= 1.24f;
            }
            PlaySfx(clip, baseVol * volRand, pitchRand);
        }

        private static float ResolveArchetypePitch(WeaponFireArchetype archetype)
        {
            return archetype switch
            {
                WeaponFireArchetype.PlasmaPulse => Random.Range(1.18f, 1.34f),
                WeaponFireArchetype.PlasmaMortar => Random.Range(0.62f, 0.74f),
                WeaponFireArchetype.PlasmaArc => Random.Range(0.85f, 0.98f),
                WeaponFireArchetype.RocketSwarm => Random.Range(1.32f, 1.48f),
                WeaponFireArchetype.RocketHunter => Random.Range(0.68f, 0.80f),
                WeaponFireArchetype.RocketSalvo => Random.Range(1.04f, 1.18f),
                WeaponFireArchetype.LaserBeam => Random.Range(0.90f, 1.02f),
                WeaponFireArchetype.LaserBurst => Random.Range(1.38f, 1.52f),
                WeaponFireArchetype.LaserPrism => Random.Range(1.10f, 1.24f),
                _ => Random.Range(0.92f, 1.08f)
            };
        }

        private AudioClip ResolveShootClip(WeaponFireMode fireMode, WeaponFireArchetype archetype)
        {
            switch (archetype)
            {
                case WeaponFireArchetype.PlasmaPulse:
                case WeaponFireArchetype.PlasmaMortar:
                case WeaponFireArchetype.PlasmaArc:
                case WeaponFireArchetype.LaserBeam:
                case WeaponFireArchetype.LaserBurst:
                case WeaponFireArchetype.LaserPrism:
                    return shootPlasmaClip != null ? shootPlasmaClip : _shootClip;
                case WeaponFireArchetype.RocketSwarm:
                case WeaponFireArchetype.RocketHunter:
                case WeaponFireArchetype.RocketSalvo:
                    return shootCannonClip != null ? shootCannonClip : _shootClip;
            }

            switch (fireMode)
            {
                case WeaponFireMode.RotaryGatling:
                case WeaponFireMode.AlternatingDuplex:
                    return shootMgClip != null ? shootMgClip : _shootClip;
                case WeaponFireMode.HitscanRailBeam:
                    return shootPlasmaClip != null ? shootPlasmaClip : _shootClip;
                default:
                    return shootCannonClip != null ? shootCannonClip : _shootClip;
            }
        }

        public void PlayHit()
        {
            float now = Time.unscaledTime;
            if (now - _lastHitSoundTime < MinHitSfxInterval) return;
            _lastHitSoundTime = now;
            PlaySfx(_hitClip, 0.24f, Random.Range(0.94f, 1.06f));
        }

        public void PlayHitMarker()
        {
            float now = Time.unscaledTime;
            if (now - _lastHitMarkerSoundTime < MinHitMarkerSfxInterval) return;
            _lastHitMarkerSoundTime = now;
            AudioClip clip = hitMarkerClip != null ? hitMarkerClip : _hitClip;
            PlaySfx(clip, 0.28f, Random.Range(0.96f, 1.04f));
        }

        public void PlayEnemyKill()
        {
            if (Time.unscaledTime - _lastEnemyKillSoundTime < MinEnemyKillSfxInterval) return;
            _lastEnemyKillSoundTime = Time.unscaledTime;
            AudioClip clip = enemyKillClip != null ? enemyKillClip : _explosionClip;
            PlaySfx(clip, 0.44f, Random.Range(0.92f, 1.06f));
        }

        public void PlayExplosion()
        {
            float now = Time.unscaledTime;
            if (now - _lastExplosionSoundTime < MinExplosionSfxInterval) return;
            _lastExplosionSoundTime = now;
            // Подавляем залп тональных хитмаркеров от AoE-урона в этом же кадре
            if (_lastHitMarkerSoundTime < now) _lastHitMarkerSoundTime = now;
            PlaySfx(_explosionClip, 0.50f, Random.Range(0.92f, 1.02f));
        }
        public void PlayPickup() => PlaySfx(_pickupClip, 0.35f, Random.Range(0.98f, 1.12f));
        public void PlayUiClick() => PlaySfx(_uiClickClip, 0.32f, 1f);

        public void PlayHullTacticalAbility(HullLocomotionType hullClass)
        {
            switch (hullClass)
            {
                case HullLocomotionType.Walker:
                    PlaySfx(_dashWalkerClip, 0.42f, Random.Range(0.95f, 1.05f));
                    break;
                case HullLocomotionType.Hover:
                    PlaySfx(_dashHoverClip, 0.38f, Random.Range(0.96f, 1.06f));
                    break;
                default:
                    PlaySfx(_dashTrackedClip, 0.42f, Random.Range(0.95f, 1.05f));
                    break;
            }
        }

        public void PlayPropBreak()
        {
            if (Time.unscaledTime - _lastPropBreakSoundTime < MinPropBreakSfxInterval) return;
            _lastPropBreakSoundTime = Time.unscaledTime;
            AudioClip clip = propBreakClip != null ? propBreakClip : _propBreakClip;
            PlaySfx(clip, 0.22f, Random.Range(0.84f, 1.12f));
        }

        private void PlaySfx(AudioClip clip, float baseVol, float pitch)
        {
            if (clip == null || YG2.saves == null || YG2.saves.isMuted) return;
            if (AudioListener.pause) return;

            float vol = baseVol * Mathf.Clamp01(YG2.saves.masterVolume) * Mathf.Clamp01(YG2.saves.sfxVolume);
            if (vol <= 0.005f) return;

            AudioSource src = _sfxPool[_sfxCursor];
            _sfxCursor = (_sfxCursor + 1) % _sfxPool.Length;
            src.pitch = pitch;
            src.PlayOneShot(clip, vol);
        }

        private void GenerateProceduralSfxClips()
        {
            _shootClip = MakeToneClip("sfx_shoot", 0.08f, 420f, 140f, 0.35f);
            _hitClip = MakeToneClip("sfx_hit", 0.045f, 180f, 70f, 0.55f);
            _explosionClip = MakeExplosionClip("sfx_boom", 0.30f);
            _pickupClip = MakeToneClip("sfx_pickup", 0.11f, 520f, 880f, 0.08f);
            _uiClickClip = MakeToneClip("sfx_ui", 0.045f, 640f, 520f, 0.05f);
            _propBreakClip = MakeToneClip("sfx_prop_break", 0.085f, 140f, 52f, 0.78f);
            _dashTrackedClip = MakeToneClip("sfx_dash_tracked", 0.22f, 220f, 95f, 0.45f);
            _dashWalkerClip = MakeToneClip("sfx_dash_walker", 0.24f, 160f, 390f, 0.25f);
            _dashHoverClip = MakeToneClip("sfx_dash_hover", 0.18f, 680f, 1180f, 0.15f);
        }

        private static AudioClip MakeToneClip(string name, float duration, float startHz, float endHz, float noiseMix)
        {
            const int sampleRate = 22050;
            int count = Mathf.Max(256, Mathf.RoundToInt(sampleRate * duration));
            float[] samples = new float[count];
            float phase = 0f;
            uint rng = 2463534242u;
            float lpNoise = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = (1f - t) * (1f - t);
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float tone = Mathf.Sin(phase);
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 16) & 0xFFFF) / 32768f - 1f;
                lpNoise = Mathf.Lerp(lpNoise, white, 0.35f);
                samples[i] = Mathf.Clamp((tone * (1f - noiseMix) + lpNoise * noiseMix) * env, -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip MakeExplosionClip(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.Max(512, Mathf.RoundToInt(sampleRate * duration));
            float[] samples = new float[count];
            uint rng = 3735928559u;
            float subPhase = 0f;
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float attack = Mathf.Clamp01(i / (sampleRate * 0.004f));

                // Плотный низкочастотный суб-удар (105 Гц -> 32 Гц)
                float subFreq = Mathf.Lerp(105f, 32f, Mathf.Pow(t, 0.45f));
                subPhase += (2f * Mathf.PI * subFreq) / sampleRate;
                float subEnv = attack * Mathf.Exp(-t * 6.2f);
                float subPunch = Mathf.Sin(subPhase) * subEnv * 0.85f;

                // Мягкий широкополосный шум с двухполюсным ФНЧ без тональных "клавиш"
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 16) & 0xFFFF) / 32768f - 1f;
                float cutoff = Mathf.Lerp(0.24f, 0.045f, t);
                lp1 += (white - lp1) * cutoff;
                lp2 += (lp1 - lp2) * cutoff;
                float noiseEnv = attack * Mathf.Pow(1f - t, 1.75f);
                float rumble = lp2 * noiseEnv * 2.1f;

                float mixed = subPunch + rumble;
                samples[i] = Mathf.Clamp(mixed / (1f + Mathf.Abs(mixed) * 0.42f), -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
