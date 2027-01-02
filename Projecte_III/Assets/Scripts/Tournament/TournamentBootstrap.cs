using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Online;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Tournament
{
    /// <summary>
    /// F-173: Automatically resets eliminated cars across multi-round Tournament scene reloads,
    /// spawns TournamentRuntimeManager during active Tournament rounds, and clears TournamentSession on Menu return.
    /// </summary>
    public static class TournamentBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Menu")
            {
                TournamentSession.EndTournament();
                return;
            }

            if (scene.name.Contains("ProceduralMapScene"))
            {
                if (CampaignSession.IsActive || !TournamentSession.IsActive || TournamentSession.ActiveEngine == null)
                    return;

                PreparePlayersForTournamentRound(TournamentSession.ActiveEngine);

                if (Object.FindObjectOfType<TournamentRuntimeManager>() == null)
                {
                    GameObject host = new GameObject("TournamentRuntimeManager");
                    host.AddComponent<TournamentRuntimeManager>();
                }
            }
        }

        /// <summary>
        /// Captures the live PlayersManager roster (active slots, human vs CPU flags, names, car colors, 3D hats)
        /// and initializes a fresh Mario Kart-style TournamentSession with Round 1 applied to GameModeConfig.
        /// </summary>
        public static TournamentEngine CaptureRosterAndStartTournament(PlayersManager pm, bool isOnlineHost)
        {
            bool[] active = new bool[TournamentEngine.MaxPlayers];
            bool[] cpu = new bool[TournamentEngine.MaxPlayers];
            string[] names = new string[TournamentEngine.MaxPlayers];
            int[] colors = new int[TournamentEngine.MaxPlayers];
            HatId[] hats = new HatId[TournamentEngine.MaxPlayers];
            int[] fallbackColors = { 7, 0, 11, 4 }; // Red, Blue, Yellow, Green

            var onlineNet = OnlineMultiplayerManager.Instance;
            bool useOnlineLobby = isOnlineHost && onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.LobbyState != null;

            if (useOnlineLobby)
            {
                var lobby = onlineNet.LobbyState;
                int humans = Mathf.Max(1, lobby.OccupiedCount);
                int botsAllowed = Mathf.Clamp(
                    lobby.AiPlayerCount,
                    GameModeConfig.MinAiPlayers,
                    Mathf.Min(GameModeConfig.MaxAiPlayers, TournamentEngine.MaxPlayers - humans));
                int botsAssigned = 0;

                for (int i = 0; i < TournamentEngine.MaxPlayers; i++)
                {
                    var slot = lobby.Slots[i];
                    bool isHuman = slot.Occupied || i == 0;
                    bool isBot = !isHuman && botsAssigned < botsAllowed;
                    if (isBot) botsAssigned++;

                    active[i] = isHuman || isBot;
                    cpu[i] = isBot;
                    names[i] = isBot
                        ? $"CPU {i + 1}"
                        : (string.IsNullOrWhiteSpace(slot.PlayerName) ? $"P{i + 1}" : slot.PlayerName);
                    colors[i] = OnlineCarColorUtility.WrapIndex(slot.ColorIndex);
                    hats[i] = slot.Hat;
                }
            }
            else if (pm != null && pm.players != null && pm.players.Length > 0)
            {
                int count = Mathf.Clamp(pm.numOfPlayers, 1, Mathf.Min(TournamentEngine.MaxPlayers, pm.players.Length));
                var usedColors = new System.Collections.Generic.HashSet<int>();
                int paletteCount = OnlineCarColorUtility.Count;

                // Pass 1: capture every active player's exact chosen color & hat first so CPUs never steal human colors
                // F-268 (#7): Respect IsSlotActiveForCurrentSession(i) for non-contiguous local bays (e.g. P1 + P3)!
                for (int i = 0; i < TournamentEngine.MaxPlayers; i++)
                {
                    Transform p = i < pm.players.Length ? pm.GetPlayer(i) : null;
                    bool isSlotActive = p != null && pm.IsSlotActiveForCurrentSession(i);
                    active[i] = isSlotActive;

                    PlayerVehicleScript pv = p != null ? p.GetComponent<PlayerVehicleScript>() : null;
                    bool isBot = isSlotActive && (pv != null ? pv.iaEnabled : (i > 0));
                    cpu[i] = isBot;
                    names[i] = isBot ? $"CPU {i + 1}" : $"P{i + 1}";

                    if (!isBot && isSlotActive)
                    {
                        int humanColor = OnlineCarColorUtility.WrapIndex(OnlineCarColorUtility.ResolveCarColorIndex(p));
                        colors[i] = humanColor;
                        usedColors.Add(humanColor);
                    }

                    CarHatAttachment hat = p != null ? p.GetComponent<CarHatAttachment>() : null;
                    if (hat != null && hat.CurrentHat != HatId.None)
                        hats[i] = hat.CurrentHat;
                    else if (!isBot)
                        hats[i] = CosmeticProgressStore.Shared.GetEquippedHat(i);
                    else
                        hats[i] = HatId.None;
                }

                // Pass 2 (F-174): guarantee every CPU bot gets a distinct vibrant color that never collides
                // with human players or defaults all CPUs to Cars_Blue (index 0)!
                for (int i = 0; i < TournamentEngine.MaxPlayers; i++)
                {
                    if (!cpu[i]) continue;
                    Transform p = i < pm.players.Length ? pm.GetPlayer(i) : null;
                    int candidate = p != null ? OnlineCarColorUtility.WrapIndex(OnlineCarColorUtility.ResolveCarColorIndex(p)) : fallbackColors[i];

                    bool hasExplicitUniqueCarPaint = HasExplicitCarPaintMaterial(p) && !usedColors.Contains(candidate);
                    if (!hasExplicitUniqueCarPaint)
                    {
                        candidate = PickUnusedVibrantColor(usedColors, paletteCount, fallbackColors[i]);
                    }

                    colors[i] = candidate;
                    usedColors.Add(candidate);
                    if (active[i] && p != null)
                    {
                        OnlineCarColorUtility.ApplyColorToCar(p, candidate, applyToonIfEnabled: true);
                    }
                }
            }
            else
            {
                for (int i = 0; i < TournamentEngine.MaxPlayers; i++)
                {
                    active[i] = true;
                    cpu[i] = i > 0;
                    names[i] = i == 0 ? "P1" : $"CPU {i + 1}";
                    colors[i] = fallbackColors[i];
                    hats[i] = i == 0 ? CosmeticProgressStore.Shared.GetEquippedHat(0) : HatId.None;
                }
            }

            return TournamentSession.StartNewTournament(
                GameModeConfig.TournamentRoundCount,
                GameModeConfig.CurrentTournamentCup,
                active, cpu, names, colors, hats);
        }

        private static bool HasExplicitCarPaintMaterial(Transform carTransform)
        {
            if (carTransform == null) return false;
            VehicleTriggerAndCollisionEvents ev = carTransform.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (ev != null && ev.DefaultMaterial != null
                && ev.DefaultMaterial.name.StartsWith("Cars_", System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return false;
        }

        private static int PickUnusedVibrantColor(
            System.Collections.Generic.HashSet<int> usedColors,
            int paletteCount,
            int fallbackIdx)
        {
            int[] vibrantOrder = OnlineLobbyState.VibrantColorPreferenceOrder;
            for (int k = 0; k < vibrantOrder.Length; k++)
            {
                int pref = vibrantOrder[k];
                if (pref < paletteCount && !usedColors.Contains(pref))
                    return pref;
            }
            for (int c = 0; c < paletteCount; c++)
            {
                if (!usedColors.Contains(c))
                    return c;
            }
            return OnlineCarColorUtility.WrapIndex(fallbackIdx);
        }

        /// <summary>
        /// Runs on SceneManager.sceneLoaded (before InitPlayerManager.Start) so cars eliminated in
        /// an earlier round are re-activated with clean physics, full lives, paint color, and 3D hats!
        /// </summary>
        public static void PreparePlayersForTournamentRound(TournamentEngine engine)
        {
            if (engine == null) return;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm == null || pm.players == null) return;

            var onlineNet = OnlineMultiplayerManager.Instance;
            bool isOnlineClient = onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsClientOnly;

            int activeCount = 0;
            int maxSlots = Mathf.Min(TournamentEngine.MaxPlayers, pm.players.Length);
            for (int i = 0; i < maxSlots; i++)
            {
                Transform p = pm.GetPlayer(i);
                if (p == null) continue;

                bool slotActive = engine.IsSlotActive(i);
                GameObject slotRoot = p.parent != null ? p.parent.gameObject : p.gameObject;
                slotRoot.transform.localScale = Vector3.one;
                p.localScale = Vector3.one;
                slotRoot.SetActive(slotActive);
                p.gameObject.SetActive(slotActive);
                if (!slotActive) continue;

                activeCount++;

                if (!isOnlineClient)
                {
                    Rigidbody rb = p.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.isKinematic = false;
                        rb.useGravity = true;
                        rb.constraints = RigidbodyConstraints.None;
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }

                    PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
                    if (pv != null)
                    {
                        pv.enabled = true;
                        pv.iaEnabled = engine.IsSlotCpu(i);
                        pv.lifes = 3;
                        pv.raceStarted = false;
                        pv.timerStartRace = PlayerVehicleScript.CountdownLaunchSeconds + 0.70f;
                        pv.vehicleReversed = false;
                        pv.timerReversed = 0f;
                        pv.dash = false;
                        pv.dashCollided = false;
                    }

                    IA ia = p.GetComponent<IA>();
                    if (ia != null)
                        ia.ResetForNewRound();

                    VehicleTriggerAndCollisionEvents ev = p.GetComponent<VehicleTriggerAndCollisionEvents>();
                    if (ev != null)
                    {
                        ev.enabled = true;
                        ev.ResetForNewRound();
                    }

                    RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                    if (rmg != null)
                    {
                        rmg.enabled = true;
                        rmg.ResetModifiers();
                    }
                }

                OnlineCarColorUtility.ApplyColorToCar(p, engine.GetSlotColorIndex(i), applyToonIfEnabled: true);

                CarHatAttachment hat = p.GetComponent<CarHatAttachment>();
                if (hat == null) hat = p.gameObject.AddComponent<CarHatAttachment>();
                if (hat.CurrentHat != engine.GetSlotHat(i))
                    hat.EquipHat(engine.GetSlotHat(i));
            }

            if (activeCount > 0)
                pm.numOfPlayers = activeCount;
        }
    }
}
