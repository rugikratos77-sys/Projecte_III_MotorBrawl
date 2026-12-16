using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class LerpTextAlphaLoop : MonoBehaviour
{
    [SerializeField] float newAlpha, lerpTime, lerpFrequency, lerpFreqMargin;

    // Start is called before the first frame update
    void Start()
    {
        StartCoroutine(LerpTextAlpha());
    }

    IEnumerator LerpTextAlpha()
    {
        TextMeshProUGUI text = GetComponent<TextMeshProUGUI>();
        if (text == null) yield break;
        Color initColor = text.color;
        Color targetColor = new Color(text.color.r, text.color.g, text.color.b, newAlpha);
        float safeLerpTime = Mathf.Max(0.01f, lerpTime);

        yield return new WaitForSeconds(Mathf.Max(0f, lerpFrequency + lerpFreqMargin));
        while (gameObject.activeInHierarchy && text != null)
        {
            float timer = 0f;
            while (timer < safeLerpTime)
            {
                yield return null;
                if (text == null) yield break;
                timer += Time.deltaTime;
                text.color = Color.Lerp(initColor, targetColor, Mathf.Clamp01(timer / safeLerpTime));
            }
            yield return new WaitForSeconds(Mathf.Max(0f, lerpFrequency));
            Color tmpColor = targetColor;
            targetColor = initColor;
            initColor = tmpColor;
        }
    }

}
