using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Online;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187 (M4): Host-authoritative online synchronization bridge for FERRALLA / SCRAP (2-4 players).
    /// - Host broadcasts 80B ScrapStatePacket (10 Hz Unreliable + Reliable on phase change), <=426B
    ///   ScrapEnemySnapshotPacket (20 Hz Unreliable), and 13B ScrapEventPacket (Reliable), and validates
    ///   6B ScrapCommandPackets by sender clientId + sequence deduplication.
    /// - Client mirrors Reactor, enemies (generation-aware teleport vs smooth lerp, hide after 2 missed snapshots),
    ///   pickups, HUD, Shop, Vote, Boss/Objective bars, and Frenzy OST without mutating state locally until Host confirms.
    /// </summary>
    public sealed class ScrapNetSync : MonoBehaviour
    {
        private const float StateBroadcastInterval = 0.10f; // 10 Hz
        private const float EnemyBroadcastInterval = 0.05f; // 20 Hz

        private ScrapGameManager _mgr;
        private OnlineMultiplayerManager _net;
        private readonly ScrapCommandValidator _cmdValidator = new ScrapCommandValidator();

        // Reusable zero-GC Host packets
        private readonly ScrapStatePacket _hostStatePkt = new ScrapStatePacket();
        private readonly ScrapEnemySnapshotPacket _hostEnemyPkt = new ScrapEnemySnapshotPacket();
        private uint _hostStateSeq;
        private uint _hostEnemySeq;
        private ushort _hostEventSeq;
        private float _stateTimer;
        private float _enemyTimer;

        // Client mirror tracking (zero allocations per tick)
        private uint _clientLastStateSeq;
        private uint _clientLastEnemySeq;
        private ushort _clientCmdSeq;
        private ScrapPhase _clientMirroredPhase = ScrapPhase.Boot;
        private bool _clientFrenzyActive;
        private readonly ScrapUpgradeLedger _clientLedger = new ScrapUpgradeLedger();
        private readonly int[] _clientVoteOptionBits = { 0, 1, 2 };
        private readonly ScrapHud.PlayerHudSnapshot[] _clientHudBuf = new ScrapHud.PlayerHudSnapshot[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapShopUI.PlayerShopView[] _clientShopViews = new ScrapShopUI.PlayerShopView[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapVoteUI.PlayerVoteView[] _clientVoteViews = new ScrapVoteUI.PlayerVoteView[ScrapMatchEngine.MaxPlayers];
        private readonly ushort[] _clientLastPlayerHp = new ushort[ScrapMatchEngine.MaxPlayers];
        private ushort _clientLastMutatorBits = ushort.MaxValue;

        // Per-pool-slot Client enemy interpolation state
        private readonly bool[] _mirrorActive = new bool[ScrapCatalog.EnemyPoolCapacity];
        private readonly byte[] _mirrorGen = new byte[ScrapCatalog.EnemyPoolCapacity];
        private readonly byte[] _mirrorMissCount = new byte[ScrapCatalog.EnemyPoolCapacity];
        private readonly Vector3[] _mirrorTargetPos = new Vector3[ScrapCatalog.EnemyPoolCapacity];
        private readonly Quaternion[] _mirrorTargetRot = new Quaternion[ScrapCatalog.EnemyPoolCapacity];
        private readonly Vector3[] _mirrorTargetVel = new Vector3[ScrapCatalog.EnemyPoolCapacity];
        private readonly bool[] _seenThisSnap = new bool[ScrapCatalog.EnemyPoolCapacity];

        public bool IsHostAuthority => _net != null && _net.IsHost;
        public bool IsClientMirror => _net != null && _net.IsClientOnly;
        public ScrapPhase ClientMirroredPhase => _clientMirroredPhase;
        public ushort ClientLastReactorHp { get; private set; }
        public int ClientLocalSlot => _net != null ? _net.LocalSlotIndex : 0;

        public void Initialize(ScrapGameManager mgr, OnlineMultiplayerManager net)
        {
            _mgr = mgr;
            _net = net;
            _cmdValidator.Reset();

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                _clientShopViews[i] = new ScrapShopUI.PlayerShopView
                {
                    Upgrades = new ScrapShopUI.UpgradeSlotView[ScrapUpgradeLedger.UpgradeCount]
                };
            }

            if (_net == null) return;

            if (_net.IsHost)
            {
                _mgr.NetworkClientMirror = false;
                _net.OnScrapCommandReceived += HandleHostCommandReceived;
                _net.OnHostClientArenaReady += HandleHostClientArenaReady;
                _net.OnHostSlotHandedToCpu += HandleHostSlotHandedToCpu;
            }
            else if (_net.IsClientOnly)
            {
                _mgr.NetworkClientMirror = true;
                _net.OnScrapStateReceived += ApplyClientStatePacket;
                _net.OnScrapEnemiesReceived += ApplyClientEnemySnapshot;
                _net.OnScrapEventReceived += ApplyClientEventPacket;

                // Drain any packets that arrived while this Client was finishing scene load!
                var pendingEvents = _net.DrainPendingClientScrapEvents();
                for (int i = 0; i < pendingEvents.Count; i++)
                    ApplyClientEventPacket(pendingEvents[i]);
                ScrapStatePacket pendingState = _net.ConsumePendingClientScrapState();
                if (pendingState != null)
                    ApplyClientStatePacket(pendingState);
            }
        }

        private void OnDestroy()
        {
            if (_net != null)
            {
                _net.OnScrapCommandReceived -= HandleHostCommandReceived;
                _net.OnHostClientArenaReady -= HandleHostClientArenaReady;
                _net.OnHostSlotHandedToCpu -= HandleHostSlotHandedToCpu;
                _net.OnScrapStateReceived -= ApplyClientStatePacket;
                _net.OnScrapEnemiesReceived -= ApplyClientEnemySnapshot;
                _net.OnScrapEventReceived -= ApplyClientEventPacket;
            }
        }

        private void Update()
        {
            if (_mgr == null) return;

            if (IsHostAuthority)
            {
                float dt = Time.unscaledDeltaTime;
                _stateTimer -= dt;
                if (_stateTimer <= 0f)
                {
                    _stateTimer = StateBroadcastInterval;
                    BroadcastHostState(reliable: false);
                }

                _enemyTimer -= dt;
                if (_enemyTimer <= 0f)
                {
                    _enemyTimer = EnemyBroadcastInterval;
                    BroadcastHostEnemies();
                }
            }
            else if (_mgr.NetworkClientMirror && _mgr.EnemyPool != null)
            {
                // Smoothly interpolate mirrored pooled enemies on Client without sliding across pool reuse
                float dt = Time.deltaTime;
                for (int i = 0; i < ScrapCatalog.EnemyPoolCapacity; i++)
                {
                    if (!_mirrorActive[i]) continue;
                    ScrapEnemyUnit u = _mgr.EnemyPool.GetUnitByPoolIndex(i);
                    if (u == null || !u.IsActive) continue;

                    _mirrorTargetPos[i] += _mirrorTargetVel[i] * Mathf.Min(dt, 0.05f);
                    u.transform.position = Vector3.Lerp(u.transform.position, _mirrorTargetPos[i], Mathf.Clamp01(dt * 18f));
                    u.transform.rotation = Quaternion.Slerp(u.transform.rotation, _mirrorTargetRot[i], Mathf.Clamp01(dt * 20f));
                }
            }
        }

        // =========================================================================
        // HOST AUTHORITATIVE BROADCASTS & COMMAND EXECUTION
        // =========================================================================

        public void BroadcastHostState(bool reliable)
        {
            if (!IsHostAuthority || _mgr == null || _mgr.Engine == null) return;
            BuildHostStatePacket(_hostStatePkt);
            _net.BroadcastScrapState(_hostStatePkt, reliable);
        }

        public void BroadcastHostEvent(ScrapNetEventType type, byte argA, byte argB, ushort value, Vector3 worldPos)
        {
            if (!IsHostAuthority) return;
            var ev = new ScrapEventPacket
            {
                EventType = type,
                ArgA = argA,
                ArgB = argB,
                Value = value,
                Sequence = ++_hostEventSeq
            };
            ev.SetPosition(worldPos);
            _net.BroadcastScrapEvent(ev);
        }

        public void BroadcastVoteOpened(int opt0, int opt1, int opt2)
        {
            if (!IsHostAuthority) return;
            BroadcastHostEvent(
                ScrapNetEventType.VoteOpened,
                (byte)Mathf.Clamp(opt0, 0, 255),
                (byte)Mathf.Clamp(opt1, 0, 255),
                (ushort)Mathf.Clamp(opt2, 0, 255),
                Vector3.zero);
        }

        public ScrapStatePacket BuildHostStatePacket(ScrapStatePacket target)
        {
            ScrapMatchEngine eng = _mgr.Engine;
            target.Sequence = ++_hostStateSeq;
            target.Phase = eng.Phase;
            target.Wave = (byte)Mathf.Clamp(eng.Wave, 1, 255);
            target.Objective = eng.CurrentObjective;
            target.Difficulty = eng.Difficulty;
            // F-269 (#17): Carry final TotalKills & TotalScrapEarned inside ObjectiveProgressA/B during
            // Victory/Defeat (unused on result screen) so ScrapStatePacket stays exactly 80 bytes!
            if (eng.Phase == ScrapPhase.Victory || eng.Phase == ScrapPhase.Defeat)
            {
                target.ObjectiveProgressA = (ushort)Mathf.Clamp(eng.TotalKills, 0, ushort.MaxValue);
                target.ObjectiveProgressB = (ushort)Mathf.Clamp(eng.TotalScrapEarned, 0, ushort.MaxValue);
            }
            else
            {
                target.ObjectiveProgressA = eng.ObjectiveState.GetNetworkProgressA();
                target.ObjectiveProgressB = eng.ObjectiveState.GetNetworkProgressB();
            }
            target.PhaseTimeTenths = (ushort)Mathf.Clamp(Mathf.RoundToInt(eng.GetPhaseRemainingSeconds() * 10f), 0, ushort.MaxValue);
            target.ReactorHp = (ushort)Mathf.Clamp(Mathf.CeilToInt(eng.ReactorHp), 0, ushort.MaxValue);
            target.ReactorMaxHp = (ushort)Mathf.Clamp(Mathf.CeilToInt(eng.ReactorMaxHp), 1, ushort.MaxValue);
            target.Rage = (byte)Mathf.Clamp(Mathf.RoundToInt(eng.RageMeter.Rage), 0, 100);
            target.FrenzyTimeTenths = (byte)Mathf.Clamp(Mathf.RoundToInt(eng.RageMeter.FrenzyRemainingSec * 10f), 0, 255);
            target.RetriesRemaining = eng.RetriesRemaining < 0 ? (byte)255 : (byte)Mathf.Clamp(eng.RetriesRemaining, 0, 254);
            target.VoteOptionsLeft = (byte)eng.Mutators.RemainingUnchosenPlayerMutators();
            target.MutatorBits = eng.Mutators.ActiveBits;

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                ScrapPlayerState st = eng.GetPlayerState(i);
                bool isCpu = _mgr.IsSlotCpu(i);
                bool turboActive = _mgr.IsSlotTurboActive(i);
                byte stateBits = 0;
                if (st.Active) stateBits |= 1 << 0;
                if (st.IsDowned) stateBits |= 1 << 1;
                if (isCpu) stateBits |= 1 << 2;
                if (turboActive) stateBits |= 1 << 3;

                int vote = eng.Mutators.GetPlayerVote(i);
                byte rvBits = (byte)((st.Ready ? 1 : 0) | (((vote + 1) & 0x7) << 1));

                target.Players[i] = new ScrapPlayerNetState
                {
                    Hp = (ushort)Mathf.Clamp(Mathf.CeilToInt(st.Hp), 0, ushort.MaxValue),
                    MaxHp = (ushort)Mathf.Clamp(Mathf.CeilToInt(st.MaxHp), 1, ushort.MaxValue),
                    Scrap = (ushort)Mathf.Clamp(st.Scrap, 0, ushort.MaxValue),
                    StateBits = stateBits,
                    ReviveProgressByte = (byte)Mathf.Clamp(Mathf.RoundToInt((st.ReviveProgressSec / ScrapCatalog.ReviveDurationSec) * 255f), 0, 255),
                    AutoRespawnTenths = (byte)Mathf.Clamp(Mathf.RoundToInt(st.AutoRespawnRemaining * 10f), 0, 255),
                    ReadyVoteBits = rvBits,
                    PackedUpgrades = eng.Upgrades.PackLevelsForNetwork(i)
                };
            }
            return target;
        }

        private void BroadcastHostEnemies()
        {
            if (!IsHostAuthority || _mgr == null || _mgr.Engine == null || _mgr.EnemyPool == null) return;
            var active = _mgr.EnemyPool.ActiveUnits;
            int count = Mathf.Min(active.Count, ScrapEnemySnapshotPacket.MaxEnemies);

            _hostEnemyPkt.Sequence = ++_hostEnemySeq;
            _hostEnemyPkt.HostTimeMs = (uint)(Time.unscaledTime * 1000f);
            _hostEnemyPkt.Wave = (byte)Mathf.Clamp(_mgr.Engine.Wave, 1, 255);
            _hostEnemyPkt.Count = (byte)count;

            for (int i = 0; i < count; i++)
            {
                ScrapEnemyUnit u = active[i];
                if (u == null || !u.IsActive) continue;
                ScrapEnemyNetFlags flags = ScrapEnemyNetFlags.None;
                if (u.StunTimer > 0f || (u.Kind == ScrapEnemyKind.Rammer && u.RammerPhase == ScrapRammerPhase.Stunned))
                    flags |= ScrapEnemyNetFlags.Stunned;
                if (u.transform.position.y > 1.5f) flags |= ScrapEnemyNetFlags.Airborne;
                if (u.Kind == ScrapEnemyKind.Rammer && u.RammerPhase == ScrapRammerPhase.Telegraph)
                    flags |= ScrapEnemyNetFlags.Telegraphing;
                if (u.IsGuardianShielded) flags |= ScrapEnemyNetFlags.Shielded;
                if (u.OilTimer > 0f) flags |= ScrapEnemyNetFlags.Slipping;
                if (u.PaintTimer > 0f) flags |= ScrapEnemyNetFlags.Painted;
                if (u.Kind == ScrapEnemyKind.Mechanic && u.MechanicHealSuppressTimer <= 0f)
                    flags |= ScrapEnemyNetFlags.Healing;
                if (u.IsThreateningReactor) flags |= ScrapEnemyNetFlags.AttackingReactor;

                Vector3 pos = u.transform.position;
                Vector3 vel = u.Rb != null ? u.Rb.velocity : u.CachedVelocity;
                byte hpByte = u.MaxHp > 0.01f ? (byte)Mathf.Clamp(Mathf.RoundToInt((u.Hp / u.MaxHp) * 255f), 0, 255) : (byte)255;

                _hostEnemyPkt.Enemies[i] = new ScrapEnemyNetEntry
                {
                    PoolIndex = (byte)Mathf.Clamp(u.PoolIndex, 0, ScrapEnemySnapshotPacket.MaxEnemies - 1),
                    Kind = u.Kind,
                    Generation = (byte)(u.Generation & 0x0F),
                    Flags = flags,
                    Xcm = ScrapEnemyNetEntry.QuantizeCm(pos.x),
                    Ycm = ScrapEnemyNetEntry.QuantizeCm(pos.y),
                    Zcm = ScrapEnemyNetEntry.QuantizeCm(pos.z),
                    YawByte = ScrapEnemyNetEntry.QuantizeYaw(u.transform.eulerAngles.y),
                    HpFractionByte = hpByte,
                    VelXQuarter = ScrapEnemyNetEntry.QuantizeQuarterSpeed(vel.x),
                    VelZQuarter = ScrapEnemyNetEntry.QuantizeQuarterSpeed(vel.z)
                };
            }

            _net.BroadcastScrapEnemies(_hostEnemyPkt);
        }

        private void HandleHostClientArenaReady(ulong clientId)
        {
            if (!IsHostAuthority || _mgr == null || _mgr.Engine == null) return;
            BuildHostStatePacket(_hostStatePkt);
            _net.SendScrapStateToClient(clientId, _hostStatePkt);

            if (_mgr.Engine.Phase == ScrapPhase.Vote)
            {
                var ev = new ScrapEventPacket
                {
                    EventType = ScrapNetEventType.VoteOpened,
                    ArgA = (byte)Mathf.Clamp(_mgr.Engine.Mutators.GetVoteOption(0), 0, 255),
                    ArgB = (byte)Mathf.Clamp(_mgr.Engine.Mutators.GetVoteOption(1), 0, 255),
                    Value = (ushort)Mathf.Clamp(_mgr.Engine.Mutators.GetVoteOption(2), 0, 255),
                    Sequence = ++_hostEventSeq
                };
                _net.SendScrapEventToClient(clientId, ev);
            }
        }

        private void HandleHostSlotHandedToCpu(int slotIndex)
        {
            if (!IsHostAuthority || _mgr == null || _mgr.Engine == null) return;
            // Section 4.4 #5: Wallet stays with slot, slot auto-shops & counts as ready so Shop/Vote never stalls!
            _mgr.HandleDisconnectedSlotBecameCpu(slotIndex);
            BroadcastHostState(reliable: true);
        }

        public bool HandleHostCommandForTesting(int verifiedSenderSlot, ScrapCommandPacket cmd)
        {
            return ProcessHostCommand(verifiedSenderSlot, cmd);
        }

        private void HandleHostCommandReceived(int verifiedSenderSlot, ScrapCommandPacket cmd)
        {
            ProcessHostCommand(verifiedSenderSlot, cmd);
        }

        private bool ProcessHostCommand(int verifiedSenderSlot, ScrapCommandPacket cmd)
        {
            if (_mgr == null || _mgr.Engine == null) return false;
            if (!_cmdValidator.TryAcceptCommand(verifiedSenderSlot, cmd)) return false;

            bool changed = false;
            switch (cmd.CommandType)
            {
                case ScrapCommandType.Buy:
                    if (cmd.Argument < ScrapUpgradeLedger.UpgradeCount)
                        changed = _mgr.ExecuteHostShopBuy(verifiedSenderSlot, (ScrapUpgrade)cmd.Argument);
                    break;
                case ScrapCommandType.Refund:
                    if (cmd.Argument < ScrapUpgradeLedger.UpgradeCount)
                        changed = _mgr.ExecuteHostShopRefund(verifiedSenderSlot, (ScrapUpgrade)cmd.Argument);
                    break;
                case ScrapCommandType.RefundAll:
                    changed = _mgr.ExecuteHostShopRefundAll(verifiedSenderSlot);
                    break;
                case ScrapCommandType.RepairReactor:
                    changed = _mgr.ExecuteHostShopRepair(verifiedSenderSlot);
                    break;
                case ScrapCommandType.HealCar:
                    changed = _mgr.ExecuteHostShopHealCar(verifiedSenderSlot);
                    break;
                case ScrapCommandType.Ready:
                    _mgr.ExecuteHostShopToggleReady(verifiedSenderSlot);
                    changed = true;
                    break;
                case ScrapCommandType.Vote:
                    if (cmd.Argument < ScrapMutatorState.VoteOptionCount)
                    {
                        _mgr.ExecuteHostCastVote(verifiedSenderSlot, cmd.Argument);
                        changed = true;
                    }
                    break;
            }

            if (changed && IsHostAuthority)
                BroadcastHostState(reliable: true);
            return changed;
        }

        // =========================================================================
        // CLIENT COMMAND SENDERS (WAIT STRICTLY FOR HOST CONFIRMATION!)
        // =========================================================================

        public void SendClientCommand(ScrapCommandType type, byte argument = 0, ushort amount = 0)
        {
            if (!IsClientMirror || _net == null) return;
            var cmd = new ScrapCommandPacket
            {
                CommandType = type,
                Argument = argument,
                Amount = amount,
                Sequence = ++_clientCmdSeq
            };
            _net.SendScrapCommand(cmd);
        }

        // =========================================================================
        // CLIENT MIRROR RECEIVERS (PUBLIC FOR PLAYMODE VERIFICATION TOO!)
        // =========================================================================

        public void ApplyClientStatePacket(ScrapStatePacket pkt)
        {
            if (_mgr == null || pkt == null) return;
            if (pkt.Sequence != 0 && pkt.Sequence < _clientLastStateSeq) return;
            _clientLastStateSeq = pkt.Sequence;
            ClientLastReactorHp = pkt.ReactorHp;

            bool phaseChanged = pkt.Phase != _clientMirroredPhase;
            _clientMirroredPhase = pkt.Phase;

            // 1. Reactor visual
            if (_mgr.Reactor != null && pkt.ReactorMaxHp > 0)
                _mgr.Reactor.SetHealthRatio(pkt.ReactorHp / (float)pkt.ReactorMaxHp);

            // 2. Frenzy & Rage FX + Frenzy OST switch
            bool nextFrenzy = pkt.FrenzyTimeTenths > 0;
            if (nextFrenzy != _clientFrenzyActive)
            {
                _clientFrenzyActive = nextFrenzy;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_OST(nextFrenzy ? "ScrapFrenzy_OST" : "InGameMusic_OST");
            }

            bool showCombatOverlays = pkt.Phase != ScrapPhase.Shop && pkt.Phase != ScrapPhase.Vote
                && pkt.Phase != ScrapPhase.Victory && pkt.Phase != ScrapPhase.Defeat;

            if (_mgr.ComboFrenzyFX != null)
            {
                _mgr.ComboFrenzyFX.SetVisible(showCombatOverlays);
                _mgr.ComboFrenzyFX.RefreshRage(pkt.Rage, nextFrenzy, pkt.FrenzyTimeTenths * 0.1f);
            }

            // 3. Unpack upgrades & player HUD / Shop / Vote snapshots
            int activeCount = 0;
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                ScrapPlayerNetState np = pkt.Players[i];
                bool active = (np.StateBits & (1 << 0)) != 0;
                bool downed = (np.StateBits & (1 << 1)) != 0;
                bool isCpu = (np.StateBits & (1 << 2)) != 0;
                bool ready = (np.ReadyVoteBits & 1) != 0;
                int vote = ((np.ReadyVoteBits >> 1) & 0x7) - 1;
                if (active) activeCount++;

                _clientLedger.UnpackLevelsFromNetwork(i, np.PackedUpgrades);
                Color accent = CartoonUITheme.GetPlayerAccentColor(i);
                string label = isCpu ? $"CPU {i + 1}" : $"P{i + 1}";

                if (active && pkt.Phase == ScrapPhase.Combat && _clientLastPlayerHp[i] > np.Hp && (_clientLastPlayerHp[i] - np.Hp) >= 1)
                    _mgr.TriggerPlayerHurtFeedback(i, _clientLastPlayerHp[i] - np.Hp, isLocalHuman: !isCpu && i == ClientLocalSlot);
                _clientLastPlayerHp[i] = active ? np.Hp : (ushort)0;

                _clientHudBuf[i] = new ScrapHud.PlayerHudSnapshot
                {
                    Active = active,
                    IsCpu = isCpu,
                    Label = label,
                    AccentColor = accent,
                    Hp = np.Hp,
                    MaxHp = Mathf.Max(1, np.MaxHp),
                    Scrap = np.Scrap,
                    IsDowned = downed,
                    ReviveProgress01 = np.ReviveProgressByte / 255f,
                    AutoRespawnRemaining = np.AutoRespawnTenths * 0.1f,
                    TurboCooldown01 = nextFrenzy ? 1f : 0.8f,
                    WorldPos = _mgr.GetPlayerWorldPosSafe(i)
                };

                var upgSlots = _clientShopViews[i].Upgrades;
                for (int u = 0; u < ScrapUpgradeLedger.UpgradeCount; u++)
                {
                    var upg = (ScrapUpgrade)u;
                    ScrapUpgradeDef def = ScrapUpgradeLedger.GetDef(upg);
                    upgSlots[u] = new ScrapShopUI.UpgradeSlotView
                    {
                        Upgrade = upg,
                        Level = _clientLedger.GetLevel(i, upg),
                        MaxLevel = def.MaxLevel,
                        NextCost = _clientLedger.GetNextLevelCost(i, upg),
                        CanRefund = pkt.Phase == ScrapPhase.Shop && _clientLedger.GetLevel(i, upg) > 0,
                        EffectLabel = _clientLedger.FormatEffectLabel(i, upg)
                    };
                }
                _clientShopViews[i].Active = active;
                _clientShopViews[i].IsCpu = isCpu;
                _clientShopViews[i].Label = label;
                _clientShopViews[i].AccentColor = accent;
                _clientShopViews[i].Scrap = np.Scrap;
                _clientShopViews[i].Hp = np.Hp;
                _clientShopViews[i].MaxHp = Mathf.Max(1, np.MaxHp);
                _clientShopViews[i].Ready = ready;

                _clientVoteViews[i] = new ScrapVoteUI.PlayerVoteView
                {
                    Active = active,
                    IsCpu = isCpu,
                    Label = label,
                    AccentColor = accent,
                    ChosenOption = vote
                };
            }

            // 4. Refresh HUD, ObjectiveActors & BossHud
            _mgr.ClientMutatorBits = pkt.MutatorBits;
            int displayTotal = pkt.Difficulty == ScrapDifficulty.Endless ? 0 : ScrapWaveTable.CurrentTotalWaves;
            int retries = pkt.RetriesRemaining == 255 ? -1 : pkt.RetriesRemaining;

            if (_mgr.Hud != null)
            {
                bool showHud = pkt.Phase != ScrapPhase.Shop && pkt.Phase != ScrapPhase.Vote;
                if (_mgr.Hud.gameObject.activeSelf != showHud) _mgr.Hud.gameObject.SetActive(showHud);
                if (showHud)
                {
                    _mgr.Hud.Refresh(
                        pkt.Phase, pkt.Wave, displayTotal, pkt.Objective,
                        pkt.ReactorHp, pkt.ReactorMaxHp,
                        _mgr.EnemyPool != null ? _mgr.EnemyPool.ActiveCount : 0,
                        pkt.PhaseTimeTenths * 0.1f, retries, _clientHudBuf);
                }
            }

            if (_mgr.ObjectiveActors != null)
            {
                _mgr.ObjectiveActors.SetActiveObjective(pkt.Objective, pkt.Phase == ScrapPhase.Combat);
                if (pkt.Phase == ScrapPhase.Combat && pkt.Objective == ScrapObjective.Territory)
                    _mgr.ObjectiveActors.UpdateTerritoryVisuals(pkt.ObjectiveProgressB, Time.time);

                var cPos = new Vector3[ScrapMatchEngine.MaxPlayers];
                var cDown = new bool[ScrapMatchEngine.MaxPlayers];
                var cProg = new float[ScrapMatchEngine.MaxPlayers];
                for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
                {
                    cPos[i] = _clientHudBuf[i].WorldPos;
                    cDown[i] = _clientHudBuf[i].Active && _clientHudBuf[i].IsDowned;
                    cProg[i] = _clientHudBuf[i].ReviveProgress01;
                }
                Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
                _mgr.ObjectiveActors.UpdateDownedRescueRings(cPos, cDown, cProg, arenaCenter, Time.time, pkt.Phase == ScrapPhase.Combat);
            }

            if (_mgr.BossHud != null)
            {
                _mgr.BossHud.SetVisible(showCombatOverlays);
                if (pkt.MutatorBits != _clientLastMutatorBits)
                {
                    _clientLastMutatorBits = pkt.MutatorBits;
                    var keys = new List<string>(8);
                    var fallbacks = new List<string>(8);
                    var adverse = new List<bool>(8);
                    for (int b = 0; b < ScrapMutatorState.TotalMutatorCount; b++)
                    {
                        if ((pkt.MutatorBits & (1 << b)) == 0) continue;
                        ScrapMutatorDef d = ScrapMutatorState.GetDef(b);
                        keys.Add(d.NameKey); fallbacks.Add(d.NameFallback); adverse.Add(d.IsAdverse);
                    }
                    _mgr.BossHud.SetActiveMutators(keys.ToArray(), fallbacks.ToArray(), adverse.ToArray());
                }
            }

            // 5. Phase-driven Vote / Shop / Victory / Defeat modals on Client
            if (pkt.Phase == ScrapPhase.Vote && _mgr.VoteUI != null)
            {
                if (!_mgr.VoteUI.IsOpen)
                {
                    var opts = new ScrapVoteUI.MutatorOptionView[ScrapMutatorState.VoteOptionCount];
                    for (int o = 0; o < opts.Length; o++)
                    {
                        ScrapMutatorDef def = ScrapMutatorState.GetDef(_clientVoteOptionBits[o]);
                        opts[o] = new ScrapVoteUI.MutatorOptionView
                        {
                            MutatorBit = _clientVoteOptionBits[o],
                            NameKey = def.NameKey, GainKey = def.GainKey, CostKey = def.CostKey,
                            NameFallback = def.NameFallback, GainFallback = def.GainFallback, CostFallback = def.CostFallback
                        };
                    }
                    _mgr.VoteUI.Open(pkt.Wave, opts, pkt.PhaseTimeTenths * 0.1f, _clientVoteViews, _mgr.GetPlayerInputsArray());
                }
                else
                {
                    _mgr.VoteUI.Refresh(pkt.PhaseTimeTenths * 0.1f, _clientVoteViews);
                }
            }
            else if (_mgr.VoteUI != null && _mgr.VoteUI.IsOpen)
            {
                _mgr.VoteUI.Close();
            }

            if (pkt.Phase == ScrapPhase.Shop && _mgr.ShopUI != null)
            {
                if (!_mgr.ShopUI.IsOpen)
                {
                    int nextWave = pkt.Wave + 1;
                    ScrapWaveSpec nextSpec = ScrapWaveTable.GetWaveSpec(nextWave);
                    var preview = new ScrapShopUI.WavePreviewEntry[nextSpec.Groups.Length];
                    for (int g = 0; g < nextSpec.Groups.Length; g++)
                        preview[g] = new ScrapShopUI.WavePreviewEntry { Kind = nextSpec.Groups[g].Kind, Count = nextSpec.Groups[g].Count };

                    int effectiveRepairHp = Mathf.RoundToInt(
                        ScrapUpgradeLedger.ReactorRepairHp * ScrapMutatorState.ComputeModifiersFromBits(pkt.MutatorBits).ReactorRepairMult);
                    _mgr.ShopUI.Open(nextWave, displayTotal, nextSpec.Objective, preview,
                        pkt.PhaseTimeTenths * 0.1f, pkt.ReactorHp, pkt.ReactorMaxHp, _clientShopViews, _mgr.GetPlayerInputsArray(), effectiveRepairHp);
                }
                else
                {
                    _mgr.ShopUI.Refresh(pkt.PhaseTimeTenths * 0.1f, pkt.ReactorHp, pkt.ReactorMaxHp, _clientShopViews);
                }
            }
            else if (_mgr.ShopUI != null && _mgr.ShopUI.IsOpen)
            {
                _mgr.ShopUI.Close();
            }

            if (phaseChanged && (pkt.Phase == ScrapPhase.Victory || pkt.Phase == ScrapPhase.Defeat))
            {
                bool won = pkt.Phase == ScrapPhase.Victory;
                int totalKills = pkt.ObjectiveProgressA;
                int totalScrapEarned = pkt.ObjectiveProgressB;
                if (_mgr.ResultUI != null)
                {
                    float ratio = pkt.ReactorMaxHp > 0 ? pkt.ReactorHp / (float)pkt.ReactorMaxHp : 0f;
                    string defeatKey = pkt.ReactorHp == 0 ? "scrap.defeat.reactor_destroyed" : "scrap.defeat.team_wiped";
                    _mgr.ResultUI.Show(
                        won,
                        won ? "scrap.victory.subtitle" : defeatKey,
                        pkt.Wave, displayTotal, totalKills, totalScrapEarned, ratio, canRetryWave: false, retriesRemaining: retries);
                }
                // F-269 (#17): Award Online Client Career XP, Coins, Mastery & Post-Match Progression banner!
                MotorBrawl.Engagement.MatchEngagementTracker.RecordClientScrapOutcome(won, pkt.Wave, totalKills);
            }
            else if (phaseChanged && pkt.Phase != ScrapPhase.Victory && pkt.Phase != ScrapPhase.Defeat && _mgr.ResultUI != null && _mgr.ResultUI.IsOpen)
            {
                _mgr.ResultUI.Hide();
            }
        }

        public void ApplyClientEnemySnapshot(ScrapEnemySnapshotPacket snap)
        {
            if (_mgr == null || _mgr.EnemyPool == null || snap == null) return;
            if (snap.Sequence != 0 && snap.Sequence < _clientLastEnemySeq) return;
            _clientLastEnemySeq = snap.Sequence;

            Array.Clear(_seenThisSnap, 0, _seenThisSnap.Length);
            int count = Mathf.Min(snap.Count, ScrapEnemySnapshotPacket.MaxEnemies);

            for (int i = 0; i < count; i++)
            {
                ScrapEnemyNetEntry e = snap.Enemies[i];
                int idx = Mathf.Clamp(e.PoolIndex, 0, ScrapCatalog.EnemyPoolCapacity - 1);
                _seenThisSnap[idx] = true;
                _mirrorMissCount[idx] = 0;

                Vector3 pos = e.GetPosition();
                Quaternion rot = e.GetRotation();
                Vector3 vel = e.GetVelocity();

                bool generationChanged = !_mirrorActive[idx] || _mirrorGen[idx] != e.Generation;
                if (generationChanged)
                {
                    // Section 4.3: When generation changes (pool slot reused!), TELEPORT cleanly with ZERO slide!
                    ScrapEnemyUnit u = _mgr.EnemyPool.ActivateClientMirrorSlot(idx, e.Kind, e.Generation, pos, rot);
                    if (u != null)
                    {
                        u.transform.position = pos;
                        u.transform.rotation = rot;
                    }
                    _mirrorActive[idx] = true;
                    _mirrorGen[idx] = e.Generation;
                }

                _mirrorTargetPos[idx] = pos;
                _mirrorTargetRot[idx] = rot;
                _mirrorTargetVel[idx] = vel;

                ScrapEnemyUnit unit = _mgr.EnemyPool.GetUnitByPoolIndex(idx);
                if (unit != null && unit.IsActive)
                {
                    unit.SetTelegraphVisible((e.Flags & ScrapEnemyNetFlags.Telegraphing) != 0, rot * Vector3.forward);
                    unit.IsGuardianShielded = (e.Flags & ScrapEnemyNetFlags.Shielded) != 0;
                }
            }

            // Section 4.3: Hide any enemy missing from 2 snapshots in a row!
            for (int idx = 0; idx < ScrapCatalog.EnemyPoolCapacity; idx++)
            {
                if (!_mirrorActive[idx] || _seenThisSnap[idx]) continue;
                _mirrorMissCount[idx]++;
                if (_mirrorMissCount[idx] >= 2)
                {
                    _mirrorActive[idx] = false;
                    _mirrorMissCount[idx] = 0;
                    ScrapEnemyUnit u = _mgr.EnemyPool.GetUnitByPoolIndex(idx);
                    if (u != null && u.IsActive)
                        _mgr.EnemyPool.Despawn(u);
                }
            }
        }

        public void ApplyClientEventPacket(ScrapEventPacket ev)
        {
            if (_mgr == null) return;
            Vector3 pos = ev.GetPosition();
            switch (ev.EventType)
            {
                case ScrapNetEventType.EnemyDied:
                    if (_mgr.FxPool != null) _mgr.FxPool.PlayEnemyExplosion(pos, ev.ArgA == (byte)ScrapEnemyKind.Tank ? 1.5f : 1.0f);
                    break;
                case ScrapNetEventType.Explosion:
                    if (_mgr.FxPool != null) _mgr.FxPool.PlayKamikazeBlast(pos);
                    DerbyArenaManager.TriggerCameraShake(0.95f, 0.25f);
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 1.1f);
                    break;
                case ScrapNetEventType.Combo:
                    if (_mgr.ComboFrenzyFX != null) _mgr.ComboFrenzyFX.ShowCombo((ScrapCombo)ev.ArgA);
                    break;
                case ScrapNetEventType.FrenzyStarted:
                    if (_mgr.Hud != null) _mgr.Hud.ShowBanner(LocalizationManager.Get("scrap.frenzy", "FRENZY!"), CartoonUITheme.SunGold, 2.2f);
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Boost_SFX", 1.35f);
                    break;
                case ScrapNetEventType.VoteOpened:
                    _clientVoteOptionBits[0] = Mathf.Clamp(ev.ArgA, 0, ScrapMutatorState.PlayerMutatorCount - 1);
                    _clientVoteOptionBits[1] = Mathf.Clamp(ev.ArgB, 0, ScrapMutatorState.PlayerMutatorCount - 1);
                    _clientVoteOptionBits[2] = Mathf.Clamp(ev.Value, 0, ScrapMutatorState.PlayerMutatorCount - 1);
                    break;
                case ScrapNetEventType.BossPhase:
                    if (_mgr.Hud != null)
                    {
                        string key = ev.ArgA == 3 ? "scrap.boss.phase3" : "scrap.boss.phase2";
                        string fb = ev.ArgA == 3 ? "PHASE 3: MELTDOWN" : "PHASE 2: EXPOSED";
                        _mgr.Hud.ShowBanner(LocalizationManager.Get(key, fb), CartoonUITheme.HotCrimson, 2.4f);
                    }
                    DerbyArenaManager.TriggerCameraShake(1.0f, 0.30f);
                    break;
                case ScrapNetEventType.PlayerRevived:
                    if (_mgr.FxPool != null) _mgr.FxPool.PlayRepairPulse(pos);
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.4f);
                    break;
            }
        }
    }
}
