using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpawnTileWithCollider : MonoBehaviour
{
    private BoxCollider _coll;
    [SerializeField] private Transform prefab;

    void Start()
    {
        _coll = GetComponent<BoxCollider>();
        if (transform.parent != null)
            prefab = transform.parent.parent;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other != null && other.CompareTag("CameraObjective"))
        {
            // CameraNavFollowScript now proactively keeps upcoming checkpoints populated;
            // disable this legacy trigger cleanly so tiles are never double-spawned.
            if (_coll != null)
                _coll.enabled = false;
        }
    }
}
