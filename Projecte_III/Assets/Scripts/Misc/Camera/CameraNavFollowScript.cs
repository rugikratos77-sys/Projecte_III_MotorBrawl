using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class CameraNavFollowScript : MonoBehaviour
{
    const float MARGIN = 0.5f;

    [SerializeField] GenerateNewTile roadManager;
    private PlayersManager players;

    [SerializeField] Transform cameraCheckpointsSet;
    [SerializeField] private float startDelay = 6.0f;
    [SerializeField] private float stopSpeed = 1.0f;
    [SerializeField] private Transform limit;

    [SerializeField] private List<Vector3> cameraCheckpoints = new List<Vector3>();
    private NavMeshAgent navMeshAgent;
    private int currCheckpoint = 0;
    private PlayerVehicleScript firstPlayer;

    private float savedSpeed;
    private float currentMoveSpeed;
    private float baseHeightY;

    bool gameStarted = false;
    bool _stopping = false;
    bool _roadManagerLookedUp = false;
    private PlayerVehicleScript[] _cachedVehicles;

    public int RemainingCheckpoints => cameraCheckpoints.Count;
    public float RemainingPathLength => GetRemainingPathLength();
    public float CurrentSpeed => currentMoveSpeed;

    /// <summary>
    /// Returns a world-space point on the upcoming road centerline approximately
    /// <paramref name="aheadDistance"/> meters ahead of the camera Target, allowing CPU cars
    /// to anticipate curves and stay centered on turning tiles.
    /// </summary>
    public Vector3 GetLookAheadPoint(float aheadDistance)
    {
        if (cameraCheckpoints == null || cameraCheckpoints.Count == 0)
            return transform.position + transform.forward * Mathf.Max(0f, aheadDistance);

        Vector3 prev = transform.position;
        float remaining = Mathf.Max(0f, aheadDistance);

        for (int i = 0; i < cameraCheckpoints.Count; i++)
        {
            Vector3 next = new Vector3(cameraCheckpoints[i].x, baseHeightY, cameraCheckpoints[i].z);
            float seg = Vector3.Distance(
                new Vector3(prev.x, 0f, prev.z),
                new Vector3(next.x, 0f, next.z));

            if (seg >= remaining && seg > 0.001f)
                return Vector3.Lerp(prev, next, remaining / seg);

            remaining -= seg;
            prev = next;
        }

        return prev;
    }

    void Awake()
    {
        navMeshAgent = GetComponent<NavMeshAgent>();
        // Disable NavMeshAgent immediately so NavMesh tile seams / road void holes can never trap or stall the camera;
        // we drive Target directly and smoothly along the ordered road centerline checkpoints instead.
        if (navMeshAgent != null)
        {
            navMeshAgent.speed = 0;
            navMeshAgent.enabled = false;
        }
    }

    // Start is called before the first frame update
    void Start()
    {
        if (navMeshAgent == null)
            navMeshAgent = GetComponent<NavMeshAgent>();
        if (navMeshAgent != null && navMeshAgent.enabled)
        {
            navMeshAgent.speed = 0;
            navMeshAgent.enabled = false;
        }

        baseHeightY = transform.position.y;
        savedSpeed = 7f;
        currentMoveSpeed = 0f;

        if (roadManager == null)
        {
            roadManager = FindObjectOfType<GenerateNewTile>();
            _roadManagerLookedUp = true;
        }

        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null)
        {
            players = pmObj.GetComponent<PlayersManager>();
            if (players != null && players.players != null)
            {
                _cachedVehicles = new PlayerVehicleScript[players.players.Length];
                for (int i = 0; i < players.players.Length; i++)
                {
                    Transform p = players.GetPlayer(i);
                    _cachedVehicles[i] = p != null ? p.GetComponent<PlayerVehicleScript>() : null;
                    if (firstPlayer == null && _cachedVehicles[i] != null && players.IsSlotActiveForCurrentSession(i))
                        firstPlayer = _cachedVehicles[i];
                }
                if (firstPlayer == null && _cachedVehicles.Length > 0)
                    firstPlayer = _cachedVehicles[0];
            }
        }

        StartCoroutine(StartDelayCoroutine());
    }

    // Update is called once per frame
    void Update()
    {
        if (!gameStarted && firstPlayer != null && firstPlayer.timerStartRace < 0)
        {
            currentMoveSpeed = 7f;
            gameStarted = true;
            EnsureRoadAhead();
        }

        if (!gameStarted || _stopping)
            return;

        // Proactively spawn upcoming procedural road tiles whenever remaining road distance drops below look-ahead margin
        EnsureRoadAhead();

        int nearestPlayer = GetNearestPlayerFromLimit();

        if (savedSpeed < 10f)
            savedSpeed += Time.deltaTime * 0.04f;

        if (nearestPlayer != -1 && limit != null && players != null)
        {
            Transform _player = players.GetPlayer(nearestPlayer);
            PlayerVehicleScript pv = (_cachedVehicles != null && nearestPlayer < _cachedVehicles.Length && _cachedVehicles[nearestPlayer] != null)
                ? _cachedVehicles[nearestPlayer]
                : (_player != null ? _player.GetComponent<PlayerVehicleScript>() : null);
            if (_player != null && pv != null && pv.vehicleRB != null)
            {
                Vector3 velocity = pv.vehicleRB.velocity;
                velocity = new Vector3(velocity.x, 0, velocity.z);

                if (_player.InverseTransformDirection(limit.position - _player.transform.position).z > 10)
                    currentMoveSpeed = Mathf.Max(5f, velocity.magnitude - 0.2f);
                else
                    currentMoveSpeed = Mathf.Max(7f, velocity.magnitude + 2.5f);
            }
        }
        else if (currentMoveSpeed < savedSpeed)
            currentMoveSpeed += Time.deltaTime * 1.5f;
        else if (currentMoveSpeed > savedSpeed)
            currentMoveSpeed -= Time.deltaTime * 1.5f;

        currentMoveSpeed = Mathf.Clamp(currentMoveSpeed, 5f, 26f);

        // Move smoothly along road centerline checkpoints (handles multi-checkpoint steps per frame if needed)
        float moveBudget = currentMoveSpeed * Time.deltaTime;
        int safetySteps = 0;
        while (moveBudget > 0.0001f && cameraCheckpoints.Count > 0 && safetySteps < 12)
        {
            safetySteps++;
            Vector3 cp = cameraCheckpoints[0];
            Vector3 targetPos = new Vector3(cp.x, baseHeightY, cp.z);
            Vector3 toTarget = targetPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 1.25f)
            {
                cameraCheckpoints.RemoveAt(0);
                EnsureRoadAhead();
                continue;
            }

            // Smoothly steer Target orientation along the road (look a bit ahead for buttery curve transitions)
            Vector3 lookDir = toTarget / dist;
            if (cameraCheckpoints.Count > 1)
            {
                int lookIdx = Mathf.Min(3, cameraCheckpoints.Count - 1);
                Vector3 nextCp = cameraCheckpoints[lookIdx];
                Vector3 lookAhead = new Vector3(nextCp.x - transform.position.x, 0f, nextCp.z - transform.position.z);
                if (lookAhead.sqrMagnitude > 0.25f)
                    lookDir = Vector3.Lerp(lookDir, lookAhead.normalized, 0.35f).normalized;
            }
            Quaternion desiredRot = Quaternion.LookRotation(lookDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Mathf.Clamp01(Time.deltaTime * 5.0f));

            float step = Mathf.Min(moveBudget, dist);
            transform.position += (toTarget / dist) * step;
            moveBudget -= step;
        }
    }

    private float GetRemainingPathLength()
    {
        if (cameraCheckpoints.Count == 0) return 0f;
        float total = Vector3.Distance(
            new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(cameraCheckpoints[0].x, 0f, cameraCheckpoints[0].z));
        for (int i = 0; i < cameraCheckpoints.Count - 1; i++)
        {
            Vector3 a = cameraCheckpoints[i];
            Vector3 b = cameraCheckpoints[i + 1];
            total += Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
        }
        return total;
    }

    private void EnsureRoadAhead()
    {
        if (roadManager == null && !_roadManagerLookedUp)
        {
            roadManager = FindObjectOfType<GenerateNewTile>();
            _roadManagerLookedUp = true;
        }
        if (roadManager == null) return;

        // Keep at least ~110m (~3 tiles) of procedural road spawned ahead regardless of straight (2 CPs) vs turn (24-29 CPs)
        int guard = 0;
        while ((cameraCheckpoints.Count < 3 || GetRemainingPathLength() < 110f) && guard < 4)
        {
            guard++;
            if (!roadManager.SpawnNextTileImmediate())
                break;
        }
    }

    private int GetNearestPlayerFromLimit()
    {
        int nearestPlayer = -1;
        float distance = 100;
        if (players == null || players.players == null || limit == null) return -1;
        for (int i = 0; i < players.players.Length; i++)
        {
            Transform pTrans = players.GetPlayer(i);
            if (pTrans == null || (pTrans.parent != null && !pTrans.parent.gameObject.activeSelf))
                continue;
            PlayerVehicleScript _player = (_cachedVehicles != null && i < _cachedVehicles.Length && _cachedVehicles[i] != null)
                ? _cachedVehicles[i]
                : pTrans.GetComponent<PlayerVehicleScript>();
            if (_player == null || _player.lifes <= 0 || _player.vehicleRB == null)
                continue;
            float calculatedDistance = Vector3.Distance(_player.transform.position, limit.position);
            if (_player.transform.InverseTransformDirection(_player.vehicleRB.velocity).z > 6 && calculatedDistance < distance && calculatedDistance <= 50)
            {
                distance = calculatedDistance;
                nearestPlayer = i;
            }
        }
        return nearestPlayer;
    }

    public void EnsureAgentOnNavMesh()
    {
        // Kept for API compatibility; Target now follows checkpoints directly without NavMeshAgent stalls.
    }

    public void UpdateDestination()
    {
        // Kept for API compatibility; Target continuously tracks cameraCheckpoints[0] in Update().
    }

    public void AddCheckPoints(ref List<Vector3> newCheckpoints)
    {
        foreach (var _checkPoints in newCheckpoints)
        {
            cameraCheckpoints.Add(_checkPoints);
        }
    }

    public void ReachedGoal()
    {
        if (_stopping) return;
        _stopping = true;
        StartCoroutine(StopCarCoroutine());
    }

    IEnumerator StartDelayCoroutine()
    {
        yield return new WaitForSeconds(startDelay);
        if (!gameStarted && !_stopping && firstPlayer == null)
        {
            currentMoveSpeed = 7f;
            gameStarted = true;
            EnsureRoadAhead();
        }
        UpdateDestination();
    }

    IEnumerator StopCarCoroutine()
    {
        float safeStopSpeed = Mathf.Max(0.1f, stopSpeed);
        while (currentMoveSpeed > 0.0f)
        {
            yield return null;
            currentMoveSpeed -= safeStopSpeed * Time.deltaTime;
        }

        currentMoveSpeed = 0.0f;
        gameStarted = false;
    }
}
