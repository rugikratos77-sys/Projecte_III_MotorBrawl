using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Modifiers;
using UnityEngine;

public class OilGunScript : MonoBehaviour
{
    [SerializeField] GameObject prefab;
    [SerializeField] int dropsAmount = 20;
    [SerializeField] float disableTime = 5.0f;
    [SerializeField] Utils.MinMaxFloat force = new Utils.MinMaxFloat(6, 9);
    [SerializeField] Utils.MinMaxFloat size = new Utils.MinMaxFloat(0.45f, 0.85f);
    [SerializeField] Utils.MinMaxVec3 dirDiff = new Utils.MinMaxVec3(-Vector3.one, Vector3.one);

    internal Transform originTransform;

    public void Activate()
    {
        ActivateInternal(null);
    }

    public void ActivateInDirection(Vector3 worldDir)
    {
        ActivateInternal(worldDir);
    }

    private void ActivateInternal(Vector3? overrideWorldDir)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("OilPuddle_SFX");

        if (prefab == null) return;

        bool isDerbyOnly = GameModeConfig.IsDerbyArenaMapOnly;
        bool isRace = GameModeConfig.IsRaceMode;
        int count = isDerbyOnly
            ? Mathf.RoundToInt(dropsAmount * DerbyArenaEngine.DerbyOilDropsMultiplier)
            : (isRace ? Mathf.RoundToInt(dropsAmount * 0.65f) : dropsAmount);
        count = Mathf.Clamp(count, 8, 28);
        float forceMult = isDerbyOnly ? DerbyArenaEngine.DerbyOilForceMultiplier : 1f;
        float scaleMult = isDerbyOnly ? DerbyArenaEngine.DerbyOilScaleMultiplier : (isRace ? 0.80f : 1f);

        PlayerVehicleScript ownerCar = originTransform != null
            ? (originTransform.GetComponentInParent<PlayerVehicleScript>() ?? originTransform.GetComponent<PlayerVehicleScript>())
            : GetComponentInParent<PlayerVehicleScript>();

        // F-022: In Derby Mode human directional throws can aim Oil along the camera looking direction;
        // Road Mode and AI bots keep spraying behind the car.
        Vector3 sprayForward;
        if (overrideWorldDir.HasValue && new Vector3(overrideWorldDir.Value.x, 0f, overrideWorldDir.Value.z).sqrMagnitude > 0.0001f)
            sprayForward = new Vector3(overrideWorldDir.Value.x, 0f, overrideWorldDir.Value.z);
        else
            sprayForward = ownerCar != null ? -ownerCar.transform.forward : transform.forward;
        sprayForward.y = 0f;
        if (sprayForward.sqrMagnitude < 0.001f) sprayForward = Vector3.back;
        sprayForward.Normalize();
        Vector3 sprayRight = Vector3.Cross(Vector3.up, sprayForward).normalized;

        Vector3 baseSpawnPos = ownerCar != null
            ? ownerCar.transform.position + sprayForward * 2.1f + Vector3.up * 0.65f
            : transform.position + Vector3.up * 0.55f;

        Material oilBulletMat = ModifierSplatVisuals.GetOilBulletMaterial();

        for (int i = 0; i < count; i++)
        {
            Vector3 jitter = sprayRight * Random.Range(-0.55f, 0.55f) + sprayForward * Random.Range(-0.25f, 0.35f);
            GameObject currBullet = GameObject.Instantiate(prefab, baseSpawnPos + jitter, Quaternion.identity);

            OilBulletScript obs = currBullet.GetComponent<OilBulletScript>();
            if (obs != null)
                obs.SetOriginTransform(originTransform != null ? originTransform : (ownerCar != null ? ownerCar.transform : transform));

            float newScale = Mathf.Clamp(size.GetRndValue(), 0.40f, 0.80f) * scaleMult;
            currBullet.transform.localScale = new Vector3(newScale, newScale, newScale);

            MeshRenderer bulletMr = currBullet.GetComponent<MeshRenderer>();
            if (bulletMr != null)
                bulletMr.sharedMaterial = oilBulletMat;

            // Fan-shaped rear splash arc so oil forms a wide, unmistakable slick puddle behind the car
            float sideSpread = Random.Range(-0.75f, 0.75f);
            float forwardSpread = Random.Range(0.45f, 1.15f);
            float upArc = Random.Range(0.35f, 0.85f);
            Vector3 launchDir = (sprayForward * forwardSpread + sprayRight * sideSpread + Vector3.up * upArc).normalized;
            float launchSpeed = Mathf.Clamp(force.GetRndValue(), 5.5f, 9.5f) * forceMult;

            Rigidbody rb = currBullet.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.velocity = launchDir * launchSpeed;
            }
        }
    }
}
