using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 posOffset;
    [SerializeField] private Vector3 rotOffset;
    [SerializeField] private Vector3 posVelocity;
    [SerializeField] private float rotSpeed;
    [SerializeField] private float maxLerpSpeed;
    float timer;
    //Rigidbody vehicleRB;


    public void SetPosOffset(Vector3 offset) => posOffset = offset;
    public void SetRotOffset(Vector3 offset) => rotOffset = offset;
    public void SetMaxLerpSpeed(float speed) => maxLerpSpeed = speed;

    private void Start()
    {
        GameObject obj = GameObject.FindGameObjectWithTag("CameraObjective");
        if (obj != null)
        {
            target = obj.transform;
            transform.position = target.position + posOffset;
        }
        transform.rotation = Quaternion.LookRotation(-transform.up);
    }
    private void LateUpdate()
    {
        if (target == null) return;
        HandlePosition();
        HandleRotation();
    }

    private void HandlePosition()
    {
        Vector3 targetPos = target.TransformPoint(posOffset);
        float t = 1f - Mathf.Exp(-Mathf.Max(0.01f, maxLerpSpeed) * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, targetPos, t);
    }

    private void HandleRotation()
    {
        timer += Time.deltaTime;
        Vector3 rawDir = (target.position + rotOffset) - transform.position;
        if (rawDir.sqrMagnitude < 0.0001f) return;
        Vector3 dir = rawDir.normalized;
        Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 euler = targetRot.eulerAngles;

        targetRot = Quaternion.Euler(euler.x, euler.y, 0);

        float t = 1f - Mathf.Exp(-Mathf.Max(0.01f, rotSpeed) * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
    }

    private void RaycastCamera()
    {
        Ray ray = new Ray(target.position, (transform.position - target.position).normalized);
        if (Physics.Raycast(ray, out RaycastHit raycastHit, Vector3.Distance(transform.position, target.position), -1, QueryTriggerInteraction.Ignore))
        {
            transform.position = raycastHit.point;
        }
    }


}
