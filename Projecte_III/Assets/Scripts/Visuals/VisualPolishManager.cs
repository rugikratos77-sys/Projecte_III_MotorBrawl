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

        // Shared material caches across scene + procedural tiles for fast GPU batching and zero leaks
        private static readonly Dictionary<Material, Material> WorldOutlinedCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> WorldTrackCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> WorldGrassCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> WorldFlatCelCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> OriginalByStylized = new Dictionary<Material, Material>();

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
            {
                ProceduralTileBeautifier.BeautifyMenuScene();
                AttachCursedTransformersToMenuCars();
            }
            ApplyAllVisualStates();
            StartCoroutine(BeautifySceneUiAfterInit());
        }

        private void AttachCursedTransformersToMenuCars()
        {
            MenuFunctions mf = FindObjectOfType<MenuFunctions>(true);
            GameObject menuCars = GameObject.Find("MenuCars");
            if (menuCars != null)
            {
                int idx = 0;
                for (int i = 0; i < menuCars.transform.childCount; i++)
                {
                    Transform ch = menuCars.transform.GetChild(i);
                    if (ch == null || !ch.gameObject.activeInHierarchy) continue;
                    if (ch.GetComponentInChildren<MeshRenderer>(false) == null) continue;
                    if (ch.name.IndexOf("Mote", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    CursedVehicleTransformer.AttachToMenuCar(ch.gameObject, idx++);
                }
            }
            else if (mf != null)
            {
                // Fallback: locate active Menu vehicles via tag/component
                AudioSource[] srcs = FindObjectsOfType<AudioSource>(false);
                int idx = 0;
                for (int i = 0; i < srcs.Length; i++)
                {
                    if (srcs[i] != null && srcs[i].transform.parent != null
                        && srcs[i].transform.parent.GetComponentInChildren<MeshRenderer>(false) != null
                        && srcs[i].transform.parent.name.IndexOf("Car", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        CursedVehicleTransformer.AttachToMenuCar(srcs[i].transform.parent.gameObject, idx++);
                    }
                }
            }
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
            if (RuntimeProfile != null) Destroy(RuntimeProfile);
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

            // F-095: Saturated late-90s PS1 bootleg sunset post-processing (punchy contrast, glow, subtle CRT chroma)
            Bloom bloom = RuntimeProfile.Add<Bloom>(true);
            bloom.threshold.Override(0.90f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1.0f, 0.84f, 0.94f, 1f));
            bloom.highQualityFiltering.Override(false);

            Tonemapping tonemap = RuntimeProfile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colorAdj = RuntimeProfile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.14f);
            colorAdj.contrast.Override(20f);
            colorAdj.saturation.Override(30f);
            colorAdj.colorFilter.Override(new Color(1.04f, 0.97f, 1.02f, 1f));

            WhiteBalance wb = RuntimeProfile.Add<WhiteBalance>(true);
            wb.temperature.Override(12f);
            wb.tint.Override(10f);

            ChromaticAberration chroma = RuntimeProfile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.045f);

            // Deep purple-black CRT corner vignette
            Vignette vignette = RuntimeProfile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.08f, 0.02f, 0.16f, 1f));
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.48f);

            GlobalVolume.profile = RuntimeProfile;
        }

        public void AttachStylizersToVehicles()
        {
            VehicleTriggerAndCollisionEvents[] vehicles = FindObjectsOfType<VehicleTriggerAndCollisionEvents>(true);
            PlayersManager pm = FindObjectOfType<PlayersManager>(true);
            for (int i = 0; i < vehicles.Length; i++)
            {
                var v = vehicles[i];
                if (v == null) continue;
                if (v.GetComponent<CarToonStylizer>() == null)
                    v.gameObject.AddComponent<CarToonStylizer>();

                // Resolve stable slot index 0..3 so P1=Duck, P2=Toilet, P3=MysteryVan, P4=ToyBuggy!
                int slotIdx = i;
                if (pm != null && pm.players != null)
                {
                    for (int s = 0; s < pm.players.Length; s++)
                    {
                        if (pm.GetPlayer(s) == v.transform)
                        {
                            slotIdx = s;
                            break;
                        }
                    }
                }
                else
                {
                    PlayerData pd = v.GetComponentInParent<PlayerData>();
                    if (pd != null) slotIdx = pd.id;
                }
                CursedVehicleTransformer.AttachToPlayerCar(v.gameObject, slotIdx);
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
                if (r == null) continue;
                // F-098 (feature/newStyle): Hide any Squirrel models/spawners across Menu and Road Mode!
                if (r.gameObject.name.IndexOf("Squirrel", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.gameObject.SetActive(false);
                    continue;
                }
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
                    // F-095: Surreal late-90s vaporwave sunset skybox + saturated magenta/orange lighting!
                    Material retroSky = CursedAssetFactory.GetRetroCursedSkyboxMaterial();
                    if (retroSky != null && !isLobby)
                    {
                        RenderSettings.skybox = retroSky;
                        if (Camera.main != null)
                            Camera.main.clearFlags = CameraClearFlags.Skybox;
                    }

                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = isLobby
                        ? new Color(0.80f, 0.66f, 0.96f, 1f)
                        : new Color(0.66f, 0.30f, 0.86f, 1f);
                    RenderSettings.ambientEquatorColor = isLobby
                        ? new Color(0.92f, 0.80f, 0.88f, 1f)
                        : new Color(0.92f, 0.46f, 0.64f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.32f, 0.16f, 0.48f, 1f);

                    if (!isLobby)
                    {
                        RenderSettings.fog = true;
                        RenderSettings.fogMode = FogMode.Linear;
                        RenderSettings.fogColor = new Color(0.62f, 0.24f, 0.56f, 1f);
                        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
                        RenderSettings.fogStartDistance = isRace ? 240f : 68f;
                        RenderSettings.fogEndDistance = isRace ? 680f : 210f;
                    }

                    if (_mainDirLight != null)
                    {
                        // Bright crisp front studio key in Lobby (so all 4 bays illuminate Duck/Toilet/Van/Buggy evenly!),
                        // surreal fiery sunset sun in Menu/Arenas!
                        _mainDirLight.transform.rotation = isLobby
                            ? Quaternion.Euler(28f, 174f, 0f)
                            : Quaternion.Euler(38f, -38f, 0f);
                        _mainDirLight.color = isLobby
                            ? new Color(1.0f, 0.96f, 0.92f, 1f)
                            : new Color(1.0f, 0.78f, 0.54f, 1f);
                        _mainDirLight.intensity = isLobby ? 1.55f : 1.42f;
                        _mainDirLight.shadowStrength = isLobby ? 0.25f : 0.74f;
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
                    stylized = GetOrCreateOutlinedWorldMaterial(src, heroPart ? 3.1f : 2.1f);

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
                if (cur != null && OriginalByStylized.TryGetValue(cur, out Material orig) && orig != null)
                {
                    mats[i] = orig;
                    changed = true;
                }
            }

            if (changed)
                r.sharedMaterials = mats;
        }

        private static Material GetOrCreateOutlinedWorldMaterial(Material source, float outlinePixels)
        {
            if (WorldOutlinedCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("MotorBrawl/URP/CarToonOutline");
            if (shader == null) return source;

            Material mat = new Material(shader);
            mat.name = source.name;
            CopyBaseTextureAndColor(source, mat);

            mat.SetColor("_SunTint", new Color(1.07f, 1.02f, 0.92f, 1f));
            mat.SetColor("_ShadeColor", new Color(0.56f, 0.65f, 0.88f, 1f));
            mat.SetColor("_HighlightColor", new Color(1.14f, 1.11f, 1.03f, 1f));
            mat.SetFloat("_ShadowThreshold", 0.50f);
            mat.SetFloat("_ShadowFeather", 0.022f);
            mat.SetFloat("_SaturationBoost", 1.24f);
            mat.SetColor("_RimColor", new Color(1f, 0.96f, 0.84f, 1f));
            mat.SetFloat("_RimIntensity", 0.42f);
            mat.SetFloat("_InnerInkStrength", 0.16f);
            mat.SetColor("_OutlineColor", new Color(0.07f, 0.06f, 0.12f, 1f));
            mat.SetFloat("_OutlineWidth", 0.022f);
            mat.SetFloat("_OutlinePixels", outlinePixels);

            WorldOutlinedCache[source] = mat;
            OriginalByStylized[mat] = source;
            return mat;
        }

        private static Material GetOrCreateStylizedTrackMaterial(Material source)
        {
            if (WorldTrackCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("MotorBrawl/URP/StylizedTrack") ?? Shader.Find("MotorBrawl/URP/WorldToonCel");
            if (shader == null) return source;

            Material mat = new Material(shader);
            mat.name = source.name;
            CopyBaseTextureAndColor(source, mat);

            // Neutralize LowPolyMegapolis_MAIN 1's accidental greenish tint on roads/sidewalks
            string lowerName = source.name.ToLowerInvariant();
            if (lowerName.Contains("megapolis") || lowerName.Contains("asphalt") || lowerName.Contains("road"))
            {
                Color c = mat.GetColor("_BaseColor");
                if (c.g > c.r + 0.08f && c.g > c.b + 0.08f)
                    mat.SetColor("_BaseColor", Color.white);
            }

            if (mat.HasProperty("_AsphaltTint")) mat.SetColor("_AsphaltTint", new Color(0.26f, 0.30f, 0.41f, 1f));
            if (mat.HasProperty("_LightSurfaceTint")) mat.SetColor("_LightSurfaceTint", new Color(1.16f, 1.11f, 1.00f, 1f));
            if (mat.HasProperty("_SunTint")) mat.SetColor("_SunTint", new Color(1.07f, 1.02f, 0.93f, 1f));
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.50f, 0.60f, 0.88f, 1f));
            if (mat.HasProperty("_GrainStrength")) mat.SetFloat("_GrainStrength", 0.048f);

            WorldTrackCache[source] = mat;
            OriginalByStylized[mat] = source;
            return mat;
        }

        private static Material GetOrCreateStylizedGrassMaterial(Material source)
        {
            if (WorldGrassCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("MotorBrawl/URP/StylizedGrass") ?? Shader.Find("MotorBrawl/URP/WorldToonCel");
            if (shader == null) return source;

            Material mat = new Material(shader);
            mat.name = source.name;
            CopyBaseTextureAndColor(source, mat);

            if (mat.HasProperty("_GrassSunColor")) mat.SetColor("_GrassSunColor", new Color(0.55f, 0.84f, 0.24f, 1f));
            if (mat.HasProperty("_GrassMidColor")) mat.SetColor("_GrassMidColor", new Color(0.31f, 0.73f, 0.26f, 1f));
            if (mat.HasProperty("_GrassDeepColor")) mat.SetColor("_GrassDeepColor", new Color(0.20f, 0.57f, 0.27f, 1f));
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.50f, 0.62f, 0.86f, 1f));

            WorldGrassCache[source] = mat;
            OriginalByStylized[mat] = source;
            return mat;
        }

        private static Material GetOrCreateWorldCelMaterial(Material source)
        {
            if (WorldFlatCelCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("MotorBrawl/URP/WorldToonCel");
            if (shader == null) return source;

            Material mat = new Material(shader);
            mat.name = source.name;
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

            WorldFlatCelCache[source] = mat;
            OriginalByStylized[mat] = source;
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
