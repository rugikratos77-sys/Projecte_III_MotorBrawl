using System;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.CrownRush;
using MotorBrawl.HotPotato;
using MotorBrawl.Modifiers;
using UnityEngine;

namespace MotorBrawl.Online
{
    /// <summary>
    /// Host-authoritative in-arena multiplayer synchronization bridge.
    /// - Host simulates ALL gameplay (procedural road tiles, camera progression, physics, items,
    ///   Deathmatch lives, Hot Potato, Crown Rush, and Victory) and streams exact tiles reliably +
    ///   30 Hz authoritative OnlineWorldSnapshots to all Clients.
    /// - Clients ONLY send local input controls to Host and mirror everything sent by Host:
    ///   identical procedural tiles, locked camera Target, smooth interpolated cars + visual wheels,
    ///   car paint colors, 3D hats, ghost immunity, HUD lives & item icons, Hot Potato, Crown Rush,
    ///   and Victory podium.
    /// </summary>
    public class OnlineMatchSync : MonoBehaviour
    {
        // F-041: 60 Hz authoritative snapshots & client inputs for smooth, responsive online play
        private const float SyncInterval = 1f / 60f;
        private const float MaxExtrapolationSeconds = 0.085f;
        private const float PosSmoothSpeed = 26f;
        private const float RotSmoothSpeed = 28f;
        private const float CamSmoothSpeed = 22f;

        private OnlineMultiplayerManager _net;
        private PlayersManager _playersManager;
        private PlayersHUDManager _hudManager;
        private RoundManager _roundManager;
        private Transform _cameraTarget;
        private GenerateNewTile _roadGenerator;

        private Material _ghostMaterial;
        private readonly byte[] _appliedColorIdx = { 255, 255, 255, 255 };
        private readonly sbyte[] _appliedBlinkState = { -1, -1, -1, -1 };
        private readonly byte[] _appliedModType = { 255, 255, 255, 255 };
        private readonly bool[] _clientStartBoostRevving = new bool[4];
        private readonly float[] _wheelSpinAngles = new float[4];

        // Cached per-slot components to eliminate per-snapshot GetComponent/Renderer traversal GC & stutter
        private readonly Transform[] _cachedCarTransforms = new Transform[4];
        private readonly Rigidbody[] _cachedCarRbs = new Rigidbody[4];
        private readonly PlayerVehicleScript[] _cachedVehicles = new PlayerVehicleScript[4];
        private readonly RandomModifierGet[] _cachedModGets = new RandomModifierGet[4];
        private readonly CarHatAttachment[] _cachedHats = new CarHatAttachment[4];
        private readonly VehicleTriggerAndCollisionEvents[] _cachedEvents = new VehicleTriggerAndCollisionEvents[4];
        private readonly PlayerInputs[] _cachedPlayerInputs = new PlayerInputs[4];
        private readonly IA[] _cachedIAs = new IA[4];
        private readonly MotorBrawl.Player.RoadStartBoostFeedback[] _cachedStartBoostFeedbacks = new MotorBrawl.Player.RoadStartBoostFeedback[4];
        private readonly byte[] _cachedHostColorIdx = { 255, 255, 255, 255 };
        private readonly uint[] _lastRemoteInputSeq = new uint[4];
        private readonly OnlineWorldSnapshot _reusableHostSnapshot = new OnlineWorldSnapshot();

        private float _syncTimer;
        private float _hostColorRefreshTimer;
        private float _clientReadyRetryTimer;
        private float _missingHudLookupTimer;
        private float _missingCamLookupTimer;
        private uint _tickCounter;
        private uint _inputSeq;
        private OnlineWorldSnapshot _latestSnapshot;
        private float _snapshotReceivedTime;
        private Vector3 _cameraTargetVelocity;
        private bool _hasPrevCameraSample;
        private Vector3 _prevCameraTargetPos;
        private float _prevCameraSampleTime;
        private byte _lastSentButtonsMask;
        private byte _latchedShootDir;
        private int _latchedShootSendsRemaining;
        private bool _clientConfigured;
        private bool _receivedFirstSnapshot;
        private readonly System.Collections.Generic.List<OnlineWorldObjectPacket> _deferredDerbyPackets = new System.Collections.Generic.List<OnlineWorldObjectPacket>();

        private void Start()
        {
            _net = OnlineMultiplayerManager.Instance;
            if (_net == null || !_net.IsOnlineSessionActive)
            {
                enabled = false;
                return;
            }

            // Never let TutorialWindow freeze Time.timeScale = 0.000001 on Host or Client during an online match!
            // F-269 (#13): Preserve Creative Build Phase deferral instead of dismissing & firing 3-2-1-GO over the builder!
            Time.timeScale = 1f;
            TutorialWindow tut = FindObjectOfType<TutorialWindow>(true);
            if (tut != null)
            {
                if (GameModeConfig.IsBuilderArena || GameModeConfig.IsCustomRaceMap)
                    tut.DeferForCreativeBuildPhase();
                else
                    tut.DismissNow();
            }

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();

            GameObject hudObj = GameObject.Find("HUD");
            if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();

            GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (camObj != null) _cameraTarget = camObj.transform;

            _roadGenerator = FindObjectOfType<GenerateNewTile>();
            _roundManager = FindObjectOfType<RoundManager>();

            _net.OnRemoteInputReceived += HandleRemoteInput;
            _net.OnWorldSnapshotReceived += HandleWorldSnapshot;
            _net.OnItemEventReceived += HandleItemEvent;
            _net.OnTileSpawnedReceived += HandleTileSpawned;
            _net.OnWorldObjectReceived += HandleWorldObject;

            if (_net.IsClientOnly)
            {
                ConfigureClientMirrorMode();
                DrainQueuedHostTiles();
                DrainQueuedHostWorldObjects();
                _net.SendClientArenaReady();
                _clientReadyRetryTimer = 0.35f;
            }
        }

        private void OnDestroy()
        {
            if (_net != null)
            {
                _net.OnRemoteInputReceived -= HandleRemoteInput;
                _net.OnWorldSnapshotReceived -= HandleWorldSnapshot;
                _net.OnItemEventReceived -= HandleItemEvent;
                _net.OnTileSpawnedReceived -= HandleTileSpawned;
                _net.OnWorldObjectReceived -= HandleWorldObject;
            }
            HotPotatoBombModifier.ClearClientMirrorBomb();
        }

        private byte ResolveCarColorIndex(Transform carTransform)
        {
            return (byte)OnlineCarColorUtility.ResolveCarColorIndex(carTransform);
        }

        private void ConfigureClientMirrorMode()
        {
            _clientConfigured = true;

            // Lock Client's Camera Target to Host's authoritative CameraTargetPos / CameraTargetRot!
            if (_cameraTarget != null)
            {
                CameraNavFollowScript nav = _cameraTarget.GetComponent<CameraNavFollowScript>();
                if (nav != null) nav.enabled = false;
            }

            // Disable local RoundManager win-detection on Client (Host sends RoundFinished + WinnerId)
            if (_roundManager != null)
                _roundManager.enabled = false;

            // Put mode managers into passive mirror mode (driven directly by Host snapshots!)
            HotPotatoManager hp = FindObjectOfType<HotPotatoManager>();
            if (hp != null) hp.NetworkClientMirror = true;

            CrownRushManager cr = FindObjectOfType<CrownRushManager>();
            if (cr != null) cr.NetworkClientMirror = true;

            if (_playersManager == null || _playersManager.players == null) return;

            for (int i = 0; i < Mathf.Min(OnlineLobbyState.MaxSlots, _playersManager.players.Length); i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;

                // Disable ALL local physics, driving, falls, and item activation on Client — Host is authoritative!
                // F-041: Also disable RigidbodyInterpolation on kinematic Client cars so PhysX's FixedUpdate
                // interpolator never overwrites smooth per-frame Transform interpolation (eliminates rubber-band jitter!).
                Rigidbody rb = p.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.useGravity = false;
                    rb.interpolation = RigidbodyInterpolation.None;
                }

                PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                if (v != null) v.enabled = false;

                IA ia = p.GetComponent<IA>();
                if (ia != null) ia.enabled = false;

                RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                if (rmg != null) rmg.enabled = false;

                VehicleTriggerAndCollisionEvents ev = p.GetComponent<VehicleTriggerAndCollisionEvents>();
                if (ev != null)
                {
                    if (_ghostMaterial == null)
                    {
                        var ghostField = typeof(VehicleTriggerAndCollisionEvents).GetField(
                            "ghostMat",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (ghostField != null)
                            _ghostMaterial = ghostField.GetValue(ev) as Material;
                    }
                    ev.infiniteLifes = true;
                    ev.enabled = false;
                }

                // Immediately apply synced LobbyState color & hat so frame 1 already matches Host
                if (_net != null && _net.LobbyState != null && i < _net.LobbyState.Slots.Length)
                {
                    var slot = _net.LobbyState.Slots[i];
                    ApplyCarMaterialState(i, p, (byte)OnlineCarColorUtility.WrapIndex(slot.ColorIndex), false);
                    CarHatAttachment hat = p.GetComponent<CarHatAttachment>();
                    if (hat == null) hat = p.gameObject.AddComponent<CarHatAttachment>();
                    if (hat.CurrentHat != slot.Hat)
                        hat.EquipHat(slot.Hat);
                }
            }
        }

        private void DrainQueuedHostTiles()
        {
            if (_net == null) return;
            if (_roadGenerator == null) _roadGenerator = FindObjectOfType<GenerateNewTile>();
            if (_roadGenerator == null) return;

            var pending = _net.DrainPendingClientTiles();
            for (int i = 0; i < pending.Count; i++)
                _roadGenerator.SpawnExactTileFromHost(pending[i]);
        }

        private void HandleTileSpawned(OnlineTileSpawnPacket pkt)
        {
            if (_net == null || !_net.IsClientOnly) return;
            if (_roadGenerator == null) _roadGenerator = FindObjectOfType<GenerateNewTile>();
            if (_roadGenerator != null)
                _roadGenerator.SpawnExactTileFromHost(pkt);
        }

        private void DrainQueuedHostWorldObjects()
        {
            if (_net == null) return;
            var pending = _net.DrainPendingClientWorldObjects();
            for (int i = 0; i < pending.Count; i++)
                ApplyWorldObjectPacket(pending[i]);
        }

        private void HandleWorldObject(OnlineWorldObjectPacket pkt)
        {
            if (_net == null || !_net.IsClientOnly) return;
            ApplyWorldObjectPacket(pkt);
        }

        public void ApplyWorldObjectPacket(OnlineWorldObjectPacket pkt)
        {
            if (pkt.Action == OnlineWorldObjectAction.RemoveRoadBoxAtPos)
            {
                BoxModifierScript[] boxes = FindObjectsOfType<BoxModifierScript>(false);
                BoxModifierScript closest = null;
                float bestDistSqr = 3.0f * 3.0f;
                for (int i = 0; i < boxes.Length; i++)
                {
                    BoxModifierScript b = boxes[i];
                    if (b == null || b.IsConsumed) continue;
                    float dSqr = (b.transform.position - pkt.Position).sqrMagnitude;
                    if (dSqr < bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        closest = b;
                    }
                }
                if (closest != null)
                    closest.TriggerNetworkPickup();
                return;
            }

            if (GameModeConfig.IsRaceMode)
            {
                var race = MotorBrawl.Race.RaceCircuitManager.Instance;
                if (race == null) race = FindObjectOfType<MotorBrawl.Race.RaceCircuitManager>();
                if (race != null)
                    race.ApplyNetworkWorldObject(pkt);
                else
                    _deferredDerbyPackets.Add(pkt);
                return;
            }

            var derby = MotorBrawl.Derby.DerbyArenaManager.Instance;
            if (derby == null) derby = FindObjectOfType<MotorBrawl.Derby.DerbyArenaManager>();
            if (derby != null)
            {
                derby.ApplyNetworkWorldObject(pkt);
            }
            else
            {
                _deferredDerbyPackets.Add(pkt);
            }
        }

        private void FlushDeferredDerbyPackets()
        {
            if (_deferredDerbyPackets.Count == 0) return;

            if (GameModeConfig.IsRaceMode)
            {
                var race = MotorBrawl.Race.RaceCircuitManager.Instance;
                if (race == null) race = FindObjectOfType<MotorBrawl.Race.RaceCircuitManager>();
                if (race == null) return;
                for (int i = 0; i < _deferredDerbyPackets.Count; i++)
                    race.ApplyNetworkWorldObject(_deferredDerbyPackets[i]);
                _deferredDerbyPackets.Clear();
                return;
            }

            var derby = MotorBrawl.Derby.DerbyArenaManager.Instance;
            if (derby == null) derby = FindObjectOfType<MotorBrawl.Derby.DerbyArenaManager>();
            if (derby == null) return;

            for (int i = 0; i < _deferredDerbyPackets.Count; i++)
                derby.ApplyNetworkWorldObject(_deferredDerbyPackets[i]);
            _deferredDerbyPackets.Clear();
        }

        private void Update()
        {
            if (_net == null || !_net.IsOnlineSessionActive)
                return;
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
                if (_playersManager == null) return;
            }

            // Always use unscaledDeltaTime so network sync never stalls if a local UI/effect touches timeScale!
            float dt = Time.unscaledDeltaTime;
            _syncTimer += dt;

            if (_net.IsHost)
            {
                FeedHostFallbackControlsIfNeeded();
                if (_syncTimer >= SyncInterval)
                {
                    _syncTimer = 0f;
                    BroadcastHostSnapshot();
                }
            }
            else if (_net.IsClientOnly)
            {
                if (!_clientConfigured)
                    ConfigureClientMirrorMode();

                FlushDeferredDerbyPackets();

                // Re-send ArenaReady briefly until Host's first snapshot confirms tile & world sync started
                if (!_receivedFirstSnapshot)
                {
                    _clientReadyRetryTimer -= dt;
                    if (_clientReadyRetryTimer <= 0f)
                    {
                        _clientReadyRetryTimer = 0.4f;
                        _net.SendClientArenaReady();
                    }
                }

                if (_syncTimer >= SyncInterval)
                {
                    _syncTimer = 0f;
                    SendClientControls(forceSend: true);
                }
                else
                {
                    // F-041: Send immediately on any button press/release or item trigger (zero input-timer wait!)
                    SendClientControls(forceSend: false);
                }

                InterpolateClientWorld(dt);
            }
        }

        private Transform GetPlayerSafe(int idx)
        {
            if (_playersManager == null || _playersManager.players == null) return null;
            if (idx < 0 || idx >= _playersManager.players.Length) return null;
            return _playersManager.GetPlayer(idx);
        }

        private void RefreshSlotCacheIfNeeded(int i, Transform p)
        {
            if (_cachedCarTransforms[i] == p) return;
            _cachedCarTransforms[i] = p;
            _cachedCarRbs[i] = p != null ? p.GetComponent<Rigidbody>() : null;
            _cachedVehicles[i] = p != null ? p.GetComponent<PlayerVehicleScript>() : null;
            _cachedModGets[i] = p != null ? p.GetComponent<RandomModifierGet>() : null;
            _cachedHats[i] = p != null ? p.GetComponent<CarHatAttachment>() : null;
            _cachedEvents[i] = p != null ? p.GetComponent<VehicleTriggerAndCollisionEvents>() : null;
            _cachedPlayerInputs[i] = p != null ? p.GetComponent<PlayerInputs>() : null;
            _cachedIAs[i] = p != null ? p.GetComponent<IA>() : null;
            _cachedStartBoostFeedbacks[i] = p != null ? p.GetComponent<MotorBrawl.Player.RoadStartBoostFeedback>() : null;
            _cachedHostColorIdx[i] = 255;
        }

        public OnlineWorldSnapshot BuildCurrentHostSnapshot()
        {
            OnlineWorldSnapshot snap = _reusableHostSnapshot;
            snap.Tick = ++_tickCounter;

            if (_cameraTarget != null)
            {
                snap.CameraTargetPos = _cameraTarget.position;
                snap.CameraTargetRot = _cameraTarget.rotation;
            }

            _hostColorRefreshTimer -= Time.unscaledDeltaTime;
            bool refreshColors = _hostColorRefreshTimer <= 0f;
            if (refreshColors) _hostColorRefreshTimer = 0.5f;

            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_playersManager != null)
            {
                for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                {
                    Transform p = GetPlayerSafe(i);
                    if (p == null)
                    {
                        snap.Cars[i] = default;
                        continue;
                    }
                    RefreshSlotCacheIfNeeded(i, p);

                    Rigidbody rb = _cachedCarRbs[i];
                    PlayerVehicleScript v = _cachedVehicles[i];
                    RandomModifierGet rmg = _cachedModGets[i];
                    CarHatAttachment hat = _cachedHats[i];
                    if (hat == null)
                    {
                        hat = p.GetComponent<CarHatAttachment>();
                        _cachedHats[i] = hat;
                    }
                    VehicleTriggerAndCollisionEvents ev = _cachedEvents[i];

                    if (refreshColors || _cachedHostColorIdx[i] == 255)
                        _cachedHostColorIdx[i] = ResolveCarColorIndex(p);

                    snap.Cars[i] = new OnlineCarState
                    {
                        Position = p.position,
                        Rotation = p.rotation,
                        Velocity = rb != null ? rb.velocity : Vector3.zero,
                        Lives = (byte)Mathf.Clamp(v != null ? v.lifes : 0, 0, 10),
                        Active = p.parent != null ? p.parent.gameObject.activeSelf : p.gameObject.activeSelf,
                        ModifierType = (byte)(rmg != null ? (int)rmg.currentModifier : (int)RandomModifierGet.ModifierTypes.NONE),
                        HatId = (byte)(hat != null ? (int)hat.CurrentHat : 0),
                        Immune = ev != null && ev.inmunity,
                        ColorIndex = _cachedHostColorIdx[i],
                        StartBoostState = v != null
                            ? OnlineCarState.PackStartBoost(v.IsStartBoostCountdownActive, v.StartBoost.Heat, v.StartBoost.IsRevving)
                            : (byte)0
                    };
                }
            }

            HotPotatoManager hp = HotPotatoManager.Instance;
            if (hp != null && hp.IsActive)
            {
                snap.HotPotatoActive = true;
                snap.BombHolderId = (sbyte)hp.CurrentHolderId;
                snap.BombTimeRemaining = hp.TimeRemaining;
                snap.PassCooldownRemaining = hp.PassCooldownRemaining;
            }
            else if (HotPotatoBombModifier.TryGetPrimaryBombState(out int itemBombHolder, out float itemBombTime, out float itemPassCd))
            {
                // F-043: Stream active Hot Potato Bomb item (holder, fuse timer & pass cooldown) live to all Clients!
                snap.HotPotatoActive = true;
                snap.BombHolderId = (sbyte)itemBombHolder;
                snap.BombTimeRemaining = itemBombTime;
                snap.PassCooldownRemaining = itemPassCd;
            }
            else
            {
                snap.HotPotatoActive = false;
                snap.BombHolderId = -1;
            }

            CrownRushManager cr = CrownRushManager.Instance;
            if (cr != null && cr.Engine != null)
            {
                snap.CrownRushActive = cr.IsActive;
                snap.CrownHolderId = (sbyte)cr.CurrentHolderId;
                snap.LooseCrownPos = cr.GetCrownWorldPosition();
                snap.CrownTimeRemaining = cr.Engine.TimeRemaining;
                snap.CrownIsOvertime = cr.Engine.IsOvertime;
                snap.CrownTargetScore = (ushort)Mathf.Clamp(cr.Engine.TargetScore, 1, 65000);
                for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                    snap.CrownScores[i] = (ushort)Mathf.Clamp(cr.Engine.GetScore(i), 0, 65000);
            }
            else
            {
                snap.CrownRushActive = false;
                snap.CrownHolderId = -1;
                if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
                {
                    MotorBrawl.Race.RaceCircuitManager.Instance.FillHostProgressSnapshot(snap.CrownScores);
                }
            }

            if (_roundManager != null)
            {
                snap.RoundFinished = _roundManager.roundFinished;
                snap.WinnerId = (sbyte)_roundManager.playerWinner;
            }

            return snap;
        }

        private void BroadcastHostSnapshot()
        {
            _net.BroadcastWorldSnapshot(BuildCurrentHostSnapshot());
        }

        private void FeedHostFallbackControlsIfNeeded()
        {
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            Transform p0 = GetPlayerSafe(0);
            if (p0 == null) return;
            RefreshSlotCacheIfNeeded(0, p0);
            PlayerInputs inputs = _cachedPlayerInputs[0];
            if (inputs == null || inputs.Inited()) return;

            IA ia = _cachedIAs[0];
            if (ia != null && !ia.parsecEnabled)
                ia.parsecEnabled = true;

            ReadLocalControls(out bool fwd, out bool back, out bool left, out bool right, out bool drift, out byte shootDir);
            inputs.parsecP.forward = fwd;
            inputs.parsecP.backward = back;
            inputs.parsecP.left = left;
            inputs.parsecP.right = right;
            inputs.parsecP.drift = drift;
            inputs.parsecP.upArrow = shootDir == 1;
            inputs.parsecP.downArrow = shootDir == 2;
            inputs.parsecP.leftArrow = shootDir == 3;
            inputs.parsecP.rightArrow = shootDir == 4;
        }

        private static void ReadLocalControls(out bool fwd, out bool back, out bool left, out bool right, out bool drift, out byte shootDir)
        {
            if (OnlineChatUI.IsTypingChat)
            {
                fwd = back = left = right = drift = false;
                shootDir = 0;
                return;
            }

            fwd = Input.GetKey(KeyCode.W);
            back = Input.GetKey(KeyCode.S);
            left = Input.GetKey(KeyCode.A);
            right = Input.GetKey(KeyCode.D);
            drift = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift);

            shootDir = 0;
            if (Input.GetKey(KeyCode.UpArrow)) shootDir = 1;
            else if (Input.GetKey(KeyCode.DownArrow)) shootDir = 2;
            else if (Input.GetKey(KeyCode.LeftArrow)) shootDir = 3;
            else if (Input.GetKey(KeyCode.RightArrow)) shootDir = 4;

            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var pad = pads[i];
                if (pad == null) continue;
                Vector2 stick = pad.leftStick.ReadValue();
                // F-234: Match official Tutorial gamepad controls strictly (RT=Gas, LT=Brake, LS=Steer, LB/RB=Drift,
                // Y/A/X/B fresh press = 4-way item shoot; never fire items from right-stick drift or buttonSouth gas!)
                if (pad.rightTrigger.ReadValue() > 0.30f) fwd = true;
                if (pad.leftTrigger.ReadValue() > 0.30f) back = true;
                if (stick.x < -0.30f) left = true;
                if (stick.x > 0.30f) right = true;
                if (pad.leftShoulder.isPressed || pad.rightShoulder.isPressed) drift = true;

                if (shootDir == 0 && !MotorBrawl.Visuals.SceneUIBeautifier.IsBlockingArenaModalOpen())
                {
                    if (pad.buttonNorth.wasPressedThisFrame) shootDir = 1;
                    else if (pad.buttonSouth.wasPressedThisFrame) shootDir = 2;
                    else if (pad.buttonWest.wasPressedThisFrame) shootDir = 3;
                    else if (pad.buttonEast.wasPressedThisFrame) shootDir = 4;
                }
            }
        }

        private void SendClientControls(bool forceSend)
        {
            if (_net.LocalSlotIndex < 0) return;

            ReadLocalControls(out bool fwd, out bool back, out bool left, out bool right, out bool drift, out byte shootDir);
            byte buttonsMask = OnlineInputPacket.PackButtons(fwd, back, left, right, drift);

            if (shootDir != 0)
            {
                _latchedShootDir = shootDir;
                _latchedShootSendsRemaining = 3;
            }

            byte sendShootDir = _latchedShootSendsRemaining > 0 ? _latchedShootDir : (byte)0;
            bool stateChanged = buttonsMask != _lastSentButtonsMask || shootDir != 0;
            if (!forceSend && !stateChanged)
                return;

            _lastSentButtonsMask = buttonsMask;
            if (_latchedShootSendsRemaining > 0)
            {
                _latchedShootSendsRemaining--;
                if (_latchedShootSendsRemaining == 0)
                    _latchedShootDir = 0;
            }

            var pkt = new OnlineInputPacket
            {
                SlotIndex = (byte)_net.LocalSlotIndex,
                ButtonsMask = buttonsMask,
                ShootDir = sendShootDir,
                Sequence = ++_inputSeq
            };
            _net.SendClientInput(pkt);
        }

        private void HandleRemoteInput(OnlineInputPacket pkt)
        {
            if (!_net.IsHost || _playersManager == null) return;
            if (pkt.SlotIndex == 0 || pkt.SlotIndex >= OnlineLobbyState.MaxSlots) return;

            // Drop out-of-order stale UDP input packets so delayed packets never revert fresher steering!
            if (pkt.Sequence != 0 && pkt.Sequence < _lastRemoteInputSeq[pkt.SlotIndex])
                return;
            _lastRemoteInputSeq[pkt.SlotIndex] = pkt.Sequence;

            Transform p = GetPlayerSafe(pkt.SlotIndex);
            if (p == null) return;
            RefreshSlotCacheIfNeeded(pkt.SlotIndex, p);

            PlayerInputs inputs = _cachedPlayerInputs[pkt.SlotIndex];
            if (inputs == null) return;

            inputs.parsecP.forward = pkt.Forward;
            inputs.parsecP.backward = pkt.Backward;
            inputs.parsecP.left = pkt.Left;
            inputs.parsecP.right = pkt.Right;
            inputs.parsecP.drift = pkt.Drift;
            inputs.parsecP.upArrow = pkt.ShootDir == 1;
            inputs.parsecP.downArrow = pkt.ShootDir == 2;
            inputs.parsecP.leftArrow = pkt.ShootDir == 3;
            inputs.parsecP.rightArrow = pkt.ShootDir == 4;
        }

        public void HandleWorldSnapshot(OnlineWorldSnapshot snap)
        {
            if (snap == null) return;
            if (_latestSnapshot != null && snap.Tick < _latestSnapshot.Tick) return;

            float now = Time.unscaledTime;
            if (_hasPrevCameraSample)
            {
                float dtSnap = now - _prevCameraSampleTime;
                if (dtSnap > 0.002f && dtSnap < 0.25f)
                {
                    Vector3 camDelta = snap.CameraTargetPos - _prevCameraTargetPos;
                    if (camDelta.sqrMagnitude < 144f)
                        _cameraTargetVelocity = Vector3.ClampMagnitude(camDelta / dtSnap, 45f);
                    else
                        _cameraTargetVelocity = Vector3.zero;
                }
                else
                {
                    _cameraTargetVelocity = Vector3.zero;
                }
            }
            _prevCameraTargetPos = snap.CameraTargetPos;
            _prevCameraSampleTime = now;
            _hasPrevCameraSample = true;

            _latestSnapshot = snap;
            _snapshotReceivedTime = now;
            _receivedFirstSnapshot = true;

            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_playersManager == null) return;

            if (_hudManager == null && _missingHudLookupTimer <= 0f)
            {
                _missingHudLookupTimer = 0.5f;
                GameObject hudObj = GameObject.Find("HUD");
                if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();
            }
            else if (_missingHudLookupTimer > 0f)
            {
                _missingHudLookupTimer -= Time.unscaledDeltaTime;
            }

            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                Transform p = GetPlayerSafe(i);
                if (p == null) continue;
                RefreshSlotCacheIfNeeded(i, p);

                OnlineCarState cs = snap.Cars[i];
                if (p.parent != null && p.parent.gameObject.activeSelf != cs.Active)
                    p.parent.gameObject.SetActive(cs.Active);

                PlayerVehicleScript v = _cachedVehicles[i];
                if (v != null) v.lifes = cs.Lives;

                // Mirror exact car color + ghost immunity material from Host
                ApplyCarMaterialState(i, p, cs.ColorIndex, cs.Immune);

                // Mirror HUD hearts AND held modifier icon from Host
                if (_hudManager != null)
                {
                    PlayersHUD pHud = _hudManager.GetPlayerHUD(i);
                    if (pHud != null)
                    {
                        pHud.UpdateLifes(cs.Lives);
                        if (_appliedModType[i] != cs.ModifierType)
                        {
                            _appliedModType[i] = cs.ModifierType;
                            if (cs.ModifierType < (byte)RandomModifierGet.ModifierTypes.COUNT)
                                pHud.SetModifierImage(cs.ModifierType);
                            else if (!pHud.IsRolling)
                                pHud.ClearModifiers();
                        }
                    }
                }

                // Mirror 3D cosmetic hat
                CarHatAttachment hat = _cachedHats[i];
                if (hat == null)
                {
                    hat = p.GetComponent<CarHatAttachment>();
                    if (hat == null) hat = p.gameObject.AddComponent<CarHatAttachment>();
                    _cachedHats[i] = hat;
                }
                if ((byte)hat.CurrentHat != cs.HatId)
                    hat.EquipHat((HatId)cs.HatId);

                // F-044: Mirror Road Mode 3-2-1 Mario-Kart countdown engine-heat gauge, rev smoke & bounce on Clients!
                MirrorClientStartBoostState(i, p, v, cs.StartBoostState);
            }

            // Mirror Hot Potato mode OR Hot Potato Bomb item directly from Host (F-043!)
            HotPotatoManager hp = HotPotatoManager.Instance;
            if (hp != null && GameModeConfig.IsHotPotato)
            {
                hp.ApplyNetworkSnapshot(snap.HotPotatoActive, snap.BombHolderId, snap.BombTimeRemaining, snap.PassCooldownRemaining);
            }
            else
            {
                HotPotatoBombModifier.ApplyNetworkBombSnapshot(
                    snap.HotPotatoActive, snap.BombHolderId, snap.BombTimeRemaining, snap.PassCooldownRemaining);
            }

            // Mirror Crown Rush HUD & 3D Golden Crown directly from Host (or Race Mode lap standings when Race is active!)
            CrownRushManager cr = CrownRushManager.Instance;
            if (cr != null)
            {
                cr.ApplyNetworkSnapshot(
                    snap.CrownRushActive,
                    snap.CrownHolderId,
                    snap.LooseCrownPos,
                    snap.CrownTimeRemaining,
                    snap.CrownIsOvertime,
                    snap.CrownTargetScore,
                    snap.CrownScores);
            }
            else if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive && !snap.CrownRushActive)
            {
                MotorBrawl.Race.RaceCircuitManager.Instance.ApplyNetworkProgressSnapshot(snap.CrownScores);
            }

            if (snap.RoundFinished && _roundManager != null && !_roundManager.roundFinished)
            {
                int winnerId = Mathf.Clamp(snap.WinnerId, 0, OnlineLobbyState.MaxSlots - 1);
                string headline = null;
                if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
                {
                    bool wonByLaps = MotorBrawl.Race.RaceCircuitManager.Instance.ProgressTracker.GetCompletedLaps(winnerId)
                        >= RaceCircuitEngine.TotalLaps;
                    headline = wonByLaps
                        ? $"PLAYER {winnerId + 1} WINS THE RACE!"
                        : $"PLAYER {winnerId + 1} WINS BY KO!";
                }
                else if (snap.CrownRushActive || GameModeConfig.IsCrownRush)
                {
                    headline = $"PLAYER {winnerId + 1} CROWNED CHAMPION!";
                }
                _roundManager.FinishRoundWithWinner(winnerId, headline);
            }
        }

        private void ApplyCarMaterialState(int slotIdx, Transform carTransform, byte colorIndex, bool immune)
        {
            if (carTransform == null) return;
            int wrapped = OnlineCarColorUtility.WrapIndex(colorIndex);
            bool blinkGhost = immune && _ghostMaterial != null && ((Mathf.FloorToInt(Time.unscaledTime * 14f) & 1) == 0);
            sbyte blinkFlag = blinkGhost ? (sbyte)1 : (sbyte)0;

            bool validSlot = slotIdx >= 0 && slotIdx < _appliedColorIdx.Length;
            bool colorChanged = !validSlot || _appliedColorIdx[slotIdx] != (byte)wrapped;
            bool blinkChanged = !validSlot || _appliedBlinkState[slotIdx] != blinkFlag;
            if (!colorChanged && !blinkChanged)
                return;

            if (validSlot)
            {
                _appliedColorIdx[slotIdx] = (byte)wrapped;
                _appliedBlinkState[slotIdx] = blinkFlag;
            }

            OnlineCarColorUtility.ApplyColorToCar(
                carTransform,
                wrapped,
                applyToonIfEnabled: true,
                blinkGhost: blinkGhost,
                ghostMaterial: _ghostMaterial);

            if (colorChanged)
            {
                if (_hudManager == null)
                {
                    GameObject hudObj = GameObject.Find("HUD");
                    if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();
                }
                if (_hudManager != null)
                {
                    PlayersHUD pHud = _hudManager.GetPlayerHUD(slotIdx);
                    if (pHud != null)
                        pHud.ApplyPlayerColor(OnlineCarColorUtility.GetSwatchColor(wrapped));
                }
            }
        }

        private void InterpolateClientWorld(float dt)
        {
            if (_latestSnapshot == null || _playersManager == null) return;

            // F-041: Velocity-extrapolated targets + frame-rate independent exponential smoothing
            // eliminates stop-start deceleration lag between Host snapshots on Clients!
            float age = Mathf.Clamp(Time.unscaledTime - _snapshotReceivedTime, 0f, MaxExtrapolationSeconds);
            float posAlpha = 1f - Mathf.Exp(-PosSmoothSpeed * Mathf.Max(0f, dt));
            float rotAlpha = 1f - Mathf.Exp(-RotSmoothSpeed * Mathf.Max(0f, dt));
            float camAlpha = 1f - Mathf.Exp(-CamSmoothSpeed * Mathf.Max(0f, dt));

            // 1. Lock Client's CameraObjective (Target) smoothly to Host's authoritative camera target!
            if (_cameraTarget == null)
            {
                _missingCamLookupTimer -= dt;
                if (_missingCamLookupTimer <= 0f)
                {
                    _missingCamLookupTimer = 0.5f;
                    GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
                    if (camObj != null) _cameraTarget = camObj.transform;
                }
            }
            if (_cameraTarget != null && _latestSnapshot.CameraTargetPos.sqrMagnitude > 0.0001f)
            {
                Vector3 camPredicted = _latestSnapshot.CameraTargetPos + _cameraTargetVelocity * age;
                Quaternion safeCamRot = OnlineLobbyState.SanitizeQuaternion(
                    _latestSnapshot.CameraTargetRot.x, _latestSnapshot.CameraTargetRot.y,
                    _latestSnapshot.CameraTargetRot.z, _latestSnapshot.CameraTargetRot.w);
                if (Vector3.Distance(_cameraTarget.position, camPredicted) > 12f)
                {
                    _cameraTarget.position = camPredicted;
                    _cameraTarget.rotation = safeCamRot;
                }
                else
                {
                    _cameraTarget.position = Vector3.Lerp(_cameraTarget.position, camPredicted, camAlpha);
                    _cameraTarget.rotation = Quaternion.Slerp(_cameraTarget.rotation, safeCamRot, camAlpha);
                }
            }

            // 2. Smoothly extrapolate & interpolate all 4 cars AND keep their sibling visual wheel rigs locked to the body!
            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                Transform p = GetPlayerSafe(i);
                if (p == null) continue;
                RefreshSlotCacheIfNeeded(i, p);
                OnlineCarState cs = _latestSnapshot.Cars[i];
                if (!cs.Active) continue;

                Vector3 predictedPos = cs.Position + cs.Velocity * age;
                Quaternion safeCarRot = OnlineLobbyState.SanitizeQuaternion(cs.Rotation.x, cs.Rotation.y, cs.Rotation.z, cs.Rotation.w);
                if (Vector3.Distance(p.position, predictedPos) > 10f)
                {
                    p.position = predictedPos;
                    p.rotation = safeCarRot;
                }
                else
                {
                    p.position = Vector3.Lerp(p.position, predictedPos, posAlpha);
                    p.rotation = Quaternion.Slerp(p.rotation, safeCarRot, rotAlpha);
                }

                // Sync sibling wheelsModels transform so wheels never get left behind on Client!
                Rigidbody rb = _cachedCarRbs[i];
                if (rb != null)
                {
                    if (!rb.isKinematic)
                    {
                        rb.isKinematic = true;
                        rb.useGravity = false;
                    }
                    if (rb.interpolation != RigidbodyInterpolation.None)
                        rb.interpolation = RigidbodyInterpolation.None;
                }
                if (p.parent != null && p.parent.childCount > 1)
                {
                    Transform wheelsModels = p.parent.GetChild(1);
                    wheelsModels.localPosition = p.localPosition;
                    wheelsModels.localRotation = p.localRotation;

                    float speed = new Vector2(cs.Velocity.x, cs.Velocity.z).magnitude;
                    if (speed > 0.25f && wheelsModels.childCount > 0)
                    {
                        _wheelSpinAngles[i] = (_wheelSpinAngles[i] + speed * dt * 110f) % 360f;
                        Transform wheelsRoot = wheelsModels.GetChild(0);
                        for (int w = 0; w < wheelsRoot.childCount; w++)
                        {
                            Transform wheel = wheelsRoot.GetChild(w);
                            wheel.localRotation = Quaternion.Euler(_wheelSpinAngles[i], 0f, 0f);
                        }
                    }
                }
            }
        }

        public void HandleItemEvent(OnlineItemEventPacket ev)
        {
            if (ev.EventType == OnlineItemEventType.HotPotatoBombDetonate)
            {
                HotPotatoBombModifier.PlayNetworkDetonationEffects(ev.Origin);
                return;
            }

            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_playersManager == null) return;
            if (ev.CasterSlot >= OnlineLobbyState.MaxSlots) return;
            Transform caster = GetPlayerSafe(ev.CasterSlot);
            if (caster == null) return;

            switch (ev.EventType)
            {
                case OnlineItemEventType.Shockwave:
                {
                    var sw = caster.GetComponent<ShockwaveModifier>();
                    if (sw == null) sw = caster.gameObject.AddComponent<ShockwaveModifier>();
                    sw.Activate();
                    break;
                }
                case OnlineItemEventType.GravityChaos:
                {
                    var gc = caster.GetComponent<GravityChaosModifier>();
                    if (gc == null) gc = caster.gameObject.AddComponent<GravityChaosModifier>();
                    // F-141: Spawn singularity at Host's exact ev.Origin with empty local physics targets on Client
                    // so Client renders the exact Black Hole visual/audio without fighting kinematic car sync!
                    gc.ActivateNetworkMirror(ev.Origin, ev.Seed);
                    break;
                }
                case OnlineItemEventType.Plunger:
                {
                    PlayerThrowPlunger plunger = caster.GetComponent<PlayerThrowPlunger>();
                    if (plunger != null)
                    {
                        plunger.hasPlunger = true;
                        plunger.Activate(ev.Origin.sqrMagnitude > 0.001f ? ev.Origin : caster.forward);
                    }
                    break;
                }
                case OnlineItemEventType.Spatula:
                {
                    Spatula spatula = caster.GetComponent<Spatula>();
                    if (spatula != null)
                        spatula.ActivateSpatula(Quaternion.Euler(90, 180, 0), true);
                    break;
                }
                case OnlineItemEventType.OilGun:
                {
                    PlayerOilGun oilGun = caster.GetComponent<PlayerOilGun>();
                    if (oilGun != null)
                    {
                        oilGun.hasOilGun = true;
                        if (ev.Seed != 0 && ev.Origin.sqrMagnitude > 0.001f)
                            oilGun.ActivateInDirection(ev.Origin);
                        else
                            oilGun.Activate();
                    }
                    break;
                }
                case OnlineItemEventType.PaintGun:
                {
                    PlayerPaintGun paintGun = caster.GetComponent<PlayerPaintGun>();
                    if (paintGun != null)
                    {
                        paintGun.hasPaintGun = true;
                        if (ev.Seed == 0 && ev.Origin.sqrMagnitude > 0.001f)
                            paintGun.ActivateInWorldDirection(ev.Origin);
                        else if (ev.Seed == 2)
                            paintGun.Activate(Quaternion.Euler(0, 0, 0));
                        else if (ev.Seed == 3)
                            paintGun.Activate(Quaternion.Euler(0, 90, 0));
                        else if (ev.Seed == 4)
                            paintGun.Activate(Quaternion.Euler(0, -90, 0));
                        else
                            paintGun.Activate(Quaternion.Euler(0, 180, 0));
                    }
                    break;
                }
                case OnlineItemEventType.PaintCoatCar:
                {
                    var coat = caster.GetComponent<CarPaintCoatEffect>();
                    if (coat == null) coat = caster.gameObject.AddComponent<CarPaintCoatEffect>();
                    coat.ApplyCoat(2.6f, ev.Seed);
                    break;
                }
                case OnlineItemEventType.SaltoBombaLaunch:
                {
                    SaltoBomba salto = caster.GetComponent<SaltoBomba>();
                    if (salto != null)
                    {
                        bool isDerbyAura = (ev.Seed & (1 << 24)) != 0 || GameModeConfig.IsDerbyArena;
                        int durMs = ev.Seed & 0x00FFFFFF;
                        float durSec = durMs >= 500 ? durMs / 1000f : (isDerbyAura ? 4.0f : 5.0f);
                        salto.ShowNetworkLaunchAura(isDerbyAura, durSec);
                    }
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("JumpSpring_SFX");
                    break;
                }
                case OnlineItemEventType.SaltoBombaBlast:
                {
                    SaltoBomba salto = caster.GetComponent<SaltoBomba>();
                    if (salto != null)
                    {
                        salto.ClearNetworkLaunchAura();
                        salto.PlayBlastParticles();
                    }
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("JumpFall_SFX");
                    if (ev.Seed != 0 || MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)
                    {
                        MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.25f, 0.34f);
                        MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                            ev.Origin + Vector3.up * 0.7f,
                            MotorBrawl.Visuals.CartoonUITheme.SunGold,
                            MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                            36,
                            18f);
                    }
                    break;
                }
                case OnlineItemEventType.Boost:
                {
                    PlayerVehicleScript pv = caster.GetComponent<PlayerVehicleScript>();
                    if (pv != null && pv.smokeBoostParticlesStart != null)
                        pv.smokeBoostParticlesStart.Play();
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("JumpSpring_SFX", 1.25f);
                    break;
                }
                case OnlineItemEventType.StartBoostLaunch:
                {
                    PlayerVehicleScript pv = caster.GetComponent<PlayerVehicleScript>();
                    if (pv != null)
                    {
                        if (pv.smokeBoostParticlesStart != null) pv.smokeBoostParticlesStart.Stop();
                        if (pv.bounceScript != null) pv.bounceScript.Deactivate();
                    }
                    if (ev.CasterSlot < _clientStartBoostRevving.Length)
                        _clientStartBoostRevving[ev.CasterSlot] = false;

                    var feedback = caster.GetComponent<MotorBrawl.Player.RoadStartBoostFeedback>();
                    if (feedback == null) feedback = caster.gameObject.AddComponent<MotorBrawl.Player.RoadStartBoostFeedback>();
                    feedback.ShowLaunchResult((StartBoostResult)ev.Seed);
                    break;
                }
                case OnlineItemEventType.ItemRouletteStart:
                {
                    if (_hudManager == null)
                    {
                        GameObject hudObj = GameObject.Find("HUD");
                        if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();
                    }
                    if (_hudManager != null)
                    {
                        PlayersHUD pHud = _hudManager.GetPlayerHUD(ev.CasterSlot);
                        if (pHud != null)
                        {
                            if (ev.CasterSlot < _appliedModType.Length)
                                _appliedModType[ev.CasterSlot] = (byte)RandomModifierGet.ModifierTypes.NONE;
                            int targetMod = ev.Seed & 0xFF;
                            int startIdx = (ev.Seed >> 8) & 0xFF;
                            pHud.PlayNetworkRollAnimation(targetMod, startIdx);
                        }
                    }
                    break;
                }
                case OnlineItemEventType.ToiletFlush:
                {
                    var derbyMgr = MotorBrawl.Derby.DerbyArenaManager.Instance;
                    if (derbyMgr == null) derbyMgr = FindObjectOfType<MotorBrawl.Derby.DerbyArenaManager>();
                    if (derbyMgr != null)
                        derbyMgr.TriggerNetworkToiletFlush(ev.CasterSlot, ev.Origin);
                    break;
                }
            }
        }

        private void MirrorClientStartBoostState(int slotIdx, Transform carTransform, PlayerVehicleScript v, byte packedState)
        {
            OnlineCarState.UnpackStartBoost(packedState, out bool countdownActive, out float heat, out bool isRevving);

            if (countdownActive)
            {
                var feedback = _cachedStartBoostFeedbacks[slotIdx];
                if (feedback == null)
                {
                    feedback = carTransform.GetComponent<MotorBrawl.Player.RoadStartBoostFeedback>();
                    if (feedback == null) feedback = carTransform.gameObject.AddComponent<MotorBrawl.Player.RoadStartBoostFeedback>();
                    _cachedStartBoostFeedbacks[slotIdx] = feedback;
                }
                StartBoostZone zone = StartBoostEngine.ClassifyZone(heat);
                ParticleSystem smoke = v != null ? v.smokeBoostParticlesStart : null;
                feedback.UpdateCountdownGauge(heat, zone, isRevving, smoke);

                if (isRevving && !_clientStartBoostRevving[slotIdx])
                {
                    _clientStartBoostRevving[slotIdx] = true;
                    if (v != null && v.bounceScript != null) v.bounceScript.Activate(new Vector3(1, 1, 0));
                    if (smoke != null && !smoke.isPlaying) smoke.Play();
                }
                else if (!isRevving && _clientStartBoostRevving[slotIdx])
                {
                    _clientStartBoostRevving[slotIdx] = false;
                    if (v != null && v.bounceScript != null) v.bounceScript.Deactivate();
                    if (smoke != null && smoke.isPlaying) smoke.Stop();
                }
            }
            else
            {
                if (_clientStartBoostRevving[slotIdx])
                {
                    _clientStartBoostRevving[slotIdx] = false;
                    if (v != null && v.bounceScript != null) v.bounceScript.Deactivate();
                    if (v != null && v.smokeBoostParticlesStart != null && v.smokeBoostParticlesStart.isPlaying)
                        v.smokeBoostParticlesStart.Stop();
                }

                var feedback = _cachedStartBoostFeedbacks[slotIdx];
                if (feedback != null && !feedback.IsShowingLaunchToast && feedback.IsGaugeVisible)
                    feedback.HideImmediate();
            }
        }
    }
}
