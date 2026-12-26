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
    public enum ShopFocusSection
    {
        Featured = 0,
        Shards = 1,
        Skins = 2,
        Scrap = 3
    }

    public struct ShopItemViewModel
    {
        public string ProductId;
        public ShopProductData Product;
        public CatalogProductInfo SdkInfo;
        public bool IsOwnedPermanent;
        public bool IsEditorFallback;
        public bool IsShardPack;
        public bool IsSpecialOffer;
        public bool IsNoAdsPack;
        public bool IsStarterPack;
        public bool IsCommanderPass;
        public bool IsConsumable;
        public int GrantDroneShards;
        public int GrantScrap;
        public int BonusPercent;
        public string BadgeLocKey;
        public ShopFocusSection Section;
        public Sprite CurrencySprite;
    }

    public readonly struct BuiltInSpecialOfferDef
    {
        public readonly string ProductId;
        public readonly int FallbackPriceYan;
        public readonly int ShardsAmount;
        public readonly int ScrapAmount;
        public readonly bool GrantsNoAds;
        public readonly bool IsStarterPack;
        public readonly bool GrantsCommanderPass;
        public readonly string TitleKey;
        public readonly string DescKey;
        public readonly string BadgeKey;

        public BuiltInSpecialOfferDef(
            string productId,
            int fallbackPriceYan,
            int shardsAmount,
            int scrapAmount,
            bool grantsNoAds,
            bool isStarterPack,
            bool grantsCommanderPass,
            string titleKey,
            string descKey,
            string badgeKey)
        {
            ProductId = productId;
            FallbackPriceYan = fallbackPriceYan;
            ShardsAmount = shardsAmount;
            ScrapAmount = scrapAmount;
            GrantsNoAds = grantsNoAds;
            IsStarterPack = isStarterPack;
            GrantsCommanderPass = grantsCommanderPass;
            TitleKey = titleKey;
            DescKey = descKey;
            BadgeKey = badgeKey;
        }
    }

    public readonly struct BuiltInShardPackDef
    {
        public readonly string ProductId;
        public readonly int FallbackPriceYan;
        public readonly int ShardsAmount;
        public readonly int BonusPercent;

        public BuiltInShardPackDef(string productId, int fallbackPriceYan, int shardsAmount, int bonusPercent)
        {
            ProductId = productId;
            FallbackPriceYan = fallbackPriceYan;
            ShardsAmount = shardsAmount;
            BonusPercent = bonusPercent;
        }
    }

    /// <summary>
    /// Сервис магазина инап-покупок за валюту Ян.
    /// Обеспечивает:
    /// - Единый маппинг productId <-> skinId (добавление нового скина = 1 строка)
    /// - Динамическую цену и валюту из SDK YG2 в WebGL (фоллбэк только в Unity Editor)
    /// - Безопасное восстановление и защиту от потери покупок
    /// - Защиту от повторной покупки постоянных товаров и дабл-клика
    /// - Сохранение владения для старых игроков, купивших скин за лом
    /// </summary>
    public sealed class YandexShopService
    {
        public const string RoyalProductId = "skin_royal";
        public const string RoyalSkinId = "Skin_3D_Royal";
        public const string CenturionProductId = "skin_centurion";
        public const string CenturionSkinId = "skin_centurion";
        public const string CommanderBundleId = "bundle_commander";

        public const string NoAdsPackId = "no_ads_pack";
        public const string StarterPackId = "starter_pack";
        public const string CommanderPassId = "commander_pass";

        public const string ShardsPack50Id = "shards_pack_50";
        public const string ShardsPack150Id = "shards_pack_150";
        public const string ShardsPack300Id = "shards_pack_300";
        public const string ShardsPack500Id = "shards_pack_500";

        private const float RetryCooldownSeconds = 2f;

        /// <summary>
        /// Встроенные постоянные спецнаборы (Non-consumable) за Яны:
        /// - no_ads_pack: отключение межстраничной рекламы навсегда + 100 Осколков (149 Ян)
        /// - starter_pack: Стартовый набор +75 Осколков и +2 000 Лома (59 Ян, бейдж x2 ВЫГОДА)
        /// </summary>
        private static readonly BuiltInSpecialOfferDef[] BuiltInSpecialOffers =
        {
            new BuiltInSpecialOfferDef(NoAdsPackId, 149, 100, 0, true, false, false, "shop_no_ads_title", "shop_no_ads_desc", ""),
            new BuiltInSpecialOfferDef(StarterPackId, 59, 75, 2000, false, true, false, "shop_starter_pack_title", "shop_starter_pack_desc", "shop_starter_badge"),
            new BuiltInSpecialOfferDef(CommanderPassId, 279, 0, 0, false, false, true, "shop_commander_pass_title", "shop_commander_pass_desc", "shop_pass_badge"),
        };

        /// <summary>
        /// Встроенные расходуемые пакеты Осколков за Яны.
        /// Работают с каталогом YG2 (PurchaseByID) без обязательного создания отдельных SO-ассетов.
        /// </summary>
        private static readonly BuiltInShardPackDef[] BuiltInShardPacks =
        {
            new BuiltInShardPackDef(ShardsPack50Id, 50, 50, 0),
            new BuiltInShardPackDef(ShardsPack150Id, 150, 175, 17),
            new BuiltInShardPackDef(ShardsPack300Id, 300, 390, 30),
            new BuiltInShardPackDef(ShardsPack500Id, 500, 725, 45),
        };

        /// <summary>
        /// Единая таблица соответствий productId <-> skinId.
        /// Для добавления нового платного скина достаточно дописать одну строку здесь
        /// и (опционально) создать ShopProductData в каталоге.
        /// </summary>
        private static readonly (string ProductId, string SkinId)[] BuiltInSkinProductMap =
        {
            (RoyalProductId, RoyalSkinId),
            (CenturionProductId, CenturionSkinId),
        };

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _hangar;
        private readonly SkinLoadoutService _skins;
        private readonly List<ShopItemViewModel> _items = new List<ShopItemViewModel>(8);
        private readonly Dictionary<string, string> _productToSkin = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _skinToProduct = new Dictionary<string, string>(StringComparer.Ordinal);

        private float _lastRetryRealtime = -100f;

        public bool IsShopAvailable { get; private set; }
        public bool IsPurchaseInProgress { get; private set; }
        public string PendingPurchaseProductId { get; private set; }
        public bool HasEditorFallbackItems { get; private set; }
        public string LastStatusMessage { get; private set; } = string.Empty;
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
            RebuildSkinProductMapping();
        }

        private void RebuildSkinProductMapping()
        {
            _productToSkin.Clear();
            _skinToProduct.Clear();

            for (int i = 0; i < BuiltInSkinProductMap.Length; i++)
            {
                RegisterSkinProductPair(BuiltInSkinProductMap[i].ProductId, BuiltInSkinProductMap[i].SkinId);
            }

            if (_catalog == null) return;

            if (_catalog.skins != null)
            {
                for (int i = 0; i < _catalog.skins.Count; i++)
                {
                    TankSkinData skin = _catalog.skins[i];
                    if (skin != null && !string.IsNullOrEmpty(skin.yandexProductId) && !string.IsNullOrEmpty(skin.skinId))
                    {
                        RegisterSkinProductPair(skin.yandexProductId, skin.skinId);
                    }
                }
            }

            if (_catalog.shopProducts != null)
            {
                for (int i = 0; i < _catalog.shopProducts.Count; i++)
                {
                    ShopProductData p = _catalog.shopProducts[i];
                    if (p != null && p.unlockSkin != null && !string.IsNullOrEmpty(p.yandexPurchaseId) && !string.IsNullOrEmpty(p.unlockSkin.skinId))
                    {
                        RegisterSkinProductPair(p.yandexPurchaseId, p.unlockSkin.skinId);
                    }
                }
            }
        }

        private void RegisterSkinProductPair(string productId, string skinId)
        {
            if (string.IsNullOrEmpty(productId) || string.IsNullOrEmpty(skinId)) return;
            _productToSkin[productId] = skinId;
            _skinToProduct[skinId] = productId;
        }

        public bool TryGetSkinIdForProduct(string productId, out string skinId)
        {
            if (!string.IsNullOrEmpty(productId) && _productToSkin.TryGetValue(productId, out skinId))
                return true;
            skinId = null;
            return false;
        }

        public bool TryGetProductIdForSkin(string skinId, out string productId)
        {
            if (!string.IsNullOrEmpty(skinId) && _skinToProduct.TryGetValue(skinId, out productId))
                return true;
            productId = null;
            return false;
        }

        public static string GetItemProductId(in ShopItemViewModel item)
        {
            if (!string.IsNullOrEmpty(item.ProductId)) return item.ProductId;
            return item.Product != null ? item.Product.yandexPurchaseId : string.Empty;
        }

        public static bool TryGetSpecialOfferDef(string productId, out BuiltInSpecialOfferDef def)
        {
            if (!string.IsNullOrEmpty(productId))
            {
                for (int i = 0; i < BuiltInSpecialOffers.Length; i++)
                {
                    if (string.Equals(BuiltInSpecialOffers[i].ProductId, productId, StringComparison.Ordinal))
                    {
                        def = BuiltInSpecialOffers[i];
                        return true;
                    }
                }
            }
            def = default;
            return false;
        }

        public static ShopFocusSection ResolveSection(string productId, ShopProductData def, bool isShardPack, bool isSpecialOffer)
        {
            if (isSpecialOffer ||
                string.Equals(productId, NoAdsPackId, StringComparison.Ordinal) ||
                string.Equals(productId, StarterPackId, StringComparison.Ordinal) ||
                string.Equals(productId, CommanderPassId, StringComparison.Ordinal) ||
                string.Equals(productId, CommanderBundleId, StringComparison.Ordinal))
            {
                return ShopFocusSection.Featured;
            }
            if (isShardPack) return ShopFocusSection.Shards;
            if (def != null)
            {
                switch (def.category)
                {
                    case ShopProductCategory.StarterBundle: return ShopFocusSection.Featured;
                    case ShopProductCategory.ShardPack: return ShopFocusSection.Shards;
                    case ShopProductCategory.ScrapPack: return ShopFocusSection.Scrap;
                    case ShopProductCategory.SkinUnlock:
                    case ShopProductCategory.PermanentBooster:
                    default: return ShopFocusSection.Skins;
                }
            }
            return ShopFocusSection.Skins;
        }

        public static bool TryGetShardPackDef(string productId, out BuiltInShardPackDef def)
        {
            if (!string.IsNullOrEmpty(productId))
            {
                for (int i = 0; i < BuiltInShardPacks.Length; i++)
                {
                    if (string.Equals(BuiltInShardPacks[i].ProductId, productId, StringComparison.Ordinal))
                    {
                        def = BuiltInShardPacks[i];
                        return true;
                    }
                }
            }
            def = default;
            return false;
        }

        public bool TryGetGrantedShardsForProduct(string productId, out int shardsAmount)
        {
            if (!string.IsNullOrEmpty(productId))
            {
                ShopProductData localDef = FindProductDef(productId);
                if (localDef != null && localDef.grantDroneShardsAmount > 0)
                {
                    shardsAmount = localDef.grantDroneShardsAmount;
                    return true;
                }
                if (TryGetShardPackDef(productId, out BuiltInShardPackDef pack))
                {
                    shardsAmount = pack.ShardsAmount;
                    return true;
                }
                if (TryGetSpecialOfferDef(productId, out BuiltInSpecialOfferDef offer) && offer.ShardsAmount > 0)
                {
                    shardsAmount = offer.ShardsAmount;
                    return true;
                }
            }
            shardsAmount = 0;
            return false;
        }

        public bool TryGetShopItem(string productId, out ShopItemViewModel item)
        {
            if (!string.IsNullOrEmpty(productId))
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    ShopItemViewModel candidate = _items[i];
                    string id = GetItemProductId(in candidate);
                    if (string.Equals(id, productId, StringComparison.Ordinal))
                    {
                        item = candidate;
                        return true;
                    }
                }
            }
            item = default;
            return false;
        }

        public bool TryGetShopItemForSkin(TankSkinData skin, out ShopItemViewModel item)
        {
            if (skin != null)
            {
                if (!string.IsNullOrEmpty(skin.yandexProductId) && TryGetShopItem(skin.yandexProductId, out item))
                {
                    return true;
                }
                if (TryGetProductIdForSkin(skin.skinId, out string mappedProductId) && TryGetShopItem(mappedProductId, out item))
                {
                    return true;
                }
                for (int i = 0; i < _items.Count; i++)
                {
                    ShopItemViewModel candidate = _items[i];
                    if (candidate.Product != null &&
                        candidate.Product.unlockSkin != null &&
                        string.Equals(candidate.Product.unlockSkin.skinId, skin.skinId, StringComparison.Ordinal))
                    {
                        item = candidate;
                        return true;
                    }
                }
            }
            item = default;
            return false;
        }

        public static string GetLocalizedTitle(in ShopItemViewModel item)
        {
            string prodId = GetItemProductId(in item);
            string fallback;
            if (item.IsSpecialOffer && TryGetSpecialOfferDef(prodId, out BuiltInSpecialOfferDef offerDef))
            {
                fallback = LocalizationService.T(offerDef.TitleKey);
            }
            else if (item.IsShardPack && item.GrantDroneShards > 0)
            {
                fallback = LocalizationService.Format("shop_shards_pack_title", item.GrantDroneShards);
            }
            else
            {
                fallback = item.Product != null ? item.Product.fallbackTitle.Get() : string.Empty;
            }
            if (item.IsEditorFallback) return fallback;

            bool langMismatch = false;
#if Payments_yg
            if (!string.IsNullOrEmpty(YG2.langPayments))
            {
                langMismatch = !YG2.langPayments.StartsWith(LocalizationService.GetCode(), StringComparison.OrdinalIgnoreCase);
            }
#endif
            if (langMismatch && !string.IsNullOrEmpty(fallback)) return fallback;
            return !string.IsNullOrEmpty(item.SdkInfo.Title) ? item.SdkInfo.Title : fallback;
        }

        public static string GetLocalizedDescription(in ShopItemViewModel item)
        {
            string prodId = GetItemProductId(in item);
            string fallback;
            if (item.IsSpecialOffer && TryGetSpecialOfferDef(prodId, out BuiltInSpecialOfferDef offerDef))
            {
                fallback = LocalizationService.T(offerDef.DescKey);
            }
            else if (item.IsShardPack)
            {
                fallback = item.BonusPercent > 0
                    ? LocalizationService.Format("shop_shards_pack_desc_bonus", item.BonusPercent)
                    : LocalizationService.T("shop_shards_pack_desc_base");
            }
            else
            {
                fallback = item.Product != null ? item.Product.fallbackDescription.Get() : string.Empty;
            }
            if (item.IsEditorFallback) return fallback;

            bool langMismatch = false;
#if Payments_yg
            if (!string.IsNullOrEmpty(YG2.langPayments))
            {
                langMismatch = !YG2.langPayments.StartsWith(LocalizationService.GetCode(), StringComparison.OrdinalIgnoreCase);
            }
#endif
            if (langMismatch && !string.IsNullOrEmpty(fallback)) return fallback;
            return !string.IsNullOrEmpty(item.SdkInfo.Description) ? item.SdkInfo.Description : fallback;
        }

        public static string FormatPriceLabel(in ShopItemViewModel item)
        {
            if (item.CurrencySprite != null)
            {
                if (!string.IsNullOrEmpty(item.SdkInfo.PriceText))
                    return item.SdkInfo.PriceText;
                if (!string.IsNullOrEmpty(item.SdkInfo.FullPriceText))
                    return item.SdkInfo.FullPriceText;
            }

            if (!string.IsNullOrEmpty(item.SdkInfo.FullPriceText))
                return item.SdkInfo.FullPriceText;

            string val = item.SdkInfo.PriceText ?? string.Empty;
            string code = item.SdkInfo.CurrencyCode ?? string.Empty;
            return $"{val} {code}".Trim();
        }

        public void SyncAndConsumeAtStartup()
        {
            RebuildSkinProductMapping();
            SyncLegacyOwnershipWithSaves();
            if (_platform == null) return;
            _platform.RefreshCatalogAndConsumePending(OnSdkCatalogReceived, GrantRewardByProductId);
        }

        public void RetryLoadCatalog()
        {
            if (_platform == null || IsPurchaseInProgress) return;
            if (Time.realtimeSinceStartup - _lastRetryRealtime < RetryCooldownSeconds) return;
            _lastRetryRealtime = Time.realtimeSinceStartup;
            LastStatusMessage = string.Empty;
            _platform.RefreshCatalogAndConsumePending(OnSdkCatalogReceived, GrantRewardByProductId);
        }

        /// <summary>
        /// Синхронизация старых сохранений:
        /// - Если игрок ранее купил скин за лом (есть в ownedSkinIds), скин остаётся открытым навсегда.
        /// - Если скин числится в ownedPermanentProductIds, гарантируем его наличие в ownedSkinIds.
        /// </summary>
        public void SyncLegacyOwnershipWithSaves()
        {
            if (YG2.saves == null || _skins == null) return;
            bool changed = false;

            if (YG2.saves.ownedPermanentProductIds != null)
            {
                for (int i = 0; i < YG2.saves.ownedPermanentProductIds.Count; i++)
                {
                    string prodId = YG2.saves.ownedPermanentProductIds[i];
                    if (TryGetSkinIdForProduct(prodId, out string skinId))
                    {
                        if (_skins.EnsureSkinUnlockedWithoutEquip(skinId, saveImmediately: false))
                        {
                            changed = true;
                        }
                    }
                    else if (string.Equals(prodId, NoAdsPackId, StringComparison.Ordinal) && !YG2.saves.hasNoAds)
                    {
                        YG2.saves.hasNoAds = true;
                        changed = true;
                    }
                    else if (string.Equals(prodId, StarterPackId, StringComparison.Ordinal) && !YG2.saves.hasStarterPackPurchased)
                    {
                        YG2.saves.hasStarterPackPurchased = true;
                        YG2.saves.hasSeenStarterOfferPopup = true;
                        changed = true;
                    }
                    else if (string.Equals(prodId, CommanderPassId, StringComparison.Ordinal) && !YG2.saves.hasCommanderPassPremium)
                    {
                        YG2.saves.hasCommanderPassPremium = true;
                        EventBus.Publish(new CommanderPassStateChangedEvent());
                        changed = true;
                    }
                }
            }

            if (YG2.saves.hasNoAds && !IsPermanentProductRecorded(NoAdsPackId))
            {
                RecordPermanentProductOwned(NoAdsPackId);
                changed = true;
            }
            if (YG2.saves.hasStarterPackPurchased)
            {
                if (!YG2.saves.hasSeenStarterOfferPopup)
                {
                    YG2.saves.hasSeenStarterOfferPopup = true;
                    changed = true;
                }
                if (!IsPermanentProductRecorded(StarterPackId))
                {
                    RecordPermanentProductOwned(StarterPackId);
                    changed = true;
                }
            }
            if (YG2.saves.hasCommanderPassPremium && !IsPermanentProductRecorded(CommanderPassId))
            {
                RecordPermanentProductOwned(CommanderPassId);
                changed = true;
            }

            if (changed)
            {
                _platform?.SaveProgress(true);
            }
        }

        private void OnSdkCatalogReceived(IReadOnlyList<CatalogProductInfo> sdkProducts)
        {
            _items.Clear();
            HasEditorFallbackItems = false;

            if (_platform == null || _platform.IsTV)
            {
                IsShopAvailable = false;
                OnShopCatalogRefreshed?.Invoke();
                return;
            }

            // п. 1.13.6: в релизном WebGL показываем строго товары с ценой из SDK YG2.
            if (sdkProducts != null)
            {
                for (int i = 0; i < sdkProducts.Count; i++)
                {
                    CatalogProductInfo sdkItem = sdkProducts[i];
                    ShopProductData localDef = FindProductDef(sdkItem.Id);
                    bool hasBuiltInPack = TryGetShardPackDef(sdkItem.Id, out BuiltInShardPackDef packDef);
                    bool hasSpecialOffer = TryGetSpecialOfferDef(sdkItem.Id, out BuiltInSpecialOfferDef offerDef);
                    if (localDef == null && !hasBuiltInPack && !hasSpecialOffer) continue;

                    AddSdkItemToCatalog(sdkItem, localDef, hasBuiltInPack, packDef, hasSpecialOffer, offerDef);
                }
            }

#if Payments_yg
            // Дополнительный опрос каталога YG2 через PurchaseByID для встроенных спецнаборов (Non-consumable)
            for (int i = 0; i < BuiltInSpecialOffers.Length; i++)
            {
                BuiltInSpecialOfferDef offer = BuiltInSpecialOffers[i];
                if (ContainsItem(offer.ProductId)) continue;
                var ygPurchase = YG2.PurchaseByID(offer.ProductId);
                if (ygPurchase == null || string.IsNullOrEmpty(ygPurchase.id)) continue;

                var sdkItem = new CatalogProductInfo
                {
                    Id = ygPurchase.id,
                    Title = ygPurchase.title,
                    Description = ygPurchase.description,
                    PriceText = ygPurchase.priceValue,
                    FullPriceText = ygPurchase.price,
                    CurrencyCode = ygPurchase.priceCurrencyCode,
                    CurrencyImageUrl = ygPurchase.currencyImageURL,
                    IsConsumable = false,
                    IsAvailableInConsole = true,
                    IsPurchased = !ygPurchase.consumed
                };
                ShopProductData localDef = FindProductDef(offer.ProductId);
                AddSdkItemToCatalog(sdkItem, localDef, false, default, true, offer);
            }

            // Дополнительный опрос каталога YG2 через PurchaseByID для встроенных пакетов Осколков
            for (int i = 0; i < BuiltInShardPacks.Length; i++)
            {
                BuiltInShardPackDef pack = BuiltInShardPacks[i];
                if (ContainsItem(pack.ProductId)) continue;
                var ygPurchase = YG2.PurchaseByID(pack.ProductId);
                if (ygPurchase == null || string.IsNullOrEmpty(ygPurchase.id)) continue;

                var sdkItem = new CatalogProductInfo
                {
                    Id = ygPurchase.id,
                    Title = ygPurchase.title,
                    Description = ygPurchase.description,
                    PriceText = ygPurchase.priceValue,
                    FullPriceText = ygPurchase.price,
                    CurrencyCode = ygPurchase.priceCurrencyCode,
                    CurrencyImageUrl = ygPurchase.currencyImageURL,
                    IsConsumable = true,
                    IsAvailableInConsole = true,
                    IsPurchased = !ygPurchase.consumed
                };
                ShopProductData localDef = FindProductDef(pack.ProductId);
                AddSdkItemToCatalog(sdkItem, localDef, true, pack, false, default);
            }
#endif

#if UNITY_EDITOR
            // В Unity Editor дополняем витрину тестовым фоллбэком для товаров,
            // которых ещё нет в симуляторе InfoYG.Payments. В WebGL этот блок не компилируется.
            for (int i = 0; i < BuiltInSpecialOffers.Length; i++)
            {
                BuiltInSpecialOfferDef offer = BuiltInSpecialOffers[i];
                if (ContainsItem(offer.ProductId)) continue;

                string mockValue = offer.FallbackPriceYan.ToString();
                _items.Add(new ShopItemViewModel
                {
                    ProductId = offer.ProductId,
                    Product = null,
                    SdkInfo = new CatalogProductInfo
                    {
                        Id = offer.ProductId,
                        Title = string.Empty,
                        Description = string.Empty,
                        PriceText = mockValue,
                        FullPriceText = $"{mockValue} YAN",
                        CurrencyCode = "YAN",
                        IsAvailableInConsole = true,
                        IsConsumable = false
                    },
                    IsOwnedPermanent = IsPermanentOwnedById(offer.ProductId, null),
                    IsEditorFallback = true,
                    IsShardPack = false,
                    IsSpecialOffer = true,
                    IsNoAdsPack = offer.GrantsNoAds,
                    IsStarterPack = offer.IsStarterPack,
                    IsCommanderPass = offer.GrantsCommanderPass,
                    IsConsumable = false,
                    GrantDroneShards = offer.ShardsAmount,
                    GrantScrap = offer.ScrapAmount,
                    BonusPercent = 0,
                    BadgeLocKey = offer.BadgeKey,
                    Section = ShopFocusSection.Featured,
                    CurrencySprite = null
                });
                HasEditorFallbackItems = true;
            }

            if (_catalog != null && _catalog.shopProducts != null)
            {
                for (int i = 0; i < _catalog.shopProducts.Count; i++)
                {
                    ShopProductData localDef = _catalog.shopProducts[i];
                    if (localDef == null || string.IsNullOrEmpty(localDef.yandexPurchaseId)) continue;
                    if (ContainsItem(localDef.yandexPurchaseId)) continue;

                    bool hasBuiltInPack = TryGetShardPackDef(localDef.yandexPurchaseId, out BuiltInShardPackDef packDef);
                    bool hasSpecialOffer = TryGetSpecialOfferDef(localDef.yandexPurchaseId, out BuiltInSpecialOfferDef offerDef);
                    bool isShardPack = !hasSpecialOffer && (localDef.category == ShopProductCategory.ShardPack || localDef.grantDroneShardsAmount > 0 || hasBuiltInPack);
                    int shardCount = localDef.grantDroneShardsAmount > 0
                        ? localDef.grantDroneShardsAmount
                        : (hasBuiltInPack ? packDef.ShardsAmount : (hasSpecialOffer ? offerDef.ShardsAmount : 0));
                    int scrapCount = localDef.grantScrapAmount > 0
                        ? localDef.grantScrapAmount
                        : (hasSpecialOffer ? offerDef.ScrapAmount : 0);
                    int bonusPercent = localDef.bonusPercentBadge > 0 ? localDef.bonusPercentBadge : (hasBuiltInPack ? packDef.BonusPercent : 0);
                    bool isConsumable = !hasSpecialOffer && (localDef.isConsumable || isShardPack);

                    string mockValue = !string.IsNullOrEmpty(localDef.editorMockPrice)
                        ? localDef.editorMockPrice.Trim()
                        : (hasBuiltInPack ? packDef.FallbackPriceYan.ToString() : (hasSpecialOffer ? offerDef.FallbackPriceYan.ToString() : "49"));

                    _items.Add(new ShopItemViewModel
                    {
                        ProductId = localDef.yandexPurchaseId,
                        Product = localDef,
                        SdkInfo = new CatalogProductInfo
                        {
                            Id = localDef.yandexPurchaseId,
                            Title = string.Empty,
                            Description = string.Empty,
                            PriceText = mockValue,
                            FullPriceText = $"{mockValue} YAN",
                            CurrencyCode = "YAN",
                            IsAvailableInConsole = true,
                            IsConsumable = isConsumable
                        },
                        IsOwnedPermanent = !isConsumable && IsPermanentOwnedById(localDef.yandexPurchaseId, localDef),
                        IsEditorFallback = true,
                        IsShardPack = isShardPack,
                        IsSpecialOffer = hasSpecialOffer,
                        IsNoAdsPack = hasSpecialOffer && offerDef.GrantsNoAds,
                        IsStarterPack = hasSpecialOffer && offerDef.IsStarterPack,
                        IsCommanderPass = hasSpecialOffer && offerDef.GrantsCommanderPass,
                        IsConsumable = isConsumable,
                        GrantDroneShards = shardCount,
                        GrantScrap = scrapCount,
                        BonusPercent = bonusPercent,
                        BadgeLocKey = hasSpecialOffer ? offerDef.BadgeKey : string.Empty,
                        Section = ResolveSection(localDef.yandexPurchaseId, localDef, isShardPack, hasSpecialOffer),
                        CurrencySprite = null
                    });
                    HasEditorFallbackItems = true;
                }
            }

            for (int i = 0; i < BuiltInShardPacks.Length; i++)
            {
                BuiltInShardPackDef pack = BuiltInShardPacks[i];
                if (ContainsItem(pack.ProductId)) continue;

                string mockValue = pack.FallbackPriceYan.ToString();
                _items.Add(new ShopItemViewModel
                {
                    ProductId = pack.ProductId,
                    Product = null,
                    SdkInfo = new CatalogProductInfo
                    {
                        Id = pack.ProductId,
                        Title = string.Empty,
                        Description = string.Empty,
                        PriceText = mockValue,
                        FullPriceText = $"{mockValue} YAN",
                        CurrencyCode = "YAN",
                        IsAvailableInConsole = true,
                        IsConsumable = true
                    },
                    IsOwnedPermanent = false,
                    IsEditorFallback = true,
                    IsShardPack = true,
                    IsSpecialOffer = false,
                    IsNoAdsPack = false,
                    IsStarterPack = false,
                    IsConsumable = true,
                    GrantDroneShards = pack.ShardsAmount,
                    GrantScrap = 0,
                    BonusPercent = pack.BonusPercent,
                    BadgeLocKey = string.Empty,
                    Section = ShopFocusSection.Shards,
                    CurrencySprite = null
                });
                HasEditorFallbackItems = true;
            }
#endif

            IsShopAvailable = _items.Count > 0;
            OnShopCatalogRefreshed?.Invoke();
        }

        private void AddSdkItemToCatalog(
            CatalogProductInfo sdkItem,
            ShopProductData localDef,
            bool hasBuiltInPack,
            BuiltInShardPackDef packDef,
            bool hasSpecialOffer,
            BuiltInSpecialOfferDef offerDef)
        {
            string prodId = localDef != null && !string.IsNullOrEmpty(localDef.yandexPurchaseId)
                ? localDef.yandexPurchaseId
                : sdkItem.Id;
            if (string.IsNullOrEmpty(prodId) || ContainsItem(prodId)) return;

            bool isShardPack = !hasSpecialOffer && (hasBuiltInPack ||
                               (localDef != null && (localDef.category == ShopProductCategory.ShardPack || localDef.grantDroneShardsAmount > 0)));
            int shardCount = localDef != null && localDef.grantDroneShardsAmount > 0
                ? localDef.grantDroneShardsAmount
                : (hasBuiltInPack ? packDef.ShardsAmount : (hasSpecialOffer ? offerDef.ShardsAmount : 0));
            int scrapCount = localDef != null && localDef.grantScrapAmount > 0
                ? localDef.grantScrapAmount
                : (hasSpecialOffer ? offerDef.ScrapAmount : 0);
            int bonusPercent = localDef != null && localDef.bonusPercentBadge > 0
                ? localDef.bonusPercentBadge
                : (hasBuiltInPack ? packDef.BonusPercent : 0);
            bool isConsumable = !hasSpecialOffer && (isShardPack || (localDef != null && localDef.isConsumable));

            // Восстановление постоянной покупки при старте, если SDK сообщает о владении (идемпотентно)
            if (!isConsumable && sdkItem.IsPurchased && !IsPermanentOwnedById(prodId, localDef))
            {
                GrantRewardByProductId(prodId);
            }

            _items.Add(new ShopItemViewModel
            {
                ProductId = prodId,
                Product = localDef,
                SdkInfo = sdkItem,
                IsOwnedPermanent = !isConsumable && IsPermanentOwnedById(prodId, localDef),
                IsEditorFallback = false,
                IsShardPack = isShardPack,
                IsSpecialOffer = hasSpecialOffer,
                IsNoAdsPack = hasSpecialOffer && offerDef.GrantsNoAds,
                IsStarterPack = hasSpecialOffer && offerDef.IsStarterPack,
                IsCommanderPass = hasSpecialOffer && offerDef.GrantsCommanderPass,
                IsConsumable = isConsumable,
                GrantDroneShards = shardCount,
                GrantScrap = scrapCount,
                BonusPercent = bonusPercent,
                BadgeLocKey = hasSpecialOffer ? offerDef.BadgeKey : string.Empty,
                Section = ResolveSection(prodId, localDef, isShardPack, hasSpecialOffer),
                CurrencySprite = null
            });

            if (!string.IsNullOrEmpty(sdkItem.CurrencyImageUrl))
            {
                _platform.LoadCurrencySprite(sdkItem.CurrencyImageUrl, sp =>
                {
                    if (sp == null) return;
                    for (int j = 0; j < _items.Count; j++)
                    {
                        var vm = _items[j];
                        if (string.Equals(GetItemProductId(in vm), prodId, StringComparison.Ordinal))
                        {
                            vm.CurrencySprite = sp;
                            _items[j] = vm;
                            OnShopCatalogRefreshed?.Invoke();
                            break;
                        }
                    }
                });
            }
        }

        private bool ContainsItem(string productId)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                ShopItemViewModel vm = _items[i];
                if (string.Equals(GetItemProductId(in vm), productId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public void Purchase(string productId)
        {
            if (_platform == null || string.IsNullOrEmpty(productId)) return;
            if (_platform.IsTV) return;
            if (IsPurchaseInProgress) return;

            ShopProductData def = FindProductDef(productId);
            bool hasSpecialOffer = TryGetSpecialOfferDef(productId, out _);
            bool isShardPack = !hasSpecialOffer && (TryGetShardPackDef(productId, out _) ||
                               (def != null && (def.category == ShopProductCategory.ShardPack || def.grantDroneShardsAmount > 0)));
            bool isConsumable = !hasSpecialOffer && (isShardPack || (def != null && def.isConsumable));
            if (!isConsumable && IsPermanentOwnedById(productId, def))
            {
                // Защита от повторной покупки: если скин уже открыт — просто экипируем
                if (TryGetSkinIdForProduct(productId, out string ownedSkinId))
                {
                    _skins?.EquipSkinById(ownedSkinId);
                }
                RefreshOwnedFlags();
                return;
            }

            if (!TryGetShopItem(productId, out ShopItemViewModel item))
            {
                LastStatusMessage = LocalizationService.T("shop_unavailable");
                EventBus.Publish(new ToastEvent
                {
                    Message = LastStatusMessage,
                    AccentColor = new Color(1f, 0.45f, 0.45f)
                });
                OnShopCatalogRefreshed?.Invoke();
                return;
            }

            IsPurchaseInProgress = true;
            PendingPurchaseProductId = productId;
            LastStatusMessage = LocalizationService.T("shop_waiting_payment");
            OnShopCatalogRefreshed?.Invoke();

#if UNITY_EDITOR
            if (item.IsEditorFallback)
            {
                CompletePurchaseSuccess(productId);
                return;
            }
#endif

            _platform.BuyProduct(
                productId,
                FinalizePurchaseSuccess,
                failedId => CompletePurchaseFailed(failedId, wasCancelled: string.IsNullOrEmpty(failedId) || failedId == productId));
        }

        private void CompletePurchaseSuccess(string productId)
        {
            GrantRewardByProductId(productId);
            FinalizePurchaseSuccess(productId);
        }

        private void FinalizePurchaseSuccess(string productId)
        {
            _platform?.SaveProgress(true);

            IsPurchaseInProgress = false;
            PendingPurchaseProductId = null;
            int grantedShards = 0;
            if (string.Equals(productId, NoAdsPackId, StringComparison.Ordinal))
            {
                LastStatusMessage = LocalizationService.T("toast_no_ads_purchased");
                grantedShards = 100;
            }
            else if (string.Equals(productId, StarterPackId, StringComparison.Ordinal))
            {
                LastStatusMessage = LocalizationService.T("toast_starter_pack_purchased");
                grantedShards = 75;
            }
            else if (string.Equals(productId, CommanderPassId, StringComparison.Ordinal))
            {
                LastStatusMessage = LocalizationService.T("toast_commander_pass_purchased");
            }
            else if (TryGetGrantedShardsForProduct(productId, out grantedShards) && grantedShards > 0)
            {
                LastStatusMessage = LocalizationService.Format("toast_shards_purchased", grantedShards);
            }
            else
            {
                LastStatusMessage = LocalizationService.T("toast_purchase_ok");
            }

            RefreshOwnedFlags();
            EventBus.Publish(new ToastEvent
            {
                Message = LastStatusMessage,
                AccentColor = grantedShards > 0 ? new Color(0.68f, 0.36f, 1.0f, 1f) : new Color(1f, 0.78f, 0.2f)
            });
        }

        private void CompletePurchaseFailed(string productId, bool wasCancelled)
        {
            IsPurchaseInProgress = false;
            PendingPurchaseProductId = null;
            LastStatusMessage = LocalizationService.T(wasCancelled ? "toast_purchase_fail" : "toast_purchase_error");

            OnShopCatalogRefreshed?.Invoke();
            EventBus.Publish(new ToastEvent
            {
                Message = LastStatusMessage,
                AccentColor = new Color(1f, 0.45f, 0.45f)
            });
        }

        public void GrantRewardByProductId(string productId)
        {
            if (string.IsNullOrEmpty(productId) || YG2.saves == null) return;

            bool grantedAny = false;
            if (TryGetSpecialOfferDef(productId, out BuiltInSpecialOfferDef offer))
            {
                if (offer.GrantsNoAds)
                {
                    // Защита от повторного начисления при рестарте/восстановлении покупок
                    if (YG2.saves.hasNoAds || IsPermanentProductRecorded(NoAdsPackId)) return;
                    YG2.saves.hasNoAds = true;
                    if (offer.ShardsAmount > 0) GrantDroneShardsInternal(offer.ShardsAmount);
                    RecordPermanentProductOwned(NoAdsPackId);
                    grantedAny = true;
                }
                else if (offer.IsStarterPack)
                {
                    // Защита от повторной выдачи Стартового набора
                    if (YG2.saves.hasStarterPackPurchased || IsPermanentProductRecorded(StarterPackId)) return;
                    YG2.saves.hasStarterPackPurchased = true;
                    YG2.saves.hasSeenStarterOfferPopup = true;
                    if (offer.ShardsAmount > 0) GrantDroneShardsInternal(offer.ShardsAmount);
                    if (offer.ScrapAmount > 0) _hangar?.AddScrap(offer.ScrapAmount, saveImmediately: false);
                    RecordPermanentProductOwned(StarterPackId);
                    grantedAny = true;
                }
                else if (offer.GrantsCommanderPass)
                {
                    // Защита от повторной выдачи Премиум-пропуска Командира
                    if (YG2.saves.hasCommanderPassPremium && IsPermanentProductRecorded(CommanderPassId)) return;
                    YG2.saves.hasCommanderPassPremium = true;
                    RecordPermanentProductOwned(CommanderPassId);
                    EventBus.Publish(new CommanderPassStateChangedEvent());
                    grantedAny = true;
                }
            }
            else
            {
                ShopProductData def = FindProductDef(productId);
                if (def != null)
                {
                    bool isConsumable = def.isConsumable || def.category == ShopProductCategory.ShardPack || def.grantDroneShardsAmount > 0;
                    if (!isConsumable && IsPermanentOwnedById(productId, def)) return;

                    if (def.grantScrapAmount > 0)
                    {
                        _hangar?.AddScrap(def.grantScrapAmount, saveImmediately: false);
                        grantedAny = true;
                    }

                    int shardAmount = def.grantDroneShardsAmount;
                    if (shardAmount <= 0 && TryGetShardPackDef(productId, out BuiltInShardPackDef builtInForDef))
                    {
                        shardAmount = builtInForDef.ShardsAmount;
                    }
                    if (shardAmount > 0)
                    {
                        GrantDroneShardsInternal(shardAmount);
                        grantedAny = true;
                    }

                    if (def.unlockSkin != null)
                    {
                        _skins?.UnlockSkinFromRewardOrIap(def.unlockSkin.skinId);
                        grantedAny = true;
                    }
                    else if (TryGetSkinIdForProduct(productId, out string mappedSkinId))
                    {
                        _skins?.UnlockSkinFromRewardOrIap(mappedSkinId);
                        grantedAny = true;
                    }

                    if (def.grantDoubleScrapMultiplier)
                    {
                        YG2.saves.hasDoubleScrapMultiplier = true;
                        grantedAny = true;
                    }

                    if (!isConsumable)
                    {
                        RecordPermanentProductOwned(def.yandexPurchaseId);
                    }
                }
                else if (TryGetShardPackDef(productId, out BuiltInShardPackDef pack))
                {
                    GrantDroneShardsInternal(pack.ShardsAmount);
                    grantedAny = true;
                }
                else if (TryGetSkinIdForProduct(productId, out string mappedSkinId))
                {
                    // Резервный путь через единую таблицу маппинга, даже если ShopProductData отсутствует в каталоге
                    _skins?.UnlockSkinFromRewardOrIap(mappedSkinId);
                    RecordPermanentProductOwned(productId);
                    grantedAny = true;
                }
            }

            if (!grantedAny) return;

            RefreshOwnedFlags();
            if (_platform != null)
            {
                _platform.SaveProgress(true);
            }
            else if (YG2.isSDKEnabled)
            {
                YG2.SaveProgress();
            }
        }

        private void GrantDroneShardsInternal(int amount)
        {
            if (amount <= 0 || YG2.saves == null) return;
            if (_hangar != null)
            {
                _hangar.AddDroneShards(amount, saveImmediately: false);
            }
            else
            {
                if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
                YG2.saves.droneShards += amount;
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            }
        }

        private static bool IsPermanentProductRecorded(string productId)
        {
            return YG2.saves != null &&
                   !string.IsNullOrEmpty(productId) &&
                   YG2.saves.ownedPermanentProductIds != null &&
                   YG2.saves.ownedPermanentProductIds.Contains(productId);
        }

        private static void RecordPermanentProductOwned(string productId)
        {
            if (YG2.saves == null || string.IsNullOrEmpty(productId)) return;
            if (YG2.saves.ownedPermanentProductIds == null)
                YG2.saves.ownedPermanentProductIds = new List<string>();
            if (!YG2.saves.ownedPermanentProductIds.Contains(productId))
                YG2.saves.ownedPermanentProductIds.Add(productId);
        }

        public bool IsPermanentOwned(ShopProductData def)
        {
            if (def == null || def.isConsumable) return false;
            return IsPermanentOwnedById(def.yandexPurchaseId, def);
        }

        public bool IsPermanentOwnedById(string productId, ShopProductData def = null)
        {
            if (YG2.saves == null || string.IsNullOrEmpty(productId)) return false;

            if (string.Equals(productId, NoAdsPackId, StringComparison.Ordinal))
            {
                return YG2.saves.hasNoAds || IsPermanentProductRecorded(NoAdsPackId);
            }
            if (string.Equals(productId, StarterPackId, StringComparison.Ordinal))
            {
                return YG2.saves.hasStarterPackPurchased || IsPermanentProductRecorded(StarterPackId);
            }
            if (string.Equals(productId, CommanderPassId, StringComparison.Ordinal))
            {
                return YG2.saves.hasCommanderPassPremium || IsPermanentProductRecorded(CommanderPassId);
            }

            if (def != null)
            {
                if (def.isConsumable) return false;
                if (def.unlockSkin != null && _skins != null && _skins.IsSkinOwned(def.unlockSkin) && def.grantScrapAmount == 0)
                    return true;
                if (def.grantScrapAmount == 0 && TryGetSkinIdForProduct(def.yandexPurchaseId, out string mappedSkinId) && _catalog != null)
                {
                    TankSkinData mappedSkin = _catalog.FindSkinExact(mappedSkinId);
                    if (mappedSkin != null && _skins != null && _skins.IsSkinOwned(mappedSkin))
                        return true;
                }
            }

            return IsPermanentProductRecorded(productId);
        }

        private void RefreshOwnedFlags()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var vm = _items[i];
                string prodId = GetItemProductId(in vm);
                vm.IsOwnedPermanent = !vm.IsConsumable && IsPermanentOwnedById(prodId, vm.Product);
                _items[i] = vm;
            }
            OnShopCatalogRefreshed?.Invoke();
        }

        private ShopProductData FindProductDef(string productId)
        {
            if (_catalog == null || _catalog.shopProducts == null || string.IsNullOrEmpty(productId)) return null;
            for (int i = 0; i < _catalog.shopProducts.Count; i++)
            {
                var p = _catalog.shopProducts[i];
                if (p != null && string.Equals(p.yandexPurchaseId, productId, StringComparison.Ordinal)) return p;
            }
            return null;
        }

#if UNITY_EDITOR
        public void SimulatePurchaseSuccess(string productId = RoyalProductId)
        {
            if (string.IsNullOrEmpty(productId)) productId = RoyalProductId;
            CompletePurchaseSuccess(productId);
            Debug.Log($"[YandexShopService] Simulated purchase SUCCESS for '{productId}'.");
        }

        public void SimulatePurchaseFailed(string productId = RoyalProductId)
        {
            CompletePurchaseFailed(productId, wasCancelled: true);
            Debug.Log($"[YandexShopService] Simulated purchase FAILED/CANCELLED for '{productId}'.");
        }

        public void ResetRoyalOwnershipForTest()
        {
            _skins?.ResetSkinOwnershipForTest(RoyalSkinId, RoyalProductId);
            IsPurchaseInProgress = false;
            PendingPurchaseProductId = null;
            LastStatusMessage = string.Empty;
            RefreshOwnedFlags();
            Debug.Log($"[YandexShopService] Reset ownership for '{RoyalSkinId}' / '{RoyalProductId}' and saved.");
        }
#endif
    }
}
