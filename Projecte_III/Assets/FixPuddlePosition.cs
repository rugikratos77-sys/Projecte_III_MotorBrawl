using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FixPuddlePosition : MonoBehaviour
{
    [SerializeField] ColliderManager upCol, downCol;

    void Start()
    {
        if (upCol != null) upCol.tagsToListen.Add("Road");
        if (downCol != null) downCol.tagsToListen.Add("Road");
    }

    // Update is called once per frame
    void Update()
    {
        if (upCol != null && upCol.triggered) transform.position = new Vector3(transform.position.x, transform.position.y + 0.01f, transform.position.z);
        if (downCol != null && downCol.triggered) transform.position = new Vector3(transform.position.x, transform.position.y - 0.01f, transform.position.z);
    }

}
