using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

public class MapWarningObstacle : MonoBehaviour
{
    [SerializeField] internal GameObject warningPrefab;
    private Transform UIParent;

    private Camera _cachedCam;
    private Transform _cameraObjective;
    private RectTransform _rootCanvasRt;

    private class TrackedRoadObstacle
    {
        public Transform Target;
        public Collider BoundsCollider;
        public string Label;
        public Color AccentColor;
        public MapWarningInstance ActiveBadge;
        public bool DismissedAfterViewing;
    }

    private readonly List<TrackedRoadObstacle> _trackedObstacles = new List<TrackedRoadObstacle>(16);

    public int TrackedObstacleCount => _trackedObstacles.Count;

    private void Awake()
    {
        UIParent = transform;
    }

    private void Start()
    {
        UIParent = transform;
        CacheSceneReferences();
    }

    private void CacheSceneReferences()
    {
        if (_cachedCam == null)
            _cachedCam = Camera.main;
        if (_cameraObjective == null)
        {
            GameObject obj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (obj != null) _cameraObjective = obj.transform;
        }
        if (_rootCanvasRt == null)
        {
            Canvas c = GetComponentInParent<Canvas>();
            if (c != null) _rootCanvasRt = c.rootCanvas.GetComponent<RectTransform>();
        }
    }

    /// <summary>
    /// F-049: Registers a live Road Mode obstacle so its warning sign tracks its exact projected
    /// horizontal position on screen, appears ONLY when close ahead and still outside camera view,
    /// and hides automatically once it enters the visible camera viewport.
    /// </summary>
    public void RegisterTrackedObstacle(Transform obstacleTransform, string label, Color accentColor)
    {
        if (obstacleTransform == null) return;
        if (GameModeConfig.IsDerbyArena || MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
            return;

        string normalizedLabel = string.IsNullOrWhiteSpace(label) ? "HAZARD!" : label;
        for (int i = 0; i < _trackedObstacles.Count; i++)
        {
            TrackedRoadObstacle existing = _trackedObstacles[i];
            if (existing.Target == obstacleTransform)
                return;
            // Avoid overlapping duplicate badges when two identical hazards spawn right next to each other
            if (existing.Target != null && existing.Label == normalizedLabel &&
                Vector3.Distance(existing.Target.position, obstacleTransform.position) < 4.5f)
                return;
        }

        _trackedObstacles.Add(new TrackedRoadObstacle
        {
            Target = obstacleTransform,
            BoundsCollider = obstacleTransform.GetComponentInChildren<Collider>(),
            Label = normalizedLabel,
            AccentColor = accentColor,
            ActiveBadge = null,
            DismissedAfterViewing = false
        });
    }

    public void InstantiateWarning(Vector3 UIPosition, float time)
    {
        InstantiateWarning(UIPosition, time, "HAZARD!", CartoonUITheme.HotCrimson);
    }

    public void InstantiateWarning(Vector3 UIPosition, float time, string label, Color accentColor)
    {
        // F-029: Warning signs are for Road Mode only; never spawn warning signs in Derby or Race Mode!
        if (GameModeConfig.IsDerbyArena || MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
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
            Vector2 canvasSize = GetCanvasSize();
            float maxX = Mathf.Min(560f, Mathf.Max(80f, canvasSize.x * 0.5f - RoadWarningCalculator.CanvasEdgePaddingX));
            float maxY = Mathf.Min(435f, Mathf.Max(80f, canvasSize.y * 0.5f - RoadWarningCalculator.CanvasTopPaddingY));
            Vector3 safePos = new Vector3(
                Mathf.Clamp(UIPosition.x, -maxX, maxX),
                Mathf.Clamp(UIPosition.y, -420f, maxY),
                UIPosition.z);
            rt.localPosition = safePos;
        }
    }

    private Vector2 GetCanvasSize()
    {
        if (_rootCanvasRt != null && _rootCanvasRt.rect.width > 100f && _rootCanvasRt.rect.height > 100f)
            return _rootCanvasRt.rect.size;
        return new Vector2(1920f, 1080f);
    }

    private void LateUpdate()
    {
        if (_trackedObstacles.Count == 0) return;

        if (GameModeConfig.IsDerbyArena || MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive || MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            ClearAllTrackedWarnings();
            return;
        }

        CacheSceneReferences();
        if (_cachedCam == null) return;

        Vector3 focusPos = _cameraObjective != null ? _cameraObjective.position : _cachedCam.transform.position;
        Vector3 roadFwd = _cameraObjective != null ? _cameraObjective.forward : _cachedCam.transform.forward;
        Vector2 canvasSize = GetCanvasSize();
        Transform parent = UIParent != null ? UIParent : transform;

        for (int i = _trackedObstacles.Count - 1; i >= 0; i--)
        {
            TrackedRoadObstacle entry = _trackedObstacles[i];
            if (entry.Target == null || !entry.Target.gameObject.activeInHierarchy)
            {
                if (entry.ActiveBadge != null)
                    entry.ActiveBadge.DismissSmoothly();
                _trackedObstacles.RemoveAt(i);
                continue;
            }

            Vector3 worldPos = (entry.BoundsCollider != null && entry.BoundsCollider.enabled)
                ? entry.BoundsCollider.bounds.center
                : entry.Target.position;
            Vector3 vp = _cachedCam.WorldToViewportPoint(worldPos);

            RoadWarningPlacement placement = RoadWarningCalculator.Evaluate(
                worldPos, vp, focusPos, roadFwd, canvasSize);

            if (placement.IsInCameraView)
            {
                // Obstacle is now clearly visible in camera view -> dismiss warning and never re-trigger!
                entry.DismissedAfterViewing = true;
                if (entry.ActiveBadge != null)
                {
                    entry.ActiveBadge.DismissSmoothly();
                    entry.ActiveBadge = null;
                }
            }
            else if (placement.ShouldDisplay && !entry.DismissedAfterViewing)
            {
                if (entry.ActiveBadge == null && warningPrefab != null)
                {
                    GameObject spawned = Instantiate(warningPrefab, parent);
                    MapWarningInstance inst = spawned.GetComponent<MapWarningInstance>();
                    if (inst != null)
                    {
                        inst.SetExternallyManaged(true);
                        inst.ConfigureVisuals(entry.Label, entry.AccentColor);
                        entry.ActiveBadge = inst;
                    }
                }

                if (entry.ActiveBadge != null)
                    entry.ActiveBadge.SetTrackedLocalPosition(placement.CanvasLocalPos);
            }
            else if (placement.IsBehindCamera)
            {
                if (entry.ActiveBadge != null)
                {
                    entry.ActiveBadge.DismissSmoothly();
                    entry.ActiveBadge = null;
                }
                if (entry.DismissedAfterViewing || Vector3.Distance(worldPos, focusPos) > 20f)
                    _trackedObstacles.RemoveAt(i);
            }
            else if (entry.ActiveBadge != null && Vector3.Distance(worldPos, focusPos) > 48f)
            {
                entry.ActiveBadge.DismissSmoothly();
                entry.ActiveBadge = null;
            }
        }
    }

    public void ClearAllTrackedWarnings()
    {
        for (int i = 0; i < _trackedObstacles.Count; i++)
        {
            if (_trackedObstacles[i].ActiveBadge != null)
                Destroy(_trackedObstacles[i].ActiveBadge.gameObject);
        }
        _trackedObstacles.Clear();
    }

    private void OnDestroy()
    {
        _trackedObstacles.Clear();
    }
}
