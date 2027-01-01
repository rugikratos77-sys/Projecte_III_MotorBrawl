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
    /// F-173 / F-176: Mario Kart 64-inspired animated 3D Grand Prix Cup Podium Ceremony.
    /// - Uses pristine factory Vehicle Set 1 prefab visuals (so wheels NEVER detach or copy crashed suspension poses!).
    /// - Act 1 (0.0-2.2s): Smooth fade-in; 1st, 2nd & 3rd drive onto their platforms and the 3 podium pillars rise in fanfare!
    /// - Act 2 (2.2-3.7s): 4th Place drives in late from off-screen, skids to a comedic halt OFF the podium on ground level with hood smoke!
    /// - Act 3 (3.7-5.4s): Sweeping camera zoom onto 1st Place as the sculpted 3D Golden Cup descends + 3D sky fireworks & confetti erupt!
    /// - Act 4 (5.4s+): Wide hero shot showing 1st+Cup, 2nd, 3rd on podium and 4th off podium, with Final Points Strip & Action Bar!
    /// - Zero leaked GPU assets: every owned Material, Mesh, Texture2D, and GameObject is destroyed in OnDestroy().
    /// </summary>
    public sealed class TournamentPodiumCeremony : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, 340f, 0f);

        public const float Act1PodiumRiseEnd = 2.20f;
        public const float Act2FourthGagEnd = 3.70f;
        public const float Act3CupRevealEnd = 5.40f;
        public const float Act4HeroSettledTime = 6.10f;

        private static readonly Vector3[] PodiumStepCenters =
        {
            new Vector3(-1.3f, 0f, 0f), // 1ST (Center Gold)
            new Vector3(-6.0f, 0f, 0f), // 2ND (Left Silver)
            new Vector3(+3.4f, 0f, 0f), // 3RD (Right Bronze)
        };
        private static readonly float[] PodiumTargetHeights = { 3.00f, 2.00f, 1.15f };
        private static readonly Vector3 FourthGroundPos = new Vector3(8.65f, 0f, 0.70f);

        private TournamentStandingEntry[] _standings;
        private Action _onNewTournament;
        private Action _onBackToLobby;
        private Action _onMainMenu;
        private bool _isOnlineClient;

        private GameObject _stageRoot;
        private Camera _podiumCamera;
        private GameObject _canvasObj;
        private Image _fadeCurtain;
        private CanvasGroup _topBannerCg;
        private CanvasGroup _bottomUiCg;
        private RectTransform _bottomStripRt;
        private RectTransform _bottomButtonsRt;

        private Transform _goldenCupRoot;
        private Transform _cupHaloRing;
        private readonly List<Transform> _cupOrbitStars = new List<Transform>();

        private readonly GameObject[] _podiumStepObjs = new GameObject[3];
        private readonly Transform[] _carVisualRoots = new Transform[4];
        private readonly List<Transform>[] _carWheelSpinners = new List<Transform>[4];
        private readonly Transform[] _carNameBadges = new Transform[4];
        private GameObject _fourthOffPodiumPad;
        private Transform _fourthFloorPlaqueRt;

        private RectTransform _sunburstRt;
        private RectTransform _championBannerRt;
        private readonly List<ConfettiPiece> _confetti = new List<ConfettiPiece>();
        private readonly List<SmokePuffPiece> _fourthSmokePuffs = new List<SmokePuffPiece>();
        private readonly List<FireworkBurst> _fireworks = new List<FireworkBurst>();
        private Transform _fourthSmokeEmitter;
        private AudioSource _ceremonyAudio;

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
        private bool _skipRestoreOnDestroy;
        private bool _didSecondSuppressPass;
        private bool _playedRiseChime3, _playedRiseChime2, _playedRiseChime1;
        private bool _playedFourthBonkSfx;
        private bool _playedCupFanfare;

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

        private sealed class FireworkBurst
        {
            public Transform Root;
            public Transform[] Sparks;
            public Vector3[] Dirs;
            public Vector3 Center;
            public float CyclePeriod;
            public float PhaseOffset;
        }

        public Camera PodiumCamera => _podiumCamera;
        public GameObject StageRoot => _stageRoot;
        public Transform GoldenCupTransform => _goldenCupRoot;
        public GameObject[] PodiumStepObjects => _podiumStepObjs;
        public GameObject FourthOffPodiumPad => _fourthOffPodiumPad;
        public Transform[] CarVisualRoots => _carVisualRoots;
        public TournamentStandingEntry[] Standings => _standings;
        public bool IsCeremonyIntroComplete => _elapsed >= Act4HeroSettledTime;

        public void SuppressRestoreOnDestroy()
        {
            _skipRestoreOnDestroy = true;
        }

        public void SkipCeremonyIntro()
        {
            if (!_initialized) return;
            _elapsed = Act4HeroSettledTime + 0.15f;
            _playedRiseChime3 = _playedRiseChime2 = _playedRiseChime1 = true;
            _playedFourthBonkSfx = true;
            EvaluateCeremony(_elapsed, 0.016f, playAudio: false);
        }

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

            _ceremonyAudio = gameObject.AddComponent<AudioSource>();
            AudioManager.ConfigureExternalSfxSource(_ceremonyAudio, 0.24f);
            _ceremonyAudio.ignoreListenerPause = true;

            // F-178: Switch cleanly from the previous gameplay track to our dedicated celebratory PSX '98 Grand Prix Cup Finale OST!
            GameObject bgSong = GameObject.Find("BGSong");
            if (bgSong != null) bgSong.SetActive(false);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_OST("PodiumMusic_OST");

            SuppressGameplayOverlays();
            Build3DPodiumStage();
            BuildCeremonyOverlayUI();
            _initialized = true;
            EvaluateCeremony(0f, 0f, playAudio: false);
        }

        private void PlayCeremonyClip(AudioClip clip, float volume = 0.68f, float pitch = 1f)
        {
            if (clip == null || _ceremonyAudio == null) return;
            _ceremonyAudio.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            _ceremonyAudio.PlayOneShot(clip, volume);
        }

        private void SuppressGameplayOverlays()
        {
            Canvas[] allCanvases = FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas c = allCanvases[i];
                if (c == null || c.gameObject == _canvasObj) continue;
                string n = c.gameObject.name;
                if (n.IndexOf("Chat", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("RetroCrt", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("TransitionFade", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (c.enabled)
                {
                    c.enabled = false;
                    if (!_hiddenSceneCanvases.Contains(c))
                        _hiddenSceneCanvases.Add(c);
                }
            }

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
            Color bottom = new Color(0.98f, 0.62f, 0.28f, 1f);
            Color mid = new Color(0.28f, 0.36f, 0.78f, 1f);
            Color top = new Color(0.08f, 0.05f, 0.24f, 1f);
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

            GameObject camObj = new GameObject("TournamentPodiumCamera");
            camObj.transform.SetParent(_stageRoot.transform, false);
            camObj.transform.localPosition = new Vector3(-6.5f, 4.2f, -15.5f);
            camObj.transform.LookAt(StageOrigin + new Vector3(-1.3f, 2.2f, 0f), Vector3.up);
            _podiumCamera = camObj.AddComponent<Camera>();
            _podiumCamera.depth = 50f;
            _podiumCamera.fieldOfView = 38f;
            _podiumCamera.nearClipPlane = 0.25f;
            _podiumCamera.farClipPlane = 180f;
            _podiumCamera.clearFlags = CameraClearFlags.SolidColor;
            _podiumCamera.backgroundColor = new Color(0.11f, 0.14f, 0.34f, 1f);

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

            Texture2D skyTex = CreateSkyGradientTexture();
            Material skyMat = CreateOwnedMaterial(Color.white, unlit: true, mainTex: skyTex);
            CreateBox(_stageRoot.transform, "SkyBackdrop", new Vector3(1.1f, 12f, 24f), new Vector3(68f, 38f, 0.2f), skyMat);

            Texture2D floorChecker = CreateCheckerTexture(
                new Color(0.24f, 0.26f, 0.34f, 1f),
                new Color(0.32f, 0.35f, 0.44f, 1f),
                12);
            Material floorMat = CreateLitMaterial(Color.white, smoothness: 0.28f, metallic: 0.05f, mainTex: floorChecker);
            floorMat.mainTextureScale = new Vector2(5f, 3f);
            CreateBox(_stageRoot.transform, "StageFloor", new Vector3(1.1f, -0.35f, -0.5f), new Vector3(36f, 0.7f, 26f), floorMat);

            Material goldTrimMat = CreateLitMaterial(new Color(1.00f, 0.82f, 0.14f, 1f), smoothness: 0.72f, metallic: 0.55f);
            // F-257: Use crisp URP/Lit (zero PS1 vertex crush/jitter) + clear raised Y clearance for carpets -> ZERO red floor Z-fighting!
            Material redCarpetMat = CreateLitMaterial(new Color(0.86f, 0.12f, 0.20f, 1f), smoothness: 0.18f, metallic: 0.0f);
            Material navyTrimMat = CreateLitMaterial(new Color(0.14f, 0.12f, 0.32f, 1f), smoothness: 0.25f, metallic: 0.05f);

            CreateBox(_stageRoot.transform, "FrontCarpet", new Vector3(-1.3f, 0.055f, -4.4f), new Vector3(14.8f, 0.09f, 3.6f), redCarpetMat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CreateBox(_stageRoot.transform, "FrontCarpetTrimN", new Vector3(-1.3f, 0.075f, -2.62f), new Vector3(14.9f, 0.07f, 0.14f), goldTrimMat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CreateBox(_stageRoot.transform, "FrontCarpetTrimS", new Vector3(-1.3f, 0.075f, -6.18f), new Vector3(14.9f, 0.07f, 0.14f), goldTrimMat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CreateBox(_stageRoot.transform, "StageFrontTrim", new Vector3(1.1f, -0.02f, -13.4f), new Vector3(36.2f, 0.25f, 0.45f), goldTrimMat);

            BuildGrandPrixArch(_stageRoot.transform, goldTrimMat, navyTrimMat);
            BuildSkyFireworks(_stageRoot.transform);

            Material goldStepMat   = CreateOwnedMaterial(new Color(1.00f, 0.81f, 0.16f, 1f), smoothness: 0.82f, metallic: 0.55f);
            Material silverStepMat = CreateOwnedMaterial(new Color(0.80f, 0.85f, 0.93f, 1f), smoothness: 0.76f, metallic: 0.45f);
            Material bronzeStepMat = CreateOwnedMaterial(new Color(0.84f, 0.49f, 0.22f, 1f), smoothness: 0.72f, metallic: 0.40f);
            Material whiteTrimMat  = CreateOwnedMaterial(new Color(0.98f, 0.96f, 0.86f, 1f), smoothness: 0.45f, outlinePixels: 1.4f);
            Material fourthPadMat  = CreateLitMaterial(new Color(0.16f, 0.17f, 0.23f, 1f), smoothness: 0.12f, metallic: 0.0f);

            float[] stepWidths = { 4.55f, 4.35f, 4.35f };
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
                float h = PodiumTargetHeights[r];
                float w = stepWidths[r];
                GameObject stepRoot = new GameObject($"PodiumStep_{r + 1}");
                stepRoot.transform.SetParent(_stageRoot.transform, false);
                // Starts sunk below floor and rises smoothly during Act 1!
                stepRoot.transform.localPosition = new Vector3(PodiumStepCenters[r].x, -h + 0.12f, PodiumStepCenters[r].z);
                _podiumStepObjs[r] = stepRoot;

                CreateBox(stepRoot.transform, "Pillar", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, 4.5f), stepMats[r]);
                CreateBox(stepRoot.transform, "TopLip", new Vector3(0f, h - 0.10f, 0f), new Vector3(w + 0.24f, 0.20f, 4.74f), whiteTrimMat);
                CreateBox(stepRoot.transform, "TopCarpet", new Vector3(0f, h + 0.045f, 0f), new Vector3(w - 0.18f, 0.07f, 4.32f), r == 0 ? redCarpetMat : navyTrimMat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                CreateBox(stepRoot.transform, "BasePlinth", new Vector3(0f, 0.12f, 0f), new Vector3(w + 0.20f, 0.24f, 4.70f), navyTrimMat);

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
            fourthSpot.transform.localPosition = FourthGroundPos;
            _fourthOffPodiumPad = fourthSpot;

            CreateBox(fourthSpot.transform, "GroundMat", new Vector3(0f, 0.015f, 0f), new Vector3(4.1f, 0.03f, 4.3f), fourthPadMat);
            string fourthOrd = LocalizationManager.Get("word.ord_4", "4TH");
            GameObject fourthPlaque = CreateWorldPlaque(
                fourthSpot.transform,
                "FloorPlaque_4th",
                new Vector3(0f, 0.06f, -2.55f),
                Quaternion.Euler(65f, 0f, 0f),
                fourthOrd,
                9.5f,
                CartoonUITheme.SoftSlate);
            _fourthFloorPlaqueRt = fourthPlaque.transform;

            SpawnPodiumCars();

            // Sculpted 3D Golden Grand Prix Cup (descends dramatically in Act 3 above 1st Place!)
            BuildSculptedGoldenCup(_stageRoot.transform, new Vector3(PodiumStepCenters[0].x, PodiumTargetHeights[0] + 10.5f, -0.35f));
        }

        private void BuildGrandPrixArch(Transform parent, Material goldMat, Material navyMat)
        {
            GameObject arch = new GameObject("GrandPrixArch");
            arch.transform.SetParent(parent, false);
            arch.transform.localPosition = new Vector3(-1.3f, 0f, 5.4f);

            Texture2D bannerChecker = CreateCheckerTexture(Color.white, new Color(0.06f, 0.06f, 0.11f, 1f), 4);
            Material bannerMat = CreateOwnedMaterial(Color.white, unlit: true, mainTex: bannerChecker);
            bannerMat.mainTextureScale = new Vector2(4f, 1f);

            CreateBox(arch.transform, "LeftPillar", new Vector3(-8.4f, 4.9f, 0f), new Vector3(1.1f, 9.8f, 1.1f), navyMat);
            CreateBox(arch.transform, "RightPillar", new Vector3(+8.4f, 4.9f, 0f), new Vector3(1.1f, 9.8f, 1.1f), navyMat);
            CreateBox(arch.transform, "LeftCap", new Vector3(-8.4f, 10.0f, 0f), new Vector3(1.5f, 0.5f, 1.5f), goldMat);
            CreateBox(arch.transform, "RightCap", new Vector3(+8.4f, 10.0f, 0f), new Vector3(1.5f, 0.5f, 1.5f), goldMat);

            CreateBox(arch.transform, "CrossbarFrame", new Vector3(0f, 9.5f, 0f), new Vector3(18.0f, 1.75f, 0.9f), goldMat);
            CreateBox(arch.transform, "CheckeredBanner", new Vector3(0f, 9.5f, -0.48f), new Vector3(16.6f, 1.25f, 0.12f), bannerMat);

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

        private void BuildSkyFireworks(Transform parent)
        {
            Color[] burstColors =
            {
                CartoonUITheme.SunGold,
                CartoonUITheme.CoralRed,
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.Emerald,
                CartoonUITheme.RoyalPurple
            };
            Vector3[] centers =
            {
                new Vector3(-9.8f, 9.6f, 10.5f),
                new Vector3(+9.4f, 9.8f, 10.8f),
                new Vector3(-4.2f, 11.4f, 11.2f),
                new Vector3(+4.2f, 11.0f, 11.0f),
                new Vector3(+12.4f, 8.2f, 10.2f),
            };

            var rng = new System.Random(19961214);
            for (int b = 0; b < centers.Length; b++)
            {
                Material sparkMat = CreateOwnedMaterial(burstColors[b % burstColors.Length], unlit: true);
                GameObject root = new GameObject($"FireworkBurst_{b}");
                root.transform.SetParent(parent, false);
                root.transform.localPosition = centers[b];

                const int sparkCount = 16;
                Transform[] sparks = new Transform[sparkCount];
                Vector3[] dirs = new Vector3[sparkCount];
                for (int s = 0; s < sparkCount; s++)
                {
                    float az = (s / (float)sparkCount) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.25f;
                    float el = (float)(rng.NextDouble() * 1.15 - 0.35);
                    dirs[s] = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el)).normalized
                        * (2.4f + (float)rng.NextDouble() * 1.5f);
                    GameObject sp = CreateBox(root.transform, $"Spark_{s}", Vector3.zero, Vector3.one * 0.45f, sparkMat, Quaternion.Euler(45f, s * 25f, 45f));
                    sp.transform.localScale = Vector3.zero;
                    sparks[s] = sp.transform;
                }

                _fireworks.Add(new FireworkBurst
                {
                    Root = root.transform,
                    Sparks = sparks,
                    Dirs = dirs,
                    Center = centers[b],
                    CyclePeriod = 1.95f + b * 0.22f,
                    PhaseOffset = b * 0.45f
                });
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

            CreateCylinder(cupRoot.transform, "CupPedestal", new Vector3(0f, -0.92f, 0f), new Vector3(1.36f, 0.16f, 1.36f), darkBase);
            CreateCylinder(cupRoot.transform, "CupPedestalGoldBand", new Vector3(0f, -0.80f, 0f), new Vector3(1.24f, 0.05f, 1.24f), warmGold);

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

            GameObject crest = new GameObject("CupFrontStar");
            crest.transform.SetParent(cupRoot.transform, false);
            crest.transform.localPosition = new Vector3(0f, 0.74f, -0.84f);
            CreateBox(crest.transform, "StarA", Vector3.zero, new Vector3(0.36f, 0.36f, 0.10f), glowStarMat, Quaternion.Euler(0f, 0f, 0f));
            CreateBox(crest.transform, "StarB", Vector3.zero, new Vector3(0.36f, 0.36f, 0.10f), glowStarMat, Quaternion.Euler(0f, 0f, 45f));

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

            int botCenter = rings * vertsPerRing;
            verts[botCenter] = new Vector3(0f, profile[0].y, 0f);
            uvs[botCenter] = new Vector2(0.5f, 0f);
            for (int s = 0; s < segments; s++)
            {
                tris.Add(botCenter);
                tris.Add(s);
                tris.Add(s + 1);
            }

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

        private void SpawnPodiumCars()
        {
            // F-176: Load the pristine factory Vehicle Set 1 prefab so EVERY car on the podium has
            // factory-aligned wheels inside its wheel arches (never copying crashed/detached runtime wheel poses!).
            GameObject pristineVehiclePrefab = Resources.Load<GameObject>("Prefabs/Player/Vehicle Set 1");

            int count = Mathf.Min(4, _standings.Length);
            for (int i = 0; i < count; i++)
            {
                TournamentStandingEntry entry = _standings[i];
                bool isOffPodium = entry.IsOffPodium || i >= 3;

                GameObject carSlot = new GameObject($"PodiumCar_Rank{entry.Rank}_Slot{entry.SlotIndex}");
                carSlot.transform.SetParent(_stageRoot.transform, false);
                carSlot.transform.localPosition = Vector3.zero;
                carSlot.transform.localRotation = Quaternion.identity;

                _carWheelSpinners[i] = new List<Transform>(4);

                bool builtFactory = TryBuildPristinePrefabCarVisual(carSlot.transform, pristineVehiclePrefab, entry, _carWheelSpinners[i]);
                if (!builtFactory)
                {
                    BuildFallbackKartVisual(carSlot.transform, entry, _carWheelSpinners[i]);
                }

                _carVisualRoots[i] = carSlot.transform;

                // World-space player name badge placed cleanly right above any equipped 3D hat (zero hat/windshield overlap!)
                if (i >= 1)
                {
                    float badgeY = entry.Hat != HatId.None ? 3.35f : 2.65f;
                    GameObject badge = CreateWorldPlaque(
                        carSlot.transform,
                        $"CarNameBadge_{i}",
                        new Vector3(0f, badgeY, 0f),
                        Quaternion.identity,
                        entry.DisplayName,
                        7.2f,
                        OnlineCarColorUtility.GetSwatchColor(entry.ColorIndex));
                    _carNameBadges[i] = badge.transform;
                }

                // 4th place sulking defeat smoke puff emitter rising directly out of the front engine hood (-Z)!
                if (isOffPodium)
                {
                    GameObject emitter = new GameObject("FourthDefeatSmokeEmitter");
                    emitter.transform.SetParent(carSlot.transform, false);
                    emitter.transform.localPosition = new Vector3(0f, 1.15f, -1.25f);
                    _fourthSmokeEmitter = emitter.transform;
                    SpawnFourthSmokePuffs();
                }
            }
        }

        private bool TryBuildPristinePrefabCarVisual(
            Transform targetParent,
            GameObject vehiclePrefab,
            TournamentStandingEntry entry,
            List<Transform> wheelSpinnersOut)
        {
            if (vehiclePrefab == null) return false;

            // Instantiate the pristine prefab at origin so chassis + wheels share exact factory alignment!
            GameObject prefabInst = Instantiate(vehiclePrefab);
            prefabInst.SetActive(false);

            Transform logicChild = prefabInst.transform.Find("VehicleLogic1");
            Transform srcChasis = logicChild != null ? logicChild.Find("vehicleChasis") : null;
            Transform srcWheels = prefabInst.transform.Find("Wheels Models");
            if (srcChasis == null)
            {
                Destroy(prefabInst);
                return false;
            }

            // Parent both vehicleChasis AND Wheels Models under a clean visual root at identity
            GameObject visualRoot = new GameObject("FactoryCarVisual");
            visualRoot.transform.SetParent(targetParent, false);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;

            // Preserve exact factory local offset relative to prefab root!
            Vector3 chasisPos = prefabInst.transform.InverseTransformPoint(srcChasis.position);
            Quaternion chasisRot = Quaternion.Inverse(prefabInst.transform.rotation) * srcChasis.rotation;
            Vector3 chasisScale = srcChasis.lossyScale;

            srcChasis.SetParent(visualRoot.transform, false);
            srcChasis.localPosition = chasisPos;
            srcChasis.localRotation = chasisRot;
            srcChasis.localScale = chasisScale;
            srcChasis.name = "vehicleChasis";
            StripRuntimeComponents(srcChasis.gameObject);

            Transform roofTxt = srcChasis.Find("PlayerNumText");
            if (roofTxt != null) roofTxt.gameObject.SetActive(false);

            if (srcWheels != null)
            {
                Vector3 wheelsPos = prefabInst.transform.InverseTransformPoint(srcWheels.position);
                Quaternion wheelsRot = Quaternion.Inverse(prefabInst.transform.rotation) * srcWheels.rotation;
                Vector3 wheelsScale = srcWheels.lossyScale;

                srcWheels.SetParent(visualRoot.transform, false);
                srcWheels.localPosition = wheelsPos;
                srcWheels.localRotation = wheelsRot;
                srcWheels.localScale = wheelsScale;
                srcWheels.name = "wheelsModels";
                StripRuntimeComponents(srcWheels.gameObject);

                Transform wheelsGroup = srcWheels.childCount > 0 ? srcWheels.GetChild(0) : srcWheels;
                for (int w = 0; w < wheelsGroup.childCount; w++)
                {
                    Transform wt = wheelsGroup.GetChild(w);
                    if (wt != null) wheelSpinnersOut.Add(wt);
                }
            }

            // Destroy leftover VehicleLogic1 / Colliders / Particle systems from temporary prefab wrapper
            Destroy(prefabInst);

            // Apply exact player paint material
            Material paintMat = OnlineCarColorUtility.GetDisplayMaterial(entry.ColorIndex, applyToonIfEnabled: true);
            if (paintMat != null && srcChasis.childCount > 0)
            {
                MeshRenderer bodyMr = srcChasis.GetChild(0).GetComponent<MeshRenderer>();
                if (bodyMr != null) bodyMr.sharedMaterial = paintMat;
            }

            // Center horizontally & rest tire bottoms flush at y = 0 inside targetParent!
            Renderer[] rends = visualRoot.GetComponentsInChildren<Renderer>(true);
            Bounds combined = default;
            bool hasBounds = false;
            for (int r = 0; r < rends.Length; r++)
            {
                if (rends[r] == null || !rends[r].enabled) continue;
                if (!hasBounds)
                {
                    combined = rends[r].bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(rends[r].bounds);
                }
            }

            if (hasBounds)
            {
                float maxSpan = Mathf.Max(combined.size.x, combined.size.z);
                float targetScale = maxSpan > 0.25f ? Mathf.Clamp(3.15f / maxSpan, 0.45f, 1.35f) : 0.85f;
                Vector3 localBottomCenter = targetParent.InverseTransformPoint(new Vector3(combined.center.x, combined.min.y, combined.center.z));
                visualRoot.transform.localPosition = -localBottomCenter * targetScale;
                visualRoot.transform.localScale = Vector3.one * targetScale;
            }

            // Mount exact 3D hat cleanly on top of the factory roof!
            if (entry.Hat != HatId.None)
            {
                CarHatAttachment hat = visualRoot.AddComponent<CarHatAttachment>();
                hat.EquipHat(entry.Hat);
            }

            // F-257: Apply each player's full custom Garage loadout (Paint Finish/Skin, 3D Wheel Rims, 3D Spoiler,
            // Exhaust Trail & Underbody Neon) onto the 3D Tournament Podium cars!
            int slotIdx = Mathf.Clamp(entry.SlotIndex, 0, 3);
            TrailId trail = TrailId.None;
            UnderglowId glow = UnderglowId.None;
            PaintFinishId paint = PaintFinishId.Standard;
            WheelStyleId wheels = WheelStyleId.Standard;
            SpoilerStyleId spoiler = SpoilerStyleId.None;

            OnlineMultiplayerManager net = OnlineMultiplayerManager.Instance;
            bool isOnline = net != null && net.IsOnlineSessionActive && net.LobbyState != null
                && slotIdx < net.LobbyState.Slots.Length && net.LobbyState.Slots[slotIdx].Occupied;
            if (isOnline)
            {
                var slot = net.LobbyState.Slots[slotIdx];
                trail = slot.Trail;
                glow = slot.Underglow;
                paint = slot.PaintFinish;
                wheels = slot.WheelStyle;
                spoiler = slot.SpoilerStyle;
            }
            else if (!entry.IsCpu || slotIdx == 0)
            {
                var progStore = PlayerProgressionStore.Shared;
                trail = progStore.GetEquippedTrail(slotIdx);
                glow = progStore.GetEquippedUnderglow(slotIdx);
                paint = progStore.GetEquippedPaintFinish(slotIdx);
                wheels = progStore.GetEquippedWheelStyle(slotIdx);
                spoiler = progStore.GetEquippedSpoiler(slotIdx);
            }

            bool hasCustomCosmetic = paint != PaintFinishId.Standard || wheels != WheelStyleId.Standard
                || spoiler != SpoilerStyleId.None || trail != TrailId.None || glow != UnderglowId.None;
            if (hasCustomCosmetic)
            {
                var vis = visualRoot.AddComponent<MotorBrawl.Engagement.CarProgressionVisuals>();
                Color bodyCol = OnlineCarColorUtility.GetSwatchColor(entry.ColorIndex);
                vis.ApplyFullLoadout(trail, glow, paint, wheels, spoiler, bodyCol, isLobbyShowcase: true, explicitColorIndex: entry.ColorIndex);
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

        private void BuildFallbackKartVisual(Transform parent, TournamentStandingEntry entry, List<Transform> wheelSpinnersOut)
        {
            Color bodyCol = OnlineCarColorUtility.GetSwatchColor(entry.ColorIndex);
            Material bodyMat = CreateOwnedMaterial(bodyCol, smoothness: 0.58f);
            Material cabinMat = CreateOwnedMaterial(Color.Lerp(bodyCol, Color.white, 0.35f), smoothness: 0.65f);
            Material tireMat = CreateOwnedMaterial(new Color(0.10f, 0.11f, 0.15f, 1f), smoothness: 0.25f);
            Material lampMat = CreateOwnedMaterial(CartoonUITheme.SunGold, unlit: true);

            GameObject chasis = new GameObject("vehicleChasis");
            chasis.transform.SetParent(parent, false);
            CreateBox(chasis.transform, "Body", new Vector3(0f, 0.68f, 0f), new Vector3(1.85f, 0.72f, 3.15f), bodyMat);
            CreateBox(chasis.transform, "Cabin", new Vector3(0f, 1.24f, +0.18f), new Vector3(1.42f, 0.62f, 1.52f), cabinMat);
            CreateBox(chasis.transform, "HeadlightL", new Vector3(-0.56f, 0.72f, -1.59f), new Vector3(0.36f, 0.22f, 0.08f), lampMat);
            CreateBox(chasis.transform, "HeadlightR", new Vector3(+0.56f, 0.72f, -1.59f), new Vector3(0.36f, 0.22f, 0.08f), lampMat);

            Vector3[] wheelOffsets =
            {
                new Vector3(-1.00f, 0.38f,  0.96f),
                new Vector3(+1.00f, 0.38f,  0.96f),
                new Vector3(-1.00f, 0.38f, -0.96f),
                new Vector3(+1.00f, 0.38f, -0.96f),
            };
            for (int w = 0; w < wheelOffsets.Length; w++)
            {
                GameObject wh = CreateCylinder(parent, $"Wheel_{w}", wheelOffsets[w], new Vector3(0.76f, 0.24f, 0.76f), tireMat, Quaternion.Euler(0f, 0f, 90f));
                wheelSpinnersOut.Add(wh.transform);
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
                puff.transform.localScale = Vector3.zero;
                _fourthSmokePuffs.Add(new SmokePuffPiece
                {
                    Tr = puff.transform,
                    Age = i * 0.32f,
                    Life = 1.9f,
                    Drift = new Vector3(Mathf.Sin(i * 1.9f) * 0.45f, 1.25f, Mathf.Cos(i * 1.5f) * 0.25f)
                });
            }
        }

        private GameObject CreateWorldPlaque(Transform parent, string name, Vector3 localPos, Quaternion localRot, string text, float fontSize, Color color)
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
            tmp.outlineWidth = 0.28f;
            tmp.outlineColor = CartoonUITheme.InkNavy;
            return go;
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

            BuildConfettiShower(_canvasObj.transform);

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
            _topBannerCg = topGroup.AddComponent<CanvasGroup>();
            _topBannerCg.alpha = 0f;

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

            // Bottom group (Final Points Strip + Action Buttons — slides in smoothly during Act 4!)
            GameObject bottomRoot = new GameObject("BottomCeremonyUI", typeof(RectTransform));
            bottomRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform brRt = bottomRoot.GetComponent<RectTransform>();
            brRt.anchorMin = Vector2.zero;
            brRt.anchorMax = Vector2.one;
            brRt.offsetMin = Vector2.zero;
            brRt.offsetMax = Vector2.zero;
            _bottomUiCg = bottomRoot.AddComponent<CanvasGroup>();
            _bottomUiCg.alpha = 0f;

            BuildFinalStandingsStrip(bottomRoot.transform);
            BuildBottomActionBar(bottomRoot.transform);

            // Smooth cinematic fade-in curtain from black (F-176: zero abrupt snap into the podium!)
            GameObject curtain = new GameObject("PodiumFadeCurtain", typeof(RectTransform));
            curtain.transform.SetParent(_canvasObj.transform, false);
            RectTransform ctRt = curtain.GetComponent<RectTransform>();
            ctRt.anchorMin = Vector2.zero;
            ctRt.anchorMax = Vector2.one;
            ctRt.offsetMin = Vector2.zero;
            ctRt.offsetMax = Vector2.zero;
            _fadeCurtain = curtain.AddComponent<Image>();
            _fadeCurtain.color = Color.black;
            _fadeCurtain.raycastTarget = false;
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
            for (int i = 0; i < 36; i++)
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
                rt.localScale = Vector3.zero;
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
            _bottomStripRt = strip.GetComponent<RectTransform>();
            _bottomStripRt.anchorMin = new Vector2(0.5f, 0f);
            _bottomStripRt.anchorMax = new Vector2(0.5f, 0f);
            _bottomStripRt.pivot = new Vector2(0.5f, 0f);
            _bottomStripRt.anchoredPosition = new Vector2(0f, 92f);
            _bottomStripRt.sizeDelta = new Vector2(1580f, 128f);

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

                TextMeshProUGUI nameTxt = CartoonUITheme.CreateComicText(
                    "PlayerName", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(1f, 1f),
                    new Vector2(126f, 0f), new Vector2(-118f, -10f),
                    e.DisplayName, 25f, Color.white, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: true);
                nameTxt.enableWordWrapping = false;
                nameTxt.enableAutoSizing = true;
                nameTxt.fontSizeMin = 15f;
                nameTxt.fontSizeMax = 25f;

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
            GameObject bar = new GameObject("BottomButtonsBar", typeof(RectTransform));
            bar.transform.SetParent(parent, false);
            _bottomButtonsRt = bar.GetComponent<RectTransform>();
            _bottomButtonsRt.anchorMin = new Vector2(0.5f, 0f);
            _bottomButtonsRt.anchorMax = new Vector2(0.5f, 0f);
            _bottomButtonsRt.pivot = new Vector2(0.5f, 0f);
            _bottomButtonsRt.anchoredPosition = new Vector2(0f, 20f);
            _bottomButtonsRt.sizeDelta = new Vector2(1100f, 64f);

            _navButtons.Clear();
            _navButtonBgs.Clear();
            _navBaseColors.Clear();
            _selectedBtnIdx = 0;

            if (_isOnlineClient)
            {
                GameObject waitPill = new GameObject("WaitingForHostPill", typeof(RectTransform));
                waitPill.transform.SetParent(bar.transform, false);
                RectTransform wRt = waitPill.GetComponent<RectTransform>();
                wRt.anchorMin = new Vector2(0.5f, 0f);
                wRt.anchorMax = new Vector2(0.5f, 0f);
                wRt.pivot = new Vector2(0.5f, 0f);
                wRt.anchoredPosition = new Vector2(-150f, 0f);
                wRt.sizeDelta = new Vector2(420f, 54f);
                Image wBg = waitPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                CartoonUITheme.CreateComicText("WaitTxt", waitPill.transform,
                    Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                    LocalizationManager.TranslateText("WAITING FOR HOST..."), 20f, CartoonUITheme.SunGold,
                    TextAlignmentOptions.Center, bold: true, addShadow: false);

                AddNavButton(
                    bar.transform, "PodiumMainMenuBtn", new Vector2(210f, 0f), new Vector2(260f, 54f),
                    CartoonUITheme.CoralRed, LocalizationManager.TranslateText("MAIN MENU"), Color.white,
                    () => TriggerAction(_onMainMenu));
            }
            else
            {
                AddNavButton(
                    bar.transform, "PodiumNewTournamentBtn", new Vector2(-330f, 0f), new Vector2(310f, 56f),
                    CartoonUITheme.Emerald, LocalizationManager.TranslateText("NEW TOURNAMENT"), CartoonUITheme.InkNavy,
                    () => TriggerAction(_onNewTournament));

                AddNavButton(
                    bar.transform, "PodiumLobbyBtn", new Vector2(0f, 0f), new Vector2(290f, 56f),
                    CartoonUITheme.ArcadeBlue, LocalizationManager.TranslateText("BACK TO LOBBY"), CartoonUITheme.InkNavy,
                    () => TriggerAction(_onBackToLobby));

                AddNavButton(
                    bar.transform, "PodiumMainMenuBtn", new Vector2(320f, 0f), new Vector2(270f, 56f),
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

            EvaluateCeremony(_elapsed, dt, playAudio: true);
            HandleNavigationInput();
        }

        private void EvaluateCeremony(float t, float dt, bool playAudio)
        {
            // Smooth black fade-in reveal (0.00 -> 0.45s)
            if (_fadeCurtain != null)
            {
                float fadeA = 1f - Mathf.Clamp01(t / 0.45f);
                _fadeCurtain.color = new Color(0f, 0f, 0f, fadeA);
            }

            // -----------------------------------------------------------------
            // ACT 1 (0.00 - 2.20s): 1st/2nd/3rd cars drive in + hydraulic podium pillars rise!
            // -----------------------------------------------------------------
            float driveU = Mathf.Clamp01(t / 1.15f);
            float driveEase = 1f - Mathf.Pow(1f - driveU, 3f);

            float rise3 = Mathf.Clamp01((t - 1.10f) / 0.50f);
            float rise2 = Mathf.Clamp01((t - 1.32f) / 0.55f);
            float rise1 = Mathf.Clamp01((t - 1.55f) / 0.65f);
            float[] rises = { rise1, rise2, rise3 };

            if (playAudio)
            {
                if (!_playedRiseChime3 && rise3 > 0.02f) { _playedRiseChime3 = true; PlayCeremonyClip(CampaignResultAssets.StarPopClip, 0.55f, 0.90f); }
                if (!_playedRiseChime2 && rise2 > 0.02f) { _playedRiseChime2 = true; PlayCeremonyClip(CampaignResultAssets.StarPopClip, 0.60f, 1.08f); }
                if (!_playedRiseChime1 && rise1 > 0.02f) { _playedRiseChime1 = true; PlayCeremonyClip(CampaignResultAssets.StarPopClip, 0.68f, 1.28f); }
            }

            float[] currentStepTopY = new float[3];
            for (int r = 0; r < 3; r++)
            {
                float u = rises[r];
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float overshoot = u > 0f && u < 1f ? Mathf.Sin(u * Mathf.PI) * 0.14f : 0f;
                float h = PodiumTargetHeights[r];
                float currentTopY = Mathf.Lerp(0.12f, h, ease) + overshoot;
                currentStepTopY[r] = currentTopY;
                if (_podiumStepObjs[r] != null)
                {
                    _podiumStepObjs[r].transform.localPosition = new Vector3(
                        PodiumStepCenters[r].x,
                        currentTopY - h,
                        PodiumStepCenters[r].z);
                }
            }

            // Position & animate 1st, 2nd, 3rd cars driving FORWARD out from under the Checkered Grand Prix Arch
            // onto their rising podiums! Vehicle Set 1 front grille/headlights face local -Z (toward camera at yaw = 0°):
            // 1st faces straight forward (0°), 2nd angles inward from left (-22°), 3rd angles inward from right (+22°).
            float[] targetYaws = { 0f, -22f, +22f };
            for (int i = 0; i < 3; i++)
            {
                Transform car = _carVisualRoots[i];
                if (car == null) continue;

                float startZ = +7.2f;
                float curZ = Mathf.Lerp(startZ, PodiumStepCenters[i].z, driveEase);
                // Smoothly turn into hero 3/4 showcase stance as the car rolls onto its podium pad!
                float spinU = Mathf.Clamp01((t - 0.65f) / 0.50f);
                float spinEase = spinU * spinU * (3f - 2f * spinU);
                float curYaw = Mathf.Lerp(0f, targetYaws[i], spinEase);

                float celebrationY = 0f;
                float celebrationRoll = 0f;
                if (t > Act1PodiumRiseEnd)
                {
                    float celT = t - Act1PodiumRiseEnd;
                    if (i == 0)
                    {
                        float hopAmp = t >= Act2FourthGagEnd ? 0.28f : 0.14f;
                        celebrationY = Mathf.Abs(Mathf.Sin(celT * 4.5f)) * hopAmp;
                        celebrationRoll = Mathf.Sin(celT * 4.5f) * 4.8f;
                    }
                    else
                    {
                        celebrationY = Mathf.Abs(Mathf.Sin(celT * 3.1f + i * 1.1f)) * 0.11f;
                    }
                }

                car.localPosition = new Vector3(PodiumStepCenters[i].x, currentStepTopY[i] + 0.04f + celebrationY, curZ);
                car.localRotation = Quaternion.Euler(0f, curYaw, celebrationRoll);

                // Spin wheels forward (-Z) while driving in!
                if (driveU < 0.98f && _carWheelSpinners[i] != null)
                {
                    float spinDelta = -520f * dt * (1f - driveU * 0.6f);
                    for (int w = 0; w < _carWheelSpinners[i].Count; w++)
                        if (_carWheelSpinners[i][w] != null)
                            _carWheelSpinners[i][w].Rotate(Vector3.right, spinDelta, Space.Self);
                }
            }

            // -----------------------------------------------------------------
            // ACT 2 (2.20 - 3.70s): Iconic Mario Kart 64 4th-Place Late Arrival OFF the Podium!
            // -----------------------------------------------------------------
            Transform car4 = _carVisualRoots[3];
            if (car4 != null)
            {
                float fourthDriveU = Mathf.Clamp01((t - Act1PodiumRiseEnd) / 0.92f);
                float fourthEase = 1f - Mathf.Pow(1f - fourthDriveU, 3f);
                float startX = 21.0f;
                float curX = Mathf.Lerp(startX, FourthGroundPos.x, fourthEase);

                float bonkU = Mathf.Clamp01((t - (Act1PodiumRiseEnd + 0.92f)) / 0.42f);
                float bonkBounce = bonkU > 0f && bonkU < 1f ? Mathf.Sin(bonkU * Mathf.PI) * 0.48f : 0f;
                // Drives left (-X = yaw +90°), then skids to face camera-left (+30°) with drooping front nose (-6.5°)!
                float curYaw = Mathf.Lerp(90f, 30f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (Act1PodiumRiseEnd + 0.72f)) / 0.48f)));
                float droopPitch = Mathf.Lerp(0f, -6.5f, bonkU);
                float droopRoll = Mathf.Lerp(0f, 3.5f, bonkU);
                float sigh = bonkU >= 1f ? Mathf.Sin(t * 1.6f) * 2.0f : 0f;

                if (playAudio && !_playedFourthBonkSfx && fourthDriveU >= 0.96f)
                {
                    _playedFourthBonkSfx = true;
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("Hover_SFX", 0.65f);
                }

                car4.localPosition = new Vector3(curX, 0.04f + bonkBounce, FourthGroundPos.z);
                car4.localRotation = Quaternion.Euler(droopPitch + sigh, curYaw, droopRoll);

                if (fourthDriveU > 0.01f && fourthDriveU < 0.96f && _carWheelSpinners[3] != null)
                {
                    for (int w = 0; w < _carWheelSpinners[3].Count; w++)
                        if (_carWheelSpinners[3][w] != null)
                            _carWheelSpinners[3][w].Rotate(Vector3.right, -560f * dt, Space.Self);
                }

                // 4th floor plaque slams down once 4th place stops off-podium!
                if (_fourthFloorPlaqueRt != null)
                {
                    float plaqueScale = bonkU > 0f ? Mathf.Lerp(0.1f, 1.0f, 1f - Mathf.Pow(1f - bonkU, 3f)) : 0f;
                    _fourthFloorPlaqueRt.localScale = Vector3.one * plaqueScale;
                }

                // Cartoon defeat smoke puffs start rising right after 4th place bonks to a halt!
                bool showSmoke = bonkU >= 0.45f;
                for (int i = 0; i < _fourthSmokePuffs.Count; i++)
                {
                    SmokePuffPiece p = _fourthSmokePuffs[i];
                    if (p.Tr == null) continue;
                    if (!showSmoke)
                    {
                        p.Tr.localScale = Vector3.zero;
                        continue;
                    }
                    p.Age += dt;
                    if (p.Age >= p.Life) p.Age -= p.Life;
                    float u = Mathf.Clamp01(p.Age / p.Life);
                    p.Tr.localPosition = p.Drift * u;
                    float sc = Mathf.Sin(u * Mathf.PI) * 0.34f;
                    p.Tr.localScale = Vector3.one * Mathf.Max(0.01f, sc);
                    _fourthSmokePuffs[i] = p;
                }
            }

            // Keep world-space name badges always cleanly facing the camera!
            if (_podiumCamera != null)
            {
                Quaternion camRot = _podiumCamera.transform.rotation;
                for (int i = 1; i < _carNameBadges.Length; i++)
                {
                    if (_carNameBadges[i] != null)
                        _carNameBadges[i].rotation = camRot;
                }
            }

            // -----------------------------------------------------------------
            // ACT 3 (3.70 - 5.40s): Sculpted Golden Cup Descends + Fanfare + 3D Sky Fireworks + Confetti!
            // -----------------------------------------------------------------
            float cupDropU = Mathf.Clamp01((t - Act2FourthGagEnd) / 1.05f);
            if (playAudio && !_playedCupFanfare && cupDropU > 0.02f)
            {
                _playedCupFanfare = true;
                // F-178: Crisp celebratory shimmer accent that harmonizes cleanly over Psx98_Podium_OST (instead of clashing keys)
                PlayCeremonyClip(CampaignResultAssets.StarPopClip, 0.72f, 1.33f);
            }

            if (_goldenCupRoot != null)
            {
                float dropEase = 1f - Mathf.Pow(1f - cupDropU, 3f);
                float targetY = PodiumTargetHeights[0] + 3.28f;
                float hover = cupDropU >= 1f ? Mathf.Sin((t - Act2FourthGagEnd) * 2.8f) * 0.11f : 0f;
                _goldenCupRoot.localPosition = new Vector3(
                    PodiumStepCenters[0].x,
                    Mathf.Lerp(targetY + 8.5f, targetY, dropEase) + hover,
                    -0.35f);
                _goldenCupRoot.localRotation = Quaternion.Euler(0f, t * 56f, Mathf.Sin(t * 2.1f) * 4.5f);
                _goldenCupRoot.localScale = Vector3.one * (0.84f * Mathf.Clamp01(cupDropU * 2.5f));
            }

            if (_cupHaloRing != null)
                _cupHaloRing.Rotate(Vector3.up, -85f * dt, Space.Self);

            for (int k = 0; k < _cupOrbitStars.Count; k++)
                if (_cupOrbitStars[k] != null)
                    _cupOrbitStars[k].Rotate(new Vector3(70f, 110f, 50f) * dt, Space.Self);

            // 3D Sky Fireworks explode continuously from Act 3 onward!
            bool fireworksActive = t >= Act2FourthGagEnd;
            for (int b = 0; b < _fireworks.Count; b++)
            {
                FireworkBurst fw = _fireworks[b];
                if (!fireworksActive)
                {
                    for (int s = 0; s < fw.Sparks.Length; s++)
                        if (fw.Sparks[s] != null) fw.Sparks[s].localScale = Vector3.zero;
                    continue;
                }

                float localT = ((t - Act2FourthGagEnd) + fw.PhaseOffset) % fw.CyclePeriod;
                float burstU = Mathf.Clamp01(localT / 1.35f);
                float burstEase = 1f - Mathf.Pow(1f - burstU, 2.2f);
                float sparkScale = burstU < 0.80f
                    ? Mathf.Lerp(0.62f, 0.26f, burstU / 0.80f)
                    : Mathf.Lerp(0.26f, 0f, (burstU - 0.80f) / 0.20f);
                float gravityDrop = burstU * burstU * 1.15f;

                for (int s = 0; s < fw.Sparks.Length; s++)
                {
                    Transform sp = fw.Sparks[s];
                    if (sp == null) continue;
                    sp.localPosition = fw.Dirs[s] * burstEase + Vector3.down * gravityDrop;
                    sp.localScale = Vector3.one * Mathf.Max(0f, sparkScale);
                    sp.Rotate(new Vector3(120f, 180f, 90f) * dt, Space.Self);
                }
            }

            // -----------------------------------------------------------------
            // SWEEPING MARIO KART 64 CRANE CAMERA CHOREOGRAPHY ACROSS ACTS 1 -> 4!
            // -----------------------------------------------------------------
            if (_podiumCamera != null)
            {
                Vector3 camPos;
                Vector3 lookTarget;

                Vector3 act1StartPos = new Vector3(-8.5f, 3.6f, -15.0f);
                Vector3 act1EndPos   = new Vector3(-0.6f, 4.6f, -15.8f);
                Vector3 act2Pos      = new Vector3(+7.8f, 3.4f, -12.6f);
                Vector3 act3ZoomPos  = new Vector3(-1.3f, 5.4f, -11.4f);
                Vector3 heroPos      = new Vector3(1.1f, 5.15f, -19.2f);

                Vector3 act1Look     = new Vector3(-1.3f, 2.2f, 0f);
                Vector3 act2Look     = new Vector3(+7.8f, 1.3f, 0.6f);
                Vector3 act3Look     = new Vector3(-1.3f, 4.1f, -0.2f);
                Vector3 heroLook     = new Vector3(1.1f, 2.35f, 0.2f);

                if (t < Act1PodiumRiseEnd)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / Act1PodiumRiseEnd);
                    camPos = Vector3.Lerp(act1StartPos, act1EndPos, u);
                    lookTarget = act1Look;
                }
                else if (t < Act2FourthGagEnd)
                {
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Act1PodiumRiseEnd) / 0.70f));
                    camPos = Vector3.Lerp(act1EndPos, act2Pos, u);
                    lookTarget = Vector3.Lerp(act1Look, act2Look, u);
                }
                else if (t < Act3CupRevealEnd)
                {
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Act2FourthGagEnd) / 0.85f));
                    camPos = Vector3.Lerp(act2Pos, act3ZoomPos, u);
                    lookTarget = Vector3.Lerp(act2Look, act3Look, u);
                }
                else
                {
                    float pullU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Act3CupRevealEnd) / (Act4HeroSettledTime - Act3CupRevealEnd)));
                    float swayX = Mathf.Sin(t * 0.55f) * 0.55f * pullU;
                    float swayY = Mathf.Sin(t * 0.85f) * 0.12f * pullU;
                    camPos = Vector3.Lerp(act3ZoomPos, heroPos + new Vector3(swayX, swayY, 0f), pullU);
                    lookTarget = Vector3.Lerp(act3Look, heroLook, pullU);
                }

                _podiumCamera.transform.localPosition = camPos;
                _podiumCamera.transform.LookAt(StageOrigin + lookTarget, Vector3.up);
            }

            // Top Champion Ribbon pops in during Act 3 as the Golden Cup arrives!
            if (_topBannerCg != null && _championBannerRt != null)
            {
                float topU = Mathf.Clamp01((t - (Act2FourthGagEnd + 0.35f)) / 0.42f);
                float topEase = 1f - Mathf.Pow(1f - topU, 3f);
                _topBannerCg.alpha = topEase;
                _championBannerRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(90f, -14f, topEase));
            }

            // Bottom Final Points Strip & Action Buttons slide cleanly up in Act 4!
            if (_bottomUiCg != null && _bottomStripRt != null && _bottomButtonsRt != null)
            {
                float botU = Mathf.Clamp01((t - Act3CupRevealEnd) / 0.55f);
                float botEase = 1f - Mathf.Pow(1f - botU, 3f);
                _bottomUiCg.alpha = botEase;
                _bottomUiCg.interactable = botU >= 0.45f;
                _bottomUiCg.blocksRaycasts = botU >= 0.45f;
                _bottomStripRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-80f, 92f, botEase));
                _bottomButtonsRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-70f, 20f, botEase));
            }

            if (_sunburstRt != null)
                _sunburstRt.Rotate(0f, 0f, -26f * dt);

            // Confetti bursts cleanly once Act 3 Cup reveal starts!
            float confettiScale = Mathf.Clamp01((t - Act2FourthGagEnd) / 0.35f);
            for (int i = 0; i < _confetti.Count; i++)
            {
                ConfettiPiece c = _confetti[i];
                if (c.Rt == null) continue;
                c.Rt.localScale = Vector3.one * confettiScale;
                if (confettiScale <= 0f) continue;
                c.Pos += c.Vel * dt;
                c.Pos.x += Mathf.Sin(t * 2.6f + c.Phase) * 26f * dt;
                if (c.Pos.y < -590f)
                {
                    c.Pos.y = 590f;
                    c.Pos.x = ((c.Pos.x + 1350f) % 1900f) - 950f;
                }
                c.Rt.anchoredPosition = c.Pos;
                c.Rt.Rotate(0f, 0f, c.Spin * dt);
                _confetti[i] = c;
            }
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

            if (!IsCeremonyIntroComplete)
            {
                if (acceptPressed)
                    SkipCeremonyIntro();
                return;
            }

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
