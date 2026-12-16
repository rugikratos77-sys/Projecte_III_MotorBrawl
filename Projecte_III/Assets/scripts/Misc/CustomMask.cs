using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CustomMask : MonoBehaviour
{
    private static readonly Dictionary<int, Material> _maskedMaterialCache = new Dictionary<int, Material>();

    public GameObject[] ObjMasked;

    void Start()
    {
        if (ObjMasked == null) return;
        for (int i = 0; i < ObjMasked.Length; i++)
        {
            if (ObjMasked[i] == null) continue;
            MeshRenderer mr = ObjMasked[i].GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null) continue;
            Material src = mr.sharedMaterial;
            int id = src.GetInstanceID();
            if (!_maskedMaterialCache.TryGetValue(id, out Material cached) || cached == null)
            {
                cached = new Material(src);
                cached.name = src.name + "_CustomMask3002";
                cached.renderQueue = 3002;
                cached.hideFlags = HideFlags.HideAndDontSave;
                _maskedMaterialCache[id] = cached;
            }
            mr.sharedMaterial = cached;
        }
    }
}
