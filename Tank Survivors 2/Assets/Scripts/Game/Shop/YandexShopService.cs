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
        public string ProductId;
        public ShopProductData Product;
        public CatalogProductInfo SdkInfo;
        public bool IsOwnedPermanent;
        public bool IsEditorFallback;
        public bool IsShardPack;
        public bool IsConsumable;
        public int GrantDroneShards;
        public int BonusPercent;
        public Sprite CurrencySprite;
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

        public const string ShardsPack50Id = "shards_pack_50";
        public const string ShardsPack150Id = "shards_pack_150";
        public const string ShardsPack300Id = "shards_pack_300";
        public const string ShardsPack500Id = "shards_pack_500";

        private const float RetryCooldownSeconds = 2f;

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
                string productId = skin.yandexProductId;
                if (string.IsNullOrEmpty(productId))
                {
                    TryGetProductIdForSkin(skin.skinId, out productId);
                }
                if (TryGetShopItem(productId, out item))
                {
                    return true;
                }
            }
            item = default;
            return false;
        }

        public static string GetLocalizedTitle(in ShopItemViewModel item)
        {
            string fallback = item.IsShardPack && item.GrantDroneShards > 0
                ? LocalizationService.Format("shop_shards_pack_title", item.GrantDroneShards)
                : (item.Product != null ? item.Product.fallbackTitle.Get() : string.Empty);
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
            string fallback;
            if (item.IsShardPack)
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
                }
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
                    if (localDef == null && !hasBuiltInPack) continue;

                    AddSdkItemToCatalog(sdkItem, localDef, hasBuiltInPack, packDef);
                }
            }

#if Payments_yg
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
                AddSdkItemToCatalog(sdkItem, localDef, true, pack);
            }
#endif

#if UNITY_EDITOR
            // В Unity Editor дополняем витрину тестовым фоллбэком для товаров,
            // которых ещё нет в симуляторе InfoYG.Payments. В WebGL этот блок не компилируется.
            if (_catalog != null && _catalog.shopProducts != null)
            {
                for (int i = 0; i < _catalog.shopProducts.Count; i++)
                {
                    ShopProductData localDef = _catalog.shopProducts[i];
                    if (localDef == null || string.IsNullOrEmpty(localDef.yandexPurchaseId)) continue;
                    if (ContainsItem(localDef.yandexPurchaseId)) continue;

                    bool hasBuiltInPack = TryGetShardPackDef(localDef.yandexPurchaseId, out BuiltInShardPackDef packDef);
                    bool isShardPack = localDef.category == ShopProductCategory.ShardPack || localDef.grantDroneShardsAmount > 0 || hasBuiltInPack;
                    int shardCount = localDef.grantDroneShardsAmount > 0 ? localDef.grantDroneShardsAmount : (hasBuiltInPack ? packDef.ShardsAmount : 0);
                    int bonusPercent = localDef.bonusPercentBadge > 0 ? localDef.bonusPercentBadge : (hasBuiltInPack ? packDef.BonusPercent : 0);
                    bool isConsumable = localDef.isConsumable || isShardPack;

                    string mockValue = !string.IsNullOrEmpty(localDef.editorMockPrice)
                        ? localDef.editorMockPrice.Trim()
                        : (hasBuiltInPack ? packDef.FallbackPriceYan.ToString() : "49");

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
                        IsOwnedPermanent = !isConsumable && IsPermanentOwned(localDef),
                        IsEditorFallback = true,
                        IsShardPack = isShardPack,
                        IsConsumable = isConsumable,
                        GrantDroneShards = shardCount,
                        BonusPercent = bonusPercent,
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
                    IsConsumable = true,
                    GrantDroneShards = pack.ShardsAmount,
                    BonusPercent = pack.BonusPercent,
                    CurrencySprite = null
                });
                HasEditorFallbackItems = true;
            }
#endif

            IsShopAvailable = _items.Count > 0;
            OnShopCatalogRefreshed?.Invoke();
        }

        private void AddSdkItemToCatalog(CatalogProductInfo sdkItem, ShopProductData localDef, bool hasBuiltInPack, BuiltInShardPackDef packDef)
        {
            string prodId = localDef != null && !string.IsNullOrEmpty(localDef.yandexPurchaseId)
                ? localDef.yandexPurchaseId
                : sdkItem.Id;
            if (string.IsNullOrEmpty(prodId) || ContainsItem(prodId)) return;

            bool isShardPack = hasBuiltInPack ||
                               (localDef != null && (localDef.category == ShopProductCategory.ShardPack || localDef.grantDroneShardsAmount > 0));
            int shardCount = localDef != null && localDef.grantDroneShardsAmount > 0
                ? localDef.grantDroneShardsAmount
                : (hasBuiltInPack ? packDef.ShardsAmount : 0);
            int bonusPercent = localDef != null && localDef.bonusPercentBadge > 0
                ? localDef.bonusPercentBadge
                : (hasBuiltInPack ? packDef.BonusPercent : 0);
            bool isConsumable = isShardPack || (localDef != null && localDef.isConsumable);

            _items.Add(new ShopItemViewModel
            {
                ProductId = prodId,
                Product = localDef,
                SdkInfo = sdkItem,
                IsOwnedPermanent = !isConsumable && localDef != null && IsPermanentOwned(localDef),
                IsEditorFallback = false,
                IsShardPack = isShardPack,
                IsConsumable = isConsumable,
                GrantDroneShards = shardCount,
                BonusPercent = bonusPercent,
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
            bool isShardPack = TryGetShardPackDef(productId, out _) ||
                               (def != null && (def.category == ShopProductCategory.ShardPack || def.grantDroneShardsAmount > 0));
            if (def != null && !def.isConsumable && !isShardPack && IsPermanentOwned(def))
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
            if (TryGetGrantedShardsForProduct(productId, out int grantedShards) && grantedShards > 0)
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
            ShopProductData def = FindProductDef(productId);
            if (def != null)
            {
                bool isConsumable = def.isConsumable || def.category == ShopProductCategory.ShardPack || def.grantDroneShardsAmount > 0;
                if (!isConsumable && IsPermanentOwned(def)) return;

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
            if (def == null || def.isConsumable || YG2.saves == null) return false;

            if (def.unlockSkin != null && _skins != null && _skins.IsSkinOwned(def.unlockSkin) && def.grantScrapAmount == 0)
                return true;

            if (def.grantScrapAmount == 0 && TryGetSkinIdForProduct(def.yandexPurchaseId, out string mappedSkinId) && _catalog != null)
            {
                TankSkinData mappedSkin = _catalog.FindSkinExact(mappedSkinId);
                if (mappedSkin != null && _skins != null && _skins.IsSkinOwned(mappedSkin))
                    return true;
            }

            return YG2.saves.ownedPermanentProductIds != null &&
                   YG2.saves.ownedPermanentProductIds.Contains(def.yandexPurchaseId);
        }

        private void RefreshOwnedFlags()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var vm = _items[i];
                vm.IsOwnedPermanent = !vm.IsConsumable && vm.Product != null && !vm.Product.isConsumable && IsPermanentOwned(vm.Product);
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
