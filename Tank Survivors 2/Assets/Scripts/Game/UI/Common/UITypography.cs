using TMPro;
using UnityEngine;

namespace Game.UI.Common
{
    /// <summary>
    /// Единая шкала типографики Tank Survivors 2 (ровно 4 базовые ступени).
    /// Рассчитана под CanvasScaler 1920x1080 (MatchWidthOrHeight = 0.5) и безопасна
    /// для ПК и мобильных экранов (YG2.envir.isMobile, соотношение сторон &lt;= 2:1).
    /// </summary>
    public static class UITypography
    {
        /// <summary>Заголовки окон, модалок и крупных экранов.</summary>
        public const float Title = 32f;

        /// <summary>Подзаголовки секций, названия карточек, крупные кнопки и акценты HUD.</summary>
        public const float Subtitle = 24f;

        /// <summary>Основной текст описаний, характеристик, диалогов, кнопок и списков.</summary>
        public const float Body = 18f;

        /// <summary>Минимально допустимый размер для вспомогательных подписей, бейджей и мелких меток.</summary>
        public const float Caption = 14f;

        /// <summary>
        /// Безопасная настройка AutoSize внутри единой шкалы:
        /// minSize никогда не опускается ниже Caption (14 px).
        /// </summary>
        public static void ApplyAutoSize(TMP_Text text, float maxSize, float minSize = Caption)
        {
            if (text == null) return;
            float clampedMin = Mathf.Max(Caption, minSize);
            float clampedMax = Mathf.Max(clampedMin, maxSize);
            text.enableAutoSizing = true;
            text.fontSizeMin = clampedMin;
            text.fontSizeMax = clampedMax;
            text.fontSize = clampedMax;
        }
    }
}
