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
        private const float SyncInterval = 1f / 30f;

        private OnlineMultiplayerManager _net;
        private PlayersManager _playersManager;
        private PlayersHUDManager _hudManager;
        private RoundManager _roundManager;
        private Transform _cameraTarget;
        private GenerateNewTile _roadGenerator;

        private Material[] _flatCarMaterials;
        private Material _ghostMaterial;
        private readonly byte[] _appliedColorIdx = { 255, 255, 255, 255 };
        private readonly byte[] _appliedModType = { 255, 255, 255, 255 };
        private readonly float[] _wheelSpinAngles = new float[4];

        private float _syncTimer;
        private float _clientReadyRetryTimer;
        private uint _tickCounter;
        private uint _inputSeq;
        private OnlineWorldSnapshot _latestSnapshot;
        private bool _clientConfigured;
        private bool _receivedFirstSnapshot;

        private void Start()
        {
            _net = OnlineMultiplayerManager.Instance;
            if (_net == null || !_net.IsOnlineSessionActive)
            {
                enabled = false;
                return;
            }

            // Never let TutorialWindow freeze Time.timeScale = 0.000001 on Host or Client during an online match!
            Time.timeScale = 1f;
            TutorialWindow tut = FindObjectOfType<TutorialWindow>(true);
            if (tut != null) tut.DismissNow();

            LoadSortedCarMaterials();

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

            if (_net.IsClientOnly)
            {
                ConfigureClientMirrorMode();
                DrainQueuedHostTiles();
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
            }
        }

        private void LoadSortedCarMaterials()
        {
            Material[] loaded = Resources.LoadAll<Material>("Materials/CarMaterials/Flat");
            if (loaded != null && loaded.Length > 0)
            {
                Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
                _flatCarMaterials = loaded;
            }
        }

        private byte ResolveCarColorIndex(Transform carTransform)
        {
            if (_flatCarMaterials == null || _flatCarMaterials.Length == 0 || carTransform == null)
                return 0;

            string matName = null;
            VehicleTriggerAndCollisionEvents ev = carTransform.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (ev != null && ev.DefaultMaterial != null)
                matName = ev.DefaultMaterial.name;
            else if (carTransform.childCount > 0 && carTransform.GetChild(0).childCount > 0)
            {
                MeshRenderer mr = carTransform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null) matName = mr.sharedMaterial.name;
            }

            if (string.IsNullOrEmpty(matName)) return 0;
            string clean = matName.Replace(" (Instance)", "");
            for (int i = 0; i < _flatCarMaterials.Length; i++)
            {
                if (_flatCarMaterials[i] != null && _flatCarMaterials[i].name == clean)
                    return (byte)i;
            }
            return 0;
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
                Rigidbody rb = p.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.useGravity = false;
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

        private void Update()
        {
            if (_net == null || !_net.IsOnlineSessionActive || _playersManager == null)
                return;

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
                    SendClientControls();
                }

                InterpolateClientWorld(dt);
            }
        }

        public OnlineWorldSnapshot BuildCurrentHostSnapshot()
        {
            var snap = new OnlineWorldSnapshot { Tick = ++_tickCounter };

            if (_cameraTarget != null)
            {
                snap.CameraTargetPos = _cameraTarget.position;
                snap.CameraTargetRot = _cameraTarget.rotation;
            }

            if (_playersManager != null)
            {
                for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p == null) continue;

                    Rigidbody rb = p.GetComponent<Rigidbody>();
                    PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                    RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                    CarHatAttachment hat = p.GetComponent<CarHatAttachment>();
                    VehicleTriggerAndCollisionEvents ev = p.GetComponent<VehicleTriggerAndCollisionEvents>();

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
                        ColorIndex = ResolveCarColorIndex(p)
                    };
                }
            }

            HotPotatoManager hp = HotPotatoManager.Instance;
            if (hp != null)
            {
                snap.HotPotatoActive = hp.IsActive;
                snap.BombHolderId = (sbyte)hp.CurrentHolderId;
                snap.BombTimeRemaining = hp.TimeRemaining;
                snap.PassCooldownRemaining = hp.PassCooldownRemaining;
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
            Transform p0 = _playersManager.GetPlayer(0);
            if (p0 == null) return;
            PlayerInputs inputs = p0.GetComponent<PlayerInputs>();
            if (inputs == null || inputs.Inited()) return;

            IA ia = p0.GetComponent<IA>();
            if (ia != null && !ia.parsecEnabled)
                ia.parsecEnabled = true;

            ReadLocalControls(out bool fwd, out bool back, out bool left, out bool right, out _, out byte shootDir);
            inputs.parsecP.forward = fwd;
            inputs.parsecP.backward = back;
            inputs.parsecP.left = left;
            inputs.parsecP.right = right;
            inputs.parsecP.upArrow = shootDir == 1;
            inputs.parsecP.downArrow = shootDir == 2;
            inputs.parsecP.leftArrow = shootDir == 3;
            inputs.parsecP.rightArrow = shootDir == 4;
        }

        private static void ReadLocalControls(out bool fwd, out bool back, out bool left, out bool right, out bool drift, out byte shootDir)
        {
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

            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                if (pad.rightTrigger.ReadValue() > 0.25f || pad.buttonSouth.isPressed || stick.y > 0.35f) fwd = true;
                if (pad.leftTrigger.ReadValue() > 0.25f || stick.y < -0.35f) back = true;
                if (stick.x < -0.25f || pad.dpad.left.isPressed) left = true;
                if (stick.x > 0.25f || pad.dpad.right.isPressed) right = true;
                if (pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.buttonEast.isPressed) drift = true;

                if (shootDir == 0)
                {
                    Vector2 rStick = pad.rightStick.ReadValue();
                    if (rStick.y > 0.45f || pad.buttonNorth.isPressed) shootDir = 1;
                    else if (rStick.y < -0.45f) shootDir = 2;
                    else if (rStick.x < -0.45f) shootDir = 3;
                    else if (rStick.x > 0.45f) shootDir = 4;
                }
            }
        }

        private void SendClientControls()
        {
            if (_net.LocalSlotIndex < 0) return;

            ReadLocalControls(out bool fwd, out bool back, out bool left, out bool right, out bool drift, out byte shootDir);

            var pkt = new OnlineInputPacket
            {
                SlotIndex = (byte)_net.LocalSlotIndex,
                ButtonsMask = OnlineInputPacket.PackButtons(fwd, back, left, right, drift),
                ShootDir = shootDir,
                Sequence = ++_inputSeq
            };
            _net.SendClientInput(pkt);
        }

        private void HandleRemoteInput(OnlineInputPacket pkt)
        {
            if (!_net.IsHost || _playersManager == null) return;
            if (pkt.SlotIndex == 0 || pkt.SlotIndex >= OnlineLobbyState.MaxSlots) return;

            Transform p = _playersManager.GetPlayer(pkt.SlotIndex);
            if (p == null) return;

            PlayerInputs inputs = p.GetComponent<PlayerInputs>();
            if (inputs == null) return;

            inputs.parsecP.forward = pkt.Forward;
            inputs.parsecP.backward = pkt.Backward;
            inputs.parsecP.left = pkt.Left;
            inputs.parsecP.right = pkt.Right;
            inputs.parsecP.upArrow = pkt.ShootDir == 1;
            inputs.parsecP.downArrow = pkt.ShootDir == 2;
            inputs.parsecP.leftArrow = pkt.ShootDir == 3;
            inputs.parsecP.rightArrow = pkt.ShootDir == 4;
        }

        public void HandleWorldSnapshot(OnlineWorldSnapshot snap)
        {
            if (snap == null) return;
            if (_latestSnapshot != null && snap.Tick < _latestSnapshot.Tick) return;
            _latestSnapshot = snap;
            _receivedFirstSnapshot = true;

            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_playersManager == null) return;

            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;

                OnlineCarState cs = snap.Cars[i];
                if (p.parent != null && p.parent.gameObject.activeSelf != cs.Active)
                    p.parent.gameObject.SetActive(cs.Active);

                PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                if (v != null) v.lifes = cs.Lives;

                // Mirror exact car color + ghost immunity material from Host
                ApplyCarMaterialState(i, p, cs.ColorIndex, cs.Immune);

                // Mirror HUD hearts AND held modifier icon from Host
                if (_hudManager == null)
                {
                    GameObject hudObj = GameObject.Find("HUD");
                    if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();
                }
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
                            else
                                pHud.ClearModifiers();
                        }
                    }
                }

                // Mirror 3D cosmetic hat
                CarHatAttachment hat = p.GetComponent<CarHatAttachment>() ?? p.gameObject.AddComponent<CarHatAttachment>();
                if ((byte)hat.CurrentHat != cs.HatId)
                    hat.EquipHat((HatId)cs.HatId);
            }

            // Mirror Hot Potato HUD & 3D bomb visual directly from Host
            HotPotatoManager hp = HotPotatoManager.Instance;
            if (hp != null)
            {
                hp.ApplyNetworkSnapshot(snap.HotPotatoActive, snap.BombHolderId, snap.BombTimeRemaining, snap.PassCooldownRemaining);
            }

            // Mirror Crown Rush HUD & 3D Golden Crown directly from Host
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

            if (snap.RoundFinished && _roundManager != null && !_roundManager.roundFinished)
            {
                _roundManager.FinishRoundWithWinner(Mathf.Clamp(snap.WinnerId, 0, OnlineLobbyState.MaxSlots - 1));
            }
        }

        private void ApplyCarMaterialState(int slotIdx, Transform carTransform, byte colorIndex, bool immune)
        {
            if (carTransform.childCount == 0 || carTransform.GetChild(0).childCount == 0) return;
            MeshRenderer mr = carTransform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
            if (mr == null) return;

            VehicleTriggerAndCollisionEvents ev = carTransform.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (_flatCarMaterials != null && colorIndex < _flatCarMaterials.Length && _appliedColorIdx[slotIdx] != colorIndex)
            {
                _appliedColorIdx[slotIdx] = colorIndex;
                Material chosen = _flatCarMaterials[colorIndex];
                if (ev != null) ev.DefaultMaterial = chosen;
                if (!immune) mr.sharedMaterial = chosen;
            }

            bool blinkGhost = immune && _ghostMaterial != null && ((Mathf.FloorToInt(Time.unscaledTime * 14f) & 1) == 0);
            if (blinkGhost)
            {
                mr.sharedMaterial = _ghostMaterial;
            }
            else if (ev != null && ev.DefaultMaterial != null)
            {
                mr.sharedMaterial = ev.DefaultMaterial;
            }
        }

        private void InterpolateClientWorld(float dt)
        {
            if (_latestSnapshot == null || _playersManager == null) return;

            float lerpFactor = Mathf.Clamp01(dt * 18f);

            // 1. Lock Client's CameraObjective (Target) smoothly to Host's authoritative camera target!
            if (_cameraTarget == null)
            {
                GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
                if (camObj != null) _cameraTarget = camObj.transform;
            }
            if (_cameraTarget != null && _latestSnapshot.CameraTargetPos.sqrMagnitude > 0.0001f)
            {
                if (Vector3.Distance(_cameraTarget.position, _latestSnapshot.CameraTargetPos) > 12f)
                {
                    _cameraTarget.position = _latestSnapshot.CameraTargetPos;
                    _cameraTarget.rotation = _latestSnapshot.CameraTargetRot;
                }
                else
                {
                    _cameraTarget.position = Vector3.Lerp(_cameraTarget.position, _latestSnapshot.CameraTargetPos, lerpFactor);
                    _cameraTarget.rotation = Quaternion.Slerp(_cameraTarget.rotation, _latestSnapshot.CameraTargetRot, lerpFactor);
                }
            }

            // 2. Smoothly interpolate all 4 cars AND keep their sibling visual wheel rigs locked to the body!
            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;
                OnlineCarState cs = _latestSnapshot.Cars[i];
                if (!cs.Active) continue;

                if (Vector3.Distance(p.position, cs.Position) > 8f)
                {
                    p.position = cs.Position;
                    p.rotation = cs.Rotation;
                }
                else
                {
                    p.position = Vector3.Lerp(p.position, cs.Position, lerpFactor);
                    p.rotation = Quaternion.Slerp(p.rotation, cs.Rotation, lerpFactor);
                }

                // Sync sibling wheelsModels transform so wheels never get left behind on Client!
                Rigidbody rb = p.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.isKinematic = true;
                    rb.useGravity = false;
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

        private void HandleItemEvent(OnlineItemEventPacket ev)
        {
            if (_playersManager == null) return;
            Transform caster = _playersManager.GetPlayer(ev.CasterSlot);
            if (caster == null) return;

            if (ev.EventType == OnlineItemEventType.Shockwave)
            {
                var sw = caster.GetComponent<ShockwaveModifier>() ?? caster.gameObject.AddComponent<ShockwaveModifier>();
                sw.Activate();
            }
            else if (ev.EventType == OnlineItemEventType.GravityChaos)
            {
                var gc = caster.GetComponent<GravityChaosModifier>() ?? caster.gameObject.AddComponent<GravityChaosModifier>();
                gc.Activate(null, ev.Seed);
            }
        }
    }
}
