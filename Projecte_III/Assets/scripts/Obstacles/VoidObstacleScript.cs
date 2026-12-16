using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VoidObstacleScript : MonoBehaviour
{
    private static readonly Dictionary<int, Material> _maskedRoadMatCache = new Dictionary<int, Material>();

    readonly List<Collider> affectedRoads = new List<Collider>();
    readonly Dictionary<MeshRenderer, Material> _originalRoadMaterials = new Dictionary<MeshRenderer, Material>();
    readonly HashSet<Collider> _ignoredVehicles = new HashSet<Collider>();
    readonly HashSet<WheelCollider> _disabledWheels = new HashSet<WheelCollider>();
    MapWarningObstacle warningSystem;

    private static Material GetMaskedRoadMaterial(Material source)
    {
        if (source == null) return null;
        int id = source.GetInstanceID();
        if (_maskedRoadMatCache.TryGetValue(id, out Material cached) && cached != null)
            return cached;

        Material clone = new Material(source);
        clone.name = source.name + "_VoidMask3002";
        clone.renderQueue = 3002;
        clone.hideFlags = HideFlags.HideAndDontSave;
        _maskedRoadMatCache[id] = clone;
        return clone;
    }

    private void Start()
    {
        GameObject hudObj = GameObject.Find("HUD");
        Transform warnT = hudObj != null ? hudObj.transform.Find("MapEventWarning") : null;
        warningSystem = warnT != null ? warnT.GetComponent<MapWarningObstacle>() : null;
        if (warningSystem != null)
        {
            // F-049: Live camera-projected off-screen proximity warning (replaces inaccurate localPosition.x * 50)
            warningSystem.RegisterTrackedObstacle(
                transform,
                "HOLE!",
                MotorBrawl.Visuals.CartoonUITheme.RoyalPurple);
        }
    }

    private void PruneNullRoads()
    {
        for (int i = affectedRoads.Count - 1; i >= 0; i--)
        {
            if (affectedRoads[i] == null)
                affectedRoads.RemoveAt(i);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;

        if (other.CompareTag("Road"))
        {
            MeshRenderer mr = other.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null)
            {
                if (!_originalRoadMaterials.ContainsKey(mr))
                    _originalRoadMaterials[mr] = mr.sharedMaterial;
                Material masked = GetMaskedRoadMaterial(_originalRoadMaterials[mr]);
                if (masked != null)
                    mr.sharedMaterial = masked;
            }
            if (!affectedRoads.Contains(other))
                affectedRoads.Add(other);
        }
        if (other.CompareTag("PlayerVehicle"))
        {
            PruneNullRoads();
            _ignoredVehicles.Add(other);
            for (int i = 0; i < affectedRoads.Count; i++)
            {
                if (affectedRoads[i] != null && affectedRoads[i].enabled && other.enabled)
                    Physics.IgnoreCollision(other, affectedRoads[i], true);
            }
        }
        if (other.CompareTag("vehicleElement"))
        {
            PruneNullRoads();
            if (affectedRoads.Count > 0)
            {
                WheelCollider wc = other.GetComponent<WheelCollider>();
                if (wc != null)
                {
                    wc.enabled = false;
                    _disabledWheels.Add(wc);
                }
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == null) return;

        if (other.CompareTag("Road"))
        {
            MeshRenderer mr = other.GetComponent<MeshRenderer>();
            if (mr != null && _originalRoadMaterials.TryGetValue(mr, out Material orig))
            {
                if (orig != null) mr.sharedMaterial = orig;
                _originalRoadMaterials.Remove(mr);
            }
            affectedRoads.Remove(other);
        }
        if (other.CompareTag("PlayerVehicle"))
        {
            PruneNullRoads();
            _ignoredVehicles.Remove(other);
            for (int i = 0; i < affectedRoads.Count; i++)
            {
                if (affectedRoads[i] != null && affectedRoads[i].enabled && other.enabled)
                    Physics.IgnoreCollision(other, affectedRoads[i], false);
            }
        }
        if (other.CompareTag("vehicleElement"))
        {
            WheelCollider wc = other.GetComponent<WheelCollider>();
            if (wc != null)
            {
                wc.enabled = true;
                _disabledWheels.Remove(wc);
            }
        }
    }

    private void OnDestroy()
    {
        foreach (var kvp in _originalRoadMaterials)
        {
            if (kvp.Key != null && kvp.Value != null)
                kvp.Key.sharedMaterial = kvp.Value;
        }
        _originalRoadMaterials.Clear();

        PruneNullRoads();
        foreach (Collider veh in _ignoredVehicles)
        {
            if (veh == null || !veh.enabled) continue;
            for (int i = 0; i < affectedRoads.Count; i++)
            {
                if (affectedRoads[i] != null && affectedRoads[i].enabled)
                    Physics.IgnoreCollision(veh, affectedRoads[i], false);
            }
        }
        _ignoredVehicles.Clear();
        affectedRoads.Clear();

        foreach (WheelCollider wc in _disabledWheels)
        {
            if (wc != null)
                wc.enabled = true;
        }
        _disabledWheels.Clear();
    }
}
