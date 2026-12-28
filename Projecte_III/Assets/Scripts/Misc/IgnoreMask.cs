using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IgnoreMask : MonoBehaviour
{
    void Start()
    {
        // Avoid cloning materials per instance via .material (which leaked native Materials on every droplet).
        // Floor/car splats now use shared cached Materials in ModifierSplatVisuals with renderQueue already set.
        Destroy(this);
    }
}
