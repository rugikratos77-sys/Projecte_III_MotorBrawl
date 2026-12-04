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
        private Light _mainDirLight;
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
            AttachStylizersToVehicles();
            StylizeHierarchy(null);
            ApplyAllVisualStates();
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

            foreach (Light l in FindObjectsOfType<Light>(true))
            {
                if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    _mainDirLight = l;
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
                }
            }

            GameObject volObj = new GameObject("MotorBrawlPostProcessVolume");
            volObj.transform.SetParent(transform, false);
            GlobalVolume = volObj.AddComponent<Volume>();
            GlobalVolume.isGlobal = true;
            GlobalVolume.priority = 10f;

            RuntimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

            // Subtle crisp bloom for bright highlights & item glow
            Bloom bloom = RuntimeProfile.Add<Bloom>(true);
            bloom.threshold.Override(1.08f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.55f);
            bloom.highQualityFiltering.Override(false);

            // Neutral tonemapping preserves bright punchy cartoon colors (ACES darkens yellows/greens)
            Tonemapping tonemap = RuntimeProfile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colorAdj = RuntimeProfile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.16f);
            colorAdj.contrast.Override(8f);
            colorAdj.saturation.Override(24f);

            // Very light vignette so corners stay bright and sunny like a cartoon illustration
            Vignette vignette = RuntimeProfile.Add<Vignette>(true);
            vignette.intensity.Override(0.05f);
            vignette.smoothness.Override(0.5f);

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
            }
        }

        public void StylizeHierarchy(Transform root)
        {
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

            // High-key bright cartoon ambient fill + crisp soft graphic shadows
            if (_savedOriginalLighting)
            {
                if (EnhancedVisualsEnabled)
                {
                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = new Color(0.78f, 0.88f, 1.0f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.78f, 0.82f, 0.88f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.60f, 0.65f, 0.70f, 1f);
                    if (_mainDirLight != null)
                    {
                        _mainDirLight.shadowStrength = Mathf.Min(_origShadowStrength, 0.40f);
                        _mainDirLight.intensity = Mathf.Max(_origLightIntensity, 1.15f);
                    }
                }
                else
                {
                    RenderSettings.ambientMode = _origAmbientMode;
                    RenderSettings.ambientSkyColor = _origAmbientSky;
                    RenderSettings.ambientEquatorColor = _origAmbientEquator;
                    RenderSettings.ambientGroundColor = _origAmbientGround;
                    RenderSettings.ambientLight = _origAmbientLight;
                    if (_mainDirLight != null)
                    {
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

                Material stylized = flatCelOnly
                    ? GetOrCreateWorldCelMaterial(src)
                    : GetOrCreateOutlinedWorldMaterial(src, heroPart ? 3.8f : 2.8f);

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

            mat.SetColor("_ShadeColor", new Color(0.68f, 0.72f, 0.86f, 1f));
            mat.SetColor("_HighlightColor", new Color(1.09f, 1.08f, 1.03f, 1f));
            mat.SetFloat("_ShadowThreshold", 0.49f);
            mat.SetFloat("_ShadowFeather", 0.014f);
            mat.SetFloat("_SaturationBoost", 1.26f);
            mat.SetColor("_RimColor", new Color(1f, 0.99f, 0.94f, 1f));
            mat.SetFloat("_RimIntensity", 0.32f);
            mat.SetFloat("_InnerInkStrength", 0.20f);
            mat.SetColor("_OutlineColor", new Color(0.03f, 0.03f, 0.05f, 1f));
            mat.SetFloat("_OutlineWidth", 0.026f);
            mat.SetFloat("_OutlinePixels", outlinePixels);

            WorldOutlinedCache[source] = mat;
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
            // so the road reads as crisp comic slate-gray with bright white lane markings!
            string lowerName = source.name.ToLowerInvariant();
            bool isRoadAtlas = lowerName.Contains("megapolis") || lowerName.Contains("asphalt") || lowerName.Contains("road");
            if (isRoadAtlas)
            {
                Color c = mat.GetColor("_BaseColor");
                if (c.g > c.r + 0.08f && c.g > c.b + 0.08f)
                {
                    mat.SetColor("_BaseColor", new Color(0.92f, 0.93f, 0.96f, 1f));
                }
                mat.SetFloat("_SaturationBoost", 1.08f);
                mat.SetFloat("_BrightnessLift", 1.15f);
            }
            else
            {
                mat.SetFloat("_SaturationBoost", 1.25f);
                mat.SetFloat("_BrightnessLift", 1.18f);
            }

            mat.SetColor("_ShadeColor", new Color(0.72f, 0.76f, 0.88f, 1f));
            mat.SetFloat("_ShadowThreshold", 0.46f);
            mat.SetFloat("_ShadowFeather", 0.02f);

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
