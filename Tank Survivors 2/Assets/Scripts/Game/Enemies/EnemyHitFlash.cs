using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// Вспышка урона вражеских ховер-танков и боссов строго через MaterialPropertyBlock (0 копий материалов, SRP Batcher).
    /// </summary>
    public sealed class EnemyHitFlash : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private float flashDuration = 0.06f;
        [SerializeField] private Color normalFlashColor = Color.white;
        [SerializeField] private Color critFlashColor = new Color(1f, 0.55f, 0.12f, 1f);
        [SerializeField] private float emissionIntensity = 2.0f;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private float _flashTimer;
        private bool _isFlashing;
        private bool _isOverheating;
        private bool _hasVulnerabilityTint;
        private Color _vulnerabilityColor = Color.white;
        private float _vulnerabilityIntensity;
        private bool _hasStatusTint;
        private Color _statusColor = Color.white;
        private float _statusIntensity;
        private bool _statusOverridesVulnerability = true;
        private bool _lastWasCrit;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_renderers == null)
            {
                Renderer[] all = GetComponentsInChildren<Renderer>(true);
                int count = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && !(all[i] is ParticleSystemRenderer) && all[i].GetComponentInParent<Bosses.BossCoreWeakpoint3D>() == null) count++;
                }
                _renderers = new Renderer[count];
                int idx = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && !(all[i] is ParticleSystemRenderer) && all[i].GetComponentInParent<Bosses.BossCoreWeakpoint3D>() == null)
                    {
                        _renderers[idx++] = all[i];
                    }
                }
            }
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }
        }

        public void TriggerFlash(bool isCrit = false)
        {
            if (_isOverheating) return;
            EnsureInitialized();
            if (!_isFlashing || _lastWasCrit != isCrit)
            {
                Color flashColor = isCrit ? critFlashColor : normalFlashColor;
                Color emissionColor = flashColor * emissionIntensity;
                for (int i = 0; i < _renderers.Length; i++)
                {
                    Renderer rend = _renderers[i];
                    if (rend == null) continue;
                    rend.GetPropertyBlock(_mpb);
                    _mpb.SetColor(BaseColorId, flashColor);
                    _mpb.SetColor(EmissionColorId, emissionColor);
                    rend.SetPropertyBlock(_mpb);
                }
                _isFlashing = true;
                _lastWasCrit = isCrit;
            }
            _flashTimer = flashDuration;
        }

        public void SetOverheatGlow(Color color, float intensity)
        {
            EnsureInitialized();
            _isOverheating = true;
            _isFlashing = false;
            Color emissionColor = color * intensity;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer rend = _renderers[i];
                if (rend == null) continue;
                rend.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetColor(EmissionColorId, emissionColor);
                rend.SetPropertyBlock(_mpb);
            }
        }

        public void SetVulnerabilityTint(Color color, float intensity)
        {
            EnsureInitialized();
            _hasVulnerabilityTint = true;
            _vulnerabilityColor = color;
            _vulnerabilityIntensity = intensity;
            if (!_isFlashing && !_isOverheating)
            {
                RefreshPersistentTint();
            }
        }

        public void ClearVulnerabilityTint()
        {
            if (!_hasVulnerabilityTint) return;
            _hasVulnerabilityTint = false;
            if (!_isFlashing && !_isOverheating)
            {
                RefreshPersistentTint();
            }
        }

        public void SetStatusTint(Color color, float intensity, bool overrideVulnerability = true)
        {
            EnsureInitialized();
            _hasStatusTint = true;
            _statusColor = color;
            _statusIntensity = intensity;
            _statusOverridesVulnerability = overrideVulnerability;
            if (!_isFlashing && !_isOverheating)
            {
                RefreshPersistentTint();
            }
        }

        public void ClearStatusTint()
        {
            if (!_hasStatusTint) return;
            _hasStatusTint = false;
            if (!_isFlashing && !_isOverheating)
            {
                RefreshPersistentTint();
            }
        }

        private void RefreshPersistentTint()
        {
            if (_hasStatusTint && (_statusOverridesVulnerability || !_hasVulnerabilityTint))
            {
                ApplyColorToRenderers(_statusColor, _statusIntensity);
            }
            else if (_hasVulnerabilityTint)
            {
                ApplyColorToRenderers(_vulnerabilityColor, _vulnerabilityIntensity);
            }
            else
            {
                ClearPropertyBlocks();
            }
        }

        private void ApplyColorToRenderers(Color color, float intensity)
        {
            Color emissionColor = color * intensity;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer rend = _renderers[i];
                if (rend == null) continue;
                rend.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetColor(EmissionColorId, emissionColor);
                rend.SetPropertyBlock(_mpb);
            }
        }

        private void ClearPropertyBlocks()
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(null);
                }
            }
        }

        public void TickFlash(float dt)
        {
            if (!_isFlashing || _isOverheating) return;
            _flashTimer -= dt;
            if (_flashTimer <= 0f)
            {
                _isFlashing = false;
                _flashTimer = 0f;
                RefreshPersistentTint();
            }
        }

        public void ResetFlash()
        {
            _isFlashing = false;
            _isOverheating = false;
            _hasVulnerabilityTint = false;
            _hasStatusTint = false;
            _statusOverridesVulnerability = true;
            _flashTimer = 0f;
            ClearPropertyBlocks();
        }

        private void OnDisable()
        {
            ResetFlash();
        }
    }
}
