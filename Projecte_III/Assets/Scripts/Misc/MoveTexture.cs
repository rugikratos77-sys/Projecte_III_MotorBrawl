using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MoveTexture : MonoBehaviour
{
    // Scroll main texture based on time

    public float scrollSpeedX = 0.5f;
    public float scrollSpeedY = 0.5f;
    private Renderer render;
    private Material instancedMat;

    void Start()
    {
        render = GetComponent<Renderer>();
        if (render != null && render.sharedMaterial != null)
        {
            instancedMat = new Material(render.sharedMaterial);
            render.sharedMaterial = instancedMat;
        }
    }

    void Update()
    {
        if (instancedMat == null) return;
        float offsetX = Time.time * scrollSpeedX;
        float offsetY = Time.time * scrollSpeedY;
        instancedMat.mainTextureOffset = new Vector2(offsetX, offsetY);
    }

    void OnDestroy()
    {
        if (instancedMat != null)
        {
            Destroy(instancedMat);
            instancedMat = null;
        }
    }
}
