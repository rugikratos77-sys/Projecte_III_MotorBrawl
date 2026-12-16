using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Online;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Player
{
    /// <summary>
    /// F-032 / F-119: Large, razor-sharp 1998 PS1 Bomb-UI-styled ScreenSpaceOverlay Engine-Heat Start Turbo
    /// HUD docked cleanly along the bottom-center of the screen during Road Mode and Race Mode 3-2-1 countdowns
    /// so it is super easy to read and NEVER overlaps any car on the grid, P1..P4 tags, or the 3-2-1 numbers.
    /// Automatically arranges 1..4 simultaneous local human gauges side-by-side with color-coded P1..P4 badges.
    /// Zero native Material allocations (uses CartoonUITheme shared sprites & cached TMP outline materials).
    /// </summary>
    public class RoadStartBoostFeedback : MonoBehaviour
    {
        private static readonly List<RoadStartBoostFeedback> ActiveGauges = new List<RoadStartBoostFeedback>(4);
        private static readonly Color[] DefaultSlotColors =
        {
            new Color(0.98f, 0.26f, 0.26f, 1f), // P1 Coral Red
            new Color(0.18f, 0.72f, 1.00f, 1f), // P2 Sky Cyan
            new Color(0.26f, 0.88f, 0.42f, 1f), // P3 Bright Emerald
            new Color(1.00f, 0.84f, 0.16f, 1f), // P4 Sun Gold
        };

        private GameObject _canvasObj;
        private Canvas _canvas;
        private RectTransform _panelRt;
        private Image _panelBg;
        private Image _panelBorder;
        private Image _slotBadgeBg;
        private TextMeshProUGUI _slotBadgeText;
        private Image _fillBar;
        private RectTransform _needleRt;
        private Image _sweetHighlight;
        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _hintText;

        private StartBoostZone _lastZone = StartBoostZone.Cold;
        private float _revSfxCooldown;
        private float _launchToastTimer;
        private bool _showingLaunchToast;
        private string _lastRawStatus;
        private string _lastRawHint;
        private PlayerVehicleScript _ownerVehicle;
        private FinishRoundMenu _finishMenu;
        private float _nextFinishMenuLookupTime;
        private int _playerSlotIndex = -1;
        private static int _cachedArenaSceneHandle = -1;
        private static bool _cachedIsArenaScene;

        public bool IsGaugeVisible => _canvasObj != null && _canvasObj.activeSelf;
        public bool IsShowingLaunchToast => _showingLaunchToast;
        public string DisplayedStatus => _statusText != null ? _statusText.text : string.Empty;
        public RectTransform PanelRect => _panelRt;

        public void EnsureBuilt()
        {
            if (_canvasObj != null) return;

            CartoonUITheme.RefreshFontCache();
            if (_ownerVehicle == null)
                _ownerVehicle = GetComponent<PlayerVehicleScript>();
            _playerSlotIndex = _ownerVehicle != null ? Mathf.Clamp(_ownerVehicle.playerNum, 0, 3) : 0;

            // Root ScreenSpaceOverlay Canvas (never parented under the 3D car & never pixelated by RetroPixelatePass!)
            _canvasObj = new GameObject("RoadStartBoostGauge");
            _canvas = _canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 44;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Main beveled 1998 PS1 Bomb-UI-style panel anchored cleanly at bottom-center (zero car vision overlap!)
            GameObject panelObj = new GameObject("StartBoostCard", typeof(RectTransform));
            panelObj.transform.SetParent(_canvasObj.transform, false);
            _panelRt = panelObj.GetComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(0.5f, 0.0f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.0f);
            _panelRt.pivot = new Vector2(0.5f, 0.0f);
            _panelRt.anchoredPosition = new Vector2(0f, 34f);
            _panelRt.sizeDelta = new Vector2(420f, 128f);

            _panelBg = panelObj.AddComponent<Image>();
            _panelBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(
                _panelBg,
                CartoonUITheme.NavyPanel,
                pill: false,
                shadowOffsetY: -7f,
                addInkBorder: true,
                borderColor: CartoonUITheme.HotOrange);
            Transform borderT = panelObj.transform.Find("MB_ComicBorder");
            if (borderT != null) _panelBorder = borderT.GetComponent<Image>();

            // Color-coded P1..P4 corner medallion so 1..4 local players identify their gauge instantly
            Color slotColor = ResolvePlayerSlotColor(_playerSlotIndex);
            GameObject badgeObj = new GameObject("PlayerSlotBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(panelObj.transform, false);
            RectTransform bRt = badgeObj.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(14f, -11f);
            bRt.sizeDelta = new Vector2(66f, 36f);
            _slotBadgeBg = badgeObj.AddComponent<Image>();
            _slotBadgeBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(_slotBadgeBg, slotColor, pill: false, shadowOffsetY: -3f, addInkBorder: true, borderColor: CartoonUITheme.InkNavy);

            _slotBadgeText = CartoonUITheme.CreateComicText(
                "SlotLabel", badgeObj.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                $"P{_playerSlotIndex + 1}", 22f, Color.white, TextAlignmentOptions.Center, bold: true, addShadow: false);
            TMP_FontAsset glitchFont = CartoonUITheme.GetCursedDisplayFont();
            if (glitchFont != null) { _slotBadgeText.font = glitchFont; _slotBadgeText.fontStyle = FontStyles.Normal; }
            _slotBadgeText.enableWordWrapping = false;
            _slotBadgeText.raycastTarget = false;
            CartoonUITheme.ApplyCrispTextOutline(_slotBadgeText, outlineWidth: 0.30f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: true, faceDilate: 0.08f);

            // Bold RubikGlitch status headline ("HOLD GAS!" / "TURBO READY!" / "OVERHEAT!" / "PERFECT TURBO!!")
            _statusText = CartoonUITheme.CreateComicText(
                "HeatStatus", panelObj.transform,
                new Vector2(0f, 0.58f), new Vector2(1f, 0.96f),
                new Vector2(88f, 0f), new Vector2(-14f, -4f),
                "HOLD GAS!", 29f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);
            if (glitchFont != null) { _statusText.font = glitchFont; _statusText.fontStyle = FontStyles.Normal; }
            _statusText.enableWordWrapping = false;
            _statusText.enableAutoSizing = true;
            _statusText.fontSizeMin = 19f;
            _statusText.fontSizeMax = 29f;
            _statusText.raycastTarget = false;
            CartoonUITheme.ApplyCrispTextOutline(_statusText, outlineWidth: 0.28f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: true, faceDilate: 0.06f);

            // Thick beveled Heat Meter Track with bold ink border
            GameObject trackObj = new GameObject("HeatTrack", typeof(RectTransform));
            trackObj.transform.SetParent(panelObj.transform, false);
            RectTransform tRt = trackObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.04f, 0.26f);
            tRt.anchorMax = new Vector2(0.96f, 0.56f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            Image trackImg = trackObj.AddComponent<Image>();
            trackImg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(trackImg, CartoonUITheme.NavyDeep, pill: false, shadowOffsetY: 0f, addInkBorder: true, borderColor: CartoonUITheme.InkNavy);

            // Marked Golden Sweet-Spot band (65%..90%) — bright unmistakable target zone!
            GameObject sweetObj = new GameObject("SweetSpotZone", typeof(RectTransform));
            sweetObj.transform.SetParent(trackObj.transform, false);
            RectTransform sRt = sweetObj.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(StartBoostEngine.SweetSpotMin, 0.08f);
            sRt.anchorMax = new Vector2(StartBoostEngine.OverheatThreshold, 0.92f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            _sweetHighlight = sweetObj.AddComponent<Image>();
            _sweetHighlight.raycastTarget = false;
            _sweetHighlight.color = new Color(1.0f, 0.90f, 0.12f, 0.45f);

            // Crisp gold vertical bracket ticks marking exact Sweet-Spot entry & exit
            CreateZoneTick(trackObj.transform, "SweetStartTick", StartBoostEngine.SweetSpotMin, CartoonUITheme.SunGold);
            CreateZoneTick(trackObj.transform, "OverheatStartTick", StartBoostEngine.OverheatThreshold, CartoonUITheme.HotCrimson);

            // Marked Crimson Overheat Danger band (90%..100%)
            GameObject dangerObj = new GameObject("OverheatZone", typeof(RectTransform));
            dangerObj.transform.SetParent(trackObj.transform, false);
            RectTransform dRt = dangerObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(StartBoostEngine.OverheatThreshold, 0.08f);
            dRt.anchorMax = new Vector2(0.99f, 0.92f);
            dRt.offsetMin = Vector2.zero;
            dRt.offsetMax = Vector2.zero;
            Image dangerImg = dangerObj.AddComponent<Image>();
            dangerImg.raycastTarget = false;
            dangerImg.color = new Color(1.0f, 0.12f, 0.30f, 0.52f);

            // Live dynamic fill bar
            GameObject fillObj = new GameObject("HeatFill", typeof(RectTransform));
            fillObj.transform.SetParent(trackObj.transform, false);
            RectTransform fRt = fillObj.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.01f, 0.14f);
            fRt.anchorMax = new Vector2(0.02f, 0.86f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            _fillBar = fillObj.AddComponent<Image>();
            _fillBar.raycastTarget = false;
            _fillBar.sprite = CartoonUITheme.CompactBarFillSprite;
            _fillBar.type = Image.Type.Sliced;
            _fillBar.color = CartoonUITheme.ArcadeBlue;

            // Bright crisp needle marker right at the tip of the fill bar
            GameObject needleObj = new GameObject("HeatNeedle", typeof(RectTransform));
            needleObj.transform.SetParent(trackObj.transform, false);
            _needleRt = needleObj.GetComponent<RectTransform>();
            _needleRt.anchorMin = new Vector2(0.02f, 0.04f);
            _needleRt.anchorMax = new Vector2(0.02f, 0.96f);
            _needleRt.pivot = new Vector2(0.5f, 0.5f);
            _needleRt.anchoredPosition = Vector2.zero;
            _needleRt.sizeDelta = new Vector2(6f, 0f);
            Image needleImg = needleObj.AddComponent<Image>();
            needleImg.raycastTarget = false;
            needleImg.color = Color.white;

            Transform trackBorder = trackObj.transform.Find("MB_ComicBorder");
            if (trackBorder != null) trackBorder.SetAsLastSibling();

            // Crisp Jersey10 arcade hint along the bottom row
            _hintText = CartoonUITheme.CreateComicText(
                "HeatHint", panelObj.transform,
                new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.25f),
                Vector2.zero, Vector2.zero,
                "AIM FOR GOLD ZONE!", 18f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, bold: true, addShadow: false);
            _hintText.enableWordWrapping = false;
            _hintText.enableAutoSizing = true;
            _hintText.fontSizeMin = 13f;
            _hintText.fontSizeMax = 18f;
            _hintText.raycastTarget = false;
            CartoonUITheme.ApplyCrispTextOutline(_hintText, outlineWidth: 0.22f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: false, faceDilate: 0.04f);

            if (borderT != null) borderT.SetAsLastSibling();
            _canvasObj.SetActive(false);
        }

        private static void CreateZoneTick(Transform trackParent, string name, float anchorX, Color col)
        {
            GameObject tick = new GameObject(name, typeof(RectTransform));
            tick.transform.SetParent(trackParent, false);
            RectTransform rt = tick.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(anchorX, 0.04f);
            rt.anchorMax = new Vector2(anchorX, 0.96f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(4f, 0f);
            Image img = tick.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = col;
        }

        private Color ResolvePlayerSlotColor(int slot)
        {
            Color fallback = DefaultSlotColors[Mathf.Clamp(slot, 0, DefaultSlotColors.Length - 1)];
            VehicleTriggerAndCollisionEvents ev = GetComponent<VehicleTriggerAndCollisionEvents>();
            string matName = ev != null && ev.DefaultMaterial != null ? ev.DefaultMaterial.name : null;
            if (string.IsNullOrEmpty(matName) && transform.childCount > 0 && transform.GetChild(0).childCount > 0)
            {
                MeshRenderer mr = transform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null) matName = mr.sharedMaterial.name;
            }
            if (!string.IsNullOrEmpty(matName) && matName.IndexOf("Cars_", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int idx = OnlineCarColorUtility.ResolveColorIndex(matName);
                Color resolved = OnlineCarColorUtility.GetSwatchColor(idx);
                float lum = resolved.r * 0.299f + resolved.g * 0.587f + resolved.b * 0.114f;
                return lum < 0.26f ? Color.Lerp(resolved, Color.white, 0.45f) : resolved;
            }
            return fallback;
        }

        private static void RegisterActiveGauge(RoadStartBoostFeedback fb)
        {
            if (fb == null) return;
            PruneActiveGauges();
            if (!ActiveGauges.Contains(fb))
            {
                ActiveGauges.Add(fb);
                ActiveGauges.Sort((a, b) => a._playerSlotIndex.CompareTo(b._playerSlotIndex));
            }
            LayoutBottomDock();
        }

        private static void UnregisterActiveGauge(RoadStartBoostFeedback fb)
        {
            if (fb == null) return;
            if (ActiveGauges.Remove(fb))
            {
                PruneActiveGauges();
                LayoutBottomDock();
            }
        }

        private static void PruneActiveGauges()
        {
            for (int i = ActiveGauges.Count - 1; i >= 0; i--)
            {
                if (ActiveGauges[i] == null || ActiveGauges[i]._canvasObj == null || !ActiveGauges[i]._canvasObj.activeSelf)
                    ActiveGauges.RemoveAt(i);
            }
        }

        private static void LayoutBottomDock()
        {
            int count = ActiveGauges.Count;
            if (count == 0) return;

            float cardW = count == 1 ? 420f : (count == 2 ? 360f : 312f);
            float cardH = count == 1 ? 128f : (count == 2 ? 120f : 114f);
            float gap = count <= 2 ? 24f : 16f;
            float totalW = count * cardW + (count - 1) * gap;
            float startX = -totalW * 0.5f + cardW * 0.5f;

            for (int i = 0; i < count; i++)
            {
                RoadStartBoostFeedback g = ActiveGauges[i];
                if (g == null || g._panelRt == null) continue;
                g._panelRt.sizeDelta = new Vector2(cardW, cardH);
                g._panelRt.anchoredPosition = new Vector2(startX + i * (cardW + gap), 30f);
            }
        }

        private static bool IsInArenaScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.handle != _cachedArenaSceneHandle)
            {
                _cachedArenaSceneHandle = active.handle;
                _cachedIsArenaScene = !string.IsNullOrEmpty(active.name) && active.name.Contains("ProceduralMap");
            }
            return _cachedIsArenaScene;
        }

        public void UpdateCountdownGauge(float heat, StartBoostZone zone, bool isRevving, ParticleSystem smokePs)
        {
            if (!IsInArenaScene())
            {
                HideImmediate();
                return;
            }
            EnsureBuilt();
            _showingLaunchToast = false;
            if (!_canvasObj.activeSelf)
            {
                _canvasObj.SetActive(true);
                RegisterActiveGauge(this);
            }
            else if (!ActiveGauges.Contains(this))
            {
                RegisterActiveGauge(this);
            }

            float clampedHeat = Mathf.Clamp01(heat);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (zone == StartBoostZone.Overheat ? 28f : 16f));

            if (_fillBar != null)
            {
                _fillBar.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, clampedHeat), 0.86f);
                Color barCol;
                switch (zone)
                {
                    case StartBoostZone.Overheat:
                        barCol = Color.Lerp(CartoonUITheme.HotCrimson, Color.white, pulse * 0.35f);
                        break;
                    case StartBoostZone.SweetSpot:
                        barCol = Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse * 0.32f);
                        break;
                    case StartBoostZone.Warm:
                        barCol = CartoonUITheme.HotOrange;
                        break;
                    default:
                        barCol = CartoonUITheme.ArcadeBlue;
                        break;
                }
                _fillBar.color = barCol;
            }

            if (_needleRt != null)
            {
                float nx = Mathf.Clamp(clampedHeat, 0.02f, 0.985f);
                _needleRt.anchorMin = new Vector2(nx, 0.04f);
                _needleRt.anchorMax = new Vector2(nx, 0.96f);
            }

            if (_sweetHighlight != null)
            {
                _sweetHighlight.color = zone == StartBoostZone.SweetSpot
                    ? new Color(1.0f, 0.94f, 0.18f, 0.55f + 0.30f * pulse)
                    : new Color(1.0f, 0.88f, 0.14f, 0.38f);
            }

            // Bomb-UI matching panel border, danger fill, and goofy arcade pulse/tilt
            if (_panelBg != null)
            {
                _panelBg.color = zone == StartBoostZone.Overheat
                    ? Color.Lerp(CartoonUITheme.HotCrimson, new Color(0.50f, 0.04f, 0.14f, 0.98f), pulse)
                    : CartoonUITheme.NavyPanel;
            }
            if (_panelBorder != null)
            {
                switch (zone)
                {
                    case StartBoostZone.Overheat:
                        _panelBorder.color = Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse);
                        break;
                    case StartBoostZone.SweetSpot:
                        _panelBorder.color = Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse * 0.7f);
                        break;
                    case StartBoostZone.Warm:
                        _panelBorder.color = CartoonUITheme.HotOrange;
                        break;
                    default:
                        _panelBorder.color = CartoonUITheme.ArcadeBlue;
                        break;
                }
            }
            if (_panelRt != null)
            {
                float sc = zone == StartBoostZone.Overheat
                    ? (1.03f + 0.05f * pulse)
                    : (zone == StartBoostZone.SweetSpot ? (1.02f + 0.04f * pulse) : 1.0f);
                _panelRt.localScale = Vector3.one * sc;
                float tilt = zone == StartBoostZone.Overheat
                    ? Mathf.Sin(Time.unscaledTime * 36f) * 2.6f
                    : (zone == StartBoostZone.SweetSpot ? -1.1f : -0.6f);
                _panelRt.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            if (_statusText != null)
            {
                string nextStatus;
                switch (zone)
                {
                    case StartBoostZone.Overheat:
                        nextStatus = "OVERHEAT!";
                        _statusText.color = Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse);
                        break;
                    case StartBoostZone.SweetSpot:
                        nextStatus = "TURBO READY!";
                        _statusText.color = CartoonUITheme.SunGold;
                        break;
                    case StartBoostZone.Warm:
                        nextStatus = "HEATING UP...";
                        _statusText.color = CartoonUITheme.HotOrange;
                        break;
                    default:
                        nextStatus = isRevving ? "REVVING..." : "HOLD GAS!";
                        _statusText.color = Color.white;
                        break;
                }
                if (_lastRawStatus != nextStatus)
                {
                    _lastRawStatus = nextStatus;
                    _statusText.text = nextStatus;
                }
            }

            if (_hintText != null)
            {
                string nextHint = zone == StartBoostZone.Overheat
                    ? "EASE OFF GAS!"
                    : (zone == StartBoostZone.SweetSpot ? "HOLD RIGHT HERE!" : "AIM FOR GOLD ZONE!");
                if (_lastRawHint != nextHint)
                {
                    _lastRawHint = nextHint;
                    _hintText.text = nextHint;
                }
            }

            // Color-code exhaust particles live for unmistakable physical car feedback!
            if (smokePs != null)
            {
                var main = smokePs.main;
                switch (zone)
                {
                    case StartBoostZone.Overheat:
                        main.startColor = new Color(0.22f, 0.14f, 0.14f, 0.92f);
                        break;
                    case StartBoostZone.SweetSpot:
                        main.startColor = new Color(1.0f, 0.84f, 0.18f, 0.95f);
                        break;
                    case StartBoostZone.Warm:
                        main.startColor = new Color(1.0f, 0.52f, 0.16f, 0.88f);
                        break;
                    default:
                        main.startColor = new Color(0.85f, 0.92f, 1.0f, 0.72f);
                        break;
                }
            }

            // Audio cue on entering Sweet Spot or Overheat, plus rising engine rev ticks
            if (zone != _lastZone)
            {
                _lastZone = zone;
                if (AudioManager.Instance != null)
                {
                    if (zone == StartBoostZone.SweetSpot)
                        AudioManager.Instance.Play_SFX("Click_SFX", 1.48f);
                    else if (zone == StartBoostZone.Overheat)
                        AudioManager.Instance.Play_SFX("Hit_SFX", 0.72f);
                }
            }

            if (isRevving)
            {
                _revSfxCooldown -= Time.unscaledDeltaTime;
                if (_revSfxCooldown <= 0f)
                {
                    _revSfxCooldown = Mathf.Lerp(0.24f, 0.09f, clampedHeat);
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("Hover_SFX", Mathf.Lerp(0.85f, 1.65f, clampedHeat));
                }
            }
        }

        public void ShowLaunchResult(StartBoostResult result)
        {
            if (!IsInArenaScene())
            {
                HideImmediate();
                return;
            }
            EnsureBuilt();
            if (result == StartBoostResult.None)
            {
                HideImmediate();
                return;
            }

            _showingLaunchToast = true;
            _launchToastTimer = 1.45f;
            if (!_canvasObj.activeSelf)
                _canvasObj.SetActive(true);
            RegisterActiveGauge(this);

            if (_panelBg != null)
            {
                _panelBg.color = result == StartBoostResult.OverheatStall
                    ? CartoonUITheme.HotCrimson
                    : CartoonUITheme.NavyPanel;
            }
            if (_panelBorder != null)
            {
                _panelBorder.color = result == StartBoostResult.BigTurbo
                    ? CartoonUITheme.SunGold
                    : (result == StartBoostResult.SmallTurbo ? CartoonUITheme.ArcadeBlue : CartoonUITheme.SunGold);
            }
            if (_panelRt != null)
            {
                _panelRt.localScale = Vector3.one * (result == StartBoostResult.BigTurbo ? 1.08f : 1.02f);
                _panelRt.localRotation = Quaternion.Euler(0f, 0f, -1.4f);
            }

            if (_statusText != null)
            {
                switch (result)
                {
                    case StartBoostResult.BigTurbo:
                        _statusText.text = "PERFECT TURBO!!";
                        _statusText.color = CartoonUITheme.SunGold;
                        break;
                    case StartBoostResult.SmallTurbo:
                        _statusText.text = "GOOD START!";
                        _statusText.color = CartoonUITheme.ArcadeBlue;
                        break;
                    case StartBoostResult.OverheatStall:
                        _statusText.text = "OVERHEAT STALL!";
                        _statusText.color = CartoonUITheme.SunGold;
                        break;
                }
                _lastRawStatus = _statusText.text;
            }

            if (_hintText != null)
            {
                _hintText.text = result == StartBoostResult.OverheatStall ? "TOO HOT!" : "BOOST LAUNCH!";
                _lastRawHint = _hintText.text;
            }

            if (AudioManager.Instance != null)
            {
                if (result == StartBoostResult.OverheatStall)
                    AudioManager.Instance.Play_SFX("Hit_SFX", 0.65f);
                else
                    AudioManager.Instance.Play_SFX("Click_SFX", result == StartBoostResult.BigTurbo ? 1.6f : 1.3f);
            }
        }

        public void HideImmediate()
        {
            _showingLaunchToast = false;
            _launchToastTimer = 0f;
            if (_canvasObj != null)
                _canvasObj.SetActive(false);
            UnregisterActiveGauge(this);
        }

        private void LateUpdate()
        {
            if (_canvasObj == null || !_canvasObj.activeSelf) return;
            if (!IsInArenaScene())
            {
                HideImmediate();
                return;
            }

            if (_finishMenu == null && Time.unscaledTime >= _nextFinishMenuLookupTime)
            {
                _nextFinishMenuLookupTime = Time.unscaledTime + 0.5f;
                _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
            }
            if (_finishMenu != null && _finishMenu.gameObject.activeInHierarchy)
            {
                HideImmediate();
                return;
            }

            // F-124: Hide cleanly while Pause menu, Settings, or Tutorial modal is open (restores when closed!)
            if (_canvas != null)
            {
                bool blocked = SceneUIBeautifier.IsBlockingArenaModalOpen();
                if (_canvas.enabled == blocked)
                    _canvas.enabled = !blocked;
                if (blocked)
                    return;
            }

            if (!_showingLaunchToast)
            {
                if (_ownerVehicle == null)
                    _ownerVehicle = GetComponent<PlayerVehicleScript>();
                if (_ownerVehicle != null && _ownerVehicle.enabled && (_ownerVehicle.raceStarted || _ownerVehicle.iaEnabled || _ownerVehicle.timerStartRace <= 0f))
                {
                    HideImmediate();
                    return;
                }
            }

            if (_showingLaunchToast)
            {
                _launchToastTimer -= Time.deltaTime;
                if (_launchToastTimer <= 0f)
                    HideImmediate();
            }
        }

        private void OnDisable()
        {
            HideImmediate();
        }

        private void OnDestroy()
        {
            UnregisterActiveGauge(this);
            if (_canvasObj != null)
            {
                Destroy(_canvasObj);
                _canvasObj = null;
            }
        }
    }
}
