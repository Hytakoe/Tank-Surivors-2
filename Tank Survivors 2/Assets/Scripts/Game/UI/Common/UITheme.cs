using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Common
{
    /// <summary>
    /// Единый реестр дизайн-токенов Tank Survivors 2 (спокойный строгий военный sci-fi, правило 60–30–10).
    /// Обеспечивает единый визуальный язык Ангара (Чат 4А) и всех модальных окон (Чат 4Б):
    /// - 60%: тёмная графитово-синяя база панелей и карточек с тонкими нейтральными рамками;
    /// - 30%: униформные тёмно-стальные кнопки навигации и спокойные неактивные состояния;
    /// - 10%: строгие смысловые акценты (Янтарь — главный CTA и Яны, Циан — активная вкладка/действие,
    ///        Изумруд — RV/готово/активно, Фиолет — строго Осколки).
    /// Контраст текста выдержан >= 4.5:1 (XAG 102).
    /// </summary>
    public static class UITheme
    {
        // =====================================================================
        // 60% — БАЗОВЫЕ ПОВЕРХНОСТИ И НЕЙТРАЛЬНЫЕ РАМКИ
        // =====================================================================

        /// <summary>Плотное затемнение под модалками (~95%) — полностью убирает просвечивание кнопок и заголовков Ангара.</summary>
        public static readonly Color BgBackdrop = new Color(0.020f, 0.031f, 0.059f, 0.95f);        // #05080F a242

        /// <summary>Основная поверхность док-панели, верхнего бара и тела модалок (непрозрачная).</summary>
        public static readonly Color BgPanel = new Color(0.067f, 0.094f, 0.141f, 1.00f);           // #111824

        /// <summary>Углублённый контейнер (область прокрутки, 3D-вьюпорт, треки).</summary>
        public static readonly Color BgInset = new Color(0.043f, 0.063f, 0.102f, 0.96f);           // #0B101A

        /// <summary>Базовая карточка списка (непрозрачная).</summary>
        public static readonly Color BgCard = new Color(0.086f, 0.122f, 0.180f, 1.00f);            // #161F2E

        /// <summary>Спокойная подсветка выбранной карточки (непрозрачная).</summary>
        public static readonly Color BgCardSelected = new Color(0.106f, 0.161f, 0.239f, 1.00f);    // #1B293D

        /// <summary>Единая шапка модального окна (Чат 4А / 4Б).</summary>
        public static readonly Color BgModalHeader = new Color(0.078f, 0.114f, 0.169f, 1.00f);     // #141D2B

        /// <summary>Тонкая нейтральная рамка карточек и внутренних блоков.</summary>
        public static readonly Color BorderNeutral = new Color(0.173f, 0.227f, 0.310f, 1f);        // #2C3A4F

        /// <summary>Усиленная нейтральная рамка для главных панелей и каркаса модалок.</summary>
        public static readonly Color BorderStrong = new Color(0.239f, 0.310f, 0.420f, 1f);         // #3D4F6B

        /// <summary>Тонкая линия-разделитель секций и шапок.</summary>
        public static readonly Color DividerLine = new Color(0.173f, 0.231f, 0.322f, 0.85f);       // #2C3B52

        // =====================================================================
        // 30% — НАВИГАЦИЯ И НЕАКТИВНЫЕ СОСТОЯНИЯ (ТЁМНАЯ СТАЛЬ)
        // =====================================================================

        /// <summary>Униформный фон кнопок навигации (верхний бар, мета-кнопки, неактивные табы).</summary>
        public static readonly Color NavBtnBg = new Color(0.114f, 0.157f, 0.227f, 1f);             // #1D283A

        /// <summary>Спокойная стальная рамка навигационных кнопок (без неоновых/жёлтых обводок).</summary>
        public static readonly Color NavBtnBorder = new Color(0.208f, 0.275f, 0.376f, 1f);         // #354660

        /// <summary>Спокойный тёмный фон неактивных / купленных / максимальных кнопок.</summary>
        public static readonly Color BtnDisabledBg = new Color(0.078f, 0.106f, 0.149f, 0.94f);     // #141B26

        /// <summary>Нейтральная рамка неактивных / купленных кнопок.</summary>
        public static readonly Color BtnDisabledBorder = new Color(0.145f, 0.188f, 0.259f, 1f);    // #253042

        /// <summary>Сдержанный тёмный фон заблокированной функции (с замком, без кислотной заливки).</summary>
        public static readonly Color BtnLockedBg = new Color(0.125f, 0.110f, 0.145f, 0.96f);       // #201C25

        /// <summary>Сдержанная бордовая рамка заблокированной функции.</summary>
        public static readonly Color BtnLockedBorder = new Color(0.478f, 0.216f, 0.247f, 1f);      // #7A373F

        // =====================================================================
        // 10% — СМЫСЛОВЫЕ АКЦЕНТЫ
        // =====================================================================

        // 1) Янтарно-оранжевый: главный CTA «В БОЙ!», все покупки за Яны, баланс Лома
        public static readonly Color AccentAmber = new Color(0.949f, 0.604f, 0.122f, 1f);          // #F29A1F
        public static readonly Color AccentAmberSoft = new Color(0.984f, 0.749f, 0.231f, 1f);      // #FBBF3B
        public static readonly Color AccentAmberBg = new Color(0.141f, 0.114f, 0.071f, 0.96f);     // #241D12
        public static readonly Color AccentAmberBorder = new Color(0.588f, 0.412f, 0.149f, 1f);    // #966926

        // 2) Холодный циан: активная вкладка, основное небоевое действие (Выбрать / Надеть / Войти)
        public static readonly Color AccentCyan = new Color(0.094f, 0.596f, 0.820f, 1f);           // #1898D1
        public static readonly Color AccentCyanLight = new Color(0.329f, 0.776f, 0.969f, 1f);      // #54C6F7
        public static readonly Color AccentCyanBg = new Color(0.067f, 0.137f, 0.196f, 0.96f);      // #112332
        public static readonly Color AccentCyanBorder = new Color(0.173f, 0.435f, 0.580f, 1f);     // #2C6F94

        // 3) Сдержанный изумруд: готово к сбору / RV-бонус / активный статус / улучшение доступно
        public static readonly Color AccentEmerald = new Color(0.118f, 0.549f, 0.400f, 1f);        // #1E8C66
        public static readonly Color AccentEmeraldLight = new Color(0.314f, 0.831f, 0.627f, 1f);   // #50D4A0
        public static readonly Color AccentEmeraldBg = new Color(0.063f, 0.145f, 0.122f, 0.96f);   // #10251F
        public static readonly Color AccentEmeraldBorder = new Color(0.157f, 0.420f, 0.325f, 1f);  // #286B53

        // 4) Фиолетовый: строго семантика Осколков (без конфликтующей жёлтой обводки)
        public static readonly Color AccentShard = new Color(0.478f, 0.353f, 0.863f, 1f);          // #7A5ADC
        public static readonly Color AccentShardLight = new Color(0.761f, 0.682f, 1.000f, 1f);     // #C2AEFF
        public static readonly Color AccentShardBg = new Color(0.106f, 0.086f, 0.173f, 0.96f);     // #1B162C
        public static readonly Color AccentShardBorder = new Color(0.369f, 0.282f, 0.635f, 1f);    // #5E48A2

        // 5) Опасность / Угроза III / Индикатор уведомлений
        public static readonly Color AccentDanger = new Color(0.839f, 0.282f, 0.282f, 1f);         // #D64848
        public static readonly Color AccentDangerLight = new Color(0.949f, 0.478f, 0.478f, 1f);    // #F27A7A
        public static readonly Color AccentDangerBg = new Color(0.180f, 0.086f, 0.098f, 0.96f);    // #2E1619
        public static readonly Color AccentDangerBorder = new Color(0.569f, 0.216f, 0.235f, 1f);   // #91373C

        // =====================================================================
        // ТИПОГРАФИКА (КОНТРАСТ >= 4.5:1)
        // =====================================================================

        public static readonly Color TextPrimary = new Color(0.953f, 0.965f, 0.980f, 1f);          // #F3F6FA
        public static readonly Color TextSecondary = new Color(0.608f, 0.667f, 0.749f, 1f);        // #9BAABF
        public static readonly Color TextMuted = new Color(0.420f, 0.475f, 0.557f, 1f);            // #6B798E
        public static readonly Color TextOnLight = new Color(0.051f, 0.075f, 0.122f, 1f);          // #0D131F
        public static readonly Color TextOnAccent = new Color(0.973f, 0.980f, 0.988f, 1f);         // #F8FAFC

        // =====================================================================
        // СЕТКА, ОТСТУПЫ, РАДИУСЫ / PPU РАМОК
        // =====================================================================

        public const float SpaceXS = 4f;
        public const float SpaceS = 8f;
        public const float SpaceM = 12f;
        public const float SpaceL = 16f;
        public const float SpaceXL = 24f;

        public const float PanelInset = 14f;
        public const float CardPaddingX = 16f;
        public const float ListSpacing = 8f;

        public const float BorderPpuPanel = 1f;
        public const float BorderPpuPill = 2f;

        public const float TopBarHeight = 76f;
        public const float TabRowHeight = 54f;
        public const float MetaRowHeight = 56f;
        public const float DeployBtnHeight = 62f;

        public const float SectionHeaderHeight = 34f;
        public const float SectionHeaderHeightMobile = 38f;

        // =====================================================================
        // КАРКАС МОДАЛЬНЫХ ОКОН (ПЕРЕИСПОЛЬЗУЕТСЯ В ЧАТЕ 4А И ЧАТЕ 4Б)
        // =====================================================================

        public const float ModalHeaderHeight = 64f;
        public const float ModalFooterHeight = 72f;
        public const float ModalCloseBtnSize = 40f;
        public const float ModalPadding = 16f;

        /// <summary>
        /// Создаёт компактный типографический заголовок-разделитель секции (34–38 px)
        /// вместо тяжёлых пустых плашек.
        /// </summary>
        public static RectTransform CreateSectionDivider(
            Transform parent,
            string name,
            string label,
            Color accentColor,
            bool isMobile)
        {
            float height = isMobile ? SectionHeaderHeightMobile : SectionHeaderHeight;
            var root = UIThemeConfig.CreateRect(parent, name);
            root.sizeDelta = new Vector2(root.sizeDelta.x, height);
            var le = root.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            // Тонкая вертикальная метка акцента слева (3 px)
            var barGo = new GameObject("AccentTick", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(root, false);
            var barImg = barGo.GetComponent<Image>();
            barImg.color = accentColor;
            barImg.raycastTarget = false;
            var bRt = barImg.rectTransform;
            bRt.anchorMin = new Vector2(0f, 0.22f);
            bRt.anchorMax = new Vector2(0f, 0.78f);
            bRt.pivot = new Vector2(0f, 0.5f);
            bRt.offsetMin = new Vector2(4f, 0f);
            bRt.offsetMax = new Vector2(7f, 0f);

            // Текст заголовка секции
            var txt = UIThemeConfig.CreateText(root, "SectionLabel", label, UITypography.Caption, accentColor, TextAlignmentOptions.Left, true, FontStyles.Bold);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.rectTransform.anchorMin = new Vector2(0f, 0f);
            txt.rectTransform.anchorMax = new Vector2(1f, 1f);
            txt.rectTransform.offsetMin = new Vector2(14f, 2f);
            txt.rectTransform.offsetMax = new Vector2(-12f, -2f);

            // Тонкая горизонтальная линия-разделитель внизу
            var lineGo = new GameObject("BottomRule", typeof(RectTransform), typeof(Image));
            lineGo.transform.SetParent(root, false);
            var lineImg = lineGo.GetComponent<Image>();
            lineImg.color = DividerLine;
            lineImg.raycastTarget = false;
            var lRt = lineImg.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(1f, 0f);
            lRt.pivot = new Vector2(0.5f, 0f);
            lRt.offsetMin = new Vector2(4f, 0f);
            lRt.offsetMax = new Vector2(-4f, 1.5f);

            return root;
        }

        /// <summary>
        /// Создаёт компактный неактивный/информационный бейдж статуса (например, «ПРОЙДЕН»)
        /// с контрастной типографикой и тонкой рамкой.
        /// </summary>
        public static Image CreateStatusPill(
            Transform parent,
            string name,
            string caption,
            Color bgColor,
            Color borderColor,
            Color textColor,
            out TMP_Text label)
        {
            var pill = UIThemeConfig.CreatePanel(parent, name, bgColor, borderColor, false, true);
            label = UIThemeConfig.CreateText(pill.transform, "Label", caption, UITypography.Caption, textColor, TextAlignmentOptions.Center, true, FontStyles.Bold);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(label.rectTransform, 8f, 1f, 8f, 1f);
            return pill;
        }

        /// <summary>
        /// Создаёт единый каркас модального окна (плотное затемнение ~86% + панель с нейтральной рамкой + шапка).
        /// Предназначен для переиспользования в Чате 4А и Чате 4Б.
        /// </summary>
        public static (GameObject backdropObj, RectTransform panelRt, TMP_Text titleLabel) CreateModalShell(
            Transform parent,
            string name,
            Vector2 panelSize,
            string titleText,
            Color? headerAccent = null)
        {
            var backdrop = UIThemeConfig.CreatePanel(parent, name, BgBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", BgPanel, BorderStrong, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = panelSize;

            var header = UIThemeConfig.CreatePanel(rt, "Header", BgModalHeader, null, false);
            var hRt = header.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.offsetMin = new Vector2(2f, -ModalHeaderHeight);
            hRt.offsetMax = new Vector2(-2f, -2f);

            var ruleGo = new GameObject("HeaderRule", typeof(RectTransform), typeof(Image));
            ruleGo.transform.SetParent(hRt, false);
            var ruleImg = ruleGo.GetComponent<Image>();
            ruleImg.color = DividerLine;
            ruleImg.raycastTarget = false;
            var rRt = ruleImg.rectTransform;
            rRt.anchorMin = new Vector2(0f, 0f);
            rRt.anchorMax = new Vector2(1f, 0f);
            rRt.pivot = new Vector2(0.5f, 0f);
            rRt.offsetMin = new Vector2(12f, 0f);
            rRt.offsetMax = new Vector2(-12f, 1.5f);

            Color titleColor = headerAccent ?? TextPrimary;
            var title = UIThemeConfig.CreateText(hRt, "Title", titleText, UITypography.Title, titleColor, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(title, UITypography.Title, UITypography.Subtitle);
            UIThemeConfig.StretchFull(title.rectTransform, 18f, 6f, 18f, 6f);

            return (backdrop.gameObject, rt, title);
        }
    }
}
