using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

public class PaintBulletScript : MonoBehaviour
{
    [SerializeField] GameObject decalCarPrefab, decalFloorPrefab;
    [SerializeField] SphereCollider col;
    [SerializeField] float sizeInc = 5.0f;

    Transform originTransform = null;
    int colorIndex = 0;
    bool consumed = false;

    private void OnEnable()
    {
        consumed = false;
        StartCoroutine(DespawnCoroutine());
    }

    private void OnTriggerEnter(Collider other)
    {
        if (consumed || other == null) return;

        if (GameModeConfig.IsScrapMode)
        {
            PlayerVehicleScript shooterPv = originTransform != null ? originTransform.GetComponentInParent<PlayerVehicleScript>() : null;
            int casterSlot = shooterPv != null ? shooterPv.playerNum : 0;
            if (MotorBrawl.Scrap.ScrapItemBridge.TryApplyPaintToEnemyCollider(casterSlot, other, 5.5f, 4f))
            {
                consumed = true;
                SpawnVisibleFloorSplat(null);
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
            bool isDerby = GameModeConfig.IsDerbyArena;
            float duration = isDerby ? 5.5f : 4.2f;
            player.ApplyPaintEffect(duration, colorIndex);
            // Also drop a splash splat on the ground beneath the hit car for juicy visual feedback
            SpawnVisibleFloorSplat(null);
            Destroy(gameObject);
            return;
        }

        if (Decals.IsValidFloorSurface(other))
        {
            consumed = true;
            SpawnVisibleFloorSplat(other);
            Destroy(gameObject);
        }
    }

    private void SpawnVisibleFloorSplat(Collider floorCollider)
    {
        if (decalFloorPrefab == null) return;

        Vector3 splatPos = transform.position;
        Vector3 splatNormal = Vector3.up;

        // Raycast downward to snap cleanly onto top of Road tarmac or DerbyArenaDeck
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
            bool isDerby = GameModeConfig.IsDerbyArena;
            float baseSize = Mathf.Clamp(transform.localScale.x * Mathf.Max(sizeInc, 2.8f), 1.6f, 3.0f);
            float diameter = isDerby ? baseSize * 1.22f : baseSize;
            fds.ConfigureFloorSplat(splatPos, splatNormal, diameter, colorIndex, originTransform, 0.55f);
        }
    }

    public void SetOriginTransform(Transform _transform)
    {
        originTransform = _transform;
    }

    public void SetColorIndex(int _colorIndex)
    {
        colorIndex = _colorIndex;
    }

    IEnumerator DespawnCoroutine()
    {
        yield return new WaitForSeconds(6.0f);
        Destroy(gameObject);
    }
}
