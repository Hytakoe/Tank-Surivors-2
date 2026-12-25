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
        private readonly BeveledBorder[] _cardOutlines = new BeveledBorder[3];
        private readonly UnityEngine.UI.Image[] _cardHeaderBands = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Image[] _cardIcons = new UnityEngine.UI.Image[3];
        private readonly TMP_Text[] _cardRarity = new TMP_Text[3];
        private readonly TMP_Text[] _cardTitle = new TMP_Text[3];
        private readonly TMP_Text[] _cardDesc = new TMP_Text[3];

        private RectTransform _cardsContainer;
        private TMP_Text _titleText;
        private UnityEngine.UI.Button _rerollAdBtn;
        private TMP_Text _rerollAdText;
        private UnityEngine.UI.Button _claimAllAdBtn;
        private TMP_Text _claimAllAdText;
        private readonly StringBuilder _sb = new StringBuilder(160);

        public void Build(Transform parent)
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "Backdrop", UIThemeConfig.ModalBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var frame = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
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
                var cardBtnTuple = UIThemeConfig.CreateButton(_cardsContainer, "Card_" + i, string.Empty, UIThemeConfig.SurfaceCard, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
                _cardButtons[i] = cardBtnTuple.button;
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
                UITypography.ApplyAutoSize(_cardRarity[i], UITypography.Body, UITypography.Caption);
                UIThemeConfig.StretchFull(_cardRarity[i].rectTransform, 14f, 2f, 54f, 2f);

                var hotkey = UIThemeConfig.CreateDigitsText(band.transform, "Hotkey", $"[{i + 1}]", UITypography.Body, Color.white, TextAlignmentOptions.Right);
                UIThemeConfig.StretchFull(hotkey.rectTransform, 14f, 2f, 14f, 2f);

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
                    if (_cardIcons[i] != null)
                    {
                        var iRt = _cardIcons[i].rectTransform;
                        iRt.anchorMin = new Vector2(0.04f, 0.12f);
                        iRt.anchorMax = new Vector2(0.22f, 0.70f);
                        iRt.offsetMin = Vector2.zero;
                        iRt.offsetMax = Vector2.zero;
                    }
                    if (_cardTitle[i] != null)
                    {
                        var tRt = _cardTitle[i].rectTransform;
                        tRt.anchorMin = new Vector2(0.25f, 0.42f);
                        tRt.anchorMax = new Vector2(0.96f, 0.72f);
                        tRt.offsetMin = Vector2.zero;
                        tRt.offsetMax = Vector2.zero;
                        _cardTitle[i].alignment = TextAlignmentOptions.Left;
                    }
                    if (_cardDesc[i] != null)
                    {
                        var dRt = _cardDesc[i].rectTransform;
                        dRt.anchorMin = new Vector2(0.25f, 0.08f);
                        dRt.anchorMax = new Vector2(0.96f, 0.42f);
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
                    if (_cardIcons[i] != null)
                    {
                        var iRt = _cardIcons[i].rectTransform;
                        iRt.anchorMin = new Vector2(0.24f, 0.51f);
                        iRt.anchorMax = new Vector2(0.76f, 0.79f);
                        iRt.offsetMin = Vector2.zero;
                        iRt.offsetMax = Vector2.zero;
                    }
                    if (_cardTitle[i] != null)
                    {
                        var tRt = _cardTitle[i].rectTransform;
                        tRt.anchorMin = new Vector2(0.06f, 0.30f);
                        tRt.anchorMax = new Vector2(0.94f, 0.49f);
                        tRt.offsetMin = Vector2.zero;
                        tRt.offsetMax = Vector2.zero;
                        _cardTitle[i].alignment = TextAlignmentOptions.Center;
                    }
                    if (_cardDesc[i] != null)
                    {
                        var dRt = _cardDesc[i].rectTransform;
                        dRt.anchorMin = new Vector2(0.06f, 0.06f);
                        dRt.anchorMax = new Vector2(0.94f, 0.29f);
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

            ApplyResponsiveLayout(Screen.width < Screen.height);

            for (int i = 0; i < 3; i++)
            {
                bool has = cards != null && i < cards.Count && cards[i] != null;
                _cardButtons[i].gameObject.SetActive(has);
                if (!has) continue;

                UpgradeCardData up = cards[i];
                Color rCol = RarityStyles.GetUiColor(up.rarity);
                if (_cardOutlines[i] != null) _cardOutlines[i].effectColor = rCol;
                if (_cardHeaderBands[i] != null) _cardHeaderBands[i].color = new Color(rCol.r, rCol.g, rCol.b, 0.22f);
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
                UIThemeConfig.SetDualText(_cardTitle[i], up.title.Get());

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

            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            if (!gameObject.activeSelf) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame && _cardButtons[0].gameObject.activeSelf) RunSessionController.Instance?.SelectUpgradeCard(0);
            else if (kb.digit2Key.wasPressedThisFrame && _cardButtons[1].gameObject.activeSelf) RunSessionController.Instance?.SelectUpgradeCard(1);
            else if (kb.digit3Key.wasPressedThisFrame && _cardButtons[2].gameObject.activeSelf) RunSessionController.Instance?.SelectUpgradeCard(2);
        }
    }
}
