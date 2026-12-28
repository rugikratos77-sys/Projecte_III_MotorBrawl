using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Modifiers;
using UnityEngine;

public class FloorDecalScript : MonoBehaviour
{
    public enum DecalType { OIL, PAINT };
    [SerializeField] DecalType type;
    [SerializeField] Utils.MinMaxFloat despawnTime;
    [SerializeField] float despawnSpeed = 0.8f;
    [SerializeField] Utils.MinMaxFloat despawnSpeedDiff = new Utils.MinMaxFloat(-0.05f, 0.05f);

    public DecalType Type => type;

    float finalDespawnTime = 8f;
    float timer = 0f;
    float popInTimer = 0f;
    int paintColorIndex = 0;
    Vector3 targetWorldScale = Vector3.one * 2.2f;
    bool initializedVisuals = false;
    PlayerVehicleScript _shooterCar;
    float _shooterGraceSeconds = 0f;
    float _ageSinceSpawn = 0f;

    private void Awake()
    {
        ApplyCartoonSplatVisual(paintColorIndex);
    }

    private void OnEnable()
    {
        float minT = despawnTime.min > 0.1f ? despawnTime.min : (type == DecalType.OIL ? 6.5f : 8.5f);
        float maxT = despawnTime.max >= minT ? despawnTime.max : minT + 1.5f;
        finalDespawnTime = Random.Range(minT, maxT);
        despawnSpeed = Mathf.Max(0.45f, despawnSpeed + despawnSpeedDiff.GetRndValue());
        popInTimer = 0f;
        timer = 0f;
        _ageSinceSpawn = 0f;

        if (!initializedVisuals)
            ApplyCartoonSplatVisual(paintColorIndex);
    }

    public void ConfigureFloorSplat(
        Vector3 worldPos,
        Vector3 surfaceNormal,
        float diameter,
        int colorIdx = 0,
        Transform shooterTransform = null,
        float shooterGraceSeconds = 0f)
    {
        paintColorIndex = colorIdx;
        _shooterCar = null;
        if (shooterTransform != null)
        {
            _shooterCar = shooterTransform.GetComponentInParent<PlayerVehicleScript>();
            if (_shooterCar == null)
                _shooterCar = shooterTransform.GetComponent<PlayerVehicleScript>();
        }
        _shooterGraceSeconds = Mathf.Max(0f, shooterGraceSeconds);
        _ageSinceSpawn = 0f;
        ApplyCartoonSplatVisual(paintColorIndex);

        Vector3 up = surfaceNormal.sqrMagnitude > 0.01f ? surfaceNormal.normalized : Vector3.up;
        if (up.y < 0.35f) up = Vector3.up;

        // Place cleanly above both Road tarmac and DerbyArenaSurfaceOverlay (which sits at y=0.035)
        transform.position = worldPos + up * 0.068f;
        transform.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        float clampedDiameter = Mathf.Clamp(diameter, 1.35f, 4.2f);
        targetWorldScale = new Vector3(clampedDiameter, 1f, clampedDiameter);

        // Compensate for any parent non-uniform scale (e.g. Road tiles)
        Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(
            targetWorldScale.x / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)),
            1f / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)),
            targetWorldScale.z / Mathf.Max(0.01f, Mathf.Abs(parentScale.z)));
        targetWorldScale = transform.localScale;
        popInTimer = 0f;

        SphereCollider sc = GetComponent<SphereCollider>();
        if (sc != null)
        {
            sc.isTrigger = true;
            sc.radius = 0.58f;
            sc.center = new Vector3(0f, 0.35f, 0f);
            sc.enabled = true;
        }
    }

    private void ApplyCartoonSplatVisual(int colorIdx)
    {
        initializedVisuals = true;
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf != null)
            mf.sharedMesh = ModifierSplatVisuals.GetFlatSplatMesh();

        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = type == DecalType.OIL
                ? ModifierSplatVisuals.GetOilFloorMaterial()
                : ModifierSplatVisuals.GetPaintFloorMaterial(colorIdx);
            mr.enabled = true;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Preserve accurate tag for AI hazard probing (IA.EvaluateHazardsAt checks "Oil" / "Painting")
        gameObject.tag = type == DecalType.OIL ? "Oil" : "Painting";
    }

    private void OnBecameVisible()
    {
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = true;
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = true;
    }

    private void Update()
    {
        _ageSinceSpawn += Time.deltaTime;
        if (popInTimer < 0.14f)
        {
            popInTimer += Time.deltaTime;
            float t = Mathf.Clamp01(popInTimer / 0.14f);
            float ease = 1f - (1f - t) * (1f - t);
            transform.localScale = targetWorldScale * Mathf.Lerp(0.35f, 1f, ease);
        }

        if (timer > finalDespawnTime)
        {
            float actualSpeed = Mathf.Max(0.8f, despawnSpeed) * Time.deltaTime;
            Vector3 s = transform.localScale;
            float nx = Mathf.Max(0f, s.x - actualSpeed);
            float nz = Mathf.Max(0f, s.z - actualSpeed);
            transform.localScale = new Vector3(nx, s.y, nz);

            if (nx < 0.12f || nz < 0.12f)
                Destroy(gameObject);
        }
        else
        {
            timer += Time.deltaTime;
        }
    }

    public void DestroyDecal()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        Destroy(gameObject, 0.35f);
    }

    private static bool IsVehicleCollider(Collider other)
    {
        return other.CompareTag("Player")
            || other.CompareTag("PlayerVehicle")
            || other.CompareTag("Player2")
            || other.CompareTag("vehicleElement");
    }

    private void ApplySurfaceHazardToCollider(Collider other)
    {
        if (other == null) return;
        if (!IsVehicleCollider(other))
            return;

        if (GameModeConfig.IsScrapMode)
        {
            if (type == DecalType.OIL)
                MotorBrawl.Scrap.ScrapItemBridge.TryApplyOilToEnemyCollider(other, 1.6f);
            else if (type == DecalType.PAINT)
                MotorBrawl.Scrap.ScrapItemBridge.TryApplyPaintToEnemyCollider(_shooterCar != null ? _shooterCar.playerNum : 0, other, 5.5f, 0f);
            return;
        }

        PlayerVehicleScript player = Decals.ResolvePlayer(other);
        if (player == null) return;

        // F-033 / F-159: Never self-hit the shooter on the instant a paint/oil droplet splatters right next to their bumper;
        // once the brief grace period expires, driving onto the floor splat affects everyone (including the shooter!).
        if ((type == DecalType.PAINT || type == DecalType.OIL) && _shooterGraceSeconds > 0f && _shooterCar != null && player == _shooterCar && _ageSinceSpawn < _shooterGraceSeconds)
            return;

        bool isDerbyOnly = GameModeConfig.IsDerbyArenaMapOnly;
        if (type == DecalType.OIL)
        {
            float targetDur = isDerbyOnly ? 1.55f : 1.15f;
            float expectedDur = GameModeConfig.IsRaceMode
                ? Mathf.Min(targetDur * RaceCircuitEngine.RaceOilSlipDurationMultiplier, 0.70f)
                : targetDur;
            if (!player.IsOilSlipping || player.OilSlipRemaining < expectedDur - 0.25f)
                player.ApplyOilSlip(targetDur);
        }
        else if (type == DecalType.PAINT)
        {
            float targetDur = GameModeConfig.IsDerbyArena ? 2.6f : 1.85f;
            // Throttle OnTriggerStay re-application so Host does not flood reliable PaintCoatCar packets at 50Hz.
            if (!player.IsPaintCoated || player.PaintCoatedRemaining < targetDur - 0.35f)
                player.ApplyPaintEffect(targetDur, paintColorIndex);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        ApplySurfaceHazardToCollider(other);
    }

    private void OnTriggerStay(Collider other)
    {
        ApplySurfaceHazardToCollider(other);
    }
}
