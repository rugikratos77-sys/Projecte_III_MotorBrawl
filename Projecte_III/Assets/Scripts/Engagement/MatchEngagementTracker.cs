using MotorBrawl.Campaign;
using MotorBrawl.Core;
using MotorBrawl.CrownRush;
using MotorBrawl.Online;
using MotorBrawl.Race;
using MotorBrawl.Scrap;
using UnityEngine;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233: Hooks into ALL MotorBrawl match modes inside ProceduralMapSceneTest
    /// (Deathmatch, Hot Potato, Crown Rush, Race Mode, SCRAP Co-op, Tournament, Campaign),
    /// mounts 3D CarProgressionVisuals + PlayersHUD Level Badges, tracks live combat/objective
    /// stats for the local driver, records XP/Coins/Contracts/Mastery ONCE on match end,
    /// and presents the animated PostMatchProgressionUI summary card!
    /// </summary>
    public sealed class MatchEngagementTracker : MonoBehaviour
    {
        public static MatchEngagementTracker Instance { get; private set; }

        private int _localSlot;
        private int _eliminations;
        private int _crownSteals;
        private int _itemsUsed;
        private bool _recorded;
        private bool _hookedCrownRush;
        private bool _hookedScrap;

        public bool HasRecordedCurrentMatch => _recorded;
        public MatchRewardSummary LastRecordedSummary { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            VehicleTriggerAndCollisionEvents.OnPlayerEliminated += HandlePlayerEliminated;
            RandomModifierGet.OnItemUsedBySlot += HandleItemUsedBySlot;
            RoundManager.OnRoundFinished += HandleRoundFinished;
        }

        private void OnDisable()
        {
            VehicleTriggerAndCollisionEvents.OnPlayerEliminated -= HandlePlayerEliminated;
            RandomModifierGet.OnItemUsedBySlot -= HandleItemUsedBySlot;
            RoundManager.OnRoundFinished -= HandleRoundFinished;

            if (_hookedCrownRush && CrownRushManager.Instance != null && CrownRushManager.Instance.Engine != null)
                CrownRushManager.Instance.Engine.OnCrownStolen -= HandleCrownStolen;
            if (_hookedScrap && ScrapGameManager.Instance != null && ScrapGameManager.Instance.Engine != null)
                ScrapGameManager.Instance.Engine.OnPhaseChanged -= HandleScrapPhaseChanged;
        }

        private void Start()
        {
            OnlineMultiplayerManager net = OnlineMultiplayerManager.Instance;
            _localSlot = (net != null && net.IsOnlineSessionActive && net.LocalSlotIndex >= 0)
                ? net.LocalSlotIndex
                : 0;

            EngagementBootstrap.SyncAllCarVisuals(isLobbyShowcase: false);
            RefreshAllHudLevelBadges();
            TryHookModeManagers();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_hookedCrownRush || !_hookedScrap)
                TryHookModeManagers();

            // Campaign outcome watcher (Campaign stages can finish via CampaignRuntimeManager directly)
            if (!_recorded && CampaignSession.IsActive && CampaignRuntimeManager.Instance != null)
            {
                var camp = CampaignRuntimeManager.Instance;
                if (camp.LastOutcomeWasVictory || camp.LastOutcomeWasFailure)
                {
                    RecordAndShow(
                        won: camp.LastOutcomeWasVictory,
                        placement: camp.LastOutcomeWasVictory ? 0 : 2,
                        scrapWaves: 0,
                        scrapKills: 0,
                        campaignCleared: camp.LastOutcomeWasVictory);
                }
            }
        }

        private void TryHookModeManagers()
        {
            if (!_hookedCrownRush && CrownRushManager.Instance != null && CrownRushManager.Instance.Engine != null)
            {
                CrownRushManager.Instance.Engine.OnCrownStolen += HandleCrownStolen;
                _hookedCrownRush = true;
            }

            if (!_hookedScrap && ScrapGameManager.Instance != null && ScrapGameManager.Instance.Engine != null)
            {
                ScrapGameManager.Instance.Engine.OnPhaseChanged += HandleScrapPhaseChanged;
                _hookedScrap = true;
            }
        }

        private void HandlePlayerEliminated(int eliminatedPlayerId)
        {
            if (_recorded) return;
            if (eliminatedPlayerId != _localSlot)
            {
                _eliminations++;

                // F-238: Trigger equipped Rocket League-style KO Explosion VFX at eliminated rival's position!
                KoExplosionId koStyle = PlayerProgressionStore.Shared.EquippedKoExplosion;
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
                Transform rival = pm != null ? pm.GetPlayer(eliminatedPlayerId) : null;
                if (rival != null)
                    CarProgressionVisuals.SpawnKoExplosion(rival.position, koStyle, scale: 1.25f);
            }
        }

        private void HandleItemUsedBySlot(int casterSlot)
        {
            if (_recorded) return;
            if (casterSlot == _localSlot)
                _itemsUsed++;
        }

        private void HandleCrownStolen(int fromId, int toId, int bonusPoints)
        {
            if (_recorded) return;
            if (toId == _localSlot)
                _crownSteals++;
        }

        private void HandleScrapPhaseChanged(ScrapPhase phase)
        {
            if (_recorded) return;
            if (phase != ScrapPhase.Victory && phase != ScrapPhase.Defeat) return;

            ScrapMatchEngine eng = ScrapGameManager.Instance != null ? ScrapGameManager.Instance.Engine : null;
            bool won = phase == ScrapPhase.Victory;
            int waveReached = eng != null ? eng.Wave : 1;
            int wavesSurvived = ScrapCatalog.ComputeWavesSurvived(won, waveReached);
            int totalKills = eng != null ? eng.TotalKills : 0;

            RecordAndShow(
                won: won,
                placement: won ? 0 : 2,
                scrapWaves: wavesSurvived,
                scrapKills: totalKills,
                campaignCleared: false);
        }

        /// <summary>
        /// F-269 (#17): Awards SCRAP Co-op Career XP, Coins, Mastery, and Post-Match Progression banner
        /// for Online Clients (whose local ScrapMatchEngine does not tick because Host is authoritative).
        /// </summary>
        public static void RecordClientScrapOutcome(bool won, int waveReached, int totalKills)
        {
            if (Instance == null || Instance._recorded) return;
            int wavesSurvived = ScrapCatalog.ComputeWavesSurvived(won, Mathf.Max(1, waveReached));
            Instance.RecordAndShow(
                won: won,
                placement: won ? 0 : 2,
                scrapWaves: wavesSurvived,
                scrapKills: Mathf.Max(0, totalKills),
                campaignCleared: false);
        }

        private void HandleRoundFinished(int winnerPlayerId)
        {
            if (_recorded) return;
            bool won = winnerPlayerId == _localSlot;
            int placement = won ? 0 : ResolveLocalPlacement(winnerPlayerId);
            bool campaignCleared = CampaignSession.IsActive && won;

            RecordAndShow(
                won: won,
                placement: placement,
                scrapWaves: 0,
                scrapKills: 0,
                campaignCleared: campaignCleared);
        }

        private int ResolveLocalPlacement(int winnerId)
        {
            if (GameModeConfig.IsRaceMode && RaceCircuitManager.Instance != null && RaceCircuitManager.Instance.ProgressTracker != null)
            {
                var raceStandings = RaceCircuitManager.Instance.ProgressTracker.GetRankedStandings();
                if (raceStandings != null)
                {
                    for (int i = 0; i < raceStandings.Count; i++)
                        if (raceStandings[i].SlotIndex == _localSlot) return Mathf.Clamp(i, 0, 3);
                }
            }
            if (GameModeConfig.CurrentMode == MatchMode.CrownRush && CrownRushManager.Instance != null && CrownRushManager.Instance.Engine != null)
            {
                var standings = CrownRushManager.Instance.Engine.GetRankedStandings();
                if (standings != null)
                {
                    for (int i = 0; i < standings.Length; i++)
                        if (standings[i].PlayerId == _localSlot) return Mathf.Clamp(i, 0, 3);
                }
            }
            return winnerId == _localSlot ? 0 : 1;
        }

        public MatchRewardSummary RecordAndShow(
            bool won,
            int placement,
            int scrapWaves,
            int scrapKills,
            bool campaignCleared)
        {
            if (_recorded) return LastRecordedSummary;
            _recorded = true;

            OnlineMultiplayerManager net = OnlineMultiplayerManager.Instance;
            bool isOnline = net != null && net.IsOnlineSessionActive;

            var report = new MatchPerformanceReport
            {
                Mode = ResolveMasteryMode(),
                IsArenaVariant = GameModeConfig.CurrentMapType != ArenaMapType.Road,
                IsOnline = isOnline,
                Won = won,
                Placement0To3 = Mathf.Clamp(placement, 0, 3),
                Eliminations = _eliminations,
                CrownSteals = _crownSteals,
                ScrapWavesCleared = scrapWaves,
                ScrapEnemiesDefeated = scrapKills,
                ItemsUsed = _itemsUsed,
                CampaignStageCleared = campaignCleared
            };

            MatchRewardSummary summary = PlayerProgressionStore.Shared.RecordMatchCompleted(report);
            LastRecordedSummary = summary;
            PostMatchProgressionUI.Show(summary);
            return summary;
        }

        private static MasteryModeId ResolveMasteryMode()
        {
            if (TournamentSession.IsActive || GameModeConfig.IsTournamentModeEnabled)
                return MasteryModeId.Tournament;
            if (GameModeConfig.IsScrapMode)
                return MasteryModeId.Scrap;
            if (GameModeConfig.IsRaceMode)
                return MasteryModeId.RaceMode;
            if (GameModeConfig.CurrentMode == MatchMode.CrownRush)
                return MasteryModeId.CrownRush;
            return MasteryModeId.Deathmatch;
        }

        private static void RefreshAllHudLevelBadges()
        {
            PlayersHUD[] huds = FindObjectsOfType<PlayersHUD>(true);
            for (int i = 0; i < huds.Length; i++)
            {
                if (huds[i] != null)
                    huds[i].RefreshDriverLevelBadge();
            }
        }
    }
}
