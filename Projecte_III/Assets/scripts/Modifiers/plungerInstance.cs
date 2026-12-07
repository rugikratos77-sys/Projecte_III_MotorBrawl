using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

public class plungerInstance : MonoBehaviour
{
    public int playerNum;
    public Vector3 normalDir;
    public bool destroyPlunger;
    public Transform quadTarget;
    [SerializeField] Rigidbody body;
    [SerializeField] internal float plungerVelocity = 46f;
    [SerializeField] private float plungerSpeedLerp = 8f;
    public bool plungerHit;
    public GameObject playerShotPlunger;
    private GameObject otherQuad;
    Quaternion startRot;
    Quaternion endQuad;
    float timerDestroy = 3.0f;
    float flightElapsed = 0f;
    private bool prepareToDestroy;
    private string collisionTag = "";
    private LineRenderer line;
    private Vector3 launchDir;
    private float effectiveSpeed;

    private void Start()
    {
        line = GetComponent<LineRenderer>();
        if (body == null) body = GetComponent<Rigidbody>();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Plunger_Hit_SFX");

        launchDir = new Vector3(normalDir.x, 0f, normalDir.z);
        if (launchDir.sqrMagnitude < 0.001f)
            launchDir = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (launchDir.sqrMagnitude < 0.001f)
            launchDir = Vector3.forward;
        launchDir.Normalize();

        startRot = Quaternion.LookRotation(launchDir, Vector3.up);
        transform.rotation = startRot;

        bool isDerby = GameModeConfig.IsDerbyArena;
        float speedMult = isDerby ? Mathf.Min(DerbyArenaEngine.DerbyPlungerSpeedMultiplier, 1.35f) : 1f;
        float baseVel = Mathf.Clamp(plungerVelocity > 1f ? plungerVelocity : 36f, 28f, 38f);
        effectiveSpeed = baseVel * speedMult;

        if (body != null)
        {
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.useGravity = false; // level flight initially so plunger never slams into asphalt 3m away
            body.angularVelocity = Vector3.zero;
            body.velocity = launchDir * effectiveSpeed + Vector3.up * 0.65f;
        }
    }

    private void FixedUpdate()
    {
        if (plungerHit || destroyPlunger || body == null) return;

        flightElapsed += Time.fixedDeltaTime;

        // After 0.38s of crisp level flight, enable gentle gravity so missed shots arc down naturally
        if (flightElapsed > 0.38f && !body.useGravity)
            body.useGravity = true;

        // Generous forward spherecast during high-speed flight so plungers latch reliably onto rival cars
        float castDist = Mathf.Max(2.0f, body.velocity.magnitude * Time.fixedDeltaTime * 1.45f);
        Vector3 castDir = body.velocity.sqrMagnitude > 0.1f ? body.velocity.normalized : launchDir;
        RaycastHit[] hits = Physics.SphereCastAll(transform.position, 1.15f, castDir, castDist, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        Transform bestRival = null;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || IsIgnoredCollider(col)) continue;

            PlayerVehicleScript rival = Decals.ResolvePlayer(col);
            if (rival != null && !IsShooterCar(rival.gameObject))
            {
                if (hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    bestRival = rival.transform;
                }
            }
        }

        if (bestRival != null)
        {
            transform.position = bestRival.position + Vector3.up * 0.5f;
            HandleCollision(bestRival);
        }
    }

    private void Update()
    {
        if (playerShotPlunger == null)
        {
            Destroy(gameObject);
            return;
        }

        if (line != null && transform.childCount > 1)
        {
            line.SetPosition(0, transform.GetChild(1).position);
            line.SetPosition(1, playerShotPlunger.transform.position + Vector3.up * 0.5f);
        }

        bool isDerby = GameModeConfig.IsDerbyArena;
        float maxTetherRange = isDerby ? 22f * DerbyArenaEngine.DerbyPlungerRangeMultiplier : 22f;
        float yankSpeed = isDerby ? 12f * DerbyArenaEngine.DerbyPlungerYankMultiplier : 9.5f;

        if (quadTarget != null && !plungerHit)
        {
            transform.position = Vector3.Lerp(transform.position, quadTarget.position, Time.deltaTime * (isDerby ? 15f : 10f));
            if (Vector3.Distance(transform.position, quadTarget.position) < 2.8f)
                HandleCollision(quadTarget);
        }

        float distToShooter = Vector3.Distance(transform.position, playerShotPlunger.transform.position);

        if (plungerHit && !destroyPlunger)
        {
            timerDestroy -= Time.deltaTime;
            if (timerDestroy <= 0f || prepareToDestroy || distToShooter >= maxTetherRange + 8f)
                destroyPlunger = true;

            if (otherQuad != null)
            {
                transform.position = otherQuad.transform.position + Vector3.up * 0.45f;
                PlayerVehicleScript otherPv = otherQuad.GetComponent<PlayerVehicleScript>();
                Rigidbody otherQuadRB = otherPv != null ? otherPv.vehicleRB : otherQuad.GetComponent<Rigidbody>();

                if (otherQuadRB != null && !otherQuadRB.isKinematic)
                {
                    Vector3 toShooter = playerShotPlunger.transform.position - otherQuad.transform.position;
                    toShooter.y = 0f;
                    if (toShooter.sqrMagnitude > 0.01f)
                    {
                        toShooter.Normalize();
                        if (otherPv != null && isDerby)
                            otherPv.ApplyDerbyKnockbackStun(0.16f);
                        otherQuadRB.velocity = new Vector3(toShooter.x * yankSpeed, otherQuadRB.velocity.y, toShooter.z * yankSpeed);
                    }
                }

                if (distToShooter <= 2.6f || distToShooter >= maxTetherRange + 8f)
                    destroyPlunger = true;
            }
            else if (distToShooter > 4.0f && !collisionTag.Equals("ground") && !collisionTag.Equals("Road"))
            {
                Rigidbody playerRB = playerShotPlunger.GetComponent<Rigidbody>();
                if (playerRB != null && !playerRB.isKinematic)
                {
                    Vector3 toAnchor = transform.position - playerShotPlunger.transform.position;
                    toAnchor.y = 0f;
                    if (toAnchor.sqrMagnitude > 0.01f)
                    {
                        toAnchor.Normalize();
                        float pullBoost = isDerby ? 14f : 10f;
                        playerRB.velocity = new Vector3(
                            Mathf.Lerp(playerRB.velocity.x, toAnchor.x * pullBoost, Time.deltaTime * 6f),
                            playerRB.velocity.y,
                            Mathf.Lerp(playerRB.velocity.z, toAnchor.z * pullBoost, Time.deltaTime * 6f));
                    }
                }
            }
            else
            {
                // Stuck in ground/road or reached anchor -> retract cleanly
                if (timerDestroy < 2.2f || distToShooter <= 4.0f)
                    destroyPlunger = true;
            }

            if (body != null)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
        else if (!destroyPlunger)
        {
            if (distToShooter > maxTetherRange)
                destroyPlunger = true;
            else
                transform.rotation = startRot;
        }
        else
        {
            if (otherQuad != null)
            {
                PlayerVehicleScript otherPv = otherQuad.GetComponent<PlayerVehicleScript>();
                if (otherPv != null)
                    otherPv.vehicleMaxSpeed = otherPv.savedMaxSpeed;
            }

            float shrink = Time.deltaTime * 3.5f;
            transform.localScale -= new Vector3(shrink, shrink, shrink);
            if (transform.localScale.x <= 0.15f)
                Destroy(gameObject);
        }
    }

    private bool IsShooterCar(GameObject go)
    {
        if (go == null || playerShotPlunger == null) return false;
        if (go == playerShotPlunger) return true;
        Transform shooterRoot = playerShotPlunger.transform.parent != null ? playerShotPlunger.transform.parent : playerShotPlunger.transform;
        return go.transform.IsChildOf(shooterRoot);
    }

    private bool IsIgnoredCollider(Collider col)
    {
        if (col == null || col.isTrigger) return true;
        if (IsShooterCar(col.gameObject)) return true;

        string t = col.tag;
        if (t == "Decal" || t == "Oil" || t == "Painting" || t == "CamLimit" || t == "TopCollider" || t == "Plunger")
            return true;

        return false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (plungerHit || collision == null || collision.collider == null) return;
        if (IsIgnoredCollider(collision.collider)) return;

        PlayerVehicleScript rival = Decals.ResolvePlayer(collision.collider);
        if (rival != null)
        {
            if (IsShooterCar(rival.gameObject)) return;
            HandleCollision(rival.transform);
            return;
        }

        HandleCollision(collision.transform);
    }

    private void HandleCollision(Transform collision)
    {
        if (plungerHit || collision == null) return;
        if (IsShooterCar(collision.gameObject)) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Plunger_Arrived_SFX");

        collisionTag = collision.gameObject.tag;

        PlayerVehicleScript rival = collision.GetComponentInParent<PlayerVehicleScript>() ?? collision.GetComponent<PlayerVehicleScript>();
        if (rival != null && !IsShooterCar(rival.gameObject))
        {
            quadTarget = null;
            otherQuad = rival.gameObject;
            collisionTag = "PlayerVehicle";
        }

        if (body != null)
        {
            body.useGravity = false;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        endQuad = startRot;
        plungerHit = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;
        if (other.name.Contains("Umbrella"))
        {
            quadTarget = null;
            otherQuad = null;
        }
        if (other.CompareTag("Death Zone"))
            Destroy(gameObject);
    }
}
