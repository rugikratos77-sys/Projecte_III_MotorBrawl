using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerOilGun : MonoBehaviour
{
    [SerializeField] OilGunScript oilGun;
    public bool hasOilGun = false;

    void Start()
    {
        if (oilGun != null)
            oilGun.originTransform = transform.Find("vehicleChasis");
    }

    public void Activate()
    {
        if (hasOilGun && oilGun != null)
            oilGun.Activate();
    }

    public void ActivateInDirection(Vector3 worldDir)
    {
        if (hasOilGun && oilGun != null)
            oilGun.ActivateInDirection(worldDir);
    }

    [ContextMenu("SetOilGunModifier")]
    public void SetOilGunModifier()
    {
        RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.OIL;
        RandomModifierGet modGetter = GetComponent<RandomModifierGet>();
        modGetter.ResetModifiers();
        modGetter.SetModifier(modType);

        try
        {
            int playerId = GetComponentInParent<PlayerData>().id;
            GameObject.Find("HUD").GetComponentInChildren<PlayersHUDManager>().GetPlayerHUD(playerId).SetModifierImage((int)modType);
        }
        catch { Debug.LogError("PlayersHUD not found"); }
    }

}
