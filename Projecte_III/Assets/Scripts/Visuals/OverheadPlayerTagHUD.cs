using MotorBrawl.Core;
using MotorBrawl.Online;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-088: Crisp color-coded overhead player identifiers (P1, P2, P3, P4 + downward pointer chevron)
    /// hovering cleanly above every active car in ALL non-Road modes (Derby Arena, Toilet Arena,
    /// Coastal Race Circuit, and Construction Yard Race Circuit). Disabled in Road Mode!
    /// Uses screen-space camera projection so markers remain legible at any dynamic zoom height.
    /// Zero leaked materials (cached procedural pointer sprite, pure UI Image + TMP).
    /// </summary>
    public sealed class OverheadPlayerTagHUD : MonoBehaviour
    {
        public static OverheadPlayerTagHUD Instance { get; private set; }
        public const float TagAnchorWorldHeight = 2.55f;
        public const float TagBaseLiftPx = 14f;
        public const float TagBoxHeightPx = 58f;

        private static Sprite _pointerTriangleSprite;
        private static readonly Color[] DefaultSlotColors =
        {
            new Color(0.98f, 0.26f, 0.26f, 1f), // P1 Coral Red
            new Color(0.18f, 0.72f, 1.00f, 1f), // P2 Sky Cyan
            new Color(0.26f, 0.88f, 0.42f, 1f), // P3 Bright Emerald
            new Color(1.00f, 0.84f, 0.16f, 1f), // P4 Sun Gold
        };

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private PlayersManager _playersManager;
        private Camera _cachedCamera;
        private readonly PlayerVehicleScript[] _cachedVehicles = new PlayerVehicleScript[4];

        private readonly RectTransform[] _tagRoots = new RectTransform[4];
        private readonly TMP_Text[] _tagLabels = new TMP_Text[4];
        private readonly Image[] _pointerImages = new Image[4];
        private readonly Color[] _cachedColors = new Color[4];
        private float _colorRefreshTimer;

        public int VisibleTagCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _tagRoots.Length; i++)
                    if (_tagRoots[i] != null && _tagRoots[i].gameObject.activeSelf) count++;
                return count;
            }
        }

        /// <summary>
        /// F-114: Returns the exact current canvas anchoredPosition & height of the overhead P1..P4 tag
        /// for a given vehicle Transform so the Hot Potato bomb timer stacks dead-center directly above P1..P4.
        /// </summary>
        public bool TryGetTagAnchoredPosition(Transform carTransform, out Vector2 anchoredPos, out float tagHeight)
        {
            anchoredPos = Vector2.zero;
            tagHeight = TagBoxHeightPx;
            if (carTransform == null || _playersManager == null || _playersManager.players == null)
                return false;

            int limit = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null) continue;
                if (car == carTransform || carTransform.IsChildOf(car))
                {
                    if (_tagRoots[i] != null && _tagRoots[i].gameObject.activeSelf)
                    {
                        anchoredPos = _tagRoots[i].anchoredPosition;
                        tagHeight = _tagRoots[i].sizeDelta.y;
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            // Strictly non-Road modes only (Derby Arena, Toilet Arena, Coastal Race, Construction Race)
            if (!GameModeConfig.IsDerbyArena)
            {
                Destroy(gameObject);
                return;
            }

            CartoonUITheme.RefreshFontCache();
            EnsurePointerSprite();
            BuildCanvasAndTags();
            RefreshSlotColors();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static Sprite EnsurePointerSprite()
        {
            if (_pointerTriangleSprite != null) return _pointerTriangleSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_OverheadTagPointerTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 ink = new Color32(9, 3, 22, 255);
            Color32 white = new Color32(255, 255, 255, 255);

            // Crisp downward-pointing triangle with thick retro ink border: top base at v=0.92, bottom tip at (0.50, 0.08)
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);
                    if (v < 0.04f || v > 0.96f)
                    {
                        pixels[y * size + x] = clear;
                        continue;
                    }

                    float t = Mathf.Clamp01((v - 0.08f) / 0.84f); // 0 at bottom tip, 1 at top edge
                    float halfW = t * 0.42f;
                    float dx = Mathf.Abs(u - 0.50f);

                    if (dx > halfW + 0.095f)
                    {
                        pixels[y * size + x] = clear;
                    }
                    else if (dx > halfW - 0.065f || v > 0.80f || v < 0.19f)
                    {
                        pixels[y * size + x] = ink;
                    }
                    else
                    {
                        pixels[y * size + x] = white;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _pointerTriangleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _pointerTriangleSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _pointerTriangleSprite;
        }

        private void BuildCanvasAndTags()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 40;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = _canvas.GetComponent<RectTransform>();

            for (int i = 0; i < 4; i++)
            {
                GameObject root = new GameObject($"OverheadPlayerTag_{i}", typeof(RectTransform));
                root.transform.SetParent(transform, false);
                RectTransform rt = root.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(124f, TagBoxHeightPx);
                _tagRoots[i] = rt;

                // F-088 / F-105 / F-114: Bold 1998 PS1 arcade P1..P4 label with real TMP SDF dark ink outline + hard shadow!
                TextMeshProUGUI txt = CartoonUITheme.CreateComicText(
                    "TagText", root.transform,
                    new Vector2(0f, 0.34f), new Vector2(1f, 1f),
                    Vector2.zero, Vector2.zero,
                    $"P{i + 1}", 34f, DefaultSlotColors[i], TextAlignmentOptions.Center,
                    bold: true, addShadow: false);
                TMP_FontAsset displayFont = CartoonUITheme.GetCursedDisplayFont();
                if (displayFont != null) txt.font = displayFont;
                txt.fontStyle = FontStyles.Normal;
                txt.enableWordWrapping = false;
                CartoonUITheme.ApplyCrispTextOutline(
                    txt,
                    outlineWidth: 0.34f,
                    outlineColor: CartoonUITheme.InkNavy,
                    withUnderlayShadow: true,
                    faceDilate: 0.10f);
                _tagLabels[i] = txt;

                // Downward colored pointer triangle pointing straight onto the car roof!
                GameObject ptrObj = new GameObject("PointerChevron", typeof(RectTransform));
                ptrObj.transform.SetParent(root.transform, false);
                RectTransform prt = ptrObj.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 0f);
                prt.anchorMax = new Vector2(0.5f, 0f);
                prt.pivot = new Vector2(0.5f, 0f);
                prt.anchoredPosition = new Vector2(0f, 1f);
                prt.sizeDelta = new Vector2(24f, 20f);

                Image ptrImg = ptrObj.AddComponent<Image>();
                ptrImg.sprite = _pointerTriangleSprite;
                ptrImg.color = DefaultSlotColors[i];
                ptrImg.raycastTarget = false;
                _pointerImages[i] = ptrImg;

                root.SetActive(false);
            }
        }

        private void RefreshSlotColors()
        {
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }

            for (int i = 0; i < 4; i++)
            {
                Color resolved = DefaultSlotColors[i];
                if (_playersManager != null && _playersManager.players != null && i < _playersManager.players.Length)
                {
                    Transform car = _playersManager.GetPlayer(i);
                    if (car != null)
                    {
                        _cachedVehicles[i] = car.GetComponent<PlayerVehicleScript>();
                        string matName = null;
                        VehicleTriggerAndCollisionEvents ev = car.GetComponent<VehicleTriggerAndCollisionEvents>();
                        if (ev != null && ev.DefaultMaterial != null && !string.IsNullOrEmpty(ev.DefaultMaterial.name))
                        {
                            matName = ev.DefaultMaterial.name;
                        }
                        else if (car.childCount > 0 && car.GetChild(0).childCount > 0)
                        {
                            MeshRenderer mr = car.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                            if (mr != null && mr.sharedMaterial != null && !string.IsNullOrEmpty(mr.sharedMaterial.name))
                                matName = mr.sharedMaterial.name;
                        }

                        if (!string.IsNullOrEmpty(matName)
                            && matName.IndexOf("Cars_", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            int colorIdx = OnlineCarColorUtility.ResolveColorIndex(matName);
                            resolved = OnlineCarColorUtility.GetSwatchColor(colorIdx);
                            // Keep very dark car colors bright enough to pop against dark asphalt!
                            float lum = resolved.r * 0.299f + resolved.g * 0.587f + resolved.b * 0.114f;
                            if (lum < 0.28f)
                                resolved = Color.Lerp(resolved, Color.white, 0.55f);
                        }
                    }
                }

                _cachedColors[i] = resolved;
                if (_tagLabels[i] != null)
                {
                    _tagLabels[i].color = resolved;
                    // F-268 (#21): Label AI bots "CPU" (matching their roof text) and human drivers "P1..P4"!
                    var onlineNet = OnlineMultiplayerManager.Instance;
                    bool isCpu = false;
                    if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.LobbyState != null
                        && onlineNet.LobbyState.Slots != null && i < onlineNet.LobbyState.Slots.Length)
                    {
                        isCpu = !onlineNet.LobbyState.Slots[i].Occupied;
                    }
                    else if (_cachedVehicles[i] != null)
                    {
                        isCpu = _cachedVehicles[i].iaEnabled;
                    }
                    string targetLabel = isCpu ? "CPU" : $"P{i + 1}";
                    if (_tagLabels[i].text != targetLabel)
                        _tagLabels[i].text = targetLabel;
                }
                if (_pointerImages[i] != null) _pointerImages[i].color = resolved;
            }
        }

        private void LateUpdate()
        {
            if (!GameModeConfig.IsDerbyArena)
            {
                HideAll();
                return;
            }

            _colorRefreshTimer -= Time.unscaledDeltaTime;
            if (_colorRefreshTimer <= 0f)
            {
                _colorRefreshTimer = 0.5f;
                RefreshSlotColors();
            }

            if (_cachedCamera == null || !_cachedCamera.isActiveAndEnabled)
                _cachedCamera = Camera.main;

            RefreshPositionsForCamera(_cachedCamera);
        }

        /// <summary>
        /// F-168: Projects every active overhead P1..P4 tag against the exact given camera & current canvas rect
        /// so offscreen 16:9 RenderTexture captures (trailers/screenshots) match live 1080p gameplay pixel-for-pixel.
        /// </summary>
        public void RefreshPositionsForCamera(Camera targetCam)
        {
            if (!GameModeConfig.IsDerbyArena)
            {
                HideAll();
                return;
            }

            bool hideUi = SceneUIBeautifier.IsBlockingArenaModalOpen();
            Camera cam = targetCam != null ? targetCam : (_cachedCamera != null && _cachedCamera.isActiveAndEnabled ? _cachedCamera : Camera.main);

            if (hideUi || cam == null || _playersManager == null || _playersManager.players == null || _canvasRect == null)
            {
                HideAll();
                return;
            }

            int slotLimit = Mathf.Min(4, _playersManager.players.Length);
            Vector2 canvasSize = _canvasRect.rect.size;
            if (canvasSize.x < 1f || canvasSize.y < 1f) canvasSize = _canvasRect.sizeDelta;
            float bob = Mathf.Sin(Time.unscaledTime * 5.2f) * 3.0f;

            for (int i = 0; i < 4; i++)
            {
                if (_tagRoots[i] == null) continue;
                if (i >= slotLimit)
                {
                    if (_tagRoots[i].gameObject.activeSelf) _tagRoots[i].gameObject.SetActive(false);
                    continue;
                }

                Transform car = _playersManager.GetPlayer(i);
                bool alive = car != null
                    && car.gameObject.activeInHierarchy
                    && (car.parent == null || car.parent.gameObject.activeSelf);

                if (alive)
                {
                    PlayerVehicleScript pv = _cachedVehicles[i] != null ? _cachedVehicles[i] : (_cachedVehicles[i] = car.GetComponent<PlayerVehicleScript>());
                    if (pv != null && pv.lifes <= 0)
                        alive = false;
                }

                if (!alive)
                {
                    if (_tagRoots[i].gameObject.activeSelf) _tagRoots[i].gameObject.SetActive(false);
                    continue;
                }

                Vector3 worldAnchor = car.position + Vector3.up * TagAnchorWorldHeight;
                Vector3 vp = cam.WorldToViewportPoint(worldAnchor);
                if (vp.z <= 0.2f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f)
                {
                    if (_tagRoots[i].gameObject.activeSelf) _tagRoots[i].gameObject.SetActive(false);
                    continue;
                }

                if (!_tagRoots[i].gameObject.activeSelf)
                    _tagRoots[i].gameObject.SetActive(true);

                float px = (vp.x - 0.5f) * canvasSize.x;
                float py = (vp.y - 0.5f) * canvasSize.y + TagBaseLiftPx + bob;
                _tagRoots[i].anchoredPosition = new Vector2(px, py);
            }
        }

        private void HideAll()
        {
            for (int i = 0; i < _tagRoots.Length; i++)
            {
                if (_tagRoots[i] != null && _tagRoots[i].gameObject.activeSelf)
                    _tagRoots[i].gameObject.SetActive(false);
            }
        }
    }
}
