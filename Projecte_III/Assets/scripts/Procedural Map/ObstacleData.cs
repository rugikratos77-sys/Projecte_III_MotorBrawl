using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObstacleData : MonoBehaviour
{
    Transform[] possiblePositions;
    public GameObject[] obstacleArray;
    GameObject[] obstacleToSpawn;
    //MeshRenderer mesh;
    //MeshCollider col;
    int _randomObject;
    int numOfInstances = 1;

    public int roadType;
    public float carWeight = 1700.0f;
    private bool _initialized;

    // Start is called before the first frame update
    void Start()
    {
        if (_initialized) return;

        ObstacleSelectionScript parentObstacleGeneration = GetComponentInParent<ObstacleSelectionScript>();
        int parentPercent = parentObstacleGeneration != null ? parentObstacleGeneration.randomPercent : 0;
        int tier = Time.timeSinceLevelLoad <= 60 ? 0 : (Time.timeSinceLevelLoad <= 120 ? 1 : 2);
        InitializeInternal(tier, parentPercent, useSeed: false, seed: 0);
    }

    public void InitializeDeterministic(int seed, int difficultyTier, int parentRandomPercent)
    {
        if (_initialized) return;
        InitializeInternal(difficultyTier, parentRandomPercent, useSeed: true, seed: seed == 0 ? 4242 : seed);
    }

    private void InitializeInternal(int difficultyTier, int parentRandomPercent, bool useSeed, int seed)
    {
        _initialized = true;
        if (obstacleArray == null || obstacleArray.Length == 0) return;
        if (roadType < 0 || roadType >= transform.childCount) return;

        Random.State prevState = Random.state;
        if (useSeed) Random.InitState(seed);

        try
        {
            if (difficultyTier <= 0)
            {
                if (parentRandomPercent < 50)
                    numOfInstances = 1;
                else if (parentRandomPercent < 80)
                    numOfInstances = 2;
                else
                    numOfInstances = 1;
            }
            else if (difficultyTier == 1)
            {
                if (parentRandomPercent < 50)
                    numOfInstances = 2;
                else if (parentRandomPercent < 80)
                    numOfInstances = 1;
                else
                    numOfInstances = 2;
            }
            else
            {
                if (parentRandomPercent < 50)
                    numOfInstances = 1;
                else if (parentRandomPercent < 80)
                    numOfInstances = 2;
                else
                    numOfInstances = 1;
            }

            possiblePositions = new Transform[transform.GetChild(roadType).childCount];
            for (int i = 0; i < possiblePositions.Length; i++)
            {
                possiblePositions[i] = transform.GetChild(roadType).GetChild(i);
            }
            if (possiblePositions.Length == 0) return;

            // F-154: Spawn 2-3 random item modifier boxes per modifier cluster in Road Mode!
            bool isModifierBoxGroup = gameObject.name.IndexOf("Modifier", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (isModifierBoxGroup)
                numOfInstances = Mathf.Max(numOfInstances, Random.Range(2, 4));

            numOfInstances = Mathf.Min(numOfInstances, possiblePositions.Length);
            obstacleToSpawn = new GameObject[numOfInstances];

            for (int i = 0; i < numOfInstances; i++)
            {
                _randomObject = Random.Range(0, obstacleArray.Length);
                obstacleToSpawn[i] = Instantiate(obstacleArray[_randomObject], transform);
            }

            SpawnObstacle();

            if (useSeed)
            {
                for (int i = 0; i < obstacleToSpawn.Length; i++)
                {
                    if (obstacleToSpawn[i] == null) continue;
                    foreach (ObstacleWithChildsData owc in obstacleToSpawn[i].GetComponentsInChildren<ObstacleWithChildsData>(true))
                    {
                        if (owc != null) owc.InitializeDeterministic(seed ^ ((i + 1) * 3571));
                    }
                }
            }
        }
        finally
        {
            if (useSeed) Random.state = prevState;
        }
    }

    public void SpawnObstacle()
    {
        if (obstacleToSpawn == null || possiblePositions == null || possiblePositions.Length == 0) return;

        List<int> pickedPositions = new List<int>(obstacleToSpawn.Length);
        int maxAttempts = Mathf.Max(16, possiblePositions.Length * 4);
        int attempts = 0;

        for (int i = 0; i < obstacleToSpawn.Length; i++)
        {
            if (obstacleToSpawn[i] == null) continue;
            int _random = Random.Range(0, possiblePositions.Length);

            if (!pickedPositions.Contains(_random))
            {
                Transform _spawnedPosition = possiblePositions[_random];
                if (_spawnedPosition == null)
                {
                    pickedPositions.Add(_random);
                    continue;
                }

                obstacleToSpawn[i].transform.position = _spawnedPosition.position;
                if (this.name.Contains("Bird"))
                {
                    ShitterBirdScript bird = obstacleToSpawn[i].GetComponent<ShitterBirdScript>();
                    if (bird != null) bird.InitValues(_spawnedPosition.forward, 5.0f);
                }
                else
                {
                    obstacleToSpawn[i].transform.rotation = _spawnedPosition.rotation;
                }

                if (this.name.Contains("Car"))
                {
                    Rigidbody spawnRB = obstacleToSpawn[i].GetComponent<Rigidbody>();
                    if (spawnRB == null) spawnRB = obstacleToSpawn[i].AddComponent<Rigidbody>();
                    spawnRB.mass = carWeight;
                }
                pickedPositions.Add(_random);
            }
            else if (++attempts < maxAttempts)
            {
                i--;
            }
        }
    }
}
