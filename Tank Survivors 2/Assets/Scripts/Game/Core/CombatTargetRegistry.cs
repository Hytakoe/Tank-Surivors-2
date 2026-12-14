using UnityEngine;

namespace Game.Core
{
    public interface ICombatTarget
    {
        int CombatTargetId { get; }
        bool IsTargetAlive { get; }
        Vector3 TargetPosition { get; }
        float TargetHitRadius { get; }
        void ApplyDamage(float amount, bool isCrit);
    }

    /// <summary>
    /// Фиксированный безмусорный реестр активных целей боя (враги, боссы, энергоядра, взрывные бочки).
    /// Связывает целочисленные ID в SpatialHashGridXZ с объектами без GetComponent и аллокаций.
    /// </summary>
    public static class CombatTargetRegistry
    {
        private const int Capacity = SpatialHashGridXZ.MaxCapacity;
        private static readonly ICombatTarget[] Slots = new ICombatTarget[Capacity];
        private static readonly int[] FreeStack = new int[Capacity];
        private static int _freeTop = -1;
        private static int _nextFreshId = 0;

        public static void ClearAll()
        {
            for (int i = 0; i < Capacity; i++) Slots[i] = null;
            _freeTop = -1;
            _nextFreshId = 0;
        }

        public static int Register(ICombatTarget target)
        {
            if (target == null) return -1;
            int id;
            if (_freeTop >= 0)
            {
                id = FreeStack[_freeTop--];
            }
            else
            {
                if (_nextFreshId >= Capacity) return -1;
                id = _nextFreshId++;
            }
            Slots[id] = target;
            return id;
        }

        public static void Unregister(int id)
        {
            if (id < 0 || id >= Capacity) return;
            if (Slots[id] != null)
            {
                Slots[id] = null;
                if (_freeTop + 1 < Capacity)
                {
                    FreeStack[++_freeTop] = id;
                }
            }
        }

        public static ICombatTarget Get(int id)
        {
            if (id < 0 || id >= Capacity) return null;
            return Slots[id];
        }
    }
}
