using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RoadData : MonoBehaviour
{
    public enum Type { STRAIGHT = 0, LEFT, RIGHT, COUNT };
    public Type roadType = Type.COUNT;

    public int baseSpawnRate = 60;

    [System.Serializable]
    public class SpawnRateSet
    {
        public float straight = 0, left = 0, right = 0;
        public SpawnRateSet() { }
        public SpawnRateSet(float _initValue) { straight = left = right = _initValue; }
        public SpawnRateSet(float _straight, float _left, float _right) { straight = _straight; left = _left; right = _right; }
    }
    public SpawnRateSet spawnRates = new SpawnRateSet();

    public Type RoadType { get { return roadType; } }
    public int SpawnRate { get { return baseSpawnRate; } }

    private Vector3 originalSize;
    private bool ratesNormalized;

    void Awake()
    {
        EnsureRatesNormalized();
    }

    // Start is called before the first frame update
    void Start()
    {
        originalSize = transform.localScale;
        EnsureRatesNormalized();
        //transform.localScale -= new Vector3(0.2f, 0, 0.2f);
    }

    private void EnsureRatesNormalized()
    {
        if (ratesNormalized) return;
        ratesNormalized = true;

        float maxSpawnRate = spawnRates.straight + spawnRates.left + spawnRates.right;
        if (maxSpawnRate <= 0.001f)
        {
            spawnRates.straight = 100f;
            spawnRates.left = 0f;
            spawnRates.right = 0f;
            return;
        }
        if (!Mathf.Approximately(maxSpawnRate, 100f))
        {
            float spawnDiff = 100f / maxSpawnRate;
            spawnRates.straight *= spawnDiff;
            spawnRates.left *= spawnDiff;
            spawnRates.right *= spawnDiff;
        }
    }

    private void Update()
    {
        /*if (transform.localScale.x < originalSize.x)
            transform.localScale += new Vector3(0.001f, 0, 0);
        if (transform.localScale.z < originalSize.z)
            transform.localScale += new Vector3(0, 0, 0.001f);*/
    }

    public Transform GetCheckpoints()
    {
        return transform.GetChild(1);
    }

    public Type GetRoadType(float _percentage)
    {
        EnsureRatesNormalized();
        if (_percentage < 0 || _percentage > 100) Debug.LogError("Percentage was out of range: " + _percentage);

        if (_percentage < spawnRates.straight)
        {
            return Type.STRAIGHT;
        }
        else if (_percentage >= spawnRates.straight && _percentage < spawnRates.straight + spawnRates.left)
        {
            return Type.LEFT;
        }
        else
        {
            return Type.RIGHT;
        }

    }

}
