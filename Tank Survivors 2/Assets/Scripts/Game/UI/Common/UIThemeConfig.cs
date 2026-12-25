using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Common
{
    public struct UIThemeAssets
    {
        public TMP_FontAsset BulatovFont;
        public TMP_FontAsset AtariFont;
        public TMP_FontAsset FallbackSansFont;
        public Sprite RoundedPanelSprite;
        public Sprite RoundedButtonSprite;
        public Sprite RoundedPillSprite;
        public Sprite CircleSprite;
        public Sprite WorldIcon;
        public Sprite SettingsIcon;
        public Sprite CheckIcon;
        public Sprite LockIcon;
        public Sprite ArrowUpIcon;
        public Sprite ArrowDownIcon;
        public Sprite StarBadgeIcon;
        public Sprite SoundOffIcon;
        public Sprite SoundLowIcon;
        public Sprite SoundMidIcon;
        public Sprite SoundHighIcon;

        // Stylized Tactical Sci-Fi (скошенные 45° 9-slice маски)
        public Sprite BevelPanelSprite;
        public Sprite BevelBorderSprite;
        public Sprite BevelButtonSprite;
        public Sprite ButtonInnerHighlightSprite;
        public Sprite BarFrameSprite;
        public Sprite SliderHandleHexSprite;
    }

    /// <summary>
    /// Светлая дружелюбная дизайн-система Tank Survivors 2:
    /// - Мягкие светло-стальные скруглённые 9-slice карточки с объёмной кромкой и лёгкой тенью
    /// - Строгое разделение шрифтов: Bulatov для всего текста и AtariFont для всех цифр/процентов/таймеров
    /// - Универсальный виджет ползунка громкости с динамической иконкой звука.
    /// </summary>
    public static class UIThemeConfig
    {
        // Холодный тёмно-синий графит (Stylized Tactical Sci-Fi)
        public static readonly Color SurfaceDark = new Color(0.094f, 0.125f, 0.173f, 0.863f);     // #18202C a220 (окна, пауза)
        public static readonly Color SurfaceElevated = new Color(0.137f, 0.180f, 0.247f, 0.96f);  // #232E3F (второстепенные кнопки, табы)
        public static readonly Color SurfaceCard = new Color(0.118f, 0.157f, 0.212f, 0.94f);      // #1E2836 (карточки списков)
        public static readonly Color HudPillBg = new Color(0.094f, 0.125f, 0.173f, 0.843f);       // #18202C a215 (плашки HUD, слоты)
        public static readonly Color ModalBackdrop = new Color(0.027f, 0.043f, 0.071f, 0.62f);    // #070B12 затемнение
        public static readonly Color BorderSubtle = new Color(0.231f, 0.302f, 0.400f, 1f);        // #3B4D66 стальная рамка
        public static readonly Color BorderButton = new Color(0.278f, 0.333f, 0.412f, 1f);        // #475569 рамка второстепенных кнопок
        public static readonly Color SliderTrack = new Color(0.059f, 0.090f, 0.165f, 1f);         // #0F172A
        public static readonly Color ButtonInnerContour = new Color(0.059f, 0.090f, 0.165f, 0.42f); // тёмный внутренний контур цветных кнопок

        // Сочные игровые акценты
        public static readonly Color TacticalCyan = new Color(0.055f, 0.647f, 0.914f, 1f);        // #0EA5E9
        public static readonly Color TacticalLime = new Color(0.518f, 0.800f, 0.086f, 1f);        // #84CC16
        public static readonly Color ActionAmber = new Color(0.961f, 0.620f, 0.043f, 1f);         // #F59E0B
        public static readonly Color HpGreen = new Color(0.063f, 0.725f, 0.506f, 1f);             // #10B981
        public static readonly Color DangerRed = new Color(0.937f, 0.267f, 0.267f, 1f);           // #EF4444
        public static readonly Color ScrapGold = new Color(0.984f, 0.749f, 0.141f, 1f);           // #FBBF24
        public static readonly Color ScrapBadgeBg = new Color(0.169f, 0.141f, 0.086f, 0.95f);     // #2B2416 тёплая тёмная плашка валюты
        public static readonly Color MythicFooterBg = new Color(0.227f, 0.102f, 0.125f, 0.95f);   // #3A1A20

        // Типографика на тёмном фоне
        public static readonly Color TextPrimary = new Color(0.973f, 0.980f, 0.988f, 1f);         // #F8FAFC
        public static readonly Color TextSecondary = new Color(0.580f, 0.639f, 0.722f, 1f);       // #94A3B8
        public static readonly Color TextDisabled = new Color(0.392f, 0.455f, 0.545f, 1f);        // #64748B
        public static readonly Color TextOnLight = new Color(0.059f, 0.090f, 0.165f, 1f);         // #0F172A (на янтарных кнопках)
        public static readonly Color TextOnAccent = Color.white;

        public const float DefaultScrollSensitivity = 12f;

        public static UIThemeAssets Assets { get; private set; }
        public static TMP_FontAsset BulatovFont => Assets.BulatovFont;
        public static TMP_FontAsset AtariFont => Assets.AtariFont;
        public static Sprite WorldIcon => Assets.WorldIcon;
        public static Sprite SettingsIcon => Assets.SettingsIcon;

        public static void SetThemeAssets(in UIThemeAssets assets)
        {
            Assets = assets;
        }

        public static Sprite GetSoundIcon(float volume, bool isMuted)
        {
            if (isMuted || volume <= 0.005f) return Assets.SoundOffIcon;
            if (volume < 0.34f) return Assets.SoundLowIcon != null ? Assets.SoundLowIcon : Assets.SoundMidIcon;
            if (volume < 0.67f) return Assets.SoundMidIcon != null ? Assets.SoundMidIcon : Assets.SoundHighIcon;
            return Assets.SoundHighIcon;
        }

        /// <summary>
        /// Очищает строку от любых неподдерживаемых символов/эмодзи и автоматически оборачивает
        /// все числовые последовательности, проценты, таймеры и множители в шрифт TMP_AtariFont.
        /// Rich-text теги (&lt;color=#...&gt;) остаются нетронутыми.
        /// </summary>
        public static string FormatDualFont(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            var sb = new StringBuilder(input.Length + 48);
            int i = 0;
            int len = input.Length;

            while (i < len)
            {
                char c = input[i];

                // Пропускаем rich-text теги <...> без модификации цифр внутри hex-цветов
                if (c == '<')
                {
                    int close = input.IndexOf('>', i);
                    if (close > i)
                    {
                        sb.Append(input, i, close - i + 1);
                        i = close + 1;
                        continue;
                    }
                }

                // Символ бесконечности (U+221E) есть в AtariFontFullVersion.ttf, но отсутствует в BulatovSPDemo.otf
                if (c == '\u221E')
                {
                    sb.Append("<font=\"TMP_AtariFont\">\u221E</font>");
                    i++;
                    continue;
                }

                // Фильтр любых суррогатных эмодзи и неподдерживаемых dingbat-символов
                if (char.IsSurrogate(c) || (c >= '\u2100' && c <= '\u2BFF') || (c >= '\uFE00' && c <= '\uFE0F'))
                {
                    i++;
                    continue;
                }

                // Проверяем начало числового токена: цифра, [цифра], #цифра, +цифра, -цифра, xЦифра
                if (IsNumericSpanStart(input, i, out int spanEnd))
                {
                    sb.Append("<font=\"TMP_AtariFont\">");
                    sb.Append(input, i, spanEnd - i);
                    sb.Append("</font>");
                    i = spanEnd;
                    continue;
                }

                // Одиночные символы, отсутствующие в Bulatov (+, %, #, [, ], =), также рисуем через AtariFont
                if (c == '+' || c == '%' || c == '#' || c == '[' || c == ']' || c == '=')
                {
                    sb.Append("<font=\"TMP_AtariFont\">");
                    sb.Append(c);
                    sb.Append("</font>");
                    i++;
                    continue;
                }

                if (c == '\u00D7') { sb.Append("<font=\"TMP_AtariFont\">x</font>"); i++; continue; }
                if (c == '\u2014' || c == '\u2013') { sb.Append('-'); i++; continue; }
                if (c == '\u00B7') { sb.Append('/'); i++; continue; }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        public static void SetDualText(TMP_Text target, string rawText)
        {
            if (target == null) return;
            target.richText = true;
            target.text = FormatDualFont(rawText);
        }

        private static bool IsNumericSpanStart(string s, int idx, out int end)
        {
            end = idx;
            int len = s.Length;
            char c = s[idx];

            // [1], [2], [2/10]
            if (c == '[' && idx + 2 < len && char.IsDigit(s[idx + 1]))
            {
                int close = s.IndexOf(']', idx + 1);
                if (close > idx && close - idx <= 10)
                {
                    bool allNum = true;
                    for (int k = idx + 1; k < close; k++)
                    {
                        char ck = s[k];
                        if (!char.IsDigit(ck) && ck != '/' && ck != '.' && ck != ',') { allNum = false; break; }
                    }
                    if (allNum)
                    {
                        end = close + 1;
                        return true;
                    }
                }
            }

            // Множитель вида x2, x5, x10 (не внутри слова)
            if ((c == 'x' || c == 'X') && idx + 1 < len && char.IsDigit(s[idx + 1]) && (idx == 0 || !char.IsLetter(s[idx - 1])))
            {
                int j = idx + 1;
                while (j < len && (char.IsDigit(s[j]) || s[j] == '.' || s[j] == ',')) j++;
                end = j;
                return true;
            }

            // Знак +, - или # перед цифрой
            int digitStart = idx;
            if ((c == '+' || c == '-' || c == '#') && idx + 1 < len && char.IsDigit(s[idx + 1]))
            {
                digitStart = idx + 1;
            }
            else if (!char.IsDigit(c))
            {
                return false;
            }

            int p = digitStart;
            while (p < len)
            {
                char cp = s[p];
                if (char.IsDigit(cp))
                {
                    p++;
                    continue;
                }
                if ((cp == '.' || cp == ',' || cp == ':' || cp == '/') && p + 1 < len && char.IsDigit(s[p + 1]))
                {
                    p++;
                    continue;
                }
                break;
            }

            if (p < len && s[p] == '%') p++;
            if (p < len && (s[p] == 'x' || s[p] == 'X') && (p + 1 == len || !char.IsLetter(s[p + 1]))) p++;

            end = p;
            return end > idx;
        }

        /// <summary>Единая настройка ScrollRect для плавного скролла колесом/тачпадом и тачем во всей игре.</summary>
        public static void ConfigureScrollRect(ScrollRect sr, ScrollRect.MovementType movementType = ScrollRect.MovementType.Clamped)
        {
            if (sr == null) return;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = movementType;
            sr.elasticity = 0.08f;
            sr.inertia = true;
            sr.decelerationRate = 0.135f;
            sr.scrollSensitivity = DefaultScrollSensitivity;
        }

        /// <summary>Создает видимый вертикальный скроллбар в едином стиле и привязывает его к ScrollRect.</summary>
        public static Scrollbar AttachVerticalScrollbar(
            ScrollRect sr,
            Transform parent,
            float width = 8f,
            float rightInset = 4f,
            float topInset = 8f,
            float bottomInset = 8f,
            bool autoHide = true)
        {
            if (sr == null || parent == null) return null;

            Sprite pillSprite = Assets.BarFrameSprite != null ? Assets.BarFrameSprite : Assets.RoundedPillSprite;

            var sbGo = new GameObject("VerticalScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar), typeof(LayoutElement));
            sbGo.transform.SetParent(parent, false);
            sbGo.GetComponent<LayoutElement>().ignoreLayout = true;

            var sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-(rightInset + width), bottomInset);
            sbRt.offsetMax = new Vector2(-rightInset, -topInset);

            var trackImg = sbGo.GetComponent<Image>();
            ApplySliced(trackImg, pillSprite, 2.4f);
            trackImg.color = new Color(SliderTrack.r, SliderTrack.g, SliderTrack.b, 0.78f);
            trackImg.raycastTarget = true;

            var slideArea = CreateRect(sbRt, "Sliding Area");
            StretchFull(slideArea, 1f, 2f, 1f, 2f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(slideArea, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            StretchFull(handleRt);

            var handleImg = handleGo.GetComponent<Image>();
            ApplySliced(handleImg, pillSprite, 2.4f);
            handleImg.color = new Color(TacticalCyan.r, TacticalCyan.g, TacticalCyan.b, 0.88f);
            handleImg.raycastTarget = true;

            var scrollbar = sbGo.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handleImg;
            scrollbar.transition = Selectable.Transition.ColorTint;
            var colors = scrollbar.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.94f, 1f, 1f);
            colors.disabledColor = new Color(0.5f, 0.55f, 0.6f, 0.4f);
            colors.fadeDuration = 0.08f;
            scrollbar.colors = colors;

            sr.verticalScrollbar = scrollbar;
            sr.verticalScrollbarVisibility = autoHide
                ? ScrollRect.ScrollbarVisibility.AutoHide
                : ScrollRect.ScrollbarVisibility.Permanent;
            sr.verticalScrollbarSpacing = 6f;

            return scrollbar;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void StretchFull(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Скошенная 9-slice плашка. usePill = компактная плашка (скос визуально вдвое меньше).</summary>
        public static UnityEngine.UI.Image CreatePanel(Transform parent, string name, Color bgColor, Color? outlineColor = null, bool raycastTarget = true, bool usePill = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            Sprite sp = Assets.BevelPanelSprite != null ? Assets.BevelPanelSprite : (usePill ? Assets.RoundedPillSprite : Assets.RoundedPanelSprite);
            ApplySliced(img, sp, usePill ? 2f : 1f);
            img.color = bgColor;
            img.raycastTarget = raycastTarget;

            if (outlineColor.HasValue && outlineColor.Value.a > 0.01f)
            {
                AddBeveledBorder(go, outlineColor.Value, usePill ? 2f : 1f);
            }
            return img;
        }

        private static void ApplySliced(UnityEngine.UI.Image img, Sprite sp, float ppuMultiplier)
        {
            if (sp == null) return;
            img.sprite = sp;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
        }

        /// <summary>Добавляет запечённую скошенную рамку дочерним Image (игнорирует LayoutGroup).</summary>
        public static BeveledBorder AddBeveledBorder(GameObject host, Color color, float ppuMultiplier = 1f, Sprite overrideSprite = null)
        {
            Sprite sp = overrideSprite != null ? overrideSprite : Assets.BevelBorderSprite;
            var border = host.GetComponent<BeveledBorder>();
            if (border == null) border = host.AddComponent<BeveledBorder>();
            if (sp == null) return border;

            var bGo = new GameObject("Border", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            bGo.transform.SetParent(host.transform, false);
            bGo.GetComponent<LayoutElement>().ignoreLayout = true;
            var bImg = bGo.GetComponent<UnityEngine.UI.Image>();
            ApplySliced(bImg, sp, ppuMultiplier);
            bImg.color = color;
            bImg.raycastTarget = false;
            StretchFull(bImg.rectTransform);
            border.BorderImage = bImg;
            return border;
        }

        /// <summary>Цветная вертикальная полоса редкости слева (по умолчанию 6 px).</summary>
        public static UnityEngine.UI.Image CreateRarityStrip(Transform parent, Color color, float width = 6f, float inset = 3f)
        {
            var go = new GameObject("RarityStrip", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset + 1f);
            rt.offsetMax = new Vector2(inset + width, -(inset + 1f));
            return img;
        }

        public static UnityEngine.UI.Image CreateIconImage(Transform parent, string name, Sprite sprite, Color tint, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        /// <summary>Создает текстовый блок со шрифтом Bulatov и автоматическим AtariFont на цифрах.</summary>
        public static TMPro.TMP_Text CreateText(
            Transform parent,
            string name,
            string text,
            float size,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            bool useDisplayFont = true,
            FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (Assets.BulatovFont != null) tmp.font = Assets.BulatovFont;
            else if (Assets.FallbackSansFont != null) tmp.font = Assets.FallbackSansFont;

            tmp.richText = true;
            tmp.text = FormatDualFont(text);
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>Создает чисто числовой текстовый блок напрямую со шрифтом AtariFont.</summary>
        public static TMPro.TMP_Text CreateDigitsText(
            Transform parent,
            string name,
            string digitsText,
            float size,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center,
            FontStyles style = FontStyles.Bold)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (Assets.AtariFont != null) tmp.font = Assets.AtariFont;
            else if (Assets.BulatovFont != null) tmp.font = Assets.BulatovFont;

            tmp.text = digitsText;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static (UnityEngine.UI.Button button, TMPro.TMP_Text label, UnityEngine.UI.Image bg) CreateButton(
            Transform parent,
            string name,
            string caption,
            Color bgColor,
            Color textColor,
            float fontSize = UITypography.Body,
            Color? outlineColor = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<UnityEngine.UI.Image>();
            ApplySliced(bg, Assets.BevelButtonSprite != null ? Assets.BevelButtonSprite : Assets.RoundedButtonSprite, 1f);
            bg.color = bgColor;
            bg.raycastTarget = true;

            float lum = bgColor.r * 0.299f + bgColor.g * 0.587f + bgColor.b * 0.114f;
            if (outlineColor.HasValue && outlineColor.Value.a > 0.01f)
            {
                AddBeveledBorder(go, outlineColor.Value);
            }
            else if (lum > 0.32f && Assets.ButtonInnerHighlightSprite != null)
            {
                // Цветная кнопка: тёмный внутренний контур, чтобы не выглядела плоской
                AddBeveledBorder(go, ButtonInnerContour, 1f, Assets.ButtonInnerHighlightSprite);
            }

            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.95f, 0.97f, 1f, 1f);
            colors.pressedColor = new Color(0.86f, 0.89f, 0.93f, 1f);
            colors.disabledColor = new Color(0.75f, 0.78f, 0.82f, 0.72f);
            colors.fadeDuration = 0.10f;
            btn.colors = colors;

            // Автоматический контраст текста: на светлых акцентах (янтарь) - тёмный текст
            Color resolvedTextCol = lum > 0.6f && (textColor == Color.white || textColor == TextPrimary) ? TextOnLight : textColor;

            var lbl = CreateText(go.transform, "Label", caption, fontSize, resolvedTextCol, TextAlignmentOptions.Center, true, FontStyles.Bold);
            StretchFull(lbl.rectTransform, 12f, 8f, 12f, 4f);
            return (btn, lbl, bg);
        }

        public static (UnityEngine.UI.Image bg, UnityEngine.UI.Image fill) CreateBar(Transform parent, string name, Color bgCol, Color fillCol)
        {
            var bgGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bgGo.transform.SetParent(parent, false);
            var bg = bgGo.GetComponent<UnityEngine.UI.Image>();
            ApplySliced(bg, Assets.BarFrameSprite != null ? Assets.BarFrameSprite : Assets.RoundedPillSprite, 1.4f);
            bg.color = bgCol;
            bg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(bg.transform, false);
            var fill = fillGo.GetComponent<UnityEngine.UI.Image>();
            ApplySliced(fill, Assets.BarFrameSprite != null ? Assets.BarFrameSprite : Assets.RoundedPillSprite, 1.6f);
            fill.color = fillCol;
            fill.raycastTarget = false;
            var rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);
            return (bg, fill);
        }

        /// <summary>
        /// Создает аккуратную строку ползунка громкости: [Иконка звука] [Название Bulatov] [Скругленный Slider] [Проценты AtariFont].
        /// </summary>
        public static (UnityEngine.UI.Slider slider, TMPro.TMP_Text titleLabel, TMPro.TMP_Text percentLabel, UnityEngine.UI.Image soundIcon) CreateVolumeSliderRow(
            Transform parent,
            string name,
            string titleText,
            float initialValue,
            Color fillColor,
            Action<float> onChanged)
        {
            var rowBg = CreatePanel(parent, name, SurfaceCard, BorderSubtle, false);
            var rt = rowBg.rectTransform;

            var icon = CreateIconImage(rt, "SoundIcon", GetSoundIcon(initialValue, false), TacticalCyan, new Vector2(30f, 30f));
            icon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(16f, 0f);

            var title = CreateText(rt, "Title", titleText, UITypography.Body, TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(title, UITypography.Body, UITypography.Caption);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0.34f, 1f);
            title.rectTransform.offsetMin = new Vector2(56f, 4f);
            title.rectTransform.offsetMax = new Vector2(-6f, -4f);

            // Трек слайдера
            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Slider));
            sliderGo.transform.SetParent(rt, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.35f, 0.5f);
            sRt.anchorMax = new Vector2(0.83f, 0.5f);
            sRt.sizeDelta = new Vector2(0f, 20f);

            var trackImg = sliderGo.GetComponent<UnityEngine.UI.Image>();
            ApplySliced(trackImg, Assets.BarFrameSprite != null ? Assets.BarFrameSprite : Assets.RoundedPillSprite, 2f);
            trackImg.color = SliderTrack;

            var fillArea = CreateRect(sRt, "Fill Area");
            StretchFull(fillArea, 4f, 3f, 4f, 3f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(fillArea, false);
            var fillImg = fillGo.GetComponent<UnityEngine.UI.Image>();
            ApplySliced(fillImg, Assets.BarFrameSprite != null ? Assets.BarFrameSprite : Assets.RoundedPillSprite, 2.4f);
            fillImg.color = TacticalCyan;
            var fillRt = fillImg.rectTransform;
            StretchFull(fillRt);

            var handleArea = CreateRect(sRt, "Handle Slide Area");
            StretchFull(handleArea, 10f, 0f, 10f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            handleGo.transform.SetParent(handleArea, false);
            var hImg = handleGo.GetComponent<UnityEngine.UI.Image>();
            hImg.sprite = Assets.SliderHandleHexSprite != null ? Assets.SliderHandleHexSprite : Assets.CircleSprite;
            hImg.preserveAspect = true;
            hImg.color = Color.white;
            var hRt = hImg.rectTransform;
            hRt.sizeDelta = new Vector2(34f, 34f);

            var pct = CreateDigitsText(rt, "Percent", $"{Mathf.RoundToInt(initialValue * 100f)}%", UITypography.Body, TextPrimary, TextAlignmentOptions.Right);
            pct.rectTransform.anchorMin = new Vector2(0.84f, 0f);
            pct.rectTransform.anchorMax = new Vector2(1f, 1f);
            pct.rectTransform.offsetMin = Vector2.zero;
            pct.rectTransform.offsetMax = new Vector2(-16f, 0f);

            var slider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.SetValueWithoutNotify(Mathf.Clamp01(initialValue));

            slider.onValueChanged.AddListener(v =>
            {
                pct.text = $"{Mathf.RoundToInt(v * 100f)}%";
                Sprite sp = GetSoundIcon(v, false);
                if (sp != null) icon.sprite = sp;
                onChanged?.Invoke(v);
            });

            return (slider, title, pct, icon);
        }
    }
}
