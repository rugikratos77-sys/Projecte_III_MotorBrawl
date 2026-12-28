using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Spatula : MonoBehaviour
{
    const float INIT_SPATULA_TIME = 5.0f;
    const float SPATULA_LERP_SPEED = 0.1f;

    Quaternion initPos;
    private static readonly Quaternion FlipUpLocalRot = new Quaternion(0f, 0.9961947f, 0.08715574f, 0f); // ~10 deg up from vertical in (0, y, z, 0) plane!

    bool spatulaActivated, spatulaActive, spatulaIgnited;
    float spatulaTimer = INIT_SPATULA_TIME;
    float _flipAnimTimer;
    float _rearmCooldown;
    [SerializeField] GameObject spatulaGameObject;
    Vector3 originalPos, originalScale;
    bool _hasOriginalTransform;
    SpatulaIgnition _ignition;
    Coroutine _scaleCoroutine;

    /// <summary>
    /// F-158: Preserves the exact original Spatula swing-plane projection (0, y, z, 0) safely normalized
    /// so the spatula extends straight ahead along the ground (never curved sideways by a nonzero w component!)
    /// while remaining safe against degenerate zero-length quaternions.
    /// </summary>
    private static Quaternion ProjectSpatulaPlane(Quaternion q, Quaternion fallback)
    {
        float magSq = q.y * q.y + q.z * q.z;
        if (magSq < 1e-6f)
        {
            float fbSq = fallback.y * fallback.y + fallback.z * fallback.z;
            if (fbSq < 1e-6f) return Quaternion.Euler(90f, 180f, 0f);
            float fbInv = 1f / Mathf.Sqrt(fbSq);
            return new Quaternion(0f, fallback.y * fbInv, fallback.z * fbInv, 0f);
        }
        float inv = 1f / Mathf.Sqrt(magSq);
        return new Quaternion(0f, q.y * inv, q.z * inv, 0f);
    }

    private void EnsureOriginalTransform()
    {
        if (_hasOriginalTransform || spatulaGameObject == null) return;
        _hasOriginalTransform = true;
        originalPos = spatulaGameObject.transform.localPosition;
        originalScale = spatulaGameObject.transform.localScale;
    }

    private void Awake()
    {
        EnsureOriginalTransform();
    }

    // Start is called before the first frame update

    private void Start()
    {
        if (spatulaGameObject == null) return;
        EnsureOriginalTransform();
        _ignition = spatulaGameObject.GetComponent<SpatulaIgnition>();
        spatulaGameObject.SetActive(false);
    }

    private void Update()
    {
        if (spatulaGameObject == null) return;
        if (spatulaActivated)
        {
            if (!spatulaActive)
            {
                spatulaActive = true;
                if (_scaleCoroutine != null) StopCoroutine(_scaleCoroutine);
                _scaleCoroutine = StartCoroutine(Appear());
            }
            spatulaTimer -= Time.deltaTime;
            if (_rearmCooldown > 0f)
                _rearmCooldown = Mathf.Max(0f, _rearmCooldown - Time.deltaTime);

            if (spatulaTimer <= 0)
            {
                spatulaTimer = INIT_SPATULA_TIME;
                spatulaActive = spatulaActivated = false;
                if (_scaleCoroutine != null) StopCoroutine(_scaleCoroutine);
                _scaleCoroutine = StartCoroutine(Dissappear());
            }
            else
            {
                // F-181: Arm Spatula immediately after its 0.08s pop-in (no 2.6s dead delay!) across ALL modes!
                if (spatulaTimer <= INIT_SPATULA_TIME - 0.08f && _rearmCooldown <= 0f)
                {
                    if (_ignition == null) _ignition = spatulaGameObject.GetComponent<SpatulaIgnition>();
                    if (_ignition != null && _ignition.CanThrowPlayer())
                    {
                        _ignition.ThrowPlayer();
                        spatulaIgnited = true;
                        _flipAnimTimer = 0.42f;
                        _rearmCooldown = 0.65f;
                    }
                }

                // Crisp vertical flip animation staying strictly inside the (0, y, z, 0) vertical swing plane (x==0, w==0)!
                if (_flipAnimTimer > 0f)
                {
                    _flipAnimTimer = Mathf.Max(0f, _flipAnimTimer - Time.deltaTime);
                    float flipProgress = 1f - (_flipAnimTimer / 0.42f);
                    // Snappy upward flick (0..0.35), hold briefly, then lower back to scoop height
                    float upAmount = flipProgress < 0.35f
                        ? (flipProgress / 0.35f)
                        : Mathf.Clamp01(1f - (flipProgress - 0.35f) / 0.65f);
                    Quaternion targetQ = Quaternion.Slerp(initPos, FlipUpLocalRot, upAmount);
                    spatulaGameObject.transform.localRotation = ProjectSpatulaPlane(targetQ, initPos);
                }
                else
                {
                    spatulaGameObject.transform.localRotation = ProjectSpatulaPlane(initPos, initPos);
                }
            }
        }
    }

    public void ActivateSpatula(Quaternion direction, bool moveUmbrellaPivot)
    {
        if (spatulaGameObject == null) return;
        EnsureOriginalTransform();
        if (_scaleCoroutine != null)
        {
            StopCoroutine(_scaleCoroutine);
            _scaleCoroutine = null;
        }
        spatulaTimer = INIT_SPATULA_TIME;
        spatulaIgnited = false;
        spatulaActive = false;
        _flipAnimTimer = 0f;
        _rearmCooldown = 0f;
        spatulaGameObject.transform.localPosition = originalPos;
        initPos = (direction.x == 0f && direction.y == 0f && direction.z == 0f && direction.w == 0f)
            ? Quaternion.Euler(90f, 180f, 0f)
            : ProjectSpatulaPlane(direction, Quaternion.Euler(90f, 180f, 0f));
        spatulaGameObject.transform.localRotation = initPos;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Umbrella_SFX");

        if (moveUmbrellaPivot)
            spatulaGameObject.transform.localPosition -= new Vector3(0, 0, 1);

        spatulaActivated = true;
    }


    [ContextMenu("SetSpatulaModifier")]
    public void SetSpatulaModifier()
    {
        RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.SPATULA;
        RandomModifierGet modGetter = GetComponent<RandomModifierGet>();
        if (modGetter != null)
        {
            modGetter.ResetModifiers();
            modGetter.SetModifier(modType);
        }

        try
        {
            int playerId = GetComponentInParent<PlayerData>().id;
            GameObject.Find("HUD").GetComponentInChildren<PlayersHUDManager>().GetPlayerHUD(playerId).SetModifierImage((int)modType);
        }
        catch { Debug.LogError("PlayersHUD not found"); }
    }

    IEnumerator Appear()
    {
        if (spatulaGameObject == null) yield break;
        spatulaGameObject.SetActive(true);
        Vector3 targetScale = MotorBrawl.Core.GameModeConfig.IsDerbyArena
            ? originalScale * MotorBrawl.Core.DerbyArenaEngine.DerbySpatulaScaleMultiplier
            : originalScale;
        float timer = 0, maxTime = SPATULA_LERP_SPEED;
        while (timer < maxTime)
        {
            yield return null;
            if (spatulaGameObject == null) yield break;
            timer += Time.deltaTime;
            spatulaGameObject.transform.localScale = Vector3.Lerp(Vector3.zero, targetScale, Mathf.Clamp01(timer / maxTime));
        }
        if (spatulaGameObject != null)
            spatulaGameObject.transform.localScale = targetScale;
        _scaleCoroutine = null;
    }
    IEnumerator Dissappear()
    {
        if (spatulaGameObject == null) yield break;
        Vector3 startScale = spatulaGameObject.transform.localScale;
        float timer = 0, maxTime = SPATULA_LERP_SPEED;
        while (timer < maxTime)
        {
            yield return null;
            if (spatulaGameObject == null) yield break;
            timer += Time.deltaTime;
            spatulaGameObject.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, Mathf.Clamp01(timer / maxTime));
        }
        if (spatulaGameObject != null)
        {
            spatulaGameObject.transform.localPosition = originalPos;
            spatulaGameObject.transform.localScale = originalScale;
            spatulaGameObject.SetActive(false);
        }
        spatulaIgnited = false;
        _scaleCoroutine = null;
    }

    public void StopSpatula()
    {
        if (_scaleCoroutine != null)
        {
            StopCoroutine(_scaleCoroutine);
            _scaleCoroutine = null;
        }
        if (spatulaGameObject != null)
        {
            spatulaGameObject.transform.localPosition = originalPos;
            spatulaGameObject.transform.localScale = originalScale;
            spatulaGameObject.SetActive(false);
        }
        spatulaIgnited = false;
        spatulaActive = spatulaActivated = false;
    }

}
