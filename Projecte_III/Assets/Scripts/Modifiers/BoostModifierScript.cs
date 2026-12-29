using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoostModifierScript : MonoBehaviour
{
    Rigidbody playerRB;
    PlayerVehicleScript player;

    [SerializeField] GameObject BoostPS1;
    [SerializeField] GameObject BoostPS2;

    float boostSpeed = 20.0f;
    float boostTime = 1.0f;
    float initialDrag;
    bool _hasInitialDrag;
    Coroutine _stopBoostCoroutine;

    void Awake()
    {
        EnsureReferences();
    }

    // Start is called before the first frame update
    void Start()
    {
        EnsureReferences();
    }

    void EnsureReferences()
    {
        if (playerRB == null) playerRB = GetComponent<Rigidbody>();
        if (player == null) player = GetComponent<PlayerVehicleScript>();
        if (!_hasInitialDrag && playerRB != null)
        {
            initialDrag = playerRB.drag;
            _hasInitialDrag = true;
        }
    }

    private void OnDisable()
    {
        RestoreBoostState();
    }

    private void OnDestroy()
    {
        RestoreBoostState();
    }

    private void RestoreBoostState()
    {
        if (_stopBoostCoroutine != null)
        {
            StopCoroutine(_stopBoostCoroutine);
            _stopBoostCoroutine = null;
        }
        if (_hasInitialDrag && playerRB != null)
            playerRB.drag = initialDrag;
        if (player != null)
            player.dash = false;
    }

    [ContextMenu("SetBoostModifier")]
    public void SetBoostModifier()
    {
        RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.BOOST;
        RandomModifierGet modGetter = GetComponent<RandomModifierGet>();
        if (modGetter == null) return;
        modGetter.ResetModifiers();
        modGetter.SetModifier(modType);

        try
        {
            int playerId = GetComponentInParent<PlayerData>().id;
            GameObject.Find("HUD").GetComponentInChildren<PlayersHUDManager>().GetPlayerHUD(playerId).SetModifierImage((int)modType);
        }
        catch { Debug.LogError("PlayersHUD not found"); }
    }

    public void Active(Vector3 _direction, float _multiplier, float _speedMultiplier)
    {
        EnsureReferences();
        if (playerRB == null || player == null) return;

        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        bool isDerbyArenaOnly = MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly;
        float derbySpeedMult = isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyBoostSpeedMultiplier : 1f;
        float derbyTimeMult = isRace ? 0.82f : (isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyBoostDurationMultiplier : 1f);

        player.dash = true;
        float _speed = boostSpeed * _speedMultiplier * (isDerbyArenaOnly ? Mathf.Max(derbySpeedMult, 1.45f) : derbySpeedMult);

        // F-221: In Race Mode cars already drive at ~32..37 m/s, so Boost must ALWAYS surge cleanly above current Race top speed
        // instead of dropping velocity down to Derby's 25 m/s!
        if (isRace)
        {
            float catchUpMult = MotorBrawl.Race.RaceCircuitManager.IsRaceActive
                ? MotorBrawl.Race.RaceCircuitManager.Instance.GetCatchUpSpeedMultiplier(player.playerNum)
                : 1f;
            float baseRaceMax = Mathf.Max(player.vehicleMaxSpeed, player.savedMaxSpeed);
            float raceBoostSpeed = baseRaceMax * catchUpMult * 1.38f;
            _speed = Mathf.Max(_speed, raceBoostSpeed);
        }

        Vector3 dirLocal = transform.InverseTransformDirection(_direction);

        if (!playerRB.isKinematic)
        {
            if (!isDerby && (dirLocal == Vector3.left || dirLocal == Vector3.right))
                playerRB.velocity = transform.TransformDirection(dirLocal.x * _speed, dirLocal.y * _speed, transform.InverseTransformDirection(playerRB.velocity).z);
            else if (_direction.sqrMagnitude > 0.0001f)
                playerRB.velocity = _direction.normalized * _speed;
        }

        // Preserve original non-zero drag across overlapping boosts instead of overwriting with 0!
        playerRB.drag = 0f;

        if (BoostPS1 != null)
        {
            BoostPS1.transform.LookAt(transform.position - _direction);
            ParticleSystem ps1 = BoostPS1.GetComponent<ParticleSystem>();
            if (ps1 != null) ps1.Play();
        }
        if (BoostPS2 != null)
        {
            BoostPS2.transform.LookAt(transform.position - _direction);
            ParticleSystem ps2 = BoostPS2.GetComponent<ParticleSystem>();
            if (ps2 != null) ps2.Play();
        }

        if (isDerby)
            MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(0.45f, 0.18f);

        if (_stopBoostCoroutine != null)
            StopCoroutine(_stopBoostCoroutine);
        _stopBoostCoroutine = StartCoroutine(StopBoost(boostTime * _multiplier * derbyTimeMult));
    }

    /// <summary>
    /// F-180: Immediately terminates an active Arena Dash upon slamming into a rival so the dashing attacker
    /// brakes cleanly on the tarmac with restored drag & full control instead of ricocheting off the arena cliff!
    /// </summary>
    public void CancelDashOnImpact(float maxResidualHorizontalSpeed = 3.5f)
    {
        EnsureReferences();
        if (_stopBoostCoroutine != null)
        {
            StopCoroutine(_stopBoostCoroutine);
            _stopBoostCoroutine = null;
        }
        if (_hasInitialDrag && playerRB != null)
            playerRB.drag = initialDrag;
        if (player != null)
        {
            player.dash = false;
            player.ClearDerbyKnockbackStun();
        }
        if (playerRB != null && !playerRB.isKinematic)
        {
            Vector3 horiz = new Vector3(playerRB.velocity.x, 0f, playerRB.velocity.z);
            if (horiz.magnitude > maxResidualHorizontalSpeed && horiz.sqrMagnitude > 0.0001f)
                horiz = horiz.normalized * maxResidualHorizontalSpeed;
            playerRB.velocity = new Vector3(horiz.x, Mathf.Min(0f, playerRB.velocity.y), horiz.z);
            playerRB.angularVelocity = Vector3.zero;
        }
    }

    IEnumerator StopBoost(float _time)
    {
        yield return new WaitForSeconds(_time);
        _stopBoostCoroutine = null;
        if (_hasInitialDrag && playerRB != null)
            playerRB.drag = initialDrag;
        if (player != null)
            player.dash = false;
    }
}
