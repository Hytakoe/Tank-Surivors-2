using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Shop/Yandex Shop Product", fileName = "ShopProduct")]
    public sealed class ShopProductData : ScriptableObject
    {
        [Tooltip("ID товара строго как в Консоли разработчика Яндекс Игр")]
        public string yandexPurchaseId;
        public ShopProductCategory category;
        public LocalizedText fallbackTitle;
        public LocalizedText fallbackDescription;
        public Sprite icon;

        [Header("Reward Payload")]
        public int grantScrapAmount;
        public int grantDroneShardsAmount;
        public int bonusPercentBadge;
        public TankSkinData unlockSkin;
        public bool grantDoubleScrapMultiplier;
        public bool startRunWithEpicBlueprint;
        public bool isConsumable = true;

        [Header("Editor Simulation Fallback")]
        public string editorMockPrice = "49";
    }
}
