using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpawnTileWithCollider : MonoBehaviour
{
    private BoxCollider _coll;
    [SerializeField] private Transform prefab;

    // Start is called before the first frame update
    void Start()
    {
        _coll = GetComponent<BoxCollider>();
        prefab = transform.parent.parent;
    }


    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.tag.Contains("Objective"))
        {
            GenerateNewTile generator = prefab != null && prefab.parent != null
                ? prefab.parent.GetComponent<GenerateNewTile>()
                : FindObjectOfType<GenerateNewTile>();
            if (generator != null)
            {
                generator.SpawnNextTile();
            }
            if (_coll != null)
                _coll.enabled = false;
        }
    }
}
