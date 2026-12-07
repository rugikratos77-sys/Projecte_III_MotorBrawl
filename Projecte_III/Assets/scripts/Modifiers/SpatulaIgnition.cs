using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpatulaIgnition : MonoBehaviour
{
    [SerializeField] PlayersManager players;
    [SerializeField] PlayerVehicleScript localPlayer;
    const float DISTANCE = 2.25f;
    const float JUMPSPEED = 2.5f;

    public void ThrowPlayer()
    {
        if (players == null)
            players = GameObject.Find("PlayersManager").GetComponent<PlayersManager>();

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float reach = isDerby ? DISTANCE * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaReachMultiplier : DISTANCE;
        bool flungAny = false;

        for (int i = 0; i < players.players.Length; i++)
        {
            Transform otherPlayer = players.GetPlayer(i);
            if (otherPlayer == null) continue;
            if (i != localPlayer.playerNum && Vector3.Distance(transform.GetChild(0).position, otherPlayer.transform.position) <= reach)
            {
                Rigidbody otherRb = otherPlayer.GetComponent<PlayerVehicleScript>()?.vehicleRB;
                if (otherRb == null) continue;

                if (isDerby)
                {
                    Vector3 flingDir = otherPlayer.position - localPlayer.transform.position;
                    flingDir.y = 0f;
                    if (flingDir.sqrMagnitude < 0.01f) flingDir = localPlayer.transform.forward;
                    flingDir.Normalize();
                    otherRb.velocity = new Vector3(
                        flingDir.x * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaOutwardSpeed,
                        MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaUpwardSpeed,
                        flingDir.z * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaOutwardSpeed);
                    flungAny = true;
                }
                else
                {
                    otherRb.velocity = new Vector3(0, JUMPSPEED * 8, 0);
                    break;
                }
            }
        }

        if (isDerby && flungAny)
        {
            MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(0.9f, 0.25f);
            MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                transform.GetChild(0).position + Vector3.up * 0.8f,
                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                24,
                16f);
        }
    }

    public bool CanThrowPlayer()
    {
        if (players == null)
            players = GameObject.Find("PlayersManager").GetComponent<PlayersManager>();

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float reach = isDerby ? DISTANCE * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaReachMultiplier : DISTANCE;

        for (int i = 0; i < players.players.Length; i++)
        {
            Transform otherPlayer = players.GetPlayer(i);
            if (otherPlayer == null) continue;
            if (i != localPlayer.playerNum && Vector3.Distance(transform.GetChild(0).position, otherPlayer.transform.position) <= reach)
            {
                return true;
            }
        }

        return false;
    }
}
