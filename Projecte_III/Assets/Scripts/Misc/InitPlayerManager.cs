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
        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        Vector3[] derbySpawns = isDerby
            ? MotorBrawl.Core.DerbyArenaEngine.ComputeCarSpawnPositions(
                Mathf.Clamp(playersManager.numOfPlayers, 1, playersManager.players.Length),
                Vector3.zero,
                MotorBrawl.Core.DerbyArenaEngine.CarSpawnRingRadius,
                1.35f)
            : null;

        for (int i = 0; i < playersManager.numOfPlayers; i++)
        {
            Transform currPlayer = playersManager.GetPlayer(i);
            if (currPlayer == null) continue;
            if (!isDerby && (i >= initPoses.Length || initPoses[i] == null)) continue;

            Vector3 spawnPos = isDerby ? derbySpawns[i] : initPoses[i].position;
            Quaternion spawnRot = isDerby
                ? MotorBrawl.Core.DerbyArenaEngine.ComputeInwardFacingRotation(spawnPos, Vector3.zero)
                : transform.rotation;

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
