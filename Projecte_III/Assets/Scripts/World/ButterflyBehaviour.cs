using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ButterflyBehaviour : MonoBehaviour
{
    const float MARGIN = 1.0f;
    const float CAMERA_MARGIN = 0.5f;

    [SerializeField] Transform butterflyModel;
    [SerializeField] Transform target;
    [Space]
    [SerializeField] Utils.MinMaxFloat butterflySpeedMult;
    [SerializeField] float butterflyBaseSpeed;
    [SerializeField] float butterflyBaseAngularSpeed;
    [Space]
    [SerializeField] Utils.MinMaxFloat changeTargetLocRate;
    [SerializeField] Utils.MinMaxVec3 minMaxTargetLocMargin;

    Rigidbody rb;
    Transform camera;
    Quaternion initModelRot;
    float actualSpeed, actualAngularSpeed;
    bool disableMove = false;

    // Start is called before the first frame update
    void Start()
    {
        if (butterflyModel != null)
            rb = butterflyModel.GetComponent<Rigidbody>();
        if (Camera.main != null)
            camera = Camera.main.transform;
        float speedMult = butterflySpeedMult.GetRndValue();
        actualSpeed = butterflyBaseSpeed * speedMult;
        actualAngularSpeed = butterflyBaseAngularSpeed * speedMult;

        if (butterflyModel != null && target != null)
            StartCoroutine(ChangeButterflyTargetLocation());
        else
            disableMove = true;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (disableMove || butterflyModel == null || target == null || rb == null)
            return;

        butterflyModel.rotation = Quaternion.Lerp(butterflyModel.rotation, target.rotation, actualAngularSpeed * Time.fixedDeltaTime);
        rb.MovePosition(butterflyModel.position + butterflyModel.forward * actualSpeed * Time.fixedDeltaTime);

        RefreshTargetLocation();
    }

    void RefreshTargetLocation()
    {
        if (butterflyModel == null || target == null) return;
        float modelToTarget_Dist = Vector3.Distance(butterflyModel.position, target.position);
        bool tooCloseToCamera = camera != null && Vector3.Distance(butterflyModel.position, camera.position) < CAMERA_MARGIN;
        if (modelToTarget_Dist < MARGIN || Physics.Raycast(butterflyModel.position, butterflyModel.forward, MARGIN) || tooCloseToCamera)
        {
            int itCounter = 20;
            bool blocked;
            do
            {
                SetNewTargetLocation();
                itCounter--;
                Vector3 toTarget = target.position - butterflyModel.position;
                float dist = toTarget.magnitude;
                blocked = dist > 0.001f && Physics.Raycast(butterflyModel.position, toTarget / dist, dist);
            } while (blocked && itCounter > 0);

            if (itCounter <= 0)
                disableMove = true;
        }
    }

    void SetNewTargetLocation()
    {
        if (butterflyModel == null || target == null) return;
        target.position = butterflyModel.position + minMaxTargetLocMargin.GetRndValue();
        Vector3 toTarget = target.position - butterflyModel.position;
        if (toTarget.sqrMagnitude > 0.0001f)
            target.rotation = Quaternion.LookRotation(toTarget.normalized, target.up);
    }

    IEnumerator ChangeButterflyTargetLocation()
    {
        while (gameObject.activeSelf && !disableMove)
        {
            SetNewTargetLocation();
            yield return new WaitForSeconds(Mathf.Max(0.1f, changeTargetLocRate.GetRndValue()));
        }
    }

}
