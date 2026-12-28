using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShitterBirdScript : MonoBehaviour
{
    const float RAY_MARGIN = 0.3f;
    public enum ShitType { AIM, DIARRHEA };

    public ShitType shitType = ShitType.AIM;
    [SerializeField] Vector3 moveDir = new Vector3(-1.0f, 0.0f, 0.3f);
    [SerializeField] float moveSpeed = 5.0f;
    [SerializeField] float size = 1.0f;
    [SerializeField] GameObject shitPrefab;
    [SerializeField] Transform shadow;
    [SerializeField] float scaleFactor = 0.1f;

    Rigidbody rb;
    float initY;
    Vector3 initShadowScale;
    bool inSameCollision = false;
    bool _initialized = false;

    private static bool IsPlayerTransform(Transform t)
    {
        return t != null && (t.CompareTag("Player") || t.CompareTag("PlayerVehicle") || t.CompareTag("Player2"));
    }

    // Start is called before the first frame update
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Bird_SFX");
        if (!_initialized)
            InitValues(moveDir, moveSpeed);

        Destroy(gameObject, 10.0f);
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (rb == null) return;
        rb.MovePosition(rb.position + moveDir * moveSpeed * Time.fixedDeltaTime);
        RaycastHit hit;
        if (shitType == ShitType.AIM && Physics.Raycast(GetRaycastRay(), out hit, 100f))
        {
            if (IsPlayerTransform(hit.transform))
            {
                if (!inSameCollision && shitPrefab != null)
                {
                    inSameCollision = true;
                    Instantiate(shitPrefab, transform.position, shitPrefab.transform.rotation);
                }
            }
            else
            {
                if (inSameCollision) inSameCollision = false;
                if (shadow != null)
                    shadow.position = GetCorrectedPosition(hit.point, -0.3f);
            }
        }
        if (shadow != null && initY != rb.position.y)
        {
            float scaleModifier = (initY - rb.position.y) * scaleFactor;
            if (scaleModifier <= -initShadowScale.x)
                shadow.localScale = Vector3.zero;
            else
                shadow.localScale = new Vector3(initShadowScale.x + scaleModifier, initShadowScale.y + scaleModifier, initShadowScale.z + scaleModifier);
        }
    }

    Vector3 GetCorrectedPosition(Vector3 _pos, float _margin)
    {
        return new Vector3(_pos.x, _pos.y - _margin, _pos.z);
    }
    Ray GetRaycastRay()
    {
        return new Ray(GetCorrectedPosition(rb.position, RAY_MARGIN), -transform.up);
    }

    public void InitRndValues()
    {
        moveDir = new Vector3(Utils.Misc.RndPositivity(), Random.Range(0.0f, 0.5f), Random.Range(-0.7f, 0.7f));
        moveSpeed = Random.Range(6.0f, 10.0f);
        size = Random.Range(0.3f, 1.0f);

        GenericInit();
    }
    public void InitValues(Vector3 _moveDir, float _moveSpeed, float _size = 0.8f)
    {
        moveDir = _moveDir;
        moveSpeed = _moveSpeed;
        size = _size;

        GenericInit();
    }
    void GenericInit()
    {
        _initialized = true;
        if (moveDir.sqrMagnitude > 0.0001f)
            transform.rotation *= Quaternion.FromToRotation(transform.forward, moveDir);

        Vector3 newScale = transform.localScale * size;
        transform.localScale = newScale;
        if (shadow != null)
            shadow.localScale = newScale;

        initY = transform.position.y;
        initShadowScale = transform.localScale;

        StopAllCoroutines();
        if (shitType == ShitType.DIARRHEA)
            StartCoroutine(DiarrheaCoroutine());
    }

    private IEnumerator DiarrheaCoroutine()
    {
        yield return new WaitForSeconds(Random.Range(0.5f, 2.0f));

        int diarrheaShitAmount = Random.Range(3, 8), currDiarrheaAmount = 0;
        float diarrheaDelay = Random.Range(0.1f, 0.7f);
        while (currDiarrheaAmount < diarrheaShitAmount)
        {
            yield return new WaitForSeconds(diarrheaDelay);
            currDiarrheaAmount++;
            if (shitPrefab != null)
                Instantiate(shitPrefab, transform.position, shitPrefab.transform.rotation);
        }
    }



    //private void OnTriggerEnter(Collider other)
    //{
    //    if (other.CompareTag("PlayerVehicle"))
    //    {
    //        Instantiate(shitPrefab, transform.position, shitPrefab.transform.rotation);
    //    }
    //}
}
