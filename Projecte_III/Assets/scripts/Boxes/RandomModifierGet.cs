using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RandomModifierGet : MonoBehaviour
{
    const float INIT_TIMER_MODIFIER = 5.0f;

    public enum ModifierTypes { PLUNGER, SPATULA, OIL, PAINT_GUN, SALTO_BOMBA, BOOST, SHOCKWAVE, GRAVITY_CHAOS, COUNT, NONE };

    public GameObject[] modifiers;
    GameObject showModifierInstance;
    float timerModifier = 0;

    PlayerInputs inputs;
    PlayerVehicleScript player;

    public ModifierTypes currentModifier = ModifierTypes.NONE;
    [HideInInspector] public bool canUseModifier = true;

    PlayersHUD playerHud = null;

    internal bool IAItemTrigger = false;
    internal bool IALeft, IARight, IAUp, IADown;

    private void Start()
    {
        player = GetComponent<PlayerVehicleScript>();
        inputs = GetComponent<PlayerInputs>();
        GetComponent<PlayerThrowPlunger>().SetPlungerModifier();
        if (GetComponent<MotorBrawl.Modifiers.ShockwaveModifier>() == null)
            gameObject.AddComponent<MotorBrawl.Modifiers.ShockwaveModifier>();
        if (GetComponent<MotorBrawl.Modifiers.GravityChaosModifier>() == null)
            gameObject.AddComponent<MotorBrawl.Modifiers.GravityChaosModifier>();
        ResetModifiers();
    }

    private void FixedUpdate()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("Building")) return;

        if(showModifierInstance != null)
        {
            showModifierInstance.transform.position = new Vector3(transform.position.x, transform.position.y + 1, transform.position.z);
        }

        if (currentModifier != ModifierTypes.NONE && inputs != null && player != null && (inputs.ShootForward || inputs.ShootBackwards || inputs.ShootLeft || inputs.ShootRight || IAItemTrigger) && canUseModifier && player.touchingGround) 
        {
            if (playerHud == null)
            {
                GameObject hudObj = GameObject.Find("HUD");
                if (hudObj != null)
                {
                    PlayersHUDManager mgr = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();
                    PlayerData pd = transform.parent != null ? transform.parent.GetComponent<PlayerData>() : null;
                    if (mgr != null && pd != null)
                        playerHud = mgr.GetPlayerHUD(pd.id);
                }
            }

            if (playerHud != null)
                playerHud.ClearModifiers();

            switch (currentModifier)
            {
                case ModifierTypes.PLUNGER:
                    PlayerThrowPlunger plunger = GetComponent<PlayerThrowPlunger>();
                    if (plunger != null)
                    {
                        plunger.hasPlunger = true;
                        if (inputs.ShootForward || IAUp)
                            plunger.Activate(transform.TransformDirection(0, 0, 1));
                        else if (inputs.ShootBackwards || IADown)
                            plunger.Activate(transform.TransformDirection(0, 0, -1));
                        else if (inputs.ShootLeft || IALeft)
                            plunger.Activate(transform.TransformDirection(-1, 0, 0));
                        else if (inputs.ShootRight || IARight)
                            plunger.Activate(transform.TransformDirection(1, 0, 0));
                        else
                            plunger.Activate(transform.forward);
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.SPATULA:
                    Spatula spatula = GetComponent<Spatula>();
                    spatula.ActivateSpatula(Quaternion.Euler(90, 180, 0), true);
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.OIL:
                    PlayerOilGun oilGun = GetComponent<PlayerOilGun>();
                    if (oilGun != null)
                    {
                        oilGun.hasOilGun = true;
                        oilGun.Activate();
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.PAINT_GUN:
                    PlayerPaintGun paintGun = GetComponent<PlayerPaintGun>();
                    if (paintGun != null)
                    {
                        paintGun.hasPaintGun = true;
                        if (inputs.ShootForward || IAUp)
                            paintGun.Activate(Quaternion.Euler(0, 180, 0));
                        else if (inputs.ShootBackwards || IADown)
                            paintGun.Activate(Quaternion.Euler(0, 0, 0));
                        else if (inputs.ShootLeft || IALeft)
                            paintGun.Activate(Quaternion.Euler(0, 90, 0));
                        else if (inputs.ShootRight || IARight)
                            paintGun.Activate(Quaternion.Euler(0, -90, 0));
                        else
                            paintGun.Activate(Quaternion.Euler(0, 180, 0));
                    }

                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.SALTO_BOMBA:
                    SaltoBomba salto = GetComponent<SaltoBomba>();
                    salto.hasJumped = true;
                    salto.Activate();
                    
                    timerModifier = INIT_TIMER_MODIFIER;
                    break;

                case ModifierTypes.BOOST:
                    BoostModifierScript boost = GetComponent<BoostModifierScript>();

                    if (inputs.ShootForward || IAUp)
                        boost.Active(transform.forward, 1.0f, 1.0f);
                    else if (inputs.ShootBackwards || IADown)
                        boost.Active(-transform.forward, 0.25f, 0.3f);
                    else if (inputs.ShootLeft || IALeft)
                        boost.Active(-transform.right, 0.5f, 1.0f);
                    else if (inputs.ShootRight || IARight)
                        boost.Active(transform.right, 0.5f, 1.0f);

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

                default:
                    break;
            }
            currentModifier = ModifierTypes.NONE;
        }
        if (timerModifier > 0)
            timerModifier -= Time.deltaTime;
    }

    public void SetModifier(ModifierTypes _type)
    {
        currentModifier = _type;
        switch (currentModifier)
        {
            case ModifierTypes.PLUNGER:
                GetComponent<PlayerThrowPlunger>().hasPlunger = true;
                break;
            case ModifierTypes.SPATULA:
                break;
            case ModifierTypes.OIL:
                GetComponent<PlayerOilGun>().hasOilGun = true;
                break;
            case ModifierTypes.PAINT_GUN:
                GetComponent<PlayerPaintGun>().hasPaintGun = true;
                break;
        }
    }

    public void ResetModifiers()
    {
        switch (currentModifier)
        {
            case ModifierTypes.PLUNGER:
                GetComponent<PlayerThrowPlunger>().hasPlunger = false;
                break;
            case ModifierTypes.SPATULA:
                GetComponent<Spatula>().StopSpatula();
                break;
            case ModifierTypes.OIL:
                GetComponent<PlayerOilGun>().hasOilGun = false;
                break;
            case ModifierTypes.PAINT_GUN:
                GetComponent<PlayerPaintGun>().hasPaintGun = false;
                break;
            case ModifierTypes.COUNT:
            case ModifierTypes.NONE:
                GetComponent<Spatula>().StopSpatula();
                break;
            default:
                break;
        }
        currentModifier = ModifierTypes.NONE;
    }

    string GetModifier(ModifierTypes modifier)
    {
        return modifier.ToString();
    }

}
