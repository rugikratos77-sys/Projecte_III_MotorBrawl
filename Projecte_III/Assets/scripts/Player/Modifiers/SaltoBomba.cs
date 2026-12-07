using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SaltoBomba : MonoBehaviour
{
    private PlayerVehicleScript player;
    private PlayersManager playersManager;
    private PlayerInputs inputs;
    private BoxCollider collider;
    internal bool hasJumped;
    private bool saltoEnabled;
    private bool explosionDone;
    private bool fallSoundPlayed;
    [SerializeField] private float saltoDuration = 5;
    [SerializeField] private float explosionRange = 5;
    [SerializeField] private float saltoTimer;

    [SerializeField] GameObject explosionRadiusPrefab;
    RadiusBlink radius;

    [SerializeField] ParticleSystem SaltoBombaPS;

    Quaternion savedRot;
    public void Init(bool _active)
    {
        hasJumped = _active;
    }

    public void Activate()
    {
        if (hasJumped && player.touchingGround)
        {
            AudioManager.Instance.Play_SFX("JumpSpring_SFX");

            bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
            float jumpMult = isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbySaltoJumpMultiplier : 1f;

            savedRot = transform.rotation;
            explosionDone = false;
            saltoEnabled = true;
            fallSoundPlayed = false;
            player.vehicleRB.velocity = new Vector3(player.vehicleRB.velocity.x, 20f * jumpMult, player.vehicleRB.velocity.z);

            if (radius == null)
            {
                radius = Instantiate(explosionRadiusPrefab).GetComponent<RadiusBlink>();
                float ringScale = isDerby ? 2.0f * MotorBrawl.Core.DerbyArenaEngine.DerbySaltoRadiusMultiplier : 2.0f;
                radius.transform.localScale = new Vector3(ringScale, ringScale, ringScale);
                radius.SetBlink(true, saltoDuration);
            }
        }
    }

    [ContextMenu("SetSaltoBombaModifier")]
    public void SetSaltoBombaModifier()
    {
        RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.SALTO_BOMBA;
        RandomModifierGet modGetter = GetComponent<RandomModifierGet>();
        modGetter.ResetModifiers();
        modGetter.SetModifier(modType);

        try
        {
            int playerId = GetComponentInParent<PlayerData>().id;
            GameObject.Find("HUD").GetComponentInChildren<PlayersHUDManager>().GetPlayerHUD(playerId).SetModifierImage((int)modType);
        }
        catch { Debug.LogError("PlayersHUD not found"); }
    }

    private void Start()
    {
        collider = transform.GetChild(0).GetComponent<BoxCollider>();
        playersManager = GameObject.Find("PlayersManager").GetComponent<PlayersManager>();
        player = GetComponent<PlayerVehicleScript>();
        inputs = GetComponent<PlayerInputs>();
        saltoTimer = saltoDuration;
    }

    private void FixedUpdate()
    {
        if (saltoEnabled)
        {
            SaltoUpdate();

            if(radius != null) radius.transform.position = new Vector3(transform.position.x, 0.16f, transform.position.z);
        }
    }

    private void SaltoUpdate()
    {
        transform.rotation = new Quaternion(savedRot.x, transform.rotation.y, savedRot.z, transform.rotation.w);
        saltoTimer -= Time.deltaTime;
        if (saltoTimer <= 0)
        {
            if (radius != null)
                Destroy(radius.gameObject);

            saltoTimer = saltoDuration;
            saltoEnabled = false;
        }
        else if (!explosionDone && saltoTimer <= saltoDuration - 1.2f && player.touchingGround)
        {
            playersManager = GameObject.Find("PlayersManager").GetComponent<PlayersManager>();
            SaltoBombaPS.Play();

            bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
            float effRange = isDerby ? explosionRange * MotorBrawl.Core.DerbyArenaEngine.DerbySaltoRadiusMultiplier : explosionRange;

            for (int i = 0; i < playersManager.players.Length; i++)
            {
                Transform otherPlayer = playersManager.GetPlayer(i);
                if (transform == null || otherPlayer == null) continue;
                float explosionDistance = Vector3.Distance(transform.position, otherPlayer.position);
                if (transform != otherPlayer && explosionDistance <= effRange)
                {
                    Rigidbody otherRb = otherPlayer.GetComponent<PlayerVehicleScript>()?.vehicleRB;
                    if (otherRb == null) continue;

                    if (isDerby)
                    {
                        Vector3 outward = otherPlayer.position - transform.position;
                        outward.y = 0f;
                        if (outward.sqrMagnitude < 0.01f) outward = transform.forward;
                        outward.Normalize();
                        float falloff = Mathf.Lerp(1.0f, 0.55f, explosionDistance / Mathf.Max(0.1f, effRange));
                        float horizSpeed = MotorBrawl.Core.DerbyArenaEngine.DerbySaltoOutwardBlastSpeed * falloff;
                        float upSpeed = Mathf.Max(14f, (effRange - explosionDistance) * 4.2f);
                        otherRb.velocity = new Vector3(outward.x * horizSpeed, upSpeed, outward.z * horizSpeed);
                    }
                    else
                    {
                        otherRb.velocity = new Vector3(0, (explosionRange - explosionDistance) * 8, 0);
                    }
                }
            }

            if (isDerby)
            {
                MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.25f, 0.34f);
                MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                    transform.position + Vector3.up * 0.7f,
                    MotorBrawl.Visuals.CartoonUITheme.SunGold,
                    MotorBrawl.Visuals.CartoonUITheme.HotOrange,
                    36,
                    18f);
            }

            if (radius != null)
                Destroy(radius.gameObject);

            saltoTimer = saltoDuration;
            explosionDone = true;
        }
        else if (!player.touchingGround)
        {
            float airForwardSpeed = MotorBrawl.Core.GameModeConfig.IsDerbyArena ? 15f : 10f;
            transform.position += transform.TransformDirection(Vector3.forward * Time.deltaTime * airForwardSpeed);
        }

        if (player.vehicleRB.velocity.y <= 1.2f && !fallSoundPlayed)
        {
            AudioManager.Instance.Play_SFX("JumpFall_SFX");
            fallSoundPlayed = true;
        }
    }
}
