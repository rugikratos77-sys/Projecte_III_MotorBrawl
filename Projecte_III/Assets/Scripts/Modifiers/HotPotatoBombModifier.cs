using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.CrownRush;
using MotorBrawl.Derby;
using MotorBrawl.HotPotato;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Modifiers
{
    /// <summary>
    /// F-024: Hot Potato Bomb item box pickup!
    /// Activating it attaches a live ticking 3D Hot Potato Bomb tag onto YOUR own car.
    /// Ram any rival car to pass the bomb tag to them (with a short bounce cooldown so it doesn't
    /// instantly boomerang back). Whoever is carrying the bomb when the fuse hits 0 explodes!
    /// </summary>
    public class HotPotatoBombModifier : MonoBehaviour
    {
        public const float DefaultFuseDuration = 10.0f;
        public const float DefaultPassCooldown = 0.55f;
        private const float ContactPassRadius = 2.95f;

        private sealed class ActiveBombTag
        {
            public int HolderId;
            public float TimeRemaining;
            public float TotalDuration;
            public float PassCooldown;
            public int LastBeepSecond;
            public HotPotatoBombVisual Visual;
        }

        private static readonly List<ActiveBombTag> ActiveBombs = new List<ActiveBombTag>(4);
        private static HotPotatoBombTagRunner _runner;
        private static HotPotatoBombVisual _clientMirrorVisual;
        private static int _clientMirrorHolderId = -1;
        private static int _clientMirrorLastBeepSec = -1;
        private static PlayersManager _cachedPm;
        private static bool _sceneHookRegistered;

        private static void EnsureSceneCleanupHook()
        {
            if (_sceneHookRegistered) return;
            _sceneHookRegistered = true;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private static void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene)
        {
            ClearAllActiveBombs();
            _cachedPm = null;
        }

        private PlayerVehicleScript _ownerVehicle;

        public static int ActiveBombCount => ActiveBombs.Count;
        public static int ClientMirrorHolderId => _clientMirrorHolderId;
        public static bool IsClientMirrorActive => _clientMirrorVisual != null && _clientMirrorHolderId >= 0;

        /// <summary>
        /// F-043: Exposes the active ticking Hot Potato Bomb item state on Host for OnlineWorldSnapshot streaming.
        /// </summary>
        public static bool TryGetPrimaryBombState(out int holderId, out float timeRemaining, out float passCooldown)
        {
            if (ActiveBombs.Count > 0)
            {
                ActiveBombTag tag = ActiveBombs[0];
                holderId = tag.HolderId;
                timeRemaining = Mathf.Max(0f, tag.TimeRemaining);
                passCooldown = Mathf.Max(0f, tag.PassCooldown);
                return true;
            }
            holderId = -1;
            timeRemaining = 0f;
            passCooldown = 0f;
            return false;
        }

        /// <summary>
        /// F-043: Mirrors Host's authoritative Hot Potato Bomb item onto the exact holder car on Online Clients
        /// (3D ticking bomb visual, pass sparks, countdown beeps, and clean removal when exploded/cleared).
        /// </summary>
        public static void ApplyNetworkBombSnapshot(bool active, int holderId, float timeRemaining, float passCooldown)
        {
            if (!active || holderId < 0)
            {
                ClearClientMirrorBomb();
                return;
            }

            EnsureSceneCleanupHook();
            PlayersManager pm = FindPlayersManager();
            Transform holderCar = pm != null ? GetActiveCarTransform(pm, holderId) : null;
            if (holderCar == null)
            {
                ClearClientMirrorBomb();
                return;
            }

            bool holderChanged = _clientMirrorHolderId != holderId;
            if (_clientMirrorVisual == null)
            {
                _clientMirrorVisual = HotPotatoBombVisual.Create();
                holderChanged = true;
            }

            if (holderChanged || !_clientMirrorVisual.transform.IsChildOf(holderCar))
            {
                bool wasPassed = _clientMirrorHolderId >= 0 && _clientMirrorHolderId != holderId;
                _clientMirrorHolderId = holderId;
                _clientMirrorVisual.AttachToCar(holderCar);
                PlayBeepSfx(wasPassed ? 1.45f : 1.15f);

                if (GameModeConfig.IsDerbyArena)
                {
                    if (wasPassed) DerbyArenaManager.TriggerCameraShake(0.45f, 0.16f);
                    DerbyArenaManager.SpawnDerbySparkBurst(
                        holderCar.position + Vector3.up * 1.6f,
                        CartoonUITheme.SunGold,
                        wasPassed ? CartoonUITheme.HotCrimson : CartoonUITheme.HotOrange,
                        18,
                        11f);
                }
            }

            int sec = Mathf.CeilToInt(timeRemaining);
            if (sec <= 3 && sec > 0 && sec != _clientMirrorLastBeepSec)
            {
                _clientMirrorLastBeepSec = sec;
                PlayBeepSfx(1.1f + (4 - sec) * 0.2f);
            }
            else if (sec > 3)
            {
                _clientMirrorLastBeepSec = -1;
            }

            _clientMirrorVisual.UpdateState(Mathf.Max(0f, timeRemaining), DefaultFuseDuration, Mathf.Max(0f, passCooldown));
        }

        public static void PlayNetworkDetonationEffects(Vector3 worldPos)
        {
            ClearClientMirrorBomb();
            HotPotatoBombVisual.SpawnExplosionBurst(worldPos);
            PlayExplosionSfx();
            if (GameModeConfig.IsDerbyArena)
            {
                DerbyArenaManager.TriggerCameraShake(1.3f, 0.35f);
                DerbyArenaManager.SpawnDerbySparkBurst(
                    worldPos + Vector3.up * 1.1f,
                    CartoonUITheme.HotCrimson,
                    CartoonUITheme.SunGold,
                    40,
                    20f);
            }
        }

        public static void ClearClientMirrorBomb()
        {
            if (_clientMirrorVisual != null)
            {
                _clientMirrorVisual.Detach();
                Destroy(_clientMirrorVisual.gameObject);
                _clientMirrorVisual = null;
            }
            _clientMirrorHolderId = -1;
            _clientMirrorLastBeepSec = -1;
        }

        private void Awake()
        {
            _ownerVehicle = GetComponent<PlayerVehicleScript>();
        }

        /// <summary>
        /// Activates the Hot Potato Bomb item: spawns a ticking bomb tag directly onto the activating player's car.
        /// F-224: Never spawns local duplicate bombs on Online Clients or stacks >1 bomb on any car.
        /// </summary>
        public void Activate(float fuseDuration = DefaultFuseDuration)
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsClientOnly)
                return;

            if (_ownerVehicle == null)
                _ownerVehicle = GetComponent<PlayerVehicleScript>();
            if (_ownerVehicle == null) return;

            int holderId = _ownerVehicle.playerNum;
            EnsureRunner();

            // If this player already carries an active bomb tag, refresh its fuse instead of stacking duplicate visuals
            for (int i = 0; i < ActiveBombs.Count; i++)
            {
                if (ActiveBombs[i].HolderId == holderId)
                {
                    ActiveBombs[i].TotalDuration = Mathf.Max(2f, fuseDuration);
                    ActiveBombs[i].TimeRemaining = ActiveBombs[i].TotalDuration;
                    ActiveBombs[i].PassCooldown = 0f;
                    ActiveBombs[i].LastBeepSecond = -1;
                    if (ActiveBombs[i].Visual == null)
                        ActiveBombs[i].Visual = HotPotatoBombVisual.Create();
                    PurgeStrayVisualsOnCar(_ownerVehicle.transform, ActiveBombs[i].Visual);
                    ActiveBombs[i].Visual.AttachToCar(_ownerVehicle.transform);
                    PlayBeepSfx(1.1f);
                    return;
                }
            }

            PurgeStrayVisualsOnCar(_ownerVehicle.transform, null);
            HotPotatoBombVisual visual = HotPotatoBombVisual.Create();
            visual.AttachToCar(_ownerVehicle.transform);

            var tag = new ActiveBombTag
            {
                HolderId = holderId,
                TotalDuration = Mathf.Max(2f, fuseDuration),
                TimeRemaining = Mathf.Max(2f, fuseDuration),
                PassCooldown = 0f,
                LastBeepSecond = -1,
                Visual = visual
            };
            ActiveBombs.Add(tag);

            PlayBeepSfx(1.15f);
            if (GameModeConfig.IsDerbyArena)
            {
                DerbyArenaManager.SpawnDerbySparkBurst(
                    _ownerVehicle.transform.position + Vector3.up * 2.2f,
                    CartoonUITheme.SunGold,
                    CartoonUITheme.HotOrange,
                    18,
                    10f);
            }
        }

        public static bool IsPlayerHoldingBomb(int playerId)
        {
            for (int i = 0; i < ActiveBombs.Count; i++)
            {
                if (ActiveBombs[i].HolderId == playerId)
                    return true;
            }
            return false;
        }

        public static int GetFirstActiveBombHolderId()
        {
            return ActiveBombs.Count > 0 ? ActiveBombs[0].HolderId : -1;
        }

        /// <summary>
        /// F-187 / F-224: Transfers any active bomb held by a player slot cleanly to a SCRAP enemy,
        /// purging any duplicate tags or stray bomb visuals from the player's car.
        /// </summary>
        public static bool TryTakeBombFrom(int playerSlot)
        {
            bool tookAny = false;
            for (int i = ActiveBombs.Count - 1; i >= 0; i--)
            {
                if (ActiveBombs[i].HolderId == playerSlot)
                {
                    DestroyTagVisual(ActiveBombs[i]);
                    ActiveBombs.RemoveAt(i);
                    tookAny = true;
                }
            }
            if (tookAny)
            {
                PlayersManager pm = FindPlayersManager();
                Transform car = pm != null ? GetActiveCarTransform(pm, playerSlot) : null;
                if (car != null) PurgeStrayVisualsOnCar(car, null);
            }
            return tookAny;
        }

        /// <summary>
        /// Transfers an active bomb tag cleanly from holder to rival when two cars collide.
        /// F-224: Never passes onto a car already holding a bomb, never double-swaps in one contact,
        /// and purges any stray HotPotatoBombVisual left on the old holder so bombs NEVER duplicate!
        /// </summary>
        public static bool NotifyCarCollision(int playerA, int playerB)
        {
            if (GameModeConfig.IsScrapMode) return false;
            if (playerA == playerB || ActiveBombs.Count == 0) return false;

            PlayersManager pm = FindPlayersManager();
            if (pm == null) return false;

            bool aHolds = IsPlayerHoldingBomb(playerA);
            bool bHolds = IsPlayerHoldingBomb(playerB);
            // If BOTH cars already carry a bomb, don't swap/stack them (which looks like duplication!)
            if (aHolds == bHolds) return false;

            int fromHolder = aHolds ? playerA : playerB;
            int toHolder = aHolds ? playerB : playerA;
            Transform oldCar = GetActiveCarTransform(pm, fromHolder);
            Transform targetCar = GetActiveCarTransform(pm, toHolder);
            if (targetCar == null) return false;

            bool passed = false;
            for (int i = ActiveBombs.Count - 1; i >= 0; i--)
            {
                ActiveBombTag tag = ActiveBombs[i];
                if (tag.HolderId != fromHolder) continue;
                if (tag.PassCooldown > 0f) continue;

                if (!passed)
                {
                    tag.HolderId = toHolder;
                    tag.PassCooldown = DefaultPassCooldown;
                    if (tag.Visual == null)
                        tag.Visual = HotPotatoBombVisual.Create();
                    PurgeStrayVisualsOnCar(targetCar, tag.Visual);
                    tag.Visual.AttachToCar(targetCar);
                    if (oldCar != null) PurgeStrayVisualsOnCar(oldCar, null);

                    PlayBeepSfx(1.45f);
                    if (GameModeConfig.IsDerbyArena)
                    {
                        DerbyArenaManager.TriggerCameraShake(0.45f, 0.16f);
                        DerbyArenaManager.SpawnDerbySparkBurst(
                            targetCar.position + Vector3.up * 1.4f,
                            CartoonUITheme.SunGold,
                            CartoonUITheme.HotCrimson,
                            20,
                            12f);
                    }
                    passed = true;
                }
                else
                {
                    // Defensive dedupe: destroy any redundant second tag on the same holder!
                    DestroyTagVisual(tag);
                    ActiveBombs.RemoveAt(i);
                }
            }

            return passed;
        }

        private static void PurgeStrayVisualsOnCar(Transform carTransform, HotPotatoBombVisual keepVisual)
        {
            if (carTransform == null) return;
            HotPotatoBombVisual[] visuals = carTransform.GetComponentsInChildren<HotPotatoBombVisual>(true);
            for (int i = 0; i < visuals.Length; i++)
            {
                if (visuals[i] != null && visuals[i] != keepVisual)
                {
                    visuals[i].Detach();
                    Destroy(visuals[i].gameObject);
                }
            }
        }

        public static void TickActiveBombs(float dt)
        {
            if (ActiveBombs.Count == 0 || dt <= 0f) return;

            PlayersManager pm = FindPlayersManager();
            if (pm == null)
            {
                ClearAllActiveBombs();
                return;
            }

            int activeLimit = pm.players != null ? pm.players.Length : 0;

            for (int i = ActiveBombs.Count - 1; i >= 0; i--)
            {
                ActiveBombTag tag = ActiveBombs[i];
                Transform holderCar = GetActiveCarTransform(pm, tag.HolderId);
                if (holderCar == null)
                {
                    DestroyTagVisual(tag);
                    ActiveBombs.RemoveAt(i);
                    continue;
                }

                if (tag.PassCooldown > 0f)
                    tag.PassCooldown = Mathf.Max(0f, tag.PassCooldown - dt);

                // Safety proximity pass check so tight bumper touches never miss a pass (disabled in SCRAP co-op!)
                if (!GameModeConfig.IsScrapMode && tag.PassCooldown <= 0f)
                {
                    for (int otherId = 0; otherId < activeLimit; otherId++)
                    {
                        if (otherId == tag.HolderId) continue;
                        Transform otherCar = GetActiveCarTransform(pm, otherId);
                        if (otherCar == null) continue;
                        if (Vector3.Distance(holderCar.position, otherCar.position) <= ContactPassRadius)
                        {
                            NotifyCarCollision(tag.HolderId, otherId);
                            holderCar = GetActiveCarTransform(pm, tag.HolderId);
                            break;
                        }
                    }
                }

                tag.TimeRemaining -= dt;

                int sec = Mathf.CeilToInt(tag.TimeRemaining);
                if (sec <= 3 && sec > 0 && sec != tag.LastBeepSecond)
                {
                    tag.LastBeepSecond = sec;
                    PlayBeepSfx(1.1f + (4 - sec) * 0.2f);
                }

                if (tag.Visual != null)
                {
                    if (holderCar != null && !tag.Visual.transform.IsChildOf(holderCar))
                        tag.Visual.AttachToCar(holderCar);
                    tag.Visual.UpdateState(Mathf.Max(0f, tag.TimeRemaining), tag.TotalDuration, tag.PassCooldown);
                }

                if (tag.TimeRemaining <= 0f)
                {
                    DetonateTag(pm, tag);
                    DestroyTagVisual(tag);
                    ActiveBombs.RemoveAt(i);
                }
            }
        }

        private static void DetonateTag(PlayersManager pm, ActiveBombTag tag)
        {
            Transform victim = GetActiveCarTransform(pm, tag.HolderId);
            if (victim == null) return;

            HotPotatoBombVisual.SpawnExplosionBurst(victim.position);
            PlayExplosionSfx();

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.BroadcastItemEvent(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.HotPotatoBombDetonate,
                    CasterSlot = (byte)Mathf.Clamp(tag.HolderId, 0, 3),
                    Origin = victim.position,
                    Seed = 0
                });
            }

            PlayerVehicleScript pv = victim.GetComponent<PlayerVehicleScript>();
            VehicleTriggerAndCollisionEvents events = victim.GetComponent<VehicleTriggerAndCollisionEvents>();
            Rigidbody rb = pv != null ? pv.vehicleRB : victim.GetComponent<Rigidbody>();

            if (GameModeConfig.IsDerbyArena)
            {
                // Massive Derby Smash blast sending the bomb holder sky-high & outward toward the rim!
                Vector3 outward = victim.position;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.25f) outward = victim.forward;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
                outward.Normalize();

                if (rb != null && !rb.isKinematic)
                {
                    // F-027: Amplified Derby explosion throw force!
                    rb.velocity = new Vector3(outward.x * 34f, 15.5f, outward.z * 34f);
                    rb.angularVelocity += new Vector3(0f, 12f, 0f);
                }
                if (pv != null)
                    pv.ApplyDerbyKnockbackStun(0.60f);

                DerbyArenaManager.TriggerCameraShake(1.3f, 0.35f);
                DerbyArenaManager.SpawnDerbySparkBurst(
                    victim.position + Vector3.up * 1.1f,
                    CartoonUITheme.HotCrimson,
                    CartoonUITheme.SunGold,
                    40,
                    20f);
            }
            else
            {
                if (rb != null && !rb.isKinematic)
                    rb.velocity = new Vector3(rb.velocity.x * 0.4f, 16f, rb.velocity.z * 0.4f);
            }

            // Deduct 1 life in Deathmatch (or drop Crown in Crown Rush / deal 40 HP in SCRAP where infiniteLifes is enabled)
            if (GameModeConfig.IsScrapMode)
            {
                MotorBrawl.Scrap.ScrapItemBridge.NotifyPlayerHotPotatoSelfDetonated(tag.HolderId);
            }
            else if (events != null && events.infiniteLifes)
            {
                if (CrownRushManager.Instance != null)
                    CrownRushManager.Instance.NotifyPlayerRespawnedFromFall(tag.HolderId);
            }
            else if (pv != null)
            {
                pv.lifes = Mathf.Max(0, pv.lifes - 1);
                GameObject hudObj = GameObject.Find("HUD");
                if (hudObj != null)
                {
                    PlayersHUDManager hudMgr = hudObj.GetComponentInChildren<PlayersHUDManager>();
                    PlayersHUD ph = hudMgr != null ? hudMgr.GetPlayerHUD(tag.HolderId) : null;
                    if (ph != null)
                        ph.UpdateLifes(pv.lifes);
                }

                if (pv.lifes <= 0)
                {
                    GameObject slotRoot = victim.parent != null ? victim.parent.gameObject : victim.gameObject;
                    slotRoot.SetActive(false);
                    VehicleTriggerAndCollisionEvents.NotifyExternalElimination(tag.HolderId);
                }
            }
        }

        public static void ClearAllActiveBombs()
        {
            for (int i = 0; i < ActiveBombs.Count; i++)
                DestroyTagVisual(ActiveBombs[i]);
            ActiveBombs.Clear();
            ClearClientMirrorBomb();
        }

        private static void DestroyTagVisual(ActiveBombTag tag)
        {
            if (tag != null && tag.Visual != null)
            {
                tag.Visual.Detach();
                Destroy(tag.Visual.gameObject);
                tag.Visual = null;
            }
        }

        private static void EnsureRunner()
        {
            EnsureSceneCleanupHook();
            if (_runner != null) return;
            GameObject go = new GameObject("HotPotatoBombItemRunner");
            _runner = go.AddComponent<HotPotatoBombTagRunner>();
        }

        private static PlayersManager FindPlayersManager()
        {
            if (_cachedPm != null && _cachedPm.gameObject.activeInHierarchy)
                return _cachedPm;
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            _cachedPm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            return _cachedPm;
        }

        private static Transform GetActiveCarTransform(PlayersManager pm, int slotId)
        {
            if (pm == null || pm.players == null || slotId < 0 || slotId >= pm.players.Length)
                return null;
            Transform t = pm.GetPlayer(slotId);
            if (t == null || !t.gameObject.activeInHierarchy) return null;
            return t;
        }

        private static void PlayBeepSfx(float pitch)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", pitch);
        }

        /// <summary>
        /// F-110: Plays a loud unmistakable bomb explosion SFX (fixes legacy bug where Hit_SFX had a null AudioClip!).
        /// </summary>
        private static void PlayExplosionSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 0.92f);
        }

        private sealed class HotPotatoBombTagRunner : MonoBehaviour
        {
            private void Update()
            {
                TickActiveBombs(Time.deltaTime);
            }

            private void OnDestroy()
            {
                ClearAllActiveBombs();
                if (_runner == this) _runner = null;
            }
        }
    }
}
