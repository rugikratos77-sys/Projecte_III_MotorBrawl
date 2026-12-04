using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class InitPlayerManager : MonoBehaviour
{
    [SerializeField] Transform[] initPoses;
    PlayersManager playersManager;

    private void Awake()
    {
        playersManager = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();
    }
    private void Start()
    {
        if (SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
        {
            SetInitPoses();
            playersManager.InitPlayers();
        }
    }


    public Transform GetInitPos(int _idx)
    {
        if (playersManager.gameMode == PlayersManager.GameModes.MONO) return initPoses[0];

        return initPoses[_idx];
    }

    void SetInitPoses()
    {
        for (int i = 0; i < playersManager.numOfPlayers; i++)
        {
            Transform currPlayer = playersManager.GetPlayer(i);
            if (currPlayer == null || i >= initPoses.Length || initPoses[i] == null) continue;

            Vector3 spawnPos = initPoses[i].position;
            Quaternion spawnRot = transform.rotation;

            currPlayer.parent.position = spawnPos;
            currPlayer.parent.rotation = spawnRot;

            currPlayer.localPosition = Vector3.zero;
            currPlayer.localRotation = Quaternion.identity;
            currPlayer.position = spawnPos;
            currPlayer.rotation = spawnRot;

            Rigidbody rb = currPlayer.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = spawnPos;
                rb.rotation = spawnRot;
            }

            // Keep sibling wheels visual root aligned with the car at spawn
            if (currPlayer.parent.childCount > 1)
            {
                Transform wheelsRoot = currPlayer.parent.GetChild(1);
                wheelsRoot.localPosition = Vector3.zero;
                wheelsRoot.localRotation = Quaternion.identity;
            }
        }

        Physics.SyncTransforms();
    }

}
