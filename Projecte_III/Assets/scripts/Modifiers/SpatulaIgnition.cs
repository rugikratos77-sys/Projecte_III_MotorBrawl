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

    private const float RoadBladeRadius = 2.65f;
    private const float DerbyBladeRadius = 3.25f;

    /// <summary>
    /// F-181: Checks whether a rival car sits anywhere along the deployed Spatula blade segment
    /// (from the caster's front bumper out through the spatula tip) so close-range bumper scoops
    /// AND tip hits both connect reliably in Road Mode, Derby Arena, Toilet Arena, and Race Mode!
    /// </summary>
    private bool IsRivalInSpatulaZone(Transform otherPlayer, Vector3 tipPos, float reach, bool isDerby)
    {
        if (otherPlayer == null) return false;
        Vector3 rivalPos = otherPlayer.position;

        // Vertical separation guard (ignore cars already launched way overhead or fallen into the void)
        if (Mathf.Abs(rivalPos.y - transform.position.y) > 3.6f)
            return false;

        // 1. Classic tip proximity check (planar distance so minor suspension height never causes misses)
        Vector2 tipXZ = new Vector2(tipPos.x, tipPos.z);
        Vector2 rivalXZ = new Vector2(rivalPos.x, rivalPos.z);
        if (Vector2.Distance(tipXZ, rivalXZ) <= reach)
            return true;

        // 2. Full blade segment check (from caster bumper out to spatula tip!)
        Transform originT = localPlayer != null ? localPlayer.transform : transform;
        Vector3 fwd = originT.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 bladeStart = originT.position + fwd * 1.1f;
        Vector2 a = new Vector2(bladeStart.x, bladeStart.z);
        Vector2 b = tipXZ;
        Vector2 ab = b - a;
        float abLenSq = ab.sqrMagnitude;
        float bladeRadius = isDerby ? DerbyBladeRadius : RoadBladeRadius;
        if (abLenSq > 0.01f)
        {
            float t = Mathf.Clamp01(Vector2.Dot(rivalXZ - a, ab) / abLenSq);
            Vector2 closest = a + ab * t;
            if (Vector2.Distance(rivalXZ, closest) <= bladeRadius)
                return true;
        }

        // 3. Direct front-bumper scoop cone (guarantees head-on or side-by-side spatula scoops never whiff!)
        Vector3 rel = rivalPos - originT.position;
        rel.y = 0f;
        float fwdDist = Vector3.Dot(rel, fwd);
        float maxScoopFwd = isDerby ? 5.6f : 4.4f;
        if (fwdDist >= 0.4f && fwdDist <= maxScoopFwd)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float latDist = Mathf.Abs(Vector3.Dot(rel, right));
            if (latDist <= (isDerby ? 2.85f : 2.35f))
                return true;
        }

        return false;
    }

    public void ThrowPlayer()
    {
        PlayersManager pm = ResolvePlayersManager();
        if (pm == null || pm.players == null) return;
        if (localPlayer == null) localPlayer = GetComponentInParent<PlayerVehicleScript>();

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float reach = isDerby ? DISTANCE * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaReachMultiplier : (DISTANCE * 1.35f);
        bool flungAny = false;
        Vector3 tipPos = GetTipPosition();

        for (int i = 0; i < pm.players.Length; i++)
        {
            Transform otherPlayer = pm.GetPlayer(i);
            if (otherPlayer == null || !otherPlayer.gameObject.activeInHierarchy) continue;
            if (localPlayer != null && (otherPlayer == localPlayer.transform || i == localPlayer.playerNum)) continue;
            if (IsRivalInSpatulaZone(otherPlayer, tipPos, reach, isDerby))
            {
                PlayerVehicleScript otherPv = otherPlayer.GetComponent<PlayerVehicleScript>();
                Rigidbody otherRb = otherPv != null ? otherPv.vehicleRB : otherPlayer.GetComponent<Rigidbody>();
                if (otherRb == null || otherRb.isKinematic) continue;

                Transform originT = localPlayer != null ? localPlayer.transform : transform;
                Vector3 flingDir = otherPlayer.position - originT.position;
                flingDir.y = 0f;
                if (flingDir.sqrMagnitude < 0.01f) flingDir = originT.forward;
                flingDir.Normalize();

                if (isDerby)
                {
                    // F-030: Derby Spatula launches flipped rivals across a huge distance with flight stun & flip spin!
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
                    // F-181 / F-182: Road Mode Spatula flips rivals UP and BACKWARD over the caster toward
                    // the scrolling camera's rear kill zone while preserving the crisp pancake-flip arc & tumble!
                    Vector3 backwardDir = -originT.forward;
                    GameObject camTarget = GameObject.FindGameObjectWithTag("CameraObjective");
                    if (camTarget != null)
                    {
                        Vector3 roadBack = -camTarget.transform.forward;
                        roadBack.y = 0f;
                        if (roadBack.sqrMagnitude > 0.001f)
                            backwardDir = roadBack.normalized;
                    }
                    backwardDir.y = 0f;
                    if (backwardDir.sqrMagnitude < 0.001f) backwardDir = Vector3.back;
                    backwardDir.Normalize();

                    otherRb.velocity = new Vector3(
                        backwardDir.x * 16.5f,
                        Mathf.Max(JUMPSPEED * 8.8f, 22.0f),
                        backwardDir.z * 16.5f);
                    otherRb.angularVelocity += new Vector3(
                        Random.Range(-6f, 6f),
                        Random.Range(-8f, 8f),
                        Random.Range(-6f, 6f));
                    if (otherPv != null)
                        otherPv.ApplyDerbyKnockbackStun(0.65f);
                    flungAny = true;
                }
            }
        }

        if (flungAny)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.Play_SFX("JumpSpring_SFX", 1.15f);
                AudioManager.Instance.Play_SFX("Hit_SFX", 1.10f);
            }
            if (isDerby)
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
    }

    public bool CanThrowPlayer()
    {
        PlayersManager pm = ResolvePlayersManager();
        if (pm == null || pm.players == null) return false;
        if (localPlayer == null) localPlayer = GetComponentInParent<PlayerVehicleScript>();

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float reach = isDerby ? DISTANCE * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaReachMultiplier : (DISTANCE * 1.35f);
        Vector3 tipPos = GetTipPosition();

        for (int i = 0; i < pm.players.Length; i++)
        {
            Transform otherPlayer = pm.GetPlayer(i);
            if (otherPlayer == null || !otherPlayer.gameObject.activeInHierarchy) continue;
            if (localPlayer != null && (otherPlayer == localPlayer.transform || i == localPlayer.playerNum)) continue;
            if (IsRivalInSpatulaZone(otherPlayer, tipPos, reach, isDerby))
            {
                return true;
            }
        }

        return false;
    }
}
