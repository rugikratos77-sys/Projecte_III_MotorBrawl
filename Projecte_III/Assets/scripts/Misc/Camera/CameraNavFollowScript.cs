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

    bool gameStarted = false;

    // Start is called before the first frame update
    void Start()
    {
        navMeshAgent = GetComponent<NavMeshAgent>();

        navMeshAgent.speed = 0;
        savedSpeed = 7;

        players = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();
        firstPlayer = players.GetPlayer(0).GetComponent<PlayerVehicleScript>();

        StartCoroutine(StartDelayCoroutine());
    }

    // Update is called once per frame
    void Update()
    {
        if (firstPlayer != null && firstPlayer.timerStartRace < 0 && !gameStarted)
        {
            EnsureAgentOnNavMesh();
            if (navMeshAgent != null) navMeshAgent.speed = 7;
            gameStarted = true;
            UpdateDestination();
        }

        if (!gameStarted)
            return;

        int nearestPlayer = GetNearestPlayerFromLimit();

        if (savedSpeed < 10)
            savedSpeed += Time.deltaTime * 0.04f;

        float currentSpeed = navMeshAgent != null ? navMeshAgent.speed : savedSpeed;
        if (nearestPlayer != -1)
        {
            Transform _player = players.GetPlayer(nearestPlayer);
            Vector3 velocity = _player.GetComponent<PlayerVehicleScript>().vehicleRB.velocity;
            velocity = new Vector3(velocity.x, 0, velocity.z);

            if (_player.InverseTransformDirection(limit.position - _player.transform.position).z > 10)
                currentSpeed = Mathf.Max(4f, velocity.magnitude - 0.2f);
            else
                currentSpeed = Mathf.Max(7f, velocity.magnitude + 2.5f);
        }
        else if (currentSpeed < savedSpeed)
            currentSpeed += Time.deltaTime * 0.5f;
        else if (currentSpeed > savedSpeed)
            currentSpeed -= Time.deltaTime * 0.5f;

        if (navMeshAgent != null)
            navMeshAgent.speed = currentSpeed;

        // If NavMeshAgent lost NavMesh (e.g. during tile update), smoothly drive directly along checkpoints and try re-binding
        if (cameraCheckpoints.Count > 0)
        {
            Vector3 targetPt = cameraCheckpoints[0];
            bool agentReady = navMeshAgent != null && navMeshAgent.enabled && navMeshAgent.isOnNavMesh;
            if (!agentReady)
            {
                EnsureAgentOnNavMesh();
                agentReady = navMeshAgent != null && navMeshAgent.enabled && navMeshAgent.isOnNavMesh;
            }

            if (!agentReady)
            {
                Vector3 flatTarget = new Vector3(targetPt.x, transform.position.y, targetPt.z);
                Vector3 dir = flatTarget - transform.position;
                if (dir.sqrMagnitude > 0.001f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Time.deltaTime * 6f);
                }
                transform.position = Vector3.MoveTowards(transform.position, flatTarget, Mathf.Max(5f, currentSpeed) * Time.deltaTime);
            }
            else if (!navMeshAgent.hasPath && !navMeshAgent.pathPending)
            {
                navMeshAgent.SetDestination(targetPt);
            }

            // Use horizontal XZ distance so slight NavMesh height differences never freeze the camera at a checkpoint
            float flatDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(targetPt.x, targetPt.z));
            if (flatDist < 1.5f)
            {
                if (cameraCheckpoints.Count > 1)
                    cameraCheckpoints.RemoveAt(0);
                UpdateDestination();
            }
        }
    }

    private int GetNearestPlayerFromLimit()
    {
        int nearestPlayer = -1;
        float distance = 100;
        if (players == null) return -1;
        for (int i = 0; i < players.numOfPlayers; i++)
        {
            Transform pTrans = players.GetPlayer(i);
            if (pTrans == null || (pTrans.parent != null && !pTrans.parent.gameObject.activeSelf))
                continue;
            PlayerVehicleScript _player = pTrans.GetComponent<PlayerVehicleScript>();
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
        if (navMeshAgent == null) navMeshAgent = GetComponent<NavMeshAgent>();
        if (navMeshAgent == null) return;

        if (!navMeshAgent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 12f, NavMesh.AllAreas))
            {
                navMeshAgent.enabled = false;
                transform.position = new Vector3(hit.position.x, hit.position.y, hit.position.z);
                navMeshAgent.enabled = true;
                if (navMeshAgent.isOnNavMesh)
                    navMeshAgent.Warp(hit.position);
            }
        }
    }

    public void UpdateDestination()
    {
        if (cameraCheckpoints.Count == 0) return;
        EnsureAgentOnNavMesh();
        if (navMeshAgent != null && navMeshAgent.enabled && navMeshAgent.isOnNavMesh)
        {
            navMeshAgent.SetDestination(cameraCheckpoints[0]);
        }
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
        Debug.Log("Goal Reached");
        StartCoroutine(StopCarCoroutine());
    }

    IEnumerator StartDelayCoroutine()
    {
        yield return new WaitForSeconds(startDelay);
        UpdateDestination();
    }

    IEnumerator StopCarCoroutine()
    {
        while (navMeshAgent.speed > 0.0f)
        {
            yield return new WaitForEndOfFrame();
            navMeshAgent.speed -= stopSpeed * Time.deltaTime;
        }

        if (navMeshAgent.speed < 0.0f) navMeshAgent.speed = 0.0f;
    }
}
