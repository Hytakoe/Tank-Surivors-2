using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Core
{
    /// <summary>
    /// Заранее созданный пулируемый набор процедурных 3D-объектов для 3 динамических событий.
    /// Переиспользует существующие материалы (Mat_CombatGlowOpaque, Mat_CombatFxTransparent, Mat_ShockwaveRing)
    /// и меняет цвета/пульсацию строго через MaterialPropertyBlock без новых ассетов и аллокаций.
    /// </summary>
    public sealed class MidRunEventVisualRig
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Transform _root;
        private Material _glowMat;
        private Material _fxMat;
        private Material _ringMat;
        private Mesh _cylMesh;
        private Mesh _cubeMesh;
        private Mesh _sphereMesh;
        private Mesh _quadMesh;
        private MaterialPropertyBlock _mpb;
        private bool _initialized;

        // DropZone visual elements
        private GameObject _dropZoneRoot;
        private Transform _dzOuterRingTr;
        private Renderer _dzOuterRing;
        private Transform _dzInnerRingTr;
        private Renderer _dzInnerRing;
        private Transform _dzProgressDiscTr;
        private Renderer _dzProgressDisc;
        private Transform _dzRisingHaloTr;
        private Renderer _dzRisingHalo;
        private Renderer _dzBeamCore;
        private Renderer _dzBeamGlow;
        private Transform _dzDiamondTr;
        private Renderer _dzDiamondRend;
        private readonly Renderer[] _dzPylonRends = new Renderer[4];
        private readonly Renderer[] _dzPylonCapRends = new Renderer[4];

        // LootCourier visual elements + target component
        private LootCourierTarget3D _courierTarget;
        private Transform _courierRingInnerTr;
        private Transform _courierRingOuterTr;
        private Transform _courierCrystalTr;
        private Renderer _courierBeamRend;

        // OverloadTerminal visual elements
        private GameObject _terminalRoot;
        private Transform _termOuterRingTr;
        private Renderer _termOuterRing;
        private Transform _termInnerRingTr;
        private Renderer _termInnerRing;
        private Transform _termProgressDiscTr;
        private Renderer _termProgressDisc;
        private Transform _termRisingHaloTr;
        private Renderer _termRisingHalo;
        private Transform _termCrystalTr;
        private Renderer _termCrystalRend;
        private Transform _termOrbitRingTr;
        private Renderer _termOrbitRingRend;
        private Renderer _termBaseRend;
        private Renderer _termBeamCore;
        private Renderer _termBeamGlow;
        private readonly Renderer[] _termProngTipRends = new Renderer[3];

        public LootCourierTarget3D CourierTarget => _courierTarget;

        public void Initialize(
            Transform parent,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwaveRingPrefab,
            GameObject telegraphPrefab)
        {
            if (_initialized) return;
            _initialized = true;

            _mpb = new MaterialPropertyBlock();
            var rootGo = new GameObject("MidRunEventVisualPool");
            if (parent != null) rootGo.transform.SetParent(parent, false);
            _root = rootGo.transform;

            ResolveMaterials(projectilePlayerPrefab, explosionPrefab, shockwaveRingPrefab, telegraphPrefab);
            CachePrimitiveMeshes();

            BuildDropZone();
            BuildLootCourier();
            BuildOverloadTerminal();
            HideAll();
        }

        private void ResolveMaterials(
            GameObject projectilePrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            GameObject telegraphPrefab)
        {
            if (projectilePrefab != null)
            {
                var r = projectilePrefab.GetComponentInChildren<MeshRenderer>(true);
                if (r != null) _glowMat = r.sharedMaterial;
            }
            if (telegraphPrefab != null)
            {
                var r = telegraphPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (r != null) _fxMat = r.sharedMaterial;
            }
            if (_fxMat == null && explosionPrefab != null)
            {
                var r = explosionPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (r != null) _fxMat = r.sharedMaterial;
            }
            if (shockwavePrefab != null)
            {
                var r = shockwavePrefab.GetComponentInChildren<MeshRenderer>(true);
                if (r != null) _ringMat = r.sharedMaterial;
            }

            if (_glowMat == null) _glowMat = Resources.Load<Material>("Materials/Mat_CombatGlowOpaque");
            if (_fxMat == null) _fxMat = Resources.Load<Material>("Materials/Mat_CombatFxTransparent");
            if (_ringMat == null) _ringMat = Resources.Load<Material>("Materials/Mat_ShockwaveRing");

            if (_fxMat == null) _fxMat = _glowMat;
            if (_ringMat == null) _ringMat = _fxMat;
        }

        private void CachePrimitiveMeshes()
        {
            _cylMesh = GrabMesh(PrimitiveType.Cylinder);
            _cubeMesh = GrabMesh(PrimitiveType.Cube);
            _sphereMesh = GrabMesh(PrimitiveType.Sphere);
            _quadMesh = GrabMesh(PrimitiveType.Quad);
        }

        private static Mesh GrabMesh(PrimitiveType type)
        {
            GameObject tmp = GameObject.CreatePrimitive(type);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);
            return m;
        }

        private GameObject MakePart(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot, out Renderer rend)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            rend = mr;
            return go;
        }

        private void BuildDropZone()
        {
            _dropZoneRoot = new GameObject("Event_DropZone");
            _dropZoneRoot.transform.SetParent(_root, false);

            float r = MidRunEventController3D.DropZoneRadius;
            float outerDiam = r * 2.10f;
            GameObject outerGo = MakePart("OuterRing", _dropZoneRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 0.11f, 0f), new Vector3(outerDiam, outerDiam, 1f), Quaternion.Euler(90f, 0f, 0f), out _dzOuterRing);
            _dzOuterRingTr = outerGo.transform;

            GameObject innerGo = MakePart("InnerRotatingRing", _dropZoneRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 0.13f, 0f), new Vector3(r * 1.58f, r * 1.58f, 1f), Quaternion.Euler(90f, 0f, 0f), out _dzInnerRing);
            _dzInnerRingTr = innerGo.transform;

            GameObject progGo = MakePart("InnerProgressDisc", _dropZoneRoot.transform, _cylMesh, _fxMat, new Vector3(0f, 0.05f, 0f), new Vector3(0.8f, 0.02f, 0.8f), Quaternion.identity, out _dzProgressDisc);
            _dzProgressDiscTr = progGo.transform;

            GameObject haloGo = MakePart("RisingHalo", _dropZoneRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 0.2f, 0f), new Vector3(r * 2f, r * 2f, 1f), Quaternion.Euler(90f, 0f, 0f), out _dzRisingHalo);
            _dzRisingHaloTr = haloGo.transform;

            // Layered sky-piercing beacon column (unmistakable across top-down arena)
            MakePart("BeamCore", _dropZoneRoot.transform, _cylMesh, _fxMat, new Vector3(0f, 7.5f, 0f), new Vector3(0.72f, 7.5f, 0.72f), Quaternion.identity, out _dzBeamCore);
            MakePart("BeamGlow", _dropZoneRoot.transform, _cylMesh, _fxMat, new Vector3(0f, 6.5f, 0f), new Vector3(1.85f, 6.5f, 1.85f), Quaternion.identity, out _dzBeamGlow);

            // Large hovering center diamond marker
            GameObject dGo = MakePart("FloatingDiamond", _dropZoneRoot.transform, _cubeMesh, _glowMat, new Vector3(0f, 2.85f, 0f), new Vector3(1.18f, 1.18f, 1.18f), Quaternion.Euler(45f, 0f, 45f), out _dzDiamondRend);
            _dzDiamondTr = dGo.transform;

            // 4 perimeter tactical pylons marking the exact 4.5m capture radius
            for (int i = 0; i < 4; i++)
            {
                float ang = i * (Mathf.PI * 0.5f) + (Mathf.PI * 0.25f);
                float px = Mathf.Cos(ang) * r;
                float pz = Mathf.Sin(ang) * r;
                MakePart("PylonBase", _dropZoneRoot.transform, _cylMesh, _glowMat, new Vector3(px, 0.25f, pz), new Vector3(0.78f, 0.25f, 0.78f), Quaternion.identity, out Renderer baseR);
                ApplyTint(baseR, new Color(0.16f, 0.20f, 0.26f, 1f), Color.black);
                MakePart("PylonPost", _dropZoneRoot.transform, _cylMesh, _glowMat, new Vector3(px, 1.35f, pz), new Vector3(0.36f, 1.15f, 0.36f), Quaternion.identity, out _dzPylonRends[i]);
                MakePart("PylonCap", _dropZoneRoot.transform, _cubeMesh, _glowMat, new Vector3(px, 2.85f, pz), new Vector3(0.58f, 0.58f, 0.58f), Quaternion.Euler(45f, 0f, 45f), out _dzPylonCapRends[i]);
            }

            _dropZoneRoot.SetActive(false);
        }

        private void BuildLootCourier()
        {
            var go = new GameObject("Event_LootCourier");
            go.transform.SetParent(_root, false);
            var visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(go.transform, false);

            MakePart("CoreHull", visualRoot, _sphereMesh, _glowMat, Vector3.zero, new Vector3(1.65f, 0.78f, 1.95f), Quaternion.identity, out Renderer coreR);
            MakePart("WingL", visualRoot, _cubeMesh, _glowMat, new Vector3(-1.28f, 0.06f, -0.10f), new Vector3(1.12f, 0.22f, 0.82f), Quaternion.Euler(0f, 20f, -12f), out Renderer wingLR);
            MakePart("WingR", visualRoot, _cubeMesh, _glowMat, new Vector3(1.28f, 0.06f, -0.10f), new Vector3(1.12f, 0.22f, 0.82f), Quaternion.Euler(0f, -20f, 12f), out Renderer wingRR);
            MakePart("PodL", visualRoot, _cylMesh, _glowMat, new Vector3(-1.68f, 0.08f, -0.35f), new Vector3(0.46f, 0.52f, 0.46f), Quaternion.Euler(90f, 0f, 0f), out Renderer podLR);
            MakePart("PodR", visualRoot, _cylMesh, _glowMat, new Vector3(1.68f, 0.08f, -0.35f), new Vector3(0.46f, 0.52f, 0.46f), Quaternion.Euler(90f, 0f, 0f), out Renderer podRR);

            GameObject crystalGo = MakePart("DorsalCrystal", visualRoot, _cubeMesh, _glowMat, new Vector3(0f, 0.92f, 0f), new Vector3(0.68f, 0.68f, 0.68f), Quaternion.Euler(45f, 0f, 45f), out Renderer crystalR);
            _courierCrystalTr = crystalGo.transform;

            GameObject haloInGo = MakePart("GoldHaloInner", visualRoot, _quadMesh, _ringMat, new Vector3(0f, -0.58f, 0f), new Vector3(3.6f, 3.6f, 1f), Quaternion.Euler(90f, 0f, 0f), out Renderer haloInR);
            _courierRingInnerTr = haloInGo.transform;
            GameObject haloOutGo = MakePart("GoldHaloOuter", visualRoot, _quadMesh, _ringMat, new Vector3(0f, -0.60f, 0f), new Vector3(5.2f, 5.2f, 1f), Quaternion.Euler(90f, 0f, 0f), out Renderer haloOutR);
            _courierRingOuterTr = haloOutGo.transform;

            // Vertical golden tracking beam so the courier never disappears in enemy hordes
            MakePart("CourierBeam", go.transform, _cylMesh, _fxMat, new Vector3(0f, 5.2f, 0f), new Vector3(0.55f, 5.2f, 0.55f), Quaternion.identity, out _courierBeamRend);

            // Larger world-space HP bar (no Canvas, 0 allocations)
            var hpRoot = new GameObject("WorldHpBar").transform;
            hpRoot.SetParent(go.transform, false);
            hpRoot.localPosition = new Vector3(0f, 2.45f, 0f);
            hpRoot.localRotation = Quaternion.Euler(52f, 0f, 0f);

            MakePart("HpBg", hpRoot, _quadMesh, _glowMat, Vector3.zero, new Vector3(3.0f, 0.38f, 1f), Quaternion.identity, out Renderer bgR);
            ApplyTint(bgR, new Color(0.06f, 0.08f, 0.12f, 1f), Color.black);

            var fillPivot = new GameObject("HpFillPivot").transform;
            fillPivot.SetParent(hpRoot, false);
            fillPivot.localPosition = new Vector3(-1.40f, 0f, -0.02f);
            MakePart("HpFill", fillPivot, _quadMesh, _glowMat, new Vector3(1.40f, 0f, 0f), new Vector3(2.80f, 0.24f, 1f), Quaternion.identity, out Renderer fillR);
            ApplyTint(fillR, MidRunEventPalette.CourierGold, MidRunEventPalette.CourierGold * 1.6f);

            _courierTarget = go.AddComponent<LootCourierTarget3D>();
            _courierTarget.BindVisuals(visualRoot, hpRoot, fillPivot, new[] { coreR, wingLR, wingRR, podLR, podRR, crystalR, haloInR, haloOutR });
            go.SetActive(false);
        }

        private void BuildOverloadTerminal()
        {
            _terminalRoot = new GameObject("Event_OverloadTerminal");
            _terminalRoot.transform.SetParent(_root, false);

            float r = MidRunEventController3D.TerminalActivationRadius;
            GameObject outerGo = MakePart("OuterRing", _terminalRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 0.11f, 0f), new Vector3(r * 2.18f, r * 2.18f, 1f), Quaternion.Euler(90f, 0f, 0f), out _termOuterRing);
            _termOuterRingTr = outerGo.transform;
            GameObject innerGo = MakePart("InnerRing", _terminalRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 0.13f, 0f), new Vector3(r * 1.56f, r * 1.56f, 1f), Quaternion.Euler(90f, 0f, 0f), out _termInnerRing);
            _termInnerRingTr = innerGo.transform;

            GameObject progGo = MakePart("ProgressDisc", _terminalRoot.transform, _cylMesh, _fxMat, new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.02f, 0.6f), Quaternion.identity, out _termProgressDisc);
            _termProgressDiscTr = progGo.transform;

            GameObject haloGo = MakePart("RisingHalo", _terminalRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 0.2f, 0f), new Vector3(r * 2.1f, r * 2.1f, 1f), Quaternion.Euler(90f, 0f, 0f), out _termRisingHalo);
            _termRisingHaloTr = haloGo.transform;

            // Heavy stepped industrial pedestal + 3 tall containment prongs
            MakePart("BasePlate", _terminalRoot.transform, _cylMesh, _glowMat, new Vector3(0f, 0.22f, 0f), new Vector3(2.55f, 0.22f, 2.55f), Quaternion.identity, out Renderer plateR);
            ApplyTint(plateR, new Color(0.14f, 0.14f, 0.18f, 1f), Color.black);
            MakePart("Pedestal", _terminalRoot.transform, _cylMesh, _glowMat, new Vector3(0f, 0.90f, 0f), new Vector3(1.55f, 0.72f, 1.55f), Quaternion.identity, out _termBaseRend);

            for (int i = 0; i < 3; i++)
            {
                float ang = i * (Mathf.PI * 2f / 3f);
                float px = Mathf.Cos(ang) * 1.48f;
                float pz = Mathf.Sin(ang) * 1.48f;
                Quaternion tilt = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f) * Quaternion.Euler(-12f, 0f, 0f);
                MakePart("Prong", _terminalRoot.transform, _cubeMesh, _glowMat, new Vector3(px, 1.85f, pz), new Vector3(0.38f, 3.2f, 0.52f), tilt, out Renderer prongR);
                ApplyTint(prongR, new Color(0.18f, 0.17f, 0.22f, 1f), Color.black);
                MakePart("ProngTip", _terminalRoot.transform, _sphereMesh, _glowMat, new Vector3(px * 0.84f, 3.55f, pz * 0.84f), new Vector3(0.56f, 0.56f, 0.56f), Quaternion.identity, out _termProngTipRends[i]);
            }

            // Huge spinning reactor crystal + tilted orbit ring
            GameObject crystalGo = MakePart("CoreCrystal", _terminalRoot.transform, _cubeMesh, _glowMat, new Vector3(0f, 2.85f, 0f), new Vector3(1.22f, 1.22f, 1.22f), Quaternion.Euler(45f, 0f, 45f), out _termCrystalRend);
            _termCrystalTr = crystalGo.transform;
            GameObject orbitGo = MakePart("CoreOrbitRing", _terminalRoot.transform, _quadMesh, _ringMat, new Vector3(0f, 2.85f, 0f), new Vector3(3.4f, 3.4f, 1f), Quaternion.Euler(65f, 0f, 0f), out _termOrbitRingRend);
            _termOrbitRingTr = orbitGo.transform;

            // Tall sky-piercing warning column
            MakePart("BeamCore", _terminalRoot.transform, _cylMesh, _fxMat, new Vector3(0f, 7.0f, 0f), new Vector3(0.68f, 7.0f, 0.68f), Quaternion.identity, out _termBeamCore);
            MakePart("BeamGlow", _terminalRoot.transform, _cylMesh, _fxMat, new Vector3(0f, 6.2f, 0f), new Vector3(1.78f, 6.2f, 1.78f), Quaternion.identity, out _termBeamGlow);

            _terminalRoot.SetActive(false);
        }

        public void ShowDropZone(Vector3 worldPos)
        {
            HideAll();
            _dropZoneRoot.transform.position = new Vector3(worldPos.x, 0f, worldPos.z);
            _dropZoneRoot.SetActive(true);
            UpdateDropZone(0f, false, 0f);
        }

        public void UpdateDropZone(float progress01, bool playerInside, float time)
        {
            if (_dropZoneRoot == null || !_dropZoneRoot.activeSelf) return;
            Color accent = playerInside ? MidRunEventPalette.DropZoneHold : MidRunEventPalette.DropZonePrimary;
            float pulse = 0.78f + 0.22f * Mathf.Sin(time * (playerInside ? 8.0f : 4.2f));
            float r = MidRunEventController3D.DropZoneRadius;

            ApplyTint(_dzOuterRing, new Color(accent.r, accent.g, accent.b, pulse), accent * (2.4f * pulse));
            ApplyTint(_dzInnerRing, new Color(accent.r, accent.g, accent.b, 0.85f * pulse), accent * (2.0f * pulse));
            if (_dzOuterRingTr != null) _dzOuterRingTr.localRotation = Quaternion.Euler(90f, 0f, time * (playerInside ? 42f : 18f));
            if (_dzInnerRingTr != null) _dzInnerRingTr.localRotation = Quaternion.Euler(90f, 0f, -time * (playerInside ? 75f : 32f));

            float discDiam = Mathf.Lerp(0.90f, r * 1.96f, Mathf.Clamp01(progress01));
            _dzProgressDiscTr.localScale = new Vector3(discDiam, 0.02f, discDiam);
            float discAlpha = playerInside ? 0.44f : 0.24f;
            ApplyTint(_dzProgressDisc, new Color(accent.r, accent.g, accent.b, discAlpha), accent * (playerInside ? 1.8f : 1.0f));

            // Continuously rising holographic halo ring
            if (_dzRisingHaloTr != null)
            {
                float cycle = (time * (playerInside ? 0.95f : 0.55f)) % 1f;
                float haloY = Mathf.Lerp(0.15f, 5.4f, cycle);
                float haloDiam = r * Mathf.Lerp(1.98f, 1.55f, cycle);
                _dzRisingHaloTr.localPosition = new Vector3(0f, haloY, 0f);
                _dzRisingHaloTr.localScale = new Vector3(haloDiam, haloDiam, 1f);
                float haloAlpha = (1f - cycle) * 0.78f;
                ApplyTint(_dzRisingHalo, new Color(accent.r, accent.g, accent.b, haloAlpha), accent * (2.0f * haloAlpha));
            }

            // Layered sky-piercing beacon column
            float coreAlpha = Mathf.Lerp(0.55f, 0.30f, progress01) * pulse;
            float glowAlpha = Mathf.Lerp(0.24f, 0.12f, progress01) * pulse;
            ApplyTint(_dzBeamCore, new Color(accent.r, accent.g, accent.b, coreAlpha), accent * (2.8f * pulse));
            ApplyTint(_dzBeamGlow, new Color(accent.r, accent.g, accent.b, glowAlpha), accent * (1.8f * pulse));

            // Spinning center diamond marker
            if (_dzDiamondTr != null)
            {
                _dzDiamondTr.localPosition = new Vector3(0f, 2.85f + Mathf.Sin(time * 3.8f) * 0.32f, 0f);
                _dzDiamondTr.localRotation = Quaternion.Euler(45f, time * (playerInside ? 160f : 70f), 45f);
            }
            ApplyTint(_dzDiamondRend, accent, accent * (2.6f * pulse));

            // 4 glowing perimeter pylons
            Color pylonCol = new Color(accent.r, accent.g, accent.b, 1f);
            Color pylonEmit = accent * (2.2f * pulse);
            Color capEmit = accent * (3.2f * pulse);
            for (int i = 0; i < 4; i++)
            {
                ApplyTint(_dzPylonRends[i], pylonCol, pylonEmit);
                ApplyTint(_dzPylonCapRends[i], pylonCol, capEmit);
            }
        }

        public void UpdateCourierVisual(float dt, float time)
        {
            if (_courierTarget == null || !_courierTarget.IsTargetAlive) return;
            if (_courierRingInnerTr != null) _courierRingInnerTr.Rotate(0f, 0f, 150f * dt, Space.Self);
            if (_courierRingOuterTr != null) _courierRingOuterTr.Rotate(0f, 0f, -95f * dt, Space.Self);
            if (_courierCrystalTr != null)
            {
                _courierCrystalTr.localPosition = new Vector3(0f, 0.96f + Mathf.Sin(time * 5.2f) * 0.14f, 0f);
                _courierCrystalTr.Rotate(0f, 165f * dt, 0f, Space.World);
            }
            if (_courierBeamRend != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(time * 6.5f);
                Color gold = MidRunEventPalette.CourierGold;
                ApplyTint(_courierBeamRend, new Color(gold.r, gold.g, gold.b, 0.28f * pulse), gold * (2.4f * pulse));
            }
        }

        public void ShowTerminal(Vector3 worldPos)
        {
            HideAll();
            _terminalRoot.transform.position = new Vector3(worldPos.x, 0f, worldPos.z);
            _terminalRoot.SetActive(true);
            UpdateTerminal(false, 0f, false, 0f);
        }

        public void UpdateTerminal(bool running, float progress01, bool playerInside, float time)
        {
            if (_terminalRoot == null || !_terminalRoot.activeSelf) return;
            Color accent = running ? MidRunEventPalette.OverloadCritical : MidRunEventPalette.OverloadOrange;
            float pulse = 0.72f + 0.28f * Mathf.Sin(time * (running ? 11.5f : 4.8f));
            float r = MidRunEventController3D.TerminalActivationRadius;

            ApplyTint(_termOuterRing, new Color(accent.r, accent.g, accent.b, pulse), accent * (running ? 3.0f : 2.2f));
            ApplyTint(_termInnerRing, new Color(accent.r, accent.g, accent.b, 0.88f * pulse), accent * (running ? 2.6f : 1.8f));
            if (_termOuterRingTr != null) _termOuterRingTr.localRotation = Quaternion.Euler(90f, 0f, time * (running ? 68f : 24f));
            if (_termInnerRingTr != null) _termInnerRingTr.localRotation = Quaternion.Euler(90f, 0f, -time * (running ? 110f : 42f));

            ApplyTint(_termBaseRend, new Color(0.24f, 0.20f, 0.22f, 1f), accent * (running ? 1.4f * pulse : 0.6f * pulse));
            ApplyTint(_termCrystalRend, accent, accent * (running ? 3.5f * pulse : 2.4f * pulse));

            for (int i = 0; i < 3; i++)
            {
                ApplyTint(_termProngTipRends[i], accent, accent * (running ? 3.6f * pulse : 2.2f * pulse));
            }

            float discScale = running
                ? Mathf.Lerp(r * 2.28f, 0.9f, 1f - Mathf.Clamp01(progress01))
                : Mathf.Lerp(0.85f, r * 2.02f, Mathf.Clamp01(progress01));
            _termProgressDiscTr.localScale = new Vector3(discScale, 0.02f, discScale);
            float discAlpha = running ? 0.40f * pulse : (playerInside ? 0.46f : 0.22f);
            ApplyTint(_termProgressDisc, new Color(accent.r, accent.g, accent.b, discAlpha), accent * (running ? 2.2f : 1.4f));

            // Rising shockwave halo around spire
            if (_termRisingHaloTr != null)
            {
                float cycle = (time * (running ? 1.25f : 0.60f)) % 1f;
                float haloY = Mathf.Lerp(0.18f, 6.0f, cycle);
                float haloDiam = r * Mathf.Lerp(2.1f, running ? 2.8f : 1.45f, cycle);
                _termRisingHaloTr.localPosition = new Vector3(0f, haloY, 0f);
                _termRisingHaloTr.localScale = new Vector3(haloDiam, haloDiam, 1f);
                float haloAlpha = (1f - cycle) * (running ? 0.90f : 0.72f);
                ApplyTint(_termRisingHalo, new Color(accent.r, accent.g, accent.b, haloAlpha), accent * (2.6f * haloAlpha));
            }

            // Sky-piercing hazard beam
            float coreAlpha = (running ? 0.68f : 0.46f) * pulse;
            float glowAlpha = (running ? 0.30f : 0.20f) * pulse;
            ApplyTint(_termBeamCore, new Color(accent.r, accent.g, accent.b, coreAlpha), accent * (running ? 3.4f * pulse : 2.3f * pulse));
            ApplyTint(_termBeamGlow, new Color(accent.r, accent.g, accent.b, glowAlpha), accent * (running ? 2.4f * pulse : 1.6f * pulse));

            float bobY = 2.85f + Mathf.Sin(time * (running ? 8.0f : 3.2f)) * 0.24f;
            _termCrystalTr.localPosition = new Vector3(0f, bobY, 0f);
            _termCrystalTr.localRotation = Quaternion.Euler(45f, time * (running ? 240f : 85f), 45f);
            if (_termOrbitRingTr != null)
            {
                _termOrbitRingTr.localPosition = new Vector3(0f, bobY, 0f);
                _termOrbitRingTr.localRotation = Quaternion.Euler(65f + Mathf.Sin(time * 2.5f) * 14f, time * (running ? -210f : -90f), 0f);
                ApplyTint(_termOrbitRingRend, new Color(accent.r, accent.g, accent.b, 0.85f * pulse), accent * (2.8f * pulse));
            }
        }

        public void HideAll()
        {
            if (_dropZoneRoot != null && _dropZoneRoot.activeSelf) _dropZoneRoot.SetActive(false);
            if (_terminalRoot != null && _terminalRoot.activeSelf) _terminalRoot.SetActive(false);
            if (_courierTarget != null) _courierTarget.Deactivate();
        }

        public void Dispose()
        {
            HideAll();
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
                _root = null;
            }
            _initialized = false;
        }

        private void ApplyTint(Renderer r, Color baseCol, Color emissionCol)
        {
            if (r == null || _mpb == null) return;
            _mpb.Clear();
            _mpb.SetColor(BaseColorId, baseCol);
            _mpb.SetColor(EmissionColorId, emissionCol);
            r.SetPropertyBlock(_mpb);
        }
    }
}
