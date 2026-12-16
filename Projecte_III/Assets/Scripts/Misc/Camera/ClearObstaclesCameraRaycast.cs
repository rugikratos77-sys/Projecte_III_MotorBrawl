using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ClearObstaclesCameraRaycast : MonoBehaviour
{
    [SerializeField] Material auxPolyBrushMat;
    [SerializeField] Material[] auxRaftMaterials;
    [SerializeField] float clearingRadius = 10.0f;
    [SerializeField] float lerpTime = 3.0f;
    [SerializeField] float forwardMargin = 10.0f;
    [SerializeField] float downMargin = 5.0f;

    Transform player;
    Camera camera;

    public enum ObstacleState { DEFAULT, APPEARING, DISAPPEARING }
    class ObstacleData
    {
        public MeshRenderer renderer;
        public Material[] savedMaterials;
        public Material[] runtimeFadeMaterials;
        public ObstacleState state = ObstacleState.DISAPPEARING;
        public ObstacleData(MeshRenderer _renderer, Material[] _savedMaterials)
        {
            renderer = _renderer;
            savedMaterials = _savedMaterials;
        }
    }

    readonly Dictionary<Transform, ObstacleData[]> obstaclesDataDict = new Dictionary<Transform, ObstacleData[]>();
    readonly List<Transform> deadKeysBuffer = new List<Transform>();
    readonly List<Transform> reappearKeysBuffer = new List<Transform>();
    readonly RaycastHit[] _sphereHitsBuffer = new RaycastHit[32];

    private static Color GetMatColorSafe(Material mat)
    {
        if (mat == null) return Color.white;
        if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
        if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
        return Color.white;
    }

    private static void SetMatColorSafe(Material mat, Color col)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
    }

    void Start()
    {
        CameraScript cs = GetComponent<CameraScript>();
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
        if (cs != null && pm != null)
            player = pm.GetPlayer(cs.playerId);
        camera = GetComponentInChildren<Camera>();
    }

    void OnDestroy()
    {
        foreach (var kvp in obstaclesDataDict)
            CleanupRuntimeFadeMaterials(kvp.Value);
        obstaclesDataDict.Clear();
    }

    static void CleanupRuntimeFadeMaterials(ObstacleData[] data)
    {
        if (data == null) return;
        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] == null || data[i].runtimeFadeMaterials == null) continue;
            for (int m = 0; m < data[i].runtimeFadeMaterials.Length; m++)
            {
                if (data[i].runtimeFadeMaterials[m] != null)
                    Destroy(data[i].runtimeFadeMaterials[m]);
            }
            data[i].runtimeFadeMaterials = null;
        }
    }

    void Update()
    {
        if (player == null || camera == null) return;

        Vector3 currMargin = player.forward * forwardMargin;
        currMargin.y += downMargin;
        Vector3 cameraPos = camera.transform.position + currMargin;
        Vector3 playerPos = player.position + currMargin;

        Vector3 dir = cameraPos - playerPos;
        float dist = dir.magnitude;
        if (dist <= 0.001f) return;

        int hitCount = Physics.SphereCastNonAlloc(new Ray(playerPos, dir / dist), clearingRadius, _sphereHitsBuffer, dist);
        UpdateHitsDictionary(_sphereHitsBuffer, hitCount);
    }

    void UpdateHitsDictionary(RaycastHit[] _hits, int hitCount)
    {
        if (obstaclesDataDict.Count > 0)
        {
            deadKeysBuffer.Clear();
            reappearKeysBuffer.Clear();

            foreach (var kvp in obstaclesDataDict)
            {
                Transform key = kvp.Key;
                ObstacleData[] data = kvp.Value;
                if (key == null || data == null || data.Length == 0 || data[0] == null || data[0].renderer == null)
                {
                    deadKeysBuffer.Add(key);
                    continue;
                }

                bool found = false;
                for (int i = 0; i < hitCount && !found; i++)
                {
                    Transform ht = _hits[i].transform;
                    if (ht != null && IsObstacle(ht) && key == ht)
                        found = true;
                }

                if (!found && data[0].state == ObstacleState.DEFAULT)
                {
                    data[0].state = ObstacleState.APPEARING;
                    reappearKeysBuffer.Add(key);
                }
            }

            for (int i = 0; i < deadKeysBuffer.Count; i++)
            {
                Transform dead = deadKeysBuffer[i];
                if (obstaclesDataDict.TryGetValue(dead, out ObstacleData[] data))
                {
                    CleanupRuntimeFadeMaterials(data);
                    obstaclesDataDict.Remove(dead);
                }
            }

            for (int i = 0; i < reappearKeysBuffer.Count; i++)
            {
                Transform key = reappearKeysBuffer[i];
                if (obstaclesDataDict.TryGetValue(key, out ObstacleData[] data))
                    StartCoroutine(ReappearObstacle(data, key));
            }
        }

        for (int i = 0; i < hitCount; i++)
        {
            Transform currHit = _hits[i].transform;
            if (currHit == null || !IsObstacle(currHit)) continue;

            if (!obstaclesDataDict.ContainsKey(currHit))
            {
                ObstacleData[] obstaclesData = GetObstaclesdata(currHit);
                if (obstaclesData != null)
                {
                    obstaclesDataDict.Add(currHit, obstaclesData);
                    StartCoroutine(ClearObstacle(obstaclesData, currHit));
                }
            }
            else if (obstaclesDataDict[currHit][0].state == ObstacleState.APPEARING)
            {
                obstaclesDataDict[currHit][0].state = ObstacleState.DISAPPEARING;
                StartCoroutine(ClearObstacle(obstaclesDataDict[currHit], currHit));
            }
        }
    }

    bool IsObstacle(Transform t)
    {
        return t != null && (t.CompareTag("Tree") || t.CompareTag("Raft"));
    }

    ObstacleData[] GetObstaclesdata(Transform _obstacle)
    {
        ObstacleData[] obstaclesData = null;
        MeshRenderer renderer = null;
        switch (_obstacle.tag)
        {
            case "Tree":
                renderer = _obstacle.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    // Always read sharedMaterials so we never clone materials just by inspecting!
                    obstaclesData = new ObstacleData[1];
                    obstaclesData[0] = new ObstacleData(renderer, renderer.sharedMaterials);
                }
                break;

            case "Raft":
                renderer = _obstacle.GetComponentInChildren<MeshRenderer>();
                if (renderer != null && _obstacle.childCount > 0)
                {
                    List<ObstacleData> list = new List<ObstacleData>(_obstacle.childCount);
                    for (int i = 0; i < _obstacle.childCount; i++)
                    {
                        MeshRenderer raftRenderer = _obstacle.GetChild(i).GetComponent<MeshRenderer>();
                        if (raftRenderer != null)
                            list.Add(new ObstacleData(raftRenderer, raftRenderer.sharedMaterials));
                    }
                    if (list.Count > 0)
                        obstaclesData = list.ToArray();
                }
                break;
        }
        return obstaclesData;
    }

    IEnumerator ReappearObstacle(ObstacleData[] _obsData, Transform _key)
    {
        yield return null;
        if (_key == null || _obsData == null || _obsData.Length == 0 || _obsData[0] == null)
        {
            CleanupRuntimeFadeMaterials(_obsData);
            obstaclesDataDict.Remove(_key);
            yield break;
        }

        Material[] targetMaterials = _obsData[0].savedMaterials;
        Color[] targetColors = new Color[targetMaterials != null ? targetMaterials.Length : 0];
        for (int i = 0; i < targetColors.Length; i++)
            targetColors[i] = GetMatColorSafe(targetMaterials[i]);

        float timer = 0.0f;
        while (timer < lerpTime)
        {
            yield return null;
            if (_key == null || !obstaclesDataDict.ContainsKey(_key) || _obsData[0].state != ObstacleState.APPEARING)
                yield break;

            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, lerpTime));
            for (int j = 0; j < _obsData.Length; j++)
            {
                if (_obsData[j] == null || _obsData[j].renderer == null || _obsData[j].runtimeFadeMaterials == null) continue;
                Material[] fadeMats = _obsData[j].runtimeFadeMaterials;
                for (int i = 0; i < fadeMats.Length && i < targetColors.Length; i++)
                {
                    if (fadeMats[i] != null)
                        SetMatColorSafe(fadeMats[i], Color.Lerp(GetMatColorSafe(fadeMats[i]), targetColors[i], t));
                }
            }
        }

        for (int i = 0; i < _obsData.Length; i++)
        {
            if (_obsData[i] != null && _obsData[i].renderer != null && _obsData[i].savedMaterials != null)
                _obsData[i].renderer.sharedMaterials = _obsData[i].savedMaterials;
        }

        CleanupRuntimeFadeMaterials(_obsData);
        obstaclesDataDict.Remove(_key);
    }

    IEnumerator ClearObstacle(ObstacleData[] _obsData, Transform _key)
    {
        yield return null;
        if (_key == null || _obsData == null || _obsData.Length == 0 || _obsData[0] == null)
            yield break;

        CleanupRuntimeFadeMaterials(_obsData);

        if (_key.CompareTag("Tree") && auxPolyBrushMat != null)
        {
            if (_obsData[0].renderer == null) yield break;
            Material[] fade = new Material[] { new Material(auxPolyBrushMat) };
            _obsData[0].runtimeFadeMaterials = fade;
            _obsData[0].renderer.sharedMaterials = fade;
        }
        else if (_key.CompareTag("Raft") && auxRaftMaterials != null && auxRaftMaterials.Length > 0)
        {
            for (int j = 0; j < _obsData.Length; j++)
            {
                if (_obsData[j] == null || _obsData[j].renderer == null) continue;
                Material[] auxMaterials = new Material[auxRaftMaterials.Length];
                for (int i = 0; i < auxMaterials.Length; i++)
                    auxMaterials[i] = new Material(auxRaftMaterials[i]);
                _obsData[j].runtimeFadeMaterials = auxMaterials;
                _obsData[j].renderer.sharedMaterials = auxMaterials;
            }
        }

        float timer = 0.0f;
        while (timer < lerpTime)
        {
            yield return null;
            if (_key == null || !obstaclesDataDict.ContainsKey(_key) || _obsData[0].state != ObstacleState.DISAPPEARING)
                yield break;

            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, lerpTime));
            for (int j = 0; j < _obsData.Length; j++)
            {
                if (_obsData[j] == null || _obsData[j].renderer == null || _obsData[j].runtimeFadeMaterials == null) continue;
                Material[] fadeMats = _obsData[j].runtimeFadeMaterials;
                for (int i = 0; i < fadeMats.Length; i++)
                {
                    if (fadeMats[i] == null) continue;
                    Color currentCol = GetMatColorSafe(fadeMats[i]);
                    Color targetCol = currentCol;
                    targetCol.a = 0.3f;
                    SetMatColorSafe(fadeMats[i], Color.Lerp(currentCol, targetCol, t));
                }
            }
        }

        if (_key != null && obstaclesDataDict.ContainsKey(_key) && _obsData[0] != null)
            _obsData[0].state = ObstacleState.DEFAULT;
    }
}
