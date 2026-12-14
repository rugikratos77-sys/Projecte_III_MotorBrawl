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
        bool isToilet = MotorBrawl.Core.GameModeConfig.IsToiletArena;
        int playerCount = Mathf.Clamp(playersManager.numOfPlayers, 1, playersManager.players.Length);
        Vector3[] derbySpawns = isToilet
            ? MotorBrawl.Core.ToiletArenaEngine.ComputeToiletCarSpawnPositions(playerCount, Vector3.zero, 1.35f)
            : (isDerby
                ? MotorBrawl.Core.DerbyArenaEngine.ComputeCarSpawnPositions(
                    playerCount,
                    Vector3.zero,
                    MotorBrawl.Core.DerbyArenaEngine.CarSpawnRingRadius,
                    1.35f)
                : null);
        Vector3 derbyLookTarget = isToilet
            ? MotorBrawl.Core.ToiletArenaEngine.GetToiletArenaFocalPoint(Vector3.zero)
            : Vector3.zero;

        for (int i = 0; i < playersManager.numOfPlayers; i++)
        {
            Transform currPlayer = playersManager.GetPlayer(i);
            if (currPlayer == null) continue;
            if (!isDerby && (i >= initPoses.Length || initPoses[i] == null)) continue;

            Vector3 spawnPos = isDerby ? derbySpawns[i] : initPoses[i].position;
            Quaternion spawnRot = isDerby
                ? MotorBrawl.Core.DerbyArenaEngine.ComputeInwardFacingRotation(spawnPos, derbyLookTarget)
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
