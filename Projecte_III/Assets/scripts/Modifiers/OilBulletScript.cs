using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

public class OilBulletScript : MonoBehaviour
{
    [SerializeField] GameObject decalCarPrefab, decalFloorPrefab;
    [SerializeField] SphereCollider col;
    [SerializeField] float sizeInc = 5.0f;

    Transform originTransform = null;
    bool consumed = false;

    private void OnEnable()
    {
        consumed = false;
        Destroy(gameObject, 6.0f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (consumed || other == null) return;

        if (GameModeConfig.IsScrapMode)
        {
            if (MotorBrawl.Scrap.ScrapItemBridge.TryApplyOilToEnemyCollider(other, 1.6f))
            {
                consumed = true;
                Destroy(gameObject);
                return;
            }
            if (Decals.CollidingWithPlayer(other, originTransform))
                return;
        }
        else if (Decals.CollidingWithPlayer(other, originTransform))
        {
            PlayerVehicleScript player = Decals.ResolvePlayer(other);
            if (player == null) return;

            consumed = true;
            bool isDerbyOnly = GameModeConfig.IsDerbyArenaMapOnly;
            player.ApplyOilSlip(isDerbyOnly ? 1.65f : 1.25f);
            Destroy(gameObject);
            return;
        }

        if (Decals.IsValidFloorSurface(other))
        {
            consumed = true;
            SpawnVisibleOilSlick(other);
            Destroy(gameObject);
        }
    }

    private void SpawnVisibleOilSlick(Collider floorCollider)
    {
        if (decalFloorPrefab == null) return;

        Vector3 splatPos = transform.position;
        Vector3 splatNormal = Vector3.up;

        // Snap cleanly onto top of Road tarmac or DerbyArenaDeck
        if (Physics.Raycast(transform.position + Vector3.up * 1.6f, Vector3.down, out RaycastHit hit, 5.0f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (Decals.IsValidFloorSurface(hit.collider) && hit.normal.y > 0.35f)
            {
                splatPos = hit.point;
                splatNormal = hit.normal;
            }
        }
        else if (floorCollider != null)
        {
            splatPos.y = Mathf.Max(splatPos.y, floorCollider.bounds.max.y);
        }

        Transform parent = floorCollider != null ? floorCollider.transform : null;
        GameObject instancedGO = GameObject.Instantiate(decalFloorPrefab, splatPos, Quaternion.identity, parent);
        FloorDecalScript fds = instancedGO.GetComponent<FloorDecalScript>();
        if (fds != null)
        {
            bool isDerbyOnly = GameModeConfig.IsDerbyArenaMapOnly;
            bool isRace = GameModeConfig.IsRaceMode;
            float baseSize = Mathf.Clamp(transform.localScale.x * Mathf.Max(sizeInc, 2.6f), 1.85f, 3.3f);
            float diameter = isDerbyOnly ? baseSize * 1.22f : (isRace ? baseSize * 0.82f : baseSize);
            fds.ConfigureFloorSplat(splatPos, splatNormal, diameter, 0, originTransform, 0.45f);
        }
    }

    public void SetOriginTransform(Transform _transform)
    {
        originTransform = _transform;
    }
}
