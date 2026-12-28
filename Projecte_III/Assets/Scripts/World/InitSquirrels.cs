using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InitSquirrels : MonoBehaviour
{
    [SerializeField] GameObject squirrelPrefab;
    [SerializeField] Transform spawnPointRef;
    [SerializeField] Utils.MinMaxFloat percentageOfNSquirrelsToSpawn;
    [SerializeField] float skipRate = 0.3f;
    [SerializeField] float stopRate = 0.1f;

    float distBetweenSquirrels = 0.8f;
    Utils.MinMaxFloat waitBetweenSpawn = new Utils.MinMaxFloat(0.2f, 1.0f);
    Utils.MinMaxVec3 squirrelScale = new Utils.MinMaxVec3(new Vector3(0.6f, 0.6f, 0.6f), new Vector3(1.4f, 1.4f, 1.4f));

    // Start is called before the first frame update
    void Start()
    {
        if (squirrelPrefab == null || spawnPointRef == null) return;
        int actualNSquirrelsToSpawn = (int)percentageOfNSquirrelsToSpawn.GetRndValue();
        if (actualNSquirrelsToSpawn <= 0) return;
        transform.Rotate(0f, Random.Range(0f, 360f), 0f);
        spawnPointRef.localPosition = transform.forward * distBetweenSquirrels;
        StartCoroutine(SpawnSquirrels(actualNSquirrelsToSpawn));
    }

    IEnumerator SpawnSquirrels(int _nSquirrelsToSpawn)
    {
        if (_nSquirrelsToSpawn <= 0 || spawnPointRef == null || squirrelPrefab == null) yield break;
        spawnPointRef.name = "squirrelSpawnRef";
        for (int i = 0; i < _nSquirrelsToSpawn; i++)
        {
            if (spawnPointRef == null) yield break;
            spawnPointRef.RotateAround(transform.position, transform.up, 360f / (float)_nSquirrelsToSpawn);
            if (Random.Range(0f, 1f) < skipRate)
                continue;

            yield return new WaitForSeconds(Mathf.Max(0.05f, waitBetweenSpawn.GetRndValue()));
            if (spawnPointRef == null || squirrelPrefab == null) yield break;
            Vector3 toCenter = transform.position - spawnPointRef.position;
            Quaternion squirrelRot = toCenter.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toCenter.normalized, spawnPointRef.up)
                : Quaternion.identity;
            GameObject instance = Instantiate(squirrelPrefab, spawnPointRef.position, squirrelRot, transform);
            instance.transform.localScale = squirrelScale.GetRndValue();

            if (Random.Range(0f, 1f) < stopRate)
                break;
        }
    }
}
