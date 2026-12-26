using System.Collections.Generic;
using System.Text;
using Game.Core;
using Game.Data;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.UI.Modals
{
    /// <summary>
    /// Светлое дружелюбное модальное окно повышения уровня с 3 объёмными скруглёнными карточками,
    /// названиями статов в Bulatov и значениями в AtariFont + кнопка переброса за видеорекламу (п. 4.5.1).
    /// </summary>
    public sealed class LevelUpCardsModalView : MonoBehaviour
    {
        private readonly UnityEngine.UI.Button[] _cardButtons = new UnityEngine.UI.Button[3];
        private readonly UnityEngine.UI.Image[] _cardBgs = new UnityEngine.UI.Image[3];
        private readonly BeveledBorder[] _cardOutlines = new BeveledBorder[3];
        private readonly UnityEngine.UI.Image[] _cardHeaderBands = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Image[] _cardModBadges = new UnityEngine.UI.Image[3];
        private readonly BeveledBorder[] _cardModBadgeBorders = new BeveledBorder[3];
        private readonly TMP_Text[] _cardModBadgeTexts = new TMP_Text[3];
        private readonly TMP_Text[] _cardHotkeys = new TMP_Text[3];
        private readonly UnityEngine.UI.Image[] _cardIcons = new UnityEngine.UI.Image[3];
        private readonly TMP_Text[] _cardRarity = new TMP_Text[3];
        private readonly TMP_Text[] _cardTitle = new TMP_Text[3];
        private readonly TMP_Text[] _cardDesc = new TMP_Text[3];
        private readonly bool[] _cardIsMech = new bool[3];

        private static readonly Color MechanicalCardBg = new Color(0.105f, 0.168f, 0.258f, 0.97f);

        private RectTransform _cardsContainer;
        private TMP_Text _titleText;
        private UnityEngine.UI.Button _rerollAdBtn;
        private TMP_Text _rerollAdText;
        private UnityEngine.UI.Button _claimAllAdBtn;
        private TMP_Text _claimAllAdText;
        private readonly StringBuilder _sb = new StringBuilder(160);

        public void Build(Transform parent)
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "Backdrop", UITheme.BgBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var frame = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            var fRt = frame.rectTransform;
            fRt.anchorMin = new Vector2(0.08f, 0.10f);
            fRt.anchorMax = new Vector2(0.92f, 0.90f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            _titleText = UIThemeConfig.CreateText(frame.transform, "Title", LocalizationService.T("level_up_title"), UITypography.Title, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _titleText.rectTransform.sizeDelta = new Vector2(0f, 50f);

            _cardsContainer = UIThemeConfig.CreateRect(frame.transform, "CardsRow");
            _cardsContainer.anchorMin = new Vector2(0.04f, 0.19f);
            _cardsContainer.anchorMax = new Vector2(0.96f, 0.84f);
            _cardsContainer.offsetMin = Vector2.zero;
            _cardsContainer.offsetMax = Vector2.zero;

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var cardBtnTuple = UIThemeConfig.CreateButton(_cardsContainer, "Card_" + i, string.Empty, UITheme.BgCard, UITheme.TextPrimary, UITypography.Body, UITheme.BorderNeutral);
                _cardButtons[i] = cardBtnTuple.button;
                _cardBgs[i] = cardBtnTuple.bg;
                _cardOutlines[i] = cardBtnTuple.button.GetComponent<BeveledBorder>();
                if (_cardOutlines[i] != null) _cardOutlines[i].effectDistance = new Vector2(2.5f, -2.5f);
                cardBtnTuple.label.gameObject.SetActive(false);

                _cardButtons[i].onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    RunSessionController.Instance?.SelectUpgradeCard(idx);
                });

                Transform cardTr = _cardButtons[i].transform;

                // Цветная шапка редкости внутри карточки
                var band = UIThemeConfig.CreatePanel(cardTr, "RarityBand", UIThemeConfig.TacticalCyan, null, false, true);
                band.rectTransform.anchorMin = new Vector2(0.05f, 0.82f);
                band.rectTransform.anchorMax = new Vector2(0.95f, 0.94f);
                band.rectTransform.offsetMin = Vector2.zero;
                band.rectTransform.offsetMax = Vector2.zero;
                _cardHeaderBands[i] = band;

                _cardRarity[i] = UIThemeConfig.CreateText(band.transform, "Rarity", "RARE", UITypography.Body, Color.white, TextAlignmentOptions.Left, true, FontStyles.Bold);
                _cardRarity[i].textWrappingMode = TextWrappingModes.NoWrap;
                UITypography.ApplyAutoSize(_cardRarity[i], UITypography.Body, UITypography.Caption);

                var modBadge = UIThemeConfig.CreatePanel(band.transform, "ModBadge", new Color(0.06f, 0.22f, 0.32f, 0.96f), UIThemeConfig.TacticalCyan, false, true);
                _cardModBadges[i] = modBadge;
                _cardModBadgeBorders[i] = modBadge.GetComponent<BeveledBorder>();
                _cardModBadgeTexts[i] = UIThemeConfig.CreateText(modBadge.transform, "ModLabel", "", UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
                _cardModBadgeTexts[i].textWrappingMode = TextWrappingModes.NoWrap;
                UITypography.ApplyAutoSize(_cardModBadgeTexts[i], UITypography.Caption, UITypography.Caption);
                UIThemeConfig.StretchFull(_cardModBadgeTexts[i].rectTransform, 6f, 1f, 6f, 1f);
                modBadge.gameObject.SetActive(false);

                var hotkey = UIThemeConfig.CreateDigitsText(band.transform, "Hotkey", $"[{i + 1}]", UITypography.Body, Color.white, TextAlignmentOptions.Right);
                UITypography.ApplyAutoSize(hotkey, UITypography.Body, UITypography.Caption);
                _cardHotkeys[i] = hotkey;

                _cardIcons[i] = UIThemeConfig.CreateIconImage(cardTr, "UpgradeIcon", null, Color.white, Vector2.zero);
                _cardIcons[i].preserveAspect = true;
                _cardIcons[i].color = Color.white;
                _cardIcons[i].raycastTarget = false;

                _cardTitle[i] = UIThemeConfig.CreateText(cardTr, "CardTitle", "Upgrade", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
                UITypography.ApplyAutoSize(_cardTitle[i], UITypography.Subtitle, UITypography.Body);

                _cardDesc[i] = UIThemeConfig.CreateText(cardTr, "CardDesc", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
                UITypography.ApplyAutoSize(_cardDesc[i], UITypography.Body, UITypography.Caption);
            }

            var reroll = UIThemeConfig.CreateButton(frame.transform, "RerollAdBtn", LocalizationService.T("reroll_ad_btn"), UIThemeConfig.HpGreen, Color.white, UITypography.Body);
            UITypography.ApplyAutoSize(reroll.label, UITypography.Body, UITypography.Caption);
            _rerollAdBtn = reroll.button;
            _rerollAdText = reroll.label;
            _rerollAdBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.TryRerollCardsViaRewardedAd();
            });

            var claimAll = UIThemeConfig.CreateButton(frame.transform, "ClaimAllCardsAdBtn", "", UIThemeConfig.ActionAmber, Color.white, UITypography.Body, UIThemeConfig.ScrapGold);
            UITypography.ApplyAutoSize(claimAll.label, UITypography.Body, UITypography.Caption);
            _claimAllAdBtn = claimAll.button;
            _claimAllAdText = claimAll.label;
            _claimAllAdBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.TryClaimAllCardsViaRewardedAd();
            });

            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            if (_cardsContainer == null) return;
            for (int i = 0; i < 3; i++)
            {
                if (_cardButtons[i] == null) continue;
                bool isMech = _cardIsMech[i];
                var rt = _cardButtons[i].GetComponent<RectTransform>();
                if (isPortrait)
                {
                    float yMax = 1f - i * 0.34f;
                    float yMin = yMax - 0.31f;
                    rt.anchorMin = new Vector2(0f, yMin);
                    rt.anchorMax = new Vector2(1f, yMax);

                    if (_cardHeaderBands[i] != null)
                    {
                        var bRt = _cardHeaderBands[i].rectTransform;
                        bRt.anchorMin = new Vector2(0.03f, 0.76f);
                        bRt.anchorMax = new Vector2(0.97f, 0.94f);
                        bRt.offsetMin = Vector2.zero;
                        bRt.offsetMax = Vector2.zero;
                    }
                    ApplyHeaderBandLayout(i, isPortrait: true, isMech: isMech);

                    if (_cardIcons[i] != null)
                    {
                        var iRt = _cardIcons[i].rectTransform;
                        iRt.anchorMin = new Vector2(0.04f, 0.12f);
                        iRt.anchorMax = new Vector2(isMech ? 0.21f : 0.22f, 0.70f);
                        iRt.offsetMin = Vector2.zero;
                        iRt.offsetMax = Vector2.zero;
                    }
                    if (_cardTitle[i] != null)
                    {
                        var tRt = _cardTitle[i].rectTransform;
                        tRt.anchorMin = new Vector2(isMech ? 0.24f : 0.25f, isMech ? 0.49f : 0.42f);
                        tRt.anchorMax = new Vector2(0.96f, isMech ? 0.73f : 0.72f);
                        tRt.offsetMin = Vector2.zero;
                        tRt.offsetMax = Vector2.zero;
                        _cardTitle[i].alignment = TextAlignmentOptions.Left;
                    }
                    if (_cardDesc[i] != null)
                    {
                        var dRt = _cardDesc[i].rectTransform;
                        dRt.anchorMin = new Vector2(isMech ? 0.24f : 0.25f, isMech ? 0.06f : 0.08f);
                        dRt.anchorMax = new Vector2(0.96f, isMech ? 0.48f : 0.42f);
                        dRt.offsetMin = Vector2.zero;
                        dRt.offsetMax = Vector2.zero;
                        _cardDesc[i].alignment = TextAlignmentOptions.Left;
                    }
                }
                else
                {
                    float xMin = i * 0.34f;
                    float xMax = xMin + 0.32f;
                    rt.anchorMin = new Vector2(xMin, 0f);
                    rt.anchorMax = new Vector2(xMax, 1f);

                    if (_cardHeaderBands[i] != null)
                    {
                        var bRt = _cardHeaderBands[i].rectTransform;
                        bRt.anchorMin = new Vector2(0.05f, 0.82f);
                        bRt.anchorMax = new Vector2(0.95f, 0.94f);
                        bRt.offsetMin = Vector2.zero;
                        bRt.offsetMax = Vector2.zero;
                    }
                    ApplyHeaderBandLayout(i, isPortrait: false, isMech: isMech);

                    if (_cardIcons[i] != null)
                    {
                        var iRt = _cardIcons[i].rectTransform;
                        iRt.anchorMin = new Vector2(isMech ? 0.27f : 0.24f, isMech ? 0.56f : 0.51f);
                        iRt.anchorMax = new Vector2(isMech ? 0.73f : 0.76f, 0.79f);
                        iRt.offsetMin = Vector2.zero;
                        iRt.offsetMax = Vector2.zero;
                    }
                    if (_cardTitle[i] != null)
                    {
                        var tRt = _cardTitle[i].rectTransform;
                        tRt.anchorMin = new Vector2(isMech ? 0.05f : 0.06f, isMech ? 0.39f : 0.30f);
                        tRt.anchorMax = new Vector2(isMech ? 0.95f : 0.94f, isMech ? 0.54f : 0.49f);
                        tRt.offsetMin = Vector2.zero;
                        tRt.offsetMax = Vector2.zero;
                        _cardTitle[i].alignment = TextAlignmentOptions.Center;
                    }
                    if (_cardDesc[i] != null)
                    {
                        var dRt = _cardDesc[i].rectTransform;
                        dRt.anchorMin = new Vector2(isMech ? 0.05f : 0.06f, isMech ? 0.05f : 0.06f);
                        dRt.anchorMax = new Vector2(isMech ? 0.95f : 0.94f, isMech ? 0.38f : 0.29f);
                        dRt.offsetMin = Vector2.zero;
                        dRt.offsetMax = Vector2.zero;
                        _cardDesc[i].alignment = TextAlignmentOptions.Center;
                    }
                }
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            if (_rerollAdBtn != null && _claimAllAdBtn != null)
            {
                var rRt = _rerollAdBtn.GetComponent<RectTransform>();
                var cRt = _claimAllAdBtn.GetComponent<RectTransform>();
                if (isPortrait)
                {
                    rRt.anchorMin = new Vector2(0.04f, 0f);
                    rRt.anchorMax = new Vector2(0.49f, 0f);
                    rRt.pivot = new Vector2(0.5f, 0f);
                    rRt.offsetMin = new Vector2(0f, 16f);
                    rRt.offsetMax = new Vector2(0f, 84f);

                    cRt.anchorMin = new Vector2(0.51f, 0f);
                    cRt.anchorMax = new Vector2(0.96f, 0f);
                    cRt.pivot = new Vector2(0.5f, 0f);
                    cRt.offsetMin = new Vector2(0f, 16f);
                    cRt.offsetMax = new Vector2(0f, 84f);
                }
                else
                {
                    rRt.anchorMin = new Vector2(0.08f, 0f);
                    rRt.anchorMax = new Vector2(0.49f, 0f);
                    rRt.pivot = new Vector2(0.5f, 0f);
                    rRt.offsetMin = new Vector2(0f, 18f);
                    rRt.offsetMax = new Vector2(0f, 88f);

                    cRt.anchorMin = new Vector2(0.51f, 0f);
                    cRt.anchorMax = new Vector2(0.92f, 0f);
                    cRt.pivot = new Vector2(0.5f, 0f);
                    cRt.offsetMin = new Vector2(0f, 18f);
                    cRt.offsetMax = new Vector2(0f, 88f);
                }
            }
        }

        public void Show(IReadOnlyList<UpgradeCardData> cards)
        {
            UIThemeConfig.SetDualText(_titleText, LocalizationService.T("level_up_title"));
            var run = RunSessionController.Instance;
            bool rerollUsed = run != null && run.RerollUsedForCurrentLevelUp;
            if (_rerollAdBtn != null) _rerollAdBtn.interactable = !rerollUsed;
            UIThemeConfig.SetDualText(_rerollAdText, LocalizationService.T(rerollUsed ? "reroll_ad_used" : "reroll_ad_btn"));

            int cardCount = cards != null ? cards.Count : 0;
            bool canClaimAll = run != null && run.CanClaimAllCardsThisRun && cardCount >= 2;
            if (_claimAllAdBtn != null)
            {
                _claimAllAdBtn.gameObject.SetActive(cardCount >= 2);
                _claimAllAdBtn.interactable = canClaimAll;
                if (run != null)
                {
                    if (canClaimAll)
                    {
                        string claimText = run.ClaimAllCardsLimitThisRun > 1
                            ? LocalizationService.Format("claim_all_cards_ad_left", cardCount, run.ClaimAllCardsRemainingThisRun, run.ClaimAllCardsLimitThisRun)
                            : LocalizationService.Format("claim_all_cards_ad_btn", cardCount);
                        UIThemeConfig.SetDualText(_claimAllAdText, claimText);
                    }
                    else
                    {
                        UIThemeConfig.SetDualText(_claimAllAdText, LocalizationService.T("claim_all_cards_ad_used"));
                    }
                }
            }

            for (int i = 0; i < 3; i++)
            {
                _cardIsMech[i] = cards != null && i < cards.Count && cards[i] != null && cards[i].IsMechanical;
            }

            ApplyResponsiveLayout(Screen.width < Screen.height);

            for (int i = 0; i < 3; i++)
            {
                bool has = cards != null && i < cards.Count && cards[i] != null;
                _cardButtons[i].gameObject.SetActive(has);
                if (!has) continue;

                UpgradeCardData up = cards[i];
                bool isMech = up.IsMechanical;
                Color rCol = RarityStyles.GetUiColor(up.rarity);
                if (_cardBgs[i] != null) _cardBgs[i].color = isMech ? MechanicalCardBg : UITheme.BgCard;
                if (_cardOutlines[i] != null)
                {
                    _cardOutlines[i].effectColor = rCol;
                    _cardOutlines[i].effectDistance = isMech ? new Vector2(3f, -3f) : new Vector2(2.5f, -2.5f);
                }
                if (_cardHeaderBands[i] != null)
                {
                    _cardHeaderBands[i].color = new Color(rCol.r, rCol.g, rCol.b, isMech ? 0.34f : 0.22f);
                }
                if (_cardIcons[i] != null)
                {
                    Sprite iconSprite = UpgradeIconProvider.GetIcon(up);
                    _cardIcons[i].sprite = iconSprite;
                    _cardIcons[i].color = Color.white;
                    _cardIcons[i].preserveAspect = true;
                    _cardIcons[i].enabled = iconSprite != null;
                }
                if (_cardRarity[i] != null) _cardRarity[i].color = rCol;
                UIThemeConfig.SetDualText(_cardRarity[i], LocalizationService.T("rarity_" + up.rarity));
                UIThemeConfig.SetDualText(_cardTitle[i], ResolveCardTitle(up));

                if (_cardModBadges[i] != null)
                {
                    _cardModBadges[i].gameObject.SetActive(isMech);
                    if (isMech)
                    {
                        int curStacks = run != null ? run.GetPickedCardStacks(up) : 0;
                        int maxStacks = Mathf.Max(1, up.maxStacks);
                        int nextStack = Mathf.Clamp(curStacks + 1, 1, maxStacks);
                        Color badgeAccent = up.rarity >= Rarity.Legendary ? UIThemeConfig.ScrapGold : UIThemeConfig.TacticalCyan;
                        _cardModBadges[i].color = new Color(badgeAccent.r * 0.22f, badgeAccent.g * 0.22f, badgeAccent.b * 0.22f, 0.96f);
                        if (_cardModBadgeBorders[i] != null) _cardModBadgeBorders[i].effectColor = badgeAccent;
                        if (_cardModBadgeTexts[i] != null)
                        {
                            _cardModBadgeTexts[i].color = badgeAccent;
                            _sb.Clear();
                            _sb.Append(LocalizationService.T("card_mod_badge"));
                            _sb.Append(' ');
                            _sb.Append(nextStack);
                            _sb.Append('/');
                            _sb.Append(maxStacks);
                            UIThemeConfig.SetDualText(_cardModBadgeTexts[i], _sb.ToString());
                        }
                    }
                }

                if (isMech)
                {
                    int curStacks = run != null ? run.GetPickedCardStacks(up) : 0;
                    int nextStack = Mathf.Clamp(curStacks + 1, 1, Mathf.Max(1, up.maxStacks));
                    if (_cardDesc[i] != null) _cardDesc[i].color = UIThemeConfig.TextPrimary;
                    UIThemeConfig.SetDualText(_cardDesc[i], ResolveMechanicalDescription(up, nextStack));
                }
                else
                {
                    if (_cardDesc[i] != null) _cardDesc[i].color = UIThemeConfig.TextSecondary;
                    _sb.Clear();
                    if (up.mods != null)
                    {
                        for (int m = 0; m < up.mods.Count; m++)
                        {
                            if (m > 0) _sb.Append('\n');
                            string valStr = up.mods[m].FormatValueSigned();
                            string statName = StatModifier.GetStatDisplayName(up.mods[m].type);
                            _sb.Append($"<color=#1C9E4D>{valStr}</color>  {statName}");
                        }
                    }
                    UIThemeConfig.SetDualText(_cardDesc[i], _sb.ToString());
                }
            }

            gameObject.SetActive(true);
        }

        private void ApplyHeaderBandLayout(int i, bool isPortrait, bool isMech)
        {
            if (_cardRarity[i] != null)
            {
                RectTransform rRt = _cardRarity[i].rectTransform;
                rRt.anchorMin = Vector2.zero;
                rRt.anchorMax = new Vector2(isMech ? 0.48f : 0.80f, 1f);
                rRt.offsetMin = new Vector2(isPortrait ? 12f : 10f, 2f);
                rRt.offsetMax = new Vector2(-4f, -2f);
            }
            if (_cardModBadges[i] != null)
            {
                RectTransform mRt = _cardModBadges[i].rectTransform;
                mRt.anchorMin = new Vector2(0.49f, isPortrait ? 0.12f : 0.14f);
                mRt.anchorMax = new Vector2(0.81f, isPortrait ? 0.88f : 0.86f);
                mRt.offsetMin = Vector2.zero;
                mRt.offsetMax = new Vector2(-2f, 0f);
            }
            if (_cardHotkeys[i] != null)
            {
                RectTransform hRt = _cardHotkeys[i].rectTransform;
                hRt.anchorMin = new Vector2(0.81f, 0f);
                hRt.anchorMax = Vector2.one;
                hRt.offsetMin = new Vector2(0f, 2f);
                hRt.offsetMax = new Vector2(isPortrait ? -12f : -10f, -2f);
            }
        }

        private static string ResolveCardTitle(UpgradeCardData card)
        {
            if (card == null) return string.Empty;
            if (!string.IsNullOrEmpty(card.titleLocKey))
            {
                string localized = LocalizationService.T(card.titleLocKey);
                if (!string.Equals(localized, card.titleLocKey, System.StringComparison.Ordinal))
                {
                    return localized;
                }
            }
            return card.title.Get();
        }

        private static string ResolveMechanicalDescription(UpgradeCardData card, int nextStack)
        {
            if (card == null) return string.Empty;
            string baseKey = !string.IsNullOrEmpty(card.descLocKey)
                ? card.descLocKey
                : (!string.IsNullOrEmpty(card.upgradeId) ? "card_" + card.upgradeId + "_desc" : null);

            if (!string.IsNullOrEmpty(baseKey))
            {
                string stackKey = baseKey + "_" + nextStack;
                string stackLoc = LocalizationService.T(stackKey);
                if (!string.Equals(stackLoc, stackKey, System.StringComparison.Ordinal))
                {
                    return stackLoc;
                }
                string exactLoc = LocalizationService.T(baseKey);
                if (!string.Equals(exactLoc, baseKey, System.StringComparison.Ordinal))
                {
                    return exactLoc;
                }
            }

            return card.description.Get();
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            if (!gameObject.activeSelf) return;
            if (GameBootstrapper.Instance?.Platform?.IsAdShowing == true) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame && _cardButtons[0].gameObject.activeSelf) RunSessionController.Instance?.SelectUpgradeCard(0);
            else if (kb.digit2Key.wasPressedThisFrame && _cardButtons[1].gameObject.activeSelf) RunSessionController.Instance?.SelectUpgradeCard(1);
            else if (kb.digit3Key.wasPressedThisFrame && _cardButtons[2].gameObject.activeSelf) RunSessionController.Instance?.SelectUpgradeCard(2);
        }
    }
}
