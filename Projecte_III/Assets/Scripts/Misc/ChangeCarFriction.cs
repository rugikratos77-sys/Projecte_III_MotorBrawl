using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChangeCarFriction : MonoBehaviour
{
    [SerializeField] float angularDrag = 3;
    [SerializeField] float maxSpeed;

    //List<PlayerVehicleScript> collidingPlayers = new List<PlayerVehicleScript>();
    //List<Rigidbody> collidingPlayersRB = new List<Rigidbody>();

    private void OnTriggerEnter(Collider other)
    {
        if (MotorBrawl.Core.GameModeConfig.IsRaceMode) return;
        if (other != null && other.CompareTag("PlayerVehicle"))
        {
            PlayerVehicleScript currPlayer = other.GetComponentInParent<PlayerVehicleScript>();
            if (currPlayer != null)
            {
                currPlayer.speedIncrementEnabled = true;
                currPlayer.vehicleMaxSpeed = maxSpeed;
            }
            Rigidbody currPlayerRB = other.GetComponentInParent<Rigidbody>();
            if (currPlayerRB != null)
                currPlayerRB.angularDrag = angularDrag;
        }
    }
    private void OnTriggerExit(Collider other)
    {
        if (other != null && other.CompareTag("PlayerVehicle"))
        {
            PlayerVehicleScript currPlayer = other.GetComponentInParent<PlayerVehicleScript>();
            if (currPlayer != null)
            {
                currPlayer.vehicleMaxSpeed = currPlayer.savedMaxSpeed;
                currPlayer.speedIncrementEnabled = false;
                Rigidbody currPlayerRB = other.GetComponentInParent<Rigidbody>();
                if (currPlayerRB != null)
                    currPlayerRB.angularDrag = currPlayer.savedAngularDrag;
            }
        }
    }

}
