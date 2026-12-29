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
    private Rigidbody _shooterRb;
    private PlayerVehicleScript _shooterPv;
    private PlayerVehicleScript _otherPv;
    private Rigidbody _otherRb;
    private Collider[] _plungerColliders;
    private bool _physicsDisabled;
    private static readonly RaycastHit[] _sphereHits = new RaycastHit[24];

    private void Start()
    {
        line = GetComponent<LineRenderer>();
        if (body == null) body = GetComponent<Rigidbody>();
        _plungerColliders = GetComponentsInChildren<Collider>(true);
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

        if (body != null && !body.isKinematic)
        {
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.useGravity = false; // level flight initially so plunger never slams into asphalt 3m away
            body.angularVelocity = Vector3.zero;
            body.velocity = launchDir * effectiveSpeed + Vector3.up * 0.65f;
        }
        if (playerShotPlunger != null)
        {
            _shooterRb = playerShotPlunger.GetComponent<Rigidbody>();
            _shooterPv = playerShotPlunger.GetComponent<PlayerVehicleScript>();
        }
        // F-227: Initialize LineRenderer endpoints on frame 0 so the prefab's baked (0,0,0)->(0,0,10) never flashes across the arena!
        UpdateRopeVisual();
    }

    private void DisablePlungerPhysics()
    {
        if (_physicsDisabled) return;
        _physicsDisabled = true;

        if (_plungerColliders == null)
            _plungerColliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < _plungerColliders.Length; i++)
        {
            if (_plungerColliders[i] != null)
                _plungerColliders[i].enabled = false;
        }

        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.useGravity = false;
            body.isKinematic = true;
        }
    }

    private void UpdateRopeVisual()
    {
        if (line == null) return;
        bool visible = !destroyPlunger && playerShotPlunger != null && playerShotPlunger.activeInHierarchy;
        if (line.enabled != visible)
            line.enabled = visible;
        if (!visible) return;

        Vector3 tipPos = transform.childCount > 1 ? transform.GetChild(1).position : transform.position;
        Vector3 carPos = playerShotPlunger.transform.position + Vector3.up * 0.5f;
        line.useWorldSpace = true;
        line.SetPosition(0, tipPos);
        line.SetPosition(1, carPos);
    }

    private void FixedUpdate()
    {
        if (destroyPlunger)
        {
            DisablePlungerPhysics();
            return;
        }

        if (plungerHit)
        {
            // F-227: Apply hooked-rival yank and Derby whip deterministically on FixedUpdate (never frame-rate-dependent Update!)
            TickLatchedPhysicsFixed();
            return;
        }

        if (body == null) return;

        flightElapsed += Time.fixedDeltaTime;

        // After 0.38s of crisp level flight, enable gentle gravity so missed shots arc down naturally
        if (flightElapsed > 0.38f && !body.useGravity)
            body.useGravity = true;

        // F-227: Start forward spherecast 0.8m behind the plunger so close-range rivals right at the bumper never get skipped!
        float castDist = Mathf.Max(2.0f, body.velocity.magnitude * Time.fixedDeltaTime * 1.45f) + 0.8f;
        Vector3 castDir = body.velocity.sqrMagnitude > 0.1f ? body.velocity.normalized : launchDir;
        Vector3 castOrigin = transform.position - castDir * 0.8f;
        int hitCount = Physics.SphereCastNonAlloc(castOrigin, 1.15f, castDir, _sphereHits, castDist, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        Transform bestRival = null;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _sphereHits[i].collider;
            if (col == null || IsIgnoredCollider(col)) continue;

            if (GameModeConfig.IsScrapMode)
            {
                var scrapEnemy = col.GetComponentInParent<MotorBrawl.Scrap.ScrapEnemyUnit>();
                if (scrapEnemy != null && scrapEnemy.IsActive && !ScrapCatalog.IsAlliedActor(scrapEnemy.Kind))
                {
                    if (_sphereHits[i].distance < closestDist)
                    {
                        closestDist = _sphereHits[i].distance;
                        bestRival = scrapEnemy.transform;
                    }
                }
                continue;
            }

            PlayerVehicleScript rival = Decals.ResolvePlayer(col);
            if (rival != null && !IsShooterCar(rival.gameObject))
            {
                if (_sphereHits[i].distance < closestDist)
                {
                    closestDist = _sphereHits[i].distance;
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

    private void TickLatchedPhysicsFixed()
    {
        if (playerShotPlunger == null || !playerShotPlunger.activeInHierarchy)
        {
            destroyPlunger = true;
            return;
        }

        bool isDerby = GameModeConfig.IsDerbyArena;
        if (isDerby && (playerShotPlunger.transform.position.y < -2.5f
            || MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(playerShotPlunger.transform)))
        {
            destroyPlunger = true;
            return;
        }

        float maxTetherRange = isDerby ? 22f * DerbyArenaEngine.DerbyPlungerRangeMultiplier : 22f;
        float yankSpeed = isDerby ? 12f * DerbyArenaEngine.DerbyPlungerYankMultiplier : 9.5f;

        if (otherQuad != null)
        {
            if (!otherQuad.activeInHierarchy || (isDerby && (otherQuad.transform.position.y < -2.5f
                || MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(otherQuad.transform))))
            {
                otherQuad = null;
                _otherPv = null;
                _otherRb = null;
                destroyPlunger = true;
                return;
            }

            transform.position = otherQuad.transform.position + Vector3.up * 0.45f;
            if (_otherPv == null) _otherPv = otherQuad.GetComponent<PlayerVehicleScript>();
            if (_otherRb == null) _otherRb = _otherPv != null ? _otherPv.vehicleRB : otherQuad.GetComponent<Rigidbody>();

            float distToShooter = Vector3.Distance(transform.position, playerShotPlunger.transform.position);
            if (_otherRb != null && !_otherRb.isKinematic)
            {
                Vector3 toShooter = playerShotPlunger.transform.position - otherQuad.transform.position;
                toShooter.y = 0f;
                if (toShooter.sqrMagnitude > 0.01f)
                {
                    toShooter.Normalize();
                    if (_otherPv != null && isDerby)
                    {
                        _otherPv.ApplyDerbyKnockbackStun(0.16f);
                        // F-185: Tag hooked rival so their high-speed yank never kamikaze-launches the shooter on collision!
                        _otherPv.MarkPlungerHookedBy(playerNum, 0.65f);
                    }

                    // F-185 / F-227: In Derby/Toilet Arena, trigger the whip-deflect cleanly right before bumper overlap
                    // (<= 4.6f, giving 1 full FixedUpdate step margin at 22 m/s) so PhysX NEVER slams the shooter backward!
                    if (isDerby && !MotorBrawl.Race.RaceCircuitManager.IsRaceActive && distToShooter <= 4.6f)
                    {
                        Vector3 impactAxis = toShooter; // rival -> shooter direction
                        Vector3 whipDir = -toShooter;
                        Vector3 shooterFwd = new Vector3(playerShotPlunger.transform.forward.x, 0f, playerShotPlunger.transform.forward.z);
                        if (shooterFwd.sqrMagnitude > 0.01f)
                        {
                            shooterFwd.Normalize();
                            // Guard against antipodal Slerp (firing backward!) so rival never whips through the shooter's car!
                            if (Vector3.Dot(whipDir, shooterFwd) > 0.15f)
                                whipDir = Vector3.Slerp(whipDir, shooterFwd, 0.35f).normalized;
                        }

                        Vector3 whipVel = new Vector3(whipDir.x * 28f, 9.0f, whipDir.z * 28f);
                        if (GameModeConfig.IsScrapMode)
                        {
                            MotorBrawl.Scrap.ScrapItemBridge.ApplyPlungerWhipToEnemy(playerNum, otherQuad, whipVel);
                        }
                        else
                        {
                            _otherRb.velocity = whipVel;
                            _otherRb.angularVelocity += new Vector3(Random.Range(-6f, 6f), Random.Range(-10f, 10f), Random.Range(-6f, 6f));
                            if (_otherPv != null)
                            {
                                _otherPv.ApplyDerbyKnockbackStun(0.65f);
                                _otherPv.MarkPlungerHookedBy(playerNum, 0.45f);
                            }
                        }

                        if (_shooterRb == null) _shooterRb = playerShotPlunger.GetComponent<Rigidbody>();
                        if (_shooterPv == null) _shooterPv = playerShotPlunger.GetComponent<PlayerVehicleScript>();
                        if (_shooterRb != null && !_shooterRb.isKinematic)
                        {
                            // Strip any velocity pushed along rival->shooter impact axis without dead-stopping forward driving!
                            Vector3 sH = new Vector3(_shooterRb.velocity.x, 0f, _shooterRb.velocity.z);
                            float knockedAlongImpact = Vector3.Dot(sH, impactAxis);
                            if (knockedAlongImpact > 0f)
                                sH -= impactAxis * knockedAlongImpact;
                            float maxSafe = _shooterPv != null ? Mathf.Max(3.0f, _shooterPv.vehicleMaxSpeed) : 16f;
                            if (sH.magnitude > maxSafe && sH.sqrMagnitude > 0.0001f)
                                sH = sH.normalized * maxSafe;
                            _shooterRb.velocity = new Vector3(sH.x, Mathf.Min(0f, _shooterRb.velocity.y), sH.z);
                            _shooterRb.angularVelocity = Vector3.zero;
                        }

                        MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(0.95f, 0.24f);
                        MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                            (playerShotPlunger.transform.position + otherQuad.transform.position) * 0.5f + Vector3.up * 0.9f,
                            MotorBrawl.Visuals.CartoonUITheme.SunGold,
                            MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                            28, 14f);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("Hit_SFX", 1.18f);

                        destroyPlunger = true;
                    }
                    else
                    {
                        _otherRb.velocity = new Vector3(toShooter.x * yankSpeed, _otherRb.velocity.y, toShooter.z * yankSpeed);
                    }
                }
            }

            if (!destroyPlunger && (distToShooter <= 3.0f || distToShooter >= maxTetherRange + 8f))
                destroyPlunger = true;
            return;
        }

        // F-227: In competitive Derby arenas (Derby, Toilet, Falling Platforms), missing cars and hitting a
        // bumper/barrel/prop/floor must NEVER reel the shooter uncontrollably into hazards! Retract cleanly!
        if (isDerby && !GameModeConfig.IsScrapMode && !MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            destroyPlunger = true;
            return;
        }

        float distToAnchor = Vector3.Distance(transform.position, playerShotPlunger.transform.position);
        if (distToAnchor > 4.0f && !collisionTag.Equals("ground") && !collisionTag.Equals("Road"))
        {
            if (_shooterRb == null && playerShotPlunger != null)
                _shooterRb = playerShotPlunger.GetComponent<Rigidbody>();
            if (_shooterRb != null && !_shooterRb.isKinematic)
            {
                Vector3 toAnchor = transform.position - playerShotPlunger.transform.position;
                toAnchor.y = 0f;
                if (toAnchor.sqrMagnitude > 0.01f)
                {
                    toAnchor.Normalize();
                    float pullBoost = isDerby ? 14f : 10f;
                    _shooterRb.velocity = new Vector3(
                        Mathf.Lerp(_shooterRb.velocity.x, toAnchor.x * pullBoost, Time.fixedDeltaTime * 6f),
                        _shooterRb.velocity.y,
                        Mathf.Lerp(_shooterRb.velocity.z, toAnchor.z * pullBoost, Time.fixedDeltaTime * 6f));
                }
            }
        }
        else if (timerDestroy < 2.2f || distToAnchor <= 4.0f)
        {
            destroyPlunger = true;
        }
    }

    private void Update()
    {
        if (playerShotPlunger == null || !playerShotPlunger.activeInHierarchy)
        {
            Destroy(gameObject);
            return;
        }

        bool isDerby = GameModeConfig.IsDerbyArena;
        float maxTetherRange = isDerby ? 22f * DerbyArenaEngine.DerbyPlungerRangeMultiplier : 22f;

        if (quadTarget != null && !plungerHit)
        {
            transform.position = Vector3.Lerp(transform.position, quadTarget.position, Time.deltaTime * (isDerby ? 15f : 10f));
            if (Vector3.Distance(transform.position, quadTarget.position) < 2.8f)
                HandleCollision(quadTarget);
        }

        float distToShooter = Vector3.Distance(transform.position, playerShotPlunger.transform.position);

        if (plungerHit && !destroyPlunger)
        {
            DisablePlungerPhysics();
            timerDestroy -= Time.deltaTime;
            if (timerDestroy <= 0f || prepareToDestroy || distToShooter >= maxTetherRange + 8f)
                destroyPlunger = true;

            if (otherQuad != null && otherQuad.activeInHierarchy)
                transform.position = otherQuad.transform.position + Vector3.up * 0.45f;
        }
        else if (!destroyPlunger)
        {
            // F-227: Retract immediately if unlatched shot falls off the arena deck instead of stretching a rope into the void!
            if (distToShooter > maxTetherRange || (isDerby && transform.position.y < -1.5f))
                destroyPlunger = true;
            else
                transform.rotation = startRot;
        }
        else
        {
            DisablePlungerPhysics();
            float shrink = Time.deltaTime * 4.5f;
            transform.localScale -= new Vector3(shrink, shrink, shrink);
            if (transform.localScale.x <= 0.15f)
                Destroy(gameObject);
        }
    }

    private void LateUpdate()
    {
        UpdateRopeVisual();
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

        return col.CompareTag("Decal")
            || col.CompareTag("Oil")
            || col.CompareTag("Painting")
            || col.CompareTag("CamLimit")
            || col.CompareTag("TopCollider")
            || col.CompareTag("Plunger");
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (plungerHit || collision == null || collision.collider == null) return;
        if (IsIgnoredCollider(collision.collider)) return;

        PlayerVehicleScript rival = Decals.ResolvePlayer(collision.collider);
        if (rival != null)
        {
            if (IsShooterCar(rival.gameObject) || GameModeConfig.IsScrapMode) return;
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

        if (GameModeConfig.IsScrapMode)
        {
            Collider col = collision.GetComponentInChildren<Collider>();
            Vector3 shooterPos = playerShotPlunger != null ? playerShotPlunger.transform.position : transform.position;
            if (col != null && MotorBrawl.Scrap.ScrapItemBridge.TryHitEnemyWithPlunger(playerNum, col, shooterPos, out Transform enemyT, out Rigidbody enemyRb, out bool heavyAnchor))
            {
                quadTarget = null;
                if (!heavyAnchor)
                {
                    otherQuad = enemyT.gameObject;
                    _otherPv = null;
                    _otherRb = enemyRb;
                    collisionTag = "PlayerVehicle";
                }
                else
                {
                    otherQuad = null;
                    _otherPv = null;
                    _otherRb = null;
                    collisionTag = "ScrapHeavyAnchor";
                }
            }
        }
        else
        {
        PlayerVehicleScript rival = collision.GetComponentInParent<PlayerVehicleScript>() ?? collision.GetComponent<PlayerVehicleScript>();
        if (rival != null && !IsShooterCar(rival.gameObject))
        {
            quadTarget = null;
            otherQuad = rival.gameObject;
            _otherPv = rival;
            _otherRb = rival.vehicleRB != null ? rival.vehicleRB : rival.GetComponent<Rigidbody>();
            collisionTag = "PlayerVehicle";
            if (GameModeConfig.IsDerbyArena)
                _otherPv.MarkPlungerHookedBy(playerNum, 0.55f);
        }
        }

        // F-227: Immediately make plunger kinematic & disable its solid BoxCollider so it NEVER
        // causes PhysX depenetration explosions inside a hooked rival car or obstacle!
        DisablePlungerPhysics();

        endQuad = startRot;
        plungerHit = true;

        // In competitive Derby arenas, hitting any non-car obstacle/bumper/floor retracts cleanly immediately!
        if (otherQuad == null && GameModeConfig.IsDerbyArena && !GameModeConfig.IsScrapMode && !MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            destroyPlunger = true;
        }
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
