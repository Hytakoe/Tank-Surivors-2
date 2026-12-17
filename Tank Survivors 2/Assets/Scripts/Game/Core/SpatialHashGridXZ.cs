using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Быстрая безмусорная пространственная хеш-сетка в плоскости XZ для 150–200+ врагов и снарядов.
    /// Полностью устраняет аллокации ToArray()/new List и O(N^2) перебор.
    /// </summary>
    public sealed class SpatialHashGridXZ
    {
        public const int MaxCapacity = 2048;
        private const int TableSize = 4096;
        private const int TableMask = TableSize - 1;

        private readonly float _invCellSize;
        private readonly int[] _cellHeads = new int[TableSize];
        private readonly int[] _nextIndex = new int[MaxCapacity];
        private readonly float[] _posX = new float[MaxCapacity];
        private readonly float[] _posZ = new float[MaxCapacity];
        private readonly float[] _radii = new float[MaxCapacity];
        private readonly int[] _externalIds = new int[MaxCapacity];

        private int _count;

        public SpatialHashGridXZ(float cellSize = 4f)
        {
            _invCellSize = 1f / Mathf.Max(0.5f, cellSize);
            Clear();
        }

        public int Count => _count;

        public void Clear()
        {
            _count = 0;
            Array.Fill(_cellHeads, -1);
        }

        public int Insert(int externalId, float x, float z, float radius)
        {
            if (_count >= MaxCapacity) return -1;
            int idx = _count++;
            _externalIds[idx] = externalId;
            _posX[idx] = x;
            _posZ[idx] = z;
            _radii[idx] = radius;

            int cx = Mathf.FloorToInt(x * _invCellSize);
            int cz = Mathf.FloorToInt(z * _invCellSize);
            int hash = Hash(cx, cz);

            _nextIndex[idx] = _cellHeads[hash];
            _cellHeads[hash] = idx;
            return idx;
        }

        public int QueryRadiusNonAlloc(float x, float z, float radius, int[] outExternalIds)
        {
            if (outExternalIds == null || outExternalIds.Length == 0) return 0;

            float searchSpan = radius + 2.5f;
            int minX = Mathf.FloorToInt((x - searchSpan) * _invCellSize);
            int maxX = Mathf.FloorToInt((x + searchSpan) * _invCellSize);
            int minZ = Mathf.FloorToInt((z - searchSpan) * _invCellSize);
            int maxZ = Mathf.FloorToInt((z + searchSpan) * _invCellSize);

            int written = 0;
            int cap = outExternalIds.Length;

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    int idx = _cellHeads[Hash(cx, cz)];
                    while (idx != -1)
                    {
                        float dx = _posX[idx] - x;
                        float dz = _posZ[idx] - z;
                        float rSum = radius + _radii[idx];
                        if (dx * dx + dz * dz <= rSum * rSum)
                        {
                            outExternalIds[written++] = _externalIds[idx];
                            if (written >= cap) return written;
                        }
                        idx = _nextIndex[idx];
                    }
                }
            }
            return written;
        }

        public bool TryFindNearest(float x, float z, float maxRange, out int nearestExternalId, out Vector3 nearestPos)
        {
            nearestExternalId = -1;
            nearestPos = Vector3.zero;
            if (_count == 0) return false;

            int minX = Mathf.FloorToInt((x - maxRange) * _invCellSize);
            int maxX = Mathf.FloorToInt((x + maxRange) * _invCellSize);
            int minZ = Mathf.FloorToInt((z - maxRange) * _invCellSize);
            int maxZ = Mathf.FloorToInt((z + maxRange) * _invCellSize);

            float bestSq = maxRange * maxRange;
            bool found = false;

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    int idx = _cellHeads[Hash(cx, cz)];
                    while (idx != -1)
                    {
                        float dx = _posX[idx] - x;
                        float dz = _posZ[idx] - z;
                        float sq = dx * dx + dz * dz;
                        if (sq < bestSq)
                        {
                            bestSq = sq;
                            nearestExternalId = _externalIds[idx];
                            nearestPos.x = _posX[idx];
                            nearestPos.y = 0f;
                            nearestPos.z = _posZ[idx];
                            found = true;
                        }
                        idx = _nextIndex[idx];
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// Находит до <paramref name="maxCandidates"/> ближайших целей в радиусе <paramref name="maxRange"/>,
        /// отсортированных по возрастанию квадрата расстояния в XZ (0 аллокаций).
        /// </summary>
        public int FindNearestCandidatesNonAlloc(float x, float z, float maxRange, int[] outExternalIds, float[] outDistSq, int maxCandidates)
        {
            if (_count == 0 || outExternalIds == null || outDistSq == null) return 0;
            int cap = Mathf.Min(maxCandidates, Mathf.Min(outExternalIds.Length, outDistSq.Length));
            if (cap <= 0) return 0;

            int minX = Mathf.FloorToInt((x - maxRange) * _invCellSize);
            int maxX = Mathf.FloorToInt((x + maxRange) * _invCellSize);
            int minZ = Mathf.FloorToInt((z - maxRange) * _invCellSize);
            int maxZ = Mathf.FloorToInt((z + maxRange) * _invCellSize);

            float maxSq = maxRange * maxRange;
            int written = 0;

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    int idx = _cellHeads[Hash(cx, cz)];
                    while (idx != -1)
                    {
                        float dx = _posX[idx] - x;
                        float dz = _posZ[idx] - z;
                        float sq = dx * dx + dz * dz;
                        if (sq <= maxSq && (written < cap || sq < outDistSq[written - 1]))
                        {
                            int insertAt = written < cap ? written++ : cap - 1;
                            while (insertAt > 0 && sq < outDistSq[insertAt - 1])
                            {
                                outDistSq[insertAt] = outDistSq[insertAt - 1];
                                outExternalIds[insertAt] = outExternalIds[insertAt - 1];
                                insertAt--;
                            }
                            outDistSq[insertAt] = sq;
                            outExternalIds[insertAt] = _externalIds[idx];
                        }
                        idx = _nextIndex[idx];
                    }
                }
            }
            return written;
        }

        public Vector3 ComputeSeparation(int selfExternalId, float x, float z, float selfRadius)
        {
            int minX = Mathf.FloorToInt((x - selfRadius * 2.5f) * _invCellSize);
            int maxX = Mathf.FloorToInt((x + selfRadius * 2.5f) * _invCellSize);
            int minZ = Mathf.FloorToInt((z - selfRadius * 2.5f) * _invCellSize);
            int maxZ = Mathf.FloorToInt((z + selfRadius * 2.5f) * _invCellSize);

            Vector3 push = Vector3.zero;
            int checkedCount = 0;

            for (int cz = minZ; cz <= maxZ; cz++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    int idx = _cellHeads[Hash(cx, cz)];
                    while (idx != -1)
                    {
                        if (_externalIds[idx] != selfExternalId)
                        {
                            float dx = x - _posX[idx];
                            float dz = z - _posZ[idx];
                            float minDist = selfRadius + _radii[idx];
                            float sq = dx * dx + dz * dz;
                            if (sq < minDist * minDist && sq > 0.0001f)
                            {
                                float dist = Mathf.Sqrt(sq);
                                float strength = (minDist - dist) / minDist;
                                push.x += (dx / dist) * strength;
                                push.z += (dz / dist) * strength;
                                checkedCount++;
                                if (checkedCount >= 10) return push;
                            }
                        }
                        idx = _nextIndex[idx];
                    }
                }
            }
            return push;
        }

        private static int Hash(int cx, int cz)
        {
            unchecked
            {
                int h = cx * 73856093 ^ cz * 19349663;
                return h & TableMask;
            }
        }
    }
}
