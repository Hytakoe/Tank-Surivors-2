using System.Collections.Generic;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Бесконечный стример 3D-чанк-сетки 10×10м (7×7 активных тайлов вокруг игрока)
    /// с детерминированной генерацией укрытий (Obstacle_), взрывных бочек и декора (Decor_) по биому.
    /// </summary>
    public sealed class InfiniteBiomeChunkStreamer : MonoBehaviour
    {
        private const float TileSize = 10f;
        private const int HalfExtent = 4; // 9x9 = 81 тайл (90x90м) — без пустых углов на 18:9 / 2:1

        private struct ChunkRecord
        {
            public GameObject TileObj;
            public List<GameObject> Props;
            public List<ExplosiveObstacle3D> Explosives;
        }

        [SerializeField] private Light directionalLight;

        private readonly Dictionary<long, ChunkRecord> _activeChunks = new Dictionary<long, ChunkRecord>(64);
        private readonly List<long> _keysToRemove = new List<long>(16);

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private BiomeVisualConfigData _biome;
        private GameObject _explosionPrefab;
        private int _obstacleLayer = -1;
        private int _lastCenterCx = int.MinValue;
        private int _lastCenterCz = int.MinValue;
        private int _biomeSeedSalt = 1337;

        public void Init(PoolService pools, SpatialHashGridXZ grid, GameObject explosionPrefab, int obstacleLayer)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _obstacleLayer = obstacleLayer;
        }

        public void SetBiomeAndReset(BiomeVisualConfigData biome, Vector3 playerStartPos)
        {
            ClearWorld();
            _biome = biome;
            _biomeSeedSalt = biome != null && !string.IsNullOrEmpty(biome.biomeId) ? biome.biomeId.GetHashCode() : 101;
            _lastCenterCx = int.MinValue;
            _lastCenterCz = int.MinValue;

            if (biome != null)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = biome.fogColor;
                RenderSettings.fogDensity = biome.fogDensity;

                if (directionalLight != null)
                {
                    directionalLight.color = biome.directionalLightColor;
                    directionalLight.intensity = biome.directionalLightIntensity;
                }

                PrewarmBiome(biome);
            }

            UpdateChunksAround(playerStartPos);
        }

        public void UpdateChunksAround(Vector3 worldPos)
        {
            if (_biome == null || _pools == null || _biome.floorTilePrefab == null) return;

            int cx = Mathf.RoundToInt(worldPos.x / TileSize);
            int cz = Mathf.RoundToInt(worldPos.z / TileSize);

            if (cx != _lastCenterCx || cz != _lastCenterCz)
            {
                _lastCenterCx = cx;
                _lastCenterCz = cz;

                _keysToRemove.Clear();
                foreach (var kv in _activeChunks)
                {
                    UnpackKey(kv.Key, out int kx, out int kz);
                    if (Mathf.Abs(kx - cx) > HalfExtent || Mathf.Abs(kz - cz) > HalfExtent)
                    {
                        _keysToRemove.Add(kv.Key);
                    }
                }

                for (int i = 0; i < _keysToRemove.Count; i++)
                {
                    ReleaseChunk(_keysToRemove[i]);
                }

                for (int z = cz - HalfExtent; z <= cz + HalfExtent; z++)
                {
                    for (int x = cx - HalfExtent; x <= cx + HalfExtent; x++)
                    {
                        long key = PackKey(x, z);
                        if (!_activeChunks.ContainsKey(key))
                        {
                            SpawnChunk(x, z, key);
                        }
                    }
                }

                Physics.SyncTransforms();
            }
        }

        public void RegisterExplosivesInSpatialGrid()
        {
            foreach (var kv in _activeChunks)
            {
                var exps = kv.Value.Explosives;
                if (exps == null) continue;
                for (int i = 0; i < exps.Count; i++)
                {
                    if (exps[i] != null && exps[i].IsTargetAlive)
                    {
                        exps[i].RegisterInGrid();
                    }
                }

                Physics.SyncTransforms();
            }
        }

        public void ClearWorld()
        {
            _keysToRemove.Clear();
            foreach (var kv in _activeChunks) _keysToRemove.Add(kv.Key);
            for (int i = 0; i < _keysToRemove.Count; i++) ReleaseChunk(_keysToRemove[i]);
            _activeChunks.Clear();
        }

        private void PrewarmBiome(BiomeVisualConfigData biome)
        {
            _pools.Prewarm(biome.floorTilePrefab, 85);
            if (biome.obstaclePrefabs != null)
            {
                foreach (var p in biome.obstaclePrefabs) if (p != null) _pools.Prewarm(p, 16);
            }
            if (biome.explosiveObstaclePrefabs != null)
            {
                foreach (var p in biome.explosiveObstaclePrefabs) if (p != null) _pools.Prewarm(p, 10);
            }
            if (biome.decorPrefabs != null)
            {
                foreach (var p in biome.decorPrefabs) if (p != null) _pools.Prewarm(p, 24);
            }
        }

        private void SpawnChunk(int cx, int cz, long key)
        {
            Vector3 center = new Vector3(cx * TileSize, 0f, cz * TileSize);
            GameObject tile = _pools.Get(_biome.floorTilePrefab, center, Quaternion.identity, transform);

            var rec = new ChunkRecord
            {
                TileObj = tile,
                Props = new List<GameObject>(4),
                Explosives = new List<ExplosiveObstacle3D>(2)
            };

            // Безопасная стартовая зона вокруг (0,0) радиусом 1 тайл без укрытий
            bool isStartSafe = Mathf.Abs(cx) <= 1 && Mathf.Abs(cz) <= 1;
            int hash = HashChunk(cx, cz, _biomeSeedSalt);

            if (!isStartSafe)
            {
                // 1 укрытие или взрывная цистерна в ~55% чанков
                if (_biome.explosiveObstaclePrefabs != null && _biome.explosiveObstaclePrefabs.Length > 0 && (hash & 0xF) < 2)
                {
                    GameObject expPrefab = _biome.explosiveObstaclePrefabs[(hash >> 4) % _biome.explosiveObstaclePrefabs.Length];
                    if (expPrefab != null)
                    {
                        Vector3 pos = center + ChunkOffset(hash, 3.2f);
                        GameObject go = _pools.Get(expPrefab, pos, Quaternion.Euler(0f, ((hash >> 8) & 3) * 90f, 0f), transform);
                        ApplyLayerRecursive(go, _obstacleLayer);
                        var exp = go.GetComponent<ExplosiveObstacle3D>();
                        if (exp == null) exp = go.AddComponent<ExplosiveObstacle3D>();
                        exp.Activate(_pools, _grid, _explosionPrefab, 1f);
                        rec.Explosives.Add(exp);
                        rec.Props.Add(go);
                    }
                }
                else if (_biome.obstaclePrefabs != null && _biome.obstaclePrefabs.Length > 0 && ((hash >> 2) & 0x7) < 3)
                {
                    GameObject obsPrefab = _biome.obstaclePrefabs[(hash >> 5) % _biome.obstaclePrefabs.Length];
                    if (obsPrefab != null)
                    {
                        Vector3 pos = center + ChunkOffset(hash ^ 0x5A5A, 3.0f);
                        GameObject go = _pools.Get(obsPrefab, pos, Quaternion.Euler(0f, ((hash >> 10) & 3) * 90f, 0f), transform);
                        ApplyLayerRecursive(go, _obstacleLayer);
                        rec.Props.Add(go);
                    }
                }
            }

            // Проезжаемый декор (без коллайдеров)
            if (_biome.decorPrefabs != null && _biome.decorPrefabs.Length > 0)
            {
                int decorCount = (hash >> 12) % 3; // 0..2 декора на чанк
                for (int d = 0; d < decorCount; d++)
                {
                    GameObject decPrefab = _biome.decorPrefabs[(hash + d) % _biome.decorPrefabs.Length];
                    if (decPrefab == null) continue;
                    int subHash = HashChunk(cx + d * 17, cz - d * 31, _biomeSeedSalt);
                    Vector3 pos = center + ChunkOffset(subHash, 3.8f);
                    float yaw = ((subHash >> 6) % 360);
                    GameObject go = _pools.Get(decPrefab, pos, Quaternion.Euler(0f, yaw, 0f), transform);
                    rec.Props.Add(go);
                }
            }

            _activeChunks[key] = rec;
        }

        private void ReleaseChunk(long key)
        {
            if (!_activeChunks.TryGetValue(key, out ChunkRecord rec)) return;
            _activeChunks.Remove(key);

            if (rec.Explosives != null)
            {
                for (int i = 0; i < rec.Explosives.Count; i++)
                {
                    if (rec.Explosives[i] != null) rec.Explosives[i].DeactivateTarget();
                }
            }
            if (rec.Props != null)
            {
                for (int i = 0; i < rec.Props.Count; i++)
                {
                    if (rec.Props[i] != null) _pools.Release(rec.Props[i]);
                }
            }
            if (rec.TileObj != null) _pools.Release(rec.TileObj);
        }

        private static Vector3 ChunkOffset(int hash, float maxRadius)
        {
            float ox = (((hash >> 14) & 0xFF) / 255f * 2f - 1f) * maxRadius;
            float oz = (((hash >> 22) & 0xFF) / 255f * 2f - 1f) * maxRadius;
            return new Vector3(ox, 0f, oz);
        }

        private static int HashChunk(int x, int z, int salt)
        {
            unchecked
            {
                int h = x * 374761393 + z * 668265263 + salt * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return h ^ (h >> 16);
            }
        }

        private static long PackKey(int x, int z) => ((long)x << 32) | (uint)z;
        private static void UnpackKey(long key, out int x, out int z)
        {
            x = (int)(key >> 32);
            z = (int)key;
        }

        private static void ApplyLayerRecursive(GameObject root, int layer)
        {
            if (root == null || layer < 0) return;
            root.layer = layer;
            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                ApplyLayerRecursive(t.GetChild(i).gameObject, layer);
            }
        }
    }
}
