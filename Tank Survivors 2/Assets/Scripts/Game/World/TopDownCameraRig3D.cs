using UnityEngine;
using UnityEngine.Rendering;

namespace Game.World
{
    /// <summary>
    /// Изометрическая / Top-Down 3D-камера под углом 52°.
    /// Поддерживает:
    /// - Плавное следование и тряску (Trauma Shake)
    /// - Солнечный дружелюбный ракурс подиума 3D-Ангара на полной ширине экрана
    /// - Соблюдение правила Яндекс Игр 1.6.2.2 (длинная сторона активного боевого поля <= 2x короткой) и 1.10 адаптации под портрет.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TopDownCameraRig3D : MonoBehaviour
    {
        [Header("Gameplay Framing")]
        [SerializeField] private Vector3 combatOffset = new Vector3(0f, 20f, -15.5f);
        [SerializeField] private Vector3 combatEuler = new Vector3(52f, 0f, 0f);
        [SerializeField] private float followSpeed = 8f;
        [SerializeField] private float landscapeFov = 48f;
        [SerializeField] private float portraitFov = 58f;

        [Header("Hangar Podium Framing")]
        [SerializeField] private Vector3 hangarCamPos = new Vector3(-0.8f, 2.35f, -8.8f);
        [SerializeField] private Vector3 hangarPortraitCamPos = new Vector3(0.0f, 2.75f, -9.8f);
        [SerializeField] private Vector3 hangarLookTarget = new Vector3(0f, 1.55f, 0f);
        [SerializeField] private float hangarLandscapeLookOffsetX = -2.8f;

        [Header("Atmosphere & Lighting")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private Color hangarSkyColor = new Color(0.075f, 0.095f, 0.125f, 1f);
        [SerializeField] private Color hangarAmbientColor = new Color(0.48f, 0.52f, 0.58f, 1f);
        [SerializeField] private Color hangarLightColor = new Color(1.0f, 0.965f, 0.918f, 1f);
        [SerializeField] private float hangarLightIntensity = 1.25f;
        [SerializeField] private Color combatEdgeColor = new Color(0.16f, 0.20f, 0.25f, 1f);
        [SerializeField] private Color combatAmbientColor = new Color(0.36f, 0.40f, 0.46f, 1f);

        private const string ScreenShakePrefsKey = "ts2_screen_shake_enabled";

        private Camera _cam;
        private Camera _backdropCam;
        private Transform _combatTarget;
        private Transform _hangarPodiumTarget;
        private bool _inHangarMode = true;
        private float _trauma;
        private Vector3 _followPosition;
        private Vector3 _impulseOffset;
        private float _impulseTimer;
        private float _impulseDuration = 0.07f;

        public Camera CameraComponent => _cam;
        public bool IsScreenShakeEnabled { get; private set; } = true;

        public static bool LoadScreenShakePref()
        {
            return PlayerPrefs.GetInt(ScreenShakePrefsKey, 1) != 0;
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            EnsureBackdropCamera();
            IsScreenShakeEnabled = LoadScreenShakePref();
            ApplyAtmosphere(_inHangarMode);
        }

        private void EnsureBackdropCamera()
        {
            if (_backdropCam != null || _cam == null) return;
            Transform existing = transform.Find("CombatBackdropCamera");
            if (existing != null)
            {
                _backdropCam = existing.GetComponent<Camera>();
            }
            if (_backdropCam == null)
            {
                var go = new GameObject("CombatBackdropCamera");
                go.transform.SetParent(transform, false);
                _backdropCam = go.AddComponent<Camera>();
            }

            _backdropCam.depth = _cam.depth - 10f;
            _backdropCam.cullingMask = 0;
            _backdropCam.clearFlags = CameraClearFlags.SolidColor;
            _backdropCam.backgroundColor = Color.black;
            _backdropCam.rect = new Rect(0f, 0f, 1f, 1f);
            _backdropCam.useOcclusionCulling = false;
            _backdropCam.allowHDR = false;
            _backdropCam.allowMSAA = false;
            _backdropCam.enabled = false;
        }

        public void SetScreenShakeEnabled(bool enabled)
        {
            IsScreenShakeEnabled = enabled;
            if (!enabled)
            {
                _trauma = 0f;
                _impulseTimer = 0f;
                _impulseOffset = Vector3.zero;
            }
            PlayerPrefs.SetInt(ScreenShakePrefsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetTargets(Transform combatTarget, Transform hangarTarget)
        {
            _combatTarget = combatTarget;
            _hangarPodiumTarget = hangarTarget;
        }

        public void SetHangarMode(bool inHangar)
        {
            _inHangarMode = inHangar;
            _trauma = 0f;
            _impulseTimer = 0f;
            _impulseOffset = Vector3.zero;
            if (_cam == null) _cam = GetComponent<Camera>();

            ApplyAtmosphere(inHangar);

            if (inHangar)
            {
                bool isLandscape = Screen.width <= 0 || Screen.width >= Screen.height;
                Vector3 basePos = _hangarPodiumTarget != null ? _hangarPodiumTarget.position : Vector3.zero;
                Vector3 camOffset = isLandscape ? hangarCamPos : hangarPortraitCamPos;
                Vector3 lookAt = basePos + new Vector3(isLandscape ? hangarLandscapeLookOffsetX : 0f, hangarLookTarget.y, hangarLookTarget.z);
                transform.position = basePos + camOffset;
                transform.LookAt(lookAt);
            }
            else if (_combatTarget != null)
            {
                _followPosition = _combatTarget.position + combatOffset;
                transform.position = _followPosition;
                transform.rotation = Quaternion.Euler(combatEuler);
            }
        }

        private void ApplyAtmosphere(bool inHangar)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            if (inHangar)
            {
                if (_cam != null)
                {
                    _cam.clearFlags = CameraClearFlags.SolidColor;
                    _cam.backgroundColor = hangarSkyColor;
                }

                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = hangarSkyColor;
                RenderSettings.fogDensity = 0.008f;
                RenderSettings.ambientLight = hangarAmbientColor;

                if (directionalLight != null)
                {
                    directionalLight.color = hangarLightColor;
                    directionalLight.intensity = hangarLightIntensity;
                }
            }
            else
            {
                if (_cam != null)
                {
                    _cam.clearFlags = CameraClearFlags.SolidColor;
                    _cam.backgroundColor = combatEdgeColor;
                }

                RenderSettings.ambientLight = combatAmbientColor;
            }
        }

        public void AddTrauma(float amount)
        {
            if (!IsScreenShakeEnabled) return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        public void AddShotImpulse(Vector3 shotDirection, float distance, float duration = 0.07f)
        {
            if (_inHangarMode || !IsScreenShakeEnabled) return;
            shotDirection.y = 0f;
            float sqrMag = shotDirection.sqrMagnitude;
            if (sqrMag < 0.0001f) return;

            Vector3 dir = shotDirection / Mathf.Sqrt(sqrMag);
            float clampedDist = Mathf.Clamp(distance, 0.04f, 0.12f);
            _impulseOffset = -dir * clampedDist;
            _impulseDuration = Mathf.Max(0.01f, duration);
            _impulseTimer = _impulseDuration;
        }

        private void LateUpdate()
        {
            ApplyAspectAndFovRules();

            float dt = Time.unscaledDeltaTime;
            if (_inHangarMode)
            {
                bool isLandscape = Screen.width >= Screen.height;
                Vector3 basePos = _hangarPodiumTarget != null ? _hangarPodiumTarget.position : Vector3.zero;
                Vector3 camOffset = isLandscape ? hangarCamPos : hangarPortraitCamPos;
                // В альбомном режиме сдвигаем точку фокуса влево, чтобы танк и ворота дока были в центре правой свободной зоны
                Vector3 lookAt = basePos + new Vector3(isLandscape ? hangarLandscapeLookOffsetX : 0f, hangarLookTarget.y, hangarLookTarget.z);
                transform.position = Vector3.Lerp(transform.position, basePos + camOffset, dt * 6f);
                transform.LookAt(lookAt);
                return;
            }

            if (_combatTarget == null) return;

            Vector3 desired = _combatTarget.position + combatOffset;
            _followPosition = Vector3.Lerp(_followPosition, desired, Time.deltaTime * followSpeed);
            Vector3 finalPos = _followPosition;

            if (_trauma > 0.001f)
            {
                float shake = _trauma * _trauma * 0.55f;
                finalPos.x += Random.Range(-shake, shake);
                finalPos.z += Random.Range(-shake, shake);
                _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 2.2f);
            }

            if (_impulseTimer > 0f)
            {
                _impulseTimer = Mathf.Max(0f, _impulseTimer - Time.deltaTime);
                float t = _impulseDuration > 0f ? (_impulseTimer / _impulseDuration) : 0f;
                finalPos += _impulseOffset * t;
            }

            transform.position = finalPos;
            transform.rotation = Quaternion.Euler(combatEuler);
        }

        private void ApplyAspectAndFovRules()
        {
            if (_cam == null || Screen.height <= 0 || Screen.width <= 0) return;

            float rawAspect = Screen.width / (float)Screen.height;
            bool isPortrait = rawAspect < 1f;
            _cam.fieldOfView = isPortrait ? portraitFov : landscapeFov;

            // В 3D-Ангаре рендерим на весь экран без черных полос по краям
            if (_inHangarMode)
            {
                _cam.rect = new Rect(0f, 0f, 1f, 1f);
                if (_backdropCam != null) _backdropCam.enabled = false;
                return;
            }

            // Требование Яндекс Игр 1.6.2.1 и 1.6.2.2: активное поле заполняет доступную область,
            // но длинная сторона активного игрового поля в бою не более 2:1 (ультраширокие >2:1 ограничиваются до 2.0f)
            const float MaxAspect = 2.0f;
            const float MinAspect = 0.5f;

            bool needsBackdropClear = false;
            if (rawAspect > MaxAspect)
            {
                float normalizedWidth = MaxAspect / rawAspect;
                _cam.rect = new Rect((1f - normalizedWidth) * 0.5f, 0f, normalizedWidth, 1f);
                needsBackdropClear = true;
            }
            else if (rawAspect < MinAspect)
            {
                float normalizedHeight = rawAspect / MinAspect;
                _cam.rect = new Rect(0f, (1f - normalizedHeight) * 0.5f, 1f, normalizedHeight);
                needsBackdropClear = true;
            }
            else
            {
                _cam.rect = new Rect(0f, 0f, 1f, 1f);
            }

            if (needsBackdropClear)
            {
                EnsureBackdropCamera();
                if (_backdropCam != null)
                {
                    _backdropCam.depth = _cam.depth - 10f;
                    _backdropCam.enabled = true;
                }
            }
            else if (_backdropCam != null)
            {
                _backdropCam.enabled = false;
            }
        }
    }
}
