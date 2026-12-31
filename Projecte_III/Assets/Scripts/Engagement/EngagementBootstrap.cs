using MotorBrawl.Core;
using MotorBrawl.Online;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233: Zero-scene-YAML bootstrap that installs the Career & Armory Hub UI on Menu & Lobby,
    /// syncs 3D Trails & Underglows on Lobby & Arena cars, and attaches MatchEngagementTracker
    /// on ProceduralMapSceneTest so every game mode feeds persistent progression.
    /// </summary>
    public static class EngagementBootstrap
    {
        private static bool _registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (_registered) return;
            _registered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Menu")
            {
                if (Object.FindObjectOfType<ProgressionHubUI>() == null)
                {
                    new GameObject("ProgressionHubUI").AddComponent<ProgressionHubUI>();
                }
            }
            else if (scene.name.Contains("Building Scene"))
            {
                if (Object.FindObjectOfType<ProgressionHubUI>() == null)
                {
                    new GameObject("ProgressionHubUI").AddComponent<ProgressionHubUI>();
                }
                if (Object.FindObjectOfType<LobbyProgressionCarSync>() == null)
                {
                    new GameObject("LobbyProgressionCarSync").AddComponent<LobbyProgressionCarSync>();
                }
            }
            else if (scene.name.Contains("ProceduralMapScene"))
            {
                if (Object.FindObjectOfType<MatchEngagementTracker>() == null)
                {
                    new GameObject("MatchEngagementTracker").AddComponent<MatchEngagementTracker>();
                }
            }
        }

        /// <summary>
        /// Mounts and synchronizes CarProgressionVisuals across all active cars in Lobby or Arena.
        /// In Online sessions, mirrors each occupied slot's synced Trail & Underglow; offline applies P1's loadout.
        /// </summary>
        public static void SyncAllCarVisuals(bool isLobbyShowcase)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm == null || pm.players == null) return;

            OnlineMultiplayerManager net = OnlineMultiplayerManager.Instance;
            bool isOnline = net != null && net.IsOnlineSessionActive && net.LobbyState != null;
            PlayerProgressionStore store = PlayerProgressionStore.Shared;

            int count = Mathf.Min(OnlineLobbyState.MaxSlots, pm.players.Length);
            for (int i = 0; i < count; i++)
            {
                Transform p = pm.GetPlayer(i);
                if (p == null) continue;

                TrailId trail = TrailId.None;
                UnderglowId glow = UnderglowId.None;

                if (isOnline && i < net.LobbyState.Slots.Length)
                {
                    var slot = net.LobbyState.Slots[i];
                    if (slot.Occupied)
                    {
                        trail = slot.Trail;
                        glow = slot.Underglow;
                    }
                }
                else if (i == 0)
                {
                    trail = store.EquippedTrail;
                    glow = store.EquippedUnderglow;
                }

                CarProgressionVisuals vis = p.GetComponent<CarProgressionVisuals>();
                if (vis == null && (trail != TrailId.None || glow != UnderglowId.None))
                    vis = p.gameObject.AddComponent<CarProgressionVisuals>();

                if (vis != null)
                    vis.ApplyLoadout(trail, glow, isLobbyShowcase);
            }
        }
    }

    /// <summary>
    /// Keeps Lobby 3D cars synchronized live whenever the local player equips a Trail/Underglow
    /// in the Career Hub or when an Online Room snapshot arrives.
    /// </summary>
    public sealed class LobbyProgressionCarSync : MonoBehaviour
    {
        private float _resyncTimer;

        private void Start()
        {
            PlayerProgressionStore.Shared.OnProgressionChanged += HandleSyncNow;
            if (OnlineMultiplayerManager.Instance != null)
                OnlineMultiplayerManager.Instance.OnLobbyStateChanged += HandleSyncNow;
            HandleSyncNow();
        }

        private void OnDestroy()
        {
            PlayerProgressionStore.Shared.OnProgressionChanged -= HandleSyncNow;
            if (OnlineMultiplayerManager.Instance != null)
                OnlineMultiplayerManager.Instance.OnLobbyStateChanged -= HandleSyncNow;
        }

        private void Update()
        {
            _resyncTimer += Time.unscaledDeltaTime;
            if (_resyncTimer >= 0.75f)
            {
                _resyncTimer = 0f;
                EngagementBootstrap.SyncAllCarVisuals(isLobbyShowcase: true);
            }
        }

        private void HandleSyncNow()
        {
            EngagementBootstrap.SyncAllCarVisuals(isLobbyShowcase: true);
        }
    }
}
