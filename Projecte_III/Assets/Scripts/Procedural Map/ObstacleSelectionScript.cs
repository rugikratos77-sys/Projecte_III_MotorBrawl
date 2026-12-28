using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObstacleSelectionScript : MonoBehaviour
{
    //Escollir Obstacle - Mirar forma carretera - retornar tipus al fill
    [SerializeField] GameObject[] ObstacleSelection;
    GameObject[] ObjectSelected;
    int roadType;
    int numOfObstacleTypes = 1;

    //Check randomPercent on "ObstacleData" to set # of obstacles of the same prefab
    [HideInInspector] public int randomPercent;
    private bool _initialized;

    // Start is called before the first frame update
    void Start()
    {
        if (_initialized) return;

        bool isOnline = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
            && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive;
        if (isOnline)
        {
            InitializeDeterministic(ComputePositionSeed(transform.position), 0);
            return;
        }

        int tier = Time.timeSinceLevelLoad <= 60 ? 0 : (Time.timeSinceLevelLoad <= 120 ? 1 : 2);
        InitializeInternal(tier, useSeed: false, seed: 0);
    }

    public static int ComputePositionSeed(Vector3 pos)
    {
        int hx = Mathf.RoundToInt(pos.x * 10f) * 73856093;
        int hy = Mathf.RoundToInt(pos.y * 10f) * 19349663;
        int hz = Mathf.RoundToInt(pos.z * 10f) * 83492791;
        int s = hx ^ hy ^ hz;
        return s == 0 ? 1337 : s;
    }

    /// <summary>
    /// F-042: Synchronously builds this tile's obstacles & boxes using the exact Host RNG seed and
    /// difficulty tier so Host and Clients generate the 100% identical road layout.
    /// </summary>
    public void InitializeDeterministic(int seed, int difficultyTier)
    {
        if (_initialized) return;
        InitializeInternal(difficultyTier, useSeed: true, seed: seed == 0 ? 1337 : seed);
    }

    private void InitializeInternal(int difficultyTier, bool useSeed, int seed)
    {
        _initialized = true;
        if (ObstacleSelection == null || ObstacleSelection.Length == 0) return;

        Random.State prevState = Random.state;
        if (useSeed) Random.InitState(seed);

        try
        {
            randomPercent = Random.Range(0, 100);
            if (difficultyTier <= 0)
            {
                if (randomPercent < 50)
                    numOfObstacleTypes = 1;
                else if (randomPercent < 80)
                    numOfObstacleTypes = 1;
                else
                    numOfObstacleTypes = 2;
            }
            else if (difficultyTier == 1)
            {
                if (randomPercent < 50)
                    numOfObstacleTypes = 1;
                else if (randomPercent < 80)
                    numOfObstacleTypes = 1;
                else
                    numOfObstacleTypes = 3;
            }
            else
            {
                if (randomPercent < 50)
                    numOfObstacleTypes = 3;
                else if (randomPercent < 80)
                    numOfObstacleTypes = 2;
                else
                    numOfObstacleTypes = 4;
            }

            numOfObstacleTypes = Mathf.Min(numOfObstacleTypes, ObstacleSelection.Length);
            ObjectSelected = new GameObject[numOfObstacleTypes];

            List<int> pickedObstacles = new List<int>();
            RoadData parentRoad = GetComponentInParent<RoadData>();
            roadType = parentRoad != null ? (int)parentRoad.RoadType : 0;

            int maxAttempts = Mathf.Max(16, ObstacleSelection.Length * 4);
            int attempts = 0;
            for (int i = 1; i <= numOfObstacleTypes; i++)
            {
                int _random = Random.Range(0, ObstacleSelection.Length);

                if (!pickedObstacles.Contains(_random))
                {
                    GameObject prefab = ObstacleSelection[_random];
                    pickedObstacles.Add(_random);
                    if (prefab == null) continue;
                    ObjectSelected[i - 1] = Instantiate(prefab, transform);
                    ObstacleData od = ObjectSelected[i - 1].GetComponent<ObstacleData>();
                    if (od != null)
                    {
                        od.roadType = (transform.parent != null && transform.parent.name.Contains("2")) ? roadType + 2 : roadType;
                        if (useSeed)
                        {
                            od.InitializeDeterministic(seed ^ (i * 7919), difficultyTier, randomPercent);
                        }
                    }
                }
                else if (++attempts < maxAttempts)
                {
                    i--;
                }
            }

            // F-154: Boost random item modifier box spawns in Road Mode so players get plenty of crates!
            // Deterministic on the exact same RNG stream so Online Host & Clients stay 100% synced.
            int modifierPrefabIdx = -1;
            for (int k = 0; k < ObstacleSelection.Length; k++)
            {
                if (ObstacleSelection[k] != null
                    && ObstacleSelection[k].name.IndexOf("Modifier", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    modifierPrefabIdx = k;
                    break;
                }
            }
            if (modifierPrefabIdx >= 0 && !pickedObstacles.Contains(modifierPrefabIdx) && Random.Range(0, 100) < 82)
            {
                GameObject bonusMod = Instantiate(ObstacleSelection[modifierPrefabIdx], transform);
                ObstacleData bonusOd = bonusMod.GetComponent<ObstacleData>();
                if (bonusOd != null)
                {
                    bonusOd.roadType = (transform.parent != null && transform.parent.name.Contains("2")) ? roadType + 2 : roadType;
                    if (useSeed)
                        bonusOd.InitializeDeterministic(seed ^ 0x5F3759D, difficultyTier, randomPercent);
                }
            }
        }
        finally
        {
            if (useSeed) Random.state = prevState;
        }
    }
}
