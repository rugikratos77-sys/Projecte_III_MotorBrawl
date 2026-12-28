using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObstacleWithChildsData : MonoBehaviour
{
    //"Pos" child objects must be the first ones under the parent object
    public int numOfPositions;
    Transform[] possiblePositions;
    [SerializeField] GameObject[] childObjects;
    MeshRenderer mesh;
    MeshCollider col;

    int countOfChildsWithoutPP;
    private bool _initialized;

    // Start is called before the first frame update
    void Start()
    {
        if (_initialized) return;

        bool isOnline = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
            && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive;
        if (isOnline)
        {
            InitializeDeterministic(ObstacleSelectionScript.ComputePositionSeed(transform.position));
            return;
        }

        InitializeInternal(useSeed: false, seed: 0);
    }

    public void InitializeDeterministic(int seed)
    {
        if (_initialized) return;
        InitializeInternal(useSeed: true, seed: seed == 0 ? 9001 : seed);
    }

    private void InitializeInternal(bool useSeed, int seed)
    {
        _initialized = true;
        mesh = GetComponent<MeshRenderer>();
        col = GetComponent<MeshCollider>();

        countOfChildsWithoutPP = transform.childCount - numOfPositions;
        int safePosCount = Mathf.Clamp(numOfPositions, 0, transform.childCount);
        if (safePosCount <= 0) return;

        possiblePositions = new Transform[safePosCount];
        for (int i = 0; i < safePosCount; i++)
        {
            possiblePositions[i] = transform.GetChild(i);
            MeshRenderer _mesh = possiblePositions[i].GetComponent<MeshRenderer>();
            if (_mesh != null)
                _mesh.enabled = false;
        }

        Random.State prevState = Random.state;
        if (useSeed) Random.InitState(seed);
        try
        {
            SpawnObstacle();
        }
        finally
        {
            if (useSeed) Random.state = prevState;
        }
    }

    public void SpawnObstacle()
    {
        int _random = Random.Range(0, possiblePositions.Length);

        Transform _spawnedPosition = possiblePositions[_random];

        transform.position = _spawnedPosition.position;
        transform.rotation = _spawnedPosition.rotation;
        transform.localScale = _spawnedPosition.localScale;

        if (mesh != null) mesh.enabled = true;

        if (col != null) col.enabled = true;

        //No va idk why
        for (int i = numOfPositions; i < countOfChildsWithoutPP; i++)
        {
            childObjects[i].transform.position = transform.GetChild(i).position;
            childObjects[i].transform.rotation = transform.GetChild(i).rotation;
            childObjects[i].transform.localScale = transform.GetChild(i).localScale;

            childObjects[i].GetComponent<MeshRenderer>().enabled = true;
            childObjects[i].GetComponent<MeshCollider>().enabled = true;
        }
    }
}
