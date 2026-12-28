using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExplosionScript : MonoBehaviour
{
    public GameObject ExplosionParticles;
    ParticleSystem EPS;
    ParticleSystem.MainModule settings;

    [SerializeField] RandomModifierGet player;
    public int id;
    Color _color;

    // Start is called before the first frame update
    void Start()
    {
        if (ExplosionParticles != null)
        {
            EPS = ExplosionParticles.GetComponent<ParticleSystem>();
            if (EPS != null)
                settings = EPS.main;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null || !other.CompareTag("PlayerVehicle"))
            return;

        PlayerVehicleScript pv = other.GetComponentInParent<PlayerVehicleScript>();
        if (pv == null) return;
        id = pv.playerNum;

        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj == null) pmObj = GameObject.Find("PlayersManager");
        PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
        Transform playerT = pm != null ? pm.GetPlayer(id) : pv.transform;
        player = playerT != null ? playerT.GetComponentInChildren<RandomModifierGet>() : null;
        if (player != null && player.transform.childCount > 0 && player.transform.GetChild(0).childCount > 0)
        {
            MeshRenderer carMr = player.transform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
            if (carMr != null && carMr.sharedMaterial != null)
                _color = UseGradientMaterials.GetColor(carMr.sharedMaterial.name);
        }

        if (ExplosionParticles != null && EPS != null)
        {
            ExplosionParticles.transform.position = other.transform.position;
            settings.startColor = new ParticleSystem.MinMaxGradient(_color);
            EPS.Play();
        }
    }
}
