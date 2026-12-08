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
    private float _activeJumpDuration;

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
            // F-026: Ensure Derby's higher vertical jump never times out in mid-air before landing!
            _activeJumpDuration = isDerby ? Mathf.Max(saltoDuration, 4.0f) : saltoDuration;
            saltoTimer = _activeJumpDuration;
            // F-023 / F-053: In circular Derby Arena only, Bomb Jump leaps straight upward in place with zero forward launch
            // so players never sail off the arena edge; Road Mode AND Race Mode leap forward!
            if (MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly)
                player.vehicleRB.velocity = new Vector3(0f, 20f * jumpMult, 0f);
            else
                player.vehicleRB.velocity = new Vector3(player.vehicleRB.velocity.x, 20f * jumpMult, player.vehicleRB.velocity.z);

            if (radius == null)
            {
                radius = Instantiate(explosionRadiusPrefab).GetComponent<RadiusBlink>();
                float ringScale = isDerby ? 2.0f * MotorBrawl.Core.DerbyArenaEngine.DerbySaltoRadiusMultiplier : 2.0f;
                radius.transform.localScale = new Vector3(ringScale, ringScale, ringScale);
                radius.SetBlink(true, _activeJumpDuration);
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
        float refDuration = _activeJumpDuration > 0f ? _activeJumpDuration : saltoDuration;
        float minAirElapsed = MotorBrawl.Core.GameModeConfig.IsDerbyArena ? 0.45f : 1.2f;
        if (saltoTimer <= 0)
        {
            if (radius != null)
                Destroy(radius.gameObject);

            saltoTimer = saltoDuration;
            saltoEnabled = false;
        }
        else if (!explosionDone && saltoTimer <= refDuration - minAirElapsed && player.touchingGround)
        {
            playersManager = GameObject.Find("PlayersManager").GetComponent<PlayersManager>();
            SaltoBombaPS.Play();

            bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
            float effRange = isDerby ? explosionRange * MotorBrawl.Core.DerbyArenaEngine.DerbySaltoRadiusMultiplier : explosionRange;

            int activeLimit = playersManager.players != null
                ? Mathf.Min(playersManager.numOfPlayers, playersManager.players.Length)
                : 0;
            for (int i = 0; i < activeLimit; i++)
            {
                Transform otherPlayer = playersManager.GetPlayer(i);
                if (transform == null || otherPlayer == null || !otherPlayer.gameObject.activeInHierarchy) continue;
                float explosionDistance = Vector3.Distance(transform.position, otherPlayer.position);
                if (transform != otherPlayer && explosionDistance <= effRange)
                {
                    PlayerVehicleScript otherPv = otherPlayer.GetComponent<PlayerVehicleScript>();
                    Rigidbody otherRb = otherPv != null ? otherPv.vehicleRB : otherPlayer.GetComponent<Rigidbody>();
                    if (otherRb == null) continue;

                    if (isDerby)
                    {
                        // F-026: In Derby Mode only, Bomb Jump blasts hit rivals in wild random 360° directions
                        // with flight stun, spin, and a fiery ignition burst!
                        float randomAngleRad = Random.Range(0f, Mathf.PI * 2f);
                        Vector3 launchVel = MotorBrawl.Core.DerbyArenaEngine.ComputeDerbySaltoRandomBlastVelocity(
                            explosionDistance, effRange, randomAngleRad);
                        otherRb.velocity = launchVel;
                        otherRb.angularVelocity += new Vector3(0f, Random.Range(-11f, 11f), 0f);
                        if (otherPv != null)
                            otherPv.ApplyDerbyKnockbackStun(0.48f);

                        MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                            otherPlayer.position + Vector3.up * 0.9f,
                            MotorBrawl.Visuals.CartoonUITheme.HotCrimson,
                            MotorBrawl.Visuals.CartoonUITheme.SunGold,
                            28,
                            16f);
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

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost && player != null)
            {
                onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                {
                    EventType = MotorBrawl.Core.OnlineItemEventType.SaltoBombaBlast,
                    CasterSlot = (byte)Mathf.Clamp(player.playerNum, 0, 3),
                    Origin = transform.position,
                    Seed = isDerby ? 1 : 0
                });
            }

            if (radius != null)
                Destroy(radius.gameObject);

            saltoTimer = saltoDuration;
            explosionDone = true;
        }
        else if (!player.touchingGround)
        {
            // F-023 / F-053: Push forward in mid-air in Road Mode AND Race Mode; circular Derby Arena jumps straight up!
            if (!MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly)
            {
                transform.position += transform.TransformDirection(Vector3.forward * Time.deltaTime * 10f);
            }
            else if (player != null && player.vehicleRB != null)
            {
                Vector3 v = player.vehicleRB.velocity;
                player.vehicleRB.velocity = new Vector3(0f, v.y, 0f);
            }
        }

        if (player.vehicleRB.velocity.y <= 1.2f && !fallSoundPlayed)
        {
            AudioManager.Instance.Play_SFX("JumpFall_SFX");
            fallSoundPlayed = true;
        }
    }

    public void PlayBlastParticles()
    {
        if (SaltoBombaPS != null)
            SaltoBombaPS.Play();
    }
}
