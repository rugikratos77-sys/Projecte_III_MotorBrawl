using UnityEngine;
using UnityEditor;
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

    const int tilesMargin = 3;

    GameObject newRoad;

    // Start is called before the first frame update
    void Start()
    {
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

        // Rebuild runtime NavMeshData for Unity 2022.3 compatibility (replaces legacy 2020.3 baked asset)
        RebuildNavMeshSafely();

        if (lastTile != null)
            GetCheckpointPositions(ref lastTile);

        if (cameraFollow != null)
            cameraFollow.EnsureAgentOnNavMesh();
    }

    public void SpawnNextTile()
    {
        StartCoroutine(CalculateNewTile());
    }

    private void RebuildNavMeshSafely()
    {
        if (navMesh == null) return;
        try
        {
            // Remove legacy pre-baked asset reference if present and build a fresh runtime NavMeshData
            navMesh.BuildNavMesh();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[GenerateNewTile] NavMesh build warning: " + ex.Message);
        }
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
        if (checkPoints != null)
        {
            for (int j = 0; j < checkPoints.childCount; j++)
            {
                outList.Add(checkPoints.GetChild(j).position);
            }
        }

        if (outList.Count > 0)
            cameraFollow.AddCheckPoints(ref outList);
    }

    public IEnumerator CalculateNewTile()
    {
        if (lastTile == null) yield break;

        newRoad = null;

        float random = Random.Range(0f, 100f);
        RoadData.Type roadType = lastTile.GetRoadType(random);

        if (roadType == RoadData.Type.STRAIGHT)
            StartCoroutine(GetNewRoad(straightRoads, maxSpawnRates.straight));
        else if (roadType == RoadData.Type.LEFT)
            StartCoroutine(GetNewRoad(leftRoads, maxSpawnRates.left));
        else if (roadType == RoadData.Type.RIGHT)
            StartCoroutine(GetNewRoad(rightRoads, maxSpawnRates.right));

        // Safety fallback if a road list was empty
        if (newRoad == null && straightRoads.Count > 0)
            StartCoroutine(OptimizedInstantiate(straightRoads[0].transform));

        int waitFrames = 0;
        while (newRoad == null && waitFrames < 10)
        {
            waitFrames++;
            yield return null;
        }
        if (newRoad == null) yield break;

        RoadData newObject = newRoad.GetComponent<RoadData>();
        Transform child = FindNewSpawnRecursive(lastTile.transform);
        if (newObject == null || child == null)
        {
            Debug.LogWarning("[GenerateNewTile] Missing RoadData or NewSpawn transform on tile.");
            yield break;
        }

        newObject.transform.position = child.position;
        newObject.transform.rotation = Quaternion.RotateTowards(newObject.transform.rotation, child.rotation, 360f);
        newObject.gameObject.SetActive(true);

        if (transform.childCount > tilesMargin)
            Destroy(transform.GetChild(0).gameObject);

        lastTile = newObject;

        GetCheckpointPositions(ref newObject);

        if (navMesh != null)
        {
            if (navMesh.navMeshData == null)
                navMesh.BuildNavMesh();
            else
                navMesh.UpdateNavMesh(navMesh.navMeshData);
        }

        if (cameraFollow != null)
        {
            cameraFollow.EnsureAgentOnNavMesh();
            cameraFollow.UpdateDestination();
        }

        yield return null;
    }

    IEnumerator GetNewRoad(List<RoadData> _roadList, float _maxSpawnRate)
    {
        if (_roadList == null || _roadList.Count == 0)
            yield break;

        float random = Random.Range(0f, Mathf.Max(0.01f, _maxSpawnRate));
        float currRndAmount = 0f;
        RoadData chosen = _roadList[_roadList.Count - 1];
        foreach (RoadData road in _roadList)
        {
            if (random >= currRndAmount && random <= currRndAmount + road.SpawnRate)
            {
                chosen = road;
                break;
            }
            currRndAmount += road.SpawnRate;
        }

        StartCoroutine(OptimizedInstantiate(chosen.transform));
        yield return null;
    }

    IEnumerator OptimizedInstantiate(Transform parent)
    {
        GameObject _newRoad = Instantiate(parent.gameObject, transform);
        _newRoad.SetActive(false);
        newRoad = _newRoad;
        yield return null;
    }
}
