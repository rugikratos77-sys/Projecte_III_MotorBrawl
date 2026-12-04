using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.HotPotato;
using MotorBrawl.Modifiers;
using UnityEngine;

namespace MotorBrawl.Online
{
    /// <summary>
    /// Host-authoritative in-arena multiplayer synchronization bridge.
    /// - Host receives remote client inputs into PlayerInputs.parsecP (driven by IA.cs remote path)
    ///   and broadcasts 30 Hz world state snapshots + reliable item FX events.
    /// - Clients stream local WASD/Arrow inputs to Host and smoothly interpolate authoritative car transforms,
    ///   lives, modifiers, hats, and Hot Potato bomb visuals.
    /// </summary>
    public class OnlineMatchSync : MonoBehaviour
    {
        private const float SyncInterval = 1f / 30f;

        private OnlineMultiplayerManager _net;
        private PlayersManager _playersManager;
        private PlayersHUDManager _hudManager;
        private RoundManager _roundManager;

        private float _syncTimer;
        private uint _tickCounter;
        private uint _inputSeq;
        private OnlineWorldSnapshot _latestSnapshot;
        private bool _clientVehiclesConfigured;
        private HotPotatoBombVisual _clientBombVisual;

        private void Start()
        {
            _net = OnlineMultiplayerManager.Instance;
            if (_net == null || !_net.IsOnlineSessionActive)
            {
                enabled = false;
                return;
            }

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();

            GameObject hudObj = GameObject.Find("HUD");
            if (hudObj != null) _hudManager = hudObj.GetComponentInChildren<PlayersHUDManager>();

            _roundManager = FindObjectOfType<RoundManager>();

            _net.OnRemoteInputReceived += HandleRemoteInput;
            _net.OnWorldSnapshotReceived += HandleWorldSnapshot;
            _net.OnItemEventReceived += HandleItemEvent;

            if (_net.IsClientOnly)
            {
                ConfigureClientSideCars();
            }
        }

        private void OnDestroy()
        {
            if (_net != null)
            {
                _net.OnRemoteInputReceived -= HandleRemoteInput;
                _net.OnWorldSnapshotReceived -= HandleWorldSnapshot;
                _net.OnItemEventReceived -= HandleItemEvent;
            }
            if (_clientBombVisual != null)
                Destroy(_clientBombVisual.gameObject);
        }

        private void ConfigureClientSideCars()
        {
            if (_playersManager == null || _playersManager.players == null) return;
            _clientVehiclesConfigured = true;

            for (int i = 0; i < Mathf.Min(OnlineLobbyState.MaxSlots, _playersManager.players.Length); i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;

                // Disable local driving physics on client; Host is authoritative
                Rigidbody rb = p.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;

                PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                if (v != null) v.enabled = false;

                IA ia = p.GetComponent<IA>();
                if (ia != null) ia.enabled = false;

                VehicleTriggerAndCollisionEvents ev = p.GetComponent<VehicleTriggerAndCollisionEvents>();
                if (ev != null) ev.infiniteLifes = true;
            }

            // On client, HotPotato visuals are driven directly from host snapshot
            HotPotatoManager hp = FindObjectOfType<HotPotatoManager>();
            if (hp != null) hp.enabled = false;
        }

        private void Update()
        {
            if (_net == null || !_net.IsOnlineSessionActive || _playersManager == null)
                return;

            _syncTimer += Time.deltaTime;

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
                if (!_clientVehiclesConfigured)
                    ConfigureClientSideCars();

                if (_syncTimer >= SyncInterval)
                {
                    _syncTimer = 0f;
                    SendClientControls();
                }

                InterpolateClientCars();
            }
        }

        private void BroadcastHostSnapshot()
        {
            var snap = new OnlineWorldSnapshot { Tick = ++_tickCounter };

            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;

                Rigidbody rb = p.GetComponent<Rigidbody>();
                PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                CarHatAttachment hat = p.GetComponent<CarHatAttachment>();

                snap.Cars[i] = new OnlineCarState
                {
                    Position = p.position,
                    Rotation = p.rotation,
                    Velocity = rb != null ? rb.velocity : Vector3.zero,
                    Lives = (byte)Mathf.Clamp(v != null ? v.lifes : 0, 0, 10),
                    Active = p.parent != null ? p.parent.gameObject.activeSelf : p.gameObject.activeSelf,
                    ModifierType = (byte)(rmg != null ? (int)rmg.currentModifier : (int)RandomModifierGet.ModifierTypes.NONE),
                    HatId = (byte)(hat != null ? (int)hat.CurrentHat : 0)
                };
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

            if (_roundManager != null)
            {
                snap.RoundFinished = _roundManager.roundFinished;
                snap.WinnerId = (sbyte)_roundManager.playerWinner;
            }

            _net.BroadcastWorldSnapshot(snap);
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

        private void HandleWorldSnapshot(OnlineWorldSnapshot snap)
        {
            if (snap == null) return;
            if (_latestSnapshot != null && snap.Tick < _latestSnapshot.Tick) return;
            _latestSnapshot = snap;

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

                if (_hudManager != null)
                {
                    PlayersHUD pHud = _hudManager.GetPlayerHUD(i);
                    if (pHud != null)
                        pHud.UpdateLifes(cs.Lives);
                }

                CarHatAttachment hat = p.GetComponent<CarHatAttachment>();
                if (hat != null && (byte)hat.CurrentHat != cs.HatId)
                    hat.EquipHat((HatId)cs.HatId);
            }

            // Mirror Hot Potato bomb visual on client
            if (snap.HotPotatoActive && snap.BombHolderId >= 0 && snap.BombHolderId < OnlineLobbyState.MaxSlots)
            {
                if (_clientBombVisual == null)
                    _clientBombVisual = HotPotatoBombVisual.Create();

                Transform holder = _playersManager.GetPlayer(snap.BombHolderId);
                if (holder != null && !_clientBombVisual.transform.IsChildOf(holder))
                    _clientBombVisual.AttachToCar(holder);

                _clientBombVisual.UpdateState(snap.BombTimeRemaining, GameModeConfig.HotPotatoBombDuration, snap.PassCooldownRemaining);
            }
            else if (_clientBombVisual != null && _clientBombVisual.gameObject.activeSelf)
            {
                _clientBombVisual.Detach();
            }

            if (snap.RoundFinished && _roundManager != null && !_roundManager.roundFinished)
            {
                _roundManager.FinishRoundWithWinner(Mathf.Clamp(snap.WinnerId, 0, OnlineLobbyState.MaxSlots - 1));
            }
        }

        private void InterpolateClientCars()
        {
            if (_latestSnapshot == null || _playersManager == null) return;

            float lerpFactor = Mathf.Clamp01(Time.deltaTime * 16f);
            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;
                OnlineCarState cs = _latestSnapshot.Cars[i];
                if (!cs.Active) continue;

                // Snap immediately on large respawn jumps, smooth interpolate otherwise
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
