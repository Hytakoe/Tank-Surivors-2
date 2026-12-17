using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using YG;

namespace Game.Cosmetics
{
    /// <summary>
    /// Управляет разблокированными и выбранными скинами танка.
    /// Применяется к сборке танка через MaterialPropertyBlock (0 доп. Draw Calls).
    /// </summary>
    public sealed class SkinLoadoutService
    {
        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;

        public TankSkinData ActiveSkin { get; private set; }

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
                : "skin_default";
            ActiveSkin = _catalog != null ? _catalog.FindSkin(skinId) : null;
        }

        public bool IsSkinOwned(TankSkinData skin)
        {
            if (skin == null) return false;
            if (skin.unlockType == SkinUnlockType.DefaultFree) return true;
            if (YG2.saves == null || YG2.saves.ownedSkinIds == null) return false;
            return YG2.saves.ownedSkinIds.Contains(skin.skinId);
        }

        public bool TryBuySkinWithScrap(TankSkinData skin)
        {
            if (skin == null || skin.unlockType != SkinUnlockType.ScrapCurrency) return false;
            if (IsSkinOwned(skin)) return EquipSkin(skin);
            if (YG2.saves == null || YG2.saves.scrapBalance < skin.scrapCost) return false;

            YG2.saves.scrapBalance -= skin.scrapCost;
            UnlockSkinInternal(skin.skinId);
            EquipSkin(skin);
            EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            _platform?.SaveProgress(true);
            return true;
        }

        public void UnlockSkinFromRewardOrIap(string skinId)
        {
            UnlockSkinInternal(skinId);
            TankSkinData skin = _catalog != null ? _catalog.FindSkin(skinId) : null;
            if (skin != null) EquipSkin(skin);
            _platform?.SaveProgress(true);
        }

        public bool EquipSkin(TankSkinData skin)
        {
            if (skin == null || !IsSkinOwned(skin)) return false;
            ActiveSkin = skin;
            if (YG2.saves != null) YG2.saves.equippedSkinId = skin.skinId;
            _platform?.SaveProgress(true);
            EventBus.Publish(new SkinChangedEvent { SkinId = skin.skinId });
            return true;
        }

        public IReadOnlyList<TankSkinData> GetAllSkins() => _catalog != null ? _catalog.skins : null;

        private static void UnlockSkinInternal(string skinId)
        {
            if (YG2.saves == null) return;
            if (YG2.saves.ownedSkinIds == null) YG2.saves.ownedSkinIds = new List<string>();
            if (!YG2.saves.ownedSkinIds.Contains(skinId))
                YG2.saves.ownedSkinIds.Add(skinId);
        }
    }
}
