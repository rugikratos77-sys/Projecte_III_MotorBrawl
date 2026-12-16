using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BarrelScript : MonoBehaviour
{
    public enum BarrelType { EXPLOSIVE, MOBIL, COUNT};

    [SerializeField] BarrelType type;

    [SerializeField] float speed = 0.0f;
    [SerializeField] Vector3 rotSpeed = new Vector3(0.0f, 5.0f, 0.0f);

    Rigidbody rb = null;

    BarrelCollision barrel;

    [SerializeField] bool hasExploded = false;
    BarrelExplosion explosion = null;

    private MapWarningObstacle warningSystem; 

    // Start is called before the first frame update
    void Start()
    {
        GameObject hudObj = GameObject.Find("HUD");
        Transform warnT = hudObj != null ? hudObj.transform.Find("MapEventWarning") : null;
        warningSystem = warnT != null ? warnT.GetComponent<MapWarningObstacle>() : null;

        if (warningSystem != null)
        {
            // F-049: Live camera-projected off-screen proximity warning tracking real world position
            if (type.Equals(BarrelType.MOBIL))
                warningSystem.RegisterTrackedObstacle(
                    transform,
                    "BARREL!",
                    MotorBrawl.Visuals.CartoonUITheme.HotOrange);
            else if (type.Equals(BarrelType.EXPLOSIVE))
                warningSystem.RegisterTrackedObstacle(
                    transform,
                    "BOMB!",
                    MotorBrawl.Visuals.CartoonUITheme.HotCrimson);
        }

        barrel = transform.childCount > 0 ? transform.GetChild(0).GetComponent<BarrelCollision>() : GetComponentInChildren<BarrelCollision>(true);

        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        switch (type)
        {
            case BarrelType.EXPLOSIVE:
                explosion = barrel != null ? barrel.GetComponentInChildren<BarrelExplosion>(true) : GetComponentInChildren<BarrelExplosion>(true);
                if (explosion != null)
                    explosion.gameObject.SetActive(false);

                break;
            case BarrelType.MOBIL:
                //rb.isKinematic = true;

                break;
            case BarrelType.COUNT:

                break;
            default:
                break;
        }
    }

    private void FixedUpdate()
    {
        if (type == BarrelType.MOBIL && rb != null && !rb.isKinematic)
        {
            //Move Barrel forward
            rb.velocity = transform.forward * speed;
        }
    }

    private void Update()
    {
        if (type == BarrelType.MOBIL)
        {
            if (barrel != null)
            {
                Quaternion currRot = Quaternion.Euler(barrel.transform.localRotation.eulerAngles + rotSpeed * (Time.deltaTime * 60f));
                barrel.transform.localRotation = currRot;
            }
        }
        else if (type == BarrelType.EXPLOSIVE)
        {
            if (explosion == null)
            {
                if (hasExploded)
                    Destroy(gameObject);
                return;
            }

            if (hasExploded && !explosion.gameObject.activeSelf)
            {
                explosion.gameObject.SetActive(true);
            }
        }
    }

    public BarrelType GetType()
    {
        return type;
    }

    public void Explode()
    {
        hasExploded = true;
    }
}
