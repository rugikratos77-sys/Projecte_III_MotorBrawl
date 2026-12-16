using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.AI;

public class GenerateNewTile : MonoBehaviour
{
    [SerializeField] RoadData[] tiles;

    [SerializeField] CameraNavFollowScript cameraFollow = null;
    [SerializeField] RoadData lastTile = null;

    NavMeshSurface navMesh;

    RoadData.SpawnRateSet maxSpawnRates = new RoadData.SpawnRateSet(0);

    List<RoadData> straightRoads = new List<RoadData>();
    List<RoadData> leftRoads = new List<RoadData>();
    List<RoadData> rightRoads = new List<RoadData>();

    const int tilesMargin = 5;

    public static event System.Action<GameObject> OnTileSpawned;

    GameObject newRoad;
    private readonly Queue<GameObject> spawnedTileQueue = new Queue<GameObject>();
    private readonly HashSet<int> receivedHostTileIndices = new HashSet<int>();
    private bool initialized;
    public int TilesSpawnedCount { get; private set; }

    private static bool IsOnlineClientMirror =>
        MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
        && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

    // Start is called before the first frame update
    void Start()
    {
        if (MotorBrawl.Core.GameModeConfig.IsDerbyArena)
        {
            enabled = false;
            return;
        }

        EnsureInitialized();

        // Online clients NEVER generate random tiles locally — they mirror exact tiles sent by the Host!
        if (IsOnlineClientMirror)
            return;

        // Pre-spawn 2 tiles ahead immediately so the road always extends visibly ahead of the cars
        SpawnNextTileImmediate();
        SpawnNextTileImmediate();
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        navMesh = GetComponent<NavMeshSurface>();

        GameObject[] tilesGO = Resources.LoadAll<GameObject>("Prefabs/ProceduralMap");
        tiles = new RoadData[tilesGO.Length];
        for (int i = 0; i < tilesGO.Length; i++)
        {
            tiles[i] = tilesGO[i].GetComponent<RoadData>();
            if (tiles[i] == null) continue;

            if (tiles[i].RoadType == RoadData.Type.STRAIGHT)
            {
                straightRoads.Add(tiles[i]);
                maxSpawnRates.straight += tiles[i].SpawnRate;
            }
            else if (tiles[i].RoadType == RoadData.Type.LEFT)
            {
                leftRoads.Add(tiles[i]);
                maxSpawnRates.left += tiles[i].SpawnRate;
            }
            else if (tiles[i].RoadType == RoadData.Type.RIGHT)
            {
                rightRoads.Add(tiles[i]);
                maxSpawnRates.right += tiles[i].SpawnRate;
            }
        }

        if (lastTile != null)
        {
            spawnedTileQueue.Enqueue(lastTile.gameObject);
            GetCheckpointPositions(ref lastTile);
        }
    }

    public void SpawnNextTile()
    {
        SpawnNextTileImmediate();
    }

    public bool SpawnNextTileImmediate()
    {
        if (MotorBrawl.Core.GameModeConfig.IsDerbyArena) return false;
        EnsureInitialized();
        if (IsOnlineClientMirror) return false;
        if (lastTile == null) return false;

        float random = Random.Range(0f, 100f);
        RoadData.Type roadType = lastTile.GetRoadType(random);

        RoadData chosenPrefab = PickRoadPrefab(roadType);
        if (chosenPrefab == null)
            chosenPrefab = PickRoadPrefab(RoadData.Type.STRAIGHT);
        if (chosenPrefab == null)
            return false;

        Transform spawnAnchor = FindNewSpawnRecursive(lastTile.transform);
        if (spawnAnchor == null)
        {
            Debug.LogWarning("[GenerateNewTile] Missing NewSpawn transform on tile: " + lastTile.name);
            return false;
        }

        int obstacleSeed = Random.Range(1, int.MaxValue);
        Vector3 spawnPos = spawnAnchor.position;
        Quaternion spawnRot = Quaternion.RotateTowards(chosenPrefab.transform.rotation, spawnAnchor.rotation, 360f);

        int tileSeq = TilesSpawnedCount;
        bool spawned = InstantiateAndRegisterTile(chosenPrefab, spawnPos, spawnRot, obstacleSeed, tileSeq);
        if (spawned && MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
            && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsHost)
        {
            MotorBrawl.Online.OnlineMultiplayerManager.Instance.RecordAndBroadcastTileSpawn(
                chosenPrefab.gameObject.name, spawnPos, spawnRot, obstacleSeed);
        }
        return spawned;
    }

    /// <summary>
    /// Host-authoritative tile replication for online clients: spawns the exact road prefab at the
    /// exact world position, rotation, and obstacle RNG seed sent by the Host.
    /// </summary>
    public bool SpawnExactTileFromHost(MotorBrawl.Core.OnlineTileSpawnPacket pkt)
    {
        if (MotorBrawl.Core.GameModeConfig.IsDerbyArena)
            return false;
        EnsureInitialized();
        if (receivedHostTileIndices.Contains(pkt.SequenceIndex))
            return false;

        RoadData chosenPrefab = FindPrefabByName(pkt.PrefabName);
        if (chosenPrefab == null)
            chosenPrefab = PickRoadPrefab(RoadData.Type.STRAIGHT);
        if (chosenPrefab == null)
            return false;

        receivedHostTileIndices.Add(pkt.SequenceIndex);
        return InstantiateAndRegisterTile(chosenPrefab, pkt.Position, pkt.Rotation, pkt.ObstacleSeed, pkt.SequenceIndex);
    }

    private RoadData FindPrefabByName(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName) || tiles == null) return null;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] != null && tiles[i].gameObject.name == prefabName)
                return tiles[i];
        }
        return null;
    }

    private bool InstantiateAndRegisterTile(RoadData chosenPrefab, Vector3 spawnPos, Quaternion spawnRot, int obstacleSeed, int sequenceIndex = -1)
    {
        GameObject instance = Instantiate(chosenPrefab.gameObject, transform);
        instance.SetActive(false);

        RoadData newObject = instance.GetComponent<RoadData>();
        if (newObject == null)
        {
            Destroy(instance);
            return false;
        }

        newObject.transform.position = spawnPos;
        newObject.transform.rotation = spawnRot;

        newObject.gameObject.SetActive(true);

        // F-042: Initialize every obstacle & item box synchronously using the exact Host seed + tile difficulty tier
        // instead of relying on next-frame Start() (which ran after Random.state was restored and desynced Clients!).
        bool isOnline = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
            && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive;
        if (obstacleSeed != 0 && (isOnline || sequenceIndex >= 0))
        {
            int difficultyTier = isOnline
                ? (sequenceIndex < 8 ? 0 : (sequenceIndex < 16 ? 1 : 2))
                : (Time.timeSinceLevelLoad <= 60f ? 0 : (Time.timeSinceLevelLoad <= 120f ? 1 : 2));

            ObstacleSelectionScript[] selectors = instance.GetComponentsInChildren<ObstacleSelectionScript>(true);
            for (int s = 0; s < selectors.Length; s++)
            {
                if (selectors[s] != null)
                    selectors[s].InitializeDeterministic(obstacleSeed ^ ((s + 1) * 104729), difficultyTier);
            }

            ObstacleWithChildsData[] childObs = instance.GetComponentsInChildren<ObstacleWithChildsData>(true);
            for (int c = 0; c < childObs.Length; c++)
            {
                if (childObs[c] != null)
                    childObs[c].InitializeDeterministic(obstacleSeed ^ ((c + 1) * 65537));
            }
        }

        OnTileSpawned?.Invoke(instance);

        spawnedTileQueue.Enqueue(instance);
        lastTile = newObject;
        TilesSpawnedCount++;

        GetCheckpointPositions(ref newObject);

        // Safely retire old tiles far behind the camera while never destroying lastTile
        while (spawnedTileQueue.Count > tilesMargin)
        {
            GameObject oldest = spawnedTileQueue.Peek();
            if (oldest == null)
            {
                spawnedTileQueue.Dequeue();
                continue;
            }
            if (oldest == lastTile.gameObject)
                break;

            // Only destroy oldest tile once the camera has moved well past it (safe margin for trailing cars)
            if (cameraFollow != null && Vector3.Distance(cameraFollow.transform.position, oldest.transform.position) < 85f)
                break;

            spawnedTileQueue.Dequeue();
            Destroy(oldest);
        }

        if (cameraFollow != null)
        {
            cameraFollow.UpdateDestination();
        }

        return true;
    }

    private RoadData PickRoadPrefab(RoadData.Type roadType)
    {
        List<RoadData> list = straightRoads;
        float maxRate = maxSpawnRates.straight;
        if (roadType == RoadData.Type.LEFT && leftRoads.Count > 0)
        {
            list = leftRoads;
            maxRate = maxSpawnRates.left;
        }
        else if (roadType == RoadData.Type.RIGHT && rightRoads.Count > 0)
        {
            list = rightRoads;
            maxRate = maxSpawnRates.right;
        }

        if (list == null || list.Count == 0) return null;

        float random = Random.Range(0f, Mathf.Max(0.01f, maxRate));
        float acc = 0f;
        foreach (RoadData road in list)
        {
            if (random >= acc && random <= acc + road.SpawnRate)
                return road;
            acc += road.SpawnRate;
        }
        return list[list.Count - 1];
    }

    private static Transform FindNewSpawnRecursive(Transform root)
    {
        if (root == null) return null;
        if (root.childCount > 0)
        {
            Transform direct = root.GetChild(0).Find("NewSpawn");
            if (direct != null) return direct;
        }
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "NewSpawn") return t;
        }
        return null;
    }

    void GetCheckpointPositions(ref RoadData tile)
    {
        if (tile == null || cameraFollow == null) return;

        List<Vector3> outList = new List<Vector3>();

        Transform checkPoints = tile.GetCheckpoints();
        if (checkPoints != null && checkPoints.childCount > 0)
        {
            for (int j = 0; j < checkPoints.childCount; j++)
            {
                outList.Add(checkPoints.GetChild(j).position);
            }
        }
        else
        {
            // Fallback if any prefab has no Checkpoint children: use NewSpawn so the path never breaks
            Transform ns = FindNewSpawnRecursive(tile.transform);
            if (ns != null) outList.Add(ns.position);
        }

        if (outList.Count > 0)
            cameraFollow.AddCheckPoints(ref outList);
    }

    public IEnumerator CalculateNewTile()
    {
        SpawnNextTileImmediate();
        yield return null;
    }
}
