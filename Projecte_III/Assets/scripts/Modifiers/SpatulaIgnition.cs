using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpatulaIgnition : MonoBehaviour
{
    [SerializeField] PlayersManager players;
    [SerializeField] PlayerVehicleScript localPlayer;
    const float DISTANCE = 2.25f;
    const float JUMPSPEED = 2.5f;

    private PlayersManager ResolvePlayersManager()
    {
        if (players != null) return players;
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj == null) pmObj = GameObject.Find("PlayersManager");
        if (pmObj != null) players = pmObj.GetComponent<PlayersManager>();
        return players;
    }

    private Vector3 GetTipPosition()
    {
        return transform.childCount > 0 ? transform.GetChild(0).position : transform.position;
    }

    public void ThrowPlayer()
    {
        PlayersManager pm = ResolvePlayersManager();
        if (pm == null || pm.players == null) return;
        if (localPlayer == null) localPlayer = GetComponentInParent<PlayerVehicleScript>();

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float reach = isDerby ? DISTANCE * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaReachMultiplier : DISTANCE;
        bool flungAny = false;
        Vector3 tipPos = GetTipPosition();

        for (int i = 0; i < pm.players.Length; i++)
        {
            Transform otherPlayer = pm.GetPlayer(i);
            if (otherPlayer == null || !otherPlayer.gameObject.activeInHierarchy) continue;
            if (localPlayer != null && (otherPlayer == localPlayer.transform || i == localPlayer.playerNum)) continue;
            if (Vector3.Distance(tipPos, otherPlayer.position) <= reach)
            {
                PlayerVehicleScript otherPv = otherPlayer.GetComponent<PlayerVehicleScript>();
                Rigidbody otherRb = otherPv != null ? otherPv.vehicleRB : otherPlayer.GetComponent<Rigidbody>();
                if (otherRb == null || otherRb.isKinematic) continue;

                if (isDerby)
                {
                    // F-030: Derby Spatula launches flipped rivals across a huge distance with flight stun & flip spin!
                    Transform originT = localPlayer != null ? localPlayer.transform : transform;
                    Vector3 flingDir = otherPlayer.position - originT.position;
                    flingDir.y = 0f;
                    if (flingDir.sqrMagnitude < 0.01f) flingDir = originT.forward;
                    flingDir.Normalize();
                    otherRb.velocity = new Vector3(
                        flingDir.x * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaOutwardSpeed,
                        MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaUpwardSpeed,
                        flingDir.z * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaOutwardSpeed);
                    otherRb.angularVelocity += new Vector3(
                        Random.Range(-7f, 7f),
                        Random.Range(-12f, 12f),
                        Random.Range(-7f, 7f));
                    if (otherPv != null)
                        otherPv.ApplyDerbyKnockbackStun(0.75f);
                    flungAny = true;
                }
                else
                {
                    otherRb.velocity = new Vector3(0f, JUMPSPEED * 8f, 0f);
                    break;
                }
            }
        }

        if (isDerby && flungAny)
        {
            MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.30f, 0.35f);
            MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                tipPos + Vector3.up * 0.8f,
                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                MotorBrawl.Visuals.CartoonUITheme.HotCrimson,
                36,
                20f);
        }
    }

    public bool CanThrowPlayer()
    {
        PlayersManager pm = ResolvePlayersManager();
        if (pm == null || pm.players == null) return false;
        if (localPlayer == null) localPlayer = GetComponentInParent<PlayerVehicleScript>();

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float reach = isDerby ? DISTANCE * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaReachMultiplier : DISTANCE;
        Vector3 tipPos = GetTipPosition();

        for (int i = 0; i < pm.players.Length; i++)
        {
            Transform otherPlayer = pm.GetPlayer(i);
            if (otherPlayer == null || !otherPlayer.gameObject.activeInHierarchy) continue;
            if (localPlayer != null && (otherPlayer == localPlayer.transform || i == localPlayer.playerNum)) continue;
            if (Vector3.Distance(tipPos, otherPlayer.position) <= reach)
            {
                return true;
            }
        }

        return false;
    }
}
