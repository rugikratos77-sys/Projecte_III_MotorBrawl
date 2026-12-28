using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-103: Applies MotorBrawl's crisp retro pixelated shader style cleanly to the original game:
    /// 1. Runtime URP ScriptableRenderPass (RenderPipelineManager.beginCameraRendering) blitting the
    ///    3D camera frame through MotorBrawl/Post/RetroPixelatePass (~512x288 nearest-neighbor blocks
    ///    + branchless 4x4 Bayer 15-bit color dithering) while keeping all UI crisp at native resolution.
    /// 2. Lightweight subtle CRT scanline & pixel-grid overlay (sortingOrder = 999, raycastTarget = false).
    /// Zero scene YAML edits, zero leaked GPU materials, and 100% toggleable via F8 (EnhancedVisualsEnabled).
    /// </summary>
    public sealed class RetroCrtOverlay : MonoBehaviour
    {
        private static Material _sharedCrtMaterial;
        private static Material _sharedPixelateMaterial;
        private static Sprite _sharedWhiteSprite;
        private static RetroPixelateRenderPass _sharedPixelPass;

        private static readonly int PixelHeightId = Shader.PropertyToID("_PixelHeight");
        private static readonly int ColorStepsId = Shader.PropertyToID("_ColorSteps");
        private static readonly int DitherStrengthId = Shader.PropertyToID("_DitherStrength");
        private static readonly int DisablePsxJitterId = Shader.PropertyToID("_MB_DisablePsxJitter");

        public const float RoadModePixelHeight = 360f;
        public const float WideArenaPixelHeight = 540f;
        public const float RaceModePixelHeight = 360f;

        private Canvas _canvas;
        private Image _overlayImage;

        public bool IsCrtVisible => _canvas != null && _canvas.enabled && _overlayImage != null && _overlayImage.enabled;
        public bool IsPixelateActive => VisualPolishManager.EnhancedVisualsEnabled && GetSharedPixelateMaterial() != null;
        public static float ActivePixelHeight { get; private set; } = RoadModePixelHeight;

        private static int _cachedSceneHandle = -1;
        private static bool _cachedIsArenaScene;
        private static Material _lastProfileMat;
        private static bool _hasLastProfileReduced;
        private static bool _lastProfileReduced;
        private static bool _lastProfileIsRace;

        /// <summary>
        /// F-109: Keep full chunky 240p PSX pixelation in Road Mode, Main Menu, and Garage Lobby,
        /// while dialing back pixelation to crisp readable 460p in zoomed-out wide modes
        /// (Derby Arena, Toilet Arena, Coastal Race, Construction Race) so small cars & hazards stay clear.
        /// </summary>
        public static bool ShouldUseReducedPixelation()
        {
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.handle != _cachedSceneHandle)
            {
                _cachedSceneHandle = active.handle;
                _cachedIsArenaScene = active.name == "ProceduralMapSceneTest";
            }
            if (!_cachedIsArenaScene) return false;
            if (MotorBrawl.Core.GameModeConfig.IsRaceMode || MotorBrawl.Core.GameModeConfig.IsScrapMode) return true;
            return MotorBrawl.Core.GameModeConfig.CurrentMapType != MotorBrawl.Core.ArenaMapType.Road;
        }

        private static void ApplyModePixelationProfile(Material pixMat)
        {
            if (pixMat == null) return;
            bool reduced = ShouldUseReducedPixelation();
            bool isRace = _cachedIsArenaScene && MotorBrawl.Core.GameModeConfig.IsRaceMode;
            // F-160: Disable coarse 164x123 PS1 clip-space vertex snap & sub-pixel hash noise in Race Mode
            // so wide zoomed-out circuits stay rock-solid with zero trembling or moire shimmer.
            Shader.SetGlobalFloat(DisablePsxJitterId, isRace ? 1f : 0f);
            if (_hasLastProfileReduced && _lastProfileMat == pixMat && _lastProfileReduced == reduced && _lastProfileIsRace == isRace)
                return;
            _hasLastProfileReduced = true;
            _lastProfileMat = pixMat;
            _lastProfileReduced = reduced;
            _lastProfileIsRace = isRace;

            // F-163: Race Mode has PSX vertex jitter & shader hash noise disabled (_MB_DisablePsxJitter=1f)
            // for zero tremor, so use exact integer-scaled 360p pixelation (3x3 crisp blocks at 1080p, 28 steps,
            // 0.34 Bayer dither) so its pixelation reads clearly and noticeably like Derby Arena!
            float height = isRace ? RaceModePixelHeight : (reduced ? WideArenaPixelHeight : RoadModePixelHeight);
            float steps = isRace ? 28f : (reduced ? 36f : 28f);
            float dither = isRace ? 0.34f : (reduced ? 0.24f : 0.42f);
            ActivePixelHeight = height;
            pixMat.SetFloat(PixelHeightId, height);
            pixMat.SetFloat(ColorStepsId, steps);
            pixMat.SetFloat(DitherStrengthId, dither);
        }

        public static RetroCrtOverlay EnsureAttached(Transform parent)
        {
            RetroCrtOverlay existing = FindObjectOfType<RetroCrtOverlay>(true);
            if (existing != null) return existing;

            GameObject go = new GameObject("MotorBrawlRetroCrtOverlay");
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<RetroCrtOverlay>();
        }

        private void Awake()
        {
            BuildOverlay();
            SyncVisibility();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
        }

        private void LateUpdate()
        {
            SyncVisibility();
        }

        private static void HandleBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (!VisualPolishManager.EnhancedVisualsEnabled) return;
            if (cam == null) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;

            Material pixMat = GetSharedPixelateMaterial();
            if (pixMat == null) return;

            ApplyModePixelationProfile(pixMat);

            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData == null || camData.scriptableRenderer == null) return;

            if (_sharedPixelPass == null)
                _sharedPixelPass = new RetroPixelateRenderPass();

            _sharedPixelPass.Setup(pixMat);
            camData.scriptableRenderer.EnqueuePass(_sharedPixelPass);
        }

        private void BuildOverlay()
        {
            _canvas = gameObject.GetComponent<Canvas>();
            if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 999;
            _canvas.pixelPerfect = false;

            GameObject imgObj = new GameObject("CrtScanlineQuad");
            imgObj.transform.SetParent(transform, false);
            RectTransform rt = imgObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _overlayImage = imgObj.AddComponent<Image>();
            _overlayImage.raycastTarget = false;
            _overlayImage.sprite = GetSharedWhiteSprite();
            _overlayImage.color = Color.white;

            Material mat = GetSharedCrtMaterial();
            if (mat != null)
                _overlayImage.material = mat;
        }

        private void SyncVisibility()
        {
            bool visible = VisualPolishManager.EnhancedVisualsEnabled;
            if (_canvas != null && _canvas.enabled != visible)
                _canvas.enabled = visible;
            if (_overlayImage != null && _overlayImage.enabled != visible)
                _overlayImage.enabled = visible;
            if (visible)
                ApplyModePixelationProfile(GetSharedPixelateMaterial());
        }

        public static Material GetSharedCrtMaterial()
        {
            if (_sharedCrtMaterial != null) return _sharedCrtMaterial;
            Shader sh = Shader.Find("MotorBrawl/UI/RetroCrtOverlay");
            if (sh == null) return null;
            _sharedCrtMaterial = new Material(sh);
            _sharedCrtMaterial.name = "MB_RetroCrtOverlayMat";
            _sharedCrtMaterial.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _sharedCrtMaterial;
        }

        public static Material GetSharedPixelateMaterial()
        {
            if (_sharedPixelateMaterial != null) return _sharedPixelateMaterial;
            Shader sh = Shader.Find("MotorBrawl/Post/RetroPixelatePass");
            if (sh == null) return null;
            _sharedPixelateMaterial = new Material(sh);
            _sharedPixelateMaterial.name = "MB_RetroPixelatePassMat";
            _sharedPixelateMaterial.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _sharedPixelateMaterial;
        }

        private static Sprite GetSharedWhiteSprite()
        {
            if (_sharedWhiteSprite != null) return _sharedWhiteSprite;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.name = "MB_RetroCrtWhiteTex";
            tex.filterMode = FilterMode.Point;
            Color32[] px = { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _sharedWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            _sharedWhiteSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _sharedWhiteSprite;
        }

        private sealed class RetroPixelateRenderPass : ScriptableRenderPass
        {
            private static readonly int TempColorId = Shader.PropertyToID("_MB_RetroPixelateTempRT");
            private Material _mat;

            public RetroPixelateRenderPass()
            {
                // Run right after 3D Opaques so 100% of the 3D world (cars, houses, roads, grass, water, hats)
                // gets crisp pixelated retro shading while BOTH ScreenSpaceCamera & ScreenSpaceOverlay UI stay razor-sharp!
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
            }

            public void Setup(Material mat)
            {
                _mat = mat;
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_mat == null) return;
                var descriptor = renderingData.cameraData.cameraTargetDescriptor;
                if (descriptor.width < 16 || descriptor.height < 16) return;

                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;

                CommandBuffer cmd = CommandBufferPool.Get("MB_RetroPixelatePass");
                RTHandle cameraTarget = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (cameraTarget != null)
                {
                    cmd.GetTemporaryRT(TempColorId, descriptor, FilterMode.Point);
                    cmd.Blit(cameraTarget, TempColorId, _mat, 0);
                    cmd.Blit(TempColorId, cameraTarget);
                    cmd.ReleaseTemporaryRT(TempColorId);
                }

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
