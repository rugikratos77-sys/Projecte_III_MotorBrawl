using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BarrelExplosion : MonoBehaviour
{
    [SerializeField] float maxPushForce = 0.0f;
    [SerializeField] float minPushForce = 0.0f;
    [SerializeField] float collisionTimedown = 1.0f;

    SpriteRenderer[] radius;
    SphereCollider _sphereCollider;
    readonly HashSet<Collider> _ignoredColliders = new HashSet<Collider>();

    float explosionTime = 2.0f;

    public void IgnoreTriggerCollider(Collider col)
    {
        if (col != null)
            _ignoredColliders.Add(col);
    }

    private static bool IsPlayerCollider(Collider other)
    {
        return other.CompareTag("Player")
            || other.CompareTag("PlayerVehicle")
            || other.CompareTag("Player2");
    }

    private void Start()
    {
        radius = GetComponentsInChildren<SpriteRenderer>();
        _sphereCollider = GetComponent<SphereCollider>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null || _ignoredColliders.Contains(other) || !IsPlayerCollider(other))
            return;

        _ignoredColliders.Add(other);

        if (_sphereCollider == null)
            _sphereCollider = GetComponent<SphereCollider>();

        float maxScale = Mathf.Max(
            Mathf.Abs(transform.lossyScale.x),
            Mathf.Abs(transform.lossyScale.y),
            Mathf.Abs(transform.lossyScale.z));
        float worldRadius = _sphereCollider != null ? _sphereCollider.radius * maxScale : 1f;
        if (worldRadius < 0.001f) worldRadius = 0.001f;

        float normalizedDist = Mathf.Clamp01(Vector3.Magnitude(other.transform.position - transform.position) / worldRadius);
        float currentForce = maxPushForce * (1f - normalizedDist) + minPushForce;

        VehicleTriggerAndCollisionEvents events = other.GetComponentInParent<VehicleTriggerAndCollisionEvents>();
        if (events != null)
            events.ApplyForce(currentForce, collisionTimedown);

        Transform vehicleRoot = other.transform.parent;
        if (vehicleRoot != null && vehicleRoot.childCount > 3 && vehicleRoot.GetChild(3).childCount > 5)
        {
            ParticleSystem brokenPs = vehicleRoot.GetChild(3).GetChild(5).GetComponent<ParticleSystem>();
            if (brokenPs != null) brokenPs.Play();
        }

        if (_sphereCollider != null && _sphereCollider.enabled && other.enabled)
            Physics.IgnoreCollision(other, _sphereCollider);
    }

    private void Update()
    {
        if (explosionTime < 0f)
        {
            Destroy(gameObject);
        }
        else if (explosionTime > 1.5f && radius != null)
        {
            for (int i = 0; i < radius.Length; i++)
            {
                if (radius[i] == null) continue;
                Color _curr = radius[i].color;
                _curr.a = Mathf.Lerp(1f, 0f, (2f - explosionTime) / 0.5f);
                radius[i].color = _curr;
            }
        }

        explosionTime -= Time.deltaTime;
    }
}
