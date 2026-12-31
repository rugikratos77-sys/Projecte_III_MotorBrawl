using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RandomModifierGet : MonoBehaviour
{
    public static event System.Action<int> OnItemUsedBySlot;
    const float INIT_TIMER_MODIFIER = 5.0f;

    public enum ModifierTypes { PLUNGER, SPATULA, OIL, PAINT_GUN, SALTO_BOMBA, BOOST, SHOCKWAVE, GRAVITY_CHAOS, HOT_POTATO_BOMB, COUNT, NONE };

    public GameObject[] modifiers;
    GameObject showModifierInstance;
    float timerModifier = 0;

    PlayerInputs inputs;
    PlayerVehicleScript player;

    public ModifierTypes currentModifier = ModifierTypes.NONE;
    [HideInInspector] public bool canUseModifier = true;
    private int _scrapDuplicateCharges;
    private float _scrapDuplicateCooldown;
    private bool _scrapDuplicateWaitRelease;
    public int RemainingDuplicateCharges => _scrapDuplicateCharges;

    // F-234: Strict rising-edge & release-arming guard for human item presses so held face buttons
    // (or buttons pressed to dismiss Tutorial/Pause/Shop/Vote) NEVER auto-fire items on pickup!
    private bool _prevHumanFireHeld;
    private bool _waitHumanFireRelease;
    private bool _wasBlockedOrLocked;
    private float _humanPickupArmDelay;
    private int _pendingHumanFireDir; // 0=none, 1=fwd, 2=back, 3=left, 4=right
    private float _pendingHumanFireTimer;
    public bool IsWaitingForHumanFireRelease => _waitHumanFireRelease;
    public float HumanPickupArmDelayRemaining => _humanPickupArmDelay;

    PlayersHUD playerHud = null;

    internal bool IAItemTrigger = false;
    internal bool IALeft, IARight, IAUp, IADown;
    private int _cachedSceneHandle = -1;
    private bool _isBuildingScene;

    private bool IsBuildingScene()
    {
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (active.handle != _cachedSceneHandle)
        {
            _cachedSceneHandle = active.handle;
            _isBuildingScene = !string.IsNullOrEmpty(active.name) && active.name.Contains("Building");
        }
        return _isBuildingScene;
    }

    private void Start()
    {
        player = GetComponent<PlayerVehicleScript>();
        inputs = GetComponent<PlayerInputs>();
        PlayerThrowPlunger plunger = GetComponent<PlayerThrowPlunger>();
        if (plunger != null) plunger.SetPlungerModifier();
        if (GetComponent<MotorBrawl.Modifiers.ShockwaveModifier>() == null)
            gameObject.AddComponent<MotorBrawl.Modifiers.ShockwaveModifier>();
        if (GetComponent<MotorBrawl.Modifiers.GravityChaosModifier>() == null)
            gameObject.AddComponent<MotorBrawl.Modifiers.GravityChaosModifier>();
        if (GetComponent<MotorBrawl.Modifiers.HotPotatoBombModifier>() == null)
            gameObject.AddComponent<MotorBrawl.Modifiers.HotPotatoBombModifier>();
        ResetModifiers();
    }

    private void Update()
    {
        if (IsBuildingScene() || inputs == null || player == null) return;
        if (player.iaEnabled) return;

        bool rawUp = inputs.ShootForward;
        bool rawDown = inputs.ShootBackwards;
        bool rawLeft = inputs.ShootLeft;
        bool rawRight = inputs.ShootRight;
        bool anyHumanHeld = rawUp || rawDown || rawLeft || rawRight;

        bool blocked = player.ExternalControlLock
            || MotorBrawl.Visuals.SceneUIBeautifier.IsBlockingArenaModalOpen()
            || MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform);

        if (blocked)
        {
            _wasBlockedOrLocked = true;
            _pendingHumanFireDir = 0;
            _pendingHumanFireTimer = 0f;
            _prevHumanFireHeld = anyHumanHeld;
            return;
        }

        if (_wasBlockedOrLocked)
        {
            _wasBlockedOrLocked = false;
            if (anyHumanHeld) _waitHumanFireRelease = true;
            _pendingHumanFireDir = 0;
            _pendingHumanFireTimer = 0f;
            _prevHumanFireHeld = anyHumanHeld;
            return;
        }

        if (_pendingHumanFireTimer > 0f)
        {
            _pendingHumanFireTimer -= Time.unscaledDeltaTime;
            if (_pendingHumanFireTimer <= 0f)
                _pendingHumanFireDir = 0;
        }

        if (_waitHumanFireRelease)
        {
            if (!anyHumanHeld)
                _waitHumanFireRelease = false;
            _prevHumanFireHeld = anyHumanHeld;
            return;
        }

        if (_humanPickupArmDelay > 0f)
        {
            _humanPickupArmDelay = Mathf.Max(0f, _humanPickupArmDelay - Time.unscaledDeltaTime);
            if (anyHumanHeld)
                _waitHumanFireRelease = true;
            _prevHumanFireHeld = anyHumanHeld;
            return;
        }

        if (currentModifier != ModifierTypes.NONE && anyHumanHeld && !_prevHumanFireHeld && _scrapDuplicateCooldown <= 0f)
        {
            if (rawUp) _pendingHumanFireDir = 1;
            else if (rawDown) _pendingHumanFireDir = 2;
            else if (rawLeft) _pendingHumanFireDir = 3;
            else if (rawRight) _pendingHumanFireDir = 4;
            _pendingHumanFireTimer = 0.18f;
        }

        _prevHumanFireHeld = anyHumanHeld;
    }

    private void FixedUpdate()
    {
        if (IsBuildingScene()) return;

        if(showModifierInstance != null)
        {
            showModifierInstance.transform.position = new Vector3(transform.position.x, transform.position.y + 1, transform.position.z);
        }

        if (_scrapDuplicateCooldown > 0f)
            _scrapDuplicateCooldown = Mathf.Max(0f, _scrapDuplicateCooldown - Time.fixedDeltaTime);

        bool rawHumanHeld = inputs != null && (inputs.ShootForward || inputs.ShootBackwards || inputs.ShootLeft || inputs.ShootRight);
        bool fireHeld = inputs != null && (rawHumanHeld || IAItemTrigger);
        if (_scrapDuplicateWaitRelease && !fireHeld)
            _scrapDuplicateWaitRelease = false;

        bool modalBlocked = player == null || player.ExternalControlLock
            || MotorBrawl.Visuals.SceneUIBeautifier.IsBlockingArenaModalOpen()
            || MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform);
        bool humanCanFireNow = _pendingHumanFireDir != 0 && !_waitHumanFireRelease && _humanPickupArmDelay <= 0f && !modalBlocked;
        bool aiCanFireNow = IAItemTrigger && !modalBlocked;

        if (currentModifier != ModifierTypes.NONE && inputs != null && player != null && (humanCanFireNow || aiCanFireNow) && !_scrapDuplicateWaitRelease && _scrapDuplicateCooldown <= 0f && canUseModifier && player.touchingGround)
        {
            int consumedHumanDir = humanCanFireNow ? _pendingHumanFireDir : 0;
            _pendingHumanFireDir = 0;
            _pendingHumanFireTimer = 0f;
            if (consumedHumanDir != 0)
                _waitHumanFireRelease = true;

            EnsurePlayerHud();
            bool hasDuplicateReserve = _scrapDuplicateCharges > 0 && MotorBrawl.Core.GameModeConfig.IsScrapMode;
            // F-225: Do NOT wipe the HUD item icon on Use #1 when Duplication has a 2nd charge ready!
            if (playerHud != null && !hasDuplicateReserve)
                playerHud.ClearModifiers();

            // F-022: In Derby Mode only, human players throw directional items (Plunger, Paint Gun, Boost) relative to the
            // camera's looking direction. F-159: Oil always spawns strictly behind the spawning car across ALL modes.
            bool useCameraRelative = MotorBrawl.Core.GameModeConfig.IsDerbyArena && !player.iaEnabled;
            bool shootUp = consumedHumanDir == 1 || (consumedHumanDir == 0 && IAUp);
            bool shootDown = consumedHumanDir == 2 || (consumedHumanDir == 0 && IADown);
            bool shootLeft = consumedHumanDir == 3 || (consumedHumanDir == 0 && IALeft);
            bool shootRight = consumedHumanDir == 4 || (consumedHumanDir == 0 && IARight);
            Vector3 cameraAimDir = Vector3.forward;
            if (useCameraRelative)
            {
                Camera activeCam = Camera.main;
                Vector3 camFwd = activeCam != null ? activeCam.transform.forward : Vector3.forward;
                Vector3 camUp = activeCam != null ? activeCam.transform.up : Vector3.up;
                cameraAimDir = MotorBrawl.Core.DerbyArenaEngine.ComputeCameraRelativeThrowDirection(
                    camFwd, camUp, shootUp, shootDown, shootLeft, shootRight);
            }

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool broadcastHostItem = onlineNet != null && onlineNet.IsHost;
            byte casterSlot = (byte)Mathf.Clamp(player.playerNum, 0, 3);
            OnItemUsedBySlot?.Invoke(casterSlot);

            switch (currentModifier)
            {
                case ModifierTypes.PLUNGER:
                    PlayerThrowPlunger plunger = GetComponent<PlayerThrowPlunger>();
                    if (plunger != null)
                    {
                        plunger.hasPlunger = true;
                        Vector3 plungerDir;
                        if (useCameraRelative)
                            plungerDir = cameraAimDir;
                        else if (shootUp)
                            plungerDir = transform.TransformDirection(0, 0, 1);
                        else if (shootDown)
                            plungerDir = transform.TransformDirection(0, 0, -1);
                        else if (shootLeft)
                            plungerDir = transform.TransformDirection(-1, 0, 0);
                        else if (shootRight)
                            plungerDir = transform.TransformDirection(1, 0, 0);
                        else
                            plungerDir = transform.forward;

                        plunger.Activate(plungerDir);
                        if (broadcastHostItem)
                        {
                            onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                            {
                                EventType = MotorBrawl.Core.OnlineItemEventType.Plunger,
                                CasterSlot = casterSlot,
                                Origin = plungerDir
                            });
                        }
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.SPATULA:
                    Spatula spatula = GetComponent<Spatula>();
                    if (spatula != null)
                        spatula.ActivateSpatula(Quaternion.Euler(90, 180, 0), true);
                    if (broadcastHostItem)
                    {
                        onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                        {
                            EventType = MotorBrawl.Core.OnlineItemEventType.Spatula,
                            CasterSlot = casterSlot,
                            Origin = transform.position
                        });
                    }
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.OIL:
                    PlayerOilGun oilGun = GetComponent<PlayerOilGun>();
                    if (oilGun != null)
                    {
                        oilGun.hasOilGun = true;
                        // F-159: Always spawn and spray oil strictly behind the spawning car across ALL modes
                        // (Road, Derby Arena, Toilet Arena, and Race Mode) rather than camera-relative forward.
                        oilGun.Activate();

                        if (broadcastHostItem)
                        {
                            Vector3 rearDir = -transform.forward;
                            rearDir.y = 0f;
                            if (rearDir.sqrMagnitude < 0.001f) rearDir = Vector3.back;
                            rearDir.Normalize();
                            onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                            {
                                EventType = MotorBrawl.Core.OnlineItemEventType.OilGun,
                                CasterSlot = casterSlot,
                                Origin = rearDir,
                                Seed = 1
                            });
                        }
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.PAINT_GUN:
                    PlayerPaintGun paintGun = GetComponent<PlayerPaintGun>();
                    if (paintGun != null)
                    {
                        paintGun.hasPaintGun = true;
                        int paintDirCode = 1;
                        if (useCameraRelative)
                        {
                            paintDirCode = 0;
                            paintGun.ActivateInWorldDirection(cameraAimDir);
                        }
                        else if (shootUp)
                        {
                            paintDirCode = 1;
                            paintGun.Activate(Quaternion.Euler(0, 180, 0));
                        }
                        else if (shootDown)
                        {
                            paintDirCode = 2;
                            paintGun.Activate(Quaternion.Euler(0, 0, 0));
                        }
                        else if (shootLeft)
                        {
                            paintDirCode = 3;
                            paintGun.Activate(Quaternion.Euler(0, 90, 0));
                        }
                        else if (shootRight)
                        {
                            paintDirCode = 4;
                            paintGun.Activate(Quaternion.Euler(0, -90, 0));
                        }
                        else
                        {
                            paintDirCode = 1;
                            paintGun.Activate(Quaternion.Euler(0, 180, 0));
                        }

                        if (broadcastHostItem)
                        {
                            onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                            {
                                EventType = MotorBrawl.Core.OnlineItemEventType.PaintGun,
                                CasterSlot = casterSlot,
                                Origin = cameraAimDir,
                                Seed = paintDirCode
                            });
                        }
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.SALTO_BOMBA:
                    SaltoBomba salto = GetComponent<SaltoBomba>();
                    if (salto != null)
                    {
                        salto.hasJumped = true;
                        salto.Activate();
                    }
                    
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.BOOST:
                    BoostModifierScript boost = GetComponent<BoostModifierScript>();
                    if (boost != null)
                    {
                        if (useCameraRelative)
                            boost.Active(cameraAimDir, 0.85f, 1.0f);
                        else if (shootUp)
                            boost.Active(transform.forward, 1.0f, 1.0f);
                        else if (shootDown)
                            boost.Active(-transform.forward, 0.25f, 0.3f);
                        else if (shootLeft)
                            boost.Active(-transform.right, 0.5f, 1.0f);
                        else if (shootRight)
                            boost.Active(transform.right, 0.5f, 1.0f);
                    }

                    if (broadcastHostItem)
                    {
                        onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                        {
                            EventType = MotorBrawl.Core.OnlineItemEventType.Boost,
                            CasterSlot = casterSlot,
                            Origin = transform.position
                        });
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.SHOCKWAVE:
                    var shockwave = GetComponent<MotorBrawl.Modifiers.ShockwaveModifier>()
                        ?? gameObject.AddComponent<MotorBrawl.Modifiers.ShockwaveModifier>();
                    shockwave.Activate();
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.GRAVITY_CHAOS:
                    var gravityChaos = GetComponent<MotorBrawl.Modifiers.GravityChaosModifier>()
                        ?? gameObject.AddComponent<MotorBrawl.Modifiers.GravityChaosModifier>();
                    gravityChaos.Activate();
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.HOT_POTATO_BOMB:
                    var hpBomb = GetComponent<MotorBrawl.Modifiers.HotPotatoBombModifier>()
                        ?? gameObject.AddComponent<MotorBrawl.Modifiers.HotPotatoBombModifier>();
                    hpBomb.Activate();
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                default:
                    break;
            }
            if (_scrapDuplicateCharges > 0 && MotorBrawl.Core.GameModeConfig.IsScrapMode)
            {
                _scrapDuplicateCharges--;
                // F-213 / F-225: Keep the item visibly armed for Use #2 (drop x2 badge cleanly + pulse icon!)
                // while requiring fire release + brief 0.35s cooldown so holding Fire never blows both uses at once.
                _scrapDuplicateCooldown = 0.35f;
                _scrapDuplicateWaitRelease = true;
                ModifierTypes keep = currentModifier;
                ReArmModifierWeapon(keep);
                if (playerHud != null)
                {
                    playerHud.SetModifierImage((int)keep);
                    playerHud.SetModifierCharges(1 + _scrapDuplicateCharges);
                    playerHud.PulseModifierIcon();
                }
            }
            else
            {
                currentModifier = ModifierTypes.NONE;
                if (playerHud != null) playerHud.ClearModifiers();
            }
        }
        if (timerModifier > 0f)
            timerModifier -= Time.fixedDeltaTime;
    }

    private void EnsurePlayerHud()
    {
        if (playerHud != null) return;
        GameObject hudObj = GameObject.Find("HUD");
        if (hudObj == null) return;
        PlayersHUDManager mgr = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();
        PlayerData pd = transform.parent != null ? transform.parent.GetComponent<PlayerData>() : null;
        if (mgr != null && pd != null)
            playerHud = mgr.GetPlayerHUD(pd.id);
    }

    public void SetModifier(ModifierTypes _type)
    {
        currentModifier = _type;
        _scrapDuplicateCharges = (_type != ModifierTypes.NONE && MotorBrawl.Scrap.ScrapGameManager.IsDuplicationActiveStatic) ? 1 : 0;
        _scrapDuplicateCooldown = 0f;
        _scrapDuplicateWaitRelease = false;
        _pendingHumanFireDir = 0;
        _pendingHumanFireTimer = 0f;
        if (_type != ModifierTypes.NONE && player != null && !player.iaEnabled)
        {
            bool anyHeldNow = inputs != null && (inputs.ShootForward || inputs.ShootBackwards || inputs.ShootLeft || inputs.ShootRight);
            _waitHumanFireRelease = anyHeldNow;
            _prevHumanFireHeld = anyHeldNow;
            _humanPickupArmDelay = 0.14f;
        }
        else
        {
            _waitHumanFireRelease = false;
            _humanPickupArmDelay = 0f;
        }
        ReArmModifierWeapon(_type);
        EnsurePlayerHud();
        if (playerHud != null)
            playerHud.SetModifierCharges(_type == ModifierTypes.NONE ? 0 : (1 + _scrapDuplicateCharges));
    }

    private void ReArmModifierWeapon(ModifierTypes _type)
    {
        switch (_type)
        {
            case ModifierTypes.PLUNGER:
                PlayerThrowPlunger plunger = GetComponent<PlayerThrowPlunger>();
                if (plunger != null) plunger.hasPlunger = true;
                break;
            case ModifierTypes.SPATULA:
                break;
            case ModifierTypes.OIL:
                PlayerOilGun oil = GetComponent<PlayerOilGun>();
                if (oil != null) oil.hasOilGun = true;
                break;
            case ModifierTypes.PAINT_GUN:
                PlayerPaintGun paint = GetComponent<PlayerPaintGun>();
                if (paint != null) paint.hasPaintGun = true;
                break;
        }
    }

    public void ResetModifiers()
    {
        _scrapDuplicateCharges = 0;
        _scrapDuplicateCooldown = 0f;
        _scrapDuplicateWaitRelease = false;
        _pendingHumanFireDir = 0;
        _pendingHumanFireTimer = 0f;
        _waitHumanFireRelease = false;
        _humanPickupArmDelay = 0f;
        IAItemTrigger = false;
        IAUp = IADown = IALeft = IARight = false;
        if (playerHud != null) playerHud.SetModifierCharges(0);
        PlayerThrowPlunger plunger = GetComponent<PlayerThrowPlunger>();
        if (plunger != null) plunger.hasPlunger = false;
        PlayerOilGun oil = GetComponent<PlayerOilGun>();
        if (oil != null) oil.hasOilGun = false;
        PlayerPaintGun paint = GetComponent<PlayerPaintGun>();
        if (paint != null) paint.hasPaintGun = false;
        Spatula spatula = GetComponent<Spatula>();
        if (spatula != null) spatula.StopSpatula();
        currentModifier = ModifierTypes.NONE;
    }

    string GetModifier(ModifierTypes modifier)
    {
        return modifier.ToString();
    }

}
