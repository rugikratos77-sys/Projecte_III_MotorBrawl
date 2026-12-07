using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObjectDisplacementScript : MonoBehaviour
{
    float movementPosition;

    // Start is called before the first frame update
    void Start()
    {
        // F-031: Smooth, lively Mediterranean arcade cruise speed instead of jarring 80 m/s warp blur
        movementPosition = 34f;
        if (gameObject.name.Contains("Butterfly"))
            movementPosition += Random.Range(4f, 10f);
    }

    // Update is called once per frame
    void Update()
    {
        transform.position += new Vector3(0, 0, movementPosition * Time.deltaTime);

        if (transform.position.z >= 260f)
            Destroy(gameObject);
    }
}
