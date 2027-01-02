using System.Collections;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.HotPotato
{
    /// <summary>
    /// Scene controller for Hot Potato mode inside ProceduralMapSceneTest.
    /// Integrates HotPotatoEngine with PlayersManager, VehicleTriggerAndCollisionEvents,
    /// PlayersHUD, RoundManager, on-car bomb visuals, and the stylized Cartoon Bomb Fuse HUD.
    /// </summary>
    public class HotPotatoManager : MonoBehaviour
    {
        public static HotPotatoManager Instance { get; private set; }

        public HotPotatoEngine Engine { get; private set; }
        public bool NetworkClientMirror { get; set; }
        public bool IsActive => Engine != null && !Engine.RoundFinished && _bombStarted;
        public int CurrentHolderId => Engine != null ? Engine.BombHolderId : -1;
        public float TimeRemaining => Engine != null ? Engine.BombTimeRemaining : 0f;
        public float PassCooldownRemaining => Engine != null ? Engine.PassCooldownRemaining : 0f;

        private PlayersManager _playersManager;
        private PlayersHUDManager _hudManager;
        private HotPotatoBombVisual _bombVisual;
        private bool _bombStarted;
        private int _lastUrgentBeepSecond = -1;

        // Stylized Cartoon Bomb Fuse HUD widgets
        private GameObject _hudCanvasObj;
        private RectTransform _bannerRect;
        private Image _bannerBackground;
        private Image _headerRibbonBg;
        private TextMeshProUGUI _ruleBadgeText;
        private RectTransform _bombMedallionRect;
        private Image _bombSparkOuter;
        private Image _bombSparkCore;
        private Image _holderBadgeBg;
        private TextMeshProUGUI _holderBadgeText;
        private TextMeshProUGUI _holderText;
        private TextMeshProUGUI _subtitleText;
        private TextMeshProUGUI _timerText;
        private RectTransform _timerTextRect;
        private Image _timerFillBar;
        private RectTransform _fuseSparkRect;
        private Image _fuseSparkImg;
        private Image[] _dangerEdgeGlows;

        private float _passPopTimer;
        private int _lastDisplayedHolder = -1;
        private string _lastHolderMsg;
        private string _lastSubtitleMsg;
        private string _lastTimerMsg;
        private FinishRoundMenu _finishMenu;
        private GameObject _pauseMenuSet;
        private Image _tutorialImg;
        private float _nextModalLookupTime;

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
            CartoonUITheme.RefreshFontCache();
            InitializeForScene();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_bombVisual != null) Destroy(_bombVisual.gameObject);
            if (_hudCanvasObj != null) Destroy(_hudCanvasObj);
        }

        public void InitializeForScene(int? seed = null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;

            _playersManager = pmObj.GetComponent<PlayersManager>();
            if (_playersManager == null) return;

            GameObject hudObj = GameObject.Find("HUD");
            if (hudObj != null)
                _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();

            if (_playersManager.players == null || _playersManager.players.Length < 2)
                return;

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool useExplicitSlots = (onlineNet != null && onlineNet.IsOnlineSessionActive) || _playersManager.HasExplicitLocalSlotLayout;

            int count = Mathf.Clamp(_playersManager.numOfPlayers, 2, _playersManager.players.Length);
            if (useExplicitSlots)
            {
                int maxSlot = 1;
                for (int i = 0; i < _playersManager.players.Length; i++)
                {
                    if (_playersManager.IsSlotActiveForCurrentSession(i) && i > maxSlot)
                        maxSlot = i;
                }
                count = Mathf.Clamp(maxSlot + 1, 2, _playersManager.players.Length);
            }

            int startingLives = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.LoseLife ? 3 : 1;

            // Infinite respawns on falling off the map: lives are only affected by bomb detonation.
            for (int i = 0; i < _playersManager.players.Length; i++)
            {
                if (!useExplicitSlots && i >= count) break;
                if (useExplicitSlots && !_playersManager.IsSlotActiveForCurrentSession(i)) continue;
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;
                VehicleTriggerAndCollisionEvents events = p.GetComponent<VehicleTriggerAndCollisionEvents>();
                if (events != null)
                {
                    events.infiniteLifes = true;
                }
            }

            Engine = new HotPotatoEngine();
            Engine.Initialize(
                count,
                startingLives,
                GameModeConfig.HotPotatoRule,
                GameModeConfig.HotPotatoBombDuration,
                GameModeConfig.HotPotatoPassCooldown,
                seed);

            Engine.OnBombAssigned += HandleBombAssigned;
            Engine.OnBombPassed += HandleBombPassed;
            Engine.OnBombExploded += HandleBombExploded;
            Engine.OnWinnerDetermined += HandleWinnerDetermined;

            if (_bombVisual == null)
                _bombVisual = HotPotatoBombVisual.Create();
            _bombVisual.Detach();

            BuildHudBanner();
            _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
            UpdateBannerDisplay(-1, "GET READY!", "RAM RIVALS TO PASS THE BOMB!", "READY", GameModeConfig.HotPotatoBombDuration, 1f);
        }

        private void LateUpdate()
        {
            if (_bannerRect == null) return;
            if ((_finishMenu == null || _tutorialImg == null || _pauseMenuSet == null) && Time.unscaledTime >= _nextModalLookupTime)
            {
                _nextModalLookupTime = Time.unscaledTime + 0.75f;
                if (_finishMenu == null) _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
                if (_tutorialImg == null)
                {
                    TutorialWindow tw = FindObjectOfType<TutorialWindow>(true);
                    if (tw != null) _tutorialImg = tw.GetComponent<Image>();
                }
                if (_pauseMenuSet == null)
                {
                    InGameMenu igm = FindObjectOfType<InGameMenu>(true);
                    if (igm != null)
                    {
                        Transform ms = igm.transform.Find("MenuSet");
                        if (ms != null) _pauseMenuSet = ms.gameObject;
                    }
                }
            }
            bool hideForModal = (_finishMenu != null && _finishMenu.gameObject.activeInHierarchy)
                || (_pauseMenuSet != null && _pauseMenuSet.activeInHierarchy)
                || (_tutorialImg != null && _tutorialImg.enabled && _tutorialImg.gameObject.activeInHierarchy);
            if (_bannerRect.gameObject.activeSelf == hideForModal)
                _bannerRect.gameObject.SetActive(!hideForModal);
        }

        public void StartHotPotatoNow(int? forcedHolderId = null)
        {
            if (Engine == null)
                InitializeForScene();
            if (Engine == null || _bombStarted) return;

            _bombStarted = true;
            _lastUrgentBeepSecond = -1;
            Engine.StartNewBomb(forcedHolderId);
        }

        private void Update()
        {
            if (_passPopTimer > 0f)
                _passPopTimer = Mathf.Max(0f, _passPopTimer - Time.unscaledDeltaTime * 3.5f);

            if (NetworkClientMirror) return;
            if (Engine == null || _playersManager == null) return;

            if (!_bombStarted)
            {
                int limit = _playersManager.players != null ? Mathf.Min(4, _playersManager.players.Length) : 0;
                for (int i = 0; i < limit; i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
                    if (pv != null && pv.raceStarted)
                    {
                        StartHotPotatoNow();
                        break;
                    }
                }
                AnimateBombVisualElements(GameModeConfig.HotPotatoBombDuration, 1f);
                return;
            }

            if (Engine.RoundFinished) return;

            Engine.Tick(Time.deltaTime);

            if (Engine.BombHolderId >= 0)
            {
                float timeLeft = Engine.BombTimeRemaining;
                float total = Engine.BombDuration;
                float normalized = total > 0f ? Mathf.Clamp01(timeLeft / total) : 0f;

                if (_bombVisual != null)
                    _bombVisual.UpdateState(timeLeft, total, Engine.PassCooldownRemaining);

                string sub = timeLeft <= 4f
                    ? "DANGER! RAM SOMEONE NOW!"
                    : "RAM RIVALS TO PASS THE BOMB!";

                UpdateBannerDisplay(
                    Engine.BombHolderId,
                    "HAS THE BOMB!",
                    sub,
                    timeLeft.ToString("0.0") + "s",
                    timeLeft,
                    normalized);

                // Urgent countdown beep during final 3 seconds
                int wholeSec = Mathf.CeilToInt(timeLeft);
                if (wholeSec <= 3 && wholeSec >= 1 && wholeSec != _lastUrgentBeepSecond)
                {
                    _lastUrgentBeepSecond = wholeSec;
                    PlaySfxSafe("CountdownNumbers_SFX", 1.15f + (3 - wholeSec) * 0.15f);
                }
            }
        }

        public void ApplyNetworkSnapshot(bool active, int holderId, float timeLeft, float passCooldown)
        {
            NetworkClientMirror = true;
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_bombVisual == null)
                _bombVisual = HotPotatoBombVisual.Create();
            if (_hudCanvasObj == null)
                BuildHudBanner();

            _bombStarted = active;
            float total = Mathf.Max(1f, GameModeConfig.HotPotatoBombDuration);
            float normalized = Mathf.Clamp01(timeLeft / total);

            if (active && holderId >= 0 && _playersManager != null)
            {
                Transform holder = _playersManager.GetPlayer(holderId);
                if (holder != null && !_bombVisual.transform.IsChildOf(holder))
                {
                    _passPopTimer = 1f;
                    _bombVisual.AttachToCar(holder);
                }
                _bombVisual.UpdateState(timeLeft, total, passCooldown);

                string sub = timeLeft <= 4f
                    ? "DANGER! RAM SOMEONE NOW!"
                    : "RAM RIVALS TO PASS THE BOMB!";
                UpdateBannerDisplay(holderId, "HAS THE BOMB!", sub, timeLeft.ToString("0.0") + "s", timeLeft, normalized);
            }
            else
            {
                _bombVisual.Detach();
                UpdateBannerDisplay(-1, "GET READY!", "SYNCED WITH HOST", "READY", total, 1f);
            }
        }

        public bool NotifyPlayerCollision(int playerA, int playerB)
        {
            if (Engine == null || !_bombStarted || Engine.RoundFinished)
                return false;
            return Engine.TryPassOnCollision(playerA, playerB);
        }

        public void NotifyPlayerRespawnedFromFall(int playerId)
        {
            if (Engine == null) return;
            bool stillHoldsBomb = Engine.HandleFallRespawn(playerId);
            if (stillHoldsBomb && _bombVisual != null && _playersManager != null)
            {
                Transform holderTransform = _playersManager.GetPlayer(playerId);
                if (holderTransform != null)
                    _bombVisual.AttachToCar(holderTransform);
            }
        }

        public Transform GetBombHolderTransform()
        {
            if (Engine == null || Engine.BombHolderId < 0 || _playersManager == null)
                return null;
            return _playersManager.GetPlayer(Engine.BombHolderId);
        }

        private void HandleBombAssigned(int holderId, float duration)
        {
            _lastUrgentBeepSecond = -1;
            _passPopTimer = 1f;
            if (_playersManager == null) return;
            Transform holder = _playersManager.GetPlayer(holderId);
            if (holder != null && _bombVisual != null)
            {
                _bombVisual.AttachToCar(holder);
            }
            UpdateBannerDisplay(holderId, "HAS THE BOMB!", "RAM RIVALS TO PASS THE BOMB!", duration.ToString("0.0") + "s", duration, 1f);
        }

        private void HandleBombPassed(int fromId, int toId)
        {
            _passPopTimer = 1f;
            PlaySfxSafe("Hit_SFX", 1.25f);
            if (_playersManager == null) return;
            Transform newHolder = _playersManager.GetPlayer(toId);
            if (newHolder != null && _bombVisual != null)
            {
                _bombVisual.AttachToCar(newHolder);
            }
        }

        private void HandleBombExploded(int holderId, bool eliminated, int remainingLives)
        {
            _passPopTimer = 1f;
            PlaySfxSafe("ExplodingBarrel_SFX");

            if (_playersManager == null) return;
            Transform holder = _playersManager.GetPlayer(holderId);
            if (holder == null) return;

            HotPotatoBombVisual.SpawnExplosionBurst(holder.position);

            PlayerVehicleScript vehicle = holder.GetComponent<PlayerVehicleScript>();
            if (vehicle != null)
            {
                if (vehicle.vehicleRB != null)
                {
                    vehicle.vehicleRB.AddForce(Vector3.up * 22f, ForceMode.VelocityChange);
                }
                vehicle.lifes = remainingLives;
            }

            if (_hudManager == null)
            {
                GameObject hudObj = GameObject.Find("HUD");
                if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();
            }

            if (_hudManager != null)
            {
                PlayersHUD pHud = _hudManager.GetPlayerHUD(holderId);
                if (pHud != null)
                {
                    pHud.LoseHeldModifier();
                    pHud.UpdateLifes(remainingLives);
                }
            }
            RandomModifierGet heldMod = holder.GetComponent<RandomModifierGet>();
            if (heldMod != null)
                heldMod.ResetModifiers();

            if (eliminated)
            {
                PlaySfxSafe("PlayerEliminated_SFX");
                VehicleTriggerAndCollisionEvents.NotifyExternalElimination(holderId);
                if (_bombVisual != null) _bombVisual.Detach();
                if (holder.parent != null)
                    holder.parent.gameObject.SetActive(false);
                else
                    holder.gameObject.SetActive(false);
            }
        }

        private void HandleWinnerDetermined(int winnerId)
        {
            if (_bombVisual != null) _bombVisual.Detach();
            UpdateBannerDisplay(winnerId, "SURVIVED!", "HOT POTATO CHAMPION!", "WIN!", 0f, 0f);
            // Keep screen clean once the victory podium modal appears
            if (_dangerEdgeGlows != null)
            {
                for (int i = 0; i < _dangerEdgeGlows.Length; i++)
                    if (_dangerEdgeGlows[i] != null) _dangerEdgeGlows[i].color = new Color(1f, 0.14f, 0.10f, 0f);
            }
        }

        private static void PlaySfxSafe(string sfxName, float customPitch = -1f)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX(sfxName, customPitch);
        }

        private Color ResolvePlayerColor(int playerId)
        {
            if (playerId < 0) return CartoonUITheme.HotOrange;
            if (_playersManager != null)
            {
                Transform p = _playersManager.GetPlayer(playerId);
                if (p != null && p.childCount > 0 && p.GetChild(0).childCount > 0)
                {
                    MeshRenderer mr = p.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null)
                    {
                        Color c = UseGradientMaterials.GetColor(mr.sharedMaterial.name);
                        if (c.r + c.g + c.b > 0.15f)
                            return new Color(c.r, c.g, c.b, 1f);
                    }
                }
            }
            return CartoonUITheme.GetPlayerAccentColor(playerId);
        }

        private void BuildHudBanner()
        {
            if (_hudCanvasObj != null) return;

            _hudCanvasObj = new GameObject("HotPotatoHUDCanvas");
            Canvas canvas = _hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            CanvasScaler scaler = _hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Subtle urgent edge glow strips (invisible until final 3.5 seconds, zero center obstruction)
            _dangerEdgeGlows = new Image[4];
            Vector2[] edgeMin = { new Vector2(0, 0), new Vector2(0.975f, 0), new Vector2(0, 0.965f), new Vector2(0, 0) };
            Vector2[] edgeMax = { new Vector2(0.025f, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.035f) };
            for (int e = 0; e < 4; e++)
            {
                GameObject edgeObj = new GameObject($"DangerEdge_{e}");
                edgeObj.transform.SetParent(_hudCanvasObj.transform, false);
                RectTransform eRt = edgeObj.AddComponent<RectTransform>();
                eRt.anchorMin = edgeMin[e];
                eRt.anchorMax = edgeMax[e];
                eRt.offsetMin = Vector2.zero;
                eRt.offsetMax = Vector2.zero;
                Image eImg = edgeObj.AddComponent<Image>();
                eImg.color = new Color(1f, 0.14f, 0.10f, 0f);
                eImg.raycastTarget = false;
                _dangerEdgeGlows[e] = eImg;
            }

            // Top-center Cartoon Bomb Fuse Dashboard card
            GameObject panel = new GameObject("HotPotatoBanner");
            panel.transform.SetParent(_hudCanvasObj.transform, false);
            _bannerRect = panel.AddComponent<RectTransform>();
            _bannerRect.anchorMin = new Vector2(0.5f, 1f);
            _bannerRect.anchorMax = new Vector2(0.5f, 1f);
            _bannerRect.pivot = new Vector2(0.5f, 1f);
            _bannerRect.anchoredPosition = new Vector2(0f, -22f);
            _bannerRect.sizeDelta = new Vector2(676f, 128f);

            _bannerBackground = panel.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_bannerBackground, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -8f, addInkBorder: true);

            // Top fiery mode/rule ribbon perched over the top border
            GameObject headerRibbon = new GameObject("RuleRibbon");
            headerRibbon.transform.SetParent(panel.transform, false);
            RectTransform hrRt = headerRibbon.AddComponent<RectTransform>();
            hrRt.anchorMin = new Vector2(0.5f, 1f);
            hrRt.anchorMax = new Vector2(0.5f, 1f);
            hrRt.pivot = new Vector2(0.5f, 0.5f);
            hrRt.anchoredPosition = new Vector2(0f, 2f);
            hrRt.sizeDelta = new Vector2(360f, 34f);
            _headerRibbonBg = headerRibbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_headerRibbonBg, CartoonUITheme.HotOrange, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            string ruleStr = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                ? "ELIMINATION"
                : "-1 LIFE ON BOOM";
            _ruleBadgeText = CartoonUITheme.CreateComicText("RuleBadge", headerRibbon.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                $"HOT POTATO  |  {ruleStr}", 16f, Color.white, TextAlignmentOptions.Center, true, true);

            // Left Animated Cartoon Bomb Medallion
            GameObject bombHolder = new GameObject("BombMedallion");
            bombHolder.transform.SetParent(panel.transform, false);
            _bombMedallionRect = bombHolder.AddComponent<RectTransform>();
            _bombMedallionRect.anchorMin = new Vector2(0f, 0.5f);
            _bombMedallionRect.anchorMax = new Vector2(0f, 0.5f);
            _bombMedallionRect.pivot = new Vector2(0.5f, 0.5f);
            _bombMedallionRect.anchoredPosition = new Vector2(54f, 6f);
            _bombMedallionRect.sizeDelta = new Vector2(72f, 72f);

            // Cream circular backing badge
            Image bombRing = bombHolder.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(bombRing, CartoonUITheme.CreamCard, -3f, true);

            // Glossy dark cartoon bomb body inside medallion
            GameObject bombBody = new GameObject("BombBody");
            bombBody.transform.SetParent(bombHolder.transform, false);
            RectTransform bbRt = bombBody.AddComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0.5f, 0.5f);
            bbRt.anchorMax = new Vector2(0.5f, 0.5f);
            bbRt.anchoredPosition = new Vector2(-2f, -6f);
            bbRt.sizeDelta = new Vector2(44f, 44f);
            Image bbImg = bombBody.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(bbImg, CartoonUITheme.InkNavy, 0f, false);

            // Cute white specular dot on bomb sphere
            GameObject spec = new GameObject("BombGloss");
            spec.transform.SetParent(bombBody.transform, false);
            RectTransform spRt = spec.AddComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0.5f, 0.5f);
            spRt.anchorMax = new Vector2(0.5f, 0.5f);
            spRt.anchoredPosition = new Vector2(-9f, 9f);
            spRt.sizeDelta = new Vector2(12f, 12f);
            Image spImg = spec.AddComponent<Image>();
            spImg.sprite = CartoonUITheme.CircleFillSprite;
            spImg.color = new Color(0.86f, 0.92f, 1f, 0.72f);

            // Bomb cap + spark flame
            GameObject cap = new GameObject("BombCap");
            cap.transform.SetParent(bombHolder.transform, false);
            RectTransform capRt = cap.AddComponent<RectTransform>();
            capRt.anchorMin = new Vector2(0.5f, 0.5f);
            capRt.anchorMax = new Vector2(0.5f, 0.5f);
            capRt.anchoredPosition = new Vector2(10f, 14f);
            capRt.sizeDelta = new Vector2(16f, 12f);
            capRt.localRotation = Quaternion.Euler(0f, 0f, -35f);
            Image capImg = cap.AddComponent<Image>();
            capImg.color = new Color(0.55f, 0.62f, 0.76f, 1f);

            GameObject sparkOut = new GameObject("BombSparkOuter");
            sparkOut.transform.SetParent(bombHolder.transform, false);
            RectTransform soRt = sparkOut.AddComponent<RectTransform>();
            soRt.anchorMin = new Vector2(0.5f, 0.5f);
            soRt.anchorMax = new Vector2(0.5f, 0.5f);
            soRt.anchoredPosition = new Vector2(19f, 22f);
            soRt.sizeDelta = new Vector2(24f, 24f);
            _bombSparkOuter = sparkOut.AddComponent<Image>();
            _bombSparkOuter.sprite = CartoonUITheme.CircleFillSprite;
            _bombSparkOuter.color = CartoonUITheme.HotOrange;

            GameObject sparkCore = new GameObject("BombSparkCore");
            sparkCore.transform.SetParent(sparkOut.transform, false);
            RectTransform scRt = sparkCore.AddComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0.5f, 0.5f);
            scRt.anchorMax = new Vector2(0.5f, 0.5f);
            scRt.sizeDelta = new Vector2(12f, 12f);
            _bombSparkCore = sparkCore.AddComponent<Image>();
            _bombSparkCore.sprite = CartoonUITheme.CircleFillSprite;
            _bombSparkCore.color = CartoonUITheme.SunGold;

            // Player color pill medallion (P1 / P2 / P3 / P4)
            GameObject pBadge = new GameObject("HolderPlayerBadge");
            pBadge.transform.SetParent(panel.transform, false);
            RectTransform pbRt = pBadge.AddComponent<RectTransform>();
            pbRt.anchorMin = new Vector2(0f, 0.5f);
            pbRt.anchorMax = new Vector2(0f, 0.5f);
            pbRt.pivot = new Vector2(0f, 0.5f);
            pbRt.anchoredPosition = new Vector2(106f, 16f);
            pbRt.sizeDelta = new Vector2(68f, 38f);
            _holderBadgeBg = pBadge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_holderBadgeBg, CartoonUITheme.ArcadeBlue, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            _holderBadgeText = CartoonUITheme.CreateComicText("PBadgeTxt", pBadge.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "P1", 21f, Color.white, TextAlignmentOptions.Center, true, true);

            // Holder headline ("HAS THE BOMB!")
            _holderText = CartoonUITheme.CreateComicText("HolderLabel", panel.transform,
                new Vector2(0f, 0.5f), new Vector2(0.75f, 0.5f),
                new Vector2(184f, -4f), new Vector2(-6f, 36f),
                "HAS THE BOMB!", 26f, Color.white, TextAlignmentOptions.MidlineLeft, true, true);

            // Action subtitle ("RAM RIVALS TO PASS THE BOMB!")
            _subtitleText = CartoonUITheme.CreateComicText("SubtitleLabel", panel.transform,
                new Vector2(0f, 0.5f), new Vector2(0.76f, 0.5f),
                new Vector2(108f, -26f), new Vector2(-6f, -2f),
                "RAM RIVALS TO PASS THE BOMB!", 14f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, false);

            // Oversized Countdown Timer readout on the right
            GameObject timerObj = new GameObject("TimerLabel");
            timerObj.transform.SetParent(panel.transform, false);
            _timerTextRect = timerObj.AddComponent<RectTransform>();
            _timerTextRect.anchorMin = new Vector2(0.73f, 0.5f);
            _timerTextRect.anchorMax = new Vector2(1f, 0.5f);
            _timerTextRect.pivot = new Vector2(0.5f, 0.5f);
            _timerTextRect.anchoredPosition = new Vector2(-14f, 6f);
            _timerTextRect.sizeDelta = new Vector2(-12f, 56f);
            _timerText = timerObj.AddComponent<TextMeshProUGUI>();
            _timerText.alignment = TextAlignmentOptions.MidlineRight;
            CartoonUITheme.StyleComicText(_timerText, 44f, CartoonUITheme.SunGold, bold: true, addShadow: true);

            // Bottom Chunky Striped Burning Fuse Progress Bar
            GameObject barBg = new GameObject("TimerBarBg");
            barBg.transform.SetParent(panel.transform, false);
            RectTransform barBgRect = barBg.AddComponent<RectTransform>();
            barBgRect.anchorMin = new Vector2(0f, 0f);
            barBgRect.anchorMax = new Vector2(1f, 0f);
            barBgRect.pivot = new Vector2(0.5f, 0f);
            barBgRect.anchoredPosition = new Vector2(0f, 12f);
            barBgRect.sizeDelta = new Vector2(-36f, 22f);
            Image bgImg = barBg.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bgImg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: 0f, addInkBorder: true);

            // Inner clipped fill bar with arcade diagonal hazard stripes
            GameObject barFill = new GameObject("TimerBarFill");
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform barFillRect = barFill.AddComponent<RectTransform>();
            barFillRect.anchorMin = new Vector2(0f, 0f);
            barFillRect.anchorMax = new Vector2(1f, 1f);
            barFillRect.offsetMin = new Vector2(4f, 4f);
            barFillRect.offsetMax = new Vector2(-4f, -4f);
            _timerFillBar = barFill.AddComponent<Image>();
            _timerFillBar.sprite = CartoonUITheme.HazardStripeSprite;
            _timerFillBar.type = Image.Type.Tiled;
            _timerFillBar.color = CartoonUITheme.SunGold;

            // Burning spark tip riding on the right edge of the fuse bar!
            GameObject fuseSpark = new GameObject("FuseTipSpark");
            fuseSpark.transform.SetParent(barBg.transform, false);
            _fuseSparkRect = fuseSpark.AddComponent<RectTransform>();
            _fuseSparkRect.anchorMin = new Vector2(1f, 0.5f);
            _fuseSparkRect.anchorMax = new Vector2(1f, 0.5f);
            _fuseSparkRect.pivot = new Vector2(0.5f, 0.5f);
            _fuseSparkRect.sizeDelta = new Vector2(22f, 22f);
            _fuseSparkImg = fuseSpark.AddComponent<Image>();
            _fuseSparkImg.sprite = CartoonUITheme.CircleFillSprite;
            _fuseSparkImg.color = new Color(1f, 0.94f, 0.55f, 1f);

            Transform barBorder = barBg.transform.Find("MB_ComicBorder");
            if (barBorder != null) barBorder.SetAsLastSibling();
            fuseSpark.transform.SetAsLastSibling();

            Transform panelBorder = panel.transform.Find("MB_ComicBorder");
            if (panelBorder != null) panelBorder.SetAsLastSibling();
            headerRibbon.transform.SetAsLastSibling();
        }

        private void UpdateBannerDisplay(int holderId, string holderMessage, string subtitle, string timerMessage, float timeLeft, float normalized)
        {
            if (_holderBadgeText != null && _holderBadgeBg != null)
            {
                bool hasHolder = holderId >= 0;
                _holderBadgeBg.gameObject.SetActive(hasHolder);
                if (hasHolder && holderId != _lastDisplayedHolder)
                {
                    _lastDisplayedHolder = holderId;
                    _holderBadgeText.text = $"P{holderId + 1}";
                    _holderBadgeBg.color = ResolvePlayerColor(holderId);
                }
            }

            if (_holderText != null && _lastHolderMsg != holderMessage)
            {
                _lastHolderMsg = holderMessage;
                _holderText.text = holderMessage;
            }
            if (_subtitleText != null)
            {
                if (_lastSubtitleMsg != subtitle)
                {
                    _lastSubtitleMsg = subtitle;
                    _subtitleText.text = subtitle;
                }
                _subtitleText.color = (timeLeft > 0f && timeLeft <= 4f)
                    ? new Color(1f, 0.48f, 0.38f, 1f)
                    : CartoonUITheme.SunGold;
            }

            if (_timerText != null)
            {
                if (_lastTimerMsg != timerMessage)
                {
                    _lastTimerMsg = timerMessage;
                    _timerText.text = timerMessage;
                }
                _timerText.color = (timeLeft > 0f && timeLeft <= 4f)
                    ? new Color(1f, 0.30f, 0.24f, 1f)
                    : CartoonUITheme.SunGold;
            }

            float clampedNorm = Mathf.Clamp01(normalized);
            if (_timerFillBar != null)
            {
                RectTransform rt = _timerFillBar.rectTransform;
                rt.anchorMax = new Vector2(clampedNorm, 1f);
                // Smooth green-gold -> orange -> blazing crimson fuse ramp
                _timerFillBar.color = clampedNorm > 0.45f
                    ? Color.Lerp(CartoonUITheme.HotOrange, CartoonUITheme.SunGold, (clampedNorm - 0.45f) / 0.55f)
                    : Color.Lerp(CartoonUITheme.HotCrimson, CartoonUITheme.HotOrange, clampedNorm / 0.45f);
            }

            if (_fuseSparkRect != null)
            {
                _fuseSparkRect.anchorMin = new Vector2(clampedNorm, 0.5f);
                _fuseSparkRect.anchorMax = new Vector2(clampedNorm, 0.5f);
                _fuseSparkRect.gameObject.SetActive(clampedNorm > 0.02f);
            }

            AnimateBombVisualElements(timeLeft, clampedNorm);
        }

        private void AnimateBombVisualElements(float timeLeft, float clampedNorm)
        {
            bool urgent = _bombStarted && timeLeft > 0f && timeLeft <= 4f;
            float freq = urgent ? 16f : 6f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * freq);

            // Banner urgent glow + pass celebration pop
            if (_bannerRect != null)
            {
                float pop = 1f + _passPopTimer * 0.08f;
                _bannerRect.localScale = new Vector3(pop, pop, 1f);
            }

            if (_bannerBackground != null)
            {
                _bannerBackground.color = urgent
                    ? Color.Lerp(CartoonUITheme.NavyPanel, new Color(0.42f, 0.07f, 0.11f, 0.98f), pulse * 0.85f)
                    : CartoonUITheme.NavyPanel;
            }

            if (_headerRibbonBg != null)
            {
                _headerRibbonBg.color = urgent
                    ? Color.Lerp(CartoonUITheme.HotOrange, CartoonUITheme.HotCrimson, pulse)
                    : CartoonUITheme.HotOrange;
            }

            if (_bombMedallionRect != null)
            {
                float bombScale = urgent ? 1f + pulse * 0.14f : 1f + pulse * 0.04f;
                float tilt = urgent ? Mathf.Sin(Time.unscaledTime * 22f) * 8f : Mathf.Sin(Time.unscaledTime * 3.5f) * 3f;
                _bombMedallionRect.localScale = new Vector3(bombScale, bombScale, 1f);
                _bombMedallionRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            if (_bombSparkOuter != null)
            {
                float s = 0.85f + pulse * (urgent ? 0.55f : 0.25f);
                _bombSparkOuter.transform.localScale = new Vector3(s, s, 1f);
            }

            if (_fuseSparkRect != null && _fuseSparkRect.gameObject.activeSelf)
            {
                float fs = 0.80f + pulse * 0.50f;
                _fuseSparkRect.localScale = new Vector3(fs, fs, 1f);
            }

            if (_timerTextRect != null)
            {
                float ts = urgent ? (1f + pulse * 0.11f) : 1f;
                _timerTextRect.localScale = new Vector3(ts, ts, 1f);
            }

            // Soft urgent danger pulse on screen perimeter edges only
            if (_dangerEdgeGlows != null)
            {
                float edgeAlpha = urgent ? (0.14f + pulse * 0.24f) * (1f - clampedNorm * 0.5f) : 0f;
                for (int i = 0; i < _dangerEdgeGlows.Length; i++)
                {
                    if (_dangerEdgeGlows[i] != null)
                        _dangerEdgeGlows[i].color = new Color(1f, 0.14f, 0.10f, edgeAlpha);
                }
            }
        }
    }
}
