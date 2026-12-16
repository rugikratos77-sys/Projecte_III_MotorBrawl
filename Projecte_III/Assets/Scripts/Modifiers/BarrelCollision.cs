using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BarrelCollision : MonoBehaviour
{
    BarrelScript barrel;

    [SerializeField] float pushForce = 2.0f;
    [SerializeField] float collisionTimedown = 1.0f;
    bool _triggered = false;

    private static bool IsPlayerCollider(Collider other)
    {
        return other.CompareTag("Player")
            || other.CompareTag("PlayerVehicle")
            || other.CompareTag("Player2");
    }

    private void Start()
    {
        barrel = transform.parent != null ? transform.parent.GetComponent<BarrelScript>() : GetComponentInParent<BarrelScript>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_triggered || other == null || !IsPlayerCollider(other))
            return;

        _triggered = true;

        ParticleSystem selfPs = GetComponent<ParticleSystem>();
        if (selfPs != null) selfPs.Play();

        VehicleTriggerAndCollisionEvents events = other.GetComponentInParent<VehicleTriggerAndCollisionEvents>();
        if (events != null)
            events.ApplyForce(pushForce, collisionTimedown);

        Transform vehicleRoot = other.transform.parent;
        if (vehicleRoot != null && vehicleRoot.childCount > 3 && vehicleRoot.GetChild(3).childCount > 5)
        {
            ParticleSystem brokenPs = vehicleRoot.GetChild(3).GetChild(5).GetComponent<ParticleSystem>();
            if (brokenPs != null) brokenPs.Play();
        }

        MeshCollider meshCol = GetComponent<MeshCollider>();
        if (meshCol != null && meshCol.enabled && other.enabled)
            Physics.IgnoreCollision(other, meshCol);

        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = false;

        if (barrel != null && barrel.GetType() == BarrelScript.BarrelType.EXPLOSIVE)
        {
            BarrelExplosion exp = transform.GetComponentInChildren<BarrelExplosion>(true);
            if (exp != null)
                exp.IgnoreTriggerCollider(other);

            barrel.Explode();
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX");
        }

        CapsuleCollider cap = GetComponent<CapsuleCollider>();
        if (cap != null) cap.enabled = false;
    }
}
