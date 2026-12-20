using System;
using System.Collections.Generic;
using MotorBrawl.Campaign;
using MotorBrawl.Core;
using MotorBrawl.CrownRush;
using MotorBrawl.Online;
using MotorBrawl.Race;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Tournament
{
    /// <summary>
    /// F-173 / F-174 / F-175: In-arena orchestrator for Mario Kart-style Tournament Mode.
    /// - Shows a compact top-left Tournament round & leader pill during gameplay (100% clear of HOLD GAS! & PlayersHUD).
    /// - Tracks real 1st..4th finishing order across ALL modes (Deathmatch eliminations, Crown Rush scores, Race Mode laps).
    /// - Intercepts RoundManager.OnRoundFinished, suppresses legacy WinnerUI, awards Mario Kart placement points
    ///   (1st +10, 2nd +6, 3rd +3, 4th +1), and plays a full 4-stage choreographed Mario Kart standings animation:
    ///   Stage 1 (Before standings) -> Stage 2 (Staggered +10/+6/+3/+1 pop-ins + chimes) ->
    ///   Stage 3 (Tick-by-tick score count-up + animated progress bars + ticks) ->
    ///   Stage 4 (Physical vertical row swaps + medal flip + up/down rank arrows + leader glow),
    ///   leading cleanly into the Next Round or the Final 3D Golden Cup Podium Ceremony.
    /// </summary>
    public sealed class TournamentRuntimeManager : MonoBehaviour
    {
        public static TournamentRuntimeManager Instance { get; private set; }

        // 4-Stage Mario Kart Standings Choreography Timeline (seconds, unscaled)
        public const float Stage1BeforeEnd = 0.65f;
        public const float Stage2BonusEnd = 1.48f;
        public const float Stage3CountUpEnd = 2.55f;
        public const float Stage4ReorderEnd = 3.45f;

        private const float RowStartY = -162f;
        private const float RowHeight = 82f;
        private const float RowGap = 12f;

        private readonly List<int> _eliminationOrder = new List<int>(4);
        private bool _roundHandled;
        private bool _transitioning;
        private bool _frozeTimeScale;

        // Compact in-round HUD pill (top-left)
        private GameObject _hudCanvasObj;
        private TextMeshProUGUI _hudPillText;

        // 4-Stage Animated Mario Kart Points List modal
        private GameObject _standingsCanvasObj;
        private CanvasGroup _standingsCg;
        private RectTransform _standingsCardRt;
        private TextMeshProUGUI _stageBannerText;
        private Image _stageBannerBorder;
        private RectTransform _stageBannerRt;
        private RectTransform _nextPreviewRt;
        private CanvasGroup _nextPreviewCg;
        private AudioSource _uiAudioSource;

        private float _standingsAnimTime;
        private bool _isFinalRoundStandings;
        private bool _isOnlineClientModal;
        private string _winnerBannerString;
        private Color _winnerBannerColor;
        private string _previousStandingsString;
        private string _updatingStandingsString;
        private int _lastStageAnnounced = -1;
        private bool _playedSwapCompleteSfx;
        private float _lastTickSfxTime = -10f;

        private readonly List<AnimatedStandingsRow> _animatedRows = new List<AnimatedStandingsRow>();
        private readonly List<Button> _modalButtons = new List<Button>();
        private readonly List<Image> _modalButtonBgs = new List<Image>();
        private readonly List<Color> _modalBaseColors = new List<Color>();
        private int _selectedModalBtnIdx;
        private float _modalInputUnlockTime;
        private bool _prevLeft, _prevRight, _prevUp, _prevDown, _prevAccept, _prevDecline;

        private TournamentPodiumCeremony _podiumCeremony;
        private GameObject _podiumTransitionCanvas;
        private Coroutine _podiumFadeCoroutine;

        private sealed class AnimatedStandingsRow
        {
            public TournamentStandingEntry Entry;
            public RectTransform RowRt;
            public Image RowBg;
            public Image RowBorder;
            public RectTransform MedalRt;
            public Image MedalBg;
            public TextMeshProUGUI MedalText;
            public RectTransform DeltaBadgeRt;
            public TextMeshProUGUI DeltaText;
            public TextMeshProUGUI TotalText;
            public RectTransform TotalTextRt;
            public RectTransform ProgressFillRt;
            public RectTransform RankChangePillRt;
            public Image RankChangePillBg;
            public TextMeshProUGUI RankChangeText;

            public float StartY;
            public float TargetY;
            public float StartFill01;
            public float TargetFill01;
            public int DisplayedPoints;
            public string PtsSuffix;
            public Color OldMedalColor;
            public Color NewMedalColor;
            public string OldOrdLabel;
            public string NewOrdLabel;
            public Color CarColor;
            public float BonusAppearDelay;
            public bool PlayedBonusPopSfx;
            public bool FlippedMedal;
            public bool PunchedTotal;
        }

        public bool IsShowingStandingsModal => _standingsCanvasObj != null && _standingsCanvasObj.activeSelf;
        public bool IsStandingsAnimationComplete => _standingsAnimTime >= Stage4ReorderEnd;
        public float StandingsAnimationTime => _standingsAnimTime;
        public bool IsShowingPodium => _podiumCeremony != null;
        public TournamentPodiumCeremony ActivePodium => _podiumCeremony;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            RoundManager.OnRoundFinished += HandleRoundFinished;
            VehicleTriggerAndCollisionEvents.OnPlayerEliminated += HandlePlayerEliminated;
            if (OnlineMultiplayerManager.Instance != null)
                OnlineMultiplayerManager.Instance.OnTournamentStateReceived += HandleNetworkTournamentState;
        }

        private void Start()
        {
            if (!TournamentSession.IsActive || TournamentSession.ActiveEngine == null)
            {
                enabled = false;
                return;
            }

            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.OnTournamentStateReceived -= HandleNetworkTournamentState;
                OnlineMultiplayerManager.Instance.OnTournamentStateReceived += HandleNetworkTournamentState;
            }

            // F-173: On Round 2..N of a Tournament, dismiss HOW TO BRAWL automatically so consecutive Cup rounds
            // jump straight into 3-2-1-GO action without repeating the tutorial popup!
            if (TournamentSession.ActiveEngine.CurrentRoundIndex > 0)
            {
                TutorialWindow tut = FindObjectOfType<TutorialWindow>(true);
                if (tut != null) tut.DismissNow();
            }

            RefreshSlotVisualsFromLiveCars();
            BuildInRoundHudPill();
        }

        private void OnDisable()
        {
            RoundManager.OnRoundFinished -= HandleRoundFinished;
            VehicleTriggerAndCollisionEvents.OnPlayerEliminated -= HandlePlayerEliminated;
            if (OnlineMultiplayerManager.Instance != null)
                OnlineMultiplayerManager.Instance.OnTournamentStateReceived -= HandleNetworkTournamentState;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_frozeTimeScale)
            {
                Time.timeScale = 1f;
                _frozeTimeScale = false;
            }
            if (_hudCanvasObj != null) Destroy(_hudCanvasObj);
            if (_standingsCanvasObj != null) Destroy(_standingsCanvasObj);
            if (_podiumTransitionCanvas != null) Destroy(_podiumTransitionCanvas);
            if (_podiumCeremony != null) Destroy(_podiumCeremony.gameObject);
        }

        private AudioSource EnsureUiAudioSource()
        {
            if (_uiAudioSource == null)
            {
                _uiAudioSource = gameObject.AddComponent<AudioSource>();
                _uiAudioSource.spatialBlend = 0f;
                _uiAudioSource.ignoreListenerPause = true;
            }
            return _uiAudioSource;
        }

        private void PlayUiClip(AudioClip clip, float volume = 0.65f, float pitch = 1f)
        {
            if (clip == null) return;
            AudioSource src = EnsureUiAudioSource();
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            src.PlayOneShot(clip, volume);
        }

        private void RefreshSlotVisualsFromLiveCars()
        {
            TournamentEngine engine = TournamentSession.ActiveEngine;
            if (engine == null) return;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;

            GameObject hudObj = GameObject.Find("HUD");
            PlayersHUDManager hudMgr = hudObj != null ? hudObj.GetComponentInChildren<PlayersHUDManager>(true) : null;

            int maxSlots = pm != null && pm.players != null
                ? Mathf.Min(TournamentEngine.MaxPlayers, pm.players.Length)
                : TournamentEngine.MaxPlayers;

            for (int i = 0; i < maxSlots; i++)
            {
                if (!engine.IsSlotActive(i)) continue;
                int slotColor = engine.GetSlotColorIndex(i);
                if (pm != null)
                {
                    Transform p = pm.GetPlayer(i);
                    if (p != null)
                    {
                        OnlineCarColorUtility.ApplyColorToCar(p, slotColor, applyToonIfEnabled: true);
                        var hat = p.GetComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
                        if (hat != null && hat.CurrentHat != HatId.None)
                            engine.UpdateSlotVisuals(i, slotColor, hat.CurrentHat);
                    }
                }
                if (hudMgr != null)
                {
                    PlayersHUD pHud = hudMgr.GetPlayerHUD(i);
                    if (pHud != null)
                        pHud.ApplyPlayerColor(OnlineCarColorUtility.GetSwatchColor(slotColor));
                }
            }
        }

        private void HandlePlayerEliminated(int playerId)
        {
            if (_roundHandled) return;
            if (playerId < 0 || playerId >= TournamentEngine.MaxPlayers) return;
            if (!_eliminationOrder.Contains(playerId))
                _eliminationOrder.Add(playerId);
        }

        private void BuildInRoundHudPill()
        {
            TournamentEngine engine = TournamentSession.ActiveEngine;
            if (engine == null) return;

            _hudCanvasObj = new GameObject("TournamentRoundHudCanvas");
            Canvas canvas = _hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;

            CanvasScaler scaler = _hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // F-174: Dock Tournament round pill cleanly in top-left corner so it NEVER overlaps
            // bottom-center HOLD GAS! start-boost gauge, top-center Race/Crown bars, or right-side PlayersHUD!
            GameObject pill = new GameObject("TournamentRoundPill", typeof(RectTransform));
            pill.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform rt = pill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(18f, -16f);
            rt.sizeDelta = new Vector2(460f, 42f);

            Image bg = pill.AddComponent<Image>();
            bg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            string tourneyWord = LocalizationManager.TranslateText("TOURNAMENT");
            string roundWord = LocalizationManager.TranslateText("ROUND");
            int roundNum = Mathf.Clamp(engine.CurrentRoundIndex + 1, 1, engine.TotalRounds);
            string label;
            if (engine.CompletedRounds > 0)
            {
                var standings = engine.GetRankedStandings();
                string ptsWord = LocalizationManager.TranslateText("PTS");
                string ord1 = LocalizationManager.Get("word.ord_1", "1ST");
                label = $"{tourneyWord}  {roundWord} {roundNum}/{engine.TotalRounds}   |   {ord1}: {standings[0].DisplayName} ({standings[0].Points} {ptsWord})";
            }
            else
            {
                TournamentRoundSpec spec = engine.CurrentRoundSpec;
                string mapWord = LocalizationManager.TranslateText(spec.GetMapDisplayKey());
                label = $"{tourneyWord}  {roundWord} {roundNum}/{engine.TotalRounds}   |   {mapWord}";
            }

            _hudPillText = CartoonUITheme.CreateComicText(
                "RoundPillText", pill.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                label, 18.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: true);
            _hudPillText.enableWordWrapping = false;
            _hudPillText.enableAutoSizing = true;
            _hudPillText.fontSizeMin = 13f;
            _hudPillText.fontSizeMax = 18.5f;
        }

        private void HandleRoundFinished(int winnerPlayerId)
        {
            if (_roundHandled) return;
            if (!TournamentSession.IsActive || TournamentSession.ActiveEngine == null) return;

            var onlineNet = OnlineMultiplayerManager.Instance;
            bool isOnlineActive = onlineNet != null && onlineNet.IsOnlineSessionActive;
            bool isOnlineClient = isOnlineActive && onlineNet.IsClientOnly;

            SuppressLegacyWinnerUI();

            if (isOnlineClient)
            {
                FreezeLiveVehicles(freezeTimeScale: false);
                return;
            }

            _roundHandled = true;
            FreezeLiveVehicles(freezeTimeScale: !isOnlineActive);

            TournamentEngine engine = TournamentSession.ActiveEngine;
            int[] orderedSlots = ComputeRealRoundPlacements(winnerPlayerId, engine);
            bool finishedCup = engine.RecordRoundPlacements(orderedSlots);

            if (isOnlineActive && onlineNet.IsHost)
            {
                onlineNet.HostBroadcastTournamentState(engine.BuildNetworkPacket());
            }

            // F-175: Always show the 4-stage Mario Kart animated standings first (including Final Round so
            // players watch the decisive final points & position swaps before launching the 3D Golden Cup Podium!).
            BuildBetweenRoundPointsModal(engine, isOnlineClient: false, isFinalRound: finishedCup);
        }

        private void HandleNetworkTournamentState(OnlineTournamentSyncPacket pkt)
        {
            if (pkt == null) return;
            var onlineNet = OnlineMultiplayerManager.Instance;
            if (onlineNet == null || !onlineNet.IsClientOnly) return;

            TournamentSession.ApplyNetworkSnapshot(pkt);
            TournamentEngine engine = TournamentSession.ActiveEngine;
            if (engine == null) return;

            if (engine.Phase == TournamentPhase.BetweenRounds || engine.Phase == TournamentPhase.FinalPodium)
            {
                _roundHandled = true;
                SuppressLegacyWinnerUI();
                FreezeLiveVehicles(freezeTimeScale: false);
                if (engine.Phase == TournamentPhase.FinalPodium && IsShowingStandingsModal && _isFinalRoundStandings)
                {
                    ShowFinal3DPodium(engine, isOnlineClient: true);
                }
                else
                {
                    BuildBetweenRoundPointsModal(engine, isOnlineClient: true, isFinalRound: engine.Phase == TournamentPhase.FinalPodium);
                }
            }
        }

        private int[] ComputeRealRoundPlacements(int winnerSlot, TournamentEngine engine)
        {
            var hints = new List<int>(TournamentEngine.MaxPlayers);

            if (RaceCircuitManager.IsRaceActive && RaceCircuitManager.Instance != null && RaceCircuitManager.Instance.ProgressTracker != null)
            {
                var raceStandings = RaceCircuitManager.Instance.ProgressTracker.GetRankedStandings();
                if (raceStandings != null)
                {
                    for (int i = 0; i < raceStandings.Count; i++)
                        hints.Add(raceStandings[i].SlotIndex);
                }
                return engine.ResolveRoundOrder(winnerSlot, hints);
            }

            if (GameModeConfig.IsCrownRush && CrownRushManager.Instance != null && CrownRushManager.Instance.Engine != null)
            {
                CrownRushStanding[] crStandings = CrownRushManager.Instance.Engine.GetRankedStandings();
                if (crStandings != null)
                {
                    for (int i = 0; i < crStandings.Length; i++)
                        hints.Add(crStandings[i].PlayerId);
                }
                return engine.ResolveRoundOrder(winnerSlot, hints);
            }

            var stillAlive = new List<(int slot, int lives)>();
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;

            for (int i = 0; i < TournamentEngine.MaxPlayers; i++)
            {
                if (!engine.IsSlotActive(i) || i == winnerSlot) continue;
                if (_eliminationOrder.Contains(i)) continue;
                int lives = 0;
                if (pm != null)
                {
                    Transform p = pm.GetPlayer(i);
                    PlayerVehicleScript pv = p != null ? p.GetComponent<PlayerVehicleScript>() : null;
                    if (pv != null && p.gameObject.activeInHierarchy)
                        lives = pv.lifes;
                }
                stillAlive.Add((i, lives));
            }
            stillAlive.Sort((a, b) =>
            {
                int cmp = b.lives.CompareTo(a.lives);
                return cmp != 0 ? cmp : a.slot.CompareTo(b.slot);
            });
            for (int i = 0; i < stillAlive.Count; i++)
                hints.Add(stillAlive[i].slot);

            for (int i = _eliminationOrder.Count - 1; i >= 0; i--)
                hints.Add(_eliminationOrder[i]);

            return engine.ResolveRoundOrder(winnerSlot, hints);
        }

        private void SuppressLegacyWinnerUI()
        {
            if (_hudCanvasObj != null)
                _hudCanvasObj.SetActive(false);

            TutorialWindow tut = FindObjectOfType<TutorialWindow>(true);
            if (tut != null)
                tut.DismissNow();

            MotorBrawl.Player.RoadStartBoostFeedback[] boostFeedbacks = FindObjectsOfType<MotorBrawl.Player.RoadStartBoostFeedback>(true);
            for (int i = 0; i < boostFeedbacks.Length; i++)
            {
                if (boostFeedbacks[i] != null) boostFeedbacks[i].HideImmediate();
            }

            RoundManager rm = FindObjectOfType<RoundManager>(true);
            if (rm != null && rm.WinnerUI != null)
                rm.WinnerUI.SetActive(false);

            FinishRoundMenu frm = FindObjectOfType<FinishRoundMenu>(true);
            if (frm != null)
                frm.gameObject.SetActive(false);

            GameObject crCard = GameObject.Find("CrownRushCompetitiveRankCard");
            if (crCard != null)
                crCard.SetActive(false);
        }

        private void FreezeLiveVehicles(bool freezeTimeScale)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null && pm.players != null)
                {
                    for (int i = 0; i < pm.players.Length; i++)
                    {
                        Transform p = pm.GetPlayer(i);
                        if (p == null) continue;
                        Rigidbody rb = p.GetComponent<Rigidbody>();
                        if (rb != null && !rb.isKinematic)
                        {
                            rb.velocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                            rb.isKinematic = true;
                        }
                        PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
                        if (pv != null) pv.enabled = false;
                        RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                        if (rmg != null) rmg.enabled = false;
                    }
                }
            }

            if (freezeTimeScale)
            {
                Time.timeScale = 0f;
                _frozeTimeScale = true;
            }
        }

        public void ShowPostRoundPresentation(TournamentEngine engine, bool isOnlineClient, bool showPodium)
        {
            if (engine == null) return;
            SuppressLegacyWinnerUI();

            if (showPodium)
            {
                if (_standingsCanvasObj != null)
                {
                    Destroy(_standingsCanvasObj);
                    _standingsCanvasObj = null;
                }
                ShowFinal3DPodium(engine, isOnlineClient);
            }
            else
            {
                BuildBetweenRoundPointsModal(engine, isOnlineClient, isFinalRound: engine.IsFinished);
            }
        }

        public void OpenFinalPodium()
        {
            OpenFinalPodiumInternal(immediate: false);
        }

        public void OpenFinalPodiumImmediate()
        {
            OpenFinalPodiumInternal(immediate: true);
        }

        private void OpenFinalPodiumInternal(bool immediate)
        {
            TournamentEngine engine = TournamentSession.ActiveEngine;
            if (engine == null || _podiumFadeCoroutine != null) return;

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");

            var onlineNet = OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsHost)
            {
                onlineNet.HostBroadcastTournamentState(engine.BuildNetworkPacket());
            }

            if (immediate)
            {
                ShowPostRoundPresentation(engine, isOnlineClient: _isOnlineClientModal, showPodium: true);
                return;
            }

            _podiumFadeCoroutine = StartCoroutine(SmoothTransitionToPodiumCoroutine(engine, _isOnlineClientModal));
        }

        private System.Collections.IEnumerator SmoothTransitionToPodiumCoroutine(TournamentEngine engine, bool isOnlineClient)
        {
            // F-176: Smooth 0.42s fade-to-black curtain from Final Standings into the 3D Cup Podium (zero abrupt cut!)
            _podiumTransitionCanvas = new GameObject("TournamentTransitionFadeCanvas");
            Canvas c = _podiumTransitionCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 160;

            GameObject curtain = new GameObject("FadeCurtain", typeof(RectTransform));
            curtain.transform.SetParent(_podiumTransitionCanvas.transform, false);
            RectTransform rt = curtain.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = curtain.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);

            const float fadeOutDur = 0.42f;
            float elapsed = 0f;
            AudioManager audioMgr = AudioManager.Instance;
            float startOstVol = (audioMgr != null && audioMgr.OST_AudioSource != null) ? audioMgr.OST_AudioSource.volume : 0.19f;
            while (elapsed < fadeOutDur)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float u = Mathf.Clamp01(elapsed / fadeOutDur);
                img.color = new Color(0f, 0f, 0f, u * u);
                if (audioMgr != null && audioMgr.OST_AudioSource != null)
                    audioMgr.OST_AudioSource.volume = Mathf.Lerp(startOstVol, 0f, u);
                yield return null;
            }
            img.color = Color.black;
            if (audioMgr != null)
                audioMgr.Stop_OST();

            ShowPostRoundPresentation(engine, isOnlineClient: isOnlineClient, showPodium: true);
            yield return null;

            // Podium has its own matching fade-in curtain starting at alpha=1, so destroy the transition cover cleanly!
            if (_podiumTransitionCanvas != null)
            {
                Destroy(_podiumTransitionCanvas);
                _podiumTransitionCanvas = null;
            }
            _podiumFadeCoroutine = null;
        }

        public void SkipStandingsAnimation()
        {
            if (!IsShowingStandingsModal) return;
            _standingsAnimTime = Stage4ReorderEnd + 0.05f;
            EvaluateStandingsAnimation(_standingsAnimTime, playAudio: false);
        }

        public RectTransform GetStandingsRowRect(int slotIndex)
        {
            for (int i = 0; i < _animatedRows.Count; i++)
            {
                if (_animatedRows[i].Entry.SlotIndex == slotIndex)
                    return _animatedRows[i].RowRt;
            }
            return null;
        }

        private static float GetRowYForRankIndex(int zeroBasedRankIndex)
        {
            return RowStartY - zeroBasedRankIndex * (RowHeight + RowGap);
        }

        private void BuildBetweenRoundPointsModal(TournamentEngine engine, bool isOnlineClient, bool isFinalRound)
        {
            if (_standingsCanvasObj != null)
                Destroy(_standingsCanvasObj);

            _animatedRows.Clear();
            _modalButtons.Clear();
            _modalButtonBgs.Clear();
            _modalBaseColors.Clear();
            _selectedModalBtnIdx = 0;
            _standingsAnimTime = 0f;
            _isFinalRoundStandings = isFinalRound;
            _isOnlineClientModal = isOnlineClient;
            _lastStageAnnounced = -1;
            _playedSwapCompleteSfx = false;
            _lastTickSfxTime = -10f;
            _modalInputUnlockTime = Time.unscaledTime + 0.45f;

            _standingsCanvasObj = new GameObject("TournamentStandingsCanvas");
            Canvas canvas = _standingsCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;

            CanvasScaler scaler = _standingsCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _standingsCanvasObj.AddComponent<GraphicRaycaster>();

            _standingsCg = _standingsCanvasObj.AddComponent<CanvasGroup>();
            _standingsCg.alpha = 0f;

            GameObject backdrop = new GameObject("Backdrop", typeof(RectTransform));
            backdrop.transform.SetParent(_standingsCanvasObj.transform, false);
            RectTransform bdRt = backdrop.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            Image bdImg = backdrop.AddComponent<Image>();
            bdImg.color = new Color(0.04f, 0.03f, 0.12f, 0.86f);

            GameObject card = new GameObject("TournamentPointsCard", typeof(RectTransform));
            card.transform.SetParent(_standingsCanvasObj.transform, false);
            _standingsCardRt = card.GetComponent<RectTransform>();
            _standingsCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _standingsCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _standingsCardRt.pivot = new Vector2(0.5f, 0.5f);
            _standingsCardRt.sizeDelta = new Vector2(1140f, 768f);
            Image cardBg = card.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cardBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Top Golden Header Ribbon
            GameObject ribbon = new GameObject("HeaderRibbon", typeof(RectTransform));
            ribbon.transform.SetParent(card.transform, false);
            RectTransform ribRt = ribbon.GetComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 4f);
            ribRt.sizeDelta = new Vector2(720f, 64f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            string tourneyWord = isFinalRound
                ? LocalizationManager.TranslateText("FINAL STANDINGS")
                : LocalizationManager.TranslateText("TOURNAMENT");
            string roundWord = LocalizationManager.TranslateText("ROUND");
            int completed = Mathf.Clamp(engine.CompletedRounds, 1, engine.TotalRounds);
            TextMeshProUGUI hdrTxt = CartoonUITheme.CreateComicText(
                "HeaderTitle", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f),
                $"{tourneyWord}  -  {roundWord} {completed} / {engine.TotalRounds}",
                31f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
            hdrTxt.enableWordWrapping = false;
            hdrTxt.enableAutoSizing = true;
            hdrTxt.fontSizeMin = 20f;
            hdrTxt.fontSizeMax = 31f;

            // Dynamic Phase / Round Winner Callout Banner (updates across Stages 1 -> 2 -> 3 -> 4!)
            int winSlot = Mathf.Clamp(engine.LastRoundWinnerSlot, 0, TournamentEngine.MaxPlayers - 1);
            string winName = engine.GetSlotName(winSlot);
            int winPts = TournamentEngine.GetPointsForPlacement(1);
            string ptsWord = LocalizationManager.TranslateText("PTS");
            string roundWinPrefix = LocalizationManager.TranslateText("ROUND WINNER");

            _previousStandingsString = LocalizationManager.TranslateText("PREVIOUS STANDINGS");
            _updatingStandingsString = LocalizationManager.TranslateText("UPDATING STANDINGS...");
            _winnerBannerString = $"{roundWinPrefix}:  {winName}   (+{winPts} {ptsWord}!)";
            _winnerBannerColor = OnlineCarColorUtility.GetSwatchColor(engine.GetSlotColorIndex(winSlot));

            GameObject winStrip = new GameObject("RoundWinnerBanner", typeof(RectTransform));
            winStrip.transform.SetParent(card.transform, false);
            _stageBannerRt = winStrip.GetComponent<RectTransform>();
            _stageBannerRt.anchorMin = new Vector2(0.5f, 1f);
            _stageBannerRt.anchorMax = new Vector2(0.5f, 1f);
            _stageBannerRt.pivot = new Vector2(0.5f, 0.5f);
            _stageBannerRt.anchoredPosition = new Vector2(0f, -76f);
            _stageBannerRt.sizeDelta = new Vector2(1000f, 54f);
            Image wsBg = winStrip.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(wsBg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SoftSlate);
            Transform wsBorderT = winStrip.transform.Find("MB_ComicBorder");
            if (wsBorderT != null) _stageBannerBorder = wsBorderT.GetComponent<Image>();

            _stageBannerText = CartoonUITheme.CreateComicText(
                "RoundWinnerText", winStrip.transform,
                Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f),
                _previousStandingsString,
                25f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: true);
            _stageBannerText.enableWordWrapping = false;
            _stageBannerText.enableAutoSizing = true;
            _stageBannerText.fontSizeMin = 17f;
            _stageBannerText.fontSizeMax = 25f;

            // Column headers
            GameObject colHdr = new GameObject("TableHeader", typeof(RectTransform));
            colHdr.transform.SetParent(card.transform, false);
            RectTransform chRt = colHdr.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 1f);
            chRt.anchorMax = new Vector2(0.5f, 1f);
            chRt.pivot = new Vector2(0.5f, 1f);
            chRt.anchoredPosition = new Vector2(0f, -120f);
            chRt.sizeDelta = new Vector2(1000f, 34f);

            CartoonUITheme.CreateComicText("ColPos", colHdr.transform,
                new Vector2(0f, 0f), new Vector2(0.14f, 1f), Vector2.zero, Vector2.zero,
                LocalizationManager.TranslateText("POS"), 17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            CartoonUITheme.CreateComicText("ColPlayer", colHdr.transform,
                new Vector2(0.15f, 0f), new Vector2(0.54f, 1f), new Vector2(10f, 0f), Vector2.zero,
                LocalizationManager.TranslateText("word.player"), 17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.MidlineLeft, true, false);
            CartoonUITheme.CreateComicText("ColRoundPts", colHdr.transform,
                new Vector2(0.55f, 0f), new Vector2(0.75f, 1f), Vector2.zero, Vector2.zero,
                LocalizationManager.TranslateText("ROUND PTS"), 17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            CartoonUITheme.CreateComicText("ColTotalPts", colHdr.transform,
                new Vector2(0.76f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                LocalizationManager.TranslateText("TOTAL PTS"), 17f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);

            // Container for moving Mario Kart rows so SetAsLastSibling() keeps climbing rows cleanly above droppers!
            GameObject rowsContainer = new GameObject("StandingsRowsContainer", typeof(RectTransform));
            rowsContainer.transform.SetParent(card.transform, false);
            RectTransform rcRt = rowsContainer.GetComponent<RectTransform>();
            rcRt.anchorMin = Vector2.zero;
            rcRt.anchorMax = Vector2.one;
            rcRt.offsetMin = Vector2.zero;
            rcRt.offsetMax = Vector2.zero;

            TournamentStandingEntry[] standings = engine.GetRankedStandings();
            int maxPoints = 10;
            for (int i = 0; i < standings.Length; i++)
                if (standings[i].Points > maxPoints) maxPoints = standings[i].Points;

            Color[] medalCols =
            {
                CartoonUITheme.SunGold,
                new Color(0.84f, 0.89f, 0.96f, 1f),
                new Color(0.92f, 0.58f, 0.28f, 1f),
                CartoonUITheme.SoftSlate
            };
            string[] ordKeys = { "word.ord_1", "word.ord_2", "word.ord_3", "word.ord_4" };
            string[] ordFallbacks = { "1ST", "2ND", "3RD", "4TH" };

            for (int i = 0; i < standings.Length; i++)
            {
                TournamentStandingEntry e = standings[i];
                int oldRankIdx = Mathf.Clamp((e.PreviousRank > 0 ? e.PreviousRank : e.Rank) - 1, 0, 3);
                int newRankIdx = Mathf.Clamp(e.Rank - 1, 0, 3);
                float startY = GetRowYForRankIndex(oldRankIdx);
                float targetY = GetRowYForRankIndex(newRankIdx);
                Color carCol = OnlineCarColorUtility.GetSwatchColor(e.ColorIndex);

                GameObject row = new GameObject($"StandingsRow_Slot{e.SlotIndex}", typeof(RectTransform));
                row.transform.SetParent(rowsContainer.transform, false);
                RectTransform rRt = row.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(0.5f, 1f);
                rRt.anchorMax = new Vector2(0.5f, 1f);
                rRt.pivot = new Vector2(0.5f, 1f);
                rRt.anchoredPosition = new Vector2(0f, startY);
                rRt.sizeDelta = new Vector2(1000f, RowHeight);

                Image rBg = row.AddComponent<Image>();
                Color initRowCol = oldRankIdx == 0
                    ? new Color(0.24f, 0.14f, 0.44f, 0.98f)
                    : CartoonUITheme.NavyPanelMid;
                CartoonUITheme.StyleComicBox(rBg, initRowCol, pill: false, shadowOffsetY: -4f, addInkBorder: true,
                    borderColor: oldRankIdx == 0 ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);
                Transform rbT = row.transform.Find("MB_ComicBorder");
                Image rowBorder = rbT != null ? rbT.GetComponent<Image>() : null;

                // Animated horizontal score bar tucked along bottom edge of each row!
                GameObject barTrack = new GameObject("ScoreBarTrack", typeof(RectTransform));
                barTrack.transform.SetParent(row.transform, false);
                RectTransform btRt = barTrack.GetComponent<RectTransform>();
                btRt.anchorMin = new Vector2(0f, 0f);
                btRt.anchorMax = new Vector2(1f, 0f);
                btRt.pivot = new Vector2(0.5f, 0f);
                btRt.anchoredPosition = new Vector2(0f, 5f);
                btRt.sizeDelta = new Vector2(-24f, 7f);
                Image btImg = barTrack.AddComponent<Image>();
                btImg.color = new Color(0.05f, 0.02f, 0.12f, 0.72f);
                btImg.raycastTarget = false;

                GameObject barFill = new GameObject("ScoreBarFill", typeof(RectTransform));
                barFill.transform.SetParent(barTrack.transform, false);
                RectTransform bfRt = barFill.GetComponent<RectTransform>();
                bfRt.anchorMin = Vector2.zero;
                float startFill = Mathf.Clamp01(e.PreviousPoints / (float)maxPoints);
                float targetFill = Mathf.Clamp01(e.Points / (float)maxPoints);
                bfRt.anchorMax = new Vector2(Mathf.Max(0.02f, startFill), 1f);
                bfRt.offsetMin = Vector2.zero;
                bfRt.offsetMax = Vector2.zero;
                Image bfImg = barFill.AddComponent<Image>();
                bfImg.color = Color.Lerp(carCol, CartoonUITheme.SunGold, 0.22f);
                bfImg.raycastTarget = false;

                // Rank Medal (starts at PreviousRank, coin-flips mid-glide into NewRank!)
                GameObject posPill = new GameObject("PosPill", typeof(RectTransform));
                posPill.transform.SetParent(row.transform, false);
                RectTransform ppRt = posPill.GetComponent<RectTransform>();
                ppRt.anchorMin = new Vector2(0f, 0.5f);
                ppRt.anchorMax = new Vector2(0f, 0.5f);
                ppRt.pivot = new Vector2(0.5f, 0.5f);
                ppRt.anchoredPosition = new Vector2(62f, 3f);
                ppRt.sizeDelta = new Vector2(88f, 52f);
                Image ppBg = posPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(ppBg, medalCols[oldRankIdx], pill: true, shadowOffsetY: -3f, addInkBorder: true);
                string oldOrd = LocalizationManager.Get(ordKeys[oldRankIdx], ordFallbacks[oldRankIdx]);
                string newOrd = LocalizationManager.Get(ordKeys[newRankIdx], ordFallbacks[newRankIdx]);
                TextMeshProUGUI ordTxt = CartoonUITheme.CreateComicText("OrdTxt", posPill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    oldOrd, 25f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

                // Car Color Swatch
                GameObject sw = new GameObject("CarSwatch", typeof(RectTransform));
                sw.transform.SetParent(row.transform, false);
                RectTransform swRt = sw.GetComponent<RectTransform>();
                swRt.anchorMin = new Vector2(0f, 0.5f);
                swRt.anchorMax = new Vector2(0f, 0.5f);
                swRt.pivot = new Vector2(0f, 0.5f);
                swRt.anchoredPosition = new Vector2(124f, 3f);
                swRt.sizeDelta = new Vector2(22f, 48f);
                Image swImg = sw.AddComponent<Image>();
                swImg.color = carCol;
                swImg.raycastTarget = false;

                // Player Name + round finish tag
                string finishOrd = e.LastRoundPlacement >= 1 && e.LastRoundPlacement <= 4
                    ? LocalizationManager.Get(ordKeys[e.LastRoundPlacement - 1], ordFallbacks[e.LastRoundPlacement - 1])
                    : "";
                string nameDisplay = string.IsNullOrEmpty(finishOrd)
                    ? e.DisplayName
                    : $"{e.DisplayName}   <size=66%><color=#D8C8FF>({roundWord} {completed}: {finishOrd})</color></size>";
                TextMeshProUGUI nmTxt = CartoonUITheme.CreateComicText(
                    "PlayerName", row.transform,
                    new Vector2(0f, 0f), new Vector2(0.55f, 1f),
                    new Vector2(160f, 6f), new Vector2(-8f, 0f),
                    nameDisplay, 26f, Color.white, TextAlignmentOptions.MidlineLeft, true, true);
                nmTxt.enableWordWrapping = false;
                nmTxt.enableAutoSizing = true;
                nmTxt.fontSizeMin = 16f;
                nmTxt.fontSizeMax = 26f;

                // Rank Change Indicator Pill ("^ +2" / "v -1" — pops in Stage 4 during position swaps!)
                GameObject rankDeltaPill = new GameObject("RankChangePill", typeof(RectTransform));
                rankDeltaPill.transform.SetParent(row.transform, false);
                RectTransform rdRt = rankDeltaPill.GetComponent<RectTransform>();
                rdRt.anchorMin = new Vector2(0.55f, 0.5f);
                rdRt.anchorMax = new Vector2(0.55f, 0.5f);
                rdRt.pivot = new Vector2(0.5f, 0.5f);
                rdRt.anchoredPosition = new Vector2(0f, 3f);
                rdRt.sizeDelta = new Vector2(76f, 38f);
                rdRt.localScale = Vector3.zero;
                Image rdBg = rankDeltaPill.AddComponent<Image>();
                Color rdCol = e.RankChange > 0
                    ? CartoonUITheme.Emerald
                    : (e.RankChange < 0 ? CartoonUITheme.CoralRed : CartoonUITheme.NavyDeep);
                CartoonUITheme.StyleComicBox(rdBg, rdCol, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                string rdLabel = e.RankChange > 0
                    ? $"+{e.RankChange} ▲"
                    : (e.RankChange < 0 ? $"{e.RankChange} ▼" : "-");
                TextMeshProUGUI rdTxt = CartoonUITheme.CreateComicText("RankChangeTxt", rankDeltaPill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    rdLabel, 18f, e.RankChange > 0 ? CartoonUITheme.InkNavy : Color.white, TextAlignmentOptions.Center, true, false);

                // Round Points Delta Badge ("+10", "+6", "+3", "+1" — starts hidden at scale 0 until Stage 2!)
                GameObject deltaPill = new GameObject("RoundDeltaPill", typeof(RectTransform));
                deltaPill.transform.SetParent(row.transform, false);
                RectTransform dpRt = deltaPill.GetComponent<RectTransform>();
                dpRt.anchorMin = new Vector2(0.68f, 0.5f);
                dpRt.anchorMax = new Vector2(0.68f, 0.5f);
                dpRt.pivot = new Vector2(0.5f, 0.5f);
                dpRt.anchoredPosition = new Vector2(0f, 3f);
                dpRt.sizeDelta = new Vector2(118f, 46f);
                dpRt.localScale = Vector3.zero;
                Image dpBg = deltaPill.AddComponent<Image>();
                Color deltaCol = e.LastRoundPlacement == 1
                    ? CartoonUITheme.Emerald
                    : (e.LastRoundPlacement == 2 ? CartoonUITheme.ArcadeBlue : (e.LastRoundPlacement == 3 ? CartoonUITheme.HotOrange : CartoonUITheme.NavyDeep));
                CartoonUITheme.StyleComicBox(dpBg, deltaCol, pill: true, shadowOffsetY: -3f, addInkBorder: true);
                Color deltaTextCol = e.LastRoundPlacement <= 2 ? CartoonUITheme.InkNavy : Color.white;
                TextMeshProUGUI deltaTxt = CartoonUITheme.CreateComicText("DeltaTxt", deltaPill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    $"+{e.LastRoundDelta}", 26f, deltaTextCol, TextAlignmentOptions.Center, true, false);

                // Total Cup Points (starts at PreviousPoints, ticks up integer-by-integer in Stage 3!)
                TextMeshProUGUI totTxt = CartoonUITheme.CreateComicText(
                    "TotalPtsText", row.transform,
                    new Vector2(0.78f, 0f), new Vector2(1f, 1f),
                    new Vector2(6f, 6f), new Vector2(-18f, 0f),
                    $"{e.PreviousPoints} {ptsWord}", 30f, oldRankIdx == 0 ? CartoonUITheme.SunGold : Color.white,
                    TextAlignmentOptions.Center, true, true);

                // Stagger bonus reveal: 4th -> 3rd -> 2nd -> 1st (+10 winner pops LAST for maximum drama!)
                int revealOrder = 4 - Mathf.Clamp(e.LastRoundPlacement > 0 ? e.LastRoundPlacement : 4, 1, 4);
                float bonusDelay = Stage1BeforeEnd + revealOrder * 0.16f;

                _animatedRows.Add(new AnimatedStandingsRow
                {
                    Entry = e,
                    RowRt = rRt,
                    RowBg = rBg,
                    RowBorder = rowBorder,
                    MedalRt = ppRt,
                    MedalBg = ppBg,
                    MedalText = ordTxt,
                    DeltaBadgeRt = dpRt,
                    DeltaText = deltaTxt,
                    TotalText = totTxt,
                    TotalTextRt = totTxt.rectTransform,
                    ProgressFillRt = bfRt,
                    RankChangePillRt = rdRt,
                    RankChangePillBg = rdBg,
                    RankChangeText = rdTxt,
                    StartY = startY,
                    TargetY = targetY,
                    StartFill01 = startFill,
                    TargetFill01 = targetFill,
                    DisplayedPoints = e.PreviousPoints,
                    PtsSuffix = ptsWord,
                    OldMedalColor = medalCols[oldRankIdx],
                    NewMedalColor = medalCols[newRankIdx],
                    OldOrdLabel = oldOrd,
                    NewOrdLabel = newOrd,
                    CarColor = carCol,
                    BonusAppearDelay = bonusDelay
                });
            }

            // Next Round / Final Podium Preview Strip
            GameObject nextStrip = new GameObject("NextRoundPreview", typeof(RectTransform));
            nextStrip.transform.SetParent(card.transform, false);
            _nextPreviewRt = nextStrip.GetComponent<RectTransform>();
            _nextPreviewRt.anchorMin = new Vector2(0.5f, 0f);
            _nextPreviewRt.anchorMax = new Vector2(0.5f, 0f);
            _nextPreviewRt.pivot = new Vector2(0.5f, 0f);
            _nextPreviewRt.anchoredPosition = new Vector2(0f, 108f);
            _nextPreviewRt.sizeDelta = new Vector2(1000f, 54f);
            _nextPreviewCg = nextStrip.AddComponent<CanvasGroup>();
            _nextPreviewCg.alpha = 0f;
            Image nsBg = nextStrip.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(nsBg, isFinalRound ? CartoonUITheme.SunGold : CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -4f, addInkBorder: true);

            string previewText;
            if (isFinalRound)
            {
                previewText = LocalizationManager.TranslateText("READY FOR THE 3D GOLDEN CUP PODIUM!");
            }
            else
            {
                TournamentRoundSpec nextSpec = engine.NextRoundSpec;
                string nextUpWord = LocalizationManager.TranslateText("NEXT UP");
                string nextModeTxt = LocalizationManager.TranslateText(nextSpec.GetModeDisplayKey());
                string nextMapTxt = LocalizationManager.TranslateText(nextSpec.GetMapDisplayKey());
                previewText = $"{nextUpWord}  ({roundWord} {nextSpec.RoundNumber}/{engine.TotalRounds}):   {nextModeTxt}  -  {nextMapTxt}";
            }

            TextMeshProUGUI nextTxt = CartoonUITheme.CreateComicText(
                "NextRoundText", nextStrip.transform,
                Vector2.zero, Vector2.one, new Vector2(22f, 0f), new Vector2(-22f, 0f),
                previewText, 22f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            nextTxt.enableWordWrapping = false;
            nextTxt.enableAutoSizing = true;
            nextTxt.fontSizeMin = 15f;
            nextTxt.fontSizeMax = 22f;

            // Bottom Action Buttons
            if (isOnlineClient && !isFinalRound)
            {
                GameObject waitBox = new GameObject("WaitHostPill", typeof(RectTransform));
                waitBox.transform.SetParent(card.transform, false);
                RectTransform wbRt = waitBox.GetComponent<RectTransform>();
                wbRt.anchorMin = new Vector2(0.5f, 0f);
                wbRt.anchorMax = new Vector2(0.5f, 0f);
                wbRt.pivot = new Vector2(0.5f, 0f);
                wbRt.anchoredPosition = new Vector2(-150f, 26f);
                wbRt.sizeDelta = new Vector2(420f, 58f);
                Image wbBg = waitBox.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(wbBg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                CartoonUITheme.CreateComicText("WaitHostTxt", waitBox.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    LocalizationManager.TranslateText("WAITING FOR HOST..."), 21f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);

                AddStandingsButton(
                    card.transform, "ExitTournamentBtn", new Vector2(230f, 26f), new Vector2(280f, 58f),
                    CartoonUITheme.CoralRed, LocalizationManager.TranslateText("EXIT TOURNAMENT"), Color.white,
                    ExitTournamentToMenu);
            }
            else if (isFinalRound)
            {
                AddStandingsButton(
                    card.transform, "OpenFinalPodiumBtn", new Vector2(-170f, 26f), new Vector2(380f, 60f),
                    CartoonUITheme.SunGold, LocalizationManager.TranslateText("3D CUP PODIUM  >"), CartoonUITheme.InkNavy,
                    OpenFinalPodium);

                AddStandingsButton(
                    card.transform, "ExitTournamentBtn", new Vector2(220f, 26f), new Vector2(300f, 60f),
                    CartoonUITheme.CoralRed, LocalizationManager.TranslateText("EXIT TOURNAMENT"), Color.white,
                    ExitTournamentToMenu);
            }
            else
            {
                AddStandingsButton(
                    card.transform, "NextTournamentRoundBtn", new Vector2(-170f, 26f), new Vector2(360f, 60f),
                    CartoonUITheme.Emerald, LocalizationManager.TranslateText("NEXT ROUND  >"), CartoonUITheme.InkNavy,
                    StartNextRound);

                AddStandingsButton(
                    card.transform, "ExitTournamentBtn", new Vector2(215f, 26f), new Vector2(300f, 60f),
                    CartoonUITheme.CoralRed, LocalizationManager.TranslateText("EXIT TOURNAMENT"), Color.white,
                    ExitTournamentToMenu);
            }

            Transform cardBorder = card.transform.Find("MB_ComicBorder");
            if (cardBorder != null) cardBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();

            RefreshModalButtonVisuals();
            EvaluateStandingsAnimation(0f, playAudio: false);
        }

        private void AddStandingsButton(
            Transform parent, string name, Vector2 pos, Vector2 size, Color bgCol,
            string label, Color textCol, Action onClick)
        {
            Button btn = CartoonUITheme.CreateComicButton(
                name, parent,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                pos, size, bgCol, label, 23f, textCol,
                () => onClick?.Invoke(),
                out Image bg, out TextMeshProUGUI txt, pill: true, shadowY: -5f);
            if (txt != null)
            {
                txt.enableWordWrapping = false;
                txt.enableAutoSizing = true;
                txt.fontSizeMin = 15f;
                txt.fontSizeMax = 23f;
            }
            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            _modalButtons.Add(btn);
            _modalButtonBgs.Add(bg);
            _modalBaseColors.Add(bgCol);
        }

        private void RefreshModalButtonVisuals()
        {
            for (int i = 0; i < _modalButtons.Count; i++)
            {
                bool sel = i == _selectedModalBtnIdx;
                if (_modalButtonBgs[i] != null)
                {
                    _modalButtonBgs[i].color = sel
                        ? Color.Lerp(_modalBaseColors[i], Color.white, 0.16f)
                        : _modalBaseColors[i];
                    Transform b = _modalButtonBgs[i].transform.Find("MB_ComicBorder");
                    if (b != null)
                    {
                        Image bImg = b.GetComponent<Image>();
                        if (bImg != null)
                            bImg.color = sel ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                    _modalButtonBgs[i].transform.localScale = Vector3.one * (sel ? 1.05f : 1.0f);
                }
            }
        }

        private void ShowFinal3DPodium(TournamentEngine engine, bool isOnlineClient)
        {
            if (_podiumCeremony != null)
            {
                _podiumCeremony.SuppressRestoreOnDestroy();
                Destroy(_podiumCeremony.gameObject);
                _podiumCeremony = null;
            }

            GameObject podObj = new GameObject("TournamentPodiumCeremony");
            _podiumCeremony = podObj.AddComponent<TournamentPodiumCeremony>();
            _podiumCeremony.Show(
                engine.GetRankedStandings(),
                isOnlineClient,
                onNewTournament: RestartNewTournament,
                onBackToLobby: ReturnToLobby,
                onMainMenu: ExitTournamentToMenu);
        }

        public void StartNextRound()
        {
            if (_transitioning) return;
            TournamentEngine engine = TournamentSession.ActiveEngine;
            if (engine == null || engine.IsFinished) return;

            _transitioning = true;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");

            Time.timeScale = 1f;
            _frozeTimeScale = false;

            var onlineNet = OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsHost)
            {
                onlineNet.HostStartNextTournamentRound();
                return;
            }

            engine.AdvanceToNextRound(out _);
            TournamentSession.ApplyCurrentRoundToGameModeConfig();
            LoadSceneSafe("ProceduralMapSceneTest");
        }

        public void RestartNewTournament()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            _frozeTimeScale = false;

            var onlineNet = OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsHost)
            {
                onlineNet.HostRestartTournament();
                return;
            }

            TournamentSession.RestartSameRoster();
            LoadSceneSafe("ProceduralMapSceneTest");
        }

        public void ReturnToLobby()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            _frozeTimeScale = false;
            TournamentSession.EndTournament();

            var onlineNet = OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsHost)
            {
                onlineNet.HostReturnToLobby();
                return;
            }

            DestroyStalePlayersManagers();
            LoadSceneSafe("Current Building Scene");
        }

        public void ExitTournamentToMenu()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            _frozeTimeScale = false;
            TournamentSession.EndTournament();

            var onlineNet = OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive)
                onlineNet.Disconnect();

            DestroyStalePlayersManagers();
            LoadSceneSafe("Menu");
        }

        private static void DestroyStalePlayersManagers()
        {
            foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
            {
                if (oldPm != null)
                {
                    oldPm.tag = "Untagged";
                    oldPm.SetActive(false);
                    Destroy(oldPm);
                }
            }
        }

        private static void LoadSceneSafe(string sceneName)
        {
            GameObject smObj = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = smObj != null ? smObj.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene(sceneName);
            else SceneManager.LoadScene(sceneName);
        }

        private void Update()
        {
            if (!IsShowingStandingsModal) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _standingsAnimTime += dt;

            EvaluateStandingsAnimation(_standingsAnimTime, playAudio: true);
            HandleStandingsModalInput();
        }

        private void EvaluateStandingsAnimation(float t, bool playAudio)
        {
            // Modal entrance spring (0.00 -> 0.24s)
            float openU = Mathf.Clamp01(t / 0.24f);
            float openEase = 1f - Mathf.Pow(1f - openU, 3f);
            float openBounce = 1f + Mathf.Sin(openU * Mathf.PI) * 0.03f * (1f - openU * 0.5f);
            if (_standingsCg != null) _standingsCg.alpha = openEase;
            if (_standingsCardRt != null)
                _standingsCardRt.localScale = Vector3.one * (Mathf.Lerp(0.88f, 1.0f, openEase) * openBounce);

            // Dynamic top banner updates cleanly across the 4 stages!
            int stage = t < Stage1BeforeEnd ? 1 : (t < Stage2BonusEnd ? 2 : (t < Stage3CountUpEnd ? 3 : 4));
            if (stage != _lastStageAnnounced)
            {
                _lastStageAnnounced = stage;
                if (_stageBannerText != null)
                {
                    if (stage == 1)
                    {
                        _stageBannerText.text = _previousStandingsString;
                        if (_stageBannerBorder != null) _stageBannerBorder.color = CartoonUITheme.SoftSlate;
                    }
                    else if (stage == 2 || stage == 3)
                    {
                        _stageBannerText.text = _winnerBannerString;
                        if (_stageBannerBorder != null) _stageBannerBorder.color = _winnerBannerColor;
                    }
                    else
                    {
                        _stageBannerText.text = t < Stage4ReorderEnd ? _updatingStandingsString : _winnerBannerString;
                        if (_stageBannerBorder != null) _stageBannerBorder.color = CartoonUITheme.SunGold;
                    }
                }
            }

            if (stage == 4 && t >= Stage4ReorderEnd && _stageBannerText != null && _stageBannerText.text != _winnerBannerString)
            {
                _stageBannerText.text = _winnerBannerString;
                if (_stageBannerBorder != null) _stageBannerBorder.color = _winnerBannerColor;
            }

            if (_stageBannerRt != null)
            {
                float stageStart = stage == 1 ? 0f : (stage == 2 ? Stage1BeforeEnd : (stage == 3 ? Stage2BonusEnd : Stage3CountUpEnd));
                float pulseU = Mathf.Clamp01((t - stageStart) / 0.22f);
                float pulse = 1f + Mathf.Sin(pulseU * Mathf.PI) * 0.055f;
                _stageBannerRt.localScale = Vector3.one * pulse;
            }

            // Stage 3 count-up progress (0..1) and Stage 4 vertical reorder progress (0..1)
            float countU = Mathf.Clamp01((t - Stage2BonusEnd) / Mathf.Max(0.01f, Stage3CountUpEnd - Stage2BonusEnd));
            float reorderU = Mathf.Clamp01((t - Stage3CountUpEnd) / Mathf.Max(0.01f, Stage4ReorderEnd - Stage3CountUpEnd));
            float reorderEase = reorderU * reorderU * (3f - 2f * reorderU);

            bool anyTickIncremented = false;

            for (int i = 0; i < _animatedRows.Count; i++)
            {
                var row = _animatedRows[i];
                if (row.RowRt == null) continue;

                // STAGE 1: Staggered slide-in from left in PREVIOUS standings order
                float slideU = Mathf.Clamp01((t - i * 0.06f) / 0.28f);
                float slideEase = 1f - Mathf.Pow(1f - slideU, 3f);
                float introOffsetX = Mathf.Lerp(-80f, 0f, slideEase);

                // STAGE 2: Staggered +10/+6/+3/+1 bonus pill fly-in + elastic bounce + rising chime!
                float bonusU = Mathf.Clamp01((t - row.BonusAppearDelay) / 0.30f);
                if (row.DeltaBadgeRt != null)
                {
                    if (bonusU <= 0f)
                    {
                        row.DeltaBadgeRt.localScale = Vector3.zero;
                    }
                    else
                    {
                        if (playAudio && !row.PlayedBonusPopSfx)
                        {
                            row.PlayedBonusPopSfx = true;
                            float pitch = 0.84f + (4 - Mathf.Clamp(row.Entry.LastRoundPlacement, 1, 4)) * 0.14f;
                            PlayUiClip(CampaignResultAssets.StarPopClip, 0.58f, pitch);
                        }
                        float popScale = bonusU < 0.55f
                            ? Mathf.Lerp(0.15f, 1.36f, bonusU / 0.55f)
                            : Mathf.Lerp(1.36f, 1.0f, (bonusU - 0.55f) / 0.45f);
                        // Gentle pulse while points flow into Total during Stage 3!
                        float flowPulse = (countU > 0f && countU < 1f) ? (1f + Mathf.Sin(t * 22f + i) * 0.08f) : 1f;
                        row.DeltaBadgeRt.localScale = Vector3.one * (popScale * flowPulse);
                        float flyX = Mathf.Lerp(85f, 0f, 1f - Mathf.Pow(1f - bonusU, 3f));
                        row.DeltaBadgeRt.anchoredPosition = new Vector2(flyX, 3f);
                    }
                }

                // STAGE 3: Mario Kart integer-by-integer ticking count-up + animated car-colored progress bar!
                float countEase = 1f - Mathf.Pow(1f - countU, 2.2f);
                int targetDisp = Mathf.RoundToInt(Mathf.Lerp(row.Entry.PreviousPoints, row.Entry.Points, countEase));
                if (targetDisp != row.DisplayedPoints)
                {
                    if (targetDisp > row.DisplayedPoints) anyTickIncremented = true;
                    row.DisplayedPoints = targetDisp;
                }
                if (row.TotalText != null)
                {
                    row.TotalText.text = $"{row.DisplayedPoints} {row.PtsSuffix}";
                }
                if (row.TotalTextRt != null)
                {
                    if (countU >= 1f && !row.PunchedTotal)
                    {
                        row.PunchedTotal = true;
                    }
                    float endPunchU = Mathf.Clamp01((t - Stage3CountUpEnd) / 0.22f);
                    float totScale = (countU > 0f && countU < 1f)
                        ? 1f + Mathf.Sin(countU * Mathf.PI * Mathf.Max(2f, row.Entry.LastRoundDelta)) * 0.07f
                        : (countU >= 1f ? 1f + Mathf.Sin(endPunchU * Mathf.PI) * 0.24f : 1f);
                    row.TotalTextRt.localScale = Vector3.one * Mathf.Max(0.95f, totScale);
                }
                if (row.ProgressFillRt != null)
                {
                    float fill = Mathf.Lerp(row.StartFill01, row.TargetFill01, countEase);
                    row.ProgressFillRt.anchorMax = new Vector2(Mathf.Max(0.02f, fill), 1f);
                }

                // STAGE 4: Smooth physical vertical row swap with arc, scale-up for climbers, coin-flipping medal, & rank-change arrow!
                float curY = Mathf.Lerp(row.StartY, row.TargetY, reorderEase);
                float swapOffsetX = 0f;
                float swapScale = 1f;
                int rankDelta = row.Entry.RankChange;
                if (reorderU > 0f && reorderU < 1f && rankDelta != 0)
                {
                    float arc = Mathf.Sin(reorderU * Mathf.PI);
                    if (rankDelta > 0)
                    {
                        swapOffsetX = 32f * arc;
                        swapScale = 1f + 0.06f * arc;
                        row.RowRt.SetAsLastSibling();
                    }
                    else
                    {
                        swapOffsetX = -18f * arc;
                        swapScale = 1f - 0.035f * arc;
                    }
                }

                row.RowRt.anchoredPosition = new Vector2(introOffsetX + swapOffsetX, curY);
                row.RowRt.localScale = Vector3.one * swapScale;

                // Medal 3D coin-flip halfway through Stage 4 glide!
                if (row.MedalRt != null && row.MedalBg != null && row.MedalText != null)
                {
                    if (reorderU > 0f && reorderU < 1f && rankDelta != 0)
                    {
                        float flipX = Mathf.Abs(Mathf.Cos(reorderU * Mathf.PI));
                        row.MedalRt.localScale = new Vector3(Mathf.Max(0.08f, flipX), 1f, 1f);
                    }
                    else
                    {
                        row.MedalRt.localScale = Vector3.one;
                    }

                    bool useNew = reorderU >= 0.5f;
                    if (useNew && !row.FlippedMedal)
                    {
                        row.FlippedMedal = true;
                        row.MedalBg.color = row.NewMedalColor;
                        row.MedalText.text = row.NewOrdLabel;
                    }
                    else if (!useNew)
                    {
                        row.MedalBg.color = row.OldMedalColor;
                        row.MedalText.text = row.OldOrdLabel;
                    }
                }

                // Rank-change indicator pill ("+2 ▲" emerald / "-1 ▼" coral) pops cleanly during Stage 4!
                if (row.RankChangePillRt != null)
                {
                    if (rankDelta == 0)
                    {
                        row.RankChangePillRt.localScale = Vector3.zero;
                    }
                    else
                    {
                        float badgeU = Mathf.Clamp01((reorderU - 0.15f) / 0.45f);
                        float bPop = badgeU <= 0f
                            ? 0f
                            : (badgeU < 0.6f
                                ? Mathf.Lerp(0.1f, 1.25f, badgeU / 0.6f)
                                : Mathf.Lerp(1.25f, 1.0f, (badgeU - 0.6f) / 0.4f));
                        row.RankChangePillRt.localScale = Vector3.one * bPop;
                    }
                }

                // New Leader (#1) golden highlight & subtle live shimmer once Stage 4 crosses midpoint!
                bool isNewLeader = row.Entry.Rank == 1 && reorderU >= 0.5f;
                if (row.RowBg != null)
                {
                    if (isNewLeader)
                    {
                        float shimmer = 0.5f + 0.5f * Mathf.Sin(t * 4.5f);
                        row.RowBg.color = Color.Lerp(
                            new Color(0.24f, 0.14f, 0.44f, 0.98f),
                            new Color(0.32f, 0.20f, 0.52f, 0.98f),
                            shimmer);
                    }
                    else if (reorderU >= 0.5f)
                    {
                        row.RowBg.color = row.Entry.IsOffPodium
                            ? new Color(0.12f, 0.08f, 0.22f, 0.95f)
                            : CartoonUITheme.NavyPanelMid;
                    }
                }
                if (row.RowBorder != null)
                {
                    bool flashBonus = bonusU > 0.05f && bonusU < 0.70f;
                    if (flashBonus)
                        row.RowBorder.color = Color.Lerp(row.CarColor, CartoonUITheme.SunGold, 0.5f);
                    else if (isNewLeader)
                        row.RowBorder.color = CartoonUITheme.SunGold;
                    else if (reorderU >= 0.5f)
                        row.RowBorder.color = CartoonUITheme.InkNavy;
                }
                if (row.TotalText != null && reorderU >= 0.5f)
                {
                    row.TotalText.color = row.Entry.Rank == 1 ? CartoonUITheme.SunGold : Color.white;
                }
            }

            // Crisp rhythmic tick sound during Stage 3 integer count-up
            if (playAudio && anyTickIncremented && (t - _lastTickSfxTime) >= 0.055f)
            {
                _lastTickSfxTime = t;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX", 0.95f + countU * 0.50f);
            }

            // Celebratory sting right when Stage 4 reordering finishes!
            if (playAudio && !_playedSwapCompleteSfx && t >= Stage4ReorderEnd)
            {
                _playedSwapCompleteSfx = true;
                PlayUiClip(CampaignResultAssets.VictoryFanfareClip, 0.62f, 1.0f);
            }

            // Next Round / Final Podium preview banner slides & fades in crisply right as Stage 4 finishes
            if (_nextPreviewCg != null && _nextPreviewRt != null)
            {
                float previewU = Mathf.Clamp01((t - (Stage4ReorderEnd - 0.35f)) / 0.35f);
                float pEase = 1f - Mathf.Pow(1f - previewU, 3f);
                _nextPreviewCg.alpha = pEase;
                _nextPreviewRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(84f, 108f, pEase));
            }

            // Gentle beckoning pulse on primary button once animation completes!
            if (t >= Stage4ReorderEnd && _modalButtonBgs.Count > 0 && _selectedModalBtnIdx == 0 && _modalButtonBgs[0] != null)
            {
                float btnPulse = 1.05f + Mathf.Sin((t - Stage4ReorderEnd) * 5.0f) * 0.025f;
                _modalButtonBgs[0].transform.localScale = Vector3.one * btnPulse;
            }
        }

        private void HandleStandingsModalInput()
        {
            if (_transitioning || _modalButtons.Count == 0 || Time.unscaledTime < _modalInputUnlockTime)
                return;

            var kb = UnityEngine.InputSystem.Keyboard.current;
            var pads = UnityEngine.InputSystem.Gamepad.all;

            bool leftHeld = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)
                || (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed));
            bool rightHeld = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)
                || (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed));
            bool upHeld = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)
                || (kb != null && (kb.upArrowKey.isPressed || kb.wKey.isPressed));
            bool downHeld = Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)
                || (kb != null && (kb.downArrowKey.isPressed || kb.sKey.isPressed));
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
                if (g.dpad.up.isPressed || ls.y > 0.55f) upHeld = true;
                if (g.dpad.down.isPressed || ls.y < -0.55f) downHeld = true;
                if (g.buttonSouth.isPressed) acceptHeld = true;
                if (g.buttonEast.isPressed) declineHeld = true;
            }

            bool leftPressed = leftHeld && !_prevLeft;
            bool rightPressed = rightHeld && !_prevRight;
            bool upPressed = upHeld && !_prevUp;
            bool downPressed = downHeld && !_prevDown;
            bool acceptPressed = acceptHeld && !_prevAccept;
            bool declinePressed = declineHeld && !_prevDecline;

            _prevLeft = leftHeld;
            _prevRight = rightHeld;
            _prevUp = upHeld;
            _prevDown = downHeld;
            _prevAccept = acceptHeld;
            _prevDecline = declineHeld;

            if ((leftPressed || upPressed) && _modalButtons.Count > 1)
            {
                _selectedModalBtnIdx = (_selectedModalBtnIdx - 1 + _modalButtons.Count) % _modalButtons.Count;
                RefreshModalButtonVisuals();
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            }
            else if ((rightPressed || downPressed) && _modalButtons.Count > 1)
            {
                _selectedModalBtnIdx = (_selectedModalBtnIdx + 1) % _modalButtons.Count;
                RefreshModalButtonVisuals();
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            }
            else if (acceptPressed)
            {
                if (!IsStandingsAnimationComplete)
                {
                    SkipStandingsAnimation();
                    return;
                }
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                _modalButtons[_selectedModalBtnIdx].onClick.Invoke();
            }
            else if (declinePressed)
            {
                ExitTournamentToMenu();
            }
        }
    }
}
