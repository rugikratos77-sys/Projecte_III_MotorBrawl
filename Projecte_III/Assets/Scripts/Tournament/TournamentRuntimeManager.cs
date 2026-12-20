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
    /// F-173: In-arena orchestrator for Mario Kart-style Tournament Mode.
    /// - Shows a compact bottom-center Tournament round & leader pill during gameplay.
    /// - Tracks real 1st..4th finishing order across ALL modes (Deathmatch eliminations, Crown Rush scores, Race Mode laps).
    /// - Intercepts RoundManager.OnRoundFinished, suppresses legacy WinnerUI, awards Mario Kart placement points
    ///   (1st +10, 2nd +6, 3rd +3, 4th +1), and displays the animated Post-Round Points List or the Final 3D Cup Podium Ceremony.
    /// </summary>
    public sealed class TournamentRuntimeManager : MonoBehaviour
    {
        public static TournamentRuntimeManager Instance { get; private set; }

        private readonly List<int> _eliminationOrder = new List<int>(4);
        private bool _roundHandled;
        private bool _transitioning;
        private bool _frozeTimeScale;

        // Compact in-round HUD pill
        private GameObject _hudCanvasObj;
        private TextMeshProUGUI _hudPillText;

        // Between-round Mario Kart Points List modal
        private GameObject _standingsCanvasObj;
        private CanvasGroup _standingsCg;
        private RectTransform _standingsCardRt;
        private float _standingsAnimTime;
        private readonly List<AnimatedScoreRow> _animatedRows = new List<AnimatedScoreRow>();
        private readonly List<Button> _modalButtons = new List<Button>();
        private readonly List<Image> _modalButtonBgs = new List<Image>();
        private readonly List<Color> _modalBaseColors = new List<Color>();
        private int _selectedModalBtnIdx;
        private float _modalInputUnlockTime;
        private bool _prevLeft, _prevRight, _prevUp, _prevDown, _prevAccept, _prevDecline;

        private TournamentPodiumCeremony _podiumCeremony;

        private struct AnimatedScoreRow
        {
            public TextMeshProUGUI TotalText;
            public RectTransform DeltaBadgeRt;
            public int FromPoints;
            public int ToPoints;
            public string PtsSuffix;
            public int RowIndex;
        }

        public bool IsShowingStandingsModal => _standingsCanvasObj != null && _standingsCanvasObj.activeSelf;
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
            if (_podiumCeremony != null) Destroy(_podiumCeremony.gameObject);
        }

        private void RefreshSlotVisualsFromLiveCars()
        {
            TournamentEngine engine = TournamentSession.ActiveEngine;
            if (engine == null) return;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm == null || pm.players == null) return;

            int maxSlots = Mathf.Min(TournamentEngine.MaxPlayers, pm.players.Length);
            for (int i = 0; i < maxSlots; i++)
            {
                if (!engine.IsSlotActive(i)) continue;
                Transform p = pm.GetPlayer(i);
                if (p == null) continue;
                int colIdx = OnlineCarColorUtility.ResolveCarColorIndex(p);
                var hat = p.GetComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
                HatId hatId = hat != null ? hat.CurrentHat : engine.GetSlotHat(i);
                engine.UpdateSlotVisuals(i, colIdx, hatId);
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

            GameObject pill = new GameObject("TournamentRoundPill", typeof(RectTransform));
            pill.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform rt = pill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 14f);
            rt.sizeDelta = new Vector2(560f, 40f);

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

            // Online Client waits for Host's authoritative MsgTournamentState packet (which arrives milliseconds after RoundFinished)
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

            ShowPostRoundPresentation(engine, isOnlineClient: false, showPodium: finishedCup);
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
                ShowPostRoundPresentation(engine, isOnlineClient: true, showPodium: engine.Phase == TournamentPhase.FinalPodium);
            }
        }

        /// <summary>
        /// Computes true 1st..4th finishing order for the exact mode just played:
        /// - Race Mode: exact lap + spline progress tracker order.
        /// - Crown Rush: final Crown Rush score descending (steals tiebreak).
        /// - Deathmatch (Road / Derby / Toilet): survivor 1st, then remaining lives desc, then reverse elimination order!
        /// </summary>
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

            // Deathmatch (Road, Derby Arena, Toilet Arena):
            // 1) Winner first; 2) Any other still-alive cars sorted by remaining lives desc; 3) Eliminated cars in REVERSE elimination order (last out = 2nd, first out = 4th!)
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

        /// <summary>
        /// Public entry point (also used directly by PlayMode tests) to render either the
        /// Between-Round Mario Kart Points List or the Final 3D Cup Podium Ceremony.
        /// </summary>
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
                BuildBetweenRoundPointsModal(engine, isOnlineClient);
            }
        }

        private void BuildBetweenRoundPointsModal(TournamentEngine engine, bool isOnlineClient)
        {
            if (_standingsCanvasObj != null)
                Destroy(_standingsCanvasObj);

            _animatedRows.Clear();
            _modalButtons.Clear();
            _modalButtonBgs.Clear();
            _modalBaseColors.Clear();
            _selectedModalBtnIdx = 0;
            _standingsAnimTime = 0f;
            _modalInputUnlockTime = Time.unscaledTime + 0.45f;

            // Play upbeat round victory chime
            AudioClip clip = CampaignResultAssets.VictoryFanfareClip;
            if (clip != null)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                src.volume = 0.65f;
                src.PlayOneShot(clip);
            }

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

            // Dimmed backdrop
            GameObject backdrop = new GameObject("Backdrop", typeof(RectTransform));
            backdrop.transform.SetParent(_standingsCanvasObj.transform, false);
            RectTransform bdRt = backdrop.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            Image bdImg = backdrop.AddComponent<Image>();
            bdImg.color = new Color(0.04f, 0.03f, 0.12f, 0.84f);

            // Main Mario Kart Grand Prix Standings Window
            GameObject card = new GameObject("TournamentPointsCard", typeof(RectTransform));
            card.transform.SetParent(_standingsCanvasObj.transform, false);
            _standingsCardRt = card.GetComponent<RectTransform>();
            _standingsCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _standingsCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _standingsCardRt.pivot = new Vector2(0.5f, 0.5f);
            _standingsCardRt.sizeDelta = new Vector2(1120f, 760f);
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
            ribRt.sizeDelta = new Vector2(680f, 64f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            string tourneyWord = LocalizationManager.TranslateText("TOURNAMENT");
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

            // Round Winner Callout Strip
            int winSlot = Mathf.Clamp(engine.LastRoundWinnerSlot, 0, TournamentEngine.MaxPlayers - 1);
            string winName = engine.GetSlotName(winSlot);
            int winPts = TournamentEngine.GetPointsForPlacement(1);
            string ptsWord = LocalizationManager.TranslateText("PTS");
            string roundWinPrefix = LocalizationManager.TranslateText("ROUND WINNER");

            GameObject winStrip = new GameObject("RoundWinnerBanner", typeof(RectTransform));
            winStrip.transform.SetParent(card.transform, false);
            RectTransform wsRt = winStrip.GetComponent<RectTransform>();
            wsRt.anchorMin = new Vector2(0.5f, 1f);
            wsRt.anchorMax = new Vector2(0.5f, 1f);
            wsRt.pivot = new Vector2(0.5f, 1f);
            wsRt.anchoredPosition = new Vector2(0f, -48f);
            wsRt.sizeDelta = new Vector2(980f, 56f);
            Image wsBg = winStrip.AddComponent<Image>();
            Color winCarCol = OnlineCarColorUtility.GetSwatchColor(engine.GetSlotColorIndex(winSlot));
            CartoonUITheme.StyleComicBox(wsBg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: winCarCol);

            TextMeshProUGUI winTxt = CartoonUITheme.CreateComicText(
                "RoundWinnerText", winStrip.transform,
                Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f),
                $"{roundWinPrefix}:  {winName}   (+{winPts} {ptsWord}!)",
                25f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: true);
            winTxt.enableWordWrapping = false;
            winTxt.enableAutoSizing = true;
            winTxt.fontSizeMin = 17f;
            winTxt.fontSizeMax = 25f;

            // Column headers for the Mario Kart Points List
            GameObject colHdr = new GameObject("TableHeader", typeof(RectTransform));
            colHdr.transform.SetParent(card.transform, false);
            RectTransform chRt = colHdr.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.5f, 1f);
            chRt.anchorMax = new Vector2(0.5f, 1f);
            chRt.pivot = new Vector2(0.5f, 1f);
            chRt.anchoredPosition = new Vector2(0f, -118f);
            chRt.sizeDelta = new Vector2(980f, 34f);

            CartoonUITheme.CreateComicText("ColPos", colHdr.transform,
                new Vector2(0f, 0f), new Vector2(0.14f, 1f), Vector2.zero, Vector2.zero,
                LocalizationManager.TranslateText("POS"), 17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            CartoonUITheme.CreateComicText("ColPlayer", colHdr.transform,
                new Vector2(0.15f, 0f), new Vector2(0.56f, 1f), new Vector2(10f, 0f), Vector2.zero,
                LocalizationManager.TranslateText("word.player"), 17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.MidlineLeft, true, false);
            CartoonUITheme.CreateComicText("ColRoundPts", colHdr.transform,
                new Vector2(0.56f, 0f), new Vector2(0.78f, 1f), Vector2.zero, Vector2.zero,
                LocalizationManager.TranslateText("ROUND PTS"), 17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            CartoonUITheme.CreateComicText("ColTotalPts", colHdr.transform,
                new Vector2(0.78f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                LocalizationManager.TranslateText("TOTAL PTS"), 17f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);

            // Ranked Standings Rows (1st..4th with +10/+6/+3/+1 round gain & total points!)
            TournamentStandingEntry[] standings = engine.GetRankedStandings();
            Color[] medalCols =
            {
                CartoonUITheme.SunGold,
                new Color(0.84f, 0.89f, 0.96f, 1f),
                new Color(0.92f, 0.58f, 0.28f, 1f),
                CartoonUITheme.SoftSlate
            };
            string[] ordKeys = { "word.ord_1", "word.ord_2", "word.ord_3", "word.ord_4" };
            string[] ordFallbacks = { "1ST", "2ND", "3RD", "4TH" };

            float rowStartY = -160f;
            float rowHeight = 82f;
            float rowGap = 12f;

            for (int i = 0; i < standings.Length; i++)
            {
                TournamentStandingEntry e = standings[i];
                GameObject row = new GameObject($"StandingsRow_{e.Rank}", typeof(RectTransform));
                row.transform.SetParent(card.transform, false);
                RectTransform rRt = row.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(0.5f, 1f);
                rRt.anchorMax = new Vector2(0.5f, 1f);
                rRt.pivot = new Vector2(0.5f, 1f);
                rRt.anchoredPosition = new Vector2(0f, rowStartY - i * (rowHeight + rowGap));
                rRt.sizeDelta = new Vector2(980f, rowHeight);

                Image rBg = row.AddComponent<Image>();
                Color rowColor = i == 0
                    ? new Color(0.24f, 0.14f, 0.44f, 0.98f)
                    : (i == 3 ? new Color(0.12f, 0.08f, 0.22f, 0.95f) : CartoonUITheme.NavyPanelMid);
                CartoonUITheme.StyleComicBox(rBg, rowColor, pill: false, shadowOffsetY: -4f, addInkBorder: true,
                    borderColor: i == 0 ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);

                // Rank badge
                GameObject posPill = new GameObject("PosPill", typeof(RectTransform));
                posPill.transform.SetParent(row.transform, false);
                RectTransform ppRt = posPill.GetComponent<RectTransform>();
                ppRt.anchorMin = new Vector2(0f, 0.5f);
                ppRt.anchorMax = new Vector2(0f, 0.5f);
                ppRt.pivot = new Vector2(0f, 0.5f);
                ppRt.anchoredPosition = new Vector2(18f, 0f);
                ppRt.sizeDelta = new Vector2(88f, 56f);
                Image ppBg = posPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(ppBg, medalCols[Mathf.Clamp(i, 0, 3)], pill: true, shadowOffsetY: -3f, addInkBorder: true);
                string ord = LocalizationManager.Get(ordKeys[Mathf.Clamp(i, 0, 3)], ordFallbacks[Mathf.Clamp(i, 0, 3)]);
                CartoonUITheme.CreateComicText("OrdTxt", posPill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    ord, 26f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

                // Car Color Swatch
                GameObject sw = new GameObject("CarSwatch", typeof(RectTransform));
                sw.transform.SetParent(row.transform, false);
                RectTransform swRt = sw.GetComponent<RectTransform>();
                swRt.anchorMin = new Vector2(0f, 0.5f);
                swRt.anchorMax = new Vector2(0f, 0.5f);
                swRt.pivot = new Vector2(0f, 0.5f);
                swRt.anchoredPosition = new Vector2(128f, 0f);
                swRt.sizeDelta = new Vector2(22f, 52f);
                Image swImg = sw.AddComponent<Image>();
                swImg.color = OnlineCarColorUtility.GetSwatchColor(e.ColorIndex);

                // Player Name + round finish tag
                string finishOrd = e.LastRoundPlacement >= 1 && e.LastRoundPlacement <= 4
                    ? LocalizationManager.Get(ordKeys[e.LastRoundPlacement - 1], ordFallbacks[e.LastRoundPlacement - 1])
                    : "";
                string nameDisplay = string.IsNullOrEmpty(finishOrd)
                    ? e.DisplayName
                    : $"{e.DisplayName}   <size=68%><color=#D8C8FF>({roundWord} {completed}: {finishOrd})</color></size>";
                TextMeshProUGUI nmTxt = CartoonUITheme.CreateComicText(
                    "PlayerName", row.transform,
                    new Vector2(0f, 0f), new Vector2(0.56f, 1f),
                    new Vector2(166f, 0f), new Vector2(-8f, 0f),
                    nameDisplay, 27f, Color.white, TextAlignmentOptions.MidlineLeft, true, true);
                nmTxt.enableWordWrapping = false;
                nmTxt.enableAutoSizing = true;
                nmTxt.fontSizeMin = 17f;
                nmTxt.fontSizeMax = 27f;

                // Round Points Delta Badge ("+10", "+6", "+3", "+1")
                GameObject deltaPill = new GameObject("RoundDeltaPill", typeof(RectTransform));
                deltaPill.transform.SetParent(row.transform, false);
                RectTransform dpRt = deltaPill.GetComponent<RectTransform>();
                dpRt.anchorMin = new Vector2(0.67f, 0.5f);
                dpRt.anchorMax = new Vector2(0.67f, 0.5f);
                dpRt.pivot = new Vector2(0.5f, 0.5f);
                dpRt.sizeDelta = new Vector2(128f, 48f);
                Image dpBg = deltaPill.AddComponent<Image>();
                Color deltaCol = e.LastRoundPlacement == 1
                    ? CartoonUITheme.Emerald
                    : (e.LastRoundPlacement == 2 ? CartoonUITheme.ArcadeBlue : (e.LastRoundPlacement == 3 ? CartoonUITheme.HotOrange : CartoonUITheme.NavyDeep));
                CartoonUITheme.StyleComicBox(dpBg, deltaCol, pill: true, shadowOffsetY: -3f, addInkBorder: true);
                Color deltaTextCol = e.LastRoundPlacement <= 2 ? CartoonUITheme.InkNavy : Color.white;
                CartoonUITheme.CreateComicText("DeltaTxt", deltaPill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    $"+{e.LastRoundDelta}", 26f, deltaTextCol, TextAlignmentOptions.Center, true, false);

                // Total Cup Points (animates count-up from prev to new!)
                int prevPts = Mathf.Max(0, e.Points - e.LastRoundDelta);
                TextMeshProUGUI totTxt = CartoonUITheme.CreateComicText(
                    "TotalPtsText", row.transform,
                    new Vector2(0.78f, 0f), new Vector2(1f, 1f),
                    new Vector2(6f, 0f), new Vector2(-18f, 0f),
                    $"{prevPts} {ptsWord}", 30f, i == 0 ? CartoonUITheme.SunGold : Color.white,
                    TextAlignmentOptions.Center, true, true);

                _animatedRows.Add(new AnimatedScoreRow
                {
                    TotalText = totTxt,
                    DeltaBadgeRt = dpRt,
                    FromPoints = prevPts,
                    ToPoints = e.Points,
                    PtsSuffix = ptsWord,
                    RowIndex = i
                });
            }

            // Next Round Event Preview Strip
            TournamentRoundSpec nextSpec = engine.NextRoundSpec;
            GameObject nextStrip = new GameObject("NextRoundPreview", typeof(RectTransform));
            nextStrip.transform.SetParent(card.transform, false);
            RectTransform nsRt = nextStrip.GetComponent<RectTransform>();
            nsRt.anchorMin = new Vector2(0.5f, 0f);
            nsRt.anchorMax = new Vector2(0.5f, 0f);
            nsRt.pivot = new Vector2(0.5f, 0f);
            nsRt.anchoredPosition = new Vector2(0f, 106f);
            nsRt.sizeDelta = new Vector2(980f, 56f);
            Image nsBg = nextStrip.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(nsBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -4f, addInkBorder: true);

            string nextUpWord = LocalizationManager.TranslateText("NEXT UP");
            string nextModeTxt = LocalizationManager.TranslateText(nextSpec.GetModeDisplayKey());
            string nextMapTxt = LocalizationManager.TranslateText(nextSpec.GetMapDisplayKey());
            string nextTitle = $"{nextUpWord}  ({roundWord} {nextSpec.RoundNumber}/{engine.TotalRounds}):   {nextModeTxt}  -  {nextMapTxt}";
            TextMeshProUGUI nextTxt = CartoonUITheme.CreateComicText(
                "NextRoundText", nextStrip.transform,
                Vector2.zero, Vector2.one, new Vector2(22f, 0f), new Vector2(-22f, 0f),
                nextTitle, 22f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            nextTxt.enableWordWrapping = false;
            nextTxt.enableAutoSizing = true;
            nextTxt.fontSizeMin = 15f;
            nextTxt.fontSizeMax = 22f;

            // Bottom Action Buttons
            if (isOnlineClient)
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

            // Smooth pop-in entrance (crisp 0.18s)
            float openT = Mathf.Clamp01(_standingsAnimTime / 0.18f);
            float ease = 1f - Mathf.Pow(1f - openT, 3f);
            if (_standingsCg != null) _standingsCg.alpha = ease;
            if (_standingsCardRt != null)
                _standingsCardRt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.0f, ease);

            // Animated Mario Kart score count-up & "+10 / +6 / +3 / +1" badge pop!
            for (int i = 0; i < _animatedRows.Count; i++)
            {
                var row = _animatedRows[i];
                float delay = 0.08f + row.RowIndex * 0.06f;
                float u = Mathf.Clamp01((_standingsAnimTime - delay) / 0.36f);
                float uEase = 1f - Mathf.Pow(1f - u, 3f);
                if (row.TotalText != null)
                {
                    int displayPts = Mathf.RoundToInt(Mathf.Lerp(row.FromPoints, row.ToPoints, uEase));
                    row.TotalText.text = $"{displayPts} {row.PtsSuffix}";
                }
                if (row.DeltaBadgeRt != null)
                {
                    float pop = u < 0.5f
                        ? Mathf.Lerp(0.75f, 1.18f, u / 0.5f)
                        : Mathf.Lerp(1.18f, 1.0f, (u - 0.5f) / 0.5f);
                    row.DeltaBadgeRt.localScale = Vector3.one * (u > 0f ? pop : 0.75f);
                }
            }

            HandleStandingsModalInput();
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
