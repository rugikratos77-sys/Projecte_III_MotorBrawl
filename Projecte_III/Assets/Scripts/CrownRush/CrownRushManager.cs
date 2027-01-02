using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.CrownRush
{
    /// <summary>
    /// Scene controller for the competitive Crown Rush mode inside ProceduralMapSceneTest.
    /// Integrates CrownRushEngine, 3D Golden Crown visuals, fast respawns, ram steals,
    /// KO bounties, Final 20s 2X Sprint, the Cartoon Championship Scoreboard HUD, and
    /// persistent Competitive League RP progression on Victory.
    /// </summary>
    public class CrownRushManager : MonoBehaviour
    {
        public static CrownRushManager Instance { get; private set; }

        public CrownRushEngine Engine { get; private set; }
        public bool NetworkClientMirror { get; set; }
        public bool IsActive => Engine != null && !Engine.MatchFinished && _matchStarted;
        public int CurrentHolderId => Engine != null ? Engine.CrownHolderId : -1;
        public bool IsCrownLoose => Engine != null && Engine.IsCrownLoose;
        public CompetitiveMatchOutcome? LastOutcome { get; private set; }

        private const float LooseCrownPickupRadius = 3.35f;
        private const float CrownStealContactRadius = 3.15f;
        private const float CrownStealMaxVerticalGap = 1.85f;

        private PlayersManager _playersManager;
        private Transform _cameraObjective;
        private CrownRushVisual _crownVisual;
        private bool _matchStarted;
        private bool _rankRecorded;
        private int _lastCountdownBeep = -1;
        private float _lastImmuneHintTime = -10f;
        private bool _netDoublePoints;

        // Top-center Cartoon Championship HUD widgets
        private GameObject _hudCanvasObj;
        private GameObject _topDashboardObj;
        private RectTransform _dashboardRect;
        private Image _dashboardBg;
        private Image _headerRibbonBg;
        private TextMeshProUGUI _headerRibbonText;
        private TextMeshProUGUI _clockText;
        private RectTransform _clockRect;
        private TextMeshProUGUI _statusHeadlineText;
        private Image _holderBadgeBg;
        private TextMeshProUGUI _holderBadgeText;

        private RectTransform[] _scoreRowRects;
        private Image[] _scoreRowBgs;
        private Image[] _scoreRowBorders;
        private Image[] _scoreBarFills;
        private TextMeshProUGUI[] _scoreValueTexts;
        private GameObject[] _crownTags;
        private string[] _lastScoreStrings;
        private string _lastHeaderStr;
        private string _lastClockStr;
        private string _lastHolderBadgeStr;
        private string _lastStatusHeadlineStr;
        private int _lastResolvedHolderColorId = -99;
        private Color _cachedHolderColor = Color.white;
        private float _nextModalLookupTime;

        // Animated floating event banner ("+8 CROWN STEAL!", "FINAL 20s - 2X POINTS!")
        private GameObject _eventToastObj;
        private RectTransform _eventToastRect;
        private CanvasGroup _eventToastCg;
        private Image _eventToastBg;
        private TextMeshProUGUI _eventToastText;
        private float _eventToastTimer;
        private float _eventToastDuration = 2.0f;
        private float _bannerPopTimer;

        // Bottom Victory Competitive Rank Card (shown cleanly alongside WinnerUI)
        private GameObject _victoryRankCardObj;
        private FinishRoundMenu _finishMenu;
        private GameObject _pauseMenuSet;
        private Image _tutorialImg;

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
            if (AudioManager.Instance != null && AudioManager.Instance.OST_AudioSource != null)
                AudioManager.Instance.OST_AudioSource.pitch = 1.0f;
            if (_crownVisual != null) Destroy(_crownVisual.gameObject);
            if (_hudCanvasObj != null) Destroy(_hudCanvasObj);
        }

        public void InitializeForScene()
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;

            _playersManager = pmObj.GetComponent<PlayersManager>();
            if (_playersManager == null || _playersManager.players == null || _playersManager.players.Length < 2) return;

            GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (camObj != null) _cameraObjective = camObj.transform;

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive;
            bool useExplicitSlots = isOnline || _playersManager.HasExplicitLocalSlotLayout;

            int limit = Mathf.Min(4, _playersManager.players.Length);
            int maxSlot = Mathf.Clamp(_playersManager.numOfPlayers - 1, 1, limit - 1);
            for (int i = 0; i < limit; i++)
            {
                if (useExplicitSlots)
                {
                    if (_playersManager.IsSlotActiveForCurrentSession(i) && i > maxSlot)
                        maxSlot = i;
                }
                else
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p != null && p.gameObject.activeInHierarchy && i > maxSlot)
                        maxSlot = i;
                }
            }
            int count = Mathf.Clamp(maxSlot + 1, 2, limit);

            // F-268 (#16): Pass exact active-slot mask so non-contiguous bays (e.g. P1 + P3 with 0 AI)
            // never spawn a phantom P2 competitor on the scoreboard or tie-break standings!
            bool[] activeSlots = new bool[count];
            int activeCount = 0;
            for (int i = 0; i < count; i++)
            {
                bool active = useExplicitSlots ? _playersManager.IsSlotActiveForCurrentSession(i) : true;
                activeSlots[i] = active;
                if (active) activeCount++;
            }
            if (activeCount == 0)
            {
                for (int i = 0; i < count; i++) activeSlots[i] = true;
            }

            // Non-stop competitive respawns: falls drop the Crown & award KO bounties instead of sitting out
            for (int i = 0; i < _playersManager.players.Length; i++)
            {
                if (!useExplicitSlots && i >= count) break;
                if (useExplicitSlots && !_playersManager.IsSlotActiveForCurrentSession(i)) continue;
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;
                VehicleTriggerAndCollisionEvents events = p.GetComponent<VehicleTriggerAndCollisionEvents>();
                if (events != null)
                    events.infiniteLifes = true;
            }

            Engine = new CrownRushEngine();
            Engine.Initialize(
                count,
                GameModeConfig.CrownRushTargetScore,
                GameModeConfig.CrownRushMatchDuration,
                CrownRushEngine.DefaultStealCooldown,
                activeSlots);

            Engine.OnCrownPickedUp += HandleCrownPickedUp;
            Engine.OnCrownStolen += HandleCrownStolen;
            Engine.OnCrownDropped += HandleCrownDropped;
            Engine.OnScorePopup += HandleScorePopup;
            Engine.OnFinalSprintStarted += HandleFinalSprintStarted;
            Engine.OnOvertimeStarted += HandleOvertimeStarted;
            Engine.OnWinnerDetermined += HandleWinnerDetermined;

            if (_crownVisual == null)
                _crownVisual = CrownRushVisual.Create();

            PlaceCrownAheadOnRoad(12f);
            BuildHud();
            RefreshHudDisplay();
        }

        public void StartCrownRushNow()
        {
            if (Engine == null) InitializeForScene();
            if (Engine == null || _matchStarted) return;

            _matchStarted = true;
            _lastCountdownBeep = -1;
            PlaceCrownAheadOnRoad(11f);
            ShowEventToast("GRAB THE GOLDEN CROWN!", CartoonUITheme.SunGold, CartoonUITheme.InkNavy, 2.0f);
        }

        private void Update()
        {
            if (NetworkClientMirror)
            {
                if (_crownVisual != null)
                    _crownVisual.UpdateAnimation(Time.unscaledDeltaTime, 0f, _netDoublePoints);
                return;
            }
            if (Engine == null || _playersManager == null) return;

            if (_bannerPopTimer > 0f)
                _bannerPopTimer = Mathf.Max(0f, _bannerPopTimer - Time.unscaledDeltaTime * 3.5f);

            if (_eventToastTimer > 0f)
            {
                _eventToastTimer -= Time.unscaledDeltaTime;
                if (_eventToastObj != null)
                {
                    if (_eventToastTimer <= 0f)
                    {
                        _eventToastObj.SetActive(false);
                    }
                    else
                    {
                        float elapsed = Mathf.Max(0f, _eventToastDuration - _eventToastTimer);
                        float fadeIn = Mathf.Clamp01(elapsed / 0.18f);
                        float easeIn = 1f - Mathf.Pow(1f - fadeIn, 3f);
                        float fadeOut = _eventToastTimer < 0.38f ? Mathf.Clamp01(_eventToastTimer / 0.38f) : 1f;
                        if (_eventToastCg != null)
                            _eventToastCg.alpha = Mathf.Min(easeIn, fadeOut * fadeOut);
                        float pop = fadeIn < 1f
                            ? Mathf.Lerp(0.86f, 1.06f, easeIn)
                            : Mathf.Lerp(1.06f, 1.0f, Mathf.Clamp01((elapsed - 0.18f) / 0.16f));
                        _eventToastRect.localScale = new Vector3(pop, pop, 1f);
                        _eventToastRect.anchoredPosition = new Vector2(0f, -158f + (1f - easeIn) * 16f);
                    }
                }
            }

            if (!_matchStarted)
            {
                int limit = _playersManager.players != null ? Mathf.Min(4, _playersManager.players.Length) : 0;
                for (int i = 0; i < limit; i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
                    if (pv != null && pv.raceStarted)
                    {
                        StartCrownRushNow();
                        break;
                    }
                }

                if (_crownVisual != null)
                    _crownVisual.UpdateAnimation(Time.deltaTime, 0f, false);
                RefreshHudDisplay();
                return;
            }

            if (Engine.MatchFinished) return;

            Engine.Tick(Time.deltaTime);

            if (Engine.IsCrownLoose)
            {
                KeepLooseCrownReachable();
                CheckLooseCrownPickup();
            }
            else
            {
                CheckProximityCrownSteal();
            }

            if (_crownVisual != null)
                _crownVisual.UpdateAnimation(Time.deltaTime, Engine.StealCooldownRemaining, Engine.PointMultiplier > 1);

            // Final 5 seconds urgent beep
            if (!Engine.IsOvertime && Engine.TimeRemaining <= 5f && Engine.TimeRemaining > 0f)
            {
                int wholeSec = Mathf.CeilToInt(Engine.TimeRemaining);
                if (wholeSec != _lastCountdownBeep && wholeSec >= 1)
                {
                    _lastCountdownBeep = wholeSec;
                    PlaySfxSafe("CountdownNumbers_SFX", 1.10f + (5 - wholeSec) * 0.08f);
                }
            }

            RefreshHudDisplay();
        }

        private void LateUpdate()
        {
            if (_topDashboardObj == null) return;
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
            if (_topDashboardObj.activeSelf == hideForModal)
                _topDashboardObj.SetActive(!hideForModal);
            if (hideForModal && _eventToastObj != null && _eventToastObj.activeSelf)
                _eventToastObj.SetActive(false);
        }

        /// <summary>
        /// Mirrors Host's authoritative Crown Rush state (3D Golden Crown, live scores, clock, 2X sprint)
        /// directly onto an online client's visuals & Championship Dashboard HUD.
        /// </summary>
        public void ApplyNetworkSnapshot(
            bool active,
            int holderId,
            Vector3 looseCrownPos,
            float timeRemaining,
            bool isOvertime,
            int targetScore,
            ushort[] scores)
        {
            NetworkClientMirror = true;
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_crownVisual == null)
                _crownVisual = CrownRushVisual.Create();
            if (_hudCanvasObj == null)
                BuildHud();

            _matchStarted = active;
            bool isFinalSprint = isOvertime || (active && timeRemaining <= CrownRushEngine.FinalSprintThresholdSeconds);
            _netDoublePoints = isFinalSprint;

            if (holderId >= 0 && _playersManager != null)
            {
                Transform holder = _playersManager.GetPlayer(holderId);
                if (holder != null && (!_crownVisual.IsAttached || !_crownVisual.transform.IsChildOf(holder)))
                    _crownVisual.AttachToCar(holder);
            }
            else if (active)
            {
                if (_crownVisual.IsAttached || Vector3.SqrMagnitude(_crownVisual.transform.position - looseCrownPos) > 0.04f)
                    _crownVisual.PlaceLooseAt(looseCrownPos);
            }

            if (_topDashboardObj == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (isFinalSprint ? 12f : 5f));
            int safeTarget = Mathf.Max(1, targetScore);

            if (_headerRibbonBg != null && _headerRibbonText != null)
            {
                if (isOvertime)
                {
                    _headerRibbonBg.color = Color.Lerp(CartoonUITheme.HotCrimson, CartoonUITheme.HotOrange, pulse);
                    _headerRibbonText.text = "SUDDEN DEATH OVERTIME  |  2X POINTS!";
                    _headerRibbonText.color = Color.white;
                }
                else if (isFinalSprint)
                {
                    _headerRibbonBg.color = Color.Lerp(CartoonUITheme.HotOrange, CartoonUITheme.SunGold, pulse * 0.45f);
                    _headerRibbonText.text = $"FINAL 30s SPRINT!  |  2X POINTS  |  TARGET {safeTarget}";
                    _headerRibbonText.color = Color.white;
                }
                else
                {
                    _headerRibbonBg.color = CartoonUITheme.RoyalPurple;
                    _headerRibbonText.text = $"CROWN RUSH  |  FIRST TO {safeTarget} PTS";
                    _headerRibbonText.color = CartoonUITheme.SunGold;
                }
            }

            if (_clockText != null)
            {
                if (isOvertime)
                {
                    _clockText.text = "OT!";
                    _clockText.color = CartoonUITheme.HotCrimson;
                }
                else
                {
                    int secTotal = Mathf.Max(0, Mathf.CeilToInt(timeRemaining));
                    _clockText.text = $"{secTotal / 60}:{secTotal % 60:00}";
                    _clockText.color = isFinalSprint
                        ? Color.Lerp(CartoonUITheme.SunGold, CartoonUITheme.HotOrange, pulse)
                        : CartoonUITheme.SunGold;
                }
            }

            if (_holderBadgeBg != null && _holderBadgeText != null)
            {
                if (holderId >= 0)
                {
                    _holderBadgeBg.color = ResolvePlayerColor(holderId);
                    _holderBadgeText.text = $"P{holderId + 1}";
                    _holderBadgeText.color = Color.white;
                }
                else
                {
                    _holderBadgeBg.color = CartoonUITheme.SunGold;
                    _holderBadgeText.text = "LOOSE";
                    _holderBadgeText.color = CartoonUITheme.InkNavy;
                }
            }

            if (_statusHeadlineText != null)
            {
                if (holderId >= 0)
                {
                    string rate = isFinalSprint ? "+8/s (2X!)" : "+4/s";
                    _statusHeadlineText.text = $"HOLDS THE CROWN ({rate})  -  RAM TO STEAL!";
                    _statusHeadlineText.color = isFinalSprint ? CartoonUITheme.SunGold : Color.white;
                }
                else
                {
                    _statusHeadlineText.text = "GOLDEN CROWN IS LOOSE AHEAD! RACE TO CLAIM IT!";
                    _statusHeadlineText.color = CartoonUITheme.SunGold;
                }
            }

            int slotCount = _scoreValueTexts != null ? _scoreValueTexts.Length : 0;
            for (int i = 0; i < slotCount; i++)
            {
                int sc = (scores != null && i < scores.Length) ? scores[i] : 0;
                float norm = Mathf.Clamp01(sc / (float)safeTarget);
                bool isHolder = holderId == i;

                if (_scoreValueTexts[i] != null)
                {
                    string nextScore = $"{sc}/{safeTarget}";
                    if (_lastScoreStrings == null || i >= _lastScoreStrings.Length || _lastScoreStrings[i] != nextScore)
                    {
                        if (_lastScoreStrings != null && i < _lastScoreStrings.Length) _lastScoreStrings[i] = nextScore;
                        _scoreValueTexts[i].text = nextScore;
                    }
                }
                if (_scoreBarFills != null && i < _scoreBarFills.Length && _scoreBarFills[i] != null)
                    _scoreBarFills[i].rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, norm), 1f);
                if (_crownTags != null && i < _crownTags.Length && _crownTags[i] != null && _crownTags[i].activeSelf != isHolder)
                    _crownTags[i].SetActive(isHolder);
                if (_scoreRowBgs != null && i < _scoreRowBgs.Length && _scoreRowBgs[i] != null)
                    _scoreRowBgs[i].color = isHolder ? new Color(0.24f, 0.16f, 0.44f, 0.98f) : CartoonUITheme.NavyDeep;
                if (_scoreRowBorders != null && i < _scoreRowBorders.Length && _scoreRowBorders[i] != null)
                    _scoreRowBorders[i].color = isHolder ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
            }
        }

        public bool IsPlayerImmune(int playerId)
        {
            if (_playersManager == null || Engine == null || playerId < 0 || playerId >= Engine.PlayerCount)
                return false;
            Transform p = _playersManager.GetPlayer(playerId);
            if (p == null) return false;
            VehicleTriggerAndCollisionEvents events = p.GetComponent<VehicleTriggerAndCollisionEvents>();
            return events != null && events.inmunity;
        }

        public bool TryPickupLooseCrown(int playerId)
        {
            if (Engine == null || !_matchStarted || Engine.MatchFinished || !Engine.IsCrownLoose)
                return false;
            if (IsPlayerImmune(playerId))
                return false;
            return Engine.PickupLooseCrown(playerId);
        }

        public bool NotifyPlayerCollision(int playerA, int playerB)
        {
            if (Engine == null || !_matchStarted || Engine.MatchFinished)
                return false;

            // An immune (ghost-respawned) player cannot steal the Crown until immunity wears off!
            if (Engine.CrownHolderId == playerA && IsPlayerImmune(playerB))
                return false;
            if (Engine.CrownHolderId == playerB && IsPlayerImmune(playerA))
                return false;

            return Engine.TryStealOnCollision(playerA, playerB);
        }

        public void NotifyPlayerAttacked(int attackerId, int victimId)
        {
            if (Engine == null || !_matchStarted || Engine.MatchFinished)
                return;
            Engine.RecordAttack(attackerId, victimId);
        }

        public bool NotifyPlayerRespawnedFromFall(int playerId)
        {
            if (Engine == null || !_matchStarted || Engine.MatchFinished)
                return false;
            return Engine.HandleFallOrKO(playerId);
        }

        public Vector3 GetCrownWorldPosition()
        {
            if (Engine == null || _playersManager == null)
                return Vector3.zero;

            if (Engine.CrownHolderId >= 0)
            {
                Transform holder = _playersManager.GetPlayer(Engine.CrownHolderId);
                if (holder != null) return holder.position;
            }

            if (_crownVisual != null)
                return _crownVisual.WorldPickupPosition;

            return _cameraObjective != null ? _cameraObjective.position : Vector3.zero;
        }

        public Transform GetCrownHolderTransform()
        {
            if (Engine == null || Engine.CrownHolderId < 0 || _playersManager == null)
                return null;
            return _playersManager.GetPlayer(Engine.CrownHolderId);
        }

        /// <summary>
        /// F-228: Continuous proximity steal fallback so bumper-to-bumper grinds, WheelCollider grazes,
        /// and cars still touching when steal-cooldown or spawn-immunity expires ALWAYS transfer the Crown!
        /// </summary>
        private void CheckProximityCrownSteal()
        {
            if (Engine == null || !_matchStarted || Engine.MatchFinished || Engine.IsCrownLoose || _playersManager == null)
                return;

            int holderId = Engine.CrownHolderId;
            Transform holder = _playersManager.GetPlayer(holderId);
            if (holder == null || !holder.gameObject.activeInHierarchy)
                return;

            float bestDistSq = CrownStealContactRadius * CrownStealContactRadius;
            int closestChallenger = -1;
            Vector3 holderPos = holder.position;

            for (int i = 0; i < Engine.PlayerCount; i++)
            {
                if (i == holderId) continue;
                Transform other = _playersManager.GetPlayer(i);
                if (other == null || !other.gameObject.activeInHierarchy) continue;
                if (IsPlayerImmune(i)) continue;

                Vector3 delta = other.position - holderPos;
                if (Mathf.Abs(delta.y) > CrownStealMaxVerticalGap) continue;
                delta.y = 0f;
                float dSq = delta.sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    closestChallenger = i;
                }
            }

            if (closestChallenger >= 0)
            {
                NotifyPlayerCollision(holderId, closestChallenger);
            }
        }

        private void CheckLooseCrownPickup()
        {
            if (_crownVisual == null || _playersManager == null) return;
            Vector3 crownPos = _crownVisual.WorldPickupPosition;

            float bestDistSq = LooseCrownPickupRadius * LooseCrownPickupRadius;
            int pickerId = -1;
            int immuneBlockedId = -1;

            for (int i = 0; i < Engine.PlayerCount; i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                Vector3 delta = p.position - crownPos;
                delta.y = 0f;
                float dSq = delta.sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    if (IsPlayerImmune(i))
                    {
                        immuneBlockedId = i;
                        continue;
                    }
                    bestDistSq = dSq;
                    pickerId = i;
                }
            }

            if (pickerId >= 0)
            {
                TryPickupLooseCrown(pickerId);
            }
            else if (immuneBlockedId >= 0 && Time.unscaledTime - _lastImmuneHintTime >= 1.5f)
            {
                _lastImmuneHintTime = Time.unscaledTime;
                ShowEventToast($"P{immuneBlockedId + 1} IMMUNE  -  CANNOT GRAB CROWN YET!", CartoonUITheme.NavyPanelMid, CartoonUITheme.CreamCard, 1.3f);
            }
        }

        private void KeepLooseCrownReachable()
        {
            if (_crownVisual == null) return;

            if (MotorBrawl.Derby.DerbyArenaManager.IsFallingPlatformsActive)
            {
                var derby = MotorBrawl.Derby.DerbyArenaManager.Instance;
                if (!FallingPlatformsEngine.IsPointOverSolidPlatform(
                    _crownVisual.WorldPickupPosition,
                    derby.ArenaCenter,
                    derby.CurrentFallingPhase,
                    derby.CurrentFallingSafeMask,
                    derby.CurrentFallingPhaseNormalizedT,
                    1.0f))
                {
                    PlaceCrownAheadOnRoad(0f);
                }
                return;
            }

            if (_cameraObjective == null) return;

            Vector3 camForward = _cameraObjective.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude < 0.001f) camForward = Vector3.forward;
            camForward.Normalize();

            Vector3 offset = _crownVisual.WorldPickupPosition - _cameraObjective.position;
            offset.y = 0f;
            float signedAhead = Vector3.Dot(offset, camForward);
            float lateral = Vector3.Cross(camForward, offset).magnitude;

            // If the moving arena scrolled past the loose Crown (or it ended up far off-track), warp it cleanly ahead!
            if (signedAhead < -6.5f || signedAhead > 28f || lateral > 14f)
            {
                PlaceCrownAheadOnRoad(10f);
            }
        }

        private void PlaceCrownAheadOnRoad(float forwardOffset)
        {
            if (_crownVisual == null) return;

            if (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)
            {
                var derby = MotorBrawl.Derby.DerbyArenaManager.Instance;
                if (derby.IsFallingPlatformsArena)
                {
                    int safeTile = FallingPlatformsEngine.FindNearestSafeTileIndex(
                        derby.ArenaCenter, derby.ArenaCenter, derby.CurrentFallingSafeMask);
                    Vector3 tilePos = FallingPlatformsEngine.GetTileCenterWorld(safeTile, derby.ArenaCenter);
                    _crownVisual.PlaceLooseAt(new Vector3(tilePos.x, tilePos.y + 0.35f, tilePos.z));
                    return;
                }
                Vector3 center = derby.ArenaCenter;
                _crownVisual.PlaceLooseAt(new Vector3(center.x, center.y + 0.25f, center.z));
                return;
            }

            Vector3 targetPos;
            if (_cameraObjective != null)
            {
                Vector3 fwd = _cameraObjective.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();
                targetPos = _cameraObjective.position + fwd * forwardOffset;
            }
            else if (_playersManager != null && _playersManager.GetPlayer(0) != null)
            {
                Transform p0 = _playersManager.GetPlayer(0);
                targetPos = p0.position + p0.forward * forwardOffset;
            }
            else
            {
                targetPos = new Vector3(0f, 0.5f, forwardOffset);
            }

            // Snap cleanly onto ground road surface when raycast hits road
            if (Physics.Raycast(targetPos + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 20f))
            {
                targetPos.y = hit.point.y + 0.1f;
            }
            else
            {
                targetPos.y = 0.25f;
            }

            _crownVisual.PlaceLooseAt(targetPos);
        }

        private void HandleCrownPickedUp(int holderId)
        {
            _bannerPopTimer = 1f;
            PlaySfxSafe("ModifierBox_SFX", 1.25f);
            Transform holder = _playersManager != null ? _playersManager.GetPlayer(holderId) : null;
            if (holder != null && _crownVisual != null)
            {
                _crownVisual.AttachToCar(holder);
                CrownRushVisual.SpawnCrownBurst(holder.position, CartoonUITheme.SunGold);
            }
            ShowEventToast($"P{holderId + 1} CLAIMED THE CROWN!", ResolvePlayerColor(holderId), Color.white, 1.8f);
        }

        private void HandleCrownStolen(int fromId, int toId, int bonusPoints)
        {
            _bannerPopTimer = 1f;
            PlaySfxSafe("Hit_SFX", 1.32f);
            Transform newHolder = _playersManager != null ? _playersManager.GetPlayer(toId) : null;
            if (newHolder != null && _crownVisual != null)
            {
                _crownVisual.AttachToCar(newHolder);
                CrownRushVisual.SpawnCrownBurst(newHolder.position, CartoonUITheme.SunGold);
            }
        }

        private void HandleCrownDropped(int droppedById)
        {
            _bannerPopTimer = 1f;
            PlaySfxSafe("PlayerEliminated_SFX", 1.15f);
            PlaceCrownAheadOnRoad(9f);
            ShowEventToast($"P{droppedById + 1} DROPPED THE CROWN!", CartoonUITheme.HotOrange, Color.white, 1.9f);
        }

        private void HandleScorePopup(CrownRushScoreEvent ev)
        {
            string multTag = ev.IsDoublePoints ? " (2X!)" : "";
            ShowEventToast(
                $"P{ev.PlayerId + 1}  +{ev.Points} PTS  -  {ev.Reason}{multTag}",
                ev.IsDoublePoints ? CartoonUITheme.HotOrange : CartoonUITheme.SunGold,
                ev.IsDoublePoints ? Color.white : CartoonUITheme.InkNavy,
                2.0f);
        }

        private void HandleFinalSprintStarted()
        {
            _bannerPopTimer = 1f;
            PlaySfxSafe("CountdownNumbers_SFX", 1.35f);
            if (AudioManager.Instance != null && AudioManager.Instance.OST_AudioSource != null)
                AudioManager.Instance.OST_AudioSource.pitch = 1.18f;
            ShowEventToast("FINAL 30 SECONDS  -  2X POINTS!", CartoonUITheme.HotOrange, Color.white, 2.6f);
        }

        private void HandleOvertimeStarted()
        {
            _bannerPopTimer = 1f;
            PlaySfxSafe("CountdownNumbers_SFX", 1.45f);
            ShowEventToast("SUDDEN DEATH OVERTIME  -  NEXT SCORE WINS!", CartoonUITheme.HotCrimson, Color.white, 3.0f);
        }

        private void HandleWinnerDetermined(int winnerId, CrownRushStanding[] standings)
        {
            if (AudioManager.Instance != null && AudioManager.Instance.OST_AudioSource != null)
                AudioManager.Instance.OST_AudioSource.pitch = 1.0f;
            if (_crownVisual != null) _crownVisual.Hide();
            if (_topDashboardObj != null) _topDashboardObj.SetActive(false);
            if (_eventToastObj != null) _eventToastObj.SetActive(false);

            // Record Competitive League RP for the best-placed human player (or P1 if all AI)
            if (!_rankRecorded)
            {
                _rankRecorded = true;
                int trackedPlayerId = FindTrackedHumanPlayerId(standings);
                int placement = Engine.GetPlacement(trackedPlayerId);
                LastOutcome = CompetitiveRankStore.Shared.RecordCrownRushResult(
                    placement,
                    Engine.GetScore(trackedPlayerId),
                    Engine.GetSteals(trackedPlayerId),
                    Engine.GetKoBounties(trackedPlayerId));

                BuildVictoryRankCard(standings, trackedPlayerId, LastOutcome.Value);
            }

            RoundManager rm = FindObjectOfType<RoundManager>();
            if (rm != null)
            {
                int winScore = Engine.GetScore(winnerId);
                rm.FinishRoundWithWinner(winnerId, $"PLAYER {winnerId + 1} WINS! ({winScore} PTS)");
            }
        }

        private int FindTrackedHumanPlayerId(CrownRushStanding[] standings)
        {
            if (_playersManager != null && standings != null)
            {
                for (int i = 0; i < standings.Length; i++)
                {
                    int pid = standings[i].PlayerId;
                    Transform p = _playersManager.GetPlayer(pid);
                    if (p != null)
                    {
                        PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                        if (v != null && !v.iaEnabled)
                            return pid;
                    }
                }
            }
            return 0;
        }

        private static void PlaySfxSafe(string sfxName, float customPitch = -1f)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX(sfxName, customPitch);
        }

        private Color ResolvePlayerColor(int playerId)
        {
            if (playerId < 0) return CartoonUITheme.SunGold;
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

        private void BuildHud()
        {
            if (_hudCanvasObj != null) return;

            _hudCanvasObj = new GameObject("CrownRushHUDCanvas");
            Canvas canvas = _hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 16;

            CanvasScaler scaler = _hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Top-center Cartoon Championship Dashboard
            _topDashboardObj = new GameObject("CrownRushDashboard");
            _topDashboardObj.transform.SetParent(_hudCanvasObj.transform, false);
            _dashboardRect = _topDashboardObj.AddComponent<RectTransform>();
            _dashboardRect.anchorMin = new Vector2(0.5f, 1f);
            _dashboardRect.anchorMax = new Vector2(0.5f, 1f);
            _dashboardRect.pivot = new Vector2(0.5f, 1f);
            _dashboardRect.anchoredPosition = new Vector2(0f, -20f);
            _dashboardRect.sizeDelta = new Vector2(820f, 126f);

            _dashboardBg = _topDashboardObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_dashboardBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -8f, addInkBorder: true);

            // Top royal purple / gold mode ribbon perched over card edge
            GameObject ribbon = new GameObject("CrownHeaderRibbon");
            ribbon.transform.SetParent(_topDashboardObj.transform, false);
            RectTransform ribRt = ribbon.AddComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 2f);
            ribRt.sizeDelta = new Vector2(430f, 34f);
            _headerRibbonBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_headerRibbonBg, CartoonUITheme.RoyalPurple, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            int targetScoreVal = Engine != null ? Engine.TargetScore : Mathf.Max(1, GameModeConfig.CrownRushTargetScore);
            _headerRibbonText = CartoonUITheme.CreateComicText("RibbonLabel", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                $"CROWN RUSH  |  FIRST TO {targetScoreVal} PTS", 16f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, true);

            // Top row: Holder badge + Crown status headline + Championship Clock on right
            GameObject badgeObj = new GameObject("CrownHolderBadge");
            badgeObj.transform.SetParent(_topDashboardObj.transform, false);
            RectTransform bRt = badgeObj.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(18f, -24f);
            bRt.sizeDelta = new Vector2(82f, 34f);
            _holderBadgeBg = badgeObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_holderBadgeBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _holderBadgeText = CartoonUITheme.CreateComicText("HolderTag", badgeObj.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "CROWN", 16f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

            _statusHeadlineText = CartoonUITheme.CreateComicText("CrownStatusHeadline", _topDashboardObj.transform,
                new Vector2(0f, 1f), new Vector2(0.80f, 1f),
                new Vector2(108f, -56f), new Vector2(-6f, -24f),
                "CROWN LOOSE AHEAD! DRIVE THROUGH TO CLAIM!", 18.5f, Color.white, TextAlignmentOptions.MidlineLeft, true, true);
            _statusHeadlineText.enableWordWrapping = false;

            GameObject clockObj = new GameObject("MatchClock");
            clockObj.transform.SetParent(_topDashboardObj.transform, false);
            _clockRect = clockObj.AddComponent<RectTransform>();
            _clockRect.anchorMin = new Vector2(1f, 1f);
            _clockRect.anchorMax = new Vector2(1f, 1f);
            _clockRect.pivot = new Vector2(1f, 1f);
            _clockRect.anchoredPosition = new Vector2(-18f, -21f);
            _clockRect.sizeDelta = new Vector2(150f, 40f);
            _clockText = clockObj.AddComponent<TextMeshProUGUI>();
            _clockText.alignment = TextAlignmentOptions.MidlineRight;
            CartoonUITheme.StyleComicText(_clockText, 34f, CartoonUITheme.SunGold, true, true);

            // Bottom row: compact live score progress meters for active slots ONLY (F-268 #16 & #21)
            int count = Engine != null
                ? Engine.PlayerCount
                : (_playersManager != null && _playersManager.players != null ? Mathf.Clamp(_playersManager.players.Length, 2, 4) : 4);
            _scoreRowRects = new RectTransform[count];
            _scoreRowBgs = new Image[count];
            _scoreRowBorders = new Image[count];
            _scoreBarFills = new Image[count];
            _scoreValueTexts = new TextMeshProUGUI[count];
            _crownTags = new GameObject[count];
            _lastScoreStrings = new string[count];

            int visibleSlots = 0;
            for (int i = 0; i < count; i++)
            {
                if (Engine == null || Engine.IsSlotActive(i)) visibleSlots++;
            }
            visibleSlots = Mathf.Max(1, visibleSlots);

            float totalW = 784f;
            float gap = 10f;
            float cardW = (totalW - gap * (visibleSlots - 1)) / visibleSlots;
            float startX = 18f;
            int visIdx = 0;

            var onlineNetHud = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnlineHud = onlineNetHud != null && onlineNetHud.IsOnlineSessionActive && onlineNetHud.LobbyState != null;

            for (int i = 0; i < count; i++)
            {
                if (Engine != null && !Engine.IsSlotActive(i)) continue;
                Color pCol = ResolvePlayerColor(i);

                bool isCpuSlot = false;
                if (isOnlineHud && i < onlineNetHud.LobbyState.Slots.Length)
                {
                    isCpuSlot = !onlineNetHud.LobbyState.Slots[i].Occupied;
                }
                else if (_playersManager != null)
                {
                    Transform pCar = _playersManager.GetPlayer(i);
                    PlayerVehicleScript pvCar = pCar != null ? pCar.GetComponent<PlayerVehicleScript>() : null;
                    if (pvCar != null && pvCar.iaEnabled) isCpuSlot = true;
                }
                string slotLabel = isCpuSlot ? "CPU" : $"P{i + 1}";

                GameObject slot = new GameObject($"ScoreSlot_P{i + 1}");
                slot.transform.SetParent(_topDashboardObj.transform, false);
                RectTransform sRt = slot.AddComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0f);
                sRt.anchorMax = new Vector2(0f, 0f);
                sRt.pivot = new Vector2(0f, 0f);
                sRt.anchoredPosition = new Vector2(startX + (visIdx++) * (cardW + gap), 12f);
                sRt.sizeDelta = new Vector2(cardW, 50f);
                _scoreRowRects[i] = sRt;

                Image sBg = slot.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(sBg, CartoonUITheme.NavyDeep, pill: false, shadowOffsetY: -2f, addInkBorder: true);
                _scoreRowBgs[i] = sBg;

                // Player pill + points text
                GameObject pPill = new GameObject("PBadge");
                pPill.transform.SetParent(slot.transform, false);
                RectTransform ppRt = pPill.AddComponent<RectTransform>();
                ppRt.anchorMin = new Vector2(0f, 1f);
                ppRt.anchorMax = new Vector2(0f, 1f);
                ppRt.pivot = new Vector2(0f, 1f);
                ppRt.anchoredPosition = new Vector2(6f, -5f);
                ppRt.sizeDelta = new Vector2(isCpuSlot ? 42f : 34f, 22f);
                Image ppImg = pPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(ppImg, pCol, pill: true, shadowOffsetY: 0f, addInkBorder: false);
                CartoonUITheme.CreateComicText("PTxt", pPill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    slotLabel, 13.0f, Color.white, TextAlignmentOptions.Center, true, true);

                // Golden KING tag (shown only on current holder)
                GameObject crownTag = new GameObject("CrownTag");
                crownTag.transform.SetParent(slot.transform, false);
                RectTransform ctRt = crownTag.AddComponent<RectTransform>();
                ctRt.anchorMin = new Vector2(0f, 1f);
                ctRt.anchorMax = new Vector2(0f, 1f);
                ctRt.pivot = new Vector2(0f, 1f);
                ctRt.anchoredPosition = new Vector2(isCpuSlot ? 52f : 44f, -6f);
                ctRt.sizeDelta = new Vector2(46f, 20f);
                Image ctImg = crownTag.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(ctImg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: 0f, addInkBorder: false);
                CartoonUITheme.CreateComicText("CTxt", crownTag.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "KING", 10.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
                crownTag.SetActive(false);
                _crownTags[i] = crownTag;

                _scoreValueTexts[i] = CartoonUITheme.CreateComicText("ScoreTxt", slot.transform,
                    new Vector2(0.48f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -27f), new Vector2(-8f, -4f),
                    $"0/{targetScoreVal}", 15f, Color.white, TextAlignmentOptions.MidlineRight, true, true);
                _scoreValueTexts[i].enableWordWrapping = false;

                // Score fill bar track (compact crisp capsule sprite -> zero blobby clamping!)
                GameObject track = new GameObject("Track");
                track.transform.SetParent(slot.transform, false);
                RectTransform trRt = track.AddComponent<RectTransform>();
                trRt.anchorMin = new Vector2(0f, 0f);
                trRt.anchorMax = new Vector2(1f, 0f);
                trRt.pivot = new Vector2(0.5f, 0f);
                trRt.anchoredPosition = new Vector2(0f, 6f);
                trRt.sizeDelta = new Vector2(-14f, 12f);
                Image trImg = track.AddComponent<Image>();

                GameObject fill = new GameObject("Fill");
                fill.transform.SetParent(track.transform, false);
                RectTransform fRt = fill.AddComponent<RectTransform>();
                fRt.anchorMin = new Vector2(0f, 0f);
                fRt.anchorMax = new Vector2(0.02f, 1f);
                fRt.offsetMin = new Vector2(2f, 2f);
                fRt.offsetMax = new Vector2(-2f, -2f);
                Image fImg = fill.AddComponent<Image>();
                CartoonUITheme.StyleProgressBar(trImg, fImg, new Color(0.05f, 0.07f, 0.14f, 1f), pCol, 12f);
                _scoreBarFills[i] = fImg;

                Transform slotBorder = slot.transform.Find("MB_ComicBorder");
                if (slotBorder != null)
                {
                    _scoreRowBorders[i] = slotBorder.GetComponent<Image>();
                    slotBorder.SetAsLastSibling();
                }
            }

            // Floating event toast just below top dashboard
            _eventToastObj = new GameObject("CrownEventToast");
            _eventToastObj.transform.SetParent(_hudCanvasObj.transform, false);
            _eventToastRect = _eventToastObj.AddComponent<RectTransform>();
            _eventToastRect.anchorMin = new Vector2(0.5f, 1f);
            _eventToastRect.anchorMax = new Vector2(0.5f, 1f);
            _eventToastRect.pivot = new Vector2(0.5f, 1f);
            _eventToastRect.anchoredPosition = new Vector2(0f, -158f);
            _eventToastRect.sizeDelta = new Vector2(540f, 44f);
            _eventToastCg = _eventToastObj.AddComponent<CanvasGroup>();
            _eventToastCg.alpha = 0f;
            _eventToastBg = _eventToastObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_eventToastBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -4f, addInkBorder: true);
            _eventToastText = CartoonUITheme.CreateComicText("ToastTxt", _eventToastObj.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 2f), new Vector2(-18f, -2f),
                "", 20f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            Transform tBorder = _eventToastObj.transform.Find("MB_ComicBorder");
            if (tBorder != null) tBorder.SetAsLastSibling();
            _eventToastObj.SetActive(false);

            Transform dashBorder = _topDashboardObj.transform.Find("MB_ComicBorder");
            if (dashBorder != null) dashBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();
        }

        private void ShowEventToast(string message, Color bgColor, Color textColor, float duration)
        {
            if (_eventToastObj == null) return;
            _eventToastObj.SetActive(true);
            _eventToastDuration = Mathf.Max(0.75f, duration);
            _eventToastTimer = _eventToastDuration;
            if (_eventToastCg != null) _eventToastCg.alpha = 0f;
            if (_eventToastBg != null) _eventToastBg.color = bgColor;
            if (_eventToastText != null)
            {
                _eventToastText.text = message;
                _eventToastText.color = textColor;
            }
        }

        private void RefreshHudDisplay()
        {
            if (Engine == null || _topDashboardObj == null) return;

            bool doublePts = Engine.PointMultiplier > 1;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (doublePts ? 12f : 5f));

            if (_dashboardRect != null)
            {
                float pop = 1f + _bannerPopTimer * 0.06f;
                _dashboardRect.localScale = new Vector3(pop, pop, 1f);
            }

            if (_headerRibbonBg != null && _headerRibbonText != null)
            {
                string nextHeader;
                if (Engine.IsOvertime)
                {
                    _headerRibbonBg.color = Color.Lerp(CartoonUITheme.HotCrimson, CartoonUITheme.HotOrange, pulse);
                    nextHeader = "SUDDEN DEATH OVERTIME  |  2X POINTS!";
                    _headerRibbonText.color = Color.white;
                }
                else if (Engine.IsFinalSprint)
                {
                    _headerRibbonBg.color = Color.Lerp(CartoonUITheme.HotOrange, CartoonUITheme.SunGold, pulse * 0.45f);
                    nextHeader = $"FINAL 30s SPRINT!  |  2X POINTS  |  TARGET {Engine.TargetScore}";
                    _headerRibbonText.color = Color.white;
                }
                else
                {
                    _headerRibbonBg.color = CartoonUITheme.RoyalPurple;
                    nextHeader = $"CROWN RUSH  |  FIRST TO {Engine.TargetScore} PTS";
                    _headerRibbonText.color = CartoonUITheme.SunGold;
                }
                if (_lastHeaderStr != nextHeader)
                {
                    _lastHeaderStr = nextHeader;
                    _headerRibbonText.text = nextHeader;
                }
            }

            if (_clockText != null)
            {
                string nextClock;
                if (Engine.IsOvertime)
                {
                    nextClock = "OT!";
                    _clockText.color = CartoonUITheme.HotCrimson;
                }
                else
                {
                    int secTotal = Mathf.CeilToInt(Engine.TimeRemaining);
                    int mins = secTotal / 60;
                    int secs = secTotal % 60;
                    nextClock = $"{mins}:{secs:00}";
                    _clockText.color = Engine.IsFinalSprint
                        ? Color.Lerp(CartoonUITheme.SunGold, CartoonUITheme.HotOrange, pulse)
                        : CartoonUITheme.SunGold;
                }
                if (_lastClockStr != nextClock)
                {
                    _lastClockStr = nextClock;
                    _clockText.text = nextClock;
                }
            }

            if (_clockRect != null)
            {
                float cs = doublePts ? 1f + pulse * 0.10f : 1f;
                _clockRect.localScale = new Vector3(cs, cs, 1f);
            }

            int holder = Engine.CrownHolderId;
            if (_holderBadgeBg != null && _holderBadgeText != null)
            {
                if (holder >= 0)
                {
                    if (_lastResolvedHolderColorId != holder)
                    {
                        _lastResolvedHolderColorId = holder;
                        _cachedHolderColor = ResolvePlayerColor(holder);
                    }
                    _holderBadgeBg.color = _cachedHolderColor;
                    string nextBadge = $"P{holder + 1}";
                    if (_lastHolderBadgeStr != nextBadge)
                    {
                        _lastHolderBadgeStr = nextBadge;
                        _holderBadgeText.text = nextBadge;
                    }
                    _holderBadgeText.color = Color.white;
                }
                else
                {
                    _lastResolvedHolderColorId = -1;
                    _holderBadgeBg.color = CartoonUITheme.SunGold;
                    if (_lastHolderBadgeStr != "LOOSE")
                    {
                        _lastHolderBadgeStr = "LOOSE";
                        _holderBadgeText.text = "LOOSE";
                    }
                    _holderBadgeText.color = CartoonUITheme.InkNavy;
                }
            }

            if (_statusHeadlineText != null)
            {
                string nextHeadline;
                if (holder >= 0)
                {
                    string rate = doublePts ? "+8/s (2X!)" : "+4/s";
                    nextHeadline = $"HOLDS THE CROWN ({rate})  -  RAM TO STEAL!";
                    _statusHeadlineText.color = doublePts ? CartoonUITheme.SunGold : Color.white;
                }
                else
                {
                    nextHeadline = "GOLDEN CROWN IS LOOSE AHEAD! RACE TO CLAIM IT!";
                    _statusHeadlineText.color = CartoonUITheme.SunGold;
                }
                if (_lastStatusHeadlineStr != nextHeadline)
                {
                    _lastStatusHeadlineStr = nextHeadline;
                    _statusHeadlineText.text = nextHeadline;
                }
            }

            int target = Mathf.Max(1, Engine.TargetScore);
            for (int i = 0; i < Engine.PlayerCount; i++)
            {
                int sc = Engine.GetScore(i);
                float norm = Mathf.Clamp01(sc / (float)target);
                bool isHolder = holder == i;

                if (_scoreValueTexts != null && i < _scoreValueTexts.Length && _scoreValueTexts[i] != null)
                {
                    string nextScore = $"{sc}/{target}";
                    if (_lastScoreStrings == null || i >= _lastScoreStrings.Length || _lastScoreStrings[i] != nextScore)
                    {
                        if (_lastScoreStrings != null && i < _lastScoreStrings.Length) _lastScoreStrings[i] = nextScore;
                        _scoreValueTexts[i].text = nextScore;
                    }
                }

                if (_scoreBarFills != null && i < _scoreBarFills.Length && _scoreBarFills[i] != null)
                {
                    RectTransform fRt = _scoreBarFills[i].rectTransform;
                    fRt.anchorMax = new Vector2(Mathf.Max(0.03f, norm), 1f);
                }

                if (_crownTags != null && i < _crownTags.Length && _crownTags[i] != null && _crownTags[i].activeSelf != isHolder)
                    _crownTags[i].SetActive(isHolder);

                if (_scoreRowBgs != null && i < _scoreRowBgs.Length && _scoreRowBgs[i] != null)
                {
                    _scoreRowBgs[i].color = isHolder
                        ? new Color(0.24f, 0.16f, 0.44f, 0.98f)
                        : CartoonUITheme.NavyDeep;
                }
                if (_scoreRowBorders != null && i < _scoreRowBorders.Length && _scoreRowBorders[i] != null)
                {
                    _scoreRowBorders[i].color = isHolder ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                }
            }
        }

        private void BuildVictoryRankCard(CrownRushStanding[] standings, int trackedPlayerId, CompetitiveMatchOutcome outcome)
        {
            if (_hudCanvasObj == null) BuildHud();
            if (_victoryRankCardObj != null) Destroy(_victoryRankCardObj);

            // Sleek bottom-center Competitive League Podium strip (clean gap below WinnerUI Exit button!)
            _victoryRankCardObj = new GameObject("CrownRushCompetitiveRankCard");
            _victoryRankCardObj.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform rt = _victoryRankCardObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 12f);
            rt.sizeDelta = new Vector2(1080f, 148f);

            Image bg = _victoryRankCardObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Top floating league header badge
            GameObject topTag = new GameObject("LeagueBanner");
            topTag.transform.SetParent(_victoryRankCardObj.transform, false);
            RectTransform ttRt = topTag.AddComponent<RectTransform>();
            ttRt.anchorMin = new Vector2(0.5f, 1f);
            ttRt.anchorMax = new Vector2(0.5f, 1f);
            ttRt.pivot = new Vector2(0.5f, 0.5f);
            ttRt.anchoredPosition = new Vector2(0f, 2f);
            ttRt.sizeDelta = new Vector2(360f, 30f);
            Image ttBg = topTag.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ttBg, outcome.Promoted ? CartoonUITheme.Emerald : CartoonUITheme.RoyalPurple, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            string topTitle = outcome.Promoted
                ? $"RANK PROMOTED!  ->  {CompetitiveRankStore.GetTierName(outcome.NewTier)}!"
                : "COMPETITIVE CROWN LEAGUE";
            CartoonUITheme.CreateComicText("LeagueTitle", topTag.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                topTitle, 15f, Color.white, TextAlignmentOptions.Center, true, true);

            // Left block: Rank Tier Medallion + RP Delta + Progress Bar to Next League
            Color tierColor = CompetitiveRankStore.GetTierColor(outcome.NewTier);
            GameObject tierPill = new GameObject("RankTierBadge");
            tierPill.transform.SetParent(_victoryRankCardObj.transform, false);
            RectTransform tpRt = tierPill.AddComponent<RectTransform>();
            tpRt.anchorMin = new Vector2(0f, 0.5f);
            tpRt.anchorMax = new Vector2(0f, 0.5f);
            tpRt.pivot = new Vector2(0f, 0.5f);
            tpRt.anchoredPosition = new Vector2(20f, 14f);
            tpRt.sizeDelta = new Vector2(180f, 50f);
            Image tpBg = tierPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tpBg, tierColor, pill: true, shadowOffsetY: -4f, addInkBorder: true);
            Color tierTextCol = (outcome.NewTier == CompetitiveRankTier.Gold || outcome.NewTier == CompetitiveRankTier.Silver || outcome.NewTier == CompetitiveRankTier.Platinum)
                ? CartoonUITheme.InkNavy : Color.white;
            CartoonUITheme.CreateComicText("TierTxt", tierPill.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                CompetitiveRankStore.GetTierName(outcome.NewTier), 23f, tierTextCol, TextAlignmentOptions.Center, true, tierTextCol == Color.white);

            string deltaStr = outcome.RatingDelta >= 0 ? $"+{outcome.RatingDelta} RP" : $"{outcome.RatingDelta} RP";
            Color deltaCol = outcome.RatingDelta >= 0 ? CartoonUITheme.Emerald : CartoonUITheme.CoralRed;
            TextMeshProUGUI rpTxt = CartoonUITheme.CreateComicText("RpHeadline", _victoryRankCardObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0.52f, 0.5f),
                new Vector2(214f, 10f), new Vector2(-8f, 44f),
                $"{outcome.NewRating} RP  ({deltaStr})", 26f, deltaCol, TextAlignmentOptions.MidlineLeft, true, true);
            rpTxt.enableWordWrapping = false;

            string streakStr = outcome.WinStreak >= 2
                ? $"STREAK: {outcome.WinStreak}x   |   STEALS: {outcome.MatchSteals}   |   KOs: {outcome.MatchKoBounties}"
                : $"P{trackedPlayerId + 1}: #{outcome.Placement0To3 + 1}   |   STEALS: {outcome.MatchSteals}   |   KOs: {outcome.MatchKoBounties}";
            TextMeshProUGUI subTxt = CartoonUITheme.CreateComicText("StreakSub", _victoryRankCardObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0.52f, 0.5f),
                new Vector2(214f, -16f), new Vector2(-8f, 10f),
                streakStr, 15f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, true, false);
            subTxt.enableWordWrapping = false;

            // League progress bar at bottom-left
            float tierProg = CompetitiveRankStore.GetTierProgress01(outcome.NewRating);
            int nextThresh = CompetitiveRankStore.GetNextTierThreshold(outcome.NewRating);
            GameObject progTrack = new GameObject("RankProgressTrack");
            progTrack.transform.SetParent(_victoryRankCardObj.transform, false);
            RectTransform ptRt = progTrack.AddComponent<RectTransform>();
            ptRt.anchorMin = new Vector2(0f, 0f);
            ptRt.anchorMax = new Vector2(0f, 0f);
            ptRt.pivot = new Vector2(0f, 0f);
            ptRt.anchoredPosition = new Vector2(20f, 14f);
            ptRt.sizeDelta = new Vector2(510f, 24f);
            Image ptImg = progTrack.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ptImg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: 0f, addInkBorder: true);

            GameObject progFill = new GameObject("RankProgressFill");
            progFill.transform.SetParent(progTrack.transform, false);
            RectTransform pfRt = progFill.AddComponent<RectTransform>();
            pfRt.anchorMin = new Vector2(0f, 0f);
            pfRt.anchorMax = new Vector2(Mathf.Max(0.05f, tierProg), 1f);
            pfRt.offsetMin = new Vector2(4f, 4f);
            pfRt.offsetMax = new Vector2(-4f, -4f);
            Image pfImg = progFill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(null, pfImg, CartoonUITheme.NavyDeep, tierColor, 20f);

            string nextGoalStr = outcome.NewTier == CompetitiveRankTier.Champion
                ? "MAX RANK REACHED!"
                : $"NEXT LEAGUE: {nextThresh} RP";
            CartoonUITheme.CreateComicText("NextGoalTxt", progTrack.transform,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                nextGoalStr, 13.5f, Color.white, TextAlignmentOptions.Center, true, false);

            // Right block: Final Match Standings (#1 .. #4)
            GameObject standBox = new GameObject("StandingsPanel");
            standBox.transform.SetParent(_victoryRankCardObj.transform, false);
            RectTransform sbRt = standBox.AddComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0.5f);
            sbRt.anchorMax = new Vector2(1f, 0.5f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.anchoredPosition = new Vector2(-18f, -4f);
            sbRt.sizeDelta = new Vector2(510f, 112f);
            Image sbImg = standBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(sbImg, CartoonUITheme.NavyDeep, pill: false, shadowOffsetY: 0f, addInkBorder: true);

            if (standings != null)
            {
                for (int i = 0; i < Mathf.Min(4, standings.Length); i++)
                {
                    CrownRushStanding st = standings[i];
                    float y = -8f - i * 25f;
                    string medal = i == 0 ? "1ST" : (i == 1 ? "2ND" : (i == 2 ? "3RD" : "4TH"));
                    Color rowCol = i == 0 ? CartoonUITheme.SunGold : CartoonUITheme.CreamCard;
                    string line = $"{medal}   P{st.PlayerId + 1}   |   {st.Score} PTS   |   {st.Steals} STEALS   |   {st.KoBounties} KOs";
                    TextMeshProUGUI rTxt = CartoonUITheme.CreateComicText($"StandRow_{i}", standBox.transform,
                        new Vector2(0f, 1f), new Vector2(1f, 1f),
                        new Vector2(14f, y - 22f), new Vector2(-14f, y),
                        line, 15f, rowCol, TextAlignmentOptions.MidlineLeft, i == 0, false);
                    rTxt.enableWordWrapping = false;
                }
            }

            Transform cardBorder = _victoryRankCardObj.transform.Find("MB_ComicBorder");
            if (cardBorder != null) cardBorder.SetAsLastSibling();
            topTag.transform.SetAsLastSibling();
        }
    }
}
