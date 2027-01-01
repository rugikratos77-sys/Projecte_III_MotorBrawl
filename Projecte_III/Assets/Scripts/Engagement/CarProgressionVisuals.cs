using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233 / F-238: Zero-leak 3D Rocket League Car Customization & VFX Engine.
    /// Renders:
    /// - Unlockable Exhaust Trails (speed-scaled particles)
    /// - Unlockable Car Underglow Halos (pulsing dual-layer neon + Chroma RGB)
    /// - Unlockable Car Paint Finishes / Textures (cached 256x256 procedural wraps via CarPaintTextureFactory)
    /// - Unlockable 3D Sculpted Wheel Rims mounted directly on Wheel_FL/FR/BL/BR
    /// - Unlockable 3D Sculpted Rear Spoilers / Jet Boosters mounted flush on vehicleChasis trunk
    /// - Static SpawnKoExplosion(...) for Rocket League-style elimination VFX in Arena & 3D Garage Showroom!
    /// All meshes & materials are statically cached (HideFlags.DontUnloadUnusedAsset) -> ZERO material leaks!
    /// </summary>
    public sealed class CarProgressionVisuals : MonoBehaviour
    {
        public TrailId CurrentTrail { get; private set; } = TrailId.None;
        public UnderglowId CurrentUnderglow { get; private set; } = UnderglowId.None;
        public PaintFinishId CurrentPaintFinish { get; private set; } = PaintFinishId.Standard;
        public WheelStyleId CurrentWheelStyle { get; private set; } = WheelStyleId.Standard;
        public SpoilerStyleId CurrentSpoiler { get; private set; } = SpoilerStyleId.None;
        public bool IsLobbyShowcase { get; private set; }

        private static Mesh _sharedGlowQuadMesh;
        private static Mesh _sharedNeonRingMesh;
        private static Material _sharedNeonRingMat;
        private static readonly Dictionary<ulong, Material> SharedPartMaterials = new Dictionary<ulong, Material>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Transform _mountParent;
        private Rigidbody _rb;
        private VehicleTriggerAndCollisionEvents _vehicleEvents;
        private MeshRenderer _bodyRenderer;
        private Material _originalBodyMaterial;
        private Material _activeAppliedMaterial;
        private Color _lastAppliedBodyColor = new Color(0.94f, 0.18f, 0.22f, 1f);
        private int _lastBodyColorIndex = -1;
        private bool _hasBodyColorOverride;

        private ParticleSystem _trailPs;
        private ParticleSystemRenderer _trailRenderer;
        private GameObject _glowOuterObj;
        private MeshRenderer _glowOuterRenderer;
        private GameObject _glowInnerObj;
        private MeshRenderer _glowInnerRenderer;
        private GameObject _glowRingObj;
        private MeshRenderer _glowRingRenderer;
        private MaterialPropertyBlock _outerMpb;
        private MaterialPropertyBlock _innerMpb;
        private MaterialPropertyBlock _ringMpb;

        private GameObject _spoilerRoot;
        private readonly List<GameObject> _wheelAttachments = new List<GameObject>(4);
        private readonly List<MeshRenderer> _chromaWheelRenderers = new List<MeshRenderer>(8);
        private MaterialPropertyBlock _chromaWheelMpb;

        private float _animClock;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _vehicleEvents = GetComponent<VehicleTriggerAndCollisionEvents>();
            ResolveBodyReferences();
            _outerMpb = new MaterialPropertyBlock();
            _innerMpb = new MaterialPropertyBlock();
            _ringMpb = new MaterialPropertyBlock();
            _chromaWheelMpb = new MaterialPropertyBlock();
        }

        private void ResolveBodyReferences()
        {
            if (_vehicleEvents == null)
                _vehicleEvents = GetComponent<VehicleTriggerAndCollisionEvents>();
            if (_mountParent == null)
            {
                Transform chasis = transform.Find("vehicleChasis");
                _mountParent = chasis != null ? chasis : transform;
            }
            if (_bodyRenderer == null && _mountParent != null && _mountParent.childCount > 0)
            {
                _bodyRenderer = _mountParent.GetChild(0).GetComponent<MeshRenderer>();
                if (_bodyRenderer != null && _originalBodyMaterial == null)
                {
                    Material cur = _bodyRenderer.sharedMaterial;
                    // Never capture an already-skinned paint finish material as the clean un-skinned base!
                    if (cur != null && cur.HasProperty("_PaintFinishId") && cur.GetFloat("_PaintFinishId") > 0.5f)
                    {
                        int ci = MotorBrawl.Online.OnlineCarColorUtility.ResolveColorIndex(cur.name);
                        _originalBodyMaterial = MotorBrawl.Online.OnlineCarColorUtility.GetDisplayMaterial(ci) ?? cur;
                    }
                    else
                    {
                        _originalBodyMaterial = cur;
                    }
                }
            }
        }

        public void ApplyLoadout(TrailId trail, UnderglowId underglow, bool isLobbyShowcase = false)
        {
            ApplyFullLoadout(
                trail,
                underglow,
                CurrentPaintFinish,
                CurrentWheelStyle,
                CurrentSpoiler,
                bodyColorOverride: _hasBodyColorOverride ? (Color?)_lastAppliedBodyColor : null,
                isLobbyShowcase: isLobbyShowcase);
        }

        public void ApplyFullLoadout(
            TrailId trail,
            UnderglowId underglow,
            PaintFinishId paintFinish,
            WheelStyleId wheelStyle,
            SpoilerStyleId spoilerStyle,
            Color? bodyColorOverride = null,
            bool isLobbyShowcase = false,
            int explicitColorIndex = -1)
        {
            ResolveBodyReferences();
            if (_outerMpb == null) _outerMpb = new MaterialPropertyBlock();
            if (_innerMpb == null) _innerMpb = new MaterialPropertyBlock();
            if (_ringMpb == null) _ringMpb = new MaterialPropertyBlock();
            if (_chromaWheelMpb == null) _chromaWheelMpb = new MaterialPropertyBlock();

            bool trailChanged = CurrentTrail != trail;
            CurrentTrail = trail;
            CurrentUnderglow = underglow;
            IsLobbyShowcase = isLobbyShowcase;

            ConfigureTrailVisual(trail, isLobbyShowcase, trailChanged);
            ConfigureUnderglowVisual(underglow, isLobbyShowcase);
            ApplyPaintFinish(paintFinish, bodyColorOverride, explicitColorIndex);
            ApplyWheelStyle(wheelStyle);
            ApplySpoilerStyle(spoilerStyle);
        }

        /// <summary>
        /// Called by ChangeColor after swapping a Lobby car's base material so any active PaintFinish
        /// (Carbon Fiber, Stripes, Flames, etc.) automatically re-applies cleanly on top of the new color!
        /// </summary>
        public void NotifyBaseColorMaterialChanged(Material newBaseMaterial, Color baseColor, int colorIndex = -1)
        {
            ResolveBodyReferences();
            if (newBaseMaterial != null && (!newBaseMaterial.HasProperty("_PaintFinishId") || newBaseMaterial.GetFloat("_PaintFinishId") < 0.5f))
                _originalBodyMaterial = newBaseMaterial;
            _lastAppliedBodyColor = baseColor;
            _lastBodyColorIndex = colorIndex;
            _hasBodyColorOverride = false;
            ApplyPaintFinish(CurrentPaintFinish, baseColor, colorIndex);
        }

        public void ApplyPaintFinish(PaintFinishId paintFinish, Color? explicitBaseColor = null, int explicitColorIndex = -1)
        {
            ResolveBodyReferences();
            CurrentPaintFinish = paintFinish;
            if (_bodyRenderer == null) return;

            if (explicitColorIndex >= 0)
            {
                _lastBodyColorIndex = explicitColorIndex;
                Material colorMat = MotorBrawl.Online.OnlineCarColorUtility.GetDisplayMaterial(explicitColorIndex);
                if (colorMat != null) _originalBodyMaterial = colorMat;
            }
            else if (_originalBodyMaterial == null && _vehicleEvents != null && _vehicleEvents.DefaultMaterial != null)
            {
                Material dm = _vehicleEvents.DefaultMaterial;
                if (dm.HasProperty("_PaintFinishId") && dm.GetFloat("_PaintFinishId") > 0.5f)
                    _originalBodyMaterial = MotorBrawl.Online.OnlineCarColorUtility.GetDisplayMaterial(
                        MotorBrawl.Online.OnlineCarColorUtility.ResolveColorIndex(dm.name)) ?? dm;
                else
                    _originalBodyMaterial = dm;
            }

            if (explicitBaseColor.HasValue)
            {
                _lastAppliedBodyColor = explicitBaseColor.Value;
                _hasBodyColorOverride = true;
            }
            else if (_originalBodyMaterial != null)
            {
                Color extracted = ExtractMaterialColor(_originalBodyMaterial);
                if (extracted.a > 0.05f && extracted != Color.white)
                    _lastAppliedBodyColor = extracted;
            }

            Material targetMat;
            if (paintFinish == PaintFinishId.Standard)
            {
                targetMat = _originalBodyMaterial;
            }
            else
            {
                targetMat = CarPaintTextureFactory.GetCarBodyMaterial(paintFinish, _lastAppliedBodyColor, _originalBodyMaterial, _lastBodyColorIndex);
            }

            if (targetMat == null) return;
            _activeAppliedMaterial = targetMat;

            // F-240: Update BOTH VehicleTriggerAndCollisionEvents.DefaultMaterial AND _bodyRenderer.sharedMaterial!
            // Without updating DefaultMaterial, VehicleTriggerAndCollisionEvents.Update() immediately reverts the
            // mesh back to the un-skinned base material on the very next frame (causing the skin to disappear & flicker!).
            if (_vehicleEvents != null && _vehicleEvents.DefaultMaterial != targetMat)
                _vehicleEvents.DefaultMaterial = targetMat;

            // Preserve active respawn ghost-blink material during immunity; VehicleTriggerAndCollisionEvents
            // will cleanly restore our skinned DefaultMaterial on the very next non-ghost frame!
            bool isGhostBlinking = _vehicleEvents != null && _vehicleEvents.inmunity
                && _bodyRenderer.sharedMaterial != null
                && _bodyRenderer.sharedMaterial.name.IndexOf("Ghost", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isGhostBlinking && _bodyRenderer.sharedMaterial != targetMat)
                _bodyRenderer.sharedMaterial = targetMat;
        }

        private static Color ExtractMaterialColor(Material mat)
        {
            if (mat == null) return new Color(0.94f, 0.18f, 0.22f, 1f);
            if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
            if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
            return new Color(0.94f, 0.18f, 0.22f, 1f);
        }

        public void ApplyWheelStyle(WheelStyleId style)
        {
            if (CurrentWheelStyle == style && (style == WheelStyleId.Standard || _wheelAttachments.Count > 0))
                return;
            CurrentWheelStyle = style;

            for (int i = 0; i < _wheelAttachments.Count; i++)
                if (_wheelAttachments[i] != null) Destroy(_wheelAttachments[i]);
            _wheelAttachments.Clear();
            _chromaWheelRenderers.Clear();

            if (style == WheelStyleId.Standard)
                return;

            string[] wheelNames = { "Wheel_FL", "Wheel_FR", "Wheel_BL", "Wheel_BR" };
            var def = PlayerProgressionStore.GetWheelStyleDef(style);
            bool unlitGlow = style == WheelStyleId.NeonCyanRim || style == WheelStyleId.ToxicHazard || style == WheelStyleId.ChromaPulse;

            Mesh rimRing = CarHatMeshFactory.BuildTorusMesh("WheelRimRing", 0.21f, 0.036f, 22, 10);
            Mesh innerHub = CarHatMeshFactory.BuildLatheMesh("WheelInnerHub", new[]
            {
                new Vector2(0.115f, -0.025f),
                new Vector2(0.105f, 0.025f),
                new Vector2(0.048f, 0.048f),
                new Vector2(0.002f, 0.056f)
            }, 14);
            Mesh spikeMesh = CarHatMeshFactory.BuildLatheMesh("WheelSpike", new[]
            {
                new Vector2(0.082f, 0.00f),
                new Vector2(0.038f, 0.12f),
                new Vector2(0.004f, 0.22f)
            }, 12);
            Mesh spokeMesh = CarHatMeshFactory.BuildBeveledSquareBase("WheelSpoke", 0.19f, 0.020f, 0.034f);

            // Wheels Models is a sibling of VehicleLogic1 under Vehicle Set 1 — search parent root too!
            Transform wheelSearchRoot = transform.parent != null ? transform.parent : transform;
            for (int w = 0; w < wheelNames.Length; w++)
            {
                Transform wt = FindDeepChild(transform, wheelNames[w]) ?? FindDeepChild(wheelSearchRoot, wheelNames[w]);
                if (wt == null) continue;

                // In Vehicle Set 1.prefab, Wheel_FL/BL have identity Y-rot (outer face = -X) and Wheel_FR/BR have 180° Y-rot (outer face ALSO = -X!).
                // Offset to -0.222f so the glowing rim ring & hubcap sit 100% crisp & unoccluded inside the outer tire sidewall!
                GameObject hubRoot = new GameObject($"MB_WheelRim_{style}");
                hubRoot.transform.SetParent(wt, false);
                hubRoot.transform.localPosition = new Vector3(-0.222f, 0f, 0f);
                hubRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                hubRoot.transform.localScale = Vector3.one;

                var ringMr = AddPart(hubRoot.transform, "RimRing", rimRing, Vector3.zero, Quaternion.identity, Vector3.one, def.RimColor, unlitGlow);
                var hubMr = AddPart(hubRoot.transform, "HubCap", innerHub, Vector3.zero, Quaternion.identity, Vector3.one, def.AccentColor, unlitGlow);

                if (style == WheelStyleId.GoldAlloys || style == WheelStyleId.CrimsonTurbo || style == WheelStyleId.ToxicHazard)
                {
                    AddPart(hubRoot.transform, "SpokeA", spokeMesh, new Vector3(0f, 0.005f, 0f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.95f, 1f, 0.22f), def.RimColor, unlitGlow);
                    AddPart(hubRoot.transform, "SpokeB", spokeMesh, new Vector3(0f, 0.005f, 0f), Quaternion.Euler(0f, 60f, 0f), new Vector3(0.95f, 1f, 0.22f), def.RimColor, unlitGlow);
                    AddPart(hubRoot.transform, "SpokeC", spokeMesh, new Vector3(0f, 0.005f, 0f), Quaternion.Euler(0f, 120f, 0f), new Vector3(0.95f, 1f, 0.22f), def.RimColor, unlitGlow);
                }
                else if (style == WheelStyleId.RoyalSpikes)
                {
                    AddPart(hubRoot.transform, "CenterSpike", spikeMesh, new Vector3(0f, 0.03f, 0f), Quaternion.identity, Vector3.one, def.AccentColor, false);
                }

                if (def.IsRainbow)
                {
                    if (ringMr != null) _chromaWheelRenderers.Add(ringMr);
                    if (hubMr != null) _chromaWheelRenderers.Add(hubMr);
                }

                _wheelAttachments.Add(hubRoot);
            }
        }

        public void ApplySpoilerStyle(SpoilerStyleId style)
        {
            ResolveBodyReferences();
            if (CurrentSpoiler == style && (style == SpoilerStyleId.None || _spoilerRoot != null))
                return;
            CurrentSpoiler = style;

            if (_spoilerRoot != null)
            {
                Destroy(_spoilerRoot);
                _spoilerRoot = null;
            }

            if (style == SpoilerStyleId.None || _mountParent == null)
                return;

            var def = PlayerProgressionStore.GetSpoilerDef(style);
            _spoilerRoot = new GameObject($"MB_Spoiler_{style}");
            _spoilerRoot.transform.SetParent(_mountParent, false);
            // F-255: Seat spoiler proudly on the actual rear trunk deck scaled proportionally to car width
            // so every one of the 7 sculpted Garage Spoilers is bold, crisp, and unmistakable!
            Vector3 trunkPos = ComputeTrunkMountLocalPosition(_mountParent, out float carSpanX);
            _spoilerRoot.transform.localPosition = trunkPos;
            _spoilerRoot.transform.localRotation = Quaternion.identity;
            float spoilerScale = Mathf.Clamp(carSpanX * 0.54f, 0.92f, 1.35f);
            _spoilerRoot.transform.localScale = Vector3.one * spoilerScale;

            Mesh blade = CarHatMeshFactory.BuildBeveledSquareBase("SpoilerBlade", 0.50f, 0.06f, 0.085f);
            Mesh strut = CarHatMeshFactory.BuildBeveledSquareBase("SpoilerStrut", 0.10f, 0.02f, 0.44f);
            Mesh nozzle = CarHatMeshFactory.BuildLatheMesh("SpoilerJetNozzle", new[]
            {
                new Vector2(0.18f, 0.00f),
                new Vector2(0.22f, 0.14f),
                new Vector2(0.17f, 0.48f),
                new Vector2(0.12f, 0.54f)
            }, 18);
            Mesh ring = CarHatMeshFactory.BuildTorusMesh("SpoilerJetGlow", 0.14f, 0.036f, 18, 10);

            switch (style)
            {
                case SpoilerStyleId.StreetLip:
                    AddPart(_spoilerRoot.transform, "LipBlade", blade, new Vector3(0f, 0.08f, -0.04f), Quaternion.Euler(14f, 0f, 0f), new Vector3(1.85f, 0.9f, 0.34f), def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "LipAccent", blade, new Vector3(0f, 0.13f, -0.08f), Quaternion.Euler(14f, 0f, 0f), new Vector3(1.78f, 0.35f, 0.14f), def.AccentColor, true);
                    break;

                case SpoilerStyleId.GtWing:
                case SpoilerStyleId.GoldCrownWing:
                    AddPart(_spoilerRoot.transform, "StrutL", strut, new Vector3(-0.54f, 0.00f, 0.04f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.40f, 1.05f, 1.05f), def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "StrutR", strut, new Vector3( 0.54f, 0.00f, 0.04f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.40f, 1.05f, 1.05f), def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "MainWing", blade, new Vector3(0f, 0.46f, -0.06f), Quaternion.Euler(10f, 0f, 0f), new Vector3(2.08f, 0.85f, 0.46f), def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "EndPlateL", blade, new Vector3(-1.05f, 0.45f, -0.06f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.40f, 0.22f, 0.54f), def.AccentColor, false);
                    AddPart(_spoilerRoot.transform, "EndPlateR", blade, new Vector3( 1.05f, 0.45f, -0.06f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.40f, 0.22f, 0.54f), def.AccentColor, false);
                    break;

                case SpoilerStyleId.TwinTurbine:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 p = new Vector3(s * 0.44f, 0.24f, 0.12f);
                        AddPart(_spoilerRoot.transform, s < 0 ? "JetL" : "JetR", nozzle, p, Quaternion.Euler(-90f, 0f, 0f), Vector3.one, def.PrimaryColor, false);
                        AddPart(_spoilerRoot.transform, s < 0 ? "JetGlowL" : "JetGlowR", ring, p + new Vector3(0f, 0f, -0.50f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, def.AccentColor, true);
                    }
                    AddPart(_spoilerRoot.transform, "CrossBridge", blade, new Vector3(0f, 0.22f, -0.05f), Quaternion.identity, new Vector3(1.15f, 0.7f, 0.34f), def.PrimaryColor, false);
                    break;

                case SpoilerStyleId.SharkFin:
                    AddPart(_spoilerRoot.transform, "DorsalFin", blade, new Vector3(0f, 0.42f, 0.22f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.95f, 0.75f, 1.10f), def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "FinTrim", blade, new Vector3(0f, 0.62f, 0.12f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.45f, 0.90f, 0.65f), def.AccentColor, true);
                    AddPart(_spoilerRoot.transform, "TailLip", blade, new Vector3(0f, 0.14f, -0.10f), Quaternion.Euler(12f, 0f, 0f), new Vector3(1.88f, 0.8f, 0.40f), def.PrimaryColor, false);
                    break;

                case SpoilerStyleId.DevilHorns:
                    Mesh hornL = CarHatMeshFactory.BuildCurvedVikingHorn("SpoilerDemonL", mirrorX: true);
                    Mesh hornR = CarHatMeshFactory.BuildCurvedVikingHorn("SpoilerDemonR", mirrorX: false);
                    AddPart(_spoilerRoot.transform, "DemonWingL", hornL, new Vector3(-0.34f, 0.08f, -0.04f), Quaternion.Euler(-28f, -16f, 0f), Vector3.one * 1.45f, def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "DemonWingR", hornR, new Vector3( 0.34f, 0.08f, -0.04f), Quaternion.Euler(-28f,  16f, 0f), Vector3.one * 1.45f, def.PrimaryColor, false);
                    AddPart(_spoilerRoot.transform, "DemonCore", blade, new Vector3(0f, 0.14f, -0.04f), Quaternion.identity, new Vector3(1.35f, 0.75f, 0.32f), def.AccentColor, false);
                    break;

                case SpoilerStyleId.HoloBlade:
                    AddPart(_spoilerRoot.transform, "HoloPylonL", strut, new Vector3(-0.52f, 0.02f, 0.04f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.36f, 0.82f, 0.82f), def.AccentColor, false);
                    AddPart(_spoilerRoot.transform, "HoloPylonR", strut, new Vector3( 0.52f, 0.02f, 0.04f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.36f, 0.82f, 0.82f), def.AccentColor, false);
                    AddPart(_spoilerRoot.transform, "HoloLaserMain", blade, new Vector3(0f, 0.56f, -0.08f), Quaternion.Euler(8f, 0f, 0f), new Vector3(2.34f, 0.75f, 0.44f), def.PrimaryColor, true);
                    AddPart(_spoilerRoot.transform, "HoloLaserSub", blade, new Vector3(0f, 0.78f, -0.14f), Quaternion.Euler(14f, 0f, 0f), new Vector3(1.90f, 0.45f, 0.24f), def.AccentColor, true);
                    break;
            }
        }

        private static MeshRenderer AddPart(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Color col, bool unlit)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetSharedPartMaterial(col, unlit);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private static Material GetSharedPartMaterial(Color color, bool unlit)
        {
            Color32 c = (Color32)color;
            ulong key = ((ulong)c.r) | ((ulong)c.g << 8) | ((ulong)c.b << 16) | ((ulong)c.a << 24) | (unlit ? (1UL << 32) : 0UL);
            if (SharedPartMaterials.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader shader = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material mat = new Material(shader);
            mat.name = $"MB_CarPart_{c.r:X2}{c.g:X2}{c.b:X2}_{(unlit ? "U" : "T")}";
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", 2.0f);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.015f);
            if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", 0.05f);
            SharedPartMaterials[key] = mat;
            return mat;
        }

        private static Vector3 ComputeTrunkMountLocalPosition(Transform chasis, out float spanX)
        {
            float trunkY = 1.08f;
            float trunkZ = -1.68f;
            spanX = 1.95f;
            if (chasis != null && chasis.childCount > 0)
            {
                MeshFilter mf = chasis.GetChild(0).GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds b = mf.sharedMesh.bounds;
                    Transform bt = mf.transform;
                    float minX = float.MaxValue, maxX = float.MinValue;
                    float minZ = float.MaxValue, maxZ = float.MinValue;
                    float maxY = float.MinValue, minY = float.MaxValue;
                    Vector3 c = b.center, e = b.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 lp = chasis.InverseTransformPoint(bt.TransformPoint(c + new Vector3(sx * e.x, sy * e.y, sz * e.z)));
                        if (lp.x < minX) minX = lp.x;
                        if (lp.x > maxX) maxX = lp.x;
                        if (lp.z < minZ) minZ = lp.z;
                        if (lp.z > maxZ) maxZ = lp.z;
                        if (lp.y > maxY) maxY = lp.y;
                        if (lp.y < minY) minY = lp.y;
                    }
                    if (maxX > minX + 0.5f) spanX = maxX - minX;
                    if (maxZ > minZ + 0.5f) trunkZ = minZ + (maxZ - minZ) * 0.09f;
                    if (maxY > minY + 0.5f) trunkY = Mathf.Lerp(minY, maxY, 0.59f);
                }
            }
            return new Vector3(0f, trunkY, trunkZ);
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform nested = FindDeepChild(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }

        private void ConfigureTrailVisual(TrailId trail, bool isLobbyShowcase, bool emitShowcaseBurst = false)
        {
            if (trail == TrailId.None)
            {
                if (_trailPs != null)
                {
                    _trailPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    _trailPs.gameObject.SetActive(false);
                }
                return;
            }

            if (_trailPs == null)
            {
                GameObject psObj = new GameObject("MB_ProgressionTrail");
                psObj.transform.SetParent(_mountParent, false);
                psObj.transform.localPosition = new Vector3(0f, 0.46f, -1.95f);
                psObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                _trailPs = psObj.AddComponent<ParticleSystem>();
                _trailRenderer = psObj.GetComponent<ParticleSystemRenderer>();
                _trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _trailRenderer.receiveShadows = false;

                var main = _trailPs.main;
                main.playOnAwake = false;
                main.loop = true;
                main.maxParticles = 120;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);

                var shape = _trailPs.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.15f, 0.22f, 0.12f);

                var sizeOverLife = _trailPs.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.08f));

                var colorOverLife = _trailPs.colorOverLifetime;
                colorOverLife.enabled = true;
                Gradient fadeGrad = new Gradient();
                fadeGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.70f, 0.55f), new GradientAlphaKey(0f, 1f) });
                colorOverLife.color = new ParticleSystem.MinMaxGradient(fadeGrad);
            }

            TrailDefinition def = PlayerProgressionStore.GetTrailDef(trail);
            bool sparkStyle = trail == TrailId.TurboSparks
                || trail == TrailId.CyberLightning
                || trail == TrailId.StarlightConfetti;

            // F-254: In Lobby Showcase, angle the exhaust plume vividly past the rear flank & upward using crisp
            // alpha-blended particles (never washed out by the bright salmon bay!) so Trail changes pop immediately!
            if (_trailPs != null)
            {
                _trailPs.transform.localPosition = isLobbyShowcase
                    ? new Vector3(0.18f, 0.62f, -1.48f)
                    : new Vector3(0f, 0.46f, -1.95f);
                _trailPs.transform.localRotation = isLobbyShowcase
                    ? Quaternion.Euler(-24f, 146f, 0f)
                    : Quaternion.Euler(0f, 180f, 0f);
                var shapeMod = _trailPs.shape;
                shapeMod.scale = isLobbyShowcase
                    ? new Vector3(2.05f, 0.36f, 0.30f)
                    : new Vector3(1.15f, 0.22f, 0.12f);
            }

            if (_trailRenderer != null)
            {
                bool useAdditive = !isLobbyShowcase;
                string suffix = isLobbyShowcase ? "Lobby" : "Arena";
                _trailRenderer.sharedMaterial = sparkStyle
                    ? CartoonParticleMaterials.GetSparkBurstMaterial($"ProgTrailSpark_{suffix}", Color.white, additive: useAdditive)
                    : CartoonParticleMaterials.GetSoftOrbMaterial($"ProgTrailOrb_{suffix}", Color.white, additive: useAdditive);
            }

            var mainMod = _trailPs.main;
            mainMod.simulationSpace = isLobbyShowcase
                ? ParticleSystemSimulationSpace.Local
                : ParticleSystemSimulationSpace.World;
            mainMod.useUnscaledTime = isLobbyShowcase;
            mainMod.startColor = new ParticleSystem.MinMaxGradient(def.PrimaryColor, def.SecondaryColor);
            mainMod.startLifetime = isLobbyShowcase
                ? new ParticleSystem.MinMaxCurve(0.42f, 0.68f)
                : new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            mainMod.startSpeed = isLobbyShowcase
                ? new ParticleSystem.MinMaxCurve(4.6f, 7.6f)
                : new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            mainMod.startSize = isLobbyShowcase
                ? new ParticleSystem.MinMaxCurve(0.68f, 1.28f)
                : (sparkStyle
                    ? new ParticleSystem.MinMaxCurve(0.34f, 0.72f)
                    : new ParticleSystem.MinMaxCurve(0.42f, 0.82f));

            var emission = _trailPs.emission;
            emission.enabled = true;
            emission.rateOverTime = isLobbyShowcase ? 38f : 12f;

            _trailPs.gameObject.SetActive(true);
            if (emitShowcaseBurst && isLobbyShowcase)
                _trailPs.Clear(true);
            if (!_trailPs.isPlaying)
                _trailPs.Play();
            if (emitShowcaseBurst && isLobbyShowcase)
                _trailPs.Emit(24);
        }

        private void ConfigureUnderglowVisual(UnderglowId underglow, bool isLobbyShowcase)
        {
            if (underglow == UnderglowId.None)
            {
                if (_glowOuterObj != null) _glowOuterObj.SetActive(false);
                if (_glowInnerObj != null) _glowInnerObj.SetActive(false);
                if (_glowRingObj != null) _glowRingObj.SetActive(false);
                return;
            }

            EnsureUnderglowQuads();
            // F-254 / F-258: Sleek chassis-hugging underglow + luminous underbody neon tube staying 100% inside the car bay!
            if (_glowOuterObj != null)
            {
                _glowOuterObj.transform.localScale = isLobbyShowcase ? new Vector3(2.95f, 1f, 4.25f) : new Vector3(3.4f, 1f, 4.6f);
                _glowOuterObj.SetActive(true);
            }
            if (_glowInnerObj != null)
            {
                _glowInnerObj.transform.localScale = isLobbyShowcase ? new Vector3(2.15f, 1f, 3.25f) : new Vector3(2.3f, 1f, 3.4f);
                _glowInnerObj.SetActive(true);
            }
            if (_glowRingObj != null)
            {
                _glowRingObj.transform.localPosition = new Vector3(0f, -0.32f, -0.05f);
                _glowRingObj.transform.localScale = isLobbyShowcase ? new Vector3(0.84f, 0.50f, 1.30f) : new Vector3(0.82f, 0.45f, 1.26f);
                _glowRingObj.SetActive(true);
            }
            ApplyUnderglowColorNow(0f);
        }

        private void EnsureUnderglowQuads()
        {
            Mesh quad = GetSharedHorizontalQuadMesh();
            Material sharedMat = CartoonParticleMaterials.GetSoftOrbMaterial("ProgUnderglowHalo", Color.white, additive: false);

            if (_glowOuterObj == null)
                _glowOuterObj = CreateGlowQuad("MB_UnderglowOuter", new Vector3(0f, -0.44f, -0.05f), new Vector3(2.95f, 1f, 4.25f), quad, sharedMat, out _glowOuterRenderer);
            if (_glowInnerObj == null)
                _glowInnerObj = CreateGlowQuad("MB_UnderglowInner", new Vector3(0f, -0.41f, -0.05f), new Vector3(2.15f, 1f, 3.25f), quad, sharedMat, out _glowInnerRenderer);
            if (_glowRingObj == null)
            {
                if (_sharedNeonRingMesh == null)
                {
                    _sharedNeonRingMesh = CarHatMeshFactory.BuildTorusMesh("CarUnderglowNeonRing_v2", 1.18f, 0.065f, 36, 12);
                    _sharedNeonRingMesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                if (_sharedNeonRingMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    _sharedNeonRingMat = new Material(s);
                    _sharedNeonRingMat.name = "MB_SharedUnderglowNeonRing";
                    _sharedNeonRingMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    _sharedNeonRingMat.color = Color.white;
                    if (_sharedNeonRingMat.HasProperty("_BaseColor")) _sharedNeonRingMat.SetColor("_BaseColor", Color.white);
                }
                _glowRingObj = CreateGlowQuad("MB_UnderglowRing", new Vector3(0f, -0.32f, -0.05f), new Vector3(0.84f, 0.50f, 1.30f), _sharedNeonRingMesh, _sharedNeonRingMat, out _glowRingRenderer);
            }
        }

        private GameObject CreateGlowQuad(string objName, Vector3 localPos, Vector3 localScale, Mesh mesh, Material sharedMat, out MeshRenderer mr)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        private void Update()
        {
            _animClock += Time.unscaledDeltaTime;

            if (CurrentUnderglow != UnderglowId.None && _glowOuterRenderer != null && _glowOuterObj.activeSelf)
                ApplyUnderglowColorNow(_animClock);

            if (_chromaWheelRenderers.Count > 0 && _chromaWheelMpb != null)
            {
                Color c = Color.HSVToRGB(Mathf.Repeat(_animClock * 0.45f, 1f), 0.90f, 1f);
                _chromaWheelMpb.SetColor(BaseColorId, c);
                _chromaWheelMpb.SetColor(ColorId, c);
                for (int i = 0; i < _chromaWheelRenderers.Count; i++)
                    if (_chromaWheelRenderers[i] != null) _chromaWheelRenderers[i].SetPropertyBlock(_chromaWheelMpb);
            }

            if (CurrentTrail != TrailId.None && _trailPs != null && _trailPs.gameObject.activeSelf)
            {
                var emission = _trailPs.emission;
                if (IsLobbyShowcase)
                {
                    emission.rateOverTime = 38f;
                }
                else
                {
                    float speed = _rb != null ? _rb.velocity.magnitude : 12f;
                    emission.rateOverTime = Mathf.Lerp(8f, 44f, Mathf.Clamp01(speed / 28f));
                }

                if (CurrentTrail == TrailId.RainbowNitro)
                {
                    float h1 = Mathf.Repeat(_animClock * 0.65f, 1f);
                    float h2 = Mathf.Repeat(h1 + 0.16f, 1f);
                    var main = _trailPs.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        Color.HSVToRGB(h1, 0.92f, 1f),
                        Color.HSVToRGB(h2, 0.92f, 1f));
                }
            }
        }

        private void ApplyUnderglowColorNow(float t)
        {
            UnderglowDefinition def = PlayerProgressionStore.GetUnderglowDef(CurrentUnderglow);
            Color baseCol = def.IsRainbow
                ? Color.HSVToRGB(Mathf.Repeat(t * 0.35f, 1f), 0.90f, 1f)
                : def.GlowColor;

            float pulse = 0.78f + 0.22f * Mathf.Sin(t * 4.2f);
            Color outerCol = new Color(baseCol.r, baseCol.g, baseCol.b, 0.62f * pulse);
            Color innerCol = new Color(
                Mathf.Lerp(baseCol.r, 1f, 0.35f),
                Mathf.Lerp(baseCol.g, 1f, 0.35f),
                Mathf.Lerp(baseCol.b, 1f, 0.35f),
                0.85f * pulse);

            if (_glowOuterRenderer != null)
            {
                _outerMpb.SetColor(BaseColorId, outerCol);
                _outerMpb.SetColor(ColorId, outerCol);
                _glowOuterRenderer.SetPropertyBlock(_outerMpb);
            }
            if (_glowInnerRenderer != null)
            {
                _innerMpb.SetColor(BaseColorId, innerCol);
                _innerMpb.SetColor(ColorId, innerCol);
                _glowInnerRenderer.SetPropertyBlock(_innerMpb);
            }
            if (_glowRingRenderer != null)
            {
                if (_ringMpb == null) _ringMpb = new MaterialPropertyBlock();
                Color ringCol = new Color(
                    Mathf.Lerp(baseCol.r, 1f, 0.22f * pulse),
                    Mathf.Lerp(baseCol.g, 1f, 0.22f * pulse),
                    Mathf.Lerp(baseCol.b, 1f, 0.22f * pulse),
                    1f);
                _ringMpb.SetColor(BaseColorId, ringCol);
                _ringMpb.SetColor(ColorId, ringCol);
                _glowRingRenderer.SetPropertyBlock(_ringMpb);
            }
        }

        /// <summary>
        /// F-238: Zero-leak Rocket League-style KO Explosion VFX spawned in Arena on rival knockouts
        /// and live-previewed inside the 3D Garage Showroom!
        /// </summary>
        public static GameObject SpawnKoExplosion(Vector3 worldPos, KoExplosionId style, Transform parent = null, float scale = 1f)
        {
            var def = PlayerProgressionStore.GetKoExplosionDef(style);
            GameObject root = new GameObject($"MB_KoExplosion_{style}");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = worldPos + Vector3.up * (0.8f * scale);

            ParticleSystem ps = root.AddComponent<ParticleSystem>();
            ParticleSystemRenderer pr = root.GetComponent<ParticleSystemRenderer>();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            bool sparkMode = style == KoExplosionId.ConfettiParty
                || style == KoExplosionId.GoldenTrophy
                || style == KoExplosionId.LightningStrike
                || style == KoExplosionId.RainbowSupernova;
            pr.sharedMaterial = sparkMode
                ? CartoonParticleMaterials.GetSparkBurstMaterial("KoExplSpark", Color.white, additive: true)
                : CartoonParticleMaterials.GetSoftOrbMaterial("KoExplOrb", Color.white, additive: true);

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.useUnscaledTime = true;
            main.duration = 1.15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.2f * scale, 11.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f * scale, 1.35f * scale);
            main.gravityModifier = style == KoExplosionId.ConfettiParty ? 0.55f : 0.15f;
            main.maxParticles = 96;

            if (def.IsRainbow || style == KoExplosionId.ConfettiParty)
            {
                Gradient g = new Gradient();
                g.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.25f, 0.42f), 0.0f),
                        new GradientColorKey(new Color(1f, 0.85f, 0.16f), 0.33f),
                        new GradientColorKey(new Color(0.18f, 0.94f, 0.56f), 0.66f),
                        new GradientColorKey(new Color(0.20f, 0.84f, 1.00f), 1.0f)
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            }
            else
            {
                main.startColor = new ParticleSystem.MinMaxGradient(def.PrimaryColor, def.SecondaryColor);
            }

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = style == KoExplosionId.LightningStrike ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            shape.radius = 0.55f * scale;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(style == KoExplosionId.Standard ? 34 : 64)) });

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

            ps.Play();
            Object.Destroy(root, 1.85f);
            return root;
        }

        private static Mesh GetSharedHorizontalQuadMesh()
        {
            if (_sharedGlowQuadMesh != null) return _sharedGlowQuadMesh;

            _sharedGlowQuadMesh = new Mesh { name = "MB_ProgressionUnderglowQuad" };
            _sharedGlowQuadMesh.hideFlags = HideFlags.HideAndDontSave;
            _sharedGlowQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            _sharedGlowQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _sharedGlowQuadMesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            _sharedGlowQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _sharedGlowQuadMesh.RecalculateBounds();
            return _sharedGlowQuadMesh;
        }
    }
}
