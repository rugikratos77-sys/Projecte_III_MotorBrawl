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

        private PlayerVehicleScript _ownerVehicle;

        public static int ActiveBombCount => ActiveBombs.Count;

        private void Awake()
        {
            _ownerVehicle = GetComponent<PlayerVehicleScript>();
        }

        /// <summary>
        /// Activates the Hot Potato Bomb item: spawns a ticking bomb tag directly onto the activating player's car.
        /// </summary>
        public void Activate(float fuseDuration = DefaultFuseDuration)
        {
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
                    ActiveBombs[i].Visual?.AttachToCar(_ownerVehicle.transform);
                    PlayBeepSfx(1.1f);
                    return;
                }
            }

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
            if (DerbyArenaManager.IsDerbyActive)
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
        /// Transfers any active bomb tag held by playerA to playerB (or vice-versa) when two cars collide.
        /// </summary>
        public static bool NotifyCarCollision(int playerA, int playerB)
        {
            if (playerA == playerB || ActiveBombs.Count == 0) return false;

            PlayersManager pm = FindPlayersManager();
            if (pm == null) return false;

            bool anyPassed = false;
            for (int i = 0; i < ActiveBombs.Count; i++)
            {
                ActiveBombTag tag = ActiveBombs[i];
                if (tag.PassCooldown > 0f) continue;

                int newHolder = -1;
                if (tag.HolderId == playerA) newHolder = playerB;
                else if (tag.HolderId == playerB) newHolder = playerA;
                if (newHolder < 0) continue;

                Transform targetCar = GetActiveCarTransform(pm, newHolder);
                if (targetCar == null) continue;

                tag.HolderId = newHolder;
                tag.PassCooldown = DefaultPassCooldown;
                if (tag.Visual != null)
                    tag.Visual.AttachToCar(targetCar);

                PlayBeepSfx(1.45f);
                if (DerbyArenaManager.IsDerbyActive)
                {
                    DerbyArenaManager.TriggerCameraShake(0.45f, 0.16f);
                    DerbyArenaManager.SpawnDerbySparkBurst(
                        targetCar.position + Vector3.up * 1.4f,
                        CartoonUITheme.SunGold,
                        CartoonUITheme.HotCrimson,
                        20,
                        12f);
                }
                anyPassed = true;
            }

            return anyPassed;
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

            int activeLimit = pm.players != null ? Mathf.Min(pm.numOfPlayers, pm.players.Length) : 0;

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

                // Safety proximity pass check so tight bumper touches never miss a pass
                if (tag.PassCooldown <= 0f)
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
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Hit_SFX", 0.72f);

            PlayerVehicleScript pv = victim.GetComponent<PlayerVehicleScript>();
            VehicleTriggerAndCollisionEvents events = victim.GetComponent<VehicleTriggerAndCollisionEvents>();
            Rigidbody rb = pv != null ? pv.vehicleRB : victim.GetComponent<Rigidbody>();

            if (DerbyArenaManager.IsDerbyActive)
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

            // Deduct 1 life in Deathmatch (or drop Crown in Crown Rush where infiniteLifes is enabled)
            if (events != null && events.infiniteLifes)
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
            if (_runner != null) return;
            GameObject go = new GameObject("HotPotatoBombItemRunner");
            _runner = go.AddComponent<HotPotatoBombTagRunner>();
        }

        private static PlayersManager FindPlayersManager()
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            return pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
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
                AudioManager.Instance.Play_SFX("Click_SFX", pitch);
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
