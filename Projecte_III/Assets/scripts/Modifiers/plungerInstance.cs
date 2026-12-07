using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class plungerInstance : MonoBehaviour
{
    public int playerNum;
    public Vector3 normalDir;
    public bool destroyPlunger;
    public Transform quadTarget;
    [SerializeField] Rigidbody body;
    [SerializeField] internal float plungerVelocity;
    [SerializeField] private float plungerSpeedLerp;
    public bool plungerHit;
    public GameObject playerShotPlunger;
    private GameObject otherQuad;
    Quaternion startRot;
    Quaternion endQuad;
    float timerDestroy = 5;
    private bool prepareToDestroy;
    private string collisionTag;
    private LineRenderer line;

    private void Start()
    {
        line = GetComponent<LineRenderer>();
        AudioManager.Instance.Play_SFX("Plunger_Hit_SFX");
        startRot = new Quaternion(0, transform.rotation.y, 0, transform.rotation.w);

        float speedMult = MotorBrawl.Core.GameModeConfig.IsDerbyArena
            ? MotorBrawl.Core.DerbyArenaEngine.DerbyPlungerSpeedMultiplier
            : 1f;
        float effVel = plungerVelocity * speedMult;

        if(normalDir != Vector3.zero)
            body.velocity = new Vector3(effVel * normalDir.x, normalDir.y + 3.75f, effVel * normalDir.z);
        else
            body.velocity = transform.TransformDirection(new Vector3(0, 3.5f, effVel));
        
        //if (transform.InverseTransformDirection(body.velocity).z < 0)
            //Destroy(gameObject);
    }

    private void Update()
    {
        line.SetPosition(0, transform.GetChild(1).position);
        line.SetPosition(1, playerShotPlunger.transform.position);

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float maxTetherRange = isDerby ? 15f * MotorBrawl.Core.DerbyArenaEngine.DerbyPlungerRangeMultiplier : 15f;
        float yankSpeed = isDerby ? 5f * MotorBrawl.Core.DerbyArenaEngine.DerbyPlungerYankMultiplier : 5f;

        if (quadTarget != null)
        {
            transform.position = Vector3.Lerp(transform.position, quadTarget.position, Time.deltaTime * (isDerby ? 13f : 8f));
            if (Vector3.Distance(transform.position, quadTarget.position) < 3)
                HandleCollision(quadTarget);
        }

        if (plungerHit && !destroyPlunger)
        {
            if (otherQuad != null)
            {
                Rigidbody otherQuadRB = otherQuad.GetComponent<Rigidbody>();
                transform.position = otherQuad.transform.position;
                
                if (otherQuadRB.velocity.y < 1)
                    otherQuad.GetComponent<PlayerVehicleScript>().vehicleRB.velocity = (playerShotPlunger.transform.position - otherQuad.transform.position).normalized * yankSpeed;

                if (Vector3.Distance(transform.position, playerShotPlunger.transform.position) <= 2)
                    destroyPlunger = true;
                else if (Vector3.Distance(transform.position, playerShotPlunger.transform.position) >= 50)
                    destroyPlunger = true;
            }

            if (Vector3.Distance(transform.position, playerShotPlunger.transform.position) > 5 && !collisionTag.Equals("ground"))
            {
                Rigidbody playerRB = playerShotPlunger.GetComponent<Rigidbody>();
                timerDestroy -= Time.deltaTime;
                
                if (timerDestroy <= 0 || prepareToDestroy || Vector3.Distance(transform.position, playerShotPlunger.transform.position) >= maxTetherRange)
                    destroyPlunger = true;

                float oldSpeedY = playerRB.velocity.y;

                if (Mathf.Abs(transform.TransformDirection(playerRB.velocity).z) > 0 && playerRB.velocity.y < 5)
                {
                    if (!prepareToDestroy && otherQuad != null)
                        playerShotPlunger.GetComponent<PlayerVehicleScript>().vehicleRB.velocity = (otherQuad.transform.position - playerShotPlunger.transform.position).normalized * yankSpeed;

                    playerRB.velocity += playerShotPlunger.transform.TransformDirection(new Vector3(0, 0, isDerby ? 0.9f : 0.5f));
                    playerRB.velocity = new Vector3(playerRB.velocity.x, oldSpeedY, playerRB.velocity.z);
                }
            }
            else if (!collisionTag.Equals("ground"))
            {
                prepareToDestroy = true;
            }
            else if (Vector3.Distance(transform.position, playerShotPlunger.transform.position) <= 5 || Vector3.Distance(transform.position, playerShotPlunger.transform.position) > maxTetherRange)
            {
                destroyPlunger = true;
            }

            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            transform.rotation = Quaternion.Lerp(transform.rotation, endQuad, Time.deltaTime * plungerSpeedLerp);
            transform.localRotation = Quaternion.Lerp(transform.localRotation, Quaternion.Euler(0, 180, 0), Time.deltaTime * plungerSpeedLerp);
        }
        else if (Vector3.Distance(transform.position, playerShotPlunger.transform.position) <= 2 || Vector3.Distance(transform.position, playerShotPlunger.transform.position) <= maxTetherRange && !destroyPlunger)
            this.transform.rotation = startRot;
        else if(!destroyPlunger)
            destroyPlunger = true;
        else
        {
            if(otherQuad != null)
                otherQuad.GetComponent<PlayerVehicleScript>().vehicleMaxSpeed = otherQuad.GetComponent<PlayerVehicleScript>().savedMaxSpeed;

            Vector3 savedScale = transform.localScale;
            transform.localScale -= new Vector3(0.01f, 0.01f, 0.01f);

            if (transform.localScale.magnitude > savedScale.magnitude)
                Destroy(gameObject);

            if (transform.localScale.magnitude <= 0.5f)
                Destroy(gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!plungerHit)
        {
            AudioManager.Instance.Play_SFX("Plunger_Arrived_SFX");
            collisionTag = collision.gameObject.tag;

            if(collision.gameObject.tag.Contains("Player") && collision.gameObject != playerShotPlunger)
            {
                quadTarget = null;
                otherQuad = collision.gameObject;
                AudioManager.Instance.Play_SFX("Plunger_Arrived_SFX");
            }

            //transform.parent = collision.transform;

            if (Physics.Raycast(transform.position, transform.TransformDirection(Vector3.forward), out RaycastHit raycastHit, 100))
            {
                float angle = Vector3.Dot(raycastHit.point.normalized, transform.position.normalized);
                angle *= Mathf.Rad2Deg;
                endQuad = Quaternion.AngleAxis(angle, raycastHit.normal);
            }

            body.useGravity = false;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            plungerHit = true;
        }
    }

    private void HandleCollision(Transform collision)
    {
        if (!plungerHit)
        {
            AudioManager.Instance.Play_SFX("Plunger_Arrived_SFX");
            collisionTag = collision.gameObject.tag;

            if (collision.gameObject.tag.Contains("Player") && collision.gameObject != playerShotPlunger)
            {
                quadTarget = null;
                otherQuad = collision.gameObject;
                AudioManager.Instance.Play_SFX("Plunger_Arrived_SFX");
            }

            //transform.parent = collision.transform;

            if (Physics.Raycast(transform.position, transform.TransformDirection(Vector3.forward), out RaycastHit raycastHit, 100))
            {
                float angle = Vector3.Dot(raycastHit.point.normalized, transform.position.normalized);
                angle *= Mathf.Rad2Deg;
                endQuad = Quaternion.AngleAxis(angle, raycastHit.normal);
            }

            body.useGravity = false;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            plungerHit = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.name.Contains("Umbrella"))
        {
            quadTarget = null;
            otherQuad = null;
        }
        if (other.tag.Equals("Death Zone"))
            Destroy(gameObject);
    }
}
