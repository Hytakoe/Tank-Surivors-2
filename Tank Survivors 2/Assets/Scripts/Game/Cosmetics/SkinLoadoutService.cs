using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Cosmetics
{
    public enum SecretCodeRedeemResult
    {
        Invalid = 0,
        Unlocked = 1,
        AlreadyUnlocked = 2
    }

    /// <summary>
    /// Управляет разблокированными, выбранными и предпросматриваемыми скинами танка,
    /// пользовательским цветом окраски и секретными кодами.
    /// Применяется к сборке танка через MaterialPropertyBlock и 3D-обвесы.
    /// </summary>
    public sealed class SkinLoadoutService
    {
        public const string DefaultSkinId = "skin_default";
        public const string DefaultCustomColorHex = "#00D8FF";

        private static readonly Color FallbackCustomColor = new Color(0f, 0.847f, 1f, 1f);
        private static readonly Color FallbackFrameAccentColor = new Color(0.055f, 0.647f, 0.914f, 1f);

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly List<TankSkinData> _visibleSkinsCache = new List<TankSkinData>(16);

        /// <summary>Фактически экипированный (сохранённый) скин игрока.</summary>
        public TankSkinData ActiveSkin { get; private set; }

        /// <summary>Сохранённый пользовательский цвет окраски.</summary>
        public Color CustomColor { get; private set; } = FallbackCustomColor;

        /// <summary>Активен ли режим предпросмотра в ангаре.</summary>
        public bool IsPreviewActive { get; private set; }

        /// <summary>Временный скин предпросмотра (не влияет на сейв).</summary>
        public TankSkinData PreviewSkin { get; private set; }

        /// <summary>Временный пользовательский цвет предпросмотра.</summary>
        public Color? PreviewCustomColor { get; private set; }

        /// <summary>Скин, который должен отображаться на 3D-подиуме ангара.</summary>
        public TankSkinData DisplayedSkin => IsPreviewActive && PreviewSkin != null ? PreviewSkin : ActiveSkin;

        /// <summary>Пользовательский цвет для 3D-подиума ангара.</summary>
        public Color DisplayedCustomColor => IsPreviewActive && PreviewCustomColor.HasValue ? PreviewCustomColor.Value : CustomColor;

        /// <summary>Последний скин, найденный при успешном или повторном вводе секретного кода.</summary>
        public TankSkinData LastRedeemedSkin { get; private set; }

        /// <summary>ID выбранной рамки строки лидерборда (секретный скин, или пустая строка).</summary>
        public string SelectedLeaderboardFrameId
        {
            get
            {
                if (YG2.saves == null || string.IsNullOrEmpty(YG2.saves.selectedLeaderboardFrameId))
                    return string.Empty;
                return YG2.saves.selectedLeaderboardFrameId;
            }
        }

        public SkinLoadoutService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
            RefreshFromSaves();
        }

        public void RefreshFromSaves()
        {
            string skinId = YG2.saves != null && !string.IsNullOrEmpty(YG2.saves.equippedSkinId)
                ? YG2.saves.equippedSkinId
                : DefaultSkinId;

            ActiveSkin = _catalog != null ? _catalog.FindSkin(skinId) : null;

            string hex = YG2.saves != null ? YG2.saves.customSkinColorHex : DefaultCustomColorHex;
            if (string.IsNullOrEmpty(hex) || !ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                parsed = FallbackCustomColor;
                if (YG2.saves != null) YG2.saves.customSkinColorHex = DefaultCustomColorHex;
            }
            parsed.a = 1f;
            CustomColor = parsed;

            if (YG2.saves != null)
            {
                if (YG2.saves.selectedLeaderboardFrameId == null)
                {
                    YG2.saves.selectedLeaderboardFrameId = string.Empty;
                }
                else if (!string.IsNullOrEmpty(YG2.saves.selectedLeaderboardFrameId))
                {
                    TankSkinData frameSkin = ResolveLeaderboardFrameSkin(YG2.saves.selectedLeaderboardFrameId);
                    if (frameSkin == null || !IsSkinOwned(frameSkin))
                    {
                        YG2.saves.selectedLeaderboardFrameId = string.Empty;
                    }
                }
            }
        }

        public bool IsSkinOwned(TankSkinData skin)
        {
            if (skin == null) return false;
            if (skin.unlockType == SkinUnlockType.DefaultFree) return true;
            if (YG2.saves == null) return false;
            if (YG2.saves.ownedSkinIds != null && YG2.saves.ownedSkinIds.Contains(skin.skinId))
                return true;
            if (skin.unlockType == SkinUnlockType.YanIAP &&
                !string.IsNullOrEmpty(skin.yandexProductId) &&
                YG2.saves.ownedPermanentProductIds != null &&
                YG2.saves.ownedPermanentProductIds.Contains(skin.yandexProductId))
                return true;
            return false;
        }

        public bool TryBuySkinWithScrap(TankSkinData skin)
        {
            if (skin == null || skin.unlockType != SkinUnlockType.Currency) return false;
            if (IsSkinOwned(skin)) return EquipSkin(skin);
            if (YG2.saves == null || YG2.saves.scrapBalance < skin.scrapCost) return false;

            YG2.saves.scrapBalance -= skin.scrapCost;
            UnlockSkinInternal(skin.skinId);
            ClearPreviewInternal();
            ActiveSkin = skin;
            YG2.saves.equippedSkinId = skin.skinId;
            EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            _platform?.SaveProgress(true);
            EventBus.Publish(new SkinChangedEvent { SkinId = skin.skinId });
            return true;
        }

        public void UnlockSkinFromRewardOrIap(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return;
            UnlockSkinInternal(skinId);
            AutoSelectFirstSecretFrameIfEmpty(skinId);
            TankSkinData skin = _catalog != null ? _catalog.FindSkinExact(skinId) : null;
            if (skin != null)
            {
                ClearPreviewInternal();
                ActiveSkin = skin;
                if (YG2.saves != null) YG2.saves.equippedSkinId = skin.skinId;
                _platform?.SaveProgress(true);
                EventBus.Publish(new SkinChangedEvent { SkinId = skin.skinId });
                return;
            }
            _platform?.SaveProgress(true);
        }

        public bool UnlockSkinFromReward(string skinId, bool equipImmediately = false, bool saveImmediately = true)
        {
            if (string.IsNullOrEmpty(skinId) || YG2.saves == null) return false;
            bool wasOwned = YG2.saves.ownedSkinIds != null && YG2.saves.ownedSkinIds.Contains(skinId);
            UnlockSkinInternal(skinId);
            AutoSelectFirstSecretFrameIfEmpty(skinId);

            TankSkinData skin = _catalog != null ? _catalog.FindSkinExact(skinId) : null;
            if (equipImmediately && skin != null)
            {
                ClearPreviewInternal();
                ActiveSkin = skin;
                YG2.saves.equippedSkinId = skin.skinId;
            }

            if (saveImmediately)
            {
                _platform?.SaveProgress(true);
            }

            EventBus.Publish(new SkinChangedEvent { SkinId = skin != null ? skin.skinId : skinId });
            return !wasOwned;
        }

        public bool EquipSkin(TankSkinData skin)
        {
            if (skin == null || !IsSkinOwned(skin)) return false;
            ClearPreviewInternal();
            ActiveSkin = skin;
            if (YG2.saves != null) YG2.saves.equippedSkinId = skin.skinId;
            _platform?.SaveProgress(true);
            EventBus.Publish(new SkinChangedEvent { SkinId = skin.skinId });
            return true;
        }

        public bool EquipSkinById(string skinId)
        {
            TankSkinData skin = _catalog != null ? _catalog.FindSkinExact(skinId) : null;
            return EquipSkin(skin);
        }

        public void SetCustomColor(Color color, bool saveNow = true)
        {
            color.a = 1f;
            CustomColor = color;
            if (YG2.saves != null)
            {
                YG2.saves.customSkinColorHex = "#" + ColorUtility.ToHtmlStringRGB(color);
            }

            if (saveNow)
            {
                _platform?.SaveProgress(true);
            }

            TankSkinData displayed = DisplayedSkin;
            EventBus.Publish(new SkinChangedEvent { SkinId = displayed != null ? displayed.skinId : DefaultSkinId });
        }

        public bool SetPreviewSkin(string skinId, Color? previewCustomColor = null)
        {
            TankSkinData target = _catalog != null ? _catalog.FindSkinExact(skinId) : null;
            if (target == null) return false;

            IsPreviewActive = true;
            PreviewSkin = target;
            if (previewCustomColor.HasValue)
            {
                Color c = previewCustomColor.Value;
                c.a = 1f;
                PreviewCustomColor = c;
            }
            else
            {
                PreviewCustomColor = null;
            }

            EventBus.Publish(new SkinChangedEvent { SkinId = target.skinId });
            return true;
        }

        public void ClearPreview()
        {
            if (!IsPreviewActive && PreviewSkin == null && !PreviewCustomColor.HasValue) return;
            ClearPreviewInternal();
            EventBus.Publish(new SkinChangedEvent { SkinId = ActiveSkin != null ? ActiveSkin.skinId : DefaultSkinId });
        }

        public SecretCodeRedeemResult TryRedeemSecretCode(string inputCode)
        {
            return TryRedeemSecretCode(inputCode, out _);
        }

        public SecretCodeRedeemResult TryRedeemSecretCode(string inputCode, out TankSkinData matchedSkin)
        {
            matchedSkin = null;
            LastRedeemedSkin = null;

            if (string.IsNullOrWhiteSpace(inputCode) || _catalog == null || _catalog.skins == null)
                return SecretCodeRedeemResult.Invalid;

            string trimmed = inputCode.Trim();
            List<TankSkinData> allSkins = _catalog.skins;
            for (int i = 0; i < allSkins.Count; i++)
            {
                TankSkinData skin = allSkins[i];
                if (skin == null || skin.unlockType != SkinUnlockType.SecretCode) continue;
                if (string.IsNullOrEmpty(skin.secretCode)) continue;

                if (string.Equals(trimmed, skin.secretCode.Trim(), StringComparison.Ordinal))
                {
                    matchedSkin = skin;
                    LastRedeemedSkin = skin;

                    if (IsSkinOwned(skin))
                    {
                        return SecretCodeRedeemResult.AlreadyUnlocked;
                    }

                    UnlockSkinInternal(skin.skinId);
                    AutoSelectFirstSecretFrameIfEmpty(skin.skinId);
                    _platform?.SaveProgress(true);
                    EventBus.Publish(new SecretCodeRedeemedEvent { Code = trimmed, SkinId = skin.skinId });
                    return SecretCodeRedeemResult.Unlocked;
                }
            }

            return SecretCodeRedeemResult.Invalid;
        }

        public IReadOnlyList<TankSkinData> GetAllSkins() => _catalog != null ? _catalog.skins : null;

        /// <summary>
        /// Возвращает список скинов, видимых в магазине/ангаре (скрывает hideUntilUnlocked, пока не открыты).
        /// </summary>
        public IReadOnlyList<TankSkinData> GetVisibleSkins()
        {
            GetVisibleSkins(_visibleSkinsCache);
            return _visibleSkinsCache;
        }

        /// <summary>
        /// Заполняет переданный буфер видимыми в магазине скинами без аллокаций.
        /// </summary>
        public void GetVisibleSkins(List<TankSkinData> buffer)
        {
            if (buffer == null) return;
            buffer.Clear();
            if (_catalog == null || _catalog.skins == null) return;

            List<TankSkinData> allSkins = _catalog.skins;
            for (int i = 0; i < allSkins.Count; i++)
            {
                TankSkinData skin = allSkins[i];
                if (skin == null) continue;
                if (skin.hideUntilUnlocked && !IsSkinOwned(skin)) continue;
                buffer.Add(skin);
            }
        }

        /// <summary>Динамически определяет, является ли скин секретным (даёт цветную рамку лидерборда).</summary>
        public static bool IsSecretSkin(TankSkinData skin)
        {
            return skin != null && skin.unlockType == SkinUnlockType.SecretCode;
        }

        /// <summary>Возвращает основной яркий акцентный цвет секретного скина для рамки строки лидерборда.</summary>
        public static Color GetFrameAccentColor(TankSkinData skin)
        {
            if (skin == null) return FallbackFrameAccentColor;

            if (IsDistinctAccent(skin.secondaryAccentColor))
            {
                Color c = skin.secondaryAccentColor;
                c.a = 1f;
                return c;
            }
            if (IsDistinctAccent(skin.baseTintColor))
            {
                Color c = skin.baseTintColor;
                c.a = 1f;
                return c;
            }
            if (IsDistinctAccent(skin.primaryArmorTint))
            {
                Color c = skin.primaryArmorTint;
                c.a = 1f;
                return c;
            }

            if (skin.secondaryAccentColor.a > 0.01f)
            {
                Color c = skin.secondaryAccentColor;
                c.a = 1f;
                return c;
            }
            return FallbackFrameAccentColor;
        }

        private static bool IsDistinctAccent(Color color)
        {
            if (color.a <= 0.01f) return false;
            Color.RGBToHSV(color, out _, out float s, out float v);
            return s >= 0.18f && v >= 0.25f;
        }

        /// <summary>Находит секретный скин по ID рамки (используется и для чужих строк лидерборда).</summary>
        public TankSkinData ResolveLeaderboardFrameSkin(string frameId)
        {
            if (string.IsNullOrEmpty(frameId) || _catalog == null) return null;
            TankSkinData skin = _catalog.FindSkinExact(frameId);
            return IsSecretSkin(skin) ? skin : null;
        }

        /// <summary>
        /// Возвращает эффективный ID рамки лидерборда:
        /// секретные рамки за промокоды имеют высший приоритет и не перезаписываются;
        /// во всех остальных случаях при открытой рамке Пропуска Командира возвращается её ID.
        /// </summary>
        public string GetEffectiveLeaderboardFrameId(string explicitFrameId, bool hasPassFrame)
        {
            if (!string.IsNullOrEmpty(explicitFrameId))
            {
                if (ResolveLeaderboardFrameSkin(explicitFrameId) != null)
                {
                    return explicitFrameId;
                }
                if (Game.Meta.CommanderPassService.IsPassFrameId(explicitFrameId))
                {
                    return Game.Meta.CommanderPassService.CommanderPassFrameId;
                }
            }
            return hasPassFrame ? Game.Meta.CommanderPassService.CommanderPassFrameId : string.Empty;
        }

        /// <summary>Заполняет буфер всеми секретными скинами каталога без аллокаций.</summary>
        public void GetAllSecretFrameSkins(List<TankSkinData> buffer)
        {
            if (buffer == null) return;
            buffer.Clear();
            if (_catalog == null || _catalog.skins == null) return;

            List<TankSkinData> allSkins = _catalog.skins;
            for (int i = 0; i < allSkins.Count; i++)
            {
                TankSkinData skin = allSkins[i];
                if (IsSecretSkin(skin)) buffer.Add(skin);
            }
        }

        /// <summary>Заполняет буфер открытыми игроком секретными скинами-рамками без аллокаций.</summary>
        public void GetUnlockedSecretFrameSkins(List<TankSkinData> buffer)
        {
            if (buffer == null) return;
            buffer.Clear();
            if (_catalog == null || _catalog.skins == null) return;

            List<TankSkinData> allSkins = _catalog.skins;
            for (int i = 0; i < allSkins.Count; i++)
            {
                TankSkinData skin = allSkins[i];
                if (IsSecretSkin(skin) && IsSkinOwned(skin)) buffer.Add(skin);
            }
        }

        /// <summary>Выбирает рамку строки лидерборда ("" = без рамки) и мгновенно сохраняет прогресс.</summary>
        public bool EquipLeaderboardFrame(string skinId, bool saveImmediately = true)
        {
            if (YG2.saves == null) return false;
            string normalized = string.IsNullOrEmpty(skinId) ? string.Empty : skinId.Trim();

            if (!string.IsNullOrEmpty(normalized))
            {
                TankSkinData skin = ResolveLeaderboardFrameSkin(normalized);
                if (skin == null || !IsSkinOwned(skin)) return false;
                normalized = skin.skinId;
            }

            if (string.Equals(YG2.saves.selectedLeaderboardFrameId, normalized, StringComparison.Ordinal))
            {
                return true;
            }

            YG2.saves.selectedLeaderboardFrameId = normalized;
            if (saveImmediately)
            {
                _platform?.SaveProgress(true);
            }
            EventBus.Publish(new LeaderboardFrameChangedEvent { FrameId = normalized });
            return true;
        }

        private void AutoSelectFirstSecretFrameIfEmpty(string skinId)
        {
            if (YG2.saves == null || string.IsNullOrEmpty(skinId)) return;
            if (!string.IsNullOrEmpty(YG2.saves.selectedLeaderboardFrameId)) return;

            TankSkinData skin = ResolveLeaderboardFrameSkin(skinId);
            if (skin == null) return;

            YG2.saves.selectedLeaderboardFrameId = skin.skinId;
            EventBus.Publish(new LeaderboardFrameChangedEvent { FrameId = skin.skinId });
        }

        private void ClearPreviewInternal()
        {
            IsPreviewActive = false;
            PreviewSkin = null;
            PreviewCustomColor = null;
        }

        public bool EnsureSkinUnlockedWithoutEquip(string skinId, bool saveImmediately = true)
        {
            if (string.IsNullOrEmpty(skinId) || YG2.saves == null) return false;
            if (YG2.saves.ownedSkinIds == null) YG2.saves.ownedSkinIds = new List<string>();
            if (YG2.saves.ownedSkinIds.Contains(skinId)) return false;
            YG2.saves.ownedSkinIds.Add(skinId);
            if (saveImmediately) _platform?.SaveProgress(true);
            return true;
        }

#if UNITY_EDITOR
        public void ResetSkinOwnershipForTest(string skinId, string productId)
        {
            if (YG2.saves != null)
            {
                if (!string.IsNullOrEmpty(skinId) && YG2.saves.ownedSkinIds != null)
                    YG2.saves.ownedSkinIds.Remove(skinId);
                if (!string.IsNullOrEmpty(productId) && YG2.saves.ownedPermanentProductIds != null)
                    YG2.saves.ownedPermanentProductIds.Remove(productId);
                if (!string.IsNullOrEmpty(skinId) && string.Equals(YG2.saves.equippedSkinId, skinId, StringComparison.Ordinal))
                {
                    YG2.saves.equippedSkinId = DefaultSkinId;
                    ActiveSkin = _catalog != null ? _catalog.FindSkin(DefaultSkinId) : null;
                }
            }
            ClearPreviewInternal();
            _platform?.SaveProgress(true);
            EventBus.Publish(new SkinChangedEvent { SkinId = ActiveSkin != null ? ActiveSkin.skinId : DefaultSkinId });
        }
#endif

        private static void UnlockSkinInternal(string skinId)
        {
            if (YG2.saves == null || string.IsNullOrEmpty(skinId)) return;
            if (YG2.saves.ownedSkinIds == null) YG2.saves.ownedSkinIds = new List<string>();
            if (!YG2.saves.ownedSkinIds.Contains(skinId))
                YG2.saves.ownedSkinIds.Add(skinId);
        }
    }
}
