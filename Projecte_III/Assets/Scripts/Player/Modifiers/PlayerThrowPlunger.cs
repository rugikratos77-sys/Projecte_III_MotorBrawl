using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerThrowPlunger : MonoBehaviour
{
    private Transform localTransform;
    private Vector3 savedDirection;
    private float plungerBaseDisappearCooldown = 4.2f;
    private float plungerDisappearCooldown;
    private bool createMaterial;
    private Material _runtimeLineMat;
    private bool plunger;
    private GameObject plungerInstance;
    [SerializeField] private GameObject plungerPrefab;
    private PlayerVehicleScript player;
    [SerializeField] bool plungerEnabled = false;
    [SerializeField] internal bool hasPlunger;
    Transform modifierTransform;
    public LineRenderer line;

    public GameObject ActivePlungerInstance => plungerInstance;

    public void Init(Transform _modifier, bool _active)
    {
        hasPlunger = _active;
        modifierTransform = transform;
    }

    public void Activate(Vector3 dir)
    {
        if (!hasPlunger) return;

        Vector3 horizDir = new Vector3(dir.x, 0f, dir.z);
        if (horizDir.sqrMagnitude < 0.001f)
            horizDir = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (horizDir.sqrMagnitude < 0.001f)
            horizDir = Vector3.forward;

        savedDirection = horizDir.normalized;
        plungerEnabled = true;

        // Launch immediately inside Activate so FixedUpdate/Update ordering or leftover shrinking
        // plungers never swallow a throw!
        LaunchPlungerNow();
    }

    private void Start()
    {
        line = GetComponent<LineRenderer>();
        player = GetComponent<PlayerVehicleScript>();
    }

    private void Update()
    {
        if (plungerEnabled && hasPlunger)
            LaunchPlungerNow();

        PlungerLifecycleUpdate();
    }

    private void LaunchPlungerNow()
    {
        plungerEnabled = false;
        if (plungerPrefab == null) return;
        if (player == null) player = GetComponent<PlayerVehicleScript>();

        // Clean up any leftover/shrinking previous plunger instead of silently swallowing the new shot
        if (plungerInstance != null)
        {
            Destroy(plungerInstance);
            plungerInstance = null;
            plunger = false;
        }

        if (!createMaterial && line != null && line.sharedMaterial != null)
        {
            _runtimeLineMat = new Material(line.sharedMaterial);
            line.sharedMaterial = _runtimeLineMat;
            createMaterial = true;
        }

        Vector3 aimDir = savedDirection.sqrMagnitude > 0.001f ? savedDirection.normalized : transform.forward;
        aimDir.y = 0f;
        if (aimDir.sqrMagnitude < 0.001f) aimDir = Vector3.forward;
        aimDir.Normalize();

        // Spawn cleanly outside the shooter's chassis in the exact aim direction (all 4 directions work identically!)
        Vector3 spawnPos = transform.position + aimDir * 2.15f + Vector3.up * 0.70f;
        Quaternion spawnRot = Quaternion.LookRotation(aimDir, Vector3.up);

        plungerInstance = Instantiate(plungerPrefab, spawnPos, spawnRot);

        // Ignore collisions between active plunger colliders and active shooter car colliders so it never hits itself on frame 1
        Collider[] plungerCols = plungerInstance.GetComponentsInChildren<Collider>(true);
        Transform shooterRoot = transform.parent != null ? transform.parent : transform;
        Collider[] shooterCols = shooterRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < plungerCols.Length; i++)
        {
            Collider pc = plungerCols[i];
            if (pc == null || !pc.enabled || !pc.gameObject.activeInHierarchy) continue;
            for (int j = 0; j < shooterCols.Length; j++)
            {
                Collider sc = shooterCols[j];
                if (sc == null || !sc.enabled || !sc.gameObject.activeInHierarchy) continue;
                Physics.IgnoreCollision(pc, sc, true);
            }
        }

        plungerInstance pi = plungerInstance.GetComponent<plungerInstance>();
        if (pi != null)
        {
            pi.playerShotPlunger = this.gameObject;
            pi.playerNum = player != null ? player.playerNum : 0;
            pi.normalDir = aimDir;
        }

        plunger = true;
        plungerDisappearCooldown = plungerBaseDisappearCooldown;
    }

    public void PlungerLifecycleUpdate()
    {
        if (plungerDisappearCooldown > 0f)
            plungerDisappearCooldown -= Time.deltaTime;

        if (!plunger) return;

        if (plungerDisappearCooldown <= 0f && plungerInstance != null)
        {
            savedDirection = Vector3.zero;
            if (player != null)
                player.vehicleMaxSpeed = player.savedMaxSpeed;
            plungerInstance pi = plungerInstance.GetComponent<plungerInstance>();
            if (pi != null) pi.destroyPlunger = true;
            plungerInstance = null;
            plunger = false;
        }
        else if (plungerInstance == null)
        {
            savedDirection = Vector3.zero;
            if (player != null)
                player.vehicleMaxSpeed = player.savedMaxSpeed;
            plunger = false;
        }
        else if (player != null && player.vehicleMaxSpeed > player.savedMaxSpeed)
        {
            player.vehicleMaxSpeed = Mathf.Max(player.savedMaxSpeed, player.vehicleMaxSpeed - Time.deltaTime * 10f);
        }
    }

    private void OnDestroy()
    {
        if (_runtimeLineMat != null)
        {
            Destroy(_runtimeLineMat);
            _runtimeLineMat = null;
        }
    }

    [ContextMenu("SetPlungerModifier")]
    public void SetPlungerModifier()
    {
        RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.PLUNGER;
        RandomModifierGet modGetter = GetComponent<RandomModifierGet>();
        modGetter.ResetModifiers();
        modGetter.SetModifier(modType);

        try
        {
            int playerId = GetComponentInParent<PlayerData>().id;
            GameObject.Find("HUD").GetComponentInChildren<PlayersHUDManager>().GetPlayerHUD(playerId).SetModifierImage((int)modType);
        }
        catch { Debug.LogWarning("PlayersHUD not found"); }
    }
}
