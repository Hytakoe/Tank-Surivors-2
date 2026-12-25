using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Dialogue;
using Game.UI.Hangar;
using Game.UI.Hud;
using Game.UI.Modals;
using TMPro;
using UnityEngine;
using YG;

namespace Game.UI.Common
{
    /// <summary>
    /// Координатор модульных экранов UI (uGUI + TextMeshPro):
    /// передает шрифты Bulatov + AtariFont и 9-slice спрайты в UIThemeConfig и переключает экраны.
    /// </summary>
    public sealed class UIRootController : MonoBehaviour
    {
        [Header("Fonts (Bulatov + AtariFont)")]
        [SerializeField] private TMP_FontAsset bulatovFontAsset;
        [SerializeField] private TMP_FontAsset atariFontAsset;
        [SerializeField] private TMP_FontAsset fallbackSansFontAsset;

        [Header("9-Slice UI Sprites & Icons")]
        [SerializeField] private Sprite roundedPanelSprite;
        [SerializeField] private Sprite roundedButtonSprite;
        [SerializeField] private Sprite roundedPillSprite;
        [SerializeField] private Sprite circleSprite;
        [SerializeField] private Sprite worldIconSprite;
        [SerializeField] private Sprite settingsIconSprite;
        [SerializeField] private Sprite checkIconSprite;
        [SerializeField] private Sprite lockIconSprite;
        [SerializeField] private Sprite arrowUpIconSprite;
        [SerializeField] private Sprite arrowDownIconSprite;
        [SerializeField] private Sprite starBadgeIconSprite;
        [SerializeField] private Sprite soundOffSprite;
        [SerializeField] private Sprite soundLowSprite;
        [SerializeField] private Sprite soundMidSprite;
        [SerializeField] private Sprite soundHighSprite;

        [Header("Stylized Tactical Sci-Fi Sprites")]
        [SerializeField] private Sprite bevelPanelSprite;
        [SerializeField] private Sprite bevelBorderSprite;
        [SerializeField] private Sprite bevelButtonSprite;
        [SerializeField] private Sprite buttonInnerHighlightSprite;
        [SerializeField] private Sprite barFrameSprite;
        [SerializeField] private Sprite sliderHandleHexSprite;

        [SerializeField] private SafeAreaFitter safeAreaFitter;

        private HangarScreenView _hangarView;
        private BattleHudView _hudView;
        private LevelUpCardsModalView _cardsModal;
        private PartComparisonModalView _partModal;
        private PauseModalView _pauseModal;
        private RunResultModalView _resultModal;
        private TutorialOverlayView _tutorialOverlay;
        private DialogueOverlayView _dialogueOverlay;
        private ToastNotificationView _toastView;
        private AchievementToastView _achievementToastView;
        private FloatingJoystick3D _leftJoystick;
        private FloatingJoystick3D _rightJoystick;

        private bool _built;

        private void Awake()
        {
            if (atariFontAsset == null)
            {
                atariFontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/TMP_AtariFont");
            }
            if (fallbackSansFontAsset == null)
            {
                fallbackSansFontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }

            UIThemeConfig.SetThemeAssets(new UIThemeAssets
            {
                BulatovFont = bulatovFontAsset,
                AtariFont = atariFontAsset,
                FallbackSansFont = fallbackSansFontAsset,
                RoundedPanelSprite = roundedPanelSprite,
                RoundedButtonSprite = roundedButtonSprite,
                RoundedPillSprite = roundedPillSprite,
                CircleSprite = circleSprite,
                WorldIcon = worldIconSprite,
                SettingsIcon = settingsIconSprite,
                CheckIcon = checkIconSprite,
                LockIcon = lockIconSprite,
                ArrowUpIcon = arrowUpIconSprite,
                ArrowDownIcon = arrowDownIconSprite,
                StarBadgeIcon = starBadgeIconSprite,
                SoundOffIcon = soundOffSprite,
                SoundLowIcon = soundLowSprite,
                SoundMidIcon = soundMidSprite,
                SoundHighIcon = soundHighSprite,
                BevelPanelSprite = bevelPanelSprite,
                BevelBorderSprite = bevelBorderSprite,
                BevelButtonSprite = bevelButtonSprite,
                ButtonInnerHighlightSprite = buttonInnerHighlightSprite,
                BarFrameSprite = barFrameSprite,
                SliderHandleHexSprite = sliderHandleHexSprite
            });
        }

        private void Start()
        {
            EnsureBuilt();
            SubscribeEvents();
            SyncState(GameBootstrapper.Instance != null ? GameBootstrapper.Instance.CurrentState : AppState.HangarHub);
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            Transform container = safeAreaFitter != null ? safeAreaFitter.transform : transform;
            Canvas rootCanvas = GetComponent<Canvas>();

            // 1. Виртуальные джойстики для мобильных устройств (под HUD-кнопками, выше зоны нижнего стики-баннера)
            var leftJoyRect = UIThemeConfig.CreateRect(container, "TouchJoystickLeftArea");
            leftJoyRect.anchorMin = new Vector2(0f, 0.06f);
            leftJoyRect.anchorMax = new Vector2(0.48f, 0.82f);
            leftJoyRect.offsetMin = Vector2.zero;
            leftJoyRect.offsetMax = Vector2.zero;
            _leftJoystick = leftJoyRect.gameObject.AddComponent<FloatingJoystick3D>();
            _leftJoystick.BuildVisuals(rootCanvas, new Color(0.13f, 0.50f, 0.90f, 0.85f));
            _leftJoystick.SetInputHandler(v => RunSessionController.Instance?.TankMovement?.SetJoystickInput(v));
            leftJoyRect.gameObject.SetActive(false);

            var rightJoyRect = UIThemeConfig.CreateRect(container, "TouchJoystickRightArea");
            rightJoyRect.anchorMin = new Vector2(0.52f, 0.06f);
            rightJoyRect.anchorMax = new Vector2(1f, 0.82f);
            rightJoyRect.offsetMin = Vector2.zero;
            rightJoyRect.offsetMax = Vector2.zero;
            _rightJoystick = rightJoyRect.gameObject.AddComponent<FloatingJoystick3D>();
            _rightJoystick.BuildVisuals(rootCanvas, new Color(0.95f, 0.45f, 0.14f, 0.85f));
            _rightJoystick.SetInputHandler(v => RunSessionController.Instance?.TankAim?.SetRightStickInput(v));
            rightJoyRect.gameObject.SetActive(false);

            // 2. Основные экраны
            _hudView = CreateModule<BattleHudView>(container, "BattleHudView");
            _hudView.Build(container);

            _hangarView = CreateModule<HangarScreenView>(container, "HangarScreenView");
            _hangarView.Build(container);

            // 3. Модальные окна
            _cardsModal = CreateModule<LevelUpCardsModalView>(container, "LevelUpCardsModal");
            _cardsModal.Build(container);

            _partModal = CreateModule<PartComparisonModalView>(container, "PartComparisonModal");
            _partModal.Build(container);

            _pauseModal = CreateModule<PauseModalView>(container, "PauseModal");
            _pauseModal.Build(container);

            _resultModal = CreateModule<RunResultModalView>(container, "RunResultModal");
            _resultModal.Build(container);

            _tutorialOverlay = CreateModule<TutorialOverlayView>(container, "TutorialOverlay");
            _tutorialOverlay.Build(container);

            _dialogueOverlay = CreateModule<DialogueOverlayView>(container, "DialogueOverlay");
            _dialogueOverlay.Build(container);

            _toastView = gameObject.AddComponent<ToastNotificationView>();
            _toastView.Build(container);

            _achievementToastView = gameObject.AddComponent<AchievementToastView>();
            _achievementToastView.Build(container);
        }

        private void SubscribeEvents()
        {
            EventBus.Subscribe<AppStateChangedEvent>(OnAppStateChanged);
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguageChanged);

            var run = RunSessionController.Instance;
            if (run != null)
            {
                run.OnShowLevelUpCards += OnShowCards;
                run.OnShowPartComparison += OnShowPartChoice;
                if (run.Dialogues != null)
                {
                    run.Dialogues.OnResolvedLineRequested += OnResolvedDialogueLine;
                    run.Dialogues.OnDialogueClosed += OnDialogueClosed;
                }
            }

            if (safeAreaFitter != null)
            {
                safeAreaFitter.OnOrientationChanged += HandleOrientationChanged;
            }
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<AppStateChangedEvent>(OnAppStateChanged);
            EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguageChanged);

            var run = RunSessionController.Instance;
            if (run != null)
            {
                run.OnShowLevelUpCards -= OnShowCards;
                run.OnShowPartComparison -= OnShowPartChoice;
                if (run.Dialogues != null)
                {
                    run.Dialogues.OnResolvedLineRequested -= OnResolvedDialogueLine;
                    run.Dialogues.OnDialogueClosed -= OnDialogueClosed;
                }
            }

            if (safeAreaFitter != null)
            {
                safeAreaFitter.OnOrientationChanged -= HandleOrientationChanged;
            }
        }

        private void OnAppStateChanged(AppStateChangedEvent evt)
        {
            SyncState(evt.Current);
        }

        private void SyncState(AppState state)
        {
            bool inHangar = state == AppState.HangarHub || state == AppState.Boot;
            bool showHud = state == AppState.Playing || state == AppState.Paused ||
                           state == AppState.LevelUpChoice || state == AppState.PartCompareChoice ||
                           state == AppState.BossIntroDialogue || state == AppState.IntroDialogue ||
                           state == AppState.ReviveOffer || state == AppState.BossOvertimeOffer;

            _hangarView?.SetVisible(inHangar);
            _hudView?.SetVisible(showHud);
            _achievementToastView?.ApplyLayout(Screen.width < Screen.height, showHud && !inHangar);

            bool isMobile = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsMobile;
            bool isTwinStick = YG2.saves != null && YG2.saves.twinStickMode;
            bool showLeftJoystick = state == AppState.Playing && isMobile;
            bool showRightJoystick = state == AppState.Playing && isMobile && isTwinStick;
            if (_leftJoystick != null) _leftJoystick.gameObject.SetActive(showLeftJoystick);
            if (_rightJoystick != null) _rightJoystick.gameObject.SetActive(showRightJoystick);

            if (state != AppState.LevelUpChoice) _cardsModal?.Hide();
            if (state != AppState.PartCompareChoice) _partModal?.Hide();
            if (state == AppState.Paused) _pauseModal?.Show(); else _pauseModal?.Hide();

            if (state == AppState.ReviveOffer) _resultModal?.ShowReviveOffer();
            else if (state == AppState.BossOvertimeOffer) _resultModal?.ShowBossOvertimeOffer();
            else if (state == AppState.VictoryResult) _resultModal?.ShowResult(true);
            else if (state == AppState.DefeatResult) _resultModal?.ShowResult(false);
            else _resultModal?.Hide();

            // Обучение управлению теперь воспроизводится через DialogueDirector + DialogueOverlayView
            // в состоянии IntroDialogue, поэтому устаревший оверлей TutorialOverlay всегда скрыт.
            if (_tutorialOverlay != null && _tutorialOverlay.gameObject.activeSelf)
            {
                _tutorialOverlay.gameObject.SetActive(false);
            }

            var run = RunSessionController.Instance;
            if (run != null && run.Dialogues != null)
            {
                run.Dialogues.OnResolvedLineRequested -= OnResolvedDialogueLine;
                run.Dialogues.OnResolvedLineRequested += OnResolvedDialogueLine;
                run.Dialogues.OnDialogueClosed -= OnDialogueClosed;
                run.Dialogues.OnDialogueClosed += OnDialogueClosed;

                if (run.Dialogues.IsPlaying && _dialogueOverlay != null && !_dialogueOverlay.gameObject.activeSelf)
                {
                    run.Dialogues.RefreshCurrentLine();
                }
            }
        }

        private void OnShowCards(IReadOnlyList<UpgradeCardData> cards) => _cardsModal?.Show(cards);
        private void OnShowPartChoice(TankPartData part, int scrapXp, int scrapCoins) => _partModal?.Show(part, scrapXp, scrapCoins);
        private void OnResolvedDialogueLine(RuntimeDialogueLine line, int index, int totalCount) => _dialogueOverlay?.ShowResolvedLine(line, index, totalCount);
        private void OnDialogueClosed() => _dialogueOverlay?.Hide();

        private void OnLanguageChanged(LanguageChangedEvent evt)
        {
            _hangarView?.RefreshLocalization();
            _hudView?.RefreshLocalization();
            _pauseModal?.RefreshLocalization();
            _tutorialOverlay?.RefreshLocalization();
            _dialogueOverlay?.RefreshLocalization();
            _resultModal?.RefreshLocalization();
        }

        private void HandleOrientationChanged(bool isPortrait)
        {
            _leftJoystick?.ResetJoystick();
            _rightJoystick?.ResetJoystick();
            _hangarView?.ApplyResponsiveLayout(isPortrait);
            _hudView?.ApplyResponsiveLayout(isPortrait);
            _cardsModal?.ApplyResponsiveLayout(isPortrait);
            _dialogueOverlay?.ApplyResponsiveLayout(isPortrait);
            var appState = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.CurrentState : AppState.HangarHub;
            bool inBattle = appState != AppState.HangarHub && appState != AppState.Boot;
            _achievementToastView?.ApplyLayout(isPortrait, inBattle);
        }

        private static T CreateModule<T>(Transform parent, string name) where T : MonoBehaviour
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(rt);
            return go.AddComponent<T>();
        }
    }
}
