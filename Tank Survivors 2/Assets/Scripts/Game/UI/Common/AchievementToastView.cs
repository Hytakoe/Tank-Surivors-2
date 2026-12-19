using Game.Core;
using Game.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Common
{
    /// <summary>
    /// Компактный процедурный тост достижений (для боя и ангара) с кольцевой очередью:
    /// - Не ставит паузу, не блокирует клики, не перекрывает HP-бар / таймер / полосу босса.
    /// - Строго Zero-Allocation в Update().
    /// </summary>
    public sealed class AchievementToastView : MonoBehaviour
    {
        private const int QueueCapacity = 16;
        private const float SlideInDuration = 0.24f;
        private const float HoldDuration = 2.20f;
        private const float FadeOutDuration = 0.36f;
        private const float TotalDuration = SlideInDuration + HoldDuration + FadeOutDuration;
        private const float SlideOffsetX = 64f;

        private struct QueuedToast
        {
            public string Header;
            public string Body;
            public Color Accent;
        }

        private readonly QueuedToast[] _queue = new QueuedToast[QueueCapacity];
        private int _head;
        private int _tail;
        private int _count;

        private RectTransform _panelRt;
        private CanvasGroup _group;
        private BeveledBorder _border;
        private Image _accentStrip;
        private Image _starIcon;
        private TMP_Text _headerText;
        private TMP_Text _bodyText;

        private float _elapsed;
        private bool _isShowing;
        private Vector2 _targetAnchoredPos;
        private Vector2 _workingPos;

        public void Build(Transform parent)
        {
            var panel = UIThemeConfig.CreatePanel(parent, "AchievementToastBanner", UIThemeConfig.SurfaceCard, UIThemeConfig.ScrapGold, false, true);
            _panelRt = panel.rectTransform;
            _border = panel.GetComponent<BeveledBorder>();
            _group = panel.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;

            _panelRt.anchorMin = new Vector2(1f, 1f);
            _panelRt.anchorMax = new Vector2(1f, 1f);
            _panelRt.pivot = new Vector2(1f, 1f);
            _panelRt.sizeDelta = new Vector2(332f, 70f);

            _accentStrip = UIThemeConfig.CreateRarityStrip(_panelRt, UIThemeConfig.ScrapGold, 6f, 3f);

            if (UIThemeConfig.Assets.StarBadgeIcon != null)
            {
                _starIcon = UIThemeConfig.CreateIconImage(_panelRt, "StarIcon", UIThemeConfig.Assets.StarBadgeIcon, UIThemeConfig.ScrapGold, new Vector2(28f, 28f));
                _starIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                _starIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                _starIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
                _starIcon.rectTransform.anchoredPosition = new Vector2(16f, 0f);
            }

            float textLeft = _starIcon != null ? 52f : 18f;
            _headerText = UIThemeConfig.CreateText(_panelRt, "Header", string.Empty, 14f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _headerText.textWrappingMode = TextWrappingModes.NoWrap;
            _headerText.enableAutoSizing = true;
            _headerText.fontSizeMin = 10f;
            _headerText.fontSizeMax = 14f;
            _headerText.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            _headerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _headerText.rectTransform.offsetMin = new Vector2(textLeft, 0f);
            _headerText.rectTransform.offsetMax = new Vector2(-12f, -6f);

            _bodyText = UIThemeConfig.CreateText(_panelRt, "Body", string.Empty, 16f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _bodyText.textWrappingMode = TextWrappingModes.NoWrap;
            _bodyText.enableAutoSizing = true;
            _bodyText.fontSizeMin = 11f;
            _bodyText.fontSizeMax = 17f;
            _bodyText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _bodyText.rectTransform.anchorMax = new Vector2(1f, 0.54f);
            _bodyText.rectTransform.offsetMin = new Vector2(textLeft, 6f);
            _bodyText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            _panelRt.gameObject.SetActive(false);

            ApplyLayout(Screen.width < Screen.height, inBattle: false);

            EventBus.Subscribe<AchievementUnlockedEvent>(OnAchievementUnlocked);
            EventBus.Subscribe<MasterTitleUnlockedEvent>(OnMasterTitleUnlocked);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<AchievementUnlockedEvent>(OnAchievementUnlocked);
            EventBus.Unsubscribe<MasterTitleUnlockedEvent>(OnMasterTitleUnlocked);
        }

        public void ApplyLayout(bool isPortrait, bool inBattle)
        {
            if (_panelRt == null) return;

            if (inBattle)
            {
                // Ниже кнопки Паузы и плашки испытания; не перекрывает HP-бар, таймер и полосу босса
                float y = isPortrait ? -224f : -154f;
                float w = isPortrait ? 276f : 332f;
                float x = isPortrait ? -16f : -20f;
                _targetAnchoredPos = new Vector2(x, y);
                _panelRt.sizeDelta = new Vector2(w, isPortrait ? 64f : 70f);
            }
            else
            {
                // В ангаре: сразу под верхней панелью справа
                float y = isPortrait ? -98f : -98f;
                float w = isPortrait ? 310f : 356f;
                _targetAnchoredPos = new Vector2(-20f, y);
                _panelRt.sizeDelta = new Vector2(w, 72f);
            }

            if (_isShowing)
            {
                _panelRt.anchoredPosition = _targetAnchoredPos;
            }
        }

        private void OnAchievementUnlocked(AchievementUnlockedEvent evt)
        {
            if (!AchievementCatalog.TryGetAchievement(evt.AchievementId, out AchievementDefinition def)) return;

            string header = def.IsSecret
                ? LocalizationService.T("ach_toast_secret_header")
                : LocalizationService.T("ach_toast_header");

            string achTitle = LocalizationService.T(def.TitleKey);
            string body = def.MaxTier > 1
                ? achTitle + " " + AchievementCatalog.GetTierRomanNumeral(evt.Tier)
                : achTitle;

            Color accent = def.IsSecret
                ? AchievementCatalog.GetTitleAccentColor(def.FinalTitleId)
                : (evt.Tier >= def.MaxTier ? UIThemeConfig.ScrapGold : UIThemeConfig.TacticalCyan);

            Enqueue(header, body, accent);
        }

        private void OnMasterTitleUnlocked(MasterTitleUnlockedEvent evt)
        {
            Enqueue(
                LocalizationService.T("ach_toast_master_header"),
                LocalizationService.T("ach_toast_master_body"),
                AchievementCatalog.MasterGoldColor);
        }

        private void Enqueue(string header, string body, Color accent)
        {
            if (_count >= QueueCapacity)
            {
                // Переполнения избегаем, заменяя самый старый элемент
                _head = (_head + 1) % QueueCapacity;
                _count--;
            }

            _queue[_tail] = new QueuedToast
            {
                Header = header,
                Body = body,
                Accent = accent
            };
            _tail = (_tail + 1) % QueueCapacity;
            _count++;

            if (!_isShowing)
            {
                ShowNext();
            }
        }

        private void ShowNext()
        {
            if (_panelRt == null || _count <= 0)
            {
                _isShowing = false;
                if (_panelRt != null) _panelRt.gameObject.SetActive(false);
                return;
            }

            QueuedToast item = _queue[_head];
            _head = (_head + 1) % QueueCapacity;
            _count--;

            UIThemeConfig.SetDualText(_headerText, item.Header);
            UIThemeConfig.SetDualText(_bodyText, item.Body);
            _headerText.color = item.Accent;
            if (_accentStrip != null) _accentStrip.color = item.Accent;
            if (_starIcon != null) _starIcon.color = item.Accent;
            if (_border != null) _border.effectColor = item.Accent;

            _elapsed = 0f;
            _isShowing = true;
            _group.alpha = 0f;
            _workingPos.x = _targetAnchoredPos.x + SlideOffsetX;
            _workingPos.y = _targetAnchoredPos.y;
            _panelRt.anchoredPosition = _workingPos;
            _panelRt.transform.SetAsLastSibling();
            _panelRt.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!_isShowing || _panelRt == null) return;

            _elapsed += Time.unscaledDeltaTime;

            if (_elapsed < SlideInDuration)
            {
                float t = _elapsed / SlideInDuration;
                float ease = 1f - (1f - t) * (1f - t);
                _group.alpha = ease;
                _workingPos.x = _targetAnchoredPos.x + SlideOffsetX * (1f - ease);
                _workingPos.y = _targetAnchoredPos.y;
                _panelRt.anchoredPosition = _workingPos;
                return;
            }

            if (_elapsed < SlideInDuration + HoldDuration)
            {
                _group.alpha = 1f;
                _panelRt.anchoredPosition = _targetAnchoredPos;
                return;
            }

            if (_elapsed < TotalDuration)
            {
                float t = (_elapsed - SlideInDuration - HoldDuration) / FadeOutDuration;
                float inv = 1f - t;
                _group.alpha = inv > 0f ? inv : 0f;
                _workingPos.x = _targetAnchoredPos.x + SlideOffsetX * 0.4f * t;
                _workingPos.y = _targetAnchoredPos.y;
                _panelRt.anchoredPosition = _workingPos;
                return;
            }

            ShowNext();
        }
    }
}
