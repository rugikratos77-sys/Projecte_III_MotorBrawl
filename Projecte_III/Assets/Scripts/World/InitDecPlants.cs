using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InitDecPlants : MonoBehaviour
{
    [SerializeField] GameObject[] plantsToSpawn;

    // Start is called before the first frame update
    void Start()
    {
        if (plantsToSpawn == null || plantsToSpawn.Length == 0) return;
        GameObject plantToSpawn = plantsToSpawn[Random.Range(0, plantsToSpawn.Length)];
        if (plantToSpawn != null)
            Instantiate(plantToSpawn, transform);
    }

}
