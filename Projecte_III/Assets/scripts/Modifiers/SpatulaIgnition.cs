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

        int activeLimit = players.players != null
            ? Mathf.Min(players.numOfPlayers, players.players.Length)
            : 0;
        for (int i = 0; i < activeLimit; i++)
        {
            Transform otherPlayer = players.GetPlayer(i);
            if (otherPlayer == null || !otherPlayer.gameObject.activeInHierarchy) continue;
            if (i != localPlayer.playerNum && Vector3.Distance(transform.GetChild(0).position, otherPlayer.transform.position) <= reach)
            {
                PlayerVehicleScript otherPv = otherPlayer.GetComponent<PlayerVehicleScript>();
                Rigidbody otherRb = otherPv != null ? otherPv.vehicleRB : otherPlayer.GetComponent<Rigidbody>();
                if (otherRb == null) continue;

                if (isDerby)
                {
                    // F-030: Derby Spatula launches flipped rivals across a huge distance with flight stun & flip spin!
                    Vector3 flingDir = otherPlayer.position - localPlayer.transform.position;
                    flingDir.y = 0f;
                    if (flingDir.sqrMagnitude < 0.01f) flingDir = localPlayer.transform.forward;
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
                    otherRb.velocity = new Vector3(0, JUMPSPEED * 8, 0);
                    break;
                }
            }
        }

        if (isDerby && flungAny)
        {
            MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.30f, 0.35f);
            MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                transform.GetChild(0).position + Vector3.up * 0.8f,
                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                MotorBrawl.Visuals.CartoonUITheme.HotCrimson,
                36,
                20f);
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
