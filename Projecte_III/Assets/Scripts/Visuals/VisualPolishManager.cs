using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Full-scene hand-drawn Cartoon Cel + Bold Ink Outline art direction ("A DRAWING" style):
    /// - Upgrades cars, wheels, hats, buildings, trees, props, and obstacles to vibrant crisp cel shading
    ///   with screen-space pixel-consistent black ink outlines (MotorBrawl/URP/CarToonOutline).
    /// - Upgrades roads, sidewalks, grass, and ground planes to matching bright cel shading (MotorBrawl/URP/WorldToonCel).
    /// - Automatically stylizes every newly spawned procedural road tile on spawn via GenerateNewTile.OnTileSpawned.
    /// - Tunes URP post-processing (Neutral tonemapping, vibrant saturation, bright cartoon ambient & soft shadows).
    /// Press F8 in-game to toggle Cartoon Visuals on/off cleanly for A/B comparison.
    /// </summary>
    public class VisualPolishManager : MonoBehaviour
    {
        private const string PrefEnhancedVisuals = "MotorBrawl_EnhancedVisuals";

        public static VisualPolishManager Instance { get; private set; }

        private static bool _loadedPref;
        private static bool _enhancedVisualsEnabled = true;

        public static event System.Action<bool> OnEnhancedVisualsChanged;

        private struct CachedStylizedMaterial
        {
            public Material Source;
            public Material Stylized;
        }

        // Shared material caches across scene + procedural tiles for fast GPU batching and zero leaks
        private static readonly Dictionary<int, CachedStylizedMaterial> WorldOutlinedCache = new Dictionary<int, CachedStylizedMaterial>();
        private static readonly Dictionary<int, CachedStylizedMaterial> WorldTrackCache = new Dictionary<int, CachedStylizedMaterial>();
        private static readonly Dictionary<int, CachedStylizedMaterial> WorldGrassCache = new Dictionary<int, CachedStylizedMaterial>();
        private static readonly Dictionary<int, CachedStylizedMaterial> WorldFlatCelCache = new Dictionary<int, CachedStylizedMaterial>();
        private static readonly Dictionary<int, Material> OriginalByStylized = new Dictionary<int, Material>();
        private static readonly List<int> PruneKeysBuffer = new List<int>(32);

        private static Shader _cachedCarToonShader;
        private static Shader _cachedTrackShader;
        private static Shader _cachedGrassShader;
        private static Shader _cachedWorldCelShader;

        private static void PruneDeadMaterialCache(Dictionary<int, CachedStylizedMaterial> cache)
        {
            if (cache.Count == 0) return;
            PruneKeysBuffer.Clear();
            foreach (var kvp in cache)
            {
                if (kvp.Value.Source == null || kvp.Value.Stylized == null)
                    PruneKeysBuffer.Add(kvp.Key);
            }
            for (int i = 0; i < PruneKeysBuffer.Count; i++)
            {
                int key = PruneKeysBuffer[i];
                CachedStylizedMaterial entry = cache[key];
                if (entry.Stylized != null)
                {
                    OriginalByStylized.Remove(entry.Stylized.GetInstanceID());
                    Destroy(entry.Stylized);
                }
                cache.Remove(key);
            }
        }

        private static void PruneAllMaterialCaches()
        {
            PruneDeadMaterialCache(WorldOutlinedCache);
            PruneDeadMaterialCache(WorldTrackCache);
            PruneDeadMaterialCache(WorldGrassCache);
            PruneDeadMaterialCache(WorldFlatCelCache);

            if (OriginalByStylized.Count > 0)
            {
                PruneKeysBuffer.Clear();
                foreach (var kvp in OriginalByStylized)
                {
                    if (kvp.Value == null)
                        PruneKeysBuffer.Add(kvp.Key);
                }
                for (int i = 0; i < PruneKeysBuffer.Count; i++)
                    OriginalByStylized.Remove(PruneKeysBuffer[i]);
            }
        }

        public static bool EnhancedVisualsEnabled
        {
            get
            {
                if (!_loadedPref)
                {
                    _loadedPref = true;
                    _enhancedVisualsEnabled = PlayerPrefs.GetInt(PrefEnhancedVisuals, 1) != 0;
                }
                return _enhancedVisualsEnabled;
            }
            set
            {
                _loadedPref = true;
                _enhancedVisualsEnabled = value;
                PlayerPrefs.SetInt(PrefEnhancedVisuals, value ? 1 : 0);
                PlayerPrefs.Save();
                if (Instance != null)
                    Instance.ApplyAllVisualStates();
                OnEnhancedVisualsChanged?.Invoke(value);
            }
        }

        public Volume GlobalVolume { get; private set; }
        public VolumeProfile RuntimeProfile { get; private set; }

        private readonly List<Renderer> _trackedWorldRenderers = new List<Renderer>();
        private readonly HashSet<int> _trackedRendererIds = new HashSet<int>();

        // Saved scene lighting so F8 toggle restores cleanly
        private bool _savedOriginalLighting;
        private AmbientMode _origAmbientMode;
        private Color _origAmbientSky, _origAmbientEquator, _origAmbientGround, _origAmbientLight;
        private Material _origSkybox;
        private CameraClearFlags _origCamClearFlags;
        private bool _origFog;
        private FogMode _origFogMode;
        private Color _origFogColor;
        private float _origFogStart, _origFogEnd;
        private Light _mainDirLight;
        private Quaternion _origLightRot;
        private Color _origLightColor;
        private float _origShadowStrength = 1f;
        private float _origLightIntensity = 1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            PruneAllMaterialCaches();
            ProceduralTileBeautifier.ResetSceneTracking();
        }

        private void OnEnable()
        {
            GenerateNewTile.OnTileSpawned += HandleProceduralTileSpawned;
        }

        private void OnDisable()
        {
            GenerateNewTile.OnTileSpawned -= HandleProceduralTileSpawned;
        }

        private void Start()
        {
            CaptureOriginalLighting();
            SetupUrpPostProcessing();
            RetroCrtOverlay.EnsureAttached(transform);
            AttachStylizersToVehicles();
            StylizeHierarchy(null);
            ProceduralTileBeautifier.BeautifyAllExistingTiles();
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Menu")
                ProceduralTileBeautifier.BeautifyMenuScene();
            ApplyAllVisualStates();
            StartCoroutine(BeautifySceneUiAfterInit());
        }

        private System.Collections.IEnumerator BeautifySceneUiAfterInit()
        {
            // Wait 1 frame so ChangeColor.Start() and PlayersHUD.Start() finish initializing team colors & child caches
            yield return null;
            SceneUIBeautifier.BeautifyActiveScene();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (RuntimeProfile != null)
            {
                if (RuntimeProfile.components != null)
                {
                    for (int i = RuntimeProfile.components.Count - 1; i >= 0; i--)
                    {
                        VolumeComponent vc = RuntimeProfile.components[i];
                        if (vc != null) Destroy(vc);
                    }
                    RuntimeProfile.components.Clear();
                }
                Destroy(RuntimeProfile);
                RuntimeProfile = null;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                EnhancedVisualsEnabled = !EnhancedVisualsEnabled;
                Debug.Log($"[VisualPolish] Cartoon Visuals {(EnhancedVisualsEnabled ? "ENABLED" : "DISABLED")}");
            }
        }

        private void HandleProceduralTileSpawned(GameObject tileRoot)
        {
            if (tileRoot == null) return;
            StylizeHierarchy(tileRoot.transform);
            ProceduralTileBeautifier.BeautifyTile(tileRoot, isInitialStartTile: false);
        }

        private void CaptureOriginalLighting()
        {
            if (_savedOriginalLighting) return;
            _savedOriginalLighting = true;
            _origAmbientMode = RenderSettings.ambientMode;
            _origAmbientSky = RenderSettings.ambientSkyColor;
            _origAmbientEquator = RenderSettings.ambientEquatorColor;
            _origAmbientGround = RenderSettings.ambientGroundColor;
            _origAmbientLight = RenderSettings.ambientLight;
            _origSkybox = RenderSettings.skybox;
            if (Camera.main != null) _origCamClearFlags = Camera.main.clearFlags;
            _origFog = RenderSettings.fog;
            _origFogMode = RenderSettings.fogMode;
            _origFogColor = RenderSettings.fogColor;
            _origFogStart = RenderSettings.fogStartDistance;
            _origFogEnd = RenderSettings.fogEndDistance;

            foreach (Light l in FindObjectsOfType<Light>(true))
            {
                if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    _mainDirLight = l;
                    _origLightRot = l.transform.rotation;
                    _origLightColor = l.color;
                    _origShadowStrength = l.shadowStrength;
                    _origLightIntensity = l.intensity;
                    break;
                }
            }
        }

        private void SetupUrpPostProcessing()
        {
            Camera[] cameras = FindObjectsOfType<Camera>(true);
            foreach (Camera cam in cameras)
            {
                if (cam == null) continue;
                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            GameObject volObj = new GameObject("MotorBrawlPostProcessVolume");
            volObj.transform.SetParent(transform, false);
            GlobalVolume = volObj.AddComponent<Volume>();
            GlobalVolume.isGlobal = true;
            GlobalVolume.priority = 10f;

            RuntimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

            // F-108: Cohesive golden-hour sunset bloom & crisp CRT color grading harmonized with RetroCursedSky
            Bloom bloom = RuntimeProfile.Add<Bloom>(true);
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.38f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1.0f, 0.86f, 0.78f, 1f));
            bloom.highQualityFiltering.Override(false);

            // Neutral tonemapping preserves punchy sunset hues cleanly
            Tonemapping tonemap = RuntimeProfile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colorAdj = RuntimeProfile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.14f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(24f);
            colorAdj.colorFilter.Override(new Color(1.03f, 0.99f, 0.96f, 1f));

            // Warm golden-sunset balance + subtle retro CRT chromatic aberration
            WhiteBalance wb = RuntimeProfile.Add<WhiteBalance>(true);
            wb.temperature.Override(11f);
            wb.tint.Override(6f);

            ChromaticAberration chroma = RuntimeProfile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.036f);

            // Deep twilight-indigo framing vignette
            Vignette vignette = RuntimeProfile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.10f, 0.04f, 0.18f, 1f));
            vignette.intensity.Override(0.13f);
            vignette.smoothness.Override(0.55f);

            GlobalVolume.profile = RuntimeProfile;
        }

        public void AttachStylizersToVehicles()
        {
            VehicleTriggerAndCollisionEvents[] vehicles = FindObjectsOfType<VehicleTriggerAndCollisionEvents>(true);
            foreach (var v in vehicles)
            {
                if (v == null) continue;
                if (v.GetComponent<CarToonStylizer>() == null)
                    v.gameObject.AddComponent<CarToonStylizer>();
                PsxUglyAssetStyler.AttachPsxCarDetailing(v.gameObject);
            }

            // F-104: Also dress the 2 Main Menu showcase cars (MenuCars/car1 & car2) with crooked PSX bumpers & grilles
            GameObject menuCars = GameObject.Find("MenuCars");
            if (menuCars != null)
            {
                for (int i = 0; i < menuCars.transform.childCount; i++)
                {
                    Transform mc = menuCars.transform.GetChild(i);
                    if (mc != null)
                        PsxUglyAssetStyler.AttachPsxMenuCarDetailing(mc.gameObject);
                }
            }
        }

        public void StylizeHierarchy(Transform root)
        {
            // Prune destroyed procedural tile renderers so tracking lists stay strictly bounded over long sessions
            if (root != null && _trackedWorldRenderers.Count > 128)
            {
                for (int i = _trackedWorldRenderers.Count - 1; i >= 0; i--)
                {
                    if (_trackedWorldRenderers[i] == null)
                        _trackedWorldRenderers.RemoveAt(i);
                }
                if (_trackedRendererIds.Count > 512)
                {
                    _trackedRendererIds.Clear();
                    for (int i = 0; i < _trackedWorldRenderers.Count; i++)
                        _trackedRendererIds.Add(_trackedWorldRenderers[i].GetInstanceID());
                }
            }

            Renderer[] renderers = root != null
                ? root.GetComponentsInChildren<Renderer>(true)
                : FindObjectsOfType<Renderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!ShouldStylizeRenderer(r)) continue;

                int id = r.GetInstanceID();
                if (_trackedRendererIds.Add(id))
                    _trackedWorldRenderers.Add(r);

                if (EnhancedVisualsEnabled)
                    ApplyCartoonMaterialsToRenderer(r);
            }
        }

        private void ApplyAllVisualStates()
        {
            if (GlobalVolume != null)
                GlobalVolume.enabled = EnhancedVisualsEnabled;

            ProceduralTileBeautifier.SetAllBeautifiersVisible(EnhancedVisualsEnabled);

            // Golden-hour cartoon sun key + rich cool sky-blue ambient + gentle sunny aerial perspective
            if (_savedOriginalLighting)
            {
                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                bool isLobby = sceneName.Contains("Building Scene");

                if (EnhancedVisualsEnabled)
                {
                    // F-108: Ported 1998 dithered golden-magenta-indigo sunset skybox + cohesive golden-hour world atmosphere!
                    Material retroSky = PsxUglyAssetStyler.GetRetroCursedSkyboxMaterial();
                    if (retroSky != null && !isLobby)
                    {
                        RenderSettings.skybox = retroSky;
                        if (Camera.main != null)
                            Camera.main.clearFlags = CameraClearFlags.Skybox;
                    }

                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = isLobby
                        ? new Color(0.80f, 0.72f, 0.94f, 1f)
                        : new Color(0.68f, 0.42f, 0.84f, 1f);
                    RenderSettings.ambientEquatorColor = isLobby
                        ? new Color(0.94f, 0.84f, 0.86f, 1f)
                        : new Color(0.94f, 0.58f, 0.62f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.34f, 0.22f, 0.46f, 1f);

                    if (!isLobby)
                    {
                        RenderSettings.fog = true;
                        RenderSettings.fogMode = FogMode.Linear;
                        RenderSettings.fogColor = new Color(0.76f, 0.36f, 0.54f, 1f);
                        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
                        RenderSettings.fogStartDistance = isRace ? 245f : 68f;
                        RenderSettings.fogEndDistance = isRace ? 680f : 210f;
                    }

                    if (_mainDirLight != null)
                    {
                        // Bright crisp studio front key in Lobby; warm golden-hour sunset sun in Menu & Arenas!
                        _mainDirLight.transform.rotation = isLobby
                            ? Quaternion.Euler(28f, 170f, 0f)
                            : Quaternion.Euler(34f, -38f, 0f);
                        _mainDirLight.color = isLobby
                            ? new Color(1.0f, 0.96f, 0.90f, 1f)
                            : new Color(1.0f, 0.84f, 0.62f, 1f);
                        _mainDirLight.intensity = isLobby ? 1.48f : 1.44f;
                        _mainDirLight.shadowStrength = isLobby ? 0.28f : 0.72f;
                        _mainDirLight.shadowBias = 0.04f;
                        _mainDirLight.shadowNormalBias = 0.35f;
                    }
                }
                else
                {
                    RenderSettings.skybox = _origSkybox;
                    if (Camera.main != null && !isLobby)
                        Camera.main.clearFlags = _origCamClearFlags;
                    RenderSettings.ambientMode = _origAmbientMode;
                    RenderSettings.ambientSkyColor = _origAmbientSky;
                    RenderSettings.ambientEquatorColor = _origAmbientEquator;
                    RenderSettings.ambientGroundColor = _origAmbientGround;
                    RenderSettings.ambientLight = _origAmbientLight;
                    RenderSettings.fog = _origFog;
                    RenderSettings.fogMode = _origFogMode;
                    RenderSettings.fogColor = _origFogColor;
                    RenderSettings.fogStartDistance = _origFogStart;
                    RenderSettings.fogEndDistance = _origFogEnd;
                    if (_mainDirLight != null)
                    {
                        _mainDirLight.transform.rotation = _origLightRot;
                        _mainDirLight.color = _origLightColor;
                        _mainDirLight.shadowStrength = _origShadowStrength;
                        _mainDirLight.intensity = _origLightIntensity;
                    }
                }
            }

            for (int i = _trackedWorldRenderers.Count - 1; i >= 0; i--)
            {
                Renderer r = _trackedWorldRenderers[i];
                if (r == null)
                {
                    _trackedWorldRenderers.RemoveAt(i);
                    continue;
                }

                if (EnhancedVisualsEnabled)
                    ApplyCartoonMaterialsToRenderer(r);
                else
                    RestoreOriginalMaterialsOnRenderer(r);
            }
        }

        private static bool ShouldStylizeRenderer(Renderer r)
        {
            if (r == null) return false;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) return false;
            if (r.GetComponent<TMPro.TMP_Text>() != null) return false;
            if (r.GetComponentInParent<Canvas>() != null) return false;
            if (r.GetComponent<BoxModifierScript>() != null) return false;

            // Skip car main body managed directly by CarToonStylizer/VehicleTriggerAndCollisionEvents
            // (so ghost-blinking immunity material swaps never conflict)
            var vehicleEvents = r.GetComponentInParent<VehicleTriggerAndCollisionEvents>();
            if (vehicleEvents != null && r.transform.parent != null && r.transform.parent.name == "vehicleChasis" && r.transform.GetSiblingIndex() == 0)
                return false;

            string n = r.gameObject.name.ToLowerInvariant();
            if (n.Contains("invisible") || n.Contains("collider") || n.Contains("trigger") ||
                n.Contains("decal") || n.Contains("shadow") || n.Contains("glass") || n.Contains("water") ||
                n.Contains("bg car") || n.Contains("background"))
                return false;

            return true;
        }

        private static bool IsGrassOrMeadow(Renderer r, Material mat)
        {
            string n = r.gameObject.name.ToLowerInvariant();
            string mn = mat != null ? mat.name.ToLowerInvariant() : string.Empty;
            if (n.Contains("grass") || n.Contains("lawn") || n.Contains("meadow") ||
                n.Contains("tile_10") ||
                mn.Contains("groundcolor") || mn.Contains("grass"))
                return true;
            // Detect green-tinted per-tile ground planes (e.g. LowPolyMegapolis_MAIN 1 on Tile_10)
            if (mat != null && (n.Contains("plane") || n.Contains("ground") || n.Contains("terrain") || n.Contains("floor") || n.Contains("tile_")))
            {
                Color c = Color.white;
                if (mat.HasProperty("_BaseColor")) c = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color")) c = mat.GetColor("_Color");
                if (c.g > c.r + 0.08f && c.g > c.b + 0.08f)
                    return true;
            }
            return false;
        }

        private static bool IsFlatGroundOrRoad(Renderer r)
        {
            if (r.CompareTag("Road") || r.CompareTag("ground") || r.CompareTag("Sand"))
                return true;

            string n = r.gameObject.name.ToLowerInvariant();
            if (n.Contains("road") || n.Contains("asphalt") || n.Contains("ground") || n.Contains("terrain") ||
                n.Contains("floor") || n.Contains("plane") || n.Contains("grass") || n.Contains("sidewalk") ||
                n.Contains("pavement") || n.Contains("stripe") || n.Contains("line") || n.Contains("curb") ||
                n.Contains("sand") || n.Contains("street"))
                return true;

            if (r.transform.parent != null)
            {
                string pn = r.transform.parent.name.ToLowerInvariant();
                if (pn == "roads" || pn.Contains("roadmesh") || pn.Contains("ground"))
                    return true;
            }

            return false;
        }

        private static bool IsHeroVehiclePart(Renderer r)
        {
            if (r.GetComponentInParent<PlayerData>() != null) return true;
            if (r.GetComponentInParent<PlayerVehicleScript>() != null) return true;
            string n = r.gameObject.name.ToLowerInvariant();
            return n.Contains("wheel") || n.Contains("car") || n.Contains("quad") || n.Contains("hat_");
        }

        private static void ApplyCartoonMaterialsToRenderer(Renderer r)
        {
            Material[] mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) return;

            bool flatCelOnly = IsFlatGroundOrRoad(r);
            bool heroPart = !flatCelOnly && IsHeroVehiclePart(r);
            bool changed = false;

            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null || src.shader == null) continue;

                string sName = src.shader.name;
                // Preserve custom MotorBrawl VFX/toon shaders, transparent/UI/sprite/particle shaders
                if (sName.StartsWith("MotorBrawl/")) continue;
                if (sName.Contains("Particle") || sName.Contains("Sprite") || sName.Contains("UI/") ||
                    sName.Contains("TextMeshPro") || sName.Contains("Skybox") || sName.Contains("Decal"))
                    continue;
                if (src.renderQueue >= 2900) continue; // Keep transparent glass/effects transparent
                if (src.HasProperty("_Surface") && src.GetFloat("_Surface") > 0.5f) continue;

                Material stylized;
                if (IsGrassOrMeadow(r, src))
                    stylized = GetOrCreateStylizedGrassMaterial(src);
                else if (flatCelOnly)
                    stylized = GetOrCreateStylizedTrackMaterial(src);
                else
                {
                    bool isWheel = r.gameObject.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    stylized = GetOrCreateOutlinedWorldMaterial(src, heroPart ? 3.1f : 2.1f, isWheel);
                }

                if (stylized != null && stylized != src)
                {
                    mats[i] = stylized;
                    changed = true;
                }
            }

            if (changed)
                r.sharedMaterials = mats;
        }

        private static void RestoreOriginalMaterialsOnRenderer(Renderer r)
        {
            Material[] mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) return;

            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material cur = mats[i];
                if (cur != null && OriginalByStylized.TryGetValue(cur.GetInstanceID(), out Material orig) && orig != null)
                {
                    mats[i] = orig;
                    changed = true;
                }
            }

            if (changed)
                r.sharedMaterials = mats;
        }

        private static Material GetOrCreateOutlinedWorldMaterial(Material source, float outlinePixels, bool isWheel = false)
        {
            if (source == null) return null;
            int srcId = source.GetInstanceID();
            if (WorldOutlinedCache.TryGetValue(srcId, out CachedStylizedMaterial cached) && cached.Source == source && cached.Stylized != null)
                return cached.Stylized;

            if (_cachedCarToonShader == null)
                _cachedCarToonShader = Shader.Find("MotorBrawl/URP/CarToonOutline");
            if (_cachedCarToonShader == null) return source;

            Material mat = new Material(_cachedCarToonShader);
            mat.name = source.name;
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CopyBaseTextureAndColor(source, mat);

            mat.SetColor("_SunTint", new Color(1.12f, 0.96f, 0.78f, 1f));
            mat.SetColor("_ShadeColor", new Color(0.44f, 0.36f, 0.66f, 1f));
            mat.SetColor("_HighlightColor", new Color(1.16f, 1.02f, 0.84f, 1f));
            mat.SetFloat("_ShadowThreshold", 0.50f);
            mat.SetFloat("_ShadowFeather", 0.045f);
            mat.SetFloat("_SaturationBoost", 1.16f);
            mat.SetColor("_RimColor", new Color(1.00f, 0.76f, 0.44f, 1f));
            mat.SetFloat("_RimIntensity", 0.32f);
            mat.SetFloat("_InnerInkStrength", 0.16f);
            mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.09f, 1f));
            mat.SetFloat("_OutlineWidth", 0.018f);
            mat.SetFloat("_OutlinePixels", Mathf.Min(outlinePixels, 2.2f));
            // F-104: Lumpy quantized ugly PSX low-poly deformation + crusty grimy texture overlay on world assets & octagonal wheels!
            if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") == null)
            {
                mat.SetTexture("_BaseMap", isWheel
                    ? PsxUglyAssetStyler.GetCrustyPsxWheelTexture()
                    : PsxUglyAssetStyler.GetCrustyPsxPropTexture());
                mat.SetTextureScale("_BaseMap", isWheel ? Vector2.one : new Vector2(2f, 2f));
            }
            float crush = isWheel ? 0.165f : (outlinePixels > 2.5f ? 0.13f : 0.145f);
            if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", crush);
            if (mat.HasProperty("_PsxGrimeStrength")) mat.SetFloat("_PsxGrimeStrength", 0.30f);

            WorldOutlinedCache[srcId] = new CachedStylizedMaterial { Source = source, Stylized = mat };
            OriginalByStylized[mat.GetInstanceID()] = source;
            return mat;
        }

        private static Material GetOrCreateStylizedTrackMaterial(Material source)
        {
            if (source == null) return null;
            int srcId = source.GetInstanceID();
            if (WorldTrackCache.TryGetValue(srcId, out CachedStylizedMaterial cached) && cached.Source == source && cached.Stylized != null)
                return cached.Stylized;

            if (_cachedTrackShader == null)
            {
                _cachedTrackShader = Shader.Find("MotorBrawl/URP/StylizedTrack");
                if (_cachedTrackShader == null) _cachedTrackShader = Shader.Find("MotorBrawl/URP/WorldToonCel");
            }
            if (_cachedTrackShader == null) return source;

            Material mat = new Material(_cachedTrackShader);
            mat.name = source.name;
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CopyBaseTextureAndColor(source, mat);

            // Neutralize LowPolyMegapolis_MAIN 1's accidental greenish tint on roads/sidewalks
            string lowerName = source.name.ToLowerInvariant();
            if (lowerName.Contains("megapolis") || lowerName.Contains("asphalt") || lowerName.Contains("road"))
            {
                Color c = mat.GetColor("_BaseColor");
                if (c.g > c.r + 0.08f && c.g > c.b + 0.08f)
                    mat.SetColor("_BaseColor", Color.white);
            }

            if (mat.HasProperty("_AsphaltTint")) mat.SetColor("_AsphaltTint", new Color(0.24f, 0.24f, 0.38f, 1f));
            if (mat.HasProperty("_LightSurfaceTint")) mat.SetColor("_LightSurfaceTint", new Color(1.16f, 1.04f, 0.92f, 1f));
            if (mat.HasProperty("_SunTint")) mat.SetColor("_SunTint", new Color(1.12f, 0.96f, 0.80f, 1f));
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.42f, 0.36f, 0.68f, 1f));
            if (mat.HasProperty("_GrainStrength")) mat.SetFloat("_GrainStrength", 0.052f);

            WorldTrackCache[srcId] = new CachedStylizedMaterial { Source = source, Stylized = mat };
            OriginalByStylized[mat.GetInstanceID()] = source;
            return mat;
        }

        private static Material GetOrCreateStylizedGrassMaterial(Material source)
        {
            if (source == null) return null;
            int srcId = source.GetInstanceID();
            if (WorldGrassCache.TryGetValue(srcId, out CachedStylizedMaterial cached) && cached.Source == source && cached.Stylized != null)
                return cached.Stylized;

            if (_cachedGrassShader == null)
            {
                _cachedGrassShader = Shader.Find("MotorBrawl/URP/StylizedGrass");
                if (_cachedGrassShader == null) _cachedGrassShader = Shader.Find("MotorBrawl/URP/WorldToonCel");
            }
            if (_cachedGrassShader == null) return source;

            Material mat = new Material(_cachedGrassShader);
            mat.name = source.name;
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CopyBaseTextureAndColor(source, mat);

            if (mat.HasProperty("_GrassSunColor")) mat.SetColor("_GrassSunColor", new Color(0.62f, 0.80f, 0.22f, 1f));
            if (mat.HasProperty("_GrassMidColor")) mat.SetColor("_GrassMidColor", new Color(0.28f, 0.66f, 0.28f, 1f));
            if (mat.HasProperty("_GrassDeepColor")) mat.SetColor("_GrassDeepColor", new Color(0.18f, 0.44f, 0.30f, 1f));
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.44f, 0.36f, 0.68f, 1f));

            WorldGrassCache[srcId] = new CachedStylizedMaterial { Source = source, Stylized = mat };
            OriginalByStylized[mat.GetInstanceID()] = source;
            return mat;
        }

        private static Material GetOrCreateWorldCelMaterial(Material source)
        {
            if (source == null) return null;
            int srcId = source.GetInstanceID();
            if (WorldFlatCelCache.TryGetValue(srcId, out CachedStylizedMaterial cached) && cached.Source == source && cached.Stylized != null)
                return cached.Stylized;

            if (_cachedWorldCelShader == null)
                _cachedWorldCelShader = Shader.Find("MotorBrawl/URP/WorldToonCel");
            if (_cachedWorldCelShader == null) return source;

            Material mat = new Material(_cachedWorldCelShader);
            mat.name = source.name;
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CopyBaseTextureAndColor(source, mat);

            // Neutralize LowPolyMegapolis_MAIN 1's accidental greenish tint on asphalt roads/sidewalks
            // so asphalt reads as crisp cool-slate with bright white lane stripes and lovely blue cast shadows!
            string lowerName = source.name.ToLowerInvariant();
            bool isRoadAtlas = lowerName.Contains("megapolis") || lowerName.Contains("asphalt") || lowerName.Contains("road");
            if (isRoadAtlas)
            {
                Color c = mat.GetColor("_BaseColor");
                if (c.g > c.r + 0.08f && c.g > c.b + 0.08f)
                {
                    mat.SetColor("_BaseColor", new Color(0.84f, 0.87f, 0.94f, 1f));
                }
                mat.SetFloat("_SaturationBoost", 1.06f);
                mat.SetFloat("_BrightnessLift", 1.08f);
            }
            else
            {
                mat.SetFloat("_SaturationBoost", 1.24f);
                mat.SetFloat("_BrightnessLift", 1.14f);
            }

            mat.SetColor("_SunTint", new Color(1.06f, 1.02f, 0.93f, 1f));
            mat.SetColor("_ShadeColor", new Color(0.56f, 0.65f, 0.88f, 1f));
            mat.SetFloat("_ShadowThreshold", 0.50f);
            mat.SetFloat("_ShadowFeather", 0.08f);

            WorldFlatCelCache[srcId] = new CachedStylizedMaterial { Source = source, Stylized = mat };
            OriginalByStylized[mat.GetInstanceID()] = source;
            return mat;
        }

        private static void CopyBaseTextureAndColor(Material source, Material dest)
        {
            if (source.HasProperty("_BaseMap"))
            {
                Texture tex = source.GetTexture("_BaseMap");
                if (tex != null)
                {
                    dest.SetTexture("_BaseMap", tex);
                    dest.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                    dest.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                }
            }
            else if (source.HasProperty("_MainTex"))
            {
                Texture tex = source.GetTexture("_MainTex");
                if (tex != null)
                {
                    dest.SetTexture("_BaseMap", tex);
                    dest.SetTextureScale("_BaseMap", source.GetTextureScale("_MainTex"));
                    dest.SetTextureOffset("_BaseMap", source.GetTextureOffset("_MainTex"));
                }
            }

            Color col = Color.white;
            if (source.HasProperty("_BaseColor")) col = source.GetColor("_BaseColor");
            else if (source.HasProperty("_Color")) col = source.GetColor("_Color");
            dest.SetColor("_BaseColor", col);
        }
    }
}
