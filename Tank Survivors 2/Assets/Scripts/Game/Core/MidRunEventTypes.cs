using UnityEngine;

namespace Game.Core
{
    public enum MidRunEventType : byte
    {
        None = 0,
        DropZone = 1,
        LootCourier = 2,
        OverloadTerminal = 3
    }

    public enum MidRunEventPhase : byte
    {
        Inactive = 0,
        /// <summary>Зона сброса активна и ждёт удержания 8с (или истечения 35с).</summary>
        DropZoneActive = 1,
        /// <summary>Золотой Дрон-курьер на арене и убегает (18с).</summary>
        CourierActive = 2,
        /// <summary>Терминал перегрузки ждёт добровольной активации (25с).</summary>
        OverloadWaiting = 3,
        /// <summary>Перегрузка активна: x1.45 спавн, +5 макс. врагов (<=45), +15% скорость, x2 XP (25с).</summary>
        OverloadRunning = 4
    }

    public enum MidRunEventAlertKind : byte
    {
        None = 0,
        DropZoneSpawn = 1,
        CourierSpawn = 2,
        OverloadSpawn = 3,
        OverloadStarted = 4
    }

    /// <summary>
    /// Лёгкий снимок состояния активного события для Zero-Allocation HUD и указателя на краю экрана.
    /// </summary>
    public struct MidRunEventHudSnapshot
    {
        public bool IsActive;
        public MidRunEventType EventType;
        public MidRunEventPhase Phase;
        public Vector3 WorldPosition;
        public bool PlayerInsideZone;
        /// <summary>Прогресс 0..1 для полосы в HUD (захват, HP курьера, активация или оставшееся время перегрузки).</summary>
        public float Progress01;
        /// <summary>Процент 0..100 (целое значение) для обновления текста только при изменении.</summary>
        public int PercentInt;
        /// <summary>Оставшееся время в целых секундах (ceil) для обновления текста только при смене секунды.</summary>
        public int RemainingSecondsInt;
        /// <summary>Акцентный цвет события для рамки HUD, полосы и экранной стрелки.</summary>
        public Color AccentColor;
        /// <summary>Монотонный счётчик яркого баннера-предупреждения (меняется при спавне / запуске перегрузки).</summary>
        public int AlertSequence;
        public MidRunEventAlertKind AlertKind;
        public bool RewardIsEpicPlus;
        public bool RewardIsHighTierShards;
        public bool RewardDronesUnlocked;
        public bool RewardIsStockTank;
        public bool RewardNoRepairs;
    }

    public static class MidRunEventPalette
    {
        public static readonly Color DropZonePrimary = new Color(0.14f, 0.88f, 1.00f, 1.0f);
        public static readonly Color DropZoneHold = new Color(0.18f, 0.96f, 0.56f, 1.0f);
        public static readonly Color CourierGold = new Color(1.00f, 0.80f, 0.14f, 1.0f);
        public static readonly Color OverloadOrange = new Color(1.00f, 0.40f, 0.12f, 1.0f);
        public static readonly Color OverloadCritical = new Color(1.00f, 0.18f, 0.22f, 1.0f);

        public static Color GetAccent(MidRunEventType type, MidRunEventPhase phase, bool insideZone)
        {
            switch (type)
            {
                case MidRunEventType.DropZone:
                    return insideZone ? DropZoneHold : DropZonePrimary;
                case MidRunEventType.LootCourier:
                    return CourierGold;
                case MidRunEventType.OverloadTerminal:
                    return phase == MidRunEventPhase.OverloadRunning ? OverloadCritical : OverloadOrange;
                default:
                    return DropZonePrimary;
            }
        }
    }
}
