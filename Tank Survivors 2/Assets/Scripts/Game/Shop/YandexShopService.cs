using System;
using System.Collections.Generic;
using Game.Core;
using Game.Cosmetics;
using Game.Data;
using Game.Meta;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Shop
{
    public struct ShopItemViewModel
    {
        public ShopProductData Product;
        public CatalogProductInfo SdkInfo;
        public bool IsOwnedPermanent;
        public Sprite CurrencySprite;
    }

    /// <summary>
    /// Сервис магазина инап-покупок за валюту Яндекса (Ян).
    /// Строго соблюдает пп. 1.13.1–1.13.6 и 1.6.3.4 требований Яндекс Игр.
    /// </summary>
    public sealed class YandexShopService
    {
        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _hangar;
        private readonly SkinLoadoutService _skins;
        private readonly List<ShopItemViewModel> _items = new List<ShopItemViewModel>(8);

        public bool IsShopAvailable { get; private set; }
        public IReadOnlyList<ShopItemViewModel> VisibleItems => _items;

        public event Action OnShopCatalogRefreshed;

        public YandexShopService(
            GameCatalogDatabase catalog,
            IPlatformService platform,
            HangarUpgradeService hangar,
            SkinLoadoutService skins)
        {
            _catalog = catalog;
            _platform = platform;
            _hangar = hangar;
            _skins = skins;
        }

        public void SyncAndConsumeAtStartup()
        {
            if (_platform == null) return;
            _platform.RefreshCatalogAndConsumePending(OnSdkCatalogReceived, GrantRewardByProductId);
        }

        private void OnSdkCatalogReceived(IReadOnlyList<CatalogProductInfo> sdkProducts)
        {
            _items.Clear();

            if (_platform.IsTV || _catalog == null || _catalog.shopProducts == null)
            {
                IsShopAvailable = false;
                OnShopCatalogRefreshed?.Invoke();
                return;
            }

            // п. 1.13.6: если в Консоли активны инапы, показываем строго те товары, которые пришли из SDK.
            // В Unity Editor без импортированного Payments_yg показываем тестовую витрину с пометкой.
            for (int i = 0; i < sdkProducts.Count; i++)
            {
                CatalogProductInfo sdkItem = sdkProducts[i];
                ShopProductData localDef = FindProductDef(sdkItem.Id);
                if (localDef == null) continue;

                int itemIndex = _items.Count;
                _items.Add(new ShopItemViewModel
                {
                    Product = localDef,
                    SdkInfo = sdkItem,
                    IsOwnedPermanent = !localDef.isConsumable && IsPermanentOwned(localDef),
                    CurrencySprite = null
                });

                if (!string.IsNullOrEmpty(sdkItem.CurrencyImageUrl))
                {
                    _platform.LoadCurrencySprite(sdkItem.CurrencyImageUrl, sp =>
                    {
                        if (sp != null && itemIndex < _items.Count)
                        {
                            var vm = _items[itemIndex];
                            vm.CurrencySprite = sp;
                            _items[itemIndex] = vm;
                            OnShopCatalogRefreshed?.Invoke();
                        }
                    });
                }
            }

#if UNITY_EDITOR && !Payments_yg
            if (_items.Count == 0)
            {
                for (int i = 0; i < _catalog.shopProducts.Count; i++)
                {
                    ShopProductData localDef = _catalog.shopProducts[i];
                    if (localDef == null) continue;
                    _items.Add(new ShopItemViewModel
                    {
                        Product = localDef,
                        SdkInfo = new CatalogProductInfo
                        {
                            Id = localDef.yandexPurchaseId,
                            Title = localDef.fallbackTitle.Get(),
                            Description = localDef.fallbackDescription.Get(),
                            PriceText = localDef.editorMockPrice,
                            CurrencyCode = "YAN",
                            IsAvailableInConsole = true,
                            IsConsumable = localDef.isConsumable
                        },
                        IsOwnedPermanent = !localDef.isConsumable && IsPermanentOwned(localDef),
                        CurrencySprite = null
                    });
                }
            }
#endif

            IsShopAvailable = _items.Count > 0;
            OnShopCatalogRefreshed?.Invoke();
        }

        public void Purchase(string productId)
        {
            if (_platform == null || string.IsNullOrEmpty(productId)) return;

#if UNITY_EDITOR && !Payments_yg
            GrantRewardByProductId(productId);
            _platform.SaveProgress(true);
            RefreshOwnedFlags();
            EventBus.Publish(new ToastEvent { Message = LocalizationService.T("toast_purchase_ok"), AccentColor = new Color(1f, 0.78f, 0.2f) });
            return;
#else
            _platform.BuyProduct(
                productId,
                id =>
                {
                    RefreshOwnedFlags();
                    EventBus.Publish(new ToastEvent { Message = LocalizationService.T("toast_purchase_ok"), AccentColor = new Color(1f, 0.78f, 0.2f) });
                },
                _ =>
                {
                    EventBus.Publish(new ToastEvent { Message = LocalizationService.T("toast_purchase_fail"), AccentColor = new Color(1f, 0.45f, 0.45f) });
                });
#endif
        }

        public void GrantRewardByProductId(string productId)
        {
            ShopProductData def = FindProductDef(productId);
            if (def == null || YG2.saves == null) return;

            if (!def.isConsumable && IsPermanentOwned(def)) return;

            if (def.grantScrapAmount > 0)
            {
                _hangar?.AddScrap(def.grantScrapAmount);
            }

            if (def.unlockSkin != null)
            {
                _skins?.UnlockSkinFromRewardOrIap(def.unlockSkin.skinId);
            }

            if (def.grantDoubleScrapMultiplier)
            {
                YG2.saves.hasDoubleScrapMultiplier = true;
            }

            if (!def.isConsumable)
            {
                if (YG2.saves.ownedPermanentProductIds == null)
                    YG2.saves.ownedPermanentProductIds = new List<string>();
                if (!YG2.saves.ownedPermanentProductIds.Contains(def.yandexPurchaseId))
                    YG2.saves.ownedPermanentProductIds.Add(def.yandexPurchaseId);
            }

            RefreshOwnedFlags();
            _platform?.SaveProgress(true);
        }

        public bool IsPermanentOwned(ShopProductData def)
        {
            if (def == null || def.isConsumable || YG2.saves == null) return false;
            if (def.unlockSkin != null && _skins != null && _skins.IsSkinOwned(def.unlockSkin) && def.grantScrapAmount == 0)
                return true;
            return YG2.saves.ownedPermanentProductIds != null && YG2.saves.ownedPermanentProductIds.Contains(def.yandexPurchaseId);
        }

        private void RefreshOwnedFlags()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var vm = _items[i];
                vm.IsOwnedPermanent = !vm.Product.isConsumable && IsPermanentOwned(vm.Product);
                _items[i] = vm;
            }
            OnShopCatalogRefreshed?.Invoke();
        }

        private ShopProductData FindProductDef(string productId)
        {
            if (_catalog == null || _catalog.shopProducts == null) return null;
            for (int i = 0; i < _catalog.shopProducts.Count; i++)
            {
                var p = _catalog.shopProducts[i];
                if (p != null && p.yandexPurchaseId == productId) return p;
            }
            return null;
        }
    }
}
