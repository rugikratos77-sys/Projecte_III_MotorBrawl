using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IgnoreMaskRecursively : MonoBehaviour
{
    private static readonly Dictionary<Material, Material> SharedOverlayMaterials = new Dictionary<Material, Material>();

    // Start is called before the first frame update
    void Start()
    {
        //IgnoreMask_Standart(transform);
        IgnoreMask_Recursive(transform);

        Destroy(this);
    }

    private static Material GetOverlayMaterial(Material source)
    {
        if (source == null) return null;
        if (source.renderQueue == 4000) return source;
        if (SharedOverlayMaterials.TryGetValue(source, out Material cached) && cached != null)
            return cached;

        Material clone = new Material(source)
        {
            name = source.name + "_IgnoreMask4000",
            renderQueue = 4000,
            hideFlags = HideFlags.HideAndDontSave
        };
        SharedOverlayMaterials[source] = clone;
        return clone;
    }

    void IgnoreMask_Standart(Transform _currTransform)
    {
        MeshRenderer mesh = _currTransform.GetComponent<MeshRenderer>();
        if (mesh != null && mesh.sharedMaterial != null)
            mesh.sharedMaterial = GetOverlayMaterial(mesh.sharedMaterial);
        SpriteRenderer sprite = _currTransform.GetComponent<SpriteRenderer>();
        if (sprite != null && sprite.sharedMaterial != null)
            sprite.sharedMaterial = GetOverlayMaterial(sprite.sharedMaterial);
    }
    void IgnoreMask_Recursive(Transform _currTransform)
    {
        IgnoreMask_Standart(_currTransform);
        for(int i = 0; i < _currTransform.childCount; i++)
        {
            IgnoreMask_Recursive(_currTransform.GetChild(i));
        }
    }

}
