using System;
using UnityEngine;

namespace Game.Platform
{
    /// <summary>
    /// Компактный расширяемый JSON-кодер/декодер поля extraData лидерборда YG2.
    /// Формат v1: {"v":1,"t":"title_titan_slayer"}
    /// JsonUtility игнорирует неизвестные поля, поэтому добавление 3D-сборки танка на Этапе 5
    /// сохранит полную обратную совместимость со старыми записями.
    /// </summary>
    public static class LeaderboardExtraDataHelper
    {
        public const int CurrentVersion = 1;

        [Serializable]
        private struct ExtraDataPayload
        {
            public int v;
            public string t;
        }

        public static string Encode(string equippedTitleId)
        {
            string safeTitle = string.IsNullOrEmpty(equippedTitleId) ? string.Empty : equippedTitleId.Trim();
            var payload = new ExtraDataPayload
            {
                v = CurrentVersion,
                t = safeTitle
            };
            return JsonUtility.ToJson(payload);
        }

        public static bool TryParseTitleId(string extraData, out string titleId)
        {
            titleId = string.Empty;
            if (string.IsNullOrEmpty(extraData)) return false;

            int start = 0;
            int end = extraData.Length - 1;
            while (start <= end && char.IsWhiteSpace(extraData[start])) start++;
            while (end >= start && char.IsWhiteSpace(extraData[end])) end--;
            if (start >= end || extraData[start] != '{' || extraData[end] != '}') return false;

            try
            {
                string json = (start == 0 && end == extraData.Length - 1)
                    ? extraData
                    : extraData.Substring(start, end - start + 1);
                ExtraDataPayload payload = JsonUtility.FromJson<ExtraDataPayload>(json);
                if (!string.IsNullOrEmpty(payload.t))
                {
                    titleId = payload.t;
                    return true;
                }
            }
            catch
            {
                // Некорректный или устаревший формат extraData безопасно игнорируется
            }

            return false;
        }
    }
}
