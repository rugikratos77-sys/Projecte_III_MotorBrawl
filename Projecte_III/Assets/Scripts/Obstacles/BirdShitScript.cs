using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BirdShitScript : MonoBehaviour
{
    [SerializeField] GameObject shittyDecal;
    private bool _splatted;

    // Start is called before the first frame update
    void Start()
    {
        transform.rotation = Random.rotation;
        Destroy(gameObject, 10.0f);
    }

    private void OnCollisionEnter(Collision col)
    {
        if (_splatted || col == null || col.transform == null) return;

        if (col.transform.CompareTag("PlayerVehicle"))
        {
            _splatted = true;
            if (shittyDecal != null)
                Decals.SpawnDecal(shittyDecal, col);
            Destroy(gameObject);
        }
        else if (!Decals.TagToIgnore(col.transform.tag))
        {
            _splatted = true;
            if (shittyDecal != null)
                Decals.SpawnDecal(shittyDecal, col);
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null) rb.mass = 20f;
        }
    }
}
