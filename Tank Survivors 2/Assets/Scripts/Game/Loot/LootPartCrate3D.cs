using Game.Core;
using Game.Data;
using Game.Tank;
using UnityEngine;

namespace Game.Loot
{
    /// <summary>
    /// 3D-контейнер модуля танка (Assets/Prefabs/Props/Loot_PartCrate.prefab).
    /// Подсвечивает цвет редкости через MaterialPropertyBlock и плавно вращается над землей.
    /// </summary>
    public sealed class LootPartCrate3D : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// Число активных несобранных обычных ящиков с деталями на арене (без мини-боссов, боссов и событий).
        /// </summary>
        public static int ActiveRegularCrateCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCounters()
        {
            ActiveRegularCrateCount = 0;
        }

        private MaterialPropertyBlock _mpb;
        private PoolService _pools;
        private TankPartData _part;
        private PlayerTankController3D _player;
        private System.Action<TankPartData> _onCollected;
        private Transform _lidTransform;
        private float _bobPhase;
        private bool _countedAsActiveRegular;

        public void Init(PoolService pools, TankPartData part, PlayerTankController3D player, System.Action<TankPartData> onCollected, bool isRegularEnemyDrop = false)
        {
            _pools = pools;
            _part = part;
            _player = player;
            _onCollected = onCollected;
            _bobPhase = Random.value * 6.28f;

            if (isRegularEnemyDrop && !_countedAsActiveRegular)
            {
                ActiveRegularCrateCount++;
                _countedAsActiveRegular = true;
            }
            else if (!isRegularEnemyDrop && _countedAsActiveRegular)
            {
                ActiveRegularCrateCount = Mathf.Max(0, ActiveRegularCrateCount - 1);
                _countedAsActiveRegular = false;
            }

            if (_lidTransform == null) _lidTransform = transform.Find("Lid");
            if (_lidTransform != null) _lidTransform.localRotation = Quaternion.identity;

            _mpb ??= new MaterialPropertyBlock();
            Color hdr = part != null ? RarityStyles.GetEmissionHdrColor(part.rarity) : Color.white;
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                rends[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, hdr);
                rends[i].SetPropertyBlock(_mpb);
            }
        }

        private void OnDisable()
        {
            if (_countedAsActiveRegular)
            {
                ActiveRegularCrateCount = Mathf.Max(0, ActiveRegularCrateCount - 1);
                _countedAsActiveRegular = false;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _bobPhase += dt * 2.5f;
            transform.Rotate(0f, 55f * dt, 0f, Space.World);
            Vector3 pos = transform.position;
            pos.y = 0.22f + Mathf.Sin(_bobPhase) * 0.12f;
            transform.position = pos;

            if (_player == null || _player.IsDead) return;
            Vector3 delta = _player.transform.position - pos;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 1.85f * 1.85f)
            {
                TankPartData collected = _part;
                var cb = _onCollected;
                _onCollected = null;
                GameBootstrapper.Instance?.Audio?.PlayPickup();
                if (_pools != null) _pools.Release(gameObject);
                else gameObject.SetActive(false);
                cb?.Invoke(collected);
            }
        }
    }
}
