using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Player
{
    /// <summary>
    /// F-032: Live cartoon world-space Engine-Heat Start Turbo gauge & launch banner hovering cleanly
    /// above each human racer during Road Mode's 3-2-1 countdown.
    /// Zero native Material allocations (uses CartoonUITheme shared sprites) for zero memory leaks.
    /// </summary>
    public class RoadStartBoostFeedback : MonoBehaviour
    {
        private GameObject _canvasObj;
        private Canvas _canvas;
        private RectTransform _rootRt;
        private Image _fillBar;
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

        public bool IsGaugeVisible => _canvasObj != null && _canvasObj.activeSelf;
        public bool IsShowingLaunchToast => _showingLaunchToast;
        public string DisplayedStatus => _statusText != null ? _statusText.text : string.Empty;

        public void EnsureBuilt()
        {
            if (_canvasObj != null) return;

            CartoonUITheme.RefreshFontCache();

            bool isRace = GameModeConfig.IsRaceMode;
            _canvasObj = new GameObject("RoadStartBoostGauge");
            _canvasObj.transform.SetParent(transform, false);
            _canvasObj.transform.localPosition = new Vector3(0f, isRace ? 3.25f : 2.85f, 0f);
            _canvasObj.transform.localScale = Vector3.one * (isRace ? 0.0175f : 0.0115f);

            _canvas = _canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = 2;

            _rootRt = _canvasObj.GetComponent<RectTransform>();
            _rootRt.sizeDelta = new Vector2(270f, 92f);

            // Status headline pill ("HOLD GAS!" / "WARM!" / "SWEET SPOT!" / "OVERHEAT!")
            _statusText = CartoonUITheme.CreateComicText("HeatStatus", _canvasObj.transform,
                new Vector2(0f, 0.56f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                "REV ENGINE!", 24f, Color.white, TextAlignmentOptions.Center, bold: true, addShadow: true);
            _statusText.enableWordWrapping = false;

            // Main heat meter track with bold ink border
            GameObject trackObj = new GameObject("HeatTrack");
            trackObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform tRt = trackObj.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.04f, 0.24f);
            tRt.anchorMax = new Vector2(0.96f, 0.54f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            Image trackImg = trackObj.AddComponent<Image>();
            trackImg.sprite = CartoonUITheme.CompactBarFillSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = CartoonUITheme.NavyDeep;

            // Marked Golden Sweet-Spot band (65%..90%)
            GameObject sweetObj = new GameObject("SweetSpotZone");
            sweetObj.transform.SetParent(trackObj.transform, false);
            RectTransform sRt = sweetObj.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(StartBoostEngine.SweetSpotMin, 0.08f);
            sRt.anchorMax = new Vector2(StartBoostEngine.OverheatThreshold, 0.92f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            Image sweetImg = sweetObj.AddComponent<Image>();
            sweetImg.color = new Color(1.0f, 0.84f, 0.16f, 0.36f);

            // Marked Red Overheat Danger band (90%..100%)
            GameObject dangerObj = new GameObject("OverheatZone");
            dangerObj.transform.SetParent(trackObj.transform, false);
            RectTransform dRt = dangerObj.AddComponent<RectTransform>();
            dRt.anchorMin = new Vector2(StartBoostEngine.OverheatThreshold, 0.08f);
            dRt.anchorMax = new Vector2(1f, 0.92f);
            dRt.offsetMin = Vector2.zero;
            dRt.offsetMax = Vector2.zero;
            Image dangerImg = dangerObj.AddComponent<Image>();
            dangerImg.color = new Color(0.96f, 0.16f, 0.16f, 0.42f);

            // Live dynamic fill bar
            GameObject fillObj = new GameObject("HeatFill");
            fillObj.transform.SetParent(trackObj.transform, false);
            RectTransform fRt = fillObj.AddComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.01f, 0.12f);
            fRt.anchorMax = new Vector2(0.02f, 0.88f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            _fillBar = fillObj.AddComponent<Image>();
            _fillBar.sprite = CartoonUITheme.CompactBarFillSprite;
            _fillBar.type = Image.Type.Sliced;
            _fillBar.color = CartoonUITheme.ArcadeBlue;

            // Subtle bottom hint
            _hintText = CartoonUITheme.CreateComicText("HeatHint", _canvasObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.24f), Vector2.zero, Vector2.zero,
                "HOLD GAS -> GOLD ZONE!", 14.5f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, bold: true, addShadow: true);
            _hintText.enableWordWrapping = false;
        }

        private static bool IsInArenaScene()
        {
            return SceneManager.GetActiveScene().name.Contains("ProceduralMap");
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
                _canvasObj.SetActive(true);

            FaceCamera();

            float clampedHeat = Mathf.Clamp01(heat);
            if (_fillBar != null)
            {
                _fillBar.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, clampedHeat), 0.88f);
                Color barCol;
                switch (zone)
                {
                    case StartBoostZone.Overheat:
                        float flash = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 28f);
                        barCol = Color.Lerp(CartoonUITheme.HotCrimson, Color.white, flash * 0.35f);
                        break;
                    case StartBoostZone.SweetSpot:
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f);
                        barCol = Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse * 0.30f);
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

            if (_statusText != null)
            {
                string nextStatus;
                switch (zone)
                {
                    case StartBoostZone.Overheat:
                        nextStatus = "OVERHEAT!";
                        _statusText.color = CartoonUITheme.HotCrimson;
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
            FaceCamera();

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
                        _statusText.color = CartoonUITheme.HotCrimson;
                        break;
                }
            }

            if (_hintText != null)
            {
                _hintText.text = result == StartBoostResult.OverheatStall ? "TOO HOT!" : "BOOST LAUNCH!";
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
        }

        private void LateUpdate()
        {
            if (_canvasObj == null || !_canvasObj.activeSelf) return;
            if (!IsInArenaScene())
            {
                HideImmediate();
                return;
            }

            if (_finishMenu == null)
                _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
            if (_finishMenu != null && _finishMenu.gameObject.activeInHierarchy)
            {
                HideImmediate();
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

            FaceCamera();

            if (_showingLaunchToast)
            {
                _launchToastTimer -= Time.deltaTime;
                if (_launchToastTimer <= 0f)
                    HideImmediate();
            }
        }

        private void FaceCamera()
        {
            Camera cam = Camera.main;
            if (cam != null && _canvasObj != null)
                _canvasObj.transform.rotation = cam.transform.rotation;
        }

        private void OnDestroy()
        {
            if (_canvasObj != null)
            {
                Destroy(_canvasObj);
                _canvasObj = null;
            }
        }
    }
}
