using System.Collections;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.HotPotato
{
    /// <summary>
    /// Scene controller for Hot Potato mode inside ProceduralMapSceneTest.
    /// Integrates HotPotatoEngine with PlayersManager, VehicleTriggerAndCollisionEvents,
    /// PlayersHUD, RoundManager, on-car bomb visuals, and the HUD timer banner.
    /// </summary>
    public class HotPotatoManager : MonoBehaviour
    {
        public static HotPotatoManager Instance { get; private set; }

        public HotPotatoEngine Engine { get; private set; }
        public bool IsActive => Engine != null && !Engine.RoundFinished && _bombStarted;
        public int CurrentHolderId => Engine != null ? Engine.BombHolderId : -1;
        public float TimeRemaining => Engine != null ? Engine.BombTimeRemaining : 0f;
        public float PassCooldownRemaining => Engine != null ? Engine.PassCooldownRemaining : 0f;

        private PlayersManager _playersManager;
        private PlayersHUDManager _hudManager;
        private HotPotatoBombVisual _bombVisual;
        private bool _bombStarted;
        private int _lastUrgentBeepSecond = -1;

        // Runtime HUD widgets
        private GameObject _hudCanvasObj;
        private TextMeshProUGUI _holderText;
        private TextMeshProUGUI _timerText;
        private TextMeshProUGUI _ruleBadgeText;
        private Image _timerFillBar;
        private Image _bannerBackground;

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

            int count = Mathf.Max(2, _playersManager.numOfPlayers);
            if (_playersManager.players != null)
                count = Mathf.Min(count, _playersManager.players.Length);

            int startingLives = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.LoseLife ? 3 : 1;

            // Infinite respawns on falling off the map: lives are only affected by bomb detonation.
            for (int i = 0; i < count; i++)
            {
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
            UpdateBannerDisplay("HOT POTATO", "Get Ready...", GameModeConfig.HotPotatoBombDuration, 1f);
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
            if (Engine == null || _playersManager == null) return;

            if (!_bombStarted)
            {
                Transform p0 = _playersManager.GetPlayer(0);
                if (p0 != null)
                {
                    PlayerVehicleScript v0 = p0.GetComponent<PlayerVehicleScript>();
                    if (v0 != null && v0.raceStarted)
                    {
                        StartHotPotatoNow();
                    }
                }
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

                UpdateBannerDisplay(
                    $"PLAYER {Engine.BombHolderId + 1} HAS THE BOMB!",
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

        /// <summary>
        /// Called by VehicleTriggerAndCollisionEvents whenever two player cars collide
        /// (including during Gravity Chaos chain collisions).
        /// </summary>
        public bool NotifyPlayerCollision(int playerA, int playerB)
        {
            if (Engine == null || !_bombStarted || Engine.RoundFinished)
                return false;
            return Engine.TryPassOnCollision(playerA, playerB);
        }

        /// <summary>
        /// Called when a car falls off the map and respawns. Bomb stays on the holder.
        /// </summary>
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
            if (_playersManager == null) return;
            Transform holder = _playersManager.GetPlayer(holderId);
            if (holder != null && _bombVisual != null)
            {
                _bombVisual.AttachToCar(holder);
            }
            UpdateBannerDisplay($"PLAYER {holderId + 1} HAS THE BOMB!", duration.ToString("0.0") + "s", duration, 1f);
        }

        private void HandleBombPassed(int fromId, int toId)
        {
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
                    pHud.UpdateLifes(remainingLives);
                }
            }

            if (eliminated)
            {
                PlaySfxSafe("PlayerEliminated_SFX");
                VehicleTriggerAndCollisionEvents.NotifyExternalElimination(holderId);
                if (_bombVisual != null) _bombVisual.Detach();
                if (holder.parent != null)
                {
                    holder.parent.gameObject.SetActive(false);
                }
                else
                {
                    holder.gameObject.SetActive(false);
                }
            }
        }

        private void HandleWinnerDetermined(int winnerId)
        {
            if (_bombVisual != null) _bombVisual.Detach();
            UpdateBannerDisplay($"PLAYER {winnerId + 1} SURVIVED!", "WIN", 0f, 0f);
        }

        private static void PlaySfxSafe(string sfxName, float customPitch = -1f)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.Play_SFX(sfxName, customPitch);
            }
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

            // Top-center banner panel
            GameObject panel = new GameObject("HotPotatoBanner");
            panel.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 1f);
            panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -18f);
            panelRect.sizeDelta = new Vector2(560f, 112f);

            _bannerBackground = panel.AddComponent<Image>();
            _bannerBackground.color = new Color(0.11f, 0.07f, 0.09f, 0.84f);

            // Mode + rule subtitle
            GameObject ruleObj = new GameObject("RuleBadge");
            ruleObj.transform.SetParent(panel.transform, false);
            RectTransform ruleRect = ruleObj.AddComponent<RectTransform>();
            ruleRect.anchorMin = new Vector2(0f, 1f);
            ruleRect.anchorMax = new Vector2(1f, 1f);
            ruleRect.pivot = new Vector2(0.5f, 1f);
            ruleRect.anchoredPosition = new Vector2(0f, -6f);
            ruleRect.sizeDelta = new Vector2(-24f, 24f);
            _ruleBadgeText = ruleObj.AddComponent<TextMeshProUGUI>();
            _ruleBadgeText.alignment = TextAlignmentOptions.Center;
            _ruleBadgeText.fontSize = 18f;
            _ruleBadgeText.fontStyle = FontStyles.Bold;
            _ruleBadgeText.color = new Color(1f, 0.72f, 0.25f, 1f);
            string ruleStr = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                ? "ELIMINATION"
                : "-1 LIFE ON BOOM";
            _ruleBadgeText.text = $"HOT POTATO  |  {ruleStr}";

            // Holder status
            GameObject holderObj = new GameObject("HolderLabel");
            holderObj.transform.SetParent(panel.transform, false);
            RectTransform holderRect = holderObj.AddComponent<RectTransform>();
            holderRect.anchorMin = new Vector2(0f, 0.5f);
            holderRect.anchorMax = new Vector2(0.72f, 0.5f);
            holderRect.pivot = new Vector2(0f, 0.5f);
            holderRect.anchoredPosition = new Vector2(18f, -2f);
            holderRect.sizeDelta = new Vector2(0f, 44f);
            _holderText = holderObj.AddComponent<TextMeshProUGUI>();
            _holderText.alignment = TextAlignmentOptions.MidlineLeft;
            _holderText.fontSize = 24f;
            _holderText.fontStyle = FontStyles.Bold;
            _holderText.color = Color.white;

            // Countdown text
            GameObject timerObj = new GameObject("TimerLabel");
            timerObj.transform.SetParent(panel.transform, false);
            RectTransform timerRect = timerObj.AddComponent<RectTransform>();
            timerRect.anchorMin = new Vector2(0.72f, 0.5f);
            timerRect.anchorMax = new Vector2(1f, 0.5f);
            timerRect.pivot = new Vector2(1f, 0.5f);
            timerRect.anchoredPosition = new Vector2(-18f, -2f);
            timerRect.sizeDelta = new Vector2(0f, 48f);
            _timerText = timerObj.AddComponent<TextMeshProUGUI>();
            _timerText.alignment = TextAlignmentOptions.MidlineRight;
            _timerText.fontSize = 36f;
            _timerText.fontStyle = FontStyles.Bold;
            _timerText.color = new Color(1f, 0.85f, 0.2f, 1f);

            // Progress bar background
            GameObject barBg = new GameObject("TimerBarBg");
            barBg.transform.SetParent(panel.transform, false);
            RectTransform barBgRect = barBg.AddComponent<RectTransform>();
            barBgRect.anchorMin = new Vector2(0f, 0f);
            barBgRect.anchorMax = new Vector2(1f, 0f);
            barBgRect.pivot = new Vector2(0.5f, 0f);
            barBgRect.anchoredPosition = new Vector2(0f, 10f);
            barBgRect.sizeDelta = new Vector2(-28f, 14f);
            Image bgImg = barBg.AddComponent<Image>();
            bgImg.color = new Color(0.25f, 0.2f, 0.22f, 0.9f);

            // Progress bar fill
            GameObject barFill = new GameObject("TimerBarFill");
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform barFillRect = barFill.AddComponent<RectTransform>();
            barFillRect.anchorMin = Vector2.zero;
            barFillRect.anchorMax = Vector2.one;
            barFillRect.offsetMin = Vector2.zero;
            barFillRect.offsetMax = Vector2.zero;
            _timerFillBar = barFill.AddComponent<Image>();
            _timerFillBar.color = new Color(1f, 0.55f, 0.1f, 1f);
        }

        private void UpdateBannerDisplay(string holderMessage, string timerMessage, float timeLeft, float normalized)
        {
            if (_holderText != null) _holderText.text = holderMessage;
            if (_timerText != null)
            {
                _timerText.text = timerMessage;
                _timerText.color = timeLeft <= 4f
                    ? new Color(1f, 0.22f, 0.16f, 1f)
                    : new Color(1f, 0.88f, 0.22f, 1f);
            }

            if (_timerFillBar != null)
            {
                RectTransform rt = _timerFillBar.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
                _timerFillBar.color = Color.Lerp(new Color(0.95f, 0.12f, 0.08f, 1f), new Color(1f, 0.65f, 0.12f, 1f), normalized);
            }

            if (_bannerBackground != null)
            {
                bool urgent = timeLeft > 0f && timeLeft <= 4f;
                float flash = urgent ? 0.5f + 0.5f * Mathf.Sin(Time.time * 16f) : 0f;
                _bannerBackground.color = Color.Lerp(
                    new Color(0.11f, 0.07f, 0.09f, 0.84f),
                    new Color(0.45f, 0.06f, 0.06f, 0.92f),
                    flash);
            }
        }
    }
}
