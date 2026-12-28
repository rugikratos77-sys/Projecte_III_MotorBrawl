using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MoveInitText : MonoBehaviour
{
    [SerializeField] float baseSpeed = 10.0f;
    [SerializeField] float slowSpeed = 10.0f;
    [SerializeField] float lerpSpeed = 0.3f;

    Rigidbody rb;
    float usedSpeed = 0.0f;

    // Start is called before the first frame update
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        StartCoroutine(StartDelay());
        //usedSpeed = slowSpeed;
    }

    void FixedUpdate()
    {
        if (rb != null)
            rb.MovePosition(rb.position + transform.up * usedSpeed * Time.fixedDeltaTime);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other != null && other.CompareTag("SlowSpeedCollider"))
        {
            usedSpeed = slowSpeed;
        }
    }
    private void OnTriggerExit(Collider other)
    {
        if (other != null && other.CompareTag("SlowSpeedCollider"))
        {
            StartCoroutine(LerpSpeed(baseSpeed, lerpSpeed));
        }
    }

    IEnumerator StartDelay()
    {
        yield return new WaitForSeconds(1.0f);
        yield return null;
        usedSpeed = baseSpeed;
    }
    IEnumerator LerpSpeed(float _speed, float _lerpSpeed = 0.1f)
    {
        float initSpeed = usedSpeed;
        float timer = 0.0f, maxTime = Mathf.Max(0.01f, _lerpSpeed);
        while (timer < maxTime)
        {
            yield return null;
            timer += Time.deltaTime;
            usedSpeed = Mathf.Lerp(initSpeed, _speed, Mathf.Clamp01(timer / maxTime));
        }
        usedSpeed = _speed;
    }
}
