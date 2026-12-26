using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Tank;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI.Modals
{
    /// <summary>
    /// Светлое окно сравнения найденного модуля танка с текущим установленным:
    /// - Названия статов строго в Bulatov, значения строго в AtariFont
    /// - Векторные спрайты стрелок (icon_arrow_up / icon_arrow_down) и мифик-бейджа (icon_star_badge) вместо текстовых символов.
    /// </summary>
    public sealed class PartComparisonModalView : MonoBehaviour
    {
        private TMP_Text _titleText;
        private TMP_Text _newHeaderText;
        private TMP_Text _curHeaderText;
        private Image _newIconFrame;
        private Image _newIconImg;
        private Image _curIconFrame;
        private Image _curIconImg;
        private BeveledBorder _newCardOutline;
        private BeveledBorder _curCardOutline;
        private GameObject _newMythicBadge;
        private TMP_Text _newMythicBadgeText;
        private GameObject _newSynergyPill;
        private TMP_Text _newSynergyPillText;

        private ScrollRect _statsScrollRect;
        private RectTransform _rowsRoot;
        private GameObject _mythicFooterBox;
        private TMP_Text _mythicFooterText;

        private Button _upgradeRarityAdBtn;
        private TMP_Text _upgradeRarityAdText;
        private TMP_Text _equipBtnText;
        private TMP_Text _scrapBtnText;

        private readonly Dictionary<StatType, float> _newMap = new Dictionary<StatType, float>(16);
        private readonly Dictionary<StatType, float> _curMap = new Dictionary<StatType, float>(16);
        private readonly List<GameObject> _spawnedStatRows = new List<GameObject>(12);

        public void Build(Transform parent)
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "Backdrop", UITheme.BgBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var frame = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            var fRt = frame.rectTransform;
            fRt.anchorMin = new Vector2(0.08f, 0.07f);
            fRt.anchorMax = new Vector2(0.92f, 0.93f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            _titleText = UIThemeConfig.CreateText(frame.transform, "Title", LocalizationService.T("part_found_title"), UITypography.Title, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            _titleText.rectTransform.sizeDelta = new Vector2(0f, 46f);

            // Левая карточка (Новая деталь)
            var newCard = UIThemeConfig.CreatePanel(frame.transform, "NewCard", UITheme.BgCard, UITheme.AccentCyanBorder, false);
            _newCardOutline = newCard.GetComponent<BeveledBorder>();
            if (_newCardOutline != null) _newCardOutline.effectDistance = new Vector2(2.5f, -2.5f);
            newCard.rectTransform.anchorMin = new Vector2(0.04f, 0.64f);
            newCard.rectTransform.anchorMax = new Vector2(0.48f, 0.88f);
            newCard.rectTransform.offsetMin = Vector2.zero;
            newCard.rectTransform.offsetMax = Vector2.zero;

            // Иконка новой детали поверх цветной плашки редкости (масштабируется по высоте карточки)
            _newIconFrame = UIThemeConfig.CreatePanel(newCard.transform, "NewIconFrame", UIThemeConfig.SurfaceElevated, UIThemeConfig.TacticalCyan, false, true);
            var nIfRt = _newIconFrame.rectTransform;
            nIfRt.anchorMin = new Vector2(0.03f, 0.08f);
            nIfRt.anchorMax = new Vector2(0.35f, 0.92f);
            nIfRt.offsetMin = Vector2.zero;
            nIfRt.offsetMax = Vector2.zero;
            _newIconImg = UIThemeConfig.CreateIconImage(nIfRt, "NewPartIcon", null, Color.white, new Vector2(128f, 128f));
            _newIconImg.preserveAspect = true;
            UIThemeConfig.StretchFull(_newIconImg.rectTransform, 6f, 6f, 6f, 6f);

            _newHeaderText = UIThemeConfig.CreateText(newCard.transform, "NewTitle", "", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_newHeaderText, UITypography.Subtitle, UITypography.Caption);
            _newHeaderText.rectTransform.anchorMin = new Vector2(0.38f, 0.08f);
            _newHeaderText.rectTransform.anchorMax = new Vector2(0.97f, 0.92f);
            _newHeaderText.rectTransform.offsetMin = Vector2.zero;
            _newHeaderText.rectTransform.offsetMax = Vector2.zero;

            // Графическая плашка МИФ со звездой-спрайтом
            var mythPill = UIThemeConfig.CreatePanel(newCard.transform, "MythicBadge", UIThemeConfig.DangerRed, null, false, true);
            _newMythicBadge = mythPill.gameObject;
            mythPill.rectTransform.anchorMin = new Vector2(1f, 1f);
            mythPill.rectTransform.anchorMax = new Vector2(1f, 1f);
            mythPill.rectTransform.pivot = new Vector2(1f, 1f);
            mythPill.rectTransform.anchoredPosition = new Vector2(-10f, -10f);
            mythPill.rectTransform.sizeDelta = new Vector2(92f, 28f);

            var starSp = UIThemeConfig.CreateIconImage(mythPill.transform, "Star", UIThemeConfig.Assets.StarBadgeIcon, Color.white, new Vector2(18f, 18f));
            starSp.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            starSp.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            starSp.rectTransform.pivot = new Vector2(0f, 0.5f);
            starSp.rectTransform.anchoredPosition = new Vector2(8f, 0f);

            _newMythicBadgeText = UIThemeConfig.CreateText(mythPill.transform, "Label", "МИФ", UITypography.Caption, Color.white, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_newMythicBadgeText.rectTransform, 26f, 2f, 6f, 2f);

            // Зелёная метка активации/усиления синергии
            var synPill = UIThemeConfig.CreatePanel(newCard.transform, "SynergyPreviewBadge", new Color(0.05f, 0.28f, 0.18f, 0.96f), UIThemeConfig.HpGreen, false, true);
            _newSynergyPill = synPill.gameObject;
            synPill.rectTransform.anchorMin = new Vector2(0.38f, 0.04f);
            synPill.rectTransform.anchorMax = new Vector2(0.97f, 0.24f);
            synPill.rectTransform.offsetMin = Vector2.zero;
            synPill.rectTransform.offsetMax = Vector2.zero;

            _newSynergyPillText = UIThemeConfig.CreateText(synPill.transform, "Label", "", UITypography.Caption, UIThemeConfig.HpGreen, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_newSynergyPillText, UITypography.Caption, UITypography.Caption);
            UIThemeConfig.StretchFull(_newSynergyPillText.rectTransform, 8f, 2f, 8f, 2f);
            _newSynergyPill.SetActive(false);

            // Правая карточка (Текущая деталь)
            var curCard = UIThemeConfig.CreatePanel(frame.transform, "CurCard", UITheme.BgCard, UITheme.BorderNeutral, false);
            _curCardOutline = curCard.GetComponent<BeveledBorder>();
            curCard.rectTransform.anchorMin = new Vector2(0.52f, 0.64f);
            curCard.rectTransform.anchorMax = new Vector2(0.96f, 0.88f);
            curCard.rectTransform.offsetMin = Vector2.zero;
            curCard.rectTransform.offsetMax = Vector2.zero;

            // Иконка текущей детали поверх цветной плашки редкости (масштабируется по высоте карточки)
            _curIconFrame = UIThemeConfig.CreatePanel(curCard.transform, "CurIconFrame", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            var cIfRt = _curIconFrame.rectTransform;
            cIfRt.anchorMin = new Vector2(0.03f, 0.08f);
            cIfRt.anchorMax = new Vector2(0.35f, 0.92f);
            cIfRt.offsetMin = Vector2.zero;
            cIfRt.offsetMax = Vector2.zero;
            _curIconImg = UIThemeConfig.CreateIconImage(cIfRt, "CurPartIcon", null, Color.white, new Vector2(128f, 128f));
            _curIconImg.preserveAspect = true;
            UIThemeConfig.StretchFull(_curIconImg.rectTransform, 6f, 6f, 6f, 6f);

            _curHeaderText = UIThemeConfig.CreateText(curCard.transform, "CurTitle", "", UITypography.Subtitle, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_curHeaderText, UITypography.Subtitle, UITypography.Caption);
            _curHeaderText.rectTransform.anchorMin = new Vector2(0.38f, 0.08f);
            _curHeaderText.rectTransform.anchorMax = new Vector2(0.97f, 0.92f);
            _curHeaderText.rectTransform.offsetMin = Vector2.zero;
            _curHeaderText.rectTransform.offsetMax = Vector2.zero;

            // Таблица сравнения посередине со скроллом (raycastTarget = true для колеса мыши/тачпада/тача)
            var statsBox = UIThemeConfig.CreatePanel(frame.transform, "StatsComparison", UITheme.BgInset, UITheme.BorderNeutral, true);
            statsBox.rectTransform.anchorMin = new Vector2(0.04f, 0.30f);
            statsBox.rectTransform.anchorMax = new Vector2(0.96f, 0.615f);
            statsBox.rectTransform.offsetMin = Vector2.zero;
            statsBox.rectTransform.offsetMax = Vector2.zero;

            _statsScrollRect = statsBox.gameObject.AddComponent<ScrollRect>();
            UIThemeConfig.ConfigureScrollRect(_statsScrollRect, ScrollRect.MovementType.Clamped);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(statsBox.transform, false);
            var viewportImg = viewportGo.GetComponent<Image>();
            viewportImg.color = new Color(1f, 1f, 1f, 0.001f);
            viewportImg.raycastTarget = true;
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(viewportRt, 16f, 8f, 24f, 8f);
            _statsScrollRect.viewport = viewportRt;

            var rowsGo = new GameObject("RowsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rowsGo.transform.SetParent(viewportGo.transform, false);
            _rowsRoot = rowsGo.GetComponent<RectTransform>();
            _rowsRoot.anchorMin = new Vector2(0f, 1f);
            _rowsRoot.anchorMax = new Vector2(1f, 1f);
            _rowsRoot.pivot = new Vector2(0.5f, 1f);
            _rowsRoot.anchoredPosition = Vector2.zero;
            _rowsRoot.sizeDelta = Vector2.zero;
            _statsScrollRect.content = _rowsRoot;

            var vl = rowsGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 6f;
            vl.padding = new RectOffset(0, 0, 4, 10);
            vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var csf = rowsGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UIThemeConfig.AttachVerticalScrollbar(_statsScrollRect, statsBox.transform, 8f, 8f, 8f, 8f, autoHide: true);

            // Плашка мифического описания под статами
            var mythFooter = UIThemeConfig.CreatePanel(frame.transform, "MythicDescFooter", UIThemeConfig.MythicFooterBg, UIThemeConfig.DangerRed, false, true);
            _mythicFooterBox = mythFooter.gameObject;
            mythFooter.rectTransform.anchorMin = new Vector2(0.04f, 0.22f);
            mythFooter.rectTransform.anchorMax = new Vector2(0.96f, 0.29f);
            mythFooter.rectTransform.offsetMin = Vector2.zero;
            mythFooter.rectTransform.offsetMax = Vector2.zero;

            var fStar = UIThemeConfig.CreateIconImage(mythFooter.transform, "Star", UIThemeConfig.Assets.StarBadgeIcon, UIThemeConfig.DangerRed, new Vector2(24f, 24f));
            fStar.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            fStar.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            fStar.rectTransform.pivot = new Vector2(0f, 0.5f);
            fStar.rectTransform.anchoredPosition = new Vector2(16f, 0f);

            _mythicFooterText = UIThemeConfig.CreateText(mythFooter.transform, "MythicText", "", UITypography.Body, UIThemeConfig.DangerRed, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_mythicFooterText, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_mythicFooterText.rectTransform, 48f, 4f, 16f, 4f);

            // Кнопка RV: «Редкость +1 (Видео)» (1 раз за забег)
            var upgBtn = UIThemeConfig.CreateButton(frame.transform, "UpgradeRarityAdBtn", "", UITheme.AccentShard, UITheme.TextOnAccent, UITypography.Body, UITheme.AccentShardBorder);
            UITypography.ApplyAutoSize(upgBtn.label, UITypography.Body, UITypography.Caption);
            var upgRt = upgBtn.button.GetComponent<RectTransform>();
            upgRt.anchorMin = new Vector2(0.20f, 0.145f);
            upgRt.anchorMax = new Vector2(0.80f, 0.21f);
            upgRt.offsetMin = Vector2.zero;
            upgRt.offsetMax = Vector2.zero;
            _upgradeRarityAdBtn = upgBtn.button;
            _upgradeRarityAdText = upgBtn.label;
            _upgradeRarityAdBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.TryUpgradePendingPartRarityViaRewardedAd();
            });
            _upgradeRarityAdBtn.gameObject.SetActive(false);

            // Кнопки Установить / Разобрать
            var eqBtn = UIThemeConfig.CreateButton(frame.transform, "EquipBtn", LocalizationService.T("equip_btn"), UIThemeConfig.HpGreen, Color.white, UITypography.Subtitle);
            UITypography.ApplyAutoSize(eqBtn.label, UITypography.Subtitle, UITypography.Body);
            var eqRt = eqBtn.button.GetComponent<RectTransform>();
            eqRt.anchorMin = new Vector2(0.04f, 0.025f);
            eqRt.anchorMax = new Vector2(0.48f, 0.125f);
            eqRt.offsetMin = Vector2.zero;
            eqRt.offsetMax = Vector2.zero;
            _equipBtnText = eqBtn.label;
            eqBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.EquipPendingPart();
            });

            var scBtn = UIThemeConfig.CreateButton(frame.transform, "ScrapBtn", LocalizationService.T("scrap_btn"), UIThemeConfig.ActionAmber, Color.white, UITypography.Body);
            UITypography.ApplyAutoSize(scBtn.label, UITypography.Body, UITypography.Caption);
            var scRt = scBtn.button.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0.52f, 0.025f);
            scRt.anchorMax = new Vector2(0.96f, 0.125f);
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;
            _scrapBtnText = scBtn.label;
            scBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.ScrapPendingPart();
            });

            gameObject.SetActive(false);
        }

        public void Show(TankPartData newPart, int scrapXp, int scrapCoins)
        {
            if (newPart == null) return;
            var run = RunSessionController.Instance;
            TankPartData curPart = null;
            if (run != null && run.TankAssembler != null)
            {
                curPart = newPart.SlotType switch
                {
                    PartSlotType.Hull => run.TankAssembler.HullData,
                    PartSlotType.Turret => run.TankAssembler.TurretData,
                    _ => run.TankAssembler.WeaponData
                };
            }

            UIThemeConfig.SetDualText(_titleText, LocalizationService.T("part_found_title"));
            UIThemeConfig.SetDualText(_equipBtnText, LocalizationService.T("equip_btn"));
            UIThemeConfig.SetDualText(_scrapBtnText, LocalizationService.Format("scrap_btn", scrapXp, scrapCoins));

            if (_upgradeRarityAdBtn != null)
            {
                TankPartData upgradedVariant = null;
                bool canUpgrade = run != null && run.CanUpgradePendingPartRarity(out upgradedVariant) && upgradedVariant != null;
                _upgradeRarityAdBtn.gameObject.SetActive(canUpgrade);
                _upgradeRarityAdBtn.interactable = canUpgrade;
                if (canUpgrade)
                {
                    UIThemeConfig.SetDualText(_upgradeRarityAdText,
                        LocalizationService.Format("upgrade_part_rarity_ad_btn",
                            LocalizationService.T("rarity_" + newPart.rarity),
                            LocalizationService.T("rarity_" + upgradedVariant.rarity)));
                }
            }

            Color newCol = RarityStyles.GetUiColor(newPart.rarity);
            string newHex = ColorUtility.ToHtmlStringRGB(newCol);
            _newCardOutline.effectColor = newCol;
            ApplyPartIcon(_newIconFrame, _newIconImg, newPart, newCol);
            UIThemeConfig.SetDualText(_newHeaderText, $"{LocalizationService.T("cmp_new")}:\n<color=#{newHex}>{newPart.title.Get()} ({LocalizationService.T("rarity_" + newPart.rarity)})</color>");

            bool isMythic = newPart.rarity == Rarity.Mythic || newPart.mythicAbility != MythicAbilityId.None;
            _newMythicBadge.SetActive(isMythic);
            if (isMythic) UIThemeConfig.SetDualText(_newMythicBadgeText, LocalizationService.T("mythic_tag"));

            if (_newSynergyPill != null)
            {
                TankHullData ch = run != null && run.TankAssembler != null ? run.TankAssembler.HullData : null;
                TankTurretData ct = run != null && run.TankAssembler != null ? run.TankAssembler.TurretData : null;
                TankWeaponData cw = run != null && run.TankAssembler != null ? run.TankAssembler.WeaponData : null;
                DroneData dr = run != null ? run.RunActiveDroneData : null;
                bool hasSynGain = BuildSynergyEvaluator.PreviewPartUpgrade(ch, ct, cw, dr, newPart, out BuildSynergyId synId, out int nextTier);
                _newSynergyPill.SetActive(hasSynGain);
                _newHeaderText.rectTransform.anchorMin = new Vector2(0.38f, hasSynGain ? 0.26f : 0.08f);
                if (hasSynGain && _newSynergyPillText != null)
                {
                    string synName = LocalizationService.T(BuildSynergyEvaluator.GetNameLocKey(synId));
                    UIThemeConfig.SetDualText(_newSynergyPillText, LocalizationService.Format("part_cmp_synergy_gain", synName, nextTier >= 2 ? "3/3" : "2/3"));
                }
            }

            if (curPart != null)
            {
                Color curCol = RarityStyles.GetUiColor(curPart.rarity);
                string curHex = ColorUtility.ToHtmlStringRGB(curCol);
                _curCardOutline.effectColor = curCol;
                ApplyPartIcon(_curIconFrame, _curIconImg, curPart, curCol);
                UIThemeConfig.SetDualText(_curHeaderText, $"{LocalizationService.T("cmp_current")}:\n<color=#{curHex}>{curPart.title.Get()} ({LocalizationService.T("rarity_" + curPart.rarity)})</color>");
            }
            else
            {
                _curCardOutline.effectColor = UIThemeConfig.BorderSubtle;
                ApplyPartIcon(_curIconFrame, _curIconImg, null, UIThemeConfig.BorderSubtle);
                UIThemeConfig.SetDualText(_curHeaderText, LocalizationService.T("nothing_equipped"));
            }

            // Сначала активируем окно, чтобы RectTransform/Viewport получили актуальные размеры перед расчётом контента
            gameObject.SetActive(true);
            BuildComparisonRows(newPart, curPart);
            Canvas.ForceUpdateCanvases();
            if (_rowsRoot != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_rowsRoot);
            if (_statsScrollRect != null)
            {
                _statsScrollRect.StopMovement();
                _statsScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void Hide() => gameObject.SetActive(false);

        private static void ApplyPartIcon(Image frame, Image iconImg, TankPartData part, Color rarityColor)
        {
            if (frame != null)
            {
                frame.color = new Color(rarityColor.r * 0.22f, rarityColor.g * 0.22f, rarityColor.b * 0.22f, 0.96f);
                var border = frame.GetComponent<BeveledBorder>();
                if (border != null) border.effectColor = rarityColor;
            }
            if (iconImg == null) return;
            Sprite sp = PartIconProvider.GetIcon(part);
            iconImg.sprite = sp;
            iconImg.gameObject.SetActive(sp != null);
        }

        private void BuildComparisonRows(TankPartData newPart, TankPartData curPart)
        {
            for (int i = 0; i < _spawnedStatRows.Count; i++)
            {
                if (_spawnedStatRows[i] != null)
                {
                    _spawnedStatRows[i].SetActive(false);
                    _spawnedStatRows[i].transform.SetParent(null, false);
                    Destroy(_spawnedStatRows[i]);
                }
            }
            _spawnedStatRows.Clear();

            _newMap.Clear();
            _curMap.Clear();
            if (newPart.mods != null) foreach (var m in newPart.mods) _newMap[m.type] = (_newMap.TryGetValue(m.type, out float oldV) ? oldV : 0f) + m.value;
            if (curPart != null && curPart.mods != null) foreach (var m in curPart.mods) _curMap[m.type] = (_curMap.TryGetValue(m.type, out float oldC) ? oldC : 0f) + m.value;

            TankWeaponData newWeapon = newPart as TankWeaponData;
            TankWeaponData curWeapon = curPart as TankWeaponData;
            bool newIsLaser = newWeapon != null && IsLaserWeapon(newWeapon);
            bool curIsLaser = curWeapon != null && IsLaserWeapon(curWeapon);
            bool newIsRail = newWeapon != null && newWeapon.fireMode == WeaponFireMode.HitscanRailBeam && !newIsLaser;
            bool curIsRail = curWeapon != null && curWeapon.fireMode == WeaponFireMode.HitscanRailBeam && !curIsLaser;
            bool newIsInstant = newIsRail || newIsLaser;
            bool curIsInstant = curIsRail || curIsLaser;
            bool anyRail = newIsRail || curIsRail;
            bool anyInstant = newIsInstant || curIsInstant;

            foreach (StatType t in Enum.GetValues(typeof(StatType)))
            {
                bool hasN = _newMap.TryGetValue(t, out float nv);
                bool hasC = _curMap.TryGetValue(t, out float cv);
                bool isOverrideStat = (anyInstant && t == StatType.ProjectileSpeed) || (anyRail && (t == StatType.Pierce || t == StatType.Projectiles)) || (anyInstant && t == StatType.Projectiles);
                if (!hasN && !hasC && !isOverrideStat) continue;

                var rowGo = new GameObject("StatRow_" + t, typeof(RectTransform), typeof(LayoutElement));
                rowGo.transform.SetParent(_rowsRoot, false);
                var le = rowGo.GetComponent<LayoutElement>();
                le.preferredHeight = 36f;
                le.minHeight = 32f;
                var rRt = rowGo.GetComponent<RectTransform>();

                bool better;
                bool worse;
                string newValText;
                string curValText;
                bool newIsLabel = false;
                bool curIsLabel = false;

                if (anyInstant && t == StatType.ProjectileSpeed)
                {
                    // Рельсовая пушка и лазеры: мгновенный луч (без символа ∞ для совместимости глифов TMP).
                    string instLabel = LocalizationService.T("stat_val_instant");
                    newValText = newIsInstant ? instLabel : (hasN ? FormatStat(t, nv) : "0");
                    curValText = curIsInstant ? instLabel : (hasC ? FormatStat(t, cv) : "0");
                    newIsLabel = newIsInstant;
                    curIsLabel = curIsInstant;
                    better = newIsInstant && !curIsInstant;
                    worse = !newIsInstant && curIsInstant;
                }
                else if (anyRail && t == StatType.Pierce)
                {
                    string pierceAllLabel = LocalizationService.T("stat_val_pierce_all");
                    newValText = newIsRail ? pierceAllLabel : (hasN ? FormatStat(t, nv) : "0");
                    curValText = curIsRail ? pierceAllLabel : (hasC ? FormatStat(t, cv) : "0");
                    newIsLabel = newIsRail;
                    curIsLabel = curIsRail;
                    better = newIsRail && !curIsRail;
                    worse = !newIsRail && curIsRail;
                }
                else if (anyInstant && t == StatType.Projectiles)
                {
                    int newCount = ResolveWeaponProjectileCount(newWeapon, nv);
                    int curCount = ResolveWeaponProjectileCount(curWeapon, cv);
                    newValText = newCount.ToString();
                    curValText = curCount.ToString();
                    better = newCount > curCount;
                    worse = newCount < curCount;
                }
                else
                {
                    float diff = nv - cv;
                    better = diff > 0.0005f;
                    worse = diff < -0.0005f;
                    newValText = hasN ? FormatStat(t, nv) : "0";
                    curValText = hasC ? FormatStat(t, cv) : "0";
                }

                Color newValColor = better ? UIThemeConfig.HpGreen : (worse ? UIThemeConfig.DangerRed : UIThemeConfig.TextPrimary);
                var newValTmp = newIsLabel
                    ? UIThemeConfig.CreateText(rRt, "NewVal", newValText, UITypography.Body, newValColor, TextAlignmentOptions.Right, true, FontStyles.Bold)
                    : UIThemeConfig.CreateDigitsText(rRt, "NewVal", newValText, UITypography.Body, newValColor, TextAlignmentOptions.Right);
                newValTmp.textWrappingMode = TextWrappingModes.NoWrap;
                newValTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
                newValTmp.rectTransform.anchorMax = new Vector2(0.28f, 1f);
                newValTmp.rectTransform.offsetMin = Vector2.zero;
                newValTmp.rectTransform.offsetMax = new Vector2(-8f, 0f);

                if (better || worse)
                {
                    Sprite arrowSp = better ? UIThemeConfig.Assets.ArrowUpIcon : UIThemeConfig.Assets.ArrowDownIcon;
                    var arrowImg = UIThemeConfig.CreateIconImage(rRt, "Arrow", arrowSp, newValColor, new Vector2(18f, 18f));
                    arrowImg.rectTransform.anchorMin = new Vector2(0.30f, 0.5f);
                    arrowImg.rectTransform.anchorMax = new Vector2(0.30f, 0.5f);
                    arrowImg.rectTransform.anchoredPosition = Vector2.zero;
                }

                var nameTmp = UIThemeConfig.CreateText(rRt, "StatName", StatModifier.GetStatDisplayName(t), UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
                UITypography.ApplyAutoSize(nameTmp, UITypography.Body, UITypography.Caption);
                nameTmp.rectTransform.anchorMin = new Vector2(0.33f, 0f);
                nameTmp.rectTransform.anchorMax = new Vector2(0.69f, 1f);
                nameTmp.rectTransform.offsetMin = Vector2.zero;
                nameTmp.rectTransform.offsetMax = Vector2.zero;

                var curValTmp = curIsLabel
                    ? UIThemeConfig.CreateText(rRt, "CurVal", curValText, UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold)
                    : UIThemeConfig.CreateDigitsText(rRt, "CurVal", curValText, UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left);
                curValTmp.textWrappingMode = TextWrappingModes.NoWrap;
                curValTmp.rectTransform.anchorMin = new Vector2(0.71f, 0f);
                curValTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
                curValTmp.rectTransform.offsetMin = new Vector2(8f, 0f);
                curValTmp.rectTransform.offsetMax = Vector2.zero;

                _spawnedStatRows.Add(rowGo);
            }

            bool showMythFooter = newPart.mythicAbility != MythicAbilityId.None && !string.IsNullOrEmpty(newPart.description.Get());
            _mythicFooterBox.SetActive(showMythFooter);
            if (showMythFooter)
            {
                UIThemeConfig.SetDualText(_mythicFooterText, newPart.description.Get());
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_rowsRoot);
        }

        private static bool IsLaserWeapon(TankWeaponData weapon)
        {
            if (weapon == null) return false;
            return weapon.fireArchetype == WeaponFireArchetype.LaserBeam
                || weapon.fireArchetype == WeaponFireArchetype.LaserBurst
                || weapon.fireArchetype == WeaponFireArchetype.LaserPrism;
        }

        private static int ResolveWeaponProjectileCount(TankWeaponData weapon, float bonusValue)
        {
            if (weapon != null)
            {
                if (weapon.fireMode == WeaponFireMode.HitscanRailBeam) return 1;
                switch (weapon.fireArchetype)
                {
                    case WeaponFireArchetype.LaserBeam: return 1;
                    case WeaponFireArchetype.LaserBurst: return 3;
                    case WeaponFireArchetype.LaserPrism: return 3;
                    case WeaponFireArchetype.RocketSwarm: return Mathf.Max(3, 1 + Mathf.RoundToInt(bonusValue));
                    case WeaponFireArchetype.RocketSalvo: return Mathf.Max(4, 1 + Mathf.RoundToInt(bonusValue));
                }
            }
            int count = Mathf.Max(1, 1 + Mathf.RoundToInt(bonusValue));
            if (weapon != null && weapon.fireMode == WeaponFireMode.BuckshotSpread && count < 3)
            {
                count = 3;
            }
            return count;
        }

        private static string FormatStat(StatType t, float val)
        {
            var m = new StatModifier
            {
                type = t,
                value = val,
                isPercent = Mathf.Abs(val) < 1.5f &&
                            t != StatType.MaxHp && t != StatType.MoveSpeed &&
                            t != StatType.Projectiles && t != StatType.Pierce &&
                            t != StatType.MagnetRadius && t != StatType.BlastRadius && t != StatType.Regen
            };
            return m.FormatValueSigned();
        }

        private void Update()
        {
            if (!gameObject.activeSelf) return;
            if (GameBootstrapper.Instance?.Platform?.IsAdShowing == true) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) RunSessionController.Instance?.EquipPendingPart();
            else if (kb.digit2Key.wasPressedThisFrame) RunSessionController.Instance?.ScrapPendingPart();
        }
    }
}
