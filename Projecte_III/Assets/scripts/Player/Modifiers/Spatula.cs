using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Spatula : MonoBehaviour
{
    const float INIT_SPATULA_TIME = 5.0f;
    const float SPATULA_LERP_SPEED = 0.1f;

    Quaternion initPos;

    bool spatulaActivated, spatulaActive, spatulaIgnited;
    float spatulaTimer = INIT_SPATULA_TIME;
    [SerializeField] GameObject spatulaGameObject;
    Vector3 originalPos, originalScale;
    SpatulaIgnition _ignition;
    Coroutine _scaleCoroutine;

    private static Quaternion SanitizeZeroPitchRoll(Quaternion q)
    {
        Quaternion res = new Quaternion(0f, q.y, q.z, q.w);
        float magSq = res.x * res.x + res.y * res.y + res.z * res.z + res.w * res.w;
        if (magSq < 0.00001f) return Quaternion.identity;
        return res.normalized;
    }

    // Start is called before the first frame update

    private void Start()
    {
        if (spatulaGameObject == null) return;
        _ignition = spatulaGameObject.GetComponent<SpatulaIgnition>();
        spatulaGameObject.SetActive(false);
        originalPos = spatulaGameObject.transform.localPosition;
        originalScale = spatulaGameObject.transform.localScale;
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

            if (spatulaTimer <= 0)
            {
                spatulaTimer = INIT_SPATULA_TIME;
                spatulaActive = spatulaActivated = false;
                if (_scaleCoroutine != null) StopCoroutine(_scaleCoroutine);
                _scaleCoroutine = StartCoroutine(Dissappear());
            }
            else if (spatulaTimer <= 2.4f)
            {
                if (_ignition == null) _ignition = spatulaGameObject.GetComponent<SpatulaIgnition>();
                if (!spatulaIgnited && _ignition != null && _ignition.CanThrowPlayer())
                {
                    _ignition.ThrowPlayer();
                    spatulaIgnited = true;
                }
                if (spatulaIgnited)
                {
                    spatulaGameObject.transform.rotation = Quaternion.Lerp(spatulaGameObject.transform.rotation, Quaternion.identity, Time.deltaTime * 0.075f);
                    spatulaGameObject.transform.localRotation = SanitizeZeroPitchRoll(spatulaGameObject.transform.localRotation);
                }
            }
            else
            {
                spatulaGameObject.transform.localRotation = Quaternion.Lerp(spatulaGameObject.transform.localRotation, initPos, Time.deltaTime * 0.75f);
                spatulaGameObject.transform.localRotation = SanitizeZeroPitchRoll(spatulaGameObject.transform.localRotation);
            }
        }
    }

    public void ActivateSpatula(Quaternion direction, bool moveUmbrellaPivot)
    {
        if (spatulaGameObject == null) return;
        spatulaTimer = INIT_SPATULA_TIME;
        spatulaGameObject.transform.rotation = Quaternion.identity;
        initPos = (direction.x == 0f && direction.y == 0f && direction.z == 0f && direction.w == 0f)
            ? Quaternion.identity
            : direction.normalized;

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
