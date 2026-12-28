using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerData : MonoBehaviour
{
    public int id;

    //PlayersManager playersManager;
    //GameObject player;
    //PlayerVehicleScript playerScript;
    bool mainMenuSceneLoaded = false, buildingMenuSceneLoaded = false, gameSceneLoaded = false;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);

        //playersManager = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();
        //player = playersManager.GetPlayer(id).gameObject;
        //playerScript = player.GetComponent<PlayerVehicleScript>();

        GameObject[] objs = GameObject.FindGameObjectsWithTag("VehicleSet");
        if (objs.Length < 2)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        //if (gameSceneLoaded) return;

        if (scene.name.Contains("Building Scene") && !buildingMenuSceneLoaded)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager playersManager = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            Transform playerTr = playersManager != null ? playersManager.GetPlayer(id) : null;
            PlayerVehicleScript playerScript = playerTr != null ? playerTr.GetComponent<PlayerVehicleScript>() : null;
            if (playerScript == null) return;

            GameObject initPosObj = GameObject.FindGameObjectWithTag("InitPos");
            InitPlayerManager initMgr = initPosObj != null ? initPosObj.GetComponent<InitPlayerManager>() : null;
            Transform initial = initMgr != null ? initMgr.GetInitPos(id) : null;
            if (initial != null)
            {
                gameObject.transform.localPosition = initial.localPosition;
                gameObject.transform.localRotation = initial.localRotation;
                gameObject.transform.localScale = initial.localScale;
            }

            Rigidbody rb = playerScript.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezeAll;
                rb.useGravity = false;
            }

            GameObject[] objs = GameObject.FindGameObjectsWithTag("VehicleSet");
            if (objs.Length > 1)
            {
                Destroy(objs[1]);
            }

            //buildingMenuSceneLoaded = true;
        }
        else if (scene.name != "Menu" && !gameSceneLoaded)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager playersManager = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            Transform playerTr = playersManager != null ? playersManager.GetPlayer(id) : null;
            PlayerVehicleScript playerScript = playerTr != null ? playerTr.GetComponent<PlayerVehicleScript>() : null;
            if (playerScript == null) return;

            GameObject initPosObj = GameObject.FindGameObjectWithTag("InitPos");
            if (initPosObj != null)
            {
                InitPlayerManager initMgr = initPosObj.GetComponent<InitPlayerManager>();
                if (initMgr != null)
                {
                    Transform initial = initMgr.GetInitPos(id);
                    if (initial != null)
                    {
                        Vector3 spawnPos = initial.position;
                        Quaternion spawnRot = initMgr.transform.rotation;

                        gameObject.transform.position = spawnPos;
                        gameObject.transform.rotation = spawnRot;
                        playerScript.transform.localPosition = Vector3.zero;
                        playerScript.transform.localRotation = Quaternion.identity;
                        playerScript.transform.position = spawnPos;
                        playerScript.transform.rotation = spawnRot;

                        Rigidbody spawnRb = playerScript.GetComponent<Rigidbody>();
                        if (spawnRb != null)
                        {
                            if (!spawnRb.isKinematic)
                            {
                                spawnRb.velocity = Vector3.zero;
                                spawnRb.angularVelocity = Vector3.zero;
                            }
                            spawnRb.position = spawnPos;
                            spawnRb.rotation = spawnRot;
                        }
                    }
                }
            }

            Rigidbody rb = playerScript.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.None;
                rb.useGravity = true;
            }
            Physics.SyncTransforms();

            VehicleTriggerAndCollisionEvents ev = GetComponentInChildren<VehicleTriggerAndCollisionEvents>();
            if (ev != null) ev.Init();

            //gameSceneLoaded = true;
        }

    }

}
