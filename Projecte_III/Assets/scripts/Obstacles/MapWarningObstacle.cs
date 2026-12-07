using MotorBrawl.Visuals;
using UnityEngine;

public class MapWarningObstacle : MonoBehaviour
{
    [SerializeField] internal GameObject warningPrefab;
    private Transform UIParent;

    private void Awake()
    {
        UIParent = transform;
    }

    private void Start()
    {
        UIParent = transform;
    }

    public void InstantiateWarning(Vector3 UIPosition, float time)
    {
        InstantiateWarning(UIPosition, time, "HAZARD!", CartoonUITheme.HotCrimson);
    }

    public void InstantiateWarning(Vector3 UIPosition, float time, string label, Color accentColor)
    {
        // F-029: Warning signs are for Road Mode only; never spawn warning signs in Derby Mode!
        if (MotorBrawl.Core.GameModeConfig.IsDerbyArena || MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)
            return;

        if (warningPrefab == null) return;
        Transform parent = UIParent != null ? UIParent : transform;

        GameObject prefabSpawned = Instantiate(warningPrefab, parent);
        MapWarningInstance inst = prefabSpawned.GetComponent<MapWarningInstance>();
        if (inst != null)
        {
            inst.time = time;
            inst.ConfigureVisuals(label, accentColor);
        }

        RectTransform rt = prefabSpawned.GetComponent<RectTransform>();
        if (rt != null)
        {
            // Keep badge + bottom label pill safely inside the top viewport edge
            Vector3 safePos = new Vector3(
                Mathf.Clamp(UIPosition.x, -560f, 560f),
                Mathf.Clamp(UIPosition.y, -420f, 435f),
                UIPosition.z);
            rt.localPosition = safePos;
        }
    }
}
