using UnityEngine;

namespace Game.UI.Common
{
    /// <summary>
    /// Применяет Screen.safeArea и ограничивает максимальное соотношение сторон UI до 2:1
    /// (требования Яндекс Игр пп. 1.6.2.2, 1.10.1–1.10.3).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafe;
        private int _lastW;
        private int _lastH;

        public event System.Action<bool> OnOrientationChanged;
        public bool IsPortrait { get; private set; }

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (Screen.width != _lastW || Screen.height != _lastH || Screen.safeArea != _lastSafe)
            {
                Apply();
            }
        }

        public void Apply()
        {
            if (_rt == null || Screen.width <= 0 || Screen.height <= 0) return;

            _lastW = Screen.width;
            _lastH = Screen.height;
            _lastSafe = Screen.safeArea;

            float w = Screen.width;
            float h = Screen.height;

            Vector2 min = _lastSafe.position;
            Vector2 max = _lastSafe.position + _lastSafe.size;
            min.x /= w;
            min.y /= h;
            max.x /= w;
            max.y /= h;

            // Если ультраширокий монитор (>2:1), ограничиваем активный UI-контейнер строго как камеру
            float aspect = w / h;
            if (aspect > 2.0f)
            {
                float normW = 2.0f / aspect;
                float leftMargin = (1f - normW) * 0.5f;
                min.x = Mathf.Max(min.x, leftMargin);
                max.x = Mathf.Min(max.x, 1f - leftMargin);
            }
            else if (aspect < 0.5f)
            {
                float normH = aspect / 0.5f;
                float botMargin = (1f - normH) * 0.5f;
                min.y = Mathf.Max(min.y, botMargin);
                max.y = Mathf.Min(max.y, 1f - botMargin);
            }

            _rt.anchorMin = min;
            _rt.anchorMax = max;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;

            bool nextPortrait = aspect < 1f;
            if (nextPortrait != IsPortrait)
            {
                IsPortrait = nextPortrait;
                OnOrientationChanged?.Invoke(IsPortrait);
            }
        }
    }
}
