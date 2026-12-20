using System;
using System.Text;
using UnityEngine;

namespace Game.Platform
{
    /// <summary>
    /// Разобранные данные сборки забега и оформления из extraData лидерборда.
    /// Безопасно поддерживает формат v2 (полная сборка), v1 (только звание) и пустой fallback.
    /// </summary>
    public struct LeaderboardBuildData
    {
        public int Version;
        public bool HasBuild;
        public string TitleId;
        public string FrameId;
        public string SkinId;
        public string CustomColorHex;
        public string DroneId;
        public string HullId;
        public int HullRarity;
        public string TurretId;
        public int TurretRarity;
        public string WeaponId;
        public int WeaponRarity;

        public bool HasCustomColor => !string.IsNullOrEmpty(CustomColorHex);
    }

    /// <summary>
    /// Компактный расширяемый JSON-кодер/декодер поля extraData лидерборда YG2.
    /// Формат v2 (строго JsonUtility-совместимый, плоские поля, &lt;= 220 байт UTF-8):
    /// {"v":2,"t":"...","f":"...","sk":"...","col":"FF44AA","dr":"...","h":"...","hr":4,"tu":"...","tur":3,"w":"...","wr":5}
    /// Полная обратная совместимость с форматом v1 ({"v":1,"t":"..."}) и битыми/пустыми строками.
    /// </summary>
    public static class LeaderboardExtraDataHelper
    {
        public const int LegacyVersion = 1;
        public const int CurrentVersion = 2;
        public const string MainLeaderboardName = "score";
        public const int MaxExtraDataBytes = 220;

        [Serializable]
        private struct ExtraDataV1Payload
        {
            public int v;
            public string t;
        }

        [Serializable]
        private struct ExtraDataV2Payload
        {
            public int v;
            public string t;
            public string f;
            public string sk;
            public string col;
            public string dr;
            public string h;
            public int hr;
            public string tu;
            public int tur;
            public string w;
            public int wr;
        }

        /// <summary>Обратно совместимое кодирование только звания (без сборки).</summary>
        public static string Encode(string equippedTitleId)
        {
            string safeTitle = Sanitize(equippedTitleId);
            var payload = new ExtraDataV1Payload
            {
                v = LegacyVersion,
                t = safeTitle
            };
            string json = JsonUtility.ToJson(payload);
            if (Encoding.UTF8.GetByteCount(json) > MaxExtraDataBytes)
            {
                payload.t = string.Empty;
                json = JsonUtility.ToJson(payload);
            }
            return json;
        }

        /// <summary>Кодирование полного снимка забега v2 в компактный JSON (&lt;= 220 байт UTF-8).</summary>
        public static string Encode(in LeaderboardBuildData data)
        {
            var payload = new ExtraDataV2Payload
            {
                v = CurrentVersion,
                t = Sanitize(data.TitleId),
                f = Sanitize(data.FrameId),
                sk = Sanitize(data.SkinId),
                col = NormalizeHexColor(data.CustomColorHex),
                dr = Sanitize(data.DroneId),
                h = Sanitize(data.HullId),
                hr = ClampRarity(data.HullRarity),
                tu = Sanitize(data.TurretId),
                tur = ClampRarity(data.TurretRarity),
                w = Sanitize(data.WeaponId),
                wr = ClampRarity(data.WeaponRarity)
            };

            string json = JsonUtility.ToJson(payload);
            if (Encoding.UTF8.GetByteCount(json) <= MaxExtraDataBytes) return json;

            // Прогрессивное усечение второстепенных полей, чтобы гарантированно уложиться в лимит Яндекс Игр
            if (!string.IsNullOrEmpty(payload.col))
            {
                payload.col = string.Empty;
                json = JsonUtility.ToJson(payload);
                if (Encoding.UTF8.GetByteCount(json) <= MaxExtraDataBytes) return json;
            }

            if (!string.IsNullOrEmpty(payload.dr))
            {
                payload.dr = string.Empty;
                json = JsonUtility.ToJson(payload);
                if (Encoding.UTF8.GetByteCount(json) <= MaxExtraDataBytes) return json;
            }

            if (!string.IsNullOrEmpty(payload.f))
            {
                payload.f = string.Empty;
                json = JsonUtility.ToJson(payload);
                if (Encoding.UTF8.GetByteCount(json) <= MaxExtraDataBytes) return json;
            }

            if (!string.IsNullOrEmpty(payload.t))
            {
                payload.t = string.Empty;
                json = JsonUtility.ToJson(payload);
                if (Encoding.UTF8.GetByteCount(json) <= MaxExtraDataBytes) return json;
            }

            return Encode(data.TitleId);
        }

        public static bool TryParse(string extraData, out LeaderboardBuildData result)
        {
            result = default;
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

                ExtraDataV2Payload payload = JsonUtility.FromJson<ExtraDataV2Payload>(json);
                int version = payload.v;

                string title = Sanitize(payload.t);
                string frame = Sanitize(payload.f);

                if (version >= CurrentVersion)
                {
                    string hull = Sanitize(payload.h);
                    string turret = Sanitize(payload.tu);
                    string weapon = Sanitize(payload.w);
                    bool hasBuild = !string.IsNullOrEmpty(hull) || !string.IsNullOrEmpty(turret) || !string.IsNullOrEmpty(weapon);

                    result = new LeaderboardBuildData
                    {
                        Version = version,
                        HasBuild = hasBuild,
                        TitleId = title,
                        FrameId = frame,
                        SkinId = Sanitize(payload.sk),
                        CustomColorHex = NormalizeHexColor(payload.col),
                        DroneId = Sanitize(payload.dr),
                        HullId = hull,
                        HullRarity = ClampRarity(payload.hr),
                        TurretId = turret,
                        TurretRarity = ClampRarity(payload.tur),
                        WeaponId = weapon,
                        WeaponRarity = ClampRarity(payload.wr)
                    };
                    return true;
                }

                // Старый формат v1 (или JSON без явной версии, но с полем t)
                if (version == LegacyVersion || !string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(frame))
                {
                    result = new LeaderboardBuildData
                    {
                        Version = version > 0 ? version : LegacyVersion,
                        HasBuild = false,
                        TitleId = title,
                        FrameId = frame,
                        SkinId = string.Empty,
                        CustomColorHex = string.Empty,
                        DroneId = string.Empty,
                        HullId = string.Empty,
                        TurretId = string.Empty,
                        WeaponId = string.Empty
                    };
                    return true;
                }
            }
            catch
            {
                // Некорректный или битый формат extraData безопасно игнорируется
            }

            return false;
        }

        public static bool TryParseTitleId(string extraData, out string titleId)
        {
            if (TryParse(extraData, out LeaderboardBuildData data) && !string.IsNullOrEmpty(data.TitleId))
            {
                titleId = data.TitleId;
                return true;
            }
            titleId = string.Empty;
            return false;
        }

        public static string NormalizeHexColor(string rawHex)
        {
            if (string.IsNullOrEmpty(rawHex)) return string.Empty;
            string trimmed = rawHex.Trim();
            if (trimmed.StartsWith("#", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(1);
            }
            if (trimmed.Length != 6) return string.Empty;

            for (int i = 0; i < 6; i++)
            {
                char c = trimmed[i];
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex) return string.Empty;
            }

            return trimmed.ToUpperInvariant();
        }

        public static bool TryParseHexColor(string hex, out Color color)
        {
            color = Color.white;
            string normalized = NormalizeHexColor(hex);
            if (string.IsNullOrEmpty(normalized)) return false;
            if (ColorUtility.TryParseHtmlString("#" + normalized, out Color parsed))
            {
                parsed.a = 1f;
                color = parsed;
                return true;
            }
            return false;
        }

        private static string Sanitize(string s)
        {
            return string.IsNullOrEmpty(s) ? string.Empty : s.Trim();
        }

        private static int ClampRarity(int r)
        {
            if (r < 0) return 0;
            if (r > 5) return 5;
            return r;
        }
    }
}
