using Game.Core;
using Game.Meta;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Процедурный экран уникальных испытаний (Special Challenges) в стиле ангара.
    /// Карточки создаются один раз при Build() и обновляются без лишних аллокаций.
    /// </summary>
    public sealed class ChallengesModalView : MonoBehaviour
    {
        private static readonly Color ChallengesAccent = new Color(0.56f, 0.36f, 0.98f, 1f);
        private static readonly Color AvailableCardBg = new Color(0.118f, 0.157f, 0.212f, 0.96f);
        private static readonly Color ClaimableCardBg = new Color(0.16f, 0.14f, 0.26f, 0.98f);
        private static readonly Color ClaimedCardBg = new Color(0.08f, 0.18f, 0.15f, 0.95f);
        private static readonly Color ClaimableBorderBase = new Color(0.961f, 0.620f, 0.043f, 1f);
        private static readonly Color ClaimableBorderPulse = new Color(1f, 0.92f, 0.50f, 1f);

        private sealed class ChallengeCardRefs
        {
            public string ChallengeId;
            public RectTransform Root;
            public LayoutElement Layout;
            public Image Bg;
            public BeveledBorder Border;
            public Image AccentStrip;
            public RectTransform TextBlock;
            public TMP_Text TitleLabel;
            public Image TargetPillBg;
            public TMP_Text TargetLabel;
            public TMP_Text ConditionLabel;
            public TMP_Text RewardLabel;
            public RectTransform ActionSlot;
            public Button ActionBtn;
            public Image ActionBtnBg;
            public TMP_Text ActionBtnLabel;
            public GameObject ClaimedPill;
            public Image ClaimedIcon;
            public TMP_Text ClaimedLabel;
            public ChallengeCardStatus Status;
        }

        private RectTransform _panelRt;
        private ScrollRect _scrollRect;
        private RectTransform _contentRt;
        private TMP_Text _titleLabel;
        private TMP_Text _progressLabel;
        private TMP_Text _passiveSummaryLabel;
        private TMP_Text _closeLabel;
        private ChallengeCardRefs[] _cards;

        private bool _isBuilt;
        private bool _isPortrait;

        public void Build(Transform parent)
        {
            if (_isBuilt) return;
            _isBuilt = true;

            if (transform.parent != parent) transform.SetParent(parent, false);
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            UIThemeConfig.StretchFull(rootRt);

            var backdropImg = GetComponent<Image>();
            if (backdropImg == null) backdropImg = gameObject.AddComponent<Image>();
            backdropImg.color = UIThemeConfig.ModalBackdrop;
            backdropImg.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UIThemeConfig.SurfaceDark, ChallengesAccent, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1020f, 650f);

            // Заголовок и прогресс
            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", 34f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleLabel.enableAutoSizing = true;
            _titleLabel.fontSizeMin = 20f;
            _titleLabel.fontSizeMax = 34f;
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _titleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var progPill = UIThemeConfig.CreatePanel(_panelRt, "ProgressPill", UIThemeConfig.SurfaceCard, UIThemeConfig.ActionAmber, false, true);
            progPill.rectTransform.anchorMin = new Vector2(0.64f, 1f);
            progPill.rectTransform.anchorMax = new Vector2(0.90f, 1f);
            progPill.rectTransform.pivot = new Vector2(0.5f, 1f);
            progPill.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            progPill.rectTransform.sizeDelta = new Vector2(0f, 40f);
            _progressLabel = UIThemeConfig.CreateText(progPill.transform, "ProgressText", "", 18f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _progressLabel.enableAutoSizing = true;
            _progressLabel.fontSizeMin = 12f;
            _progressLabel.fontSizeMax = 18f;
            UIThemeConfig.StretchFull(_progressLabel.rectTransform, 10f, 2f, 10f, 2f);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 20f, UIThemeConfig.BorderSubtle);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-16f, -16f);
            xRt.sizeDelta = new Vector2(46f, 44f);
            xBtn.button.onClick.AddListener(Hide);

            // Компактная сводка уже активных постоянных бонусов от испытаний
            var summaryBar = UIThemeConfig.CreatePanel(_panelRt, "PassiveSummaryBar", new Color(0.08f, 0.16f, 0.22f, 0.96f), UIThemeConfig.TacticalCyan, false, true);
            var sbRt = summaryBar.rectTransform;
            sbRt.anchorMin = new Vector2(0.03f, 1f);
            sbRt.anchorMax = new Vector2(0.97f, 1f);
            sbRt.pivot = new Vector2(0.5f, 1f);
            sbRt.anchoredPosition = new Vector2(0f, -68f);
            sbRt.sizeDelta = new Vector2(0f, 42f);

            _passiveSummaryLabel = UIThemeConfig.CreateText(summaryBar.transform, "PassiveSummaryText", "", 17f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _passiveSummaryLabel.enableAutoSizing = true;
            _passiveSummaryLabel.fontSizeMin = 12f;
            _passiveSummaryLabel.fontSizeMax = 18f;
            _passiveSummaryLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_passiveSummaryLabel.rectTransform, 14f, 4f, 14f, 4f);

            // Список карточек со скроллом (использует единую пониженную чувствительность UIThemeConfig.DefaultScrollSensitivity)
            var scrollGo = new GameObject("ChallengesScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = new Color(0.05f, 0.08f, 0.13f, 0.48f);
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = Image.Type.Sliced;
            }
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.03f, 0f);
            sRt.anchorMax = new Vector2(0.97f, 1f);
            sRt.offsetMin = new Vector2(0f, 90f);
            sRt.offsetMax = new Vector2(0f, -120f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = viewportGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 0f, 0f, 14f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0f, 1f);
            _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.offsetMin = Vector2.zero;
            _contentRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 10f;
            vl.padding = new RectOffset(10, 10, 10, 10);
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = vpRt;
            _scrollRect.content = _contentRt;
            UIThemeConfig.ConfigureScrollRect(_scrollRect, ScrollRect.MovementType.Clamped);
            UIThemeConfig.AttachVerticalScrollbar(_scrollRect, scrollGo.transform, 8f, 4f, 8f, 8f, autoHide: true);

            int count = SpecialChallengeService.ChallengeCount;
            _cards = new ChallengeCardRefs[count];
            for (int i = 0; i < count; i++)
            {
                ref readonly SpecialChallengeDefinition def = ref SpecialChallengeService.GetByIndex(i);
                _cards[i] = CreateChallengeCard(_contentRt, in def);
            }

            // Нижняя кнопка закрытия
            var closeBtn = UIThemeConfig.CreateButton(_panelRt, "CloseBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 21f, UIThemeConfig.BorderSubtle);
            var clRt = closeBtn.button.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.5f, 0f);
            clRt.anchorMax = new Vector2(0.5f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.anchoredPosition = new Vector2(0f, 16f);
            clRt.sizeDelta = new Vector2(260f, 58f);
            _closeLabel = closeBtn.label;
            closeBtn.button.onClick.AddListener(Hide);

            EventBus.Subscribe<ChallengeStateChangedEvent>(OnChallengeStateChanged);
            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<ChallengeStateChangedEvent>(OnChallengeStateChanged);
        }

        private ChallengeCardRefs CreateChallengeCard(Transform parent, in SpecialChallengeDefinition def)
        {
            var refs = new ChallengeCardRefs
            {
                ChallengeId = def.Id
            };

            var bg = UIThemeConfig.CreatePanel(parent, "ChallengeCard_" + def.Id, AvailableCardBg, UIThemeConfig.BorderSubtle, true);
            refs.Root = bg.rectTransform;
            refs.Bg = bg;
            refs.Border = bg.GetComponent<BeveledBorder>();

            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 132f;
            le.minHeight = 126f;
            refs.Layout = le;

            refs.AccentStrip = UIThemeConfig.CreateRarityStrip(refs.Root, ChallengesAccent, 7f, 3f);

            refs.TextBlock = UIThemeConfig.CreateRect(refs.Root, "TextBlock");

            refs.TitleLabel = UIThemeConfig.CreateText(refs.TextBlock, "Title", "", 22f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            refs.TitleLabel.enableAutoSizing = true;
            refs.TitleLabel.fontSizeMin = 16f;
            refs.TitleLabel.fontSizeMax = 22f;
            refs.TitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            refs.TitleLabel.rectTransform.anchorMin = new Vector2(0f, 0.68f);
            refs.TitleLabel.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            refs.TitleLabel.rectTransform.offsetMin = Vector2.zero;
            refs.TitleLabel.rectTransform.offsetMax = Vector2.zero;

            var targetPill = UIThemeConfig.CreatePanel(refs.TextBlock, "TargetPill", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            refs.TargetPillBg = targetPill;
            var tpRt = targetPill.rectTransform;
            tpRt.anchorMin = new Vector2(0.69f, 0.71f);
            tpRt.anchorMax = new Vector2(1f, 0.97f);
            tpRt.offsetMin = Vector2.zero;
            tpRt.offsetMax = Vector2.zero;

            refs.TargetLabel = UIThemeConfig.CreateText(targetPill.transform, "TargetText", "", 13f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            refs.TargetLabel.enableAutoSizing = true;
            refs.TargetLabel.fontSizeMin = 10f;
            refs.TargetLabel.fontSizeMax = 14f;
            refs.TargetLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(refs.TargetLabel.rectTransform, 6f, 2f, 6f, 2f);

            refs.ConditionLabel = UIThemeConfig.CreateText(refs.TextBlock, "Condition", "", 16f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            refs.ConditionLabel.enableAutoSizing = true;
            refs.ConditionLabel.fontSizeMin = 12f;
            refs.ConditionLabel.fontSizeMax = 16f;
            refs.ConditionLabel.rectTransform.anchorMin = new Vector2(0f, 0.34f);
            refs.ConditionLabel.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            refs.ConditionLabel.rectTransform.offsetMin = Vector2.zero;
            refs.ConditionLabel.rectTransform.offsetMax = Vector2.zero;

            refs.RewardLabel = UIThemeConfig.CreateText(refs.TextBlock, "Reward", "", 16f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            refs.RewardLabel.enableAutoSizing = true;
            refs.RewardLabel.fontSizeMin = 12f;
            refs.RewardLabel.fontSizeMax = 16f;
            refs.RewardLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            refs.RewardLabel.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            refs.RewardLabel.rectTransform.offsetMin = Vector2.zero;
            refs.RewardLabel.rectTransform.offsetMax = Vector2.zero;

            // Слот кнопки действия / статуса справа (или снизу в портретном режиме)
            refs.ActionSlot = UIThemeConfig.CreateRect(refs.Root, "ActionSlot");

            var btn = UIThemeConfig.CreateButton(refs.ActionSlot, "ActionBtn", "", UIThemeConfig.ActionAmber, Color.white, 17f);
            UIThemeConfig.StretchFull(btn.button.GetComponent<RectTransform>());
            refs.ActionBtn = btn.button;
            refs.ActionBtnBg = btn.bg;
            refs.ActionBtnLabel = btn.label;
            refs.ActionBtnLabel.enableAutoSizing = true;
            refs.ActionBtnLabel.fontSizeMin = 12f;
            refs.ActionBtnLabel.fontSizeMax = 18f;

            string cid = def.Id;
            refs.ActionBtn.onClick.AddListener(() => OnCardActionClicked(cid));

            var claimedPill = UIThemeConfig.CreatePanel(refs.ActionSlot, "ClaimedPill", new Color(0.06f, 0.32f, 0.24f, 0.96f), UIThemeConfig.HpGreen, false, true);
            UIThemeConfig.StretchFull(claimedPill.rectTransform);
            refs.ClaimedPill = claimedPill.gameObject;

            refs.ClaimedIcon = UIThemeConfig.CreateIconImage(claimedPill.transform, "Check", UIThemeConfig.Assets.CheckIcon, UIThemeConfig.HpGreen, new Vector2(22f, 22f));
            refs.ClaimedIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            refs.ClaimedIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            refs.ClaimedIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            refs.ClaimedIcon.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            refs.ClaimedIcon.gameObject.SetActive(UIThemeConfig.Assets.CheckIcon != null);

            refs.ClaimedLabel = UIThemeConfig.CreateText(claimedPill.transform, "ClaimedText", "", 16f, UIThemeConfig.HpGreen, TextAlignmentOptions.Center, true, FontStyles.Bold);
            refs.ClaimedLabel.enableAutoSizing = true;
            refs.ClaimedLabel.fontSizeMin = 12f;
            refs.ClaimedLabel.fontSizeMax = 17f;
            UIThemeConfig.StretchFull(refs.ClaimedLabel.rectTransform, 36f, 4f, 10f, 4f);

            LayoutCardInternals(refs, _isPortrait);
            return refs;
        }

        public void Show()
        {
            if (!_isBuilt) return;
            RunSessionController.Instance?.SpecialChallenges?.MarkScreenVisited();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ApplyResponsiveLayout(Screen.width < Screen.height);
            Refresh();
            if (_scrollRect != null)
            {
                _scrollRect.StopMovement();
                _scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                gameObject.SetActive(false);
            }
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            _isPortrait = isPortrait;
            if (!_isBuilt || _panelRt == null) return;

            if (isPortrait)
            {
                _panelRt.anchorMin = new Vector2(0.03f, 0.05f);
                _panelRt.anchorMax = new Vector2(0.97f, 0.95f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                _panelRt.sizeDelta = Vector2.zero;
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(1020f, 650f);
                _panelRt.anchoredPosition = Vector2.zero;
            }

            if (_cards != null)
            {
                for (int i = 0; i < _cards.Length; i++)
                {
                    if (_cards[i] != null) LayoutCardInternals(_cards[i], isPortrait);
                }
            }

            if (_contentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
            }
        }

        private static void LayoutCardInternals(ChallengeCardRefs card, bool isPortrait)
        {
            if (isPortrait)
            {
                card.Layout.preferredHeight = 196f;
                card.Layout.minHeight = 188f;

                card.TextBlock.anchorMin = new Vector2(0f, 0.34f);
                card.TextBlock.anchorMax = new Vector2(1f, 1f);
                card.TextBlock.offsetMin = new Vector2(18f, 4f);
                card.TextBlock.offsetMax = new Vector2(-14f, -10f);

                card.ActionSlot.anchorMin = new Vector2(0f, 0f);
                card.ActionSlot.anchorMax = new Vector2(1f, 0.33f);
                card.ActionSlot.offsetMin = new Vector2(18f, 10f);
                card.ActionSlot.offsetMax = new Vector2(-14f, -2f);
            }
            else
            {
                card.Layout.preferredHeight = 132f;
                card.Layout.minHeight = 126f;

                card.TextBlock.anchorMin = new Vector2(0f, 0f);
                card.TextBlock.anchorMax = new Vector2(0.73f, 1f);
                card.TextBlock.offsetMin = new Vector2(20f, 10f);
                card.TextBlock.offsetMax = new Vector2(-10f, -10f);

                card.ActionSlot.anchorMin = new Vector2(0.74f, 0.18f);
                card.ActionSlot.anchorMax = new Vector2(0.98f, 0.82f);
                card.ActionSlot.offsetMin = Vector2.zero;
                card.ActionSlot.offsetMax = Vector2.zero;
            }
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt) return;
            Refresh();
        }

        public void Refresh()
        {
            if (!_isBuilt) return;
            var svc = RunSessionController.Instance?.SpecialChallenges;
            if (svc == null) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("challenges_title"));
            UIThemeConfig.SetDualText(_progressLabel, LocalizationService.Format("ch_progress_counter", svc.CompletedCount, SpecialChallengeService.ChallengeCount));
            UIThemeConfig.SetDualText(_passiveSummaryLabel, SpecialChallengeService.BuildPassiveSummaryText(svc.GetPassiveBonuses()));
            UIThemeConfig.SetDualText(_closeLabel, LocalizationService.T("close_btn"));

            for (int i = 0; i < _cards.Length; i++)
            {
                ref readonly SpecialChallengeDefinition def = ref SpecialChallengeService.GetByIndex(i);
                ChallengeCardStatus status = svc.GetStatus(i);
                PopulateCard(_cards[i], in def, status);
            }

            if (_contentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
            }
        }

        private static void PopulateCard(ChallengeCardRefs card, in SpecialChallengeDefinition def, ChallengeCardStatus status)
        {
            card.Status = status;
            UIThemeConfig.SetDualText(card.TitleLabel, LocalizationService.T(def.TitleKey));
            UIThemeConfig.SetDualText(card.TargetLabel, LocalizationService.T(def.TargetLevelLabelKey));
            UIThemeConfig.SetDualText(card.ConditionLabel, LocalizationService.T(def.ConditionKey));
            UIThemeConfig.SetDualText(card.RewardLabel, LocalizationService.Format("ch_reward_line", LocalizationService.T(def.RewardDescKey), def.RewardScrap, def.RewardDroneShards));

            bool isClaimed = status == ChallengeCardStatus.Claimed;
            bool isClaimable = status == ChallengeCardStatus.Claimable;

            card.Bg.color = isClaimed ? ClaimedCardBg : (isClaimable ? ClaimableCardBg : AvailableCardBg);
            card.AccentStrip.color = isClaimed ? UIThemeConfig.HpGreen : (isClaimable ? UIThemeConfig.ScrapGold : ChallengesAccent);
            if (card.Border != null)
            {
                card.Border.effectColor = isClaimed
                    ? UIThemeConfig.HpGreen
                    : (isClaimable ? ClaimableBorderBase : UIThemeConfig.BorderSubtle);
            }

            card.ActionBtn.gameObject.SetActive(!isClaimed);
            card.ClaimedPill.SetActive(isClaimed);

            if (isClaimable)
            {
                card.ActionBtnBg.color = UIThemeConfig.HpGreen;
                card.ActionBtnLabel.color = Color.white;
                UIThemeConfig.SetDualText(card.ActionBtnLabel, LocalizationService.T("ch_claim_reward_btn"));
            }
            else if (!isClaimed)
            {
                card.ActionBtnBg.color = UIThemeConfig.TacticalCyan;
                card.ActionBtnLabel.color = Color.white;
                UIThemeConfig.SetDualText(card.ActionBtnLabel, LocalizationService.T("ch_start_btn"));
            }
            else
            {
                UIThemeConfig.SetDualText(card.ClaimedLabel, LocalizationService.T("ch_status_done"));
            }
        }

        private void OnCardActionClicked(string challengeId)
        {
            var run = RunSessionController.Instance;
            if (run == null || run.SpecialChallenges == null) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            ChallengeCardStatus status = run.SpecialChallenges.GetStatus(challengeId);

            if (status == ChallengeCardStatus.Claimable)
            {
                if (run.SpecialChallenges.TryClaimReward(challengeId, out ChallengeClaimResult res))
                {
                    string bonusText = SpecialChallengeService.FormatPassiveBonusShort(res.PassiveBonusType, res.PassiveBonusValue);
                    string toastMsg = LocalizationService.Format("ch_claimed_toast", bonusText, res.GrantedScrap, res.GrantedShards);
                    EventBus.Publish(new ToastEvent
                    {
                        Message = toastMsg,
                        AccentColor = UIThemeConfig.ScrapGold
                    });
                    Refresh();
                }
                return;
            }

            if (status == ChallengeCardStatus.Available)
            {
                run.Skins?.ClearPreview();
                gameObject.SetActive(false);
                run.StartChallenge(challengeId);
            }
        }

        private void OnChallengeStateChanged(ChallengeStateChangedEvent evt)
        {
            if (gameObject.activeInHierarchy) Refresh();
        }

        private void Update()
        {
            if (_cards == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            Color pulsed = Color.Lerp(ClaimableBorderBase, ClaimableBorderPulse, pulse);
            for (int i = 0; i < _cards.Length; i++)
            {
                ChallengeCardRefs card = _cards[i];
                if (card != null && card.Status == ChallengeCardStatus.Claimable && card.Border != null && card.Border.BorderImage != null)
                {
                    card.Border.BorderImage.color = pulsed;
                }
            }
        }
    }
}
