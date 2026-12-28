using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ParticleController : MonoBehaviour
{
    public GameObject Player;
    public float numOfDustParticleSystems;
    public float numOfWaterParticleSystems;
    private PlayerVehicleScript _vehicle;
    private ParticleSystem[] _dustSystems;
    private ParticleSystem SmokeParticleSys;
    private ParticleSystem WaterParticleSys;

    // Start is called before the first frame update
    void Start()
    {
        if (Player != null)
            _vehicle = Player.GetComponent<PlayerVehicleScript>();

        Transform wheelParticles = transform.Find("WheelParticles");
        if (wheelParticles != null)
        {
            int count = Mathf.Clamp((int)numOfDustParticleSystems, 0, wheelParticles.childCount);
            _dustSystems = new ParticleSystem[count];
            for (int i = 0; i < count; i++)
                _dustSystems[i] = wheelParticles.GetChild(i).GetComponent<ParticleSystem>();
        }

        Transform smokeT = transform.Find("SmokeParticles");
        if (smokeT != null) SmokeParticleSys = smokeT.GetComponentInChildren<ParticleSystem>();
        Transform waterT = transform.Find("WaterParticles");
        if (waterT != null) WaterParticleSys = waterT.GetComponentInChildren<ParticleSystem>();
    }

    // Update is called once per frame
    void Update()
    {
        if (_vehicle == null && Player != null)
            _vehicle = Player.GetComponent<PlayerVehicleScript>();

        bool onGround = _vehicle != null && _vehicle.touchingGround;

        // Ground Particles
        if (_dustSystems != null)
        {
            for (int i = 0; i < _dustSystems.Length; i++)
            {
                ParticleSystem ps = _dustSystems[i];
                if (ps == null) continue;
                if (onGround && !ps.isPlaying)
                    ps.Play();
                else if (ps.isEmitting && !onGround)
                    ps.Stop();
            }
        }

        // Smoke Particles (shared InputSystem actions — zero duplicate QuadControls per car)
        if (SmokeParticleSys != null)
        {
            bool forwardHeld = (_vehicle != null && _vehicle.inputs != null && (_vehicle.inputs.Forward || _vehicle.inputs.parsecP.forward))
                || InputSystem.GetQuadActions().Forward.ReadValue<float>() > 0f;
            if (forwardHeld && !SmokeParticleSys.isEmitting)
                SmokeParticleSys.Play();
            else if (!forwardHeld && SmokeParticleSys.isEmitting)
                SmokeParticleSys.Stop();
        }
    }
}
