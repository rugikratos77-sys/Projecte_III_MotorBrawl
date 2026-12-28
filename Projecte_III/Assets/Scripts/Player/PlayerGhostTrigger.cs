using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerGhostTrigger : MonoBehaviour
{
    VehicleTriggerAndCollisionEvents playerEvents;
    Rigidbody playerRB;
    PlayerVehicleScript playerScript;

    Vector3 currDir = Vector3.zero;

    readonly HashSet<Collider> activePlayerColliders = new HashSet<Collider>();
    readonly List<Collider> pruneBuffer = new List<Collider>(4);

    private void Start()
    {
        if (transform.parent != null && transform.parent.parent != null)
        {
            playerEvents = transform.parent.parent.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (playerEvents != null)
            {
                playerRB = playerEvents.GetComponent<Rigidbody>();
                playerScript = playerEvents.GetComponent<PlayerVehicleScript>();
            }
        }
    }

    private void OnDisable()
    {
        ClearOverlapState();
    }

    private void Update()
    {
        if (activePlayerColliders.Count == 0) return;

        pruneBuffer.Clear();
        foreach (Collider col in activePlayerColliders)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
                pruneBuffer.Add(col);
        }
        for (int i = 0; i < pruneBuffer.Count; i++)
            activePlayerColliders.Remove(pruneBuffer[i]);

        if (activePlayerColliders.Count == 0 || (playerEvents != null && !playerEvents.inmunity))
        {
            ClearOverlapState();
        }
    }

    private void ClearOverlapState()
    {
        bool hadOverlap = activePlayerColliders.Count > 0;
        activePlayerColliders.Clear();
        if (hadOverlap)
        {
            if (playerScript != null) playerScript.dash = false;
            if (playerEvents != null) playerEvents.StopGhost = true;
        }
    }

    private static bool IsPlayerTag(Collider other)
    {
        return other.CompareTag("Player") || other.CompareTag("PlayerVehicle") || other.CompareTag("Player2");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (MotorBrawl.Core.GameModeConfig.IsScrapMode) return;
        if (playerEvents == null || other == null) return;
        if (playerEvents.inmunity && IsPlayerTag(other))
        {
            activePlayerColliders.Add(other);
            playerEvents.StopGhost = false;
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (MotorBrawl.Core.GameModeConfig.IsScrapMode) return;
        if (playerEvents == null || playerScript == null || playerRB == null || other == null) return;
        if (playerEvents.inmunity && IsPlayerTag(other))
        {
            activePlayerColliders.Add(other);
            if (playerEvents.TimerRespawn < 0.5f && !playerRB.isKinematic)
            {
                playerScript.dash = true;
                float _speed = 10;
                currDir += -(transform.position - other.transform.position) * Time.deltaTime;
                currDir = new Vector3(currDir.x, 0.0f, 0.0f).normalized;
                Vector3 dirLocal = transform.InverseTransformDirection(currDir);
                playerRB.velocity = transform.TransformDirection(dirLocal.x * _speed, dirLocal.y * _speed, transform.InverseTransformDirection(playerRB.velocity).z);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (playerEvents == null || other == null) return;
        if (activePlayerColliders.Remove(other) && activePlayerColliders.Count == 0)
        {
            if (playerScript != null) playerScript.dash = false;
            playerEvents.StopGhost = true;
        }
    }
}
