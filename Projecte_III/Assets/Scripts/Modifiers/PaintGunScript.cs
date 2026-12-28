using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Modifiers;
using UnityEngine;

public class PaintGunScript : MonoBehaviour
{
    [SerializeField] GameObject prefab;
    [SerializeField] GameObject model;
    [SerializeField] Transform bulletOrigin;
    [SerializeField] float timeActive = 0.65f;
    [SerializeField] float rechargeTime = 5;
    [SerializeField] Utils.MinMaxFloat force = new Utils.MinMaxFloat(18, 24);
    [SerializeField] Utils.MinMaxFloat timeDiff = new Utils.MinMaxFloat(0.02f, 0.05f);
    [SerializeField] Utils.MinMaxFloat size = new Utils.MinMaxFloat(0.35f, 0.7f);
    [SerializeField] Utils.MinMaxVec3 dirDiff = new Utils.MinMaxVec3(-Vector3.one, Vector3.one);

    float gunSizeIncSpeed = 30.0f;
    Vector3 originalModelSize = Vector3.one;
    internal Transform originTransform;
    private Coroutine _shootRoutine;
    private Vector3? _overrideWorldAimDir;

    void Start()
    {
        if (model != null)
        {
            originalModelSize = model.transform.localScale;
            if (originalModelSize.sqrMagnitude < 0.001f)
                originalModelSize = Vector3.one * 2f;
            model.transform.localScale = Vector3.zero;
            model.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (_shootRoutine != null)
        {
            StopCoroutine(_shootRoutine);
            _shootRoutine = null;
        }
        if (model != null)
        {
            model.transform.localScale = Vector3.zero;
            model.SetActive(false);
        }
    }

    public void Activate()
    {
        _overrideWorldAimDir = null;
        if (_shootRoutine != null)
            StopCoroutine(_shootRoutine);
        _shootRoutine = StartCoroutine(ShootGun());
    }

    public void ActivateInDirection(Vector3 worldDir)
    {
        Vector3 flat = new Vector3(worldDir.x, 0f, worldDir.z);
        _overrideWorldAimDir = flat.sqrMagnitude > 0.0001f ? flat.normalized : (Vector3?)null;
        if (_overrideWorldAimDir.HasValue)
            transform.rotation = Quaternion.LookRotation(_overrideWorldAimDir.Value, Vector3.up);

        if (_shootRoutine != null)
            StopCoroutine(_shootRoutine);
        _shootRoutine = StartCoroutine(ShootGun());
    }

    IEnumerator ShootGun()
    {
        if (prefab == null)
        {
            _shootRoutine = null;
            yield break;
        }

        if (model != null)
        {
            model.SetActive(true);
            model.transform.localScale = Vector3.zero;
            float openElapsed = 0f;
            while (model.transform.localScale.x < originalModelSize.x - 0.1f && openElapsed < 0.25f)
            {
                openElapsed += Time.deltaTime;
                yield return null;
                model.transform.localScale = Vector3.Lerp(model.transform.localScale, originalModelSize, Time.deltaTime * gunSizeIncSpeed);
            }
            model.transform.localScale = originalModelSize;
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("PaintGun_SFX");

        bool isDerby = GameModeConfig.IsDerbyArena;
        float forceMult = isDerby ? DerbyArenaEngine.DerbyPaintForceMultiplier : 1f;
        float scaleMult = isDerby ? DerbyArenaEngine.DerbyPaintScaleMultiplier : 1f;
        float rateDiv = isDerby ? DerbyArenaEngine.DerbyPaintFireRateMultiplier : 1f;

        PlayerVehicleScript ownerCar = originTransform != null
            ? (originTransform.GetComponentInParent<PlayerVehicleScript>() ?? originTransform.GetComponent<PlayerVehicleScript>())
            : GetComponentInParent<PlayerVehicleScript>();
        int colorIdx = ownerCar != null ? ownerCar.playerNum : 0;
        Collider[] shooterCols = null;
        if (ownerCar != null)
        {
            Transform shooterRoot = ownerCar.transform.parent != null ? ownerCar.transform.parent : ownerCar.transform;
            shooterCols = shooterRoot.GetComponentsInChildren<Collider>(true);
        }

        float effectiveDuration = Mathf.Max(0.45f, timeActive);
        float currTime = 0.0f;
        int shotCount = 0;

        while (currTime < effectiveDuration && shotCount < 32)
        {
            shotCount++;
            Vector3 aimForward;
            if (_overrideWorldAimDir.HasValue)
            {
                aimForward = _overrideWorldAimDir.Value;
                transform.rotation = Quaternion.LookRotation(aimForward, Vector3.up);
            }
            else
            {
                aimForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
                if (aimForward.sqrMagnitude < 0.001f) aimForward = transform.forward;
                aimForward.Normalize();
            }
            Vector3 aimRight = Vector3.Cross(Vector3.up, aimForward).normalized;

            // F-033: Spawn paint droplets cleanly outside the shooter's bumper so firing NEVER paints
            // the shooter's own car or puddles directly underneath the shooter's wheels!
            Vector3 spawnPos;
            if (ownerCar != null)
            {
                spawnPos = ownerCar.transform.position + aimForward * 2.35f + Vector3.up * 0.72f;
            }
            else if (bulletOrigin != null)
            {
                spawnPos = bulletOrigin.position + aimForward * 0.85f;
            }
            else
            {
                spawnPos = transform.position + aimForward * 2.15f + Vector3.up * 0.65f;
            }

            GameObject currBullet = GameObject.Instantiate(prefab, spawnPos, Quaternion.identity);
            if (shooterCols != null)
            {
                Collider[] bulletCols = currBullet.GetComponentsInChildren<Collider>(true);
                for (int bi = 0; bi < bulletCols.Length; bi++)
                {
                    Collider bc = bulletCols[bi];
                    if (bc == null || !bc.enabled) continue;
                    for (int si = 0; si < shooterCols.Length; si++)
                    {
                        Collider sc = shooterCols[si];
                        if (sc == null || !sc.enabled) continue;
                        Physics.IgnoreCollision(bc, sc, true);
                    }
                }
            }
            PaintBulletScript pbs = currBullet.GetComponent<PaintBulletScript>();
            if (pbs != null)
            {
                pbs.SetOriginTransform(ownerCar != null ? ownerCar.transform : (originTransform != null ? originTransform : transform));
                pbs.SetColorIndex(colorIdx);
            }

            float newScale = Mathf.Clamp(size.GetRndValue(), 0.35f, 0.72f) * scaleMult;
            currBullet.transform.localScale = new Vector3(newScale, newScale, newScale);

            MeshRenderer bulletMr = currBullet.GetComponent<MeshRenderer>();
            if (bulletMr != null)
                bulletMr.sharedMaterial = ModifierSplatVisuals.GetPaintBulletMaterial(colorIdx);

            // Symmetric fan spread around aimForward so paint hits rivals and coats the floor 4m..16m ahead
            // without splashing directly under the shooter's wheels!
            float lateralSpread = Random.Range(-0.24f, 0.24f);
            float verticalArc = (shotCount % 2 == 0)
                ? Random.Range(-0.08f, -0.02f)
                : Random.Range(-0.01f, 0.06f);
            Vector3 launchDir = (aimForward + aimRight * lateralSpread + Vector3.up * verticalArc).normalized;
            float clampedForceMult = isDerby ? Mathf.Min(forceMult, 1.22f) : 1f;
            float launchSpeed = Random.Range(10.5f, 16.5f) * clampedForceMult;

            Rigidbody rb = currBullet.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.velocity = launchDir * launchSpeed;
            }

            float timeInc = Mathf.Clamp(timeDiff.GetRndValue() / rateDiv, 0.025f, 0.07f);
            currTime += timeInc;
            yield return new WaitForSeconds(timeInc);
        }

        if (model != null)
        {
            float closeElapsed = 0f;
            while (model.transform.localScale.x > 0.1f && closeElapsed < 0.25f)
            {
                closeElapsed += Time.deltaTime;
                yield return null;
                model.transform.localScale = Vector3.Lerp(model.transform.localScale, Vector3.zero, Time.deltaTime * gunSizeIncSpeed);
            }
            model.SetActive(false);
        }

        _shootRoutine = null;
    }
}
