using System;
using MotorBrawl.Campaign;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Theme = MotorBrawl.Visuals.CartoonUITheme;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187 / F-212: Lively arcade FERRALLA / SCRAP Run Report modal for both Victory and Defeat:
    /// - Rotating sunburst / spotlight rays, live pooled confetti (Victory) or wreck smoke &amp; sparks (Defeat),
    /// - Snappy spring pop-in + 3 popping stars (Victory) or slam-shake + scrolling hazard caution stripes (Defeat),
    /// - Prominent hero "WAVES SURVIVED" / "ONADES SOBREVIVIDES" showcase plaque with exact survived count,
    ///   reached-wave badge (supporting Endless ∞), and visual wave progress pips!
    /// Zero runtime texture/material allocations after initial pooled creation.
    /// </summary>
    public sealed class ScrapResultUI : MonoBehaviour
    {
        private const int ParticlePoolSize = 44;
        private const int MaxWavePips = 10;

        private struct UiParticle
        {
            public RectTransform Rect;
            public Image Img;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Gravity;
            public float Drag;
            public float Angle;
            public float AngularVel;
            public float FlipPhase;
            public float FlipSpeed;
            public float BaseScale;
            public float MaxAlpha;
            public float Age;
            public float Lifetime;
        }

        private readonly Button[] _buttons = new Button[3];
        private readonly Image[] _buttonFaces = new Image[3];
        private readonly Image[] _buttonBorders = new Image[3];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[3];
        private readonly RectTransform[] _victoryStars = new RectTransform[3];
        private readonly bool[] _starPopped = new bool[3];
        private readonly Image[] _wavePips = new Image[MaxWavePips];
        private readonly TextMeshProUGUI[] _wavePipNums = new TextMeshProUGUI[MaxWavePips];
        private readonly UiParticle[] _particles = new UiParticle[ParticlePoolSize];

        private Action[] _actions;
        private Image _shade, _sunburst, _flash, _panelBg, _panelBorder, _ribbon, _heroPlaqueBg, _heroPlaqueBorder, _heroGlow, _heroBadgeBg, _reactorFill, _endlessBadge;
        private RectTransform _panelRt, _ribbonRt, _sunburstRt, _heroPlaqueRt, _hazardTopRt, _hazardBotRt;
        private GameObject _hazardTopMask, _hazardBotMask, _pipsRoot;
        private TextMeshProUGUI _title, _reason, _heroBadgeText, _heroSurvivedText, _endlessBadgeText, _kills, _scrap, _reactor, _hint;
        private AudioSource _audioSource;

        private bool _victory, _stickHeld;
        private string _reasonKey;
        private int _waveReached, _totalWaves, _totalKills, _earned, _percent, _retriesRemaining;
        private float _targetReactorRatio, _displayReactorRatio;
        private int _first, _selected, _shownFrame;
        private float _animElapsed;
        private readonly Vector2 _panelRestPos = new Vector2(0f, -12f);

        public bool IsOpen { get; private set; }

        private static bool IsOnlineClientSession =>
            MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
            && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
        public int LastDisplayedWavesSurvived => ScrapCatalog.ComputeWavesSurvived(_victory, _waveReached);
        public string LastHeroSurvivedText => _heroSurvivedText != null ? _heroSurvivedText.text : string.Empty;

        public static ScrapResultUI Create(Action onRetryWave, Action onPlayAgain, Action onBackToLobby)
        {
            Canvas canvas = ScrapUi.Overlay("Scrap Results", 72);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var ui = canvas.gameObject.AddComponent<ScrapResultUI>();
            ui._actions = new[] { onRetryWave, onPlayAgain, onBackToLobby };
            ui.Build();
            LocalizationManager.OnLanguageChanged += ui.OnLanguageChanged;
            ui.Hide();
            return ui;
        }

        private void Build()
        {
            _shade = ScrapUi.Graphic("Dimmer", transform, 0, 0, 0, 0);
            _shade.rectTransform.anchorMin = Vector2.zero;
            _shade.rectTransform.anchorMax = Vector2.one;
            _shade.color = new Color(.03f, .02f, .09f, .84f);
            _shade.raycastTarget = true;

            // 1. Rotating comic sunburst / spotlight rays behind the card
            GameObject sunburstGo = new GameObject("ScrapResultSunburst", typeof(RectTransform));
            sunburstGo.transform.SetParent(transform, false);
            _sunburstRt = sunburstGo.GetComponent<RectTransform>();
            _sunburstRt.anchorMin = _sunburstRt.anchorMax = new Vector2(0.5f, 0.5f);
            _sunburstRt.sizeDelta = new Vector2(1260f, 1260f);
            _sunburst = sunburstGo.AddComponent<Image>();
            _sunburst.sprite = CampaignResultAssets.SunburstSprite;
            _sunburst.raycastTarget = false;

            // 2. Pooled animated UI particle layer (confetti on Win / wreck smoke & sparks on Defeat)
            GameObject pLayer = new GameObject("ScrapResultParticleLayer", typeof(RectTransform));
            pLayer.transform.SetParent(transform, false);
            RectTransform pLayerRt = pLayer.GetComponent<RectTransform>();
            pLayerRt.anchorMin = Vector2.zero;
            pLayerRt.anchorMax = Vector2.one;
            pLayerRt.offsetMin = Vector2.zero;
            pLayerRt.offsetMax = Vector2.zero;
            for (int i = 0; i < ParticlePoolSize; i++)
            {
                GameObject go = new GameObject("ScrapParticle_" + i, typeof(RectTransform));
                go.transform.SetParent(pLayer.transform, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                go.SetActive(false);
                _particles[i] = new UiParticle { Rect = rt, Img = img };
            }

            // 3. Main framed Run Report card
            _panelBg = ScrapUi.Panel("Run Report", transform, _panelRestPos.x, _panelRestPos.y, 980, 636, Theme.NavyPanel);
            _panelRt = _panelBg.rectTransform;
            Transform panel = _panelBg.transform;
            Transform pb = panel.Find("MB_ComicBorder");
            _panelBorder = pb != null ? pb.GetComponent<Image>() : null;

            // Scrolling diagonal yellow/black hazard caution stripes on Defeat!
            _hazardTopRt = BuildHazardStrip(panel, "HazardTop", topEdge: true, out _hazardTopMask);
            _hazardBotRt = BuildHazardStrip(panel, "HazardBot", topEdge: false, out _hazardBotMask);

            // 4. Floating Outcome Ribbon + 3 Victory Stars perched above
            _ribbon = ScrapUi.Panel("Ribbon", panel, 0, 308, 660, 88, Theme.RoyalPurpleDark, true);
            _ribbonRt = _ribbon.rectTransform;
            _title = ScrapUi.Text("Outcome", _ribbon.transform, 0, 0, 600, 78, 66, Color.white);

            float[] starXs = { -296f, 0f, 296f };
            float[] starYs = { 346f, 366f, 346f };
            for (int s = 0; s < 3; s++)
            {
                GameObject starGo = new GameObject("ScrapVictoryStar_" + s, typeof(RectTransform));
                starGo.transform.SetParent(panel, false);
                RectTransform sRt = starGo.GetComponent<RectTransform>();
                sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
                sRt.anchoredPosition = new Vector2(starXs[s], starYs[s]);
                sRt.sizeDelta = new Vector2(72f, 72f);
                Image sImg = starGo.AddComponent<Image>();
                sImg.sprite = CampaignResultAssets.StarSprite;
                sImg.color = Theme.SunGold;
                sImg.raycastTarget = false;
                Shadow sh = starGo.AddComponent<Shadow>();
                sh.effectColor = Theme.InkShadow;
                sh.effectDistance = new Vector2(0f, -4f);
                _victoryStars[s] = sRt;
            }

            _reason = ScrapUi.Text("Reason", panel, 0, 232, 880, 44, 32, Theme.CreamCard);

            // 5. HERO "WAVES SURVIVED" SHOWCASE PLAQUE (crystal-clear round count on both Victory & Defeat!)
            _heroPlaqueBg = ScrapUi.Panel("WavesSurvivedPlaque", panel, 0, 122, 880, 158, Theme.CreamCard);
            _heroPlaqueRt = _heroPlaqueBg.rectTransform;
            Transform hb = _heroPlaqueBg.transform.Find("MB_ComicBorder");
            _heroPlaqueBorder = hb != null ? hb.GetComponent<Image>() : null;

            GameObject glowObj = new GameObject("PlaqueGlow", typeof(RectTransform));
            glowObj.transform.SetParent(_heroPlaqueBg.transform, false);
            RectTransform gRt = glowObj.GetComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(6f, 6f);
            gRt.offsetMax = new Vector2(-6f, -6f);
            _heroGlow = glowObj.AddComponent<Image>();
            _heroGlow.sprite = Theme.CardFillSprite;
            _heroGlow.type = Image.Type.Sliced;
            _heroGlow.color = new Color(1f, 0.85f, 0.22f, 0.18f);
            _heroGlow.raycastTarget = false;

            _heroBadgeBg = ScrapUi.Panel("WaveReachedBadge", _heroPlaqueBg.transform, 0, 48, 390, 36, Theme.ArcadeBlue, true);
            _heroBadgeText = ScrapUi.Text("WaveReachedText", _heroBadgeBg.transform, 0, 0, 360, 32, 23, Color.white);

            _heroSurvivedText = ScrapUi.Text("WavesSurvivedValue", _heroPlaqueBg.transform, 0, 2, 840, 56, 48, Theme.InkNavy, outline: false);
            Theme.ApplyCrispTextOutline(_heroSurvivedText, 0.20f, Theme.InkNavy, true, 0.04f);

            // Visual Wave Progress Pips row (1..10) + Endless Infinity pill
            _pipsRoot = new GameObject("WaveProgressPips", typeof(RectTransform));
            _pipsRoot.transform.SetParent(_heroPlaqueBg.transform, false);
            RectTransform prt = _pipsRoot.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = new Vector2(0f, -46f);
            prt.sizeDelta = new Vector2(820f, 34f);

            for (int i = 0; i < MaxWavePips; i++)
            {
                Image pip = ScrapUi.Panel("WavePip_" + (i + 1), _pipsRoot.transform, 0, 0, 56, 30, Theme.NavyDeep, true);
                _wavePips[i] = pip;
                _wavePipNums[i] = ScrapUi.Text("Num", pip.transform, 0, 0, 50, 28, 22, Color.white, outline: false);
                _wavePipNums[i].fontStyle = FontStyles.Bold;
                _wavePipNums[i].SetText("{0}", i + 1);
            }

            _endlessBadge = ScrapUi.Panel("EndlessSurvivedBadge", _heroPlaqueBg.transform, 0, -46, 320, 32, Theme.RoyalPurpleDark, true);
            _endlessBadgeText = ScrapUi.Text("EndlessText", _endlessBadge.transform, 0, 0, 290, 28, 20, Theme.SunGold);
            _endlessBadge.gameObject.SetActive(false);

            // 6. Compact Stats Row (Kills + Scrap) + Reactor Integrity Bar
            _kills = Stat(panel, "Kills", -224, -18, 424, 70, Theme.HotCrimson);
            _scrap = Stat(panel, "Scrap", 224, -18, 424, 70, Theme.SunGold);

            _reactorFill = ScrapUi.Bar(panel, -98, 872, 44);
            _reactor = ScrapUi.Text("Reactor", panel, 0, -98, 820, 38, 30, Color.white);

            // 7. 3 Action Buttons + Controls Hint
            Vector2 center = Vector2.one * .5f;
            for (int i = 0; i < _buttons.Length; i++)
            {
                int choice = i;
                _buttons[i] = Theme.CreateComicButton("Choice " + i, panel, center, center, center,
                    Vector2.zero, new Vector2(272, 74), Theme.CreamCard, "", 30, Theme.InkNavy,
                    () => Choose(choice), out _buttonFaces[i], out _labels[i]);
                _buttons[i].navigation = new Navigation { mode = Navigation.Mode.None };
                Transform bb = _buttons[i].transform.Find("MB_ComicBorder");
                _buttonBorders[i] = bb != null ? bb.GetComponent<Image>() : null;
            }

            _hint = ScrapUi.Text("ControlsHint", panel, 0, -278, 860, 30, 19, Theme.SoftSlate, outline: false);

            // 8. Impact / Celebration Flash Overlay
            _flash = ScrapUi.Graphic("ScrapResultFlash", transform, 0, 0, 0, 0);
            _flash.rectTransform.anchorMin = Vector2.zero;
            _flash.rectTransform.anchorMax = Vector2.one;
            _flash.raycastTarget = false;
            _flash.color = Color.clear;

            // 9. AudioSource routed through MotorBrawl SFX mixer (plays cleanly even if timeScale == 0)
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.ignoreListenerPause = true;
            AudioManager.ConfigureExternalSfxSource(_audioSource, 0.24f);
        }

        private static RectTransform BuildHazardStrip(Transform parent, string name, bool topEdge, out GameObject maskObj)
        {
            maskObj = new GameObject(name + "_Mask", typeof(RectTransform));
            maskObj.transform.SetParent(parent, false);
            RectTransform mRt = maskObj.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0f, topEdge ? 1f : 0f);
            mRt.anchorMax = new Vector2(1f, topEdge ? 1f : 0f);
            mRt.pivot = new Vector2(0.5f, topEdge ? 1f : 0f);
            mRt.anchoredPosition = new Vector2(0f, topEdge ? -12f : 10f);
            mRt.sizeDelta = new Vector2(-28f, 14f);
            maskObj.AddComponent<RectMask2D>();

            GameObject strip = new GameObject(name, typeof(RectTransform));
            strip.transform.SetParent(maskObj.transform, false);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(1060f, 14f);
            Image img = strip.AddComponent<Image>();
            img.sprite = Theme.HazardStripeSprite;
            img.type = Image.Type.Tiled;
            img.color = new Color(1f, 0.78f, 0.16f, 0.80f);
            img.raycastTarget = false;
            return sRt;
        }

        private static TextMeshProUGUI Stat(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            Image box = ScrapUi.Panel(name, parent, x, y, w, h, Theme.NavyDeep);
            return ScrapUi.Text("Value", box.transform, 0, 0, w - 24, h - 10, 32, color);
        }

        public void Show(bool victory, string reasonKey, int waveReached, int totalWaves, int totalKills,
            int totalScrapEarned, float reactorHpRatio, bool canRetryWave, int retriesRemaining = 0)
        {
            _victory = victory;
            _reasonKey = reasonKey;
            _waveReached = Mathf.Max(1, waveReached);
            _totalWaves = totalWaves;
            _totalKills = totalKills;
            _earned = totalScrapEarned;
            _retriesRemaining = retriesRemaining;
            _targetReactorRatio = Mathf.Clamp01(reactorHpRatio);
            _displayReactorRatio = 0f;
            _percent = Mathf.CeilToInt(_targetReactorRatio * 100);
            _animElapsed = 0f;

            // Theme colors & framing for Victory vs Defeat
            _shade.color = victory ? new Color(.03f, .05f, .13f, .82f) : new Color(.11f, .025f, .05f, .86f);
            _sunburst.color = victory ? new Color(1f, 0.85f, 0.22f, 0.56f) : new Color(0.95f, 0.20f, 0.26f, 0.38f);
            _ribbon.color = victory ? Theme.EmeraldDark : Theme.HotCrimson;
            if (_panelBorder != null) _panelBorder.color = victory ? Theme.SunGold : Theme.HotCrimson;
            if (_heroPlaqueBg != null) _heroPlaqueBg.color = victory ? new Color(1f, 0.95f, 0.76f, 1f) : new Color(0.11f, 0.045f, 0.16f, 0.98f);
            if (_heroGlow != null) _heroGlow.color = victory ? new Color(1f, 0.86f, 0.22f, 0.18f) : new Color(0.95f, 0.20f, 0.28f, 0.12f);
            if (_heroPlaqueBorder != null) _heroPlaqueBorder.color = victory ? Theme.SunGold : new Color(1f, 0.34f, 0.22f, 1f);
            if (_heroBadgeBg != null) _heroBadgeBg.color = victory ? Theme.Emerald : Theme.HotCrimson;
            if (_heroSurvivedText != null) _heroSurvivedText.color = victory ? Theme.InkNavy : Theme.SunGold;

            if (_hazardTopMask != null) _hazardTopMask.SetActive(!victory);
            if (_hazardBotMask != null) _hazardBotMask.SetActive(!victory);

            for (int s = 0; s < 3; s++)
            {
                _starPopped[s] = false;
                if (_victoryStars[s] != null)
                {
                    _victoryStars[s].gameObject.SetActive(victory);
                    _victoryStars[s].localScale = Vector3.zero;
                }
            }

            _panelRt.localScale = Vector3.one * (victory ? 0.55f : 1.08f);
            _ribbonRt.localScale = Vector3.one * 0.65f;
            _heroPlaqueRt.localScale = Vector3.one * 0.72f;
            _flash.color = victory ? new Color(1f, 0.94f, 0.65f, 0.28f) : new Color(0.96f, 0.20f, 0.18f, 0.26f);

            ScrapUi.Fill(_reactorFill, 0f, _targetReactorRatio < .25f ? Theme.HotCrimson : _targetReactorRatio < .55f ? Theme.SunGoldDark : Theme.Emerald);
            RefreshLabels();
            UpdateWavePips();
            ResetParticles(victory);

            bool isOnlineClient = IsOnlineClientSession;
            _first = canRetryWave ? 0 : 1;
            _buttons[0].gameObject.SetActive(canRetryWave);
            for (int i = _first; i < _buttons.Length; i++)
            {
                float x = (i - (_first + 2) * .5f) * 298f;
                ((RectTransform)_buttons[i].transform).anchoredPosition = new Vector2(x, -210f);
                _buttons[i].transform.localScale = Vector3.one;
                _buttons[i].interactable = !isOnlineClient;
            }

            IsOpen = true;
            _shownFrame = Time.frameCount;
            _stickHeld = false;
            gameObject.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Select(_first);

            if (_audioSource != null)
            {
                AudioClip stinger = victory ? CampaignResultAssets.VictoryFanfareClip : CampaignResultAssets.DefeatTromboneClip;
                if (stinger != null) _audioSource.PlayOneShot(stinger, 0.95f);
            }
        }

        private void UpdateWavePips()
        {
            bool endless = _totalWaves <= 0;
            if (_pipsRoot != null) _pipsRoot.SetActive(!endless);
            if (_endlessBadge != null) _endlessBadge.gameObject.SetActive(endless);
            if (endless) return;

            int count = Mathf.Clamp(_totalWaves, 1, MaxWavePips);
            int survived = ScrapCatalog.ComputeWavesSurvived(_victory, _waveReached);
            float pitch = count <= 5 ? 86f : 74f;
            float startX = -((count - 1) * pitch * 0.5f);

            for (int i = 0; i < MaxWavePips; i++)
            {
                bool show = i < count;
                _wavePips[i].gameObject.SetActive(show);
                if (!show) continue;

                int wNum = i + 1;
                RectTransform rt = _wavePips[i].rectTransform;
                rt.anchoredPosition = new Vector2(startX + i * pitch, 0f);
                bool cleared = wNum <= survived;
                bool fellHere = !_victory && wNum == _waveReached;
                rt.sizeDelta = fellHere ? new Vector2(62f, 34f) : new Vector2(56f, 30f);

                _wavePips[i].color = cleared
                    ? (wNum == count && _victory ? Theme.SunGold : Theme.Emerald)
                    : (fellHere ? Theme.HotCrimson : Theme.NavyDeep);
                _wavePipNums[i].color = (cleared && wNum == count && _victory) ? Theme.InkNavy : Color.white;
            }
        }

        private void ResetParticles(bool victory)
        {
            Color[] confettiPalette =
            {
                new Color(1.00f, 0.83f, 0.16f, 1f),
                new Color(1.00f, 0.36f, 0.16f, 1f),
                new Color(0.16f, 0.84f, 0.45f, 1f),
                new Color(0.18f, 0.62f, 1.00f, 1f),
                new Color(0.98f, 0.32f, 0.66f, 1f),
                new Color(1.00f, 0.98f, 0.90f, 1f),
            };

            Sprite confettiSpr = CampaignResultAssets.ConfettiSprite;
            Sprite starSpr = CampaignResultAssets.StarSprite;
            Sprite smokeSpr = CampaignResultAssets.SmokePuffSprite;

            int activeCount = victory ? ParticlePoolSize : 28;
            for (int i = 0; i < ParticlePoolSize; i++)
            {
                UiParticle p = _particles[i];
                if (p.Rect == null) continue;
                bool use = i < activeCount;
                p.Rect.gameObject.SetActive(use);
                if (!use) continue;

                if (victory)
                {
                    bool miniStar = (i % 5 == 0);
                    p.Rect.sizeDelta = miniStar ? new Vector2(22f, 22f) : new Vector2(22f, 11f);
                    p.Img.sprite = miniStar ? starSpr : confettiSpr;
                    p.Img.color = confettiPalette[i % confettiPalette.Length];
                    float side = (i % 2 == 0) ? -1f : 1f;
                    p.Pos = new Vector2(side * UnityEngine.Random.Range(280f, 480f), UnityEngine.Random.Range(-150f, 100f));
                    p.Vel = new Vector2(side * UnityEngine.Random.Range(140f, 520f) + UnityEngine.Random.Range(-160f, 160f), UnityEngine.Random.Range(420f, 920f));
                    p.Gravity = -760f;
                    p.Drag = 0.82f;
                    p.Angle = UnityEngine.Random.Range(0f, 360f);
                    p.AngularVel = UnityEngine.Random.Range(-360f, 360f);
                    p.FlipPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    p.FlipSpeed = UnityEngine.Random.Range(5f, 12f);
                    p.BaseScale = UnityEngine.Random.Range(0.75f, 1.30f);
                    p.MaxAlpha = 0.96f;
                    p.Age = 0f;
                    p.Lifetime = UnityEngine.Random.Range(2.8f, 5.0f);
                }
                else
                {
                    bool spark = (i % 3 == 0);
                    float sz = spark ? UnityEngine.Random.Range(13f, 22f) : UnityEngine.Random.Range(46f, 90f);
                    p.Rect.sizeDelta = new Vector2(sz, sz);
                    p.Img.sprite = spark ? starSpr : smokeSpr;
                    p.Img.color = spark
                        ? ((i % 2 == 0) ? new Color(1f, 0.45f, 0.14f, 0.92f) : new Color(1f, 0.82f, 0.20f, 0.92f))
                        : new Color(0.18f, 0.20f, 0.28f, 0.46f);
                    p.Pos = new Vector2(UnityEngine.Random.Range(-500f, 500f), UnityEngine.Random.Range(-310f, 70f));
                    p.Vel = spark
                        ? new Vector2(UnityEngine.Random.Range(-220f, 220f), UnityEngine.Random.Range(190f, 450f))
                        : new Vector2(UnityEngine.Random.Range(-45f, 45f), UnityEngine.Random.Range(60f, 145f));
                    p.Gravity = spark ? -380f : 14f;
                    p.Drag = spark ? 0.5f : 0.2f;
                    p.Angle = UnityEngine.Random.Range(0f, 360f);
                    p.AngularVel = spark ? UnityEngine.Random.Range(-280f, 280f) : UnityEngine.Random.Range(-35f, 35f);
                    p.FlipPhase = 0f;
                    p.FlipSpeed = 0f;
                    p.BaseScale = UnityEngine.Random.Range(0.75f, 1.25f);
                    p.MaxAlpha = p.Img.color.a;
                    p.Age = UnityEngine.Random.Range(0f, 1.2f);
                    p.Lifetime = UnityEngine.Random.Range(2.0f, 3.8f);
                }
                p.Rect.anchoredPosition = p.Pos;
                _particles[i] = p;
            }
        }

        private void RefreshLabels()
        {
            _title.text = _victory ? LocalizationManager.Get("scrap.result.victory", "VICTORY!")
                : LocalizationManager.Get("scrap.result.defeat", "DEFEAT");
            string fallback = _victory ? LocalizationManager.Get("scrap.result.complete", "ALL WAVES CLEARED!")
                : _percent == 0 ? LocalizationManager.Get("scrap.result.reactor_lost", "REACTOR DESTROYED")
                : LocalizationManager.Get("scrap.result.team_down", "TEAM DOWN");
            _reason.text = LocalizationManager.Get(_reasonKey, fallback);

            // Hero survived-waves count & reached-wave badge!
            int survived = ScrapCatalog.ComputeWavesSurvived(_victory, _waveReached);
            string wavePair = ScrapCatalog.FormatWaveLabel(LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}"), _waveReached, _totalWaves);
            _heroBadgeText.text = _victory
                ? wavePair
                : string.Format(LocalizationManager.Get("scrap.result.reached_wave", "STOPPED AT {0}"), wavePair);

            if (_victory)
            {
                string fmt = survived == 1
                    ? LocalizationManager.Get("scrap.result.cleared_one", "{0} WAVE CLEARED!")
                    : LocalizationManager.Get("scrap.result.cleared_many", "{0} WAVES CLEARED!");
                _heroSurvivedText.text = string.Format(fmt, survived);
            }
            else
            {
                string fmt = survived == 1
                    ? LocalizationManager.Get("scrap.result.survived_one", "{0} WAVE SURVIVED")
                    : LocalizationManager.Get("scrap.result.survived_many", "{0} WAVES SURVIVED");
                _heroSurvivedText.text = string.Format(fmt, survived);
            }

            if (_endlessBadgeText != null)
                _endlessBadgeText.text = LocalizationManager.Get("scrap.result.endless_tag", "∞  ENDLESS SURVIVAL");

            _kills.SetText(LocalizationManager.Get("scrap.result.kills", "KILLS {0}"), _totalKills);
            _scrap.SetText(LocalizationManager.Get("scrap.result.earned", "SCRAP +{0}"), _earned);
            _reactor.SetText(LocalizationManager.Get("scrap.reactor", "REACTOR") + "   {0}%", _percent);
            string retryBase = LocalizationManager.Get("scrap.result.retry", "RETRY WAVE");
            _labels[0].text = _retriesRemaining > 0 ? $"{retryBase} ({_retriesRemaining})" : retryBase;
            if (IsOnlineClientSession)
            {
                // F-269 (#17): Clearly inform Online Clients that Host controls Play Again / Back to Lobby!
                _labels[1].text = LocalizationManager.Get("scrap.result.waiting_host", "WAITING FOR HOST...");
                _labels[2].text = LocalizationManager.Get("scrap.result.host_controls", "HOST CONTROLS LOBBY");
                if (_hint != null)
                    _hint.text = LocalizationManager.Get("scrap.result.waiting_host_hint", "WAITING FOR HOST TO CONTINUE...");
            }
            else
            {
                _labels[1].text = LocalizationManager.Get("scrap.result.again", LocalizationManager.Get("PLAY AGAIN", "PLAY AGAIN"));
                _labels[2].text = LocalizationManager.Get("scrap.result.lobby", LocalizationManager.Get("BACK TO LOBBY", "BACK TO LOBBY"));
                if (_hint != null)
                    _hint.text = LocalizationManager.TranslateText("D-PAD / ARROWS: Move  |  A / ENTER: Select");
            }
        }

        private void Select(int index)
        {
            _selected = index;
            for (int i = _first; i < _buttons.Length; i++)
            {
                bool sel = i == index;
                _buttonFaces[i].color = sel ? Theme.SunGold : Theme.CreamCard;
                if (_buttonBorders[i] != null)
                    _buttonBorders[i].color = sel ? Color.white : Theme.InkNavy;
                if (!sel) _buttons[i].transform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (InGameMenu.IsPauseOpenStatic) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) dt = 0.016f;
            _animElapsed += dt;
            AnimateVisuals(dt);

            if (Time.frameCount == _shownFrame) return;

            Keyboard kb = Keyboard.current;
            bool left = kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame);
            bool right = kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame);
            bool accept = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            bool held = false;
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad pad = pads[i];
                float x = pad.leftStick.x.ReadValue();
                held |= Mathf.Abs(x) > .55f;
                left |= pad.dpad.left.wasPressedThisFrame || (!_stickHeld && x < -.55f);
                right |= pad.dpad.right.wasPressedThisFrame || (!_stickHeld && x > .55f);
                accept |= pad.buttonSouth.wasPressedThisFrame;
            }
            _stickHeld = held;
            if (left != right)
            {
                int next = _selected + (left ? -1 : 1);
                Select(next < _first ? 2 : next > 2 ? _first : next);
            }
            if (accept) Choose(_selected);
        }

        private void AnimateVisuals(float dt)
        {
            // 1. Flash fade-out
            if (_flash != null)
            {
                float ft = Mathf.Clamp01(1f - _animElapsed / 0.20f);
                Color c = _flash.color;
                _flash.color = new Color(c.r, c.g, c.b, ft * ft * (_victory ? 0.26f : 0.24f));
            }

            // 2. Rotating sunburst / spotlight rays
            if (_sunburstRt != null)
            {
                _sunburstRt.Rotate(0f, 0f, (_victory ? 20f : -10f) * dt);
                float rScale = EaseOutBack(Mathf.Clamp01(_animElapsed / 0.40f)) * (1f + Mathf.Sin(_animElapsed * 2.2f) * 0.035f);
                _sunburstRt.localScale = Vector3.one * Mathf.Max(0.01f, rScale);
            }

            // 3. Card pop-in (Victory) or dramatic slam + shake (Defeat)
            if (_panelRt != null)
            {
                if (_victory)
                {
                    float u = Mathf.Clamp01(_animElapsed / 0.22f);
                    _panelRt.localScale = Vector3.one * EaseOutBack(u, 1.65f);
                    _panelRt.anchoredPosition = _panelRestPos;
                }
                else
                {
                    float slamU = Mathf.Clamp01(_animElapsed / 0.16f);
                    float yDrop = (1f - slamU * slamU) * 84f;
                    float sc = Mathf.Lerp(1.10f, 1.0f, slamU);
                    float sx = 0f, sy = 0f;
                    if (_animElapsed > 0.08f && _animElapsed < 0.40f)
                    {
                        float st = _animElapsed - 0.08f;
                        float decay = Mathf.Exp(-st * 10.5f);
                        sx = Mathf.Sin(st * 58f) * 14f * decay;
                        sy = Mathf.Cos(st * 44f) * 5f * decay;
                    }
                    _panelRt.localScale = Vector3.one * sc;
                    _panelRt.anchoredPosition = _panelRestPos + new Vector2(sx, yDrop + sy);
                }
            }

            // 4. Ribbon + Hero Waves Survived plaque snappy spring-in + gentle shimmer
            if (_ribbonRt != null)
                _ribbonRt.localScale = Vector3.one * Mathf.Lerp(0.65f, 1f, EaseOutBack(Mathf.Clamp01(_animElapsed / 0.18f), 1.55f));
            if (_heroPlaqueRt != null)
                _heroPlaqueRt.localScale = Vector3.one * Mathf.Lerp(0.72f, 1f, EaseOutBack(Mathf.Clamp01(_animElapsed / 0.20f), 1.45f));
            if (_heroGlow != null)
            {
                float pulse = 0.14f + 0.14f * (0.5f + 0.5f * Mathf.Sin(_animElapsed * 4.2f));
                Color gc = _heroGlow.color;
                _heroGlow.color = new Color(gc.r, gc.g, gc.b, pulse);
            }

            // 5. Three staggered Victory stars popping in with chimes!
            if (_victory)
            {
                for (int s = 0; s < 3; s++)
                {
                    float startAt = 0.04f + s * 0.06f;
                    if (_animElapsed >= startAt && _victoryStars[s] != null)
                    {
                        if (!_starPopped[s])
                        {
                            _starPopped[s] = true;
                            if (_audioSource != null && CampaignResultAssets.StarPopClip != null)
                            {
                                _audioSource.pitch = 1.0f + s * 0.16f;
                                _audioSource.PlayOneShot(CampaignResultAssets.StarPopClip, 0.65f);
                                _audioSource.pitch = 1.0f;
                            }
                        }
                        float u = Mathf.Clamp01((_animElapsed - startAt) / 0.20f);
                        float sc = EaseOutBack(u, 2.0f) * (s == 1 ? 1.18f : 0.96f) * (1f + Mathf.Sin(_animElapsed * 3.6f + s) * 0.045f);
                        _victoryStars[s].localScale = Vector3.one * sc;
                        float tilt = (s == 0 ? 10f : (s == 2 ? -10f : 0f)) + Mathf.Sin(_animElapsed * 2.4f + s) * 3.5f;
                        _victoryStars[s].localRotation = Quaternion.Euler(0f, 0f, tilt);
                    }
                }
            }
            else
            {
                // Scrolling hazard caution strips on Defeat
                if (_hazardTopRt != null)
                    _hazardTopRt.anchoredPosition = new Vector2(Mathf.Repeat(_animElapsed * 44f, 64f) - 32f, _hazardTopRt.anchoredPosition.y);
                if (_hazardBotRt != null)
                    _hazardBotRt.anchoredPosition = new Vector2(-Mathf.Repeat(_animElapsed * 44f, 64f) + 32f, _hazardBotRt.anchoredPosition.y);
            }

            // 6. Smooth animated Reactor HP bar fill
            if (Mathf.Abs(_displayReactorRatio - _targetReactorRatio) > 0.002f)
            {
                _displayReactorRatio = Mathf.MoveTowards(_displayReactorRatio, _targetReactorRatio, dt * 1.45f);
                ScrapUi.Fill(_reactorFill, _displayReactorRatio,
                    _targetReactorRatio < .25f ? Theme.HotCrimson : _targetReactorRatio < .55f ? Theme.SunGoldDark : Theme.Emerald);
            }

            // 7. Gentle pulsing scale on currently focused button
            if (_selected >= _first && _selected < _buttons.Length && _buttons[_selected] != null)
            {
                float p = 1.035f + 0.03f * (0.5f + 0.5f * Mathf.Sin(_animElapsed * 5.0f));
                _buttons[_selected].transform.localScale = Vector3.one * p;
            }

            // 8. Live UI confetti / wreck smoke & sparks
            int activeCount = _victory ? ParticlePoolSize : 28;
            for (int i = 0; i < activeCount; i++)
            {
                UiParticle p = _particles[i];
                if (p.Rect == null || !p.Rect.gameObject.activeSelf) continue;

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Age = 0f;
                    if (_victory)
                    {
                        p.Pos = new Vector2(UnityEngine.Random.Range(-880f, 880f), UnityEngine.Random.Range(520f, 680f));
                        p.Vel = new Vector2(UnityEngine.Random.Range(-70f, 70f), UnityEngine.Random.Range(-180f, -80f));
                    }
                    else
                    {
                        p.Pos = new Vector2(UnityEngine.Random.Range(-500f, 500f), UnityEngine.Random.Range(-300f, -120f));
                        p.Vel = new Vector2(UnityEngine.Random.Range(-55f, 55f), UnityEngine.Random.Range(75f, 195f));
                    }
                }

                p.Vel.y += p.Gravity * dt;
                p.Vel *= Mathf.Clamp01(1f - p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.Angle += p.AngularVel * dt;
                p.FlipPhase += p.FlipSpeed * dt;

                p.Rect.anchoredPosition = p.Pos;
                p.Rect.localRotation = Quaternion.Euler(0f, 0f, p.Angle);
                float flipX = _victory ? Mathf.Lerp(0.28f, 1.0f, Mathf.Abs(Mathf.Cos(p.FlipPhase))) : 1f;
                p.Rect.localScale = new Vector3(p.BaseScale * flipX, p.BaseScale, 1f);

                float fadeIn = Mathf.Clamp01(p.Age / 0.14f);
                float fadeOut = Mathf.Clamp01((p.Lifetime - p.Age) / 0.55f);
                Color pc = p.Img.color;
                p.Img.color = new Color(pc.r, pc.g, pc.b, p.MaxAlpha * fadeIn * fadeOut);
                _particles[i] = p;
            }
        }

        private static float EaseOutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t);
            float f = t - 1f;
            return 1f + (overshoot + 1f) * f * f * f + overshoot * f * f;
        }

        private void Choose(int index)
        {
            if (!IsOpen || index < _first || IsOnlineClientSession) return;
            Hide();
            _actions[index]?.Invoke();
        }

        public void Hide()
        {
            IsOpen = false;
            gameObject.SetActive(false);
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            if (IsOpen) RefreshLabels();
        }

        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
    }
}
