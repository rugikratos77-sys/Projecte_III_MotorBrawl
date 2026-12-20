using System;
using System.Collections.Generic;
using MotorBrawl.Campaign;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Online;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotorBrawl.Tournament
{
    /// <summary>
    /// F-173: Mario Kart-style 3D Grand Prix Cup Podium Ceremony.
    /// - 1st Place stands on the tallest Gold center podium step and wins the sculpted spinning 3D Golden Cup.
    /// - 2nd Place stands on the Silver left podium step; 3rd Place stands on the Bronze right podium step.
    /// - 4th Place stands explicitly OFF the podium on the ground to the side with a sulking droop & cartoon smoke puffs.
    /// - Displays the complete Final Points List (1st..4th) and supports mouse, keyboard, gamepad, and Online Host sync.
    /// - Tracks and destroys every runtime Material, Mesh, Texture2D, and GameObject in OnDestroy() (0 leaked materials).
    /// </summary>
    public sealed class TournamentPodiumCeremony : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, 340f, 0f);

        private TournamentStandingEntry[] _standings;
        private Action _onNewTournament;
        private Action _onBackToLobby;
        private Action _onMainMenu;
        private bool _isOnlineClient;

        private GameObject _stageRoot;
        private Camera _podiumCamera;
        private GameObject _canvasObj;
        private CanvasGroup _uiCg;

        private Transform _goldenCupRoot;
        private Transform _cupHaloRing;
        private readonly List<Transform> _cupOrbitStars = new List<Transform>();
        private readonly Transform[] _carVisualRoots = new Transform[4];
        private readonly Vector3[] _carBaseLocalPos = new Vector3[4];
        private readonly Quaternion[] _carBaseLocalRot = new Quaternion[4];
        private readonly GameObject[] _podiumStepObjs = new GameObject[3];
        private GameObject _fourthOffPodiumPad;

        private RectTransform _sunburstRt;
        private RectTransform _championBannerRt;
        private readonly List<ConfettiPiece> _confetti = new List<ConfettiPiece>();
        private readonly List<SmokePuffPiece> _fourthSmokePuffs = new List<SmokePuffPiece>();
        private Transform _fourthSmokeEmitter;

        private readonly List<Button> _navButtons = new List<Button>();
        private readonly List<Image> _navButtonBgs = new List<Image>();
        private readonly List<Color> _navBaseColors = new List<Color>();
        private int _selectedBtnIdx;
        private float _inputUnlockTime;
        private bool _prevLeft, _prevRight, _prevAccept, _prevDecline;
        private bool _actionTriggered;

        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private readonly List<Canvas> _hiddenSceneCanvases = new List<Canvas>();
        private readonly List<Camera> _disabledSceneCameras = new List<Camera>();

        private float _elapsed;
        private bool _initialized;

        private struct ConfettiPiece
        {
            public RectTransform Rt;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Spin;
            public float Phase;
        }

        private struct SmokePuffPiece
        {
            public Transform Tr;
            public float Age;
            public float Life;
            public Vector3 Drift;
        }

        public Camera PodiumCamera => _podiumCamera;
        public GameObject StageRoot => _stageRoot;
        public Transform GoldenCupTransform => _goldenCupRoot;
        public GameObject[] PodiumStepObjects => _podiumStepObjs;
        public GameObject FourthOffPodiumPad => _fourthOffPodiumPad;
        public Transform[] CarVisualRoots => _carVisualRoots;
        public TournamentStandingEntry[] Standings => _standings;

        public void Show(
            TournamentStandingEntry[] standings,
            bool isOnlineClient,
            Action onNewTournament,
            Action onBackToLobby,
            Action onMainMenu)
        {
            _standings = standings ?? Array.Empty<TournamentStandingEntry>();
            _isOnlineClient = isOnlineClient;
            _onNewTournament = onNewTournament;
            _onBackToLobby = onBackToLobby;
            _onMainMenu = onMainMenu;
            _elapsed = 0f;
            _actionTriggered = false;
            _inputUnlockTime = Time.unscaledTime + 0.55f;

            SuppressGameplayOverlays();
            Build3DPodiumStage();
            BuildCeremonyOverlayUI();
            PlayFanfare();
            _initialized = true;
        }

        private bool _skipRestoreOnDestroy;
        private bool _didSecondSuppressPass;

        public void SuppressRestoreOnDestroy()
        {
            _skipRestoreOnDestroy = true;
        }

        private void SuppressGameplayOverlays()
        {
            // Hide ALL live arena HUD canvases while the 3D Podium owns the screen
            Canvas[] allCanvases = FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas c = allCanvases[i];
                if (c == null || c.gameObject == _canvasObj) continue;
                string n = c.gameObject.name;
                if (n.IndexOf("Chat", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("RetroCrt", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (c.enabled)
                {
                    c.enabled = false;
                    if (!_hiddenSceneCanvases.Contains(c))
                        _hiddenSceneCanvases.Add(c);
                }
            }

            // Pause legacy scene cameras so only our crisp dedicated Podium URP camera renders
            Camera[] allCams = FindObjectsOfType<Camera>(false);
            for (int i = 0; i < allCams.Length; i++)
            {
                Camera cam = allCams[i];
                if (cam == null || cam == _podiumCamera) continue;
                if (cam.enabled)
                {
                    cam.enabled = false;
                    if (!_disabledSceneCameras.Contains(cam))
                        _disabledSceneCameras.Add(cam);
                }
            }
        }

        private void RestoreGameplayOverlays()
        {
            for (int i = 0; i < _hiddenSceneCanvases.Count; i++)
            {
                if (_hiddenSceneCanvases[i] != null)
                    _hiddenSceneCanvases[i].enabled = true;
            }
            _hiddenSceneCanvases.Clear();

            for (int i = 0; i < _disabledSceneCameras.Count; i++)
            {
                if (_disabledSceneCameras[i] != null)
                    _disabledSceneCameras[i].enabled = true;
            }
            _disabledSceneCameras.Clear();
        }

        private void PlayFanfare()
        {
            AudioClip clip = CampaignResultAssets.GrandVictoryFanfareClip;
            if (clip == null) return;
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            src.volume = 0.72f;
            src.PlayOneShot(clip);
        }

        private Material CreateOwnedMaterial(Color color, bool unlit = false, float smoothness = 0.45f, float metallic = 0f, Texture2D mainTex = null, float outlinePixels = 2.0f)
        {
            Shader shader;
            if (unlit)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Standard");
            }
            else
            {
                shader = Shader.Find("MotorBrawl/URP/CarToonOutline")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard");
            }

            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            if (!unlit)
            {
                if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", outlinePixels);
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.015f);
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.05f, 0.03f, 0.09f, 1f));
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", 0.04f);
                if (mat.HasProperty("_PsxGrimeStrength")) mat.SetFloat("_PsxGrimeStrength", 0.08f);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateLitMaterial(Color color, float smoothness = 0.55f, float metallic = 0.25f, Texture2D mainTex = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Texture2D CreateCheckerTexture(Color a, Color b, int cells = 8)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            Color32 ca = a;
            Color32 cb = b;
            Color32[] pixels = new Color32[size * size];
            int cellPx = Mathf.Max(1, size / cells);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool odd = (((x / cellPx) + (y / cellPx)) & 1) == 1;
                    pixels[y * size + x] = odd ? cb : ca;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _ownedTextures.Add(tex);
            return tex;
        }

        private Texture2D CreateSkyGradientTexture()
        {
            const int w = 4;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color bottom = new Color(0.98f, 0.62f, 0.28f, 1f); // Warm Mediterranean sunset horizon
            Color mid = new Color(0.28f, 0.36f, 0.78f, 1f);    // Arcade twilight cobalt
            Color top = new Color(0.08f, 0.05f, 0.24f, 1f);    // Deep trophy-night indigo
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                Color c = t < 0.42f
                    ? Color.Lerp(bottom, mid, t / 0.42f)
                    : Color.Lerp(mid, top, (t - 0.42f) / 0.58f);
                for (int x = 0; x < w; x++)
                    px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            _ownedTextures.Add(tex);
            return tex;
        }

        private GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private GameObject CreateCylinder(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private void Build3DPodiumStage()
        {
            _stageRoot = new GameObject("TournamentPodiumStage");
            _stageRoot.transform.position = StageOrigin;

            // Dedicated URP camera framed so 2nd (left), 1st+Cup (center), 3rd (right), AND 4th off-podium (far right ground)
            // all read clearly inside the 16:9 frame between top Champion Ribbon and bottom Points Strip!
            GameObject camObj = new GameObject("TournamentPodiumCamera");
            camObj.transform.SetParent(_stageRoot.transform, false);
            camObj.transform.localPosition = new Vector3(1.1f, 5.4f, -19.2f);
            camObj.transform.LookAt(StageOrigin + new Vector3(1.1f, 2.5f, 0.2f), Vector3.up);
            _podiumCamera = camObj.AddComponent<Camera>();
            _podiumCamera.depth = 50f;
            _podiumCamera.fieldOfView = 38f;
            _podiumCamera.nearClipPlane = 0.25f;
            _podiumCamera.farClipPlane = 180f;
            _podiumCamera.clearFlags = CameraClearFlags.SolidColor;
            _podiumCamera.backgroundColor = new Color(0.11f, 0.14f, 0.34f, 1f);

            // Key warm sun light + cool rim light + golden champion overhead light
            GameObject keyObj = new GameObject("PodiumKeyLight");
            keyObj.transform.SetParent(_stageRoot.transform, false);
            keyObj.transform.localRotation = Quaternion.Euler(36f, -24f, 0f);
            Light keyLight = keyObj.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.00f, 0.96f, 0.88f, 1f);
            keyLight.intensity = 1.45f;

            GameObject fillObj = new GameObject("PodiumFillLight");
            fillObj.transform.SetParent(_stageRoot.transform, false);
            fillObj.transform.localPosition = new Vector3(-8f, 11f, -10f);
            Light fillLight = fillObj.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.color = new Color(0.42f, 0.78f, 1.00f, 1f);
            fillLight.range = 42f;
            fillLight.intensity = 4.2f;

            GameObject champSpotObj = new GameObject("ChampionGoldLight");
            champSpotObj.transform.SetParent(_stageRoot.transform, false);
            champSpotObj.transform.localPosition = new Vector3(-1.3f, 12.0f, -2.5f);
            Light champLight = champSpotObj.AddComponent<Light>();
            champLight.type = LightType.Point;
            champLight.color = new Color(1.00f, 0.86f, 0.32f, 1f);
            champLight.range = 24f;
            champLight.intensity = 6.5f;

            // Festive sunset-to-midnight sky backdrop panel behind stage
            Texture2D skyTex = CreateSkyGradientTexture();
            Material skyMat = CreateOwnedMaterial(Color.white, unlit: true, mainTex: skyTex);
            CreateBox(_stageRoot.transform, "SkyBackdrop", new Vector3(1.1f, 12f, 24f), new Vector3(68f, 38f, 0.2f), skyMat);

            // Main Grand Prix checkered tarmac stage floor + golden trim apron
            Texture2D floorChecker = CreateCheckerTexture(
                new Color(0.24f, 0.26f, 0.34f, 1f),
                new Color(0.32f, 0.35f, 0.44f, 1f),
                12);
            Material floorMat = CreateLitMaterial(Color.white, smoothness: 0.28f, metallic: 0.05f, mainTex: floorChecker);
            floorMat.mainTextureScale = new Vector2(5f, 3f);
            CreateBox(_stageRoot.transform, "StageFloor", new Vector3(1.1f, -0.35f, -0.5f), new Vector3(36f, 0.7f, 26f), floorMat);

            Material goldTrimMat = CreateOwnedMaterial(new Color(1.00f, 0.82f, 0.14f, 1f), smoothness: 0.85f, metallic: 0.65f, outlinePixels: 1.6f);
            Material redCarpetMat = CreateOwnedMaterial(new Color(0.86f, 0.14f, 0.22f, 1f), smoothness: 0.25f, outlinePixels: 1.4f);
            Material navyTrimMat = CreateOwnedMaterial(new Color(0.14f, 0.12f, 0.32f, 1f), smoothness: 0.35f, outlinePixels: 1.5f);

            // Front Grand Prix red carpet & checkered rim strip
            CreateBox(_stageRoot.transform, "FrontCarpet", new Vector3(-1.3f, 0.015f, -4.4f), new Vector3(14.8f, 0.03f, 3.6f), redCarpetMat);
            CreateBox(_stageRoot.transform, "StageFrontTrim", new Vector3(1.1f, -0.02f, -13.4f), new Vector3(36.2f, 0.25f, 0.45f), goldTrimMat);

            // Iconic Checkered Grand Prix Victory Arch spanning behind the 3-step podium!
            BuildGrandPrixArch(_stageRoot.transform, goldTrimMat, navyTrimMat);

            // -----------------------------------------------------------------
            // 3-TIER MARIO KART PODIUM BLOCKS:
            //   1ST (Center, Gold,   height = 3.00m)  at x = -1.3f
            //   2ND (Left,   Silver, height = 2.00m)  at x = -6.0f
            //   3RD (Right,  Bronze, height = 1.15m)  at x = +3.4f
            // 4TH PLACE (EXPLICITLY OFF THE PODIUM ON GROUND FLOOR!):
            //   4TH (Far Right, ground y = 0.00m!)    at x = +8.6f, z = +0.7f
            // -----------------------------------------------------------------
            Material goldStepMat   = CreateOwnedMaterial(new Color(1.00f, 0.81f, 0.16f, 1f), smoothness: 0.82f, metallic: 0.55f);
            Material silverStepMat = CreateOwnedMaterial(new Color(0.80f, 0.85f, 0.93f, 1f), smoothness: 0.76f, metallic: 0.45f);
            Material bronzeStepMat = CreateOwnedMaterial(new Color(0.84f, 0.49f, 0.22f, 1f), smoothness: 0.72f, metallic: 0.40f);
            Material whiteTrimMat  = CreateOwnedMaterial(new Color(0.98f, 0.96f, 0.86f, 1f), smoothness: 0.45f, outlinePixels: 1.4f);
            Material fourthPadMat  = CreateLitMaterial(new Color(0.16f, 0.17f, 0.23f, 1f), smoothness: 0.12f, metallic: 0.0f);

            Vector3[] stepCenters =
            {
                new Vector3(-1.3f, 0f, 0f), // 1ST
                new Vector3(-6.0f, 0f, 0f), // 2ND
                new Vector3(+3.4f, 0f, 0f), // 3RD
            };
            float[] stepHeights = { 3.00f, 2.00f, 1.15f };
            float[] stepWidths  = { 4.55f, 4.35f, 4.35f };
            Material[] stepMats = { goldStepMat, silverStepMat, bronzeStepMat };
            string[] rankKeys   = { "word.ord_1", "word.ord_2", "word.ord_3" };
            string[] rankFallback = { "1ST", "2ND", "3RD" };
            Color[] plaqueColors =
            {
                CartoonUITheme.SunGold,
                new Color(0.88f, 0.92f, 0.98f, 1f),
                new Color(0.96f, 0.64f, 0.34f, 1f)
            };

            for (int r = 0; r < 3; r++)
            {
                float h = stepHeights[r];
                float w = stepWidths[r];
                GameObject stepRoot = new GameObject($"PodiumStep_{r + 1}");
                stepRoot.transform.SetParent(_stageRoot.transform, false);
                stepRoot.transform.localPosition = stepCenters[r];
                _podiumStepObjs[r] = stepRoot;

                // Main podium pillar
                CreateBox(stepRoot.transform, "Pillar", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, 4.5f), stepMats[r]);
                // Crown rim cap & carpet top
                CreateBox(stepRoot.transform, "TopLip", new Vector3(0f, h - 0.10f, 0f), new Vector3(w + 0.24f, 0.20f, 4.74f), whiteTrimMat);
                CreateBox(stepRoot.transform, "TopCarpet", new Vector3(0f, h + 0.02f, 0f), new Vector3(w - 0.15f, 0.04f, 4.35f), r == 0 ? redCarpetMat : navyTrimMat);
                // Base plinth
                CreateBox(stepRoot.transform, "BasePlinth", new Vector3(0f, 0.12f, 0f), new Vector3(w + 0.20f, 0.24f, 4.70f), navyTrimMat);

                // Bold high-contrast dark medallion plate + glowing gold/silver/bronze rank text ("1ST" / "2ND" / "3RD")
                float plaqueY = r == 2 ? 0.62f : Mathf.Max(0.75f, h * 0.52f);
                float plateH = r == 2 ? 0.72f : 1.05f;
                CreateBox(stepRoot.transform, $"PlaqueFrame_{r + 1}", new Vector3(0f, plaqueY, -2.28f), new Vector3(2.45f, plateH, 0.12f), navyTrimMat);
                string ordTxt = LocalizationManager.Get(rankKeys[r], rankFallback[r]);
                CreateWorldPlaque(
                    stepRoot.transform,
                    $"Plaque_{r + 1}",
                    new Vector3(0f, plaqueY, -2.37f),
                    Quaternion.identity,
                    ordTxt,
                    r == 2 ? 7.8f : (r == 0 ? 10.5f : 9.2f),
                    plaqueColors[r]);
            }

            // 4TH PLACE: EXPLICITLY OFF THE PODIUM ON THE GROUND TO THE RIGHT!
            GameObject fourthSpot = new GameObject("OffPodiumSpot_4th");
            fourthSpot.transform.SetParent(_stageRoot.transform, false);
            fourthSpot.transform.localPosition = new Vector3(8.65f, 0f, 0.70f);
            _fourthOffPodiumPad = fourthSpot;

            // Flat dark chalk floor outline (height 0.03m — unmistakably ground level, NOT a podium block!)
            CreateBox(fourthSpot.transform, "GroundMat", new Vector3(0f, 0.015f, 0f), new Vector3(4.1f, 0.03f, 4.3f), fourthPadMat);
            string fourthOrd = LocalizationManager.Get("word.ord_4", "4TH");
            CreateWorldPlaque(
                fourthSpot.transform,
                "FloorPlaque_4th",
                new Vector3(0f, 0.06f, -2.55f),
                Quaternion.Euler(65f, 0f, 0f),
                fourthOrd,
                9.5f,
                CartoonUITheme.SoftSlate);

            // Spawn the real MotorBrawl cars on 1st, 2nd, 3rd (podium) and 4th (OFF the podium on ground!)
            SpawnPodiumCars(stepCenters, stepHeights, fourthSpot.transform.localPosition);

            // Sculpted 3D Golden Grand Prix Cup hovering & spinning cleanly between 1st Place roof and top Banner!
            BuildSculptedGoldenCup(_stageRoot.transform, new Vector3(stepCenters[0].x, stepHeights[0] + 3.05f, stepCenters[0].z));
        }

        private void BuildGrandPrixArch(Transform parent, Material goldMat, Material navyMat)
        {
            GameObject arch = new GameObject("GrandPrixArch");
            arch.transform.SetParent(parent, false);
            arch.transform.localPosition = new Vector3(-1.3f, 0f, 5.4f);

            Texture2D bannerChecker = CreateCheckerTexture(Color.white, new Color(0.06f, 0.06f, 0.11f, 1f), 4);
            Material bannerMat = CreateOwnedMaterial(Color.white, unlit: true, mainTex: bannerChecker);
            bannerMat.mainTextureScale = new Vector2(4f, 1f);

            // Left & right pillars (tall enough so the checkered crossbar frames cleanly above the Golden Cup!)
            CreateBox(arch.transform, "LeftPillar", new Vector3(-8.4f, 4.9f, 0f), new Vector3(1.1f, 9.8f, 1.1f), navyMat);
            CreateBox(arch.transform, "RightPillar", new Vector3(+8.4f, 4.9f, 0f), new Vector3(1.1f, 9.8f, 1.1f), navyMat);
            CreateBox(arch.transform, "LeftCap", new Vector3(-8.4f, 10.0f, 0f), new Vector3(1.5f, 0.5f, 1.5f), goldMat);
            CreateBox(arch.transform, "RightCap", new Vector3(+8.4f, 10.0f, 0f), new Vector3(1.5f, 0.5f, 1.5f), goldMat);

            // Overhead checkered crossbar
            CreateBox(arch.transform, "CrossbarFrame", new Vector3(0f, 9.5f, 0f), new Vector3(18.0f, 1.75f, 0.9f), goldMat);
            CreateBox(arch.transform, "CheckeredBanner", new Vector3(0f, 9.5f, -0.48f), new Vector3(16.6f, 1.25f, 0.12f), bannerMat);

            // Festive bunting flags under the arch
            Color[] flagColors =
            {
                CartoonUITheme.SunGold,
                CartoonUITheme.CoralRed,
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.Emerald,
                CartoonUITheme.HotOrange
            };
            Material[] flagMats = new Material[flagColors.Length];
            for (int c = 0; c < flagColors.Length; c++)
                flagMats[c] = CreateOwnedMaterial(flagColors[c], unlit: true);

            for (int f = 0; f < 13; f++)
            {
                float t = f / 12f;
                float fx = Mathf.Lerp(-7.2f, 7.2f, t);
                float sag = Mathf.Sin(t * Mathf.PI) * 0.65f;
                CreateBox(
                    arch.transform,
                    $"Flag_{f}",
                    new Vector3(fx, 8.30f - sag, -0.2f),
                    new Vector3(0.55f, 0.65f, 0.08f),
                    flagMats[f % flagMats.Length],
                    Quaternion.Euler(0f, 0f, 45f));
            }
        }

        private void BuildSculptedGoldenCup(Transform parent, Vector3 localPos)
        {
            GameObject cupRoot = new GameObject("GoldenGrandPrixCup");
            cupRoot.transform.SetParent(parent, false);
            cupRoot.transform.localPosition = localPos;
            cupRoot.transform.localScale = Vector3.one * 0.84f;
            _goldenCupRoot = cupRoot.transform;

            Material brightGold = CreateOwnedMaterial(new Color(1.00f, 0.85f, 0.14f, 1f), smoothness: 0.92f, metallic: 0.78f, outlinePixels: 2.2f);
            Material warmGold = CreateOwnedMaterial(new Color(0.95f, 0.66f, 0.06f, 1f), smoothness: 0.84f, metallic: 0.68f, outlinePixels: 1.8f);
            Material darkBase = CreateOwnedMaterial(new Color(0.14f, 0.08f, 0.05f, 1f), smoothness: 0.55f, metallic: 0.2f, outlinePixels: 1.8f);
            Material glowStarMat = CreateOwnedMaterial(new Color(1.00f, 0.97f, 0.58f, 1f), unlit: true);

            // Smooth lathe trophy profile (base -> fluted stem -> wide flared chalice bowl!)
            Mesh cupMesh = BuildLocalLatheMesh("GoldenCupChalice", new[]
            {
                new Vector2(0.58f, -0.78f),
                new Vector2(0.54f, -0.60f),
                new Vector2(0.42f, -0.52f),
                new Vector2(0.22f, -0.44f),
                new Vector2(0.18f, -0.18f),
                new Vector2(0.28f, -0.08f),
                new Vector2(0.20f,  0.02f),
                new Vector2(0.46f,  0.20f),
                new Vector2(0.76f,  0.54f),
                new Vector2(0.88f,  0.96f),
                new Vector2(0.96f,  1.24f),
                new Vector2(1.04f,  1.32f),
                new Vector2(0.92f,  1.36f),
                new Vector2(0.78f,  1.26f),
                new Vector2(0.68f,  0.86f),
                new Vector2(0.40f,  0.42f),
            }, 28);

            GameObject chalice = new GameObject("CupChaliceMesh");
            chalice.transform.SetParent(cupRoot.transform, false);
            chalice.AddComponent<MeshFilter>().sharedMesh = cupMesh;
            chalice.AddComponent<MeshRenderer>().sharedMaterial = brightGold;

            // Pedestal wood/marble plinth beneath the golden cup
            CreateCylinder(cupRoot.transform, "CupPedestal", new Vector3(0f, -0.92f, 0f), new Vector3(1.36f, 0.16f, 1.36f), darkBase);
            CreateCylinder(cupRoot.transform, "CupPedestalGoldBand", new Vector3(0f, -0.80f, 0f), new Vector3(1.24f, 0.05f, 1.24f), warmGold);

            // Twin curved classic Grand Prix ear handles (left & right)
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject handleRoot = new GameObject(side < 0 ? "HandleLeft" : "HandleRight");
                handleRoot.transform.SetParent(cupRoot.transform, false);
                Vector3[] pts =
                {
                    new Vector3(side * 0.84f, 1.12f, 0f),
                    new Vector3(side * 1.28f, 1.06f, 0f),
                    new Vector3(side * 1.38f, 0.72f, 0f),
                    new Vector3(side * 1.16f, 0.36f, 0f),
                    new Vector3(side * 0.62f, 0.24f, 0f),
                };
                for (int s = 0; s < pts.Length - 1; s++)
                {
                    Vector3 a = pts[s];
                    Vector3 b = pts[s + 1];
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 dir = b - a;
                    float len = dir.magnitude;
                    Quaternion q = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                    CreateCylinder(handleRoot.transform, $"Seg_{s}", mid, new Vector3(0.16f, len * 0.56f, 0.16f), warmGold, q);
                }
            }

            // Star crest on the front of the Golden Cup
            GameObject crest = new GameObject("CupFrontStar");
            crest.transform.SetParent(cupRoot.transform, false);
            crest.transform.localPosition = new Vector3(0f, 0.74f, -0.84f);
            CreateBox(crest.transform, "StarA", Vector3.zero, new Vector3(0.36f, 0.36f, 0.10f), glowStarMat, Quaternion.Euler(0f, 0f, 0f));
            CreateBox(crest.transform, "StarB", Vector3.zero, new Vector3(0.36f, 0.36f, 0.10f), glowStarMat, Quaternion.Euler(0f, 0f, 45f));

            // Orbiting mini golden stars around the trophy!
            GameObject halo = new GameObject("CupOrbitHalo");
            halo.transform.SetParent(cupRoot.transform, false);
            halo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            _cupHaloRing = halo.transform;
            for (int k = 0; k < 5; k++)
            {
                float ang = (k / 5f) * Mathf.PI * 2f;
                GameObject st = CreateBox(
                    halo.transform,
                    $"OrbitStar_{k}",
                    new Vector3(Mathf.Cos(ang) * 1.65f, Mathf.Sin(ang * 2f) * 0.22f, Mathf.Sin(ang) * 1.65f),
                    new Vector3(0.22f, 0.22f, 0.22f),
                    glowStarMat,
                    Quaternion.Euler(30f, k * 45f, 45f));
                _cupOrbitStars.Add(st.transform);
            }
        }

        private Mesh BuildLocalLatheMesh(string meshName, Vector2[] profile, int segments)
        {
            Mesh mesh = new Mesh { name = meshName };
            int rings = profile.Length;
            int vertsPerRing = segments + 1;
            Vector3[] verts = new Vector3[rings * vertsPerRing + 2];
            Vector2[] uvs = new Vector2[verts.Length];
            var tris = new List<int>();

            for (int r = 0; r < rings; r++)
            {
                float rad = profile[r].x;
                float y = profile[r].y;
                float v = r / (float)(rings - 1);
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * vertsPerRing + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * vertsPerRing + s;
                    int b = (r + 1) * vertsPerRing + s;
                    int c = (r + 1) * vertsPerRing + (s + 1);
                    int d = r * vertsPerRing + (s + 1);
                    tris.Add(a); tris.Add(b); tris.Add(d);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            // Cap bottom center
            int botCenter = rings * vertsPerRing;
            verts[botCenter] = new Vector3(0f, profile[0].y, 0f);
            uvs[botCenter] = new Vector2(0.5f, 0f);
            for (int s = 0; s < segments; s++)
            {
                tris.Add(botCenter);
                tris.Add(s);
                tris.Add(s + 1);
            }

            // Cap interior bowl bottom
            int topCenter = botCenter + 1;
            int lastRing = (rings - 1) * vertsPerRing;
            verts[topCenter] = new Vector3(0f, profile[rings - 1].y, 0f);
            uvs[topCenter] = new Vector2(0.5f, 1f);
            for (int s = 0; s < segments; s++)
            {
                tris.Add(topCenter);
                tris.Add(lastRing + s + 1);
                tris.Add(lastRing + s);
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
        }

        private void SpawnPodiumCars(Vector3[] stepCenters, float[] stepHeights, Vector3 fourthLocalPos)
        {
            PlayersManager pm = null;
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) pm = pmObj.GetComponent<PlayersManager>();

            int count = Mathf.Min(4, _standings.Length);
            for (int i = 0; i < count; i++)
            {
                TournamentStandingEntry entry = _standings[i];
                bool isOffPodium = entry.IsOffPodium || i >= 3;

                Vector3 basePos;
                Quaternion baseRot;
                if (!isOffPodium)
                {
                    basePos = new Vector3(stepCenters[i].x, stepHeights[i] + 0.04f, stepCenters[i].z);
                    float yaw = i == 0 ? 180f : (i == 1 ? 162f : 198f);
                    baseRot = Quaternion.Euler(0f, yaw, 0f);
                }
                else
                {
                    // 4th place parked OFF the podium on the ground, angled slightly away & nose-drooped!
                    basePos = new Vector3(fourthLocalPos.x, 0.04f, fourthLocalPos.z);
                    baseRot = Quaternion.Euler(6.5f, 212f, -3.5f);
                }

                GameObject carSlot = new GameObject($"PodiumCar_Rank{entry.Rank}_Slot{entry.SlotIndex}");
                carSlot.transform.SetParent(_stageRoot.transform, false);
                carSlot.transform.localPosition = basePos;
                carSlot.transform.localRotation = baseRot;

                Transform sourceCar = pm != null ? pm.GetPlayer(entry.SlotIndex) : null;
                bool clonedReal = TryBuildClonedCarVisual(carSlot.transform, sourceCar, entry);
                if (!clonedReal)
                {
                    BuildFallbackKartVisual(carSlot.transform, entry);
                }

                _carVisualRoots[i] = carSlot.transform;
                _carBaseLocalPos[i] = basePos;
                _carBaseLocalRot[i] = baseRot;

                // World-space floating name badge right over 2nd, 3rd, and 4th (1st has the Golden Cup above + top Champion Banner!)
                if (i >= 1)
                {
                    CreateWorldPlaque(
                        carSlot.transform,
                        $"CarNameBadge_{i}",
                        new Vector3(0f, 3.05f, 0f),
                        Quaternion.Inverse(baseRot),
                        entry.DisplayName,
                        7.0f,
                        OnlineCarColorUtility.GetSwatchColor(entry.ColorIndex));
                }

                // 4th place sulking defeat smoke puff emitter!
                if (isOffPodium)
                {
                    GameObject emitter = new GameObject("FourthDefeatSmokeEmitter");
                    emitter.transform.SetParent(carSlot.transform, false);
                    emitter.transform.localPosition = new Vector3(0f, 1.35f, 1.35f);
                    _fourthSmokeEmitter = emitter.transform;
                    SpawnFourthSmokePuffs();
                }
            }
        }

        private bool TryBuildClonedCarVisual(Transform targetParent, Transform sourceCar, TournamentStandingEntry entry)
        {
            if (sourceCar == null) return false;
            Transform srcChasis = sourceCar.Find("vehicleChasis");
            if (srcChasis == null) return false;

            // Clone chassis visual cleanly
            GameObject clonedChasis = Instantiate(srcChasis.gameObject, targetParent);
            clonedChasis.name = "vehicleChasis";
            clonedChasis.SetActive(true);
            clonedChasis.transform.localPosition = srcChasis.localPosition;
            clonedChasis.transform.localRotation = srcChasis.localRotation;
            clonedChasis.transform.localScale = srcChasis.localScale;
            StripRuntimeComponents(clonedChasis);

            // Hide legacy roof PlayerNumText so it doesn't clutter the trophy close-up
            Transform roofTxt = clonedChasis.transform.Find("PlayerNumText");
            if (roofTxt != null) roofTxt.gameObject.SetActive(false);

            // Rename & remove any cloned hat mount BEFORE CarHatAttachment.EnsureMountPoint() searches by name
            // (Unity's Destroy() is deferred to end-of-frame, so renaming prevents attaching the new hat to the dying mount!)
            Transform oldMount = clonedChasis.transform.Find("CosmeticHatMount");
            if (oldMount != null)
            {
                oldMount.name = "_RemovedOldHatMount";
                oldMount.SetParent(null);
                Destroy(oldMount.gameObject);
            }

            // Clone sibling visual wheels rig if present
            if (sourceCar.parent != null && sourceCar.parent.childCount > 1)
            {
                Transform srcWheels = sourceCar.parent.GetChild(1);
                if (srcWheels != null && srcWheels != sourceCar)
                {
                    GameObject clonedWheels = Instantiate(srcWheels.gameObject, targetParent);
                    clonedWheels.name = "wheelsModels";
                    clonedWheels.SetActive(true);
                    clonedWheels.transform.localPosition = Vector3.zero;
                    clonedWheels.transform.localRotation = Quaternion.identity;
                    clonedWheels.transform.localScale = srcWheels.localScale;
                    StripRuntimeComponents(clonedWheels);
                }
            }

            // Apply exact player paint material
            Material paintMat = OnlineCarColorUtility.GetDisplayMaterial(entry.ColorIndex, applyToonIfEnabled: true);
            if (paintMat != null && clonedChasis.transform.childCount > 0)
            {
                MeshRenderer bodyMr = clonedChasis.transform.GetChild(0).GetComponent<MeshRenderer>();
                if (bodyMr != null) bodyMr.sharedMaterial = paintMat;
            }

            // Measure world-space bottom of cloned meshes and lift so tires rest flush on podium top (y = 0)
            Renderer[] rends = targetParent.GetComponentsInChildren<Renderer>(true);
            float minY = float.MaxValue;
            float maxSpan = 0f;
            for (int r = 0; r < rends.Length; r++)
            {
                if (rends[r] == null || !rends[r].enabled) continue;
                Bounds b = rends[r].bounds;
                if (b.min.y < minY) minY = b.min.y;
                float span = Mathf.Max(b.size.x, b.size.z);
                if (span > maxSpan) maxSpan = span;
            }

            float targetScale = (maxSpan > 0.25f) ? Mathf.Clamp(3.15f / maxSpan, 0.45f, 1.35f) : 0.85f;
            float liftY = minY < float.MaxValue ? (targetParent.position.y - minY) : 0.55f;
            for (int c = 0; c < targetParent.childCount; c++)
            {
                Transform ch = targetParent.GetChild(c);
                ch.localPosition += new Vector3(0f, liftY, 0f);
            }
            targetParent.localScale = Vector3.one * targetScale;

            // Equip exact 3D hat on top of the cloned car!
            if (entry.Hat != HatId.None)
            {
                CarHatAttachment hat = targetParent.gameObject.AddComponent<CarHatAttachment>();
                hat.EquipHat(entry.Hat);
            }

            return true;
        }

        private static void StripRuntimeComponents(GameObject root)
        {
            foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
                Destroy(rb);
            foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
                Destroy(col);
            foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
                Destroy(ps);
            foreach (AudioSource audio in root.GetComponentsInChildren<AudioSource>(true))
                Destroy(audio);
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                if (mb is TMP_Text) continue;
                Destroy(mb);
            }
        }

        private void BuildFallbackKartVisual(Transform parent, TournamentStandingEntry entry)
        {
            Color bodyCol = OnlineCarColorUtility.GetSwatchColor(entry.ColorIndex);
            Material bodyMat = CreateOwnedMaterial(bodyCol, smoothness: 0.58f);
            Material cabinMat = CreateOwnedMaterial(Color.Lerp(bodyCol, Color.white, 0.35f), smoothness: 0.65f);
            Material tireMat = CreateOwnedMaterial(new Color(0.10f, 0.11f, 0.15f, 1f), smoothness: 0.25f);
            Material lampMat = CreateOwnedMaterial(CartoonUITheme.SunGold, unlit: true);

            GameObject chasis = new GameObject("vehicleChasis");
            chasis.transform.SetParent(parent, false);
            CreateBox(chasis.transform, "Body", new Vector3(0f, 0.68f, 0f), new Vector3(1.85f, 0.72f, 3.15f), bodyMat);
            CreateBox(chasis.transform, "Cabin", new Vector3(0f, 1.24f, -0.18f), new Vector3(1.42f, 0.62f, 1.52f), cabinMat);
            CreateBox(chasis.transform, "HeadlightL", new Vector3(-0.56f, 0.72f, 1.59f), new Vector3(0.36f, 0.22f, 0.08f), lampMat);
            CreateBox(chasis.transform, "HeadlightR", new Vector3(+0.56f, 0.72f, 1.59f), new Vector3(0.36f, 0.22f, 0.08f), lampMat);

            Vector3[] wheelOffsets =
            {
                new Vector3(-1.00f, 0.38f,  0.96f),
                new Vector3(+1.00f, 0.38f,  0.96f),
                new Vector3(-1.00f, 0.38f, -0.96f),
                new Vector3(+1.00f, 0.38f, -0.96f),
            };
            for (int w = 0; w < wheelOffsets.Length; w++)
            {
                CreateCylinder(parent, $"Wheel_{w}", wheelOffsets[w], new Vector3(0.76f, 0.24f, 0.76f), tireMat, Quaternion.Euler(0f, 0f, 90f));
            }

            if (entry.Hat != HatId.None)
            {
                CarHatAttachment hat = parent.gameObject.AddComponent<CarHatAttachment>();
                hat.EquipHat(entry.Hat);
            }
        }

        private void SpawnFourthSmokePuffs()
        {
            if (_fourthSmokeEmitter == null) return;
            Material smokeMat = CreateOwnedMaterial(new Color(0.74f, 0.76f, 0.82f, 0.85f), unlit: true);
            for (int i = 0; i < 6; i++)
            {
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.name = $"DefeatSmoke_{i}";
                Collider col = puff.GetComponent<Collider>();
                if (col != null) Destroy(col);
                puff.transform.SetParent(_fourthSmokeEmitter, false);
                puff.GetComponent<MeshRenderer>().sharedMaterial = smokeMat;
                _fourthSmokePuffs.Add(new SmokePuffPiece
                {
                    Tr = puff.transform,
                    Age = i * 0.32f,
                    Life = 1.9f,
                    Drift = new Vector3(Mathf.Sin(i * 1.9f) * 0.45f, 1.25f, Mathf.Cos(i * 1.5f) * 0.25f)
                });
            }
        }

        private void CreateWorldPlaque(Transform parent, string name, Vector3 localPos, Quaternion localRot, string text, float fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableWordWrapping = false;
            TMP_FontAsset font = CartoonUITheme.GetCartoonFont();
            if (font != null) tmp.font = font;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = CartoonUITheme.InkNavy;
        }

        private void BuildCeremonyOverlayUI()
        {
            _canvasObj = new GameObject("TournamentPodiumCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 125;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            _uiCg = _canvasObj.AddComponent<CanvasGroup>();
            _uiCg.alpha = 0f;

            // Celebratory animated confetti layer behind top/bottom banners
            BuildConfettiShower(_canvasObj.transform);

            // Top Champion Ribbon + Golden Cup subtitle (compact so center 3D Podium & Cup stay 100% clear!)
            string champName = _standings.Length > 0 ? _standings[0].DisplayName : "P1";
            Color champColor = _standings.Length > 0
                ? OnlineCarColorUtility.GetSwatchColor(_standings[0].ColorIndex)
                : CartoonUITheme.SunGold;

            GameObject topGroup = new GameObject("ChampionHeader", typeof(RectTransform));
            topGroup.transform.SetParent(_canvasObj.transform, false);
            _championBannerRt = topGroup.GetComponent<RectTransform>();
            _championBannerRt.anchorMin = new Vector2(0.5f, 1f);
            _championBannerRt.anchorMax = new Vector2(0.5f, 1f);
            _championBannerRt.pivot = new Vector2(0.5f, 1f);
            _championBannerRt.anchoredPosition = new Vector2(0f, -14f);
            _championBannerRt.sizeDelta = new Vector2(880f, 118f);

            // Rotating sunburst behind champion banner
            GameObject sunObj = new GameObject("ChampionSunburst", typeof(RectTransform));
            sunObj.transform.SetParent(topGroup.transform, false);
            _sunburstRt = sunObj.GetComponent<RectTransform>();
            _sunburstRt.anchorMin = new Vector2(0.5f, 0.5f);
            _sunburstRt.anchorMax = new Vector2(0.5f, 0.5f);
            _sunburstRt.sizeDelta = new Vector2(360f, 360f);
            Image sunImg = sunObj.AddComponent<Image>();
            sunImg.sprite = CampaignResultAssets.SunburstSprite;
            sunImg.color = new Color(1.00f, 0.90f, 0.16f, 0.34f);
            sunImg.raycastTarget = false;

            GameObject mainRib = new GameObject("ChampionRibbon", typeof(RectTransform));
            mainRib.transform.SetParent(topGroup.transform, false);
            RectTransform mrRt = mainRib.GetComponent<RectTransform>();
            mrRt.anchorMin = new Vector2(0.5f, 1f);
            mrRt.anchorMax = new Vector2(0.5f, 1f);
            mrRt.pivot = new Vector2(0.5f, 1f);
            mrRt.anchoredPosition = new Vector2(0f, 0f);
            mrRt.sizeDelta = new Vector2(820f, 68f);
            Image mrBg = mainRib.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(mrBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.InkNavy);

            string champPrefix = LocalizationManager.TranslateText("TOURNAMENT CHAMPION");
            TextMeshProUGUI titleTxt = CartoonUITheme.CreateComicText(
                "ChampionTitle", mainRib.transform,
                Vector2.zero, Vector2.one, new Vector2(28f, 0f), new Vector2(-28f, 0f),
                $"{champPrefix}: {champName}!", 38f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 22f;
            titleTxt.fontSizeMax = 38f;

            // Golden Cup sub-pill
            GameObject subPill = new GameObject("GoldenCupSubtitle", typeof(RectTransform));
            subPill.transform.SetParent(topGroup.transform, false);
            RectTransform spRt = subPill.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0.5f, 0f);
            spRt.anchorMax = new Vector2(0.5f, 0f);
            spRt.pivot = new Vector2(0.5f, 0f);
            spRt.anchoredPosition = new Vector2(0f, 4f);
            spRt.sizeDelta = new Vector2(540f, 40f);
            Image spBg = subPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(spBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: champColor);

            string cupWinText = LocalizationManager.TranslateText("WINS THE GOLDEN CUP!");
            TextMeshProUGUI subTxt = CartoonUITheme.CreateComicText(
                "CupSubtitleText", subPill.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                cupWinText, 22f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: true);
            subTxt.enableWordWrapping = false;
            subTxt.enableAutoSizing = true;
            subTxt.fontSizeMin = 15f;
            subTxt.fontSizeMax = 22f;

            // Bottom Final Points List Strip (4 ranked cards: 1ST Gold+Cup, 2ND Silver, 3RD Bronze, 4TH Off-Podium!)
            BuildFinalStandingsStrip(_canvasObj.transform);

            // Bottom Action Bar
            BuildBottomActionBar(_canvasObj.transform);
        }

        private void BuildConfettiShower(Transform parent)
        {
            Color[] colors =
            {
                CartoonUITheme.SunGold,
                CartoonUITheme.CoralRed,
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.Emerald,
                CartoonUITheme.HotOrange,
                CartoonUITheme.RoyalPurple
            };
            var rng = new System.Random(19980420);
            for (int i = 0; i < 34; i++)
            {
                GameObject c = new GameObject($"Confetti_{i}", typeof(RectTransform));
                c.transform.SetParent(parent, false);
                RectTransform rt = c.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(14f + (i % 3) * 5f, 22f + (i % 2) * 8f);
                Image img = c.AddComponent<Image>();
                img.sprite = CampaignResultAssets.ConfettiSprite;
                img.color = colors[i % colors.Length];
                img.raycastTarget = false;

                Vector2 pos = new Vector2((float)(rng.NextDouble() * 1900.0 - 950.0), (float)(rng.NextDouble() * 1160.0 - 540.0));
                rt.anchoredPosition = pos;
                _confetti.Add(new ConfettiPiece
                {
                    Rt = rt,
                    Pos = pos,
                    Vel = new Vector2((float)(rng.NextDouble() * 70.0 - 35.0), -(110f + (float)rng.NextDouble() * 140f)),
                    Spin = (float)(rng.NextDouble() * 260.0 - 130.0),
                    Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0)
                });
            }
        }

        private void BuildFinalStandingsStrip(Transform parent)
        {
            GameObject strip = new GameObject("FinalPointsStrip", typeof(RectTransform));
            strip.transform.SetParent(parent, false);
            RectTransform stRt = strip.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.anchoredPosition = new Vector2(0f, 92f);
            stRt.sizeDelta = new Vector2(1580f, 128f);

            int count = Mathf.Min(4, _standings.Length);
            if (count <= 0) return;

            float cardW = 372f;
            float gap = 24f;
            float totalW = count * cardW + (count - 1) * gap;
            float startX = -totalW * 0.5f + cardW * 0.5f;

            Color[] rankBorderColors =
            {
                CartoonUITheme.SunGold,
                new Color(0.84f, 0.89f, 0.96f, 1f),
                new Color(0.92f, 0.58f, 0.28f, 1f),
                CartoonUITheme.SoftSlate
            };
            string[] ordKeys = { "word.ord_1", "word.ord_2", "word.ord_3", "word.ord_4" };
            string[] ordFallbacks = { "1ST", "2ND", "3RD", "4TH" };
            string ptsWord = LocalizationManager.TranslateText("PTS");
            string cupTag = LocalizationManager.TranslateText("GOLDEN CUP");
            string offPodiumTag = LocalizationManager.TranslateText("OFF PODIUM");

            for (int i = 0; i < count; i++)
            {
                TournamentStandingEntry e = _standings[i];
                bool isFirst = e.Rank == 1;
                bool isFourth = e.IsOffPodium;

                GameObject card = new GameObject($"PodiumStandingCard_{e.Rank}", typeof(RectTransform));
                card.transform.SetParent(strip.transform, false);
                RectTransform cRt = card.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.5f, 0.5f);
                cRt.anchorMax = new Vector2(0.5f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = new Vector2(startX + i * (cardW + gap), isFirst ? 8f : 0f);
                cRt.sizeDelta = new Vector2(cardW, isFirst ? 124f : 112f);

                Image cBg = card.AddComponent<Image>();
                Color panelCol = isFirst
                    ? new Color(0.24f, 0.14f, 0.44f, 0.96f)
                    : (isFourth ? new Color(0.10f, 0.08f, 0.16f, 0.92f) : CartoonUITheme.NavyPanel);
                CartoonUITheme.StyleComicBox(cBg, panelCol, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: rankBorderColors[Mathf.Clamp(i, 0, 3)]);

                // Rank medal pill on left
                GameObject medal = new GameObject("RankMedal", typeof(RectTransform));
                medal.transform.SetParent(card.transform, false);
                RectTransform mRt = medal.GetComponent<RectTransform>();
                mRt.anchorMin = new Vector2(0f, 0.5f);
                mRt.anchorMax = new Vector2(0f, 0.5f);
                mRt.pivot = new Vector2(0f, 0.5f);
                mRt.anchoredPosition = new Vector2(14f, 0f);
                mRt.sizeDelta = new Vector2(74f, 64f);
                Image mBg = medal.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(mBg, rankBorderColors[Mathf.Clamp(i, 0, 3)], pill: false, shadowOffsetY: -3f, addInkBorder: true);
                string ordLabel = LocalizationManager.Get(ordKeys[Mathf.Clamp(i, 0, 3)], ordFallbacks[Mathf.Clamp(i, 0, 3)]);
                CartoonUITheme.CreateComicText("OrdText", medal.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    ordLabel, 26f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);

                // Player car swatch bar
                GameObject sw = new GameObject("ColorSwatch", typeof(RectTransform));
                sw.transform.SetParent(card.transform, false);
                RectTransform swRt = sw.GetComponent<RectTransform>();
                swRt.anchorMin = new Vector2(0f, 1f);
                swRt.anchorMax = new Vector2(0f, 1f);
                swRt.pivot = new Vector2(0f, 1f);
                swRt.anchoredPosition = new Vector2(100f, -18f);
                swRt.sizeDelta = new Vector2(18f, 34f);
                Image swImg = sw.AddComponent<Image>();
                swImg.color = OnlineCarColorUtility.GetSwatchColor(e.ColorIndex);
                swImg.raycastTarget = false;

                // Player name
                TextMeshProUGUI nameTxt = CartoonUITheme.CreateComicText(
                    "PlayerName", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(1f, 1f),
                    new Vector2(126f, 0f), new Vector2(-118f, -10f),
                    e.DisplayName, 25f, Color.white, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: true);
                nameTxt.enableWordWrapping = false;
                nameTxt.enableAutoSizing = true;
                nameTxt.fontSizeMin = 15f;
                nameTxt.fontSizeMax = 25f;

                // Bottom role/status tag ("GOLDEN CUP" for 1st, "OFF PODIUM" for 4th, or "+6 LAST" for 2nd/3rd)
                string badgeText;
                Color badgeCol;
                if (isFirst)
                {
                    badgeText = e.LastRoundDelta > 0 ? $"{cupTag}  (+{e.LastRoundDelta})" : cupTag;
                    badgeCol = CartoonUITheme.SunGold;
                }
                else if (isFourth)
                {
                    badgeText = e.LastRoundDelta > 0 ? $"{offPodiumTag}  (+{e.LastRoundDelta})" : offPodiumTag;
                    badgeCol = CartoonUITheme.CoralRed;
                }
                else
                {
                    badgeText = e.LastRoundDelta > 0
                        ? $"+{e.LastRoundDelta} {ptsWord}"
                        : $"{e.RoundWins} {LocalizationManager.TranslateText("word.wins_label")}";
                    badgeCol = CartoonUITheme.SoftSlate;
                }

                TextMeshProUGUI statusTxt = CartoonUITheme.CreateComicText(
                    "SubStatus", card.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0.48f),
                    new Vector2(100f, 10f), new Vector2(-118f, 0f),
                    badgeText, 16.5f, badgeCol, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                statusTxt.enableWordWrapping = false;
                statusTxt.enableAutoSizing = true;
                statusTxt.fontSizeMin = 12f;
                statusTxt.fontSizeMax = 16.5f;

                // Total Cup Points on right
                TextMeshProUGUI ptsTxt = CartoonUITheme.CreateComicText(
                    "TotalPoints", card.transform,
                    new Vector2(1f, 0f), new Vector2(1f, 1f),
                    new Vector2(-116f, 8f), new Vector2(-12f, -8f),
                    $"{e.Points}\n<size=60%>{ptsWord}</size>", 31f, isFirst ? CartoonUITheme.SunGold : Color.white,
                    TextAlignmentOptions.Center, bold: true, addShadow: true);
                ptsTxt.enableWordWrapping = false;

                Transform border = card.transform.Find("MB_ComicBorder");
                if (border != null) border.SetAsLastSibling();
            }
        }

        private void BuildBottomActionBar(Transform parent)
        {
            _navButtons.Clear();
            _navButtonBgs.Clear();
            _navBaseColors.Clear();
            _selectedBtnIdx = 0;

            if (_isOnlineClient)
            {
                // Online Client: Host controls next Cup / Lobby return; Client can leave cleanly to Menu
                GameObject waitPill = new GameObject("WaitingForHostPill", typeof(RectTransform));
                waitPill.transform.SetParent(parent, false);
                RectTransform wRt = waitPill.GetComponent<RectTransform>();
                wRt.anchorMin = new Vector2(0.5f, 0f);
                wRt.anchorMax = new Vector2(0.5f, 0f);
                wRt.pivot = new Vector2(0.5f, 0f);
                wRt.anchoredPosition = new Vector2(-150f, 20f);
                wRt.sizeDelta = new Vector2(420f, 54f);
                Image wBg = waitPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                CartoonUITheme.CreateComicText("WaitTxt", waitPill.transform,
                    Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                    LocalizationManager.TranslateText("WAITING FOR HOST..."), 20f, CartoonUITheme.SunGold,
                    TextAlignmentOptions.Center, bold: true, addShadow: false);

                AddNavButton(
                    parent, "PodiumMainMenuBtn", new Vector2(210f, 20f), new Vector2(260f, 54f),
                    CartoonUITheme.CoralRed, LocalizationManager.TranslateText("MAIN MENU"), Color.white,
                    () => TriggerAction(_onMainMenu));
            }
            else
            {
                AddNavButton(
                    parent, "PodiumNewTournamentBtn", new Vector2(-330f, 20f), new Vector2(310f, 56f),
                    CartoonUITheme.Emerald, LocalizationManager.TranslateText("NEW TOURNAMENT"), CartoonUITheme.InkNavy,
                    () => TriggerAction(_onNewTournament));

                AddNavButton(
                    parent, "PodiumLobbyBtn", new Vector2(0f, 20f), new Vector2(290f, 56f),
                    CartoonUITheme.ArcadeBlue, LocalizationManager.TranslateText("BACK TO LOBBY"), CartoonUITheme.InkNavy,
                    () => TriggerAction(_onBackToLobby));

                AddNavButton(
                    parent, "PodiumMainMenuBtn", new Vector2(320f, 20f), new Vector2(270f, 56f),
                    CartoonUITheme.CoralRed, LocalizationManager.TranslateText("MAIN MENU"), Color.white,
                    () => TriggerAction(_onMainMenu));
            }

            RefreshButtonSelectionVisuals();
        }

        private void AddNavButton(
            Transform parent, string name, Vector2 pos, Vector2 size, Color bgCol,
            string label, Color textCol, Action onClick)
        {
            Button btn = CartoonUITheme.CreateComicButton(
                name, parent,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                pos, size, bgCol, label, 22f, textCol,
                () => onClick?.Invoke(),
                out Image bg, out TextMeshProUGUI txt, pill: true, shadowY: -5f);
            if (txt != null)
            {
                txt.enableWordWrapping = false;
                txt.enableAutoSizing = true;
                txt.fontSizeMin = 15f;
                txt.fontSizeMax = 22f;
            }
            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            _navButtons.Add(btn);
            _navButtonBgs.Add(bg);
            _navBaseColors.Add(bgCol);
        }

        private void RefreshButtonSelectionVisuals()
        {
            for (int i = 0; i < _navButtons.Count; i++)
            {
                bool sel = i == _selectedBtnIdx;
                if (_navButtonBgs[i] != null)
                {
                    _navButtonBgs[i].color = sel
                        ? Color.Lerp(_navBaseColors[i], Color.white, 0.16f)
                        : _navBaseColors[i];
                    Transform b = _navButtonBgs[i].transform.Find("MB_ComicBorder");
                    if (b != null)
                    {
                        Image bImg = b.GetComponent<Image>();
                        if (bImg != null)
                            bImg.color = sel ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                    _navButtonBgs[i].transform.localScale = Vector3.one * (sel ? 1.05f : 1.0f);
                }
            }
        }

        private void TriggerAction(Action action)
        {
            if (_actionTriggered) return;
            _actionTriggered = true;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            action?.Invoke();
        }

        private void Update()
        {
            if (!_initialized) return;

            if (!_didSecondSuppressPass)
            {
                _didSecondSuppressPass = true;
                SuppressGameplayOverlays();
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _elapsed += dt;

            // Smooth intro fade-in & camera sweep settling on all 4 cars + Golden Cup
            if (_uiCg != null)
                _uiCg.alpha = Mathf.Clamp01(_elapsed / 0.35f);

            if (_podiumCamera != null)
            {
                float introT = Mathf.Clamp01(_elapsed / 1.0f);
                float ease = 1f - Mathf.Pow(1f - introT, 3f);
                float swayX = Mathf.Sin(_elapsed * 0.55f) * 0.65f * ease;
                float swayY = Mathf.Sin(_elapsed * 0.85f) * 0.14f * ease;
                Vector3 startCam = new Vector3(1.1f, 3.2f, -24.5f);
                Vector3 heroCam = new Vector3(1.1f + swayX, 5.15f + swayY, -19.2f);
                _podiumCamera.transform.localPosition = Vector3.Lerp(startCam, heroCam, ease);
                _podiumCamera.transform.LookAt(StageOrigin + new Vector3(1.1f, 2.35f, 0.2f), Vector3.up);
            }

            // Sculpted Golden Cup triumphant descent + hover + spin + orbiting stars (100% visible below Top Banner & above 1st Car!)
            if (_goldenCupRoot != null)
            {
                float dropT = Mathf.Clamp01(_elapsed / 0.85f);
                float dropEase = 1f - Mathf.Pow(1f - dropT, 3f);
                float targetY = 3.00f + 3.05f;
                float hover = Mathf.Sin(_elapsed * 2.8f) * 0.11f * dropEase;
                _goldenCupRoot.localPosition = new Vector3(-1.3f, Mathf.Lerp(targetY + 4.2f, targetY, dropEase) + hover, -0.35f);
                _goldenCupRoot.localRotation = Quaternion.Euler(0f, _elapsed * 52f, Mathf.Sin(_elapsed * 2.1f) * 4.5f);
            }

            if (_cupHaloRing != null)
                _cupHaloRing.Rotate(Vector3.up, -85f * dt, Space.Self);

            for (int k = 0; k < _cupOrbitStars.Count; k++)
            {
                if (_cupOrbitStars[k] != null)
                    _cupOrbitStars[k].Rotate(new Vector3(70f, 110f, 50f) * dt, Space.Self);
            }

            // Lively car animations: 1st hops joyfully, 2nd & 3rd bounce happily, 4th sulks off-podium!
            for (int i = 0; i < _carVisualRoots.Length; i++)
            {
                Transform car = _carVisualRoots[i];
                if (car == null) continue;
                if (i == 0)
                {
                    float hop = Mathf.Abs(Mathf.Sin(_elapsed * 4.4f)) * 0.26f;
                    float tilt = Mathf.Sin(_elapsed * 4.4f) * 4.5f;
                    car.localPosition = _carBaseLocalPos[i] + new Vector3(0f, hop, 0f);
                    car.localRotation = _carBaseLocalRot[i] * Quaternion.Euler(0f, 0f, tilt);
                }
                else if (i == 1 || i == 2)
                {
                    float bob = Mathf.Abs(Mathf.Sin(_elapsed * 3.1f + i * 1.1f)) * 0.11f;
                    car.localPosition = _carBaseLocalPos[i] + new Vector3(0f, bob, 0f);
                }
                else
                {
                    // 4th place off-podium sulking droop
                    float sigh = Mathf.Sin(_elapsed * 1.6f) * 2.2f;
                    car.localPosition = _carBaseLocalPos[i];
                    car.localRotation = _carBaseLocalRot[i] * Quaternion.Euler(sigh, 0f, 0f);
                }
            }

            // 4th-place cartoon defeat smoke puffs rising slowly from its hood
            for (int i = 0; i < _fourthSmokePuffs.Count; i++)
            {
                SmokePuffPiece p = _fourthSmokePuffs[i];
                if (p.Tr == null) continue;
                p.Age += dt;
                if (p.Age >= p.Life) p.Age -= p.Life;
                float u = Mathf.Clamp01(p.Age / p.Life);
                p.Tr.localPosition = p.Drift * u;
                float sc = Mathf.Sin(u * Mathf.PI) * 0.34f;
                p.Tr.localScale = Vector3.one * Mathf.Max(0.01f, sc);
                _fourthSmokePuffs[i] = p;
            }

            // Sunburst rotation + falling confetti
            if (_sunburstRt != null)
                _sunburstRt.Rotate(0f, 0f, -26f * dt);

            for (int i = 0; i < _confetti.Count; i++)
            {
                ConfettiPiece c = _confetti[i];
                if (c.Rt == null) continue;
                c.Pos += c.Vel * dt;
                c.Pos.x += Mathf.Sin(_elapsed * 2.6f + c.Phase) * 26f * dt;
                if (c.Pos.y < -590f)
                {
                    c.Pos.y = 590f;
                    c.Pos.x = ((c.Pos.x + 1350f) % 1900f) - 950f;
                }
                c.Rt.anchoredPosition = c.Pos;
                c.Rt.Rotate(0f, 0f, c.Spin * dt);
                _confetti[i] = c;
            }

            HandleNavigationInput();
        }

        private void HandleNavigationInput()
        {
            if (_actionTriggered || _navButtons.Count == 0 || Time.unscaledTime < _inputUnlockTime)
                return;

            var kb = UnityEngine.InputSystem.Keyboard.current;
            var pads = UnityEngine.InputSystem.Gamepad.all;

            bool leftHeld = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)
                || (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed));
            bool rightHeld = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)
                || (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed));
            bool acceptHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space)
                || (kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed));
            bool declineHeld = Input.GetKey(KeyCode.Escape)
                || (kb != null && kb.escapeKey.isPressed);

            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                Vector2 ls = g.leftStick.ReadValue();
                if (g.dpad.left.isPressed || ls.x < -0.55f) leftHeld = true;
                if (g.dpad.right.isPressed || ls.x > 0.55f) rightHeld = true;
                if (g.buttonSouth.isPressed) acceptHeld = true;
                if (g.buttonEast.isPressed) declineHeld = true;
            }

            bool leftPressed = leftHeld && !_prevLeft;
            bool rightPressed = rightHeld && !_prevRight;
            bool acceptPressed = acceptHeld && !_prevAccept;
            bool declinePressed = declineHeld && !_prevDecline;

            _prevLeft = leftHeld;
            _prevRight = rightHeld;
            _prevAccept = acceptHeld;
            _prevDecline = declineHeld;

            if (leftPressed && _navButtons.Count > 1)
            {
                _selectedBtnIdx = (_selectedBtnIdx - 1 + _navButtons.Count) % _navButtons.Count;
                RefreshButtonSelectionVisuals();
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            }
            else if (rightPressed && _navButtons.Count > 1)
            {
                _selectedBtnIdx = (_selectedBtnIdx + 1) % _navButtons.Count;
                RefreshButtonSelectionVisuals();
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            }
            else if (acceptPressed)
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                _navButtons[_selectedBtnIdx].onClick.Invoke();
            }
            else if (declinePressed)
            {
                TriggerAction(_onMainMenu);
            }
        }

        private void OnDestroy()
        {
            if (!_skipRestoreOnDestroy)
                RestoreGameplayOverlays();

            if (_canvasObj != null) Destroy(_canvasObj);
            if (_stageRoot != null) Destroy(_stageRoot);

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();

            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                if (_ownedMeshes[i] != null) Destroy(_ownedMeshes[i]);
            }
            _ownedMeshes.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                if (_ownedTextures[i] != null) Destroy(_ownedTextures[i]);
            }
            _ownedTextures.Clear();
        }
    }
}
