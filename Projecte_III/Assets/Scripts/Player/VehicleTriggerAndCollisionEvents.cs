using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

public class VehicleTriggerAndCollisionEvents : MonoBehaviour
{
    public static event System.Action<int> OnPlayerEliminated;

    public static void NotifyExternalElimination(int playerId)
    {
        OnPlayerEliminated?.Invoke(playerId);
    }

    private PlayerVehicleScript player;
    [SerializeField] private Transform centerRespawn;
    public Vector3 respawnPosition, respawnRotation, respawnVelocity;
    bool exitCamera;
    [SerializeField] float boostPadDuration;
    private bool reduceSpeed;
    public float boostPadMultiplier;
    private Transform outTransform;
    private Rigidbody outVehicleRB;
    private PlayersManager playersManager;
    private PlayersHUDManager playersHUDManager;

    PlayersHUD playerHud = null;
    [SerializeField] private float timerRespawn = 3;
    public float TimerRespawn
    {
        get { return timerRespawn; }
    }

    private BoxCollider[] collisionBox;
    [SerializeField] private Material ghostMat;

    [SerializeField] private Material defaultMat;

    bool stopGhost = true;
    public bool StopGhost{
        set { stopGhost = value; } 
    }

    public Material DefaultMaterial
    {
        get { return defaultMat; }
        set { defaultMat = value; }
    }

    private MeshRenderer carRender;

    internal bool inmunity;
    internal bool infiniteLifes = false;

    private bool ghostTextureEnabled;

    public bool applyingForce = false;

    public float previousMaxSpeed;

    public ParticleSystem RespawnParticles;

    // Per-rival cooldown preventing duplicate PhysX multi-contact Smash triggers in Derby Arena (0 GC allocs)
    private readonly float[] _lastDerbySmashTime = { -10f, -10f, -10f, -10f };
    private float _nextHudLookupTime;

    private void Awake()
    {
        player = GetComponent<PlayerVehicleScript>();
    }

    private void Start()
    {
        if (player == null)
            player = GetComponent<PlayerVehicleScript>();
        if (transform.childCount > 0 && transform.GetChild(0).childCount > 0)
            carRender = transform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
        if (carRender != null && defaultMat != null)
            carRender.sharedMaterial = defaultMat;
        if (Physics.GetIgnoreLayerCollision(3, 9))
            Physics.IgnoreLayerCollision(3, 9);
        //Init();
    }
    internal void Init()
    {
        ResetForNewRound();
        GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
        if (camObj != null) centerRespawn = camObj.transform;

        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        if (transform.childCount > 0)
            collisionBox = transform.GetChild(0).GetComponents<BoxCollider>();
        player = GetComponent<PlayerVehicleScript>();
        respawnPosition = new Vector3(0, 0, 0);
        respawnRotation = new Vector3(0, 0, 0);
        respawnVelocity = new Vector3(0, 0, 0);
    }

    /// <summary>
    /// F-177: Clears all stale death/ghost/camera-exit state across consecutive Tournament rounds
    /// so a car eliminated by exitCamera in Round 1 never immediately respawns off-grid in Round 2.
    /// </summary>
    /// <summary>
    /// F-187 / F-193: Grants temporary damage-immunity blink after a teammate revive or auto-respawn in SCRAP mode.
    /// Keeps player colliders SOLID on layer 3 so players NEVER phase through enemies or get locked in layer-9 ghost mode.
    /// </summary>
    public void GrantScrapReviveImmunity(float durationSec = 2.0f)
    {
        inmunity = true;
        timerRespawn = Mathf.Max(0.25f, durationSec);
        stopGhost = true;
        ghostTextureEnabled = true;
        SetLayerRecursively(transform, 3);
    }

    public void ForceRestoreScrapCollisionLayer()
    {
        SetLayerRecursively(transform, 3);
        stopGhost = true;
        if (!inmunity && carRender != null && defaultMat != null)
            carRender.sharedMaterial = defaultMat;
    }

    public void ClearScrapImmunityAndRestoreLayer()
    {
        inmunity = false;
        timerRespawn = 0f;
        stopGhost = true;
        ghostTextureEnabled = false;
        SetLayerRecursively(transform, 3);
        if (carRender != null && defaultMat != null)
            carRender.sharedMaterial = defaultMat;
    }

    public void ResetForNewRound()
    {
        StopAllCoroutines();
        timerRespawn = 10;
        exitCamera = false;
        inmunity = false;
        infiniteLifes = false;
        ghostTextureEnabled = false;
        reduceSpeed = false;
        applyingForce = false;
        stopGhost = true;
        playerHud = null;
        playersHUDManager = null;

        SetLayerRecursively(transform, 3);
        if (carRender == null && transform.childCount > 0 && transform.GetChild(0).childCount > 0)
            carRender = transform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
        if (carRender != null && defaultMat != null)
            carRender.sharedMaterial = defaultMat;

        Transform chasis = transform.Find("vehicleChasis");
        if (chasis != null)
        {
            for (int i = 0; i < chasis.childCount; i++)
            {
                DecalDefaultScript child = chasis.GetChild(i).GetComponent<DecalDefaultScript>();
                if (child != null) child.DestroyDecal();
            }
        }
        Transform wheelsFather = transform.Find("Wheels Colliders");
        if (wheelsFather != null)
        {
            for (int i = 0; i < wheelsFather.childCount; i++)
            {
                Transform currWheel = wheelsFather.GetChild(i);
                for (int j = 0; j < currWheel.childCount; j++)
                {
                    DecalDefaultScript child = currWheel.GetChild(j).GetComponent<DecalDefaultScript>();
                    if (child != null) child.DestroyDecal();
                }
            }
        }
    }

    void SetLayerRecursively(Transform _obj, int layer)
    {
        _obj.gameObject.layer = layer;
        Transform[] _children = _obj.GetComponentsInChildren<Transform>(true);
        foreach (var item in _children)
        {
            if (item.gameObject.layer == 3 || item.gameObject.layer == 9)
                item.gameObject.layer = layer;
        }
    }

    private void Update()
    {
        // IMPORTANT: Always use sharedMaterial here! Reading carRender.material clones a new Material
        // every single frame and leaks thousands of native Material objects per second.
        if (!ghostTextureEnabled && carRender != null && defaultMat != null && carRender.sharedMaterial != defaultMat)
            carRender.sharedMaterial = defaultMat;

        if (centerRespawn == null) return;
        if (player == null)
        {
            player = GetComponent<PlayerVehicleScript>();
            if (player == null) return;
        }

        if (playersHUDManager == null && Time.unscaledTime >= _nextHudLookupTime)
        {
            _nextHudLookupTime = Time.unscaledTime + 0.5f;
            GameObject hudObj = GameObject.Find("HUD");
            if (hudObj != null)
                playersHUDManager = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();
        }

        if (timerRespawn > 0 && inmunity)
        {
           // player.vehicleRB.velocity = new Vector3(player.vehicleRB.velocity.x, 0, player.vehicleRB.velocity.z);

            timerRespawn -= Time.deltaTime;

            if (ghostTextureEnabled && carRender != null && ghostMat != null)
                carRender.sharedMaterial = ghostMat;

            ghostTextureEnabled = !ghostTextureEnabled;
        }
        else if (inmunity && (stopGhost || MotorBrawl.Core.GameModeConfig.IsScrapMode))
        {
            if (carRender != null && defaultMat != null)
                carRender.sharedMaterial = defaultMat;

            SetLayerRecursively(transform, 3);
            stopGhost = true;
            ghostTextureEnabled = false;

            //Debug.Log("Stopped inmunity");
            inmunity = false;
        }

        respawnPosition = centerRespawn.position;
        respawnRotation = centerRespawn.rotation.eulerAngles;

        if (MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform))
        {
            return;
        }

        // F-177: Clear spurious countdown exit-camera/flip flags while cars sit on the 3-2-1 starting grid
        // (while still allowing genuine cliff/abyss fall respawns if a car drops below FallDeathHeightY).
        if (!player.raceStarted)
        {
            exitCamera = false;
            player.vehicleReversed = false;
            player.timerReversed = 0f;
        }

        if (player.vehicleReversed && !MotorBrawl.Core.GameModeConfig.IsDerbyArena)
        {
            if (playerHud == null && playersHUDManager != null && transform.parent != null)
            {
                PlayerData pd = transform.parent.GetComponent<PlayerData>();
                if (pd != null)
                    playerHud = playersHUDManager.GetPlayerHUD(pd.id);
            }
            //Vehicle recover zone
            player.timerReversed += Time.deltaTime;
            Quaternion raceFlipRot = Quaternion.identity;
            bool isRaceFlip = MotorBrawl.Race.RaceCircuitManager.IsRaceActive;
            if (player.timerReversed >= 1f)
            {
                if (isRaceFlip)
                {
                    MotorBrawl.Race.RaceCircuitManager.Instance.PickSafeRaceRespawnPose(transform, out respawnPosition, out raceFlipRot);
                    respawnRotation = raceFlipRot.eulerAngles;
                }
                else
                {
                    respawnPosition = PickRandomSafeRespawnPosition();
                }
            }
            if (player.vehicleRB != null && DeathScript.DeathByFlipping(player.timerReversed, transform, player.vehicleRB, respawnPosition, respawnRotation, respawnVelocity, out outTransform, out outVehicleRB))
            {

                transform.position = outTransform.position;

                transform.rotation = isRaceFlip ? raceFlipRot : outTransform.rotation;

                player.vehicleRB.position = transform.position;
                player.vehicleRB.rotation = transform.rotation;
                if (!player.vehicleRB.isKinematic)
                {
                    player.vehicleRB.velocity = outVehicleRB.velocity;
                    player.vehicleRB.angularVelocity = Vector3.zero;
                }
                if (isRaceFlip) Physics.SyncTransforms();
            }
            //_________________________________________________________________________________________________________________________________________________________________
        }
        else if (!MotorBrawl.Derby.DerbyArenaManager.IsBuilderBuildPhaseActive
            && !MotorBrawl.Race.RaceCircuitManager.IsCustomRaceBuildPhaseActive
            && player.vehicleRB != null && (player.vehicleRB.velocity.y <= -30f || exitCamera
            || ((MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
                && transform.position.y <= MotorBrawl.Core.DerbyArenaEngine.FallDeathHeightY)))
        {
            Quaternion raceRespawnRot = Quaternion.identity;
            bool isRaceFall = MotorBrawl.Race.RaceCircuitManager.IsRaceActive;
            if (isRaceFall)
            {
                MotorBrawl.Race.RaceCircuitManager.Instance.PickSafeRaceRespawnPose(transform, out respawnPosition, out raceRespawnRot);
                respawnRotation = raceRespawnRot.eulerAngles;
            }
            else
            {
                respawnPosition = PickRandomSafeRespawnPosition();
            }
            bool derbyFellOff = (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
                && transform.position.y <= MotorBrawl.Core.DerbyArenaEngine.FallDeathHeightY;
            if (DeathScript.DeathByFalling(false, transform, player.vehicleRB, respawnPosition, respawnRotation, respawnVelocity, out outTransform, out outVehicleRB)
                || DeathScript.DeathByExitCamera(exitCamera || derbyFellOff, transform, player.vehicleRB, respawnPosition, respawnRotation, respawnVelocity, out outTransform, out outVehicleRB))
            {
            if (derbyFellOff)
            {
                MotorBrawl.Derby.DerbyArenaManager.NotifyCarRingOut(transform.position);
                if (MotorBrawl.Core.GameModeConfig.IsScrapMode)
                    MotorBrawl.Scrap.ScrapItemBridge.NotifyPlayerFellOffArena(player.playerNum);
            }
            if (playerHud == null && playersHUDManager != null && transform.parent != null)
            {
                PlayerData pd = transform.parent.GetComponent<PlayerData>();
                if (pd != null)
                    playerHud = playersHUDManager.GetPlayerHUD(pd.id);
            }

            //Erase decals
            Transform chasis = player.transform.Find("vehicleChasis");
            if (chasis != null)
            {
                for(int i = 0; i < chasis.childCount; i++)
                {
                    DecalDefaultScript child = chasis.GetChild(i).GetComponent<DecalDefaultScript>();
                    if (child != null)
                        child.DestroyDecal();
                }
            }
            Transform wheelsFather = player.transform.Find("Wheels Colliders");
            if (wheelsFather != null)
            {
                for(int i = 0; i < wheelsFather.childCount; i++)
                {
                    Transform currWheel = wheelsFather.GetChild(i);
                    for(int j = 0; j < currWheel.childCount; j++)
                    {
                        DecalDefaultScript child = currWheel.GetChild(j).GetComponent<DecalDefaultScript>();
                        if (child != null)
                            child.DestroyDecal();
                    }
                }
            }
            player.targetFloorTorque = player.targetCarTorque = player.reinitTorqueTimer = -1;
            player.votesForMaintingFloorTorque = 0;
            //player.vehicleTorque = player.savedVehicleTorque;
            //player.oilObstacles.Clear();
            //player.paintObstacles.Clear();


            transform.position = outTransform.position;
            transform.rotation = isRaceFall ? raceRespawnRot : outTransform.rotation;
            player.vehicleRB.position = transform.position;
            player.vehicleRB.rotation = transform.rotation;
            if (!player.vehicleRB.isKinematic)
            {
                // F-271: Instant rolling-start respawn in Race Mode (never a frustrating dead-stop 0 m/s!)
                if (isRaceFall)
                {
                    Vector3 fwdRoll = (raceRespawnRot * Vector3.forward) * MotorBrawl.Core.RaceCircuitEngine.RaceRollingRespawnSpeed;
                    player.vehicleRB.velocity = new Vector3(fwdRoll.x, 0f, fwdRoll.z);
                    MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                        transform.position + Vector3.up * 0.7f,
                        MotorBrawl.Visuals.CartoonUITheme.SunGold, new Color(0.14f, 0.96f, 1.0f, 1f), 16, 10f);
                }
                else
                {
                    player.vehicleRB.velocity = outVehicleRB.velocity;
                }
                player.vehicleRB.angularVelocity = Vector3.zero;
            }
            if (isRaceFall) Physics.SyncTransforms();

            //Resetting variables
            player.vehicleTorque = player.savedVehicleTorque;

            player.vehicleMaxSpeed = player.savedMaxSpeed;
            player.speedIncrementEnabled = true;

            // Player loses any held (or mid-roll) item upon dying/falling off the track
            RandomModifierGet heldModifier = player.GetComponent<RandomModifierGet>();
            if (heldModifier != null)
                heldModifier.ResetModifiers();
            if (playerHud != null)
                playerHud.LoseHeldModifier();
            //_______________________________________________
            if (!inmunity && !infiniteLifes) 
                player.lifes--;

            if (MotorBrawl.HotPotato.HotPotatoManager.Instance != null)
                MotorBrawl.HotPotato.HotPotatoManager.Instance.NotifyPlayerRespawnedFromFall(player.playerNum);
            if (MotorBrawl.CrownRush.CrownRushManager.Instance != null)
                MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerRespawnedFromFall(player.playerNum);

            if (playerHud != null)
                playerHud.UpdateLifes(player.lifes);

            if(player.lifes > 0 && AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Respawn_SFX");

            if (player.lifes <= 0)
            {
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("PlayerEliminated_SFX");

                if (playersHUDManager != null)
                {
                    PlayersHUD elimHud = playersHUDManager.GetPlayerHUD(player.playerNum);
                    Transform modTr = elimHud != null ? elimHud.transform.Find("CurrentModifier") : null;
                    Image modImg = modTr != null ? modTr.GetComponent<Image>() : null;
                    if (modImg != null)
                        modImg.color -= new Color(0, 0, 0, 0.3f);
                }

                OnPlayerEliminated?.Invoke(player.playerNum);

                if (transform.parent != null)
                    transform.parent.gameObject.SetActive(false);
            }
            else
            {
                if (RespawnParticles != null)
                    RespawnParticles.Play();
                //GetComponent<ParticleSystem>().Play();
                //parent.GetComponent<AudioSource>().Play();
                if(!inmunity)
                {
                    // F-193: In SCRAP co-op, keep players on layer 3 during post-fall blink so they can
                    // immediately keep colliding with & attacking enemies (ScrapGameManager enforces damage immunity).
                    if (MotorBrawl.Core.GameModeConfig.IsScrapMode)
                    {
                        SetLayerRecursively(transform, 3);
                        stopGhost = true;
                    }
                    else
                    {
                        SetLayerRecursively(transform, 9);
                    }

                    if (carRender != null && ghostMat != null)
                        carRender.sharedMaterial = ghostMat;
                    ghostTextureEnabled = true;

                    timerRespawn = 3;

                    inmunity = true;
                }
            }

            if (exitCamera)
                exitCamera = false;
            }
        }

        if (reduceSpeed && player.vehicleMaxSpeed > player.savedMaxSpeed)
        {
            player.vehicleMaxSpeed -= Time.deltaTime * 10;
        }
        else if (reduceSpeed && player.vehicleMaxSpeed <= player.savedMaxSpeed)
        {
            reduceSpeed = false;
            player.vehicleMaxSpeed = player.savedMaxSpeed;
            player.vehicleAcceleration = player.savedAcceleration;
        }

        //ResetTorqueAfterDecal();


        ///End of Update
    }

    /// <summary>
    /// Chooses a randomized, drivable respawn position spread across the road lanes around centerRespawn
    /// instead of always dropping every car at the exact same center point. Validates solid road ground
    /// underneath, avoids void holes / death zones / buildings, and prefers spacing away from other cars.
    /// </summary>
    public Vector3 PickRandomSafeRespawnPosition()
    {
        if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
            return MotorBrawl.Race.RaceCircuitManager.Instance.PickSafeRaceRespawnPosition(transform);
        if (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)
            return MotorBrawl.Derby.DerbyArenaManager.Instance.PickSafeDerbyRespawnPosition(transform);

        if (centerRespawn == null)
            return transform.position;

        Vector3 basePos = centerRespawn.position;
        Vector3 roadFwd = centerRespawn.forward;
        roadFwd.y = 0f;
        if (roadFwd.sqrMagnitude < 0.001f) roadFwd = Vector3.forward;
        roadFwd.Normalize();
        Vector3 roadRight = Vector3.Cross(Vector3.up, roadFwd).normalized;

        const int maxAttempts = 16;
        const float maxLateralHalfWidth = 5.4f;
        const float minForwardOffset = -2.5f;
        const float maxForwardOffset = 5.5f;

        Vector3 bestFallback = basePos;
        bool hasSafeFallback = false;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            float lat = Random.Range(-maxLateralHalfWidth, maxLateralHalfWidth);
            float fwd = Random.Range(minForwardOffset, maxForwardOffset);
            Vector3 candidate = basePos + roadRight * lat + roadFwd * fwd;

            if (!IsSafeRoadRespawnPoint(candidate, basePos.y, out float groundY))
                continue;

            Vector3 resolved = new Vector3(candidate.x, Mathf.Max(basePos.y, groundY + 1.15f), candidate.z);

            if (!hasSafeFallback)
            {
                bestFallback = resolved;
                hasSafeFallback = true;
            }

            if (!IsTooCloseToOtherCar(resolved, 3.1f))
                return resolved;
        }

        return bestFallback;
    }

    private bool IsSafeRoadRespawnPoint(Vector3 candidate, float referenceY, out float groundY)
    {
        groundY = referenceY;

        // 1. Verify flat, solid road ground directly beneath the candidate (reject cliffs & high rooftops)
        Vector3 rayOrigin = new Vector3(candidate.x, referenceY + 4.0f, candidate.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 11.0f, ~0, QueryTriggerInteraction.Ignore);
        bool foundRoad = false;
        float bestHitY = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (transform.parent != null && c.transform.IsChildOf(transform.parent)) continue;
            if (c.CompareTag("PlayerVehicle") || c.CompareTag("vehicleElement")) continue;
            if (hits[i].normal.y < 0.72f) continue;

            float y = hits[i].point.y;
            // Reject elevated rooftops (> 2.6m above road baseline) and abyss below (-3.0m)
            if (y > referenceY + 2.6f || y < referenceY - 3.5f) continue;

            if (y > bestHitY)
            {
                bestHitY = y;
                foundRoad = true;
            }
        }

        if (!foundRoad)
            return false;

        groundY = bestHitY;

        // 2. Reject void holes, death zones, and solid obstacles/buildings overlapping the car footprint
        Vector3 probePos = new Vector3(candidate.x, groundY + 1.15f, candidate.z);
        Collider[] overlaps = Physics.OverlapSphere(probePos, 1.75f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider c = overlaps[i];
            if (c == null) continue;
            if (transform.parent != null && c.transform.IsChildOf(transform.parent)) continue;
            if (c.CompareTag("VoidObstacle") || c.CompareTag("Death Zone"))
                return false;
            if (c.isTrigger) continue;
            if (c.CompareTag("ground") || c.CompareTag("PlayerVehicle") || c.CompareTag("vehicleElement")) continue;

            // Solid obstacle whose top sits significantly above the road surface (wall, pillar, car barrier, building)
            if (c.bounds.max.y > groundY + 0.65f)
                return false;
        }

        return true;
    }

    private bool IsTooCloseToOtherCar(Vector3 pos, float minSpacing)
    {
        if (playersManager == null || playersManager.players == null) return false;
        float minSq = minSpacing * minSpacing;
        for (int i = 0; i < playersManager.players.Length; i++)
        {
            Transform other = playersManager.GetPlayer(i);
            if (other == null || other == transform || !other.gameObject.activeInHierarchy) continue;
            if (other.parent != null && !other.parent.gameObject.activeSelf) continue;
            Vector3 d = other.position - pos;
            d.y = 0f;
            if (d.sqrMagnitude < minSq)
                return true;
        }
        return false;
    }

    public void ApplyForce(float forceValue, float _seconds)
    {
        if (player == null) player = GetComponent<PlayerVehicleScript>();
        if (player == null) return;

        player.speedIncrementEnabled = false;

        player.vehicleMaxSpeed = forceValue;

        StartCoroutine(ResetVelocity(_seconds));

    }

    public IEnumerator ResetVelocity(float _seconds)

    {

        yield return new WaitForSeconds(_seconds);

        if (player == null) yield break;

        player.vehicleMaxSpeed = player.savedMaxSpeed;

        player.speedIncrementEnabled = true;

    }

    //void ResetTorqueAfterDecal()
    //{
    //    Debug.Log("Player 1 paints; " + player.paintObstacles.Count);
    //    if(player.vehicleTorque != player.savedVehicleTorque 
    //        && player.paintObstacles.Count == 0 && player.oilObstacles.Count == 0)
    //    {
    //        player.vehicleTorque = player.savedVehicleTorque;
    //    }
    //}


    void OnCollisionStay(Collision other)
    {
        if (player == null) return;
        //------Player Death------
        player.vehicleReversed = other.gameObject.CompareTag("ground");
        //------------------------

        // F-228: Sustained car-to-car contact (e.g. grinding bumpers as cooldown/immunity expires) must also transfer Crown/Bomb!
        if (other != null && !MotorBrawl.Core.GameModeConfig.IsScrapMode)
        {
            PlayerVehicleScript otherPlayer = Decals.ResolvePlayer(other.collider) ?? other.transform.GetComponentInParent<PlayerVehicleScript>();
            if (otherPlayer != null && otherPlayer != player)
            {
                if (MotorBrawl.CrownRush.CrownRushManager.Instance != null)
                    MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerCollision(player.playerNum, otherPlayer.playerNum);
                MotorBrawl.Modifiers.HotPotatoBombModifier.NotifyCarCollision(player.playerNum, otherPlayer.playerNum);
            }
        }
    }


    private void OnTriggerStay(Collider other)
    {
        if (player == null || other == null) return;

        if (other.gameObject.CompareTag("Boost Pad"))
        {
            float angle = Vector3.Angle(transform.forward, other.transform.forward);
            angle *= Mathf.Deg2Rad;
            angle = Mathf.Cos(angle);
            player.vehicleAcceleration = 2;
            player.vehicleMaxSpeed = boostPadMultiplier * angle;
            if (player.vehicleMaxSpeed < player.savedMaxSpeed)
                player.vehicleMaxSpeed = player.savedMaxSpeed;
        }

        if (!MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive && !MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            if (player.raceStarted && other.CompareTag("CamLimit") && other.name.Equals("Backward"))
            {
                exitCamera = true;
            }
            if (player.raceStarted && other.CompareTag("TopCollider") && player.vehicleRB != null && !player.vehicleRB.isKinematic)
                player.vehicleRB.velocity += transform.TransformDirection(Vector3.back * Time.deltaTime * 5);
        }


        //Terrain
        if (other.CompareTag("Sand") && player.touchingGround)
            OnSand(other);

    }


    private void OnCollisionEnter(Collision collision)
    {
        if (player == null)
            player = GetComponent<PlayerVehicleScript>();
        if (player == null) return;

        PlayerVehicleScript otherPlayer = Decals.ResolvePlayer(collision.collider) ?? collision.transform.GetComponentInParent<PlayerVehicleScript>();
        if (otherPlayer != null && otherPlayer != player)
        {
            // F-187: In SCRAP co-op mode, allied player cars NEVER Smash-launch, dash-launch, or pass bombs to teammates!
            if (MotorBrawl.Core.GameModeConfig.IsScrapMode)
                return;

            if (MotorBrawl.HotPotato.HotPotatoManager.Instance != null)
            {
                MotorBrawl.HotPotato.HotPotatoManager.Instance.NotifyPlayerCollision(player.playerNum, otherPlayer.playerNum);
            }
            MotorBrawl.Modifiers.HotPotatoBombModifier.NotifyCarCollision(player.playerNum, otherPlayer.playerNum);
            if (MotorBrawl.CrownRush.CrownRushManager.Instance != null)
            {
                MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerCollision(player.playerNum, otherPlayer.playerNum);
            }

            // Smash Bros-style explosive directional car-on-car knockback in Derby Arena ONLY (F-015; Road Mode untouched!)
            // Single-authority pair resolution (lower playerNum resolves BOTH cars atomically from pre-impact velocities
            // so PhysX callback order NEVER corrupts attacker/victim dominance!)
            bool isSmashArena = MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || MotorBrawl.Race.RaceCircuitManager.IsRaceActive;
            if (isSmashArena
                && player.playerNum < otherPlayer.playerNum
                && player.vehicleRB != null && !player.vehicleRB.isKinematic
                && otherPlayer.vehicleRB != null && !otherPlayer.vehicleRB.isKinematic)
            {
                bool isClientMirror = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                    && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
                int victimSlot = Mathf.Clamp(otherPlayer.playerNum, 0, _lastDerbySmashTime.Length - 1);
                if (!isClientMirror && Time.time - _lastDerbySmashTime[victimSlot] >= 0.16f)
                {
                    // Use pre-collision cached velocity (immune to PhysX contact-frame damping!)
                    Vector3 velA = player.PreCollisionVelocity.sqrMagnitude > player.vehicleRB.velocity.sqrMagnitude
                        ? player.PreCollisionVelocity : player.vehicleRB.velocity;
                    Vector3 velB = otherPlayer.PreCollisionVelocity.sqrMagnitude > otherPlayer.vehicleRB.velocity.sqrMagnitude
                        ? otherPlayer.PreCollisionVelocity : otherPlayer.vehicleRB.velocity;

                    bool isRaceBump = MotorBrawl.Race.RaceCircuitManager.IsRaceActive;
                    bool aDashing = player.dash;
                    bool bDashing = otherPlayer.dash;
                    bool bHookedByA = !isRaceBump && otherPlayer.IsRecentlyPlungerHookedBy(player.playerNum);
                    bool aHookedByB = !isRaceBump && player.IsRecentlyPlungerHookedBy(otherPlayer.playerNum);

                    // F-185: Arena Plunger anti-kamikaze protection — when a rival yanked at 20 m/s by our Plunger
                    // slams into the shooter in Derby/Toilet Arena, NEVER let their yank speed Smash-launch the shooter!
                    // Keep the shooter firmly planted and whip-deflect the hooked rival away instead.
                    if (!isRaceBump && (bHookedByA != aHookedByB) && !aDashing && !bDashing)
                    {
                        _lastDerbySmashTime[victimSlot] = Time.time;

                        PlayerVehicleScript shooter = bHookedByA ? player : otherPlayer;
                        PlayerVehicleScript hookedVictim = bHookedByA ? otherPlayer : player;
                        // Keep a short 0.25s protection tail across multi-collider PhysX contacts so secondary contacts
                        // on the same slam never fall through to normal Smash knockback against the shooter!
                        hookedVictim.MarkPlungerHookedBy(shooter.playerNum, 0.25f);

                        // Whip-launch the hooked rival past/away from the shooter (continuing past shooter or angled outward!)
                        Vector3 whipDir = hookedVictim.transform.position - shooter.transform.position;
                        whipDir.y = 0f;
                        if (whipDir.sqrMagnitude < 0.01f) whipDir = shooter.transform.forward;
                        whipDir.Normalize();
                        // Bias cleanly toward shooter's facing only if generally aligned (never antipodal Slerp when firing backward!)
                        Vector3 shooterFwd = new Vector3(shooter.transform.forward.x, 0f, shooter.transform.forward.z);
                        if (shooterFwd.sqrMagnitude > 0.01f)
                        {
                            shooterFwd.Normalize();
                            if (Vector3.Dot(whipDir, shooterFwd) > 0.15f)
                                whipDir = Vector3.Slerp(whipDir, shooterFwd, 0.35f).normalized;
                        }

                        Vector3 whipLaunch = new Vector3(whipDir.x * 28f, 8.5f, whipDir.z * 28f);
                        ApplyDerbySmashToCar(hookedVictim, whipLaunch, 0.62f, ((shooter.playerNum + hookedVictim.playerNum) % 2 == 0) ? 1f : -1f);

                        // Plant the Plunger shooter safely without kamikaze recoil or abruptly dead-stopping forward driving!
                        shooter.ClearDerbyKnockbackStun();
                        if (shooter.vehicleRB != null && !shooter.vehicleRB.isKinematic)
                        {
                            Vector3 sHoriz = new Vector3(shooter.vehicleRB.velocity.x, 0f, shooter.vehicleRB.velocity.z);
                            // Strip only backward recoil pushed along -whipDir (the direction the rival slammed from)
                            float recoilAlongBack = Vector3.Dot(sHoriz, -whipDir);
                            if (recoilAlongBack > 0f)
                                sHoriz += whipDir * recoilAlongBack;
                            float safeSpeedCap = Mathf.Max(3.0f, shooter.vehicleMaxSpeed);
                            if (sHoriz.magnitude > safeSpeedCap && sHoriz.sqrMagnitude > 0.0001f)
                                sHoriz = sHoriz.normalized * safeSpeedCap;
                            shooter.vehicleRB.velocity = new Vector3(sHoriz.x, Mathf.Min(0f, shooter.vehicleRB.velocity.y), sHoriz.z);
                            shooter.vehicleRB.angularVelocity = Vector3.zero;
                        }

                        MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(0.95f, 0.24f);
                        MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                            (shooter.transform.position + hookedVictim.transform.position) * 0.5f + Vector3.up * 0.9f,
                            MotorBrawl.Visuals.CartoonUITheme.SunGold,
                            MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                            28, 14f);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("Hit_SFX", 1.18f);
                    }
                    // F-180: Arena Dash impact protection — when a dashing car slams a rival in Derby/Toilet Arena,
                    // ONLY the struck rival launches violently! The dashing attacker gets zero self-knockback/stun,
                    // restores drag immediately, and brakes cleanly on the arena deck with instant steering control!
                    else if (!isRaceBump && (aDashing || bDashing))
                    {
                        _lastDerbySmashTime[victimSlot] = Time.time;

                        if (aDashing != bDashing)
                        {
                            PlayerVehicleScript attacker = aDashing ? player : otherPlayer;
                            PlayerVehicleScript victim = aDashing ? otherPlayer : player;
                            Vector3 atkPreVel = aDashing ? velA : velB;

                            Vector3 pushDir = victim.transform.position - attacker.transform.position;
                            pushDir.y = 0f;
                            if (pushDir.sqrMagnitude < 0.0001f) pushDir = attacker.transform.forward;
                            pushDir.y = 0f;
                            pushDir.Normalize();

                            Vector3 atkHorizVel = new Vector3(atkPreVel.x, 0f, atkPreVel.z);
                            if (atkHorizVel.sqrMagnitude > 4f)
                                pushDir = Vector3.Slerp(pushDir, atkHorizVel.normalized, 0.45f).normalized;

                            // F-184: Supercharged Home-Run Smash knockback on the struck rival (46..54 m/s + 15.5 m/s upward arc + 1.05s flight stun)
                            // while the dashing attacker brakes dead-planted on impact (<= 2.2 m/s, zero kamikaze self-launch)!
                            float dashLaunchSpeed = Mathf.Clamp(
                                Mathf.Max(46f, atkHorizVel.magnitude * 1.95f),
                                46f,
                                54f);
                            Vector3 victimLaunch = new Vector3(pushDir.x * dashLaunchSpeed, 15.5f, pushDir.z * dashLaunchSpeed);

                            ApplyDerbySmashToCar(victim, victimLaunch, 1.05f, ((attacker.playerNum + victim.playerNum) % 2 == 0) ? 1f : -1f);
                            if (victim.vehicleRB != null && !victim.vehicleRB.isKinematic)
                            {
                                victim.vehicleRB.angularVelocity += new Vector3(
                                    Random.Range(-8f, 8f),
                                    Random.Range(-14f, 14f),
                                    Random.Range(-8f, 8f));
                            }
                            victim.dashCollided = true;
                            VehicleTriggerAndCollisionEvents vicEv = victim.GetComponent<VehicleTriggerAndCollisionEvents>();
                            if (vicEv != null) vicEv.ResetDash(victim);

                            BoostModifierScript atkBoost = attacker.GetComponent<BoostModifierScript>();
                            if (atkBoost != null)
                                atkBoost.CancelDashOnImpact(2.2f);
                            else
                            {
                                attacker.dash = false;
                                attacker.ClearDerbyKnockbackStun();
                                if (attacker.vehicleRB != null && !attacker.vehicleRB.isKinematic)
                                {
                                    attacker.vehicleRB.velocity = new Vector3(0f, Mathf.Min(0f, attacker.vehicleRB.velocity.y), 0f);
                                    attacker.vehicleRB.angularVelocity = Vector3.zero;
                                }
                            }

                            MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.35f, 0.32f);
                            MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                                (attacker.transform.position + victim.transform.position) * 0.5f + Vector3.up * 0.9f,
                                MotorBrawl.Visuals.CartoonUITheme.HotCrimson,
                                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                                42, 20f);
                            if (AudioManager.Instance != null)
                                AudioManager.Instance.Play_SFX("Hit_SFX", 1.32f);
                        }
                        else
                        {
                            // Head-on double-dash clash: both cars cancel dash cleanly & bounce gently apart (no double-suicide launch!)
                            Vector3 sep = otherPlayer.transform.position - transform.position;
                            sep.y = 0f;
                            sep = sep.sqrMagnitude > 0.0001f ? sep.normalized : Vector3.right;
                            BoostModifierScript bA = player.GetComponent<BoostModifierScript>();
                            BoostModifierScript bB = otherPlayer.GetComponent<BoostModifierScript>();
                            if (bA != null) bA.CancelDashOnImpact(6.0f);
                            if (bB != null) bB.CancelDashOnImpact(6.0f);
                            player.vehicleRB.velocity = -sep * 7.5f;
                            otherPlayer.vehicleRB.velocity = sep * 7.5f;

                            MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(0.85f, 0.22f);
                            MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                                (transform.position + otherPlayer.transform.position) * 0.5f + Vector3.up * 0.9f,
                                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                                MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                                26, 12f);
                            if (AudioManager.Instance != null)
                                AudioManager.Instance.Play_SFX("Hit_SFX", 1.15f);
                        }
                    }
                    else
                    {
                        Vector3 impulseOnB = isRaceBump
                            ? MotorBrawl.Core.RaceCircuitEngine.ComputeRaceBumpImpulse(
                                transform.position, velA,
                                otherPlayer.transform.position, velB,
                                out float stunB)
                            : MotorBrawl.Core.DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                                transform.position, velA,
                                otherPlayer.transform.position, velB,
                                out stunB);
                        Vector3 impulseOnA = isRaceBump
                            ? MotorBrawl.Core.RaceCircuitEngine.ComputeRaceBumpImpulse(
                                otherPlayer.transform.position, velB,
                                transform.position, velA,
                                out float stunA)
                            : MotorBrawl.Core.DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                                otherPlayer.transform.position, velB,
                                transform.position, velA,
                                out stunA);

                        if (impulseOnB.sqrMagnitude > 0.01f || impulseOnA.sqrMagnitude > 0.01f)
                        {
                            _lastDerbySmashTime[victimSlot] = Time.time;

                            if (isRaceBump)
                            {
                                ApplyRaceBumpToCar(otherPlayer, impulseOnB, stunB);
                                ApplyRaceBumpToCar(player, impulseOnA, stunA);
                            }
                            else
                            {
                                ApplyDerbySmashToCar(otherPlayer, impulseOnB, stunB, ((player.playerNum + otherPlayer.playerNum) % 2 == 0) ? 1f : -1f);
                                ApplyDerbySmashToCar(player, impulseOnA, stunA, ((player.playerNum + otherPlayer.playerNum) % 2 == 0) ? -1f : 1f);
                            }

                            float peakPower = Mathf.Max(impulseOnB.magnitude, impulseOnA.magnitude);
                            float fxThreshold = isRaceBump ? 7.5f : 14f;
                            if (peakPower >= fxThreshold)
                            {
                                float shakePower = isRaceBump
                                    ? Mathf.Clamp(peakPower / 22f, 0.20f, 0.45f)
                                    : Mathf.Clamp(peakPower / 24f, 0.55f, 1.35f);
                                MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(shakePower, isRaceBump ? 0.14f : 0.25f);
                                MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                                    (transform.position + otherPlayer.transform.position) * 0.5f + Vector3.up * 0.9f,
                                    (!isRaceBump && peakPower >= 26f) ? MotorBrawl.Visuals.CartoonUITheme.HotCrimson : MotorBrawl.Visuals.CartoonUITheme.SunGold,
                                    MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                                    isRaceBump ? 14 : (peakPower >= 26f ? 36 : 24),
                                    isRaceBump ? 8.5f : (peakPower >= 26f ? 18f : 13f));
                                if (AudioManager.Instance != null)
                                    AudioManager.Instance.Play_SFX("Hit_SFX", Mathf.Lerp(0.95f, 1.35f, Mathf.Clamp01(peakPower / 36f)));
                            }
                        }
                    }
                }
            }
        }

        bool isOtherPlayerTag = collision.transform.CompareTag("Player")
            || collision.transform.CompareTag("PlayerVehicle")
            || collision.transform.CompareTag("Player2");
        bool isDerbyArenaOnly = MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive && !MotorBrawl.Race.RaceCircuitManager.IsRaceActive;
        if (!isDerbyArenaOnly && isOtherPlayerTag && player.dash && player.vehicleRB != null)
        {
            if (otherPlayer == null)
                otherPlayer = collision.transform.GetComponent<PlayerVehicleScript>();
            if (otherPlayer != null && otherPlayer.vehicleRB != null && !otherPlayer.vehicleRB.isKinematic)
            {
                otherPlayer.dashCollided = true;
                bool isRaceDash = MotorBrawl.Race.RaceCircuitManager.IsRaceActive;
                bool isDashSmashArena = MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || isRaceDash;
                float ramMult = isRaceDash
                    ? MotorBrawl.Core.RaceCircuitEngine.RaceDashRamVelocityMultiplier
                    : (isDashSmashArena ? MotorBrawl.Core.DerbyArenaEngine.DerbyDashRamVelocityMultiplier : 2.0f);
                Vector3 ramVel = player.vehicleRB.velocity * ramMult;
                if (isDashSmashArena)
                {
                    ramVel.y = Mathf.Max(ramVel.y, isRaceDash ? 1.8f : 4.5f);
                    MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(isRaceDash ? 0.45f : 1.0f, isRaceDash ? 0.16f : 0.28f);
                    MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                        otherPlayer.transform.position + Vector3.up * 0.9f,
                        isRaceDash ? MotorBrawl.Visuals.CartoonUITheme.SunGold : MotorBrawl.Visuals.CartoonUITheme.HotCrimson,
                        MotorBrawl.Visuals.CartoonUITheme.SunGold,
                        isRaceDash ? 16 : 28,
                        isRaceDash ? 10f : 16f);
                }
                otherPlayer.vehicleRB.velocity = ramVel;
                VehicleTriggerAndCollisionEvents otherEvents = otherPlayer.GetComponent<VehicleTriggerAndCollisionEvents>();
                if (otherEvents != null)
                    otherEvents.ResetDash(otherPlayer);
            }
        }
    }

    private static void ApplyRaceBumpToCar(PlayerVehicleScript target, Vector3 impulse, float stunDuration)
    {
        if (target == null || target.vehicleRB == null || impulse.sqrMagnitude <= 0.01f) return;

        // Controlled trading-paint nudge: additive velocity change (capped) so racers stay planted & controllable!
        Vector3 delta = new Vector3(impulse.x * 0.65f, impulse.y, impulse.z * 0.65f);
        target.vehicleRB.AddForce(delta, ForceMode.VelocityChange);
        if (stunDuration > 0f)
            target.ApplyDerbyKnockbackStun(stunDuration);
    }

    private static void ApplyDerbySmashToCar(PlayerVehicleScript target, Vector3 impulse, float stunDuration, float spinSign)
    {
        if (target == null || target.vehicleRB == null || impulse.sqrMagnitude <= 0.01f) return;

        if (stunDuration > 0f)
        {
            // Full Smash launch: override damped contact velocity cleanly so car launches on a dramatic Smash Bros arc!
            Vector3 launchVel = new Vector3(
                impulse.x,
                Mathf.Max(target.vehicleRB.velocity.y, impulse.y),
                impulse.z);
            target.vehicleRB.velocity = launchVel;
            target.ApplyDerbyKnockbackStun(stunDuration);
            target.vehicleRB.AddTorque(
                Vector3.up * (spinSign * 9.5f * Mathf.Clamp01(impulse.magnitude / 30f)),
                ForceMode.VelocityChange);
        }
        else
        {
            // Light recoil on the dominant ramming car so the attacker keeps weighty momentum
            target.vehicleRB.AddForce(new Vector3(impulse.x * 0.35f, 0f, impulse.z * 0.35f), ForceMode.VelocityChange);
        }
    }

    public void ResetDash(PlayerVehicleScript _other)
    {
        float lockTime = MotorBrawl.Core.GameModeConfig.IsRaceMode ? 0.22f : 1.0f;
        StartCoroutine(ResetCollision(_other, lockTime));
    }

    IEnumerator ResetCollision(PlayerVehicleScript _other, float lockTime)
    {
        yield return new WaitForSeconds(lockTime);
        if (_other != null)
            _other.dashCollided = false;
    }

    void OnCollisionExit(Collision other)
    {
        if (player == null) return;
        player.vehicleReversed = false;
        player.timerReversed = 0;
    }

    //void ResetFriction()
    //{
    //    //player.vehicleRB.angularDrag = player.savedAngularDrag;
    //    player.vehicleTorque = player.savedVehicleTorque;
    //}

    //void AddFriction(float _torque, string _type)
    //{
    //    //Vector3 velFrictionVec = -player.vehicleRB.velocity.normalized * _frictionForce * player.vehicleRB.velocity.magnitude;
    //    //player.vehicleRB.AddForce(velFrictionVec, ForceMode.Force);
    //    //player.vehicleRB.angularDrag = player.savedAngularDrag * _dragInc;
    //    player.vehicleTorque = _torque;
    //    if(_type == "Oil")
    //        StartCoroutine(WaitTorqueOil());
    //    else if(_type == "Paint")
    //        StartCoroutine(WaitTorquePaint());
    //}

    void OnSand(Collider other)
    {
        if (MotorBrawl.Core.GameModeConfig.IsRaceMode) return;
        if (player == null || player.sandVelocityMultiplier <= 0.001f || player.sandAccelerationMultiplier <= 0.001f)
            return;
        if (player.vehicleMaxSpeed <= player.savedMaxSpeed && player.vehicleMaxSpeed > player.savedMaxSpeed / player.sandVelocityMultiplier)
        {
            player.vehicleMaxSpeed = player.savedMaxSpeed / player.sandVelocityMultiplier;
            player.vehicleAcceleration = player.savedAcceleration / player.sandAccelerationMultiplier;
        }
    }

    /// <summary>
    /// F-073: Authoritative elimination / respawn triggered when a car finishes swirling down the Toilet Arena drain.
    /// Always costs a life (unless infiniteLifes is active), drops held items & Crown, and respawns dry on safe tiles or KOs.
    /// </summary>
    public void KillFromToiletFlush()
    {
        if (player == null) player = GetComponent<PlayerVehicleScript>();
        if (player == null) return;

        if (playersHUDManager == null)
        {
            GameObject hudObj = GameObject.Find("HUD");
            if (hudObj != null)
                playersHUDManager = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();
        }
        if (playerHud == null && playersHUDManager != null && transform.parent != null)
        {
            PlayerData pd = transform.parent.GetComponent<PlayerData>();
            if (pd != null)
                playerHud = playersHUDManager.GetPlayerHUD(pd.id);
        }

        // Clear any oil/paint decals cleanly
        Transform chasis = player.transform.Find("vehicleChasis");
        if (chasis != null)
        {
            for (int i = 0; i < chasis.childCount; i++)
            {
                DecalDefaultScript child = chasis.GetChild(i).GetComponent<DecalDefaultScript>();
                if (child != null) child.DestroyDecal();
            }
        }
        Transform wheelsFather = player.transform.Find("Wheels Colliders");
        if (wheelsFather != null)
        {
            for (int i = 0; i < wheelsFather.childCount; i++)
            {
                Transform currWheel = wheelsFather.GetChild(i);
                for (int j = 0; j < currWheel.childCount; j++)
                {
                    DecalDefaultScript child = currWheel.GetChild(j).GetComponent<DecalDefaultScript>();
                    if (child != null) child.DestroyDecal();
                }
            }
        }

        Vector3 safePos = PickRandomSafeRespawnPosition();
        Vector3 arenaCenter = MotorBrawl.Derby.DerbyArenaManager.Instance != null
            ? MotorBrawl.Derby.DerbyArenaManager.Instance.ArenaCenter
            : Vector3.zero;
        Vector3 focal = MotorBrawl.Core.GameModeConfig.IsToiletArena
            ? MotorBrawl.Core.ToiletArenaEngine.GetToiletArenaFocalPoint(arenaCenter)
            : arenaCenter;
        Quaternion safeRot = MotorBrawl.Core.DerbyArenaEngine.ComputeInwardFacingRotation(safePos, focal);

        transform.position = safePos;
        transform.rotation = safeRot;
        if (player.vehicleRB != null)
        {
            player.vehicleRB.isKinematic = false;
            player.vehicleRB.useGravity = true;
            player.vehicleRB.position = safePos;
            player.vehicleRB.rotation = safeRot;
            player.vehicleRB.velocity = Vector3.zero;
            player.vehicleRB.angularVelocity = Vector3.zero;
        }
        if (transform.parent != null && transform.parent.childCount > 1)
        {
            Transform wheelsModels = transform.parent.GetChild(1);
            wheelsModels.localPosition = transform.localPosition;
            wheelsModels.localRotation = transform.localRotation;
        }
        Physics.SyncTransforms();

        player.targetFloorTorque = player.targetCarTorque = player.reinitTorqueTimer = -1;
        player.votesForMaintingFloorTorque = 0;
        player.vehicleTorque = player.savedVehicleTorque;
        player.vehicleMaxSpeed = player.savedMaxSpeed;
        player.speedIncrementEnabled = true;
        player.vehicleReversed = false;
        player.timerReversed = 0f;

        RandomModifierGet heldModifier = player.GetComponent<RandomModifierGet>();
        if (heldModifier != null)
            heldModifier.ResetModifiers();
        if (playerHud != null)
            playerHud.LoseHeldModifier();

        // Getting flushed down the toilet always costs a life (even if blink immunity hadn't faded) unless infiniteLifes!
        if (!infiniteLifes)
            player.lifes--;

        if (MotorBrawl.HotPotato.HotPotatoManager.Instance != null)
            MotorBrawl.HotPotato.HotPotatoManager.Instance.NotifyPlayerRespawnedFromFall(player.playerNum);
        if (MotorBrawl.CrownRush.CrownRushManager.Instance != null)
            MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerRespawnedFromFall(player.playerNum);

        if (playerHud != null)
            playerHud.UpdateLifes(player.lifes);

        if (player.lifes > 0 && AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Respawn_SFX");

        if (player.lifes <= 0)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("PlayerEliminated_SFX");

            if (playersHUDManager != null)
            {
                PlayersHUD hud = playersHUDManager.GetPlayerHUD(player.playerNum);
                if (hud != null)
                {
                    Transform cm = hud.transform.Find("CurrentModifier");
                    Image img = cm != null ? cm.GetComponent<Image>() : null;
                    if (img != null) img.color -= new Color(0, 0, 0, 0.3f);
                }
            }

            OnPlayerEliminated?.Invoke(player.playerNum);
            if (transform.parent != null)
                transform.parent.gameObject.SetActive(false);
        }
        else
        {
            if (RespawnParticles != null) RespawnParticles.Play();
            SetLayerRecursively(transform, 9);
            if (carRender != null && ghostMat != null)
                carRender.sharedMaterial = ghostMat;
            ghostTextureEnabled = true;
            timerRespawn = 3f;
            inmunity = true;
        }

        exitCamera = false;
    }

    internal IEnumerator LerpVehicleMaxSpeed(float _targetValue, float _lerpTime)
    {
        if (player == null) yield break;
        if (_lerpTime <= 0.0001f)
        {
            player.vehicleMaxSpeed = _targetValue;
            yield break;
        }
        float startValue = player.vehicleMaxSpeed;
        float lerpTimer = 0f;
        while (lerpTimer < _lerpTime)
        {
            yield return null;
            if (player == null) yield break;
            lerpTimer += Time.deltaTime;
            player.vehicleMaxSpeed = Mathf.Lerp(startValue, _targetValue, Mathf.Clamp01(lerpTimer / _lerpTime));
        }
        if (player != null)
            player.vehicleMaxSpeed = _targetValue;
    }
}
