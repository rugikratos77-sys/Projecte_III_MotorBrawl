using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PuddleObstacleScript : MonoBehaviour
{
    const float INIT_ANGULAR_DRAG = 5.0f;

    [SerializeField] float puddleFricction = 9999.9f;
    [SerializeField] float angularDragIncrease = 0.01f;
    [SerializeField] float maxSpeedIncrease = 999.9f;
    
    //class PlayerData
    //{
    //    public Rigidbody rb;
    //    public Vector3 lastPos = Vector3.zero;
    //    public Vector3 currDir = Vector3.zero;
    //    public PlayerData(Rigidbody _rb) { rb = _rb; }
    //}
    //List<PlayerData> playersData = new List<PlayerData>();
    List<Rigidbody> playersRB = new List<Rigidbody>();
    //float initMaxSpeed, initMaxAngularSpeed;

    void Start()
    {
        transform.rotation = Quaternion.Euler(-90.0f, Random.Range(0.0f, 360.0f), 0.0f);

        // F-050: Warn players in Road Mode when a slipping floor puddle is approaching just off-screen
        GameObject hudObj = GameObject.Find("HUD");
        Transform warnT = hudObj != null ? hudObj.transform.Find("MapEventWarning") : null;
        MapWarningObstacle warningSystem = warnT != null ? warnT.GetComponent<MapWarningObstacle>() : null;
        if (warningSystem != null)
        {
            warningSystem.RegisterTrackedObstacle(
                transform,
                "SLIP!",
                MotorBrawl.Visuals.CartoonUITheme.ArcadeBlue);
        }
    }

    private void FixedUpdate()
    {
        //if(playersRB.Count > 0)
        //{
        //    for (int i = 0; i < playersRB.Count; i++)
        //    {
        //        playersRB[i].AddForce(playersRB[i].velocity * puddleFricction, ForceMode.Force);
        //    }
        //}

    }


    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("PlayerVehicle") || other.CompareTag("vehicleElement"))
        {
            PlayerVehicleScript playerScript = Decals.ResolvePlayer(other);
            if (playerScript != null)
            {
                // F-152: Softer puddle slip in Road Mode and shorter slip duration in Arena Mode
                playerScript.ApplyPuddleSlip(MotorBrawl.Core.GameModeConfig.IsDerbyArena ? 0.65f : 0.75f);
            }
        }
        if (other.CompareTag("VoidObstacle") && transform.parent != null)
        {
            Destroy(transform.parent.gameObject);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("PlayerVehicle") || other.CompareTag("vehicleElement"))
        {
            PlayerVehicleScript playerScript = Decals.ResolvePlayer(other);
            if (playerScript != null)
            {
                playerScript.ApplyPuddleSlip(MotorBrawl.Core.GameModeConfig.IsDerbyArena ? 0.45f : 0.50f);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("PlayerVehicle") || other.CompareTag("vehicleElement"))
        {
            PlayerVehicleScript playerScript = Decals.ResolvePlayer(other);
            if (playerScript != null)
            {
                Rigidbody playerRB = playerScript.GetComponent<Rigidbody>();
                if (playerRB != null)
                    playerRB.angularDrag = playerScript.savedAngularDrag;
                playerScript.TrimPuddleSlipOnExit();
            }
        }
    }
}
