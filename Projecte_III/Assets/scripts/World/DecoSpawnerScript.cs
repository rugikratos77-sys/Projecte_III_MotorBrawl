using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DecoSpawnerScript : MonoBehaviour
{
    public GameObject[] objectsArray;
    int randomNumber;
    float timePassedSinceSpawn;
    public float timeLimit;
    public float randomTimeLimitOffset;
    float randomTimeAdded;
    GameObject ObjectInstantiated;
    public float ObjectScale;

    Vector3 butterflySpawnOffset;

    int _spawnCounter;

    // Start is called before the first frame update
    void Start()
    {
        timePassedSinceSpawn = timeLimit;
        if (objectsArray == null || objectsArray.Length == 0) return;

        // F-031: Pre-populate the entire visible Main Menu roadside avenue immediately on frame 0
        // so the menu starts lush, sunny, and cartoon-stylized instead of bare empty grass!
        bool isButterfly = gameObject.name.Contains("Butterflies");
        if (!isButterfly)
        {
            for (float z = -70f; z <= 230f; z += 26f)
            {
                SpawnStylizedMenuProp(z);
            }
            timePassedSinceSpawn = 0f;
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (objectsArray == null || objectsArray.Length == 0) return;

        bool isButterfly = gameObject.name.Contains("Butterflies");
        float effectiveInterval = isButterfly ? Mathf.Max(0.55f, timeLimit) : Mathf.Max(0.74f, timeLimit * 2.3f);
        randomTimeAdded = Random.Range(-randomTimeLimitOffset, randomTimeLimitOffset);
        if (timePassedSinceSpawn >= effectiveInterval + randomTimeAdded)
        {
            SpawnStylizedMenuProp(transform.position.z);
            timePassedSinceSpawn = 0;
        }
        else
            timePassedSinceSpawn += Time.deltaTime;
    }

    private void SpawnStylizedMenuProp(float spawnZ)
    {
        if (objectsArray == null || objectsArray.Length == 0) return;
        randomNumber = Random.Range(0, objectsArray.Length);
        bool isButterfly = gameObject.name.Contains("Butterflies");

        Vector3 spawnPos;
        if (isButterfly)
        {
            butterflySpawnOffset = new Vector3(Random.Range(-10.0f, 10.0f), Random.Range(1.0f, 4.5f), Random.Range(-10.0f, 10.0f));
            spawnPos = new Vector3(transform.position.x, 0f, spawnZ) + butterflySpawnOffset;
        }
        else
        {
            // F-031: Seat houses cleanly on the grass plane (y = -0.05 instead of sunken -2.56!) with gentle depth variety
            float sideSign = transform.position.x < 0f ? -1f : 1f;
            float baseX = sideSign * (24.5f + (_spawnCounter % 3) * 1.8f);
            spawnPos = new Vector3(baseX, -0.05f, spawnZ);
        }

        ObjectInstantiated = Instantiate(objectsArray[randomNumber], spawnPos, transform.rotation);
        float scale = isButterfly ? ObjectScale : Mathf.Clamp(ObjectScale * 0.78f, 1.55f, 2.05f);
        ObjectInstantiated.transform.localScale = new Vector3(scale, scale, scale);
        ObjectInstantiated.AddComponent<ObjectDisplacementScript>();

        // F-031: Stylize dynamically spawned background villas into crisp cartoon cel art + ink outlines
        // and add matching roadside Mediterranean trees, glowing streetlamps & terracotta flower planters!
        if (MotorBrawl.Visuals.VisualPolishManager.Instance != null)
            MotorBrawl.Visuals.VisualPolishManager.Instance.StylizeHierarchy(ObjectInstantiated.transform);

        if (!isButterfly)
        {
            float sideSign = transform.position.x < 0f ? -1f : 1f;
            MotorBrawl.Visuals.ProceduralTileBeautifier.AttachMenuRoadsideAccents(
                ObjectInstantiated.transform, sideSign, _spawnCounter);
        }

        _spawnCounter++;
        Destroy(ObjectInstantiated, 16f);
    }
}
