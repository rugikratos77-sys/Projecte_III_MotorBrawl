using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class Decals
{
    public class SetUpDecalData
    {
        public Quaternion rot;
        public Vector3 pos, scale;
        public SetUpDecalData() { }
        public SetUpDecalData(Vector3 _pos, Vector3 _scale, Quaternion _rot) { pos = _pos; scale = _scale; rot = _rot; }
    }

    public static bool TagToIgnore(string _tag)
    {
        if (string.IsNullOrEmpty(_tag)) return false;
        return (_tag.Equals("Decal") || _tag.Equals("Painting") || _tag.Equals("Oil") || _tag.Equals("Respawn")
            || _tag.Equals("CameraTrigger") || _tag.Equals("CameraObjective") || _tag.Equals("CamLimit")
            || _tag.Equals("TopCollider") || _tag.Equals("SlowSpeedCollider")
            || _tag.Equals("VoidObstacle") || _tag.Equals("Death Zone")
            || _tag.Equals("Boost Pad") || _tag.Equals("Plunger")
            || _tag.Contains("Player") || _tag.Equals("vehicleElement"));
    }

    public static bool IsValidFloorSurface(Collider _other)
    {
        if (_other == null || _other.isTrigger) return false;
        if (TagToIgnore(_other.tag)) return false;
        return true;
    }

    public static PlayerVehicleScript ResolvePlayer(Collider _other)
    {
        if (_other == null) return null;
        PlayerVehicleScript player = _other.GetComponentInParent<PlayerVehicleScript>();
        if (player == null)
            player = _other.GetComponent<PlayerVehicleScript>();
        if (player == null && _other.transform.parent != null)
            player = _other.transform.parent.GetComponentInParent<PlayerVehicleScript>();
        return player;
    }

    public static bool CollidingWithPlayer(Collider _other, Transform _originTransform)
    {
        if (_other == null) return false;
        if (!_other.tag.Contains("Player") && !_other.tag.Equals("vehicleElement"))
            return false;

        if (_originTransform == null)
            return true;

        if (_other.transform == _originTransform)
            return false;

        PlayerVehicleScript hitPlayer = ResolvePlayer(_other);
        PlayerVehicleScript originPlayer = _originTransform.GetComponentInParent<PlayerVehicleScript>()
            ?? _originTransform.GetComponent<PlayerVehicleScript>();

        if (hitPlayer != null && originPlayer != null && hitPlayer == originPlayer)
            return false;

        return true;
    }


    public static GameObject SpawnDecal(GameObject _decalPrefab, RaycastHit _raycastHit)
    {
        Decals.SetUpDecalData decalData = Decals.SetUpDecal(_decalPrefab, _raycastHit.point, _raycastHit.normal, _raycastHit.transform.localScale);
        GameObject decalGO = GameObject.Instantiate(_decalPrefab, decalData.pos, decalData.rot, _raycastHit.transform);
        decalGO.transform.localScale = decalData.scale;

        return decalGO;
    }
    public static GameObject SpawnDecal(GameObject _decalPrefab, Collision _col)
    {
        Decals.SetUpDecalData decalData = Decals.SetUpDecal(_decalPrefab, _col);
        GameObject decalGO = GameObject.Instantiate(_decalPrefab, decalData.pos, decalData.rot, _col.transform);
        decalGO.transform.localScale = decalData.scale;

        return decalGO;
    }

    public static SetUpDecalData SetUpDecal(GameObject _decalPrefab, Collision _col)
    {
        ContactPoint contactPoint = _col.GetContact(0);
        Quaternion decalRot =
            _decalPrefab.transform.rotation * Quaternion.FromToRotation(_decalPrefab.transform.forward, contactPoint.normal);
        Vector3 decalScale = _decalPrefab.transform.localScale;
        Vector3 colScale = _col.transform.localScale;
        Vector3 finalDecalScale = new Vector3(decalScale.x / colScale.x, decalScale.y / colScale.y, decalScale.z / colScale.z);

        return new SetUpDecalData(contactPoint.point, finalDecalScale, decalRot);
    }
    public static SetUpDecalData SetUpDecal(GameObject _decalPrefab, Vector3 _hitPos, Vector3 _hitNormal, Vector3 _hitScale)
    {
        Quaternion decalRot =
            _decalPrefab.transform.rotation * Quaternion.FromToRotation(_decalPrefab.transform.forward, _hitNormal);
        Vector3 decalScale = _decalPrefab.transform.localScale;
        Vector3 colScale = _hitScale;
        Vector3 finalDecalScale = new Vector3(decalScale.x / colScale.x, decalScale.y / colScale.y, decalScale.z / colScale.z);

        return new SetUpDecalData(_hitPos, finalDecalScale, decalRot);
    }

}
